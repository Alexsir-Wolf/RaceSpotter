using System.Diagnostics;
using System.Runtime;
using System.Runtime.Versioning;
using RaceSpotter.Audio;
using RaceSpotter.Audio.Packs;
using RaceSpotter.Audio.Windows;
using RaceSpotter.Core.Spotter;
using RaceSpotter.Core.Telemetry;
using RaceSpotter.Localization;
using RaceSpotter.Telemetry;

namespace RaceSpotter.Runtime;

/// <summary>Um aviso falado, para o histórico da UI.</summary>
public readonly record struct SpokenCall(DateTime Time, SpotterCall Call, string? PhraseKey);

/// <summary>Estado do serviço para a UI. Lido sem trava; valores podem estar um frame atrasados.</summary>
public sealed record ServiceStatus(
    GameId Game,
    bool Connected,
    int FramesPerSecond,
    int AnnouncedLeft,
    int AnnouncedRight,
    bool SpotterEnabled,
    DateTime? PausedUntil,
    string? VoicePackName,
    string? AudioError,
    GameId IncompatibleGame,
    bool AwaitingSession)
{
    /// <summary>
    /// Monta o estado a partir do loop de telemetria (ou sem ele, com o serviço parado) e dos demais campos.
    /// </summary>
    internal static ServiceStatus Of(
        TelemetryPump? pump,
        int announcedLeft,
        int announcedRight,
        bool spotterEnabled,
        DateTime? pausedUntil,
        string? voicePackName,
        string? audioError) => new(
        pump?.Game ?? GameId.None,
        pump?.Connected ?? false,
        pump?.FramesPerSecond ?? 0,
        announcedLeft,
        announcedRight,
        spotterEnabled,
        pausedUntil,
        voicePackName,
        audioError,
        pump?.IncompatibleGame ?? GameId.None,
        pump?.AwaitingSession ?? false);
}

