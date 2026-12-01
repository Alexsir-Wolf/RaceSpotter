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
    GameId IncompatibleGame = GameId.None);

/// <summary>
/// Pipeline em tempo real (T054): detecta o jogo, lê a telemetria numa thread própria, roda o motor e entrega
/// as falas ao mixer. A UI só lê <see cref="Status"/> e envia comandos.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class SpotterService : IDisposable
{
    private const int HistorySize = 32;

    /// <summary>Depois de um layout incompatível na leitura, espera este tempo antes de tentar o jogo de novo.</summary>
    private static readonly TimeSpan IncompatibleRetry = TimeSpan.FromSeconds(30);

    private readonly VoiceMixer _mixer = new();
    private readonly SpotterEngine _engine = new();
    private readonly GameDetector _detector = new();
    private readonly SpokenCall[] _history = new SpokenCall[HistorySize];
    private readonly Lock _historyLock = new();
    private readonly Phrase?[] _phraseByCall = new Phrase?[Enum.GetValues<SpotterCall>().Length];

    private WasapiOutput? _output;
    private Thread? _thread;
    private volatile bool _running;
    private volatile AppSettings _settings;
    private volatile PhraseTable? _phrases;
    private volatile string? _packName;
    private int _historyCount;
    private int _fps;
    private volatile GameId _game;
    private volatile bool _connected;
    private volatile GameId _incompatibleGame;
    private long _pausedUntilTicks;
    private AudioClip? _openBeep;
    private AudioClip? _closeBeep;

    public SpotterService(AppSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    /// <summary>Pacotes de voz instalados, carregados em segundo plano.</summary>
    public IReadOnlyList<VoicePack> Packs { get; private set; } = [];

    public string? AudioError { get; private set; }

    /// <summary>Os pacotes terminaram de carregar (disparado numa thread de segundo plano).</summary>
    public event Action? PacksLoaded;

    public ServiceStatus Status => new(
        _game,
        _connected,
        Volatile.Read(ref _fps),
        _engine.AnnouncedLeft,
        _engine.AnnouncedRight,
        _settings.SpotterEnabled,
        PausedUntil,
        _packName,
        AudioError,
        _incompatibleGame);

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

        try
        {
            _output = new WasapiOutput(_mixer);
            var info = _output.Start();
            _openBeep = RadioBeeps.Open(info.SampleRate);
            _closeBeep = RadioBeeps.Close(info.SampleRate);
            _ = Task.Run(() => LoadPacks(info.SampleRate));
        }
        catch (InvalidOperationException ex)
        {
            AudioError = ex.InnerException?.Message ?? ex.Message;
            _output?.Dispose();
            _output = null;
        }

        Apply(_settings);
        _running = true;
        _thread = new Thread(TelemetryLoop) { IsBackground = true, Name = "RaceSpotter telemetria", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    /// <summary>Aplica novas configurações em tempo real (troca atômica de referências).</summary>
    public void Apply(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _engine.Options = settings.ToSpotterOptions();
        _mixer.Volume = (float)settings.Volume;
        _mixer.Radio = settings.ToRadioSettings();
        _mixer.StartBeep = settings.StartBeep ? _openBeep : null;
        _mixer.EndBeep = settings.EndBeep ? _closeBeep : null;
        RebuildPhrases();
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
        _output?.Dispose();
    }

    private void LoadPacks(int sampleRate)
    {
        var packs = new List<VoicePack>();
        foreach (var folder in PackFolders.Where(Directory.Exists))
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*.rspack"))
            {
                try
                {
                    packs.Add(VoicePack.Load(file, sampleRate));
                }
                catch (Exception ex) when (ex is InvalidDataException or IOException)
                {
                    Trace.TraceWarning($"Pacote ignorado ({file}): {ex.Message}");
                }
            }
        }

        Packs = packs;
        RebuildPhrases();
        PacksLoaded?.Invoke();
    }

    private void RebuildPhrases()
    {
        var packs = Packs;
        if (packs.Count == 0)
        {
            return;
        }

        var settings = _settings;
        var primary = packs.FirstOrDefault(p => p.Manifest.Id == settings.VoicePackId)
            ?? packs.FirstOrDefault(p => p.Manifest.Locale.Equals(settings.UiLanguage, StringComparison.OrdinalIgnoreCase))
            ?? packs[0];

        var table = PhraseTable.Build(PhraseCatalog.Spotter.Keys, primary, packs);
        foreach (var call in Enum.GetValues<SpotterCall>())
        {
            var key = CallPhrases.KeyFor(call, settings.OvalMode, settings.OvalInsideIsLeft, settings.ThreeWideCalls);
            _phraseByCall[(int)call] = key is not null && table.TryGet(key, out var phrase) ? phrase : null;
        }

        _phrases = table;
        _packName = primary.Manifest.Name;
    }

    private void TelemetryLoop()
    {
        var frame = new TelemetryFrame();
        var sources = TelemetrySources.Supported.ToDictionary(g => g, TelemetrySources.Create);
        ITelemetrySource? source = null;
        var clock = Stopwatch.StartNew();
        var nextConnectAttempt = TimeSpan.Zero;
        var nextLivenessCheck = TimeSpan.Zero;
        var lastData = TimeSpan.Zero;
        var secondStart = TimeSpan.Zero;
        var framesThisSecond = 0;

        while (_running)
        {
            if (source is null)
            {
                // Conectar = tentar abrir a memória do jogo: custa microssegundos e já diz se ele está aberto,
                // sem enumerar os processos do sistema (que pesava no consumo ocioso).
                Volatile.Write(ref _fps, 0);
                if (clock.Elapsed >= nextConnectAttempt)
                {
                    nextConnectAttempt = clock.Elapsed + TimeSpan.FromSeconds(1);
                    source = TryConnectAny(sources);
                    if (source is not null)
                    {
                        _game = source.Game;
                        _connected = true;
                        lastData = clock.Elapsed;
                        _engine.Reset();
                        GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
                    }
                }

                if (source is null)
                {
                    Thread.Sleep(200);
                    continue;
                }
            }

            if (!IsEnabled(source.Game))
            {
                source = Disconnect(source);
                continue;
            }

            source.WaitForData(TimeSpan.FromMilliseconds(100));
            var result = source.Read(frame);
            if (result is ReadResult.NotConnected or ReadResult.LayoutMismatch)
            {
                if (result == ReadResult.LayoutMismatch)
                {
                    // Não ler dados de outra versão (RN-23): avisa e só tenta esse jogo de novo mais tarde.
                    _incompatibleGame = source.Game;
                    nextConnectAttempt = clock.Elapsed + IncompatibleRetry;
                }

                source = Disconnect(source);
                continue;
            }

            if (result == ReadResult.NewData)
            {
                if (_incompatibleGame != GameId.None)
                {
                    _incompatibleGame = GameId.None;
                }

                lastData = clock.Elapsed;
                framesThisSecond++;
                var call = _engine.Update(frame);
                if (call != SpotterCall.None)
                {
                    Speak(call);
                }
            }
            else if (clock.Elapsed - lastData > TimeSpan.FromSeconds(5) && clock.Elapsed >= nextLivenessCheck)
            {
                // Sem dados há 5 s: menu/pausa ou jogo fechado? Só aqui vale enumerar processos.
                nextLivenessCheck = clock.Elapsed + TimeSpan.FromSeconds(5);
                if (_detector.Detect() != source.Game)
                {
                    source = Disconnect(source);
                    continue;
                }
            }

            if (clock.Elapsed - secondStart >= TimeSpan.FromSeconds(1))
            {
                Volatile.Write(ref _fps, framesThisSecond);
                framesThisSecond = 0;
                secondStart = clock.Elapsed;
            }
        }

        foreach (var item in sources.Values)
        {
            item?.Dispose();
        }
    }

    private ITelemetrySource? TryConnectAny(Dictionary<GameId, ITelemetrySource?> sources)
    {
        foreach (var (game, candidate) in sources)
        {
            if (candidate is null || !IsEnabled(game))
            {
                continue;
            }

            if (candidate.TryConnect())
            {
                return candidate;
            }

            if (candidate.IsLayoutIncompatible)
            {
                _incompatibleGame = game;
            }
            else if (_incompatibleGame == game)
            {
                // O jogo fechou: some o aviso.
                _incompatibleGame = GameId.None;
            }
        }

        return null;
    }

    private ITelemetrySource? Disconnect(ITelemetrySource source)
    {
        source.Disconnect();
        _connected = false;
        _game = GameId.None;
        _engine.Reset();
        GCSettings.LatencyMode = GCLatencyMode.Interactive;
        return null;
    }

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