/// <summary>
/// Pipeline em tempo real (T054): detecta o jogo, lê a telemetria numa thread própria, roda o motor e entrega
/// as falas ao mixer. A UI só lê <see cref="Status"/> e envia comandos.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class SpotterService : IDisposable
{
    private const int HistorySize = 32;

    /// <summary>Intervalo da checagem da saída de áudio (dispositivo removido ou de volta).</summary>
    private static readonly TimeSpan AudioCheckInterval = TimeSpan.FromSeconds(2);

    private readonly VoiceMixer _mixer = new();
    private readonly SpotterEngine _engine = new();
    private readonly GameDetector _detector = new();
    private readonly SpokenCall[] _history = new SpokenCall[HistorySize];
    private readonly Lock _historyLock = new();
    private readonly Phrase?[] _phraseByCall = new Phrase?[Enum.GetValues<SpotterCall>().Length];

    private readonly AudioOutputController _audio;
    private readonly Lock _audioLock = new();
    private Timer? _audioCheck;
    private volatile int _sampleRate;
    private volatile GameId _activeGame = GameId.None;
    private readonly Lock _profileLock = new();
    private readonly string?[] _keyByCall = new string?[Enum.GetValues<SpotterCall>().Length];
    private Thread? _thread;
    private volatile bool _running;
    private volatile AppSettings _settings;
    private volatile PhraseTable? _phrases;
    private volatile string? _packName;
    private int _historyCount;
    private volatile TelemetryPump? _pump;
    private long _pausedUntilTicks;
    private AudioClip? _openBeep;
    private AudioClip? _closeBeep;

    public SpotterService(AppSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _audio = new AudioOutputController(new WasapiDevices(), id => CreateOutput(_mixer, id));
    }

    /// <summary>Pacotes de voz instalados, carregados em segundo plano.</summary>
    public IReadOnlyList<VoicePack> Packs { get; private set; } = [];

    public string? AudioError => _audio.Error;

    /// <summary>O dispositivo de saída escolhido não está disponível e o áudio saiu no padrão do Windows (RN-29).</summary>
    public bool AudioDeviceMissing => _audio.DeviceMissing;

    /// <summary>Dispositivos de saída conectados, para a escolha na UI (RN-29).</summary>
    public IReadOnlyList<AudioDevice> AudioDevices() => _audio.Devices();

    /// <summary>Os pacotes terminaram de carregar (disparado numa thread de segundo plano).</summary>
    public event Action? PacksLoaded;

    public ServiceStatus Status => ServiceStatus.Of(
        _pump,
        _engine.AnnouncedLeft,
        _engine.AnnouncedRight,
        _settings.SpotterEnabled,
        PausedUntil,
        _packName,
        AudioError);

    private DateTime? PausedUntil
    {
        get
        {
            var ticks = Volatile.Read(ref _pausedUntilTicks);
            return ticks > DateTime.UtcNow.Ticks ? new DateTime(ticks, DateTimeKind.Utc).ToLocalTime() : null;
        }
    }

    /// <summary>Pastas onde os pacotes são procurados: ao lado do executável e em %APPDATA%.</summary>
    public static IReadOnlyList<string> PackFolders { get; } =
    [
        Path.Combine(AppContext.BaseDirectory, "packs"),
        Path.Combine(SettingsStore.AppDataFolder, "packs"),
    ];

    /// <summary>Abre o áudio, carrega os pacotes em segundo plano e inicia a thread de telemetria.</summary>
    public void Start()
    {
        if (_thread is not null)
        {
            return;
        }

        lock (_audioLock)
        {
            _audio.Open(_settings.AudioDeviceId);
            OnAudioOpened();
        }

        _audioCheck = new Timer(_ => CheckAudio(), null, AudioCheckInterval, AudioCheckInterval);
        Apply(_settings);
        _running = true;
        _thread = new Thread(TelemetryLoop) { IsBackground = true, Name = "RaceSpotter telemetria", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    /// <summary>Aplica novas configurações em tempo real (troca atômica de referências).</summary>
    public void Apply(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var previous = _settings;
        _settings = settings;
        if (_thread is not null && settings.AudioDeviceId != previous.AudioDeviceId)
        {
            lock (_audioLock)
            {
                _audio.Open(settings.AudioDeviceId);
                OnAudioOpened();
            }
        }

        _mixer.Volume = (float)settings.Volume;
        _mixer.Radio = settings.ToRadioSettings();
        _mixer.StartBeep = settings.StartBeep ? _openBeep : null;
        _mixer.EndBeep = settings.EndBeep ? _closeBeep : null;
        ApplyProfile();
    }

    /// <summary>Silencia o spotter por um tempo (menu do tray).</summary>
    public void PauseFor(TimeSpan duration) =>
        Volatile.Write(ref _pausedUntilTicks, DateTime.UtcNow.Add(duration).Ticks);

    public void Resume() => Volatile.Write(ref _pausedUntilTicks, 0);

    /// <summary>Toca uma frase pela chave (ex.: teste de voz). Chamado fora da thread de telemetria.</summary>
    public bool Say(string key)
    {
        if (_phrases is not { } table || !table.TryGet(key, out var phrase))
        {
            return false;
        }

        lock (_historyLock)
        {
            // TryPlay exige um único produtor; o lock evita concorrência com a thread de telemetria.
            return _mixer.TryPlay(phrase.Next(), VoicePriority.Normal, phrase.ApplyRadio);
        }
    }

    /// <summary>Total de avisos desde o início: a UI só remonta o histórico quando ele muda.</summary>
    public int CallCount => Volatile.Read(ref _historyCount);

    /// <summary>Últimos avisos falados, do mais recente para o mais antigo.</summary>
    public IReadOnlyList<SpokenCall> History()
    {
        lock (_historyLock)
        {
            var count = Math.Min(_historyCount, HistorySize);
            var result = new SpokenCall[count];
            for (var i = 0; i < count; i++)
            {
                result[i] = _history[(_historyCount - 1 - i) % HistorySize];
            }

            return result;
        }
    }

    public void Dispose()
    {
        _running = false;
        _thread?.Join();
        _audioCheck?.Dispose();
        lock (_audioLock)
        {
            _audio.Dispose();
        }
    }

    private void LoadPacks(int sampleRate)
    {
        var packs = LoadPacksFrom(PackFolders, sampleRate);

        if (sampleRate != _sampleRate)
        {
            return; // a saída foi reaberta em outra taxa: o carregamento novo substitui este.
        }

        Packs = packs;
        ApplyProfile();
        PacksLoaded?.Invoke();
    }

    /// <summary>
    /// Carrega os <c>.rspack</c> das pastas. Um pacote recusado (inválido, grande demais ou com caminho fora da raiz,
    /// RN-69) vai para o log com o motivo e não impede os outros de carregar.
    /// </summary>
    internal static List<VoicePack> LoadPacksFrom(IEnumerable<string> folders, int sampleRate)
    {
        var packs = new List<VoicePack>();
        foreach (var folder in folders.Where(Directory.Exists))
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*.rspack"))
            {
                try
                {
                    packs.Add(VoicePack.Load(file, sampleRate));
                }
                catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
                {
                    Trace.TraceWarning($"Pacote ignorado ({file}): {ForLog(ex.Message)}");
                }
            }
        }

        return packs;
    }

    /// <summary>O motivo pode trazer nomes vindos do pacote: caracteres de controle viram <c>?</c> para não forjar linhas no log.</summary>
    internal static string ForLog(string text) =>
        string.Create(text.Length, text, static (span, source) =>
        {
            for (var i = 0; i < source.Length; i++)
            {
                span[i] = char.IsControl(source[i]) ? '?' : source[i];
            }
        });

    /// <summary>
    /// Aplica o perfil do jogo ativo (RN-26): opções do motor, chaves das frases (modo oval, três lado a lado) e a
    /// tabela de frases. Chamado pela UI (<see cref="Apply"/>), pela thread de telemetria (conexão) e pelo carregamento
    /// dos pacotes; o lock garante que o último a rodar usa as configurações e o jogo mais recentes. Fora do laço por
    /// frame (ADR-002).
    /// </summary>
    private void ApplyProfile()
    {
        lock (_profileLock)
        {
            var settings = _settings;
            var profile = settings.ProfileFor(_activeGame);
            _engine.Options = profile.ToSpotterOptions();
            foreach (var call in Enum.GetValues<SpotterCall>())
            {
                _keyByCall[(int)call] = CallPhrases.KeyFor(call, profile.OvalMode, profile.OvalInsideIsLeft, profile.ThreeWideCalls);
            }

            RebuildPhrases(settings);
        }
    }

    /// <summary>Chave da frase de cada aviso no perfil em uso (para testes).</summary>
    internal string? PhraseKeyFor(SpotterCall call) => _keyByCall[(int)call];

    private void RebuildPhrases(AppSettings settings)
    {
        var packs = Packs;
        if (packs.Count == 0)
        {
            return;
        }

        var primary = packs.FirstOrDefault(p => p.Manifest.Id == settings.VoicePackId)
            ?? packs.FirstOrDefault(p => p.Manifest.Locale.Equals(settings.UiLanguage, StringComparison.OrdinalIgnoreCase))
            ?? packs[0];

        var table = PhraseTable.Build(PhraseCatalog.Spotter.Keys, primary, packs);
        foreach (var call in Enum.GetValues<SpotterCall>())
        {
            var key = _keyByCall[(int)call];
            _phraseByCall[(int)call] = key is not null && table.TryGet(key, out var phrase) ? phrase : null;
        }

        _phrases = table;
        _packName = primary.Manifest.Name;
    }

    private void TelemetryLoop()
    {
        var sources = TelemetrySources.Supported
            .Select(g => (Game: g, Source: TelemetrySources.Create(g)))
            .Where(x => x.Source is not null)
            .Select(x => (x.Game, x.Source!))
            .ToList();

        using var pump = new TelemetryPump(sources, IsEnabled, _detector.Detect, _engine, Speak, OnConnectionChanged);
        _pump = pump;
        var clock = Stopwatch.StartNew();
        while (_running)
        {
            if (!pump.Step(clock.Elapsed))
            {
                // Sem jogo: conectar = tentar abrir a memória do jogo, uma vez por segundo, sem enumerar processos.
                Thread.Sleep(200);
            }
        }

        _pump = null;
    }

    /// <summary>Saída WASAPI no dispositivo pedido (<c>null</c> = padrão do Windows), tocando o mixer.</summary>
    internal static IAudioOutput CreateOutput(IAudioRenderer renderer, string? deviceId) => new WasapiOutput(renderer, deviceId);

    private void CheckAudio()
    {
        lock (_audioLock)
        {
            if (_audio.Check())
            {
                OnAudioOpened();
            }
        }
    }

    /// <summary>
    /// Depois de abrir a saída: se a taxa do dispositivo mudou, refaz os bipes e recarrega os pacotes nessa taxa
    /// (os clipes precisam estar na taxa do dispositivo).
    /// </summary>
    private void OnAudioOpened()
    {
        if (_audio.Info is not { } info || info.SampleRate == _sampleRate)
        {
            return;
        }

        _sampleRate = info.SampleRate;
        _openBeep = RadioBeeps.Open(info.SampleRate);
        _closeBeep = RadioBeeps.Close(info.SampleRate);
        _mixer.StartBeep = _settings.StartBeep ? _openBeep : null;
        _mixer.EndBeep = _settings.EndBeep ? _closeBeep : null;
        _ = Task.Run(() => LoadPacks(info.SampleRate));
    }

    /// <summary>Conexão do loop de telemetria: GC de baixa latência em sessão e o perfil do jogo conectado (RN-26).</summary>
    internal void OnConnectionChanged(bool connected, GameId game)
    {
        GCSettings.LatencyMode = connected ? GCLatencyMode.SustainedLowLatency : GCLatencyMode.Interactive;
        SetActiveGame(connected ? game : GameId.None);
    }

    /// <summary>
    /// Aplica o perfil do jogo conectado (RN-26): dimensões e tempos no motor e as frases do modo oval. Roda na conexão
    /// e na desconexão, fora do laço por frame.
    /// </summary>
    internal void SetActiveGame(GameId game)
    {
        _activeGame = game;
        ApplyProfile();
    }

    /// <summary>Jogo cujo perfil está em uso (<see cref="GameId.None"/> = perfil padrão).</summary>
    public GameId ActiveProfileGame => _activeGame;

    /// <summary>Opções em uso no motor (para testes).</summary>
    internal SpotterOptions EngineOptions => _engine.Options;

    private void Speak(SpotterCall call)
    {
        if (!_settings.SpotterEnabled || PausedUntil is not null)
        {
            return;
        }

        var phrase = _phraseByCall[(int)call];
        lock (_historyLock)
        {
            if (phrase is not null)
            {
                _mixer.TryPlay(phrase.Next(), VoicePriority.Spotter, phrase.ApplyRadio);
            }

            _history[_historyCount % HistorySize] = new SpokenCall(DateTime.Now, call, phrase?.Key);
            _historyCount++;
        }
    }

    private bool IsEnabled(GameId game) => game switch
    {
        GameId.LeMansUltimate => _settings.LeMansUltimateEnabled,
        GameId.Automobilista2 => _settings.Automobilista2Enabled,
        GameId.AssettoCorsaCompetizione => _settings.AccEnabled,
        GameId.IRacing => _settings.IRacingEnabled,
        _ => false,
    };
}

/// <summary>Bipes de rádio sintetizados (sem arquivos de áudio no app).</summary>
internal static class RadioBeeps
{
    public static AudioClip Open(int sampleRate) => Tone("radio.open", sampleRate, 1250, 0.06);

    public static AudioClip Close(int sampleRate) => Tone("radio.close", sampleRate, 950, 0.07);

    private static AudioClip Tone(string key, int sampleRate, double hz, double seconds)
    {
        var samples = new float[(int)(seconds * sampleRate)];
        for (var i = 0; i < samples.Length; i++)
        {
            var t = (double)i / sampleRate;
            var envelope = Math.Min(1, Math.Min(t, seconds - t) / 0.005);
            samples[i] = (float)(0.25 * envelope * Math.Sin(2 * Math.PI * hz * t));
        }

        return new AudioClip(key, samples, sampleRate);
    }
}
