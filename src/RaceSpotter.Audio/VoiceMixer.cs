using System.Diagnostics;

namespace RaceSpotter.Audio;

/// <summary>Prioridade de uma fala.</summary>
public enum VoicePriority : byte
{
    /// <summary>Mensagens comuns: esperam a fala atual terminar.</summary>
    Normal = 0,

    /// <summary>Spotter: interrompe qualquer fala, inclusive outro aviso do spotter já desatualizado.</summary>
    Spotter = 1,
}

/// <summary>Quem consome o áudio gerado (a saída do dispositivo).</summary>
public interface IAudioRenderer
{
    /// <summary>Chamado uma vez antes do primeiro <see cref="Render"/>, com o formato do dispositivo.</summary>
    void Prepare(int sampleRate, int channels);

    /// <summary>Preenche <paramref name="interleaved"/> (float, canais intercalados). Roda na thread de áudio: não pode bloquear nem alocar.</summary>
    void Render(Span<float> interleaved);
}

/// <summary>
/// Mixer de um canal de voz. A thread de telemetria chama <see cref="TryPlay"/> e a thread de áudio chama
/// <see cref="Render"/>. Os dois lados se comunicam por uma fila sem trava, sem alocar.
/// </summary>
/// <remarks>
/// <para>Regras de interrupção:</para>
/// <list type="bullet">
/// <item>O spotter interrompe qualquer fala com um fade de 3 ms (sem estalo).</item>
/// <item>Um aviso novo do spotter substitui o anterior, porque informação de spotter velha não serve.</item>
/// <item>Falas normais esperam numa fila curta.</item>
/// </list>
/// <para>Bipes de rádio:</para>
/// <list type="bullet">
/// <item>O bipe de abertura toca antes de uma fala normal quando o canal estava fechado.</item>
/// <item>O spotter nunca espera o bipe de abertura, para não atrasar o aviso.</item>
/// <item>O bipe de fechamento toca quando não há mais nada para falar.</item>
/// </list>
/// </remarks>
public sealed class VoiceMixer : IAudioRenderer
{
    private const int PendingCapacity = 8;
    private const float FadeSeconds = 0.003f;

    private readonly SpscQueue<PlayCommand> _commands = new(64);
    private readonly PlayCommand[] _pending = new PlayCommand[PendingCapacity];
    private readonly RadioEffect _radio = new();
    private int _pendingHead;
    private int _pendingCount;

    private int _channels = 2;
    private int _fadeSamples = 144;

    private PlayCommand _current;
    private int _position;
    private int _fadeRemaining;
    private PlayCommand _next;
    private bool _hasNext;
    private PlayCommand _afterBeep;
    private bool _hasAfterBeep;

    private volatile float _volume = 1f;
    private volatile RadioSettings _radioSettings = RadioSettings.Default;
    private volatile AudioClip? _startBeep;
    private volatile AudioClip? _endBeep;
    private long _lastStartLatencyTicks;
    private long _playedCount;

    /// <summary>Volume geral de 0 a 1 (pode ser trocado de qualquer thread).</summary>
    public float Volume
    {
        get => _volume;
        set => _volume = Math.Clamp(value, 0f, 1f);
    }

    /// <summary>Parâmetros do efeito de rádio (troca atômica).</summary>
    public RadioSettings Radio
    {
        get => _radioSettings;
        set => _radioSettings = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Bipe de abertura do rádio, ou <c>null</c> para desligar. Na taxa do dispositivo.</summary>
    public AudioClip? StartBeep
    {
        get => _startBeep;
        set => _startBeep = value;
    }

    /// <summary>Bipe de fechamento do rádio, ou <c>null</c> para desligar. Na taxa do dispositivo.</summary>
    public AudioClip? EndBeep
    {
        get => _endBeep;
        set => _endBeep = value;
    }

    /// <summary>Tempo entre o último <see cref="TryPlay"/> atendido e o início do seu render. Não inclui o buffer do dispositivo.</summary>
    public TimeSpan LastStartLatency => Stopwatch.GetElapsedTime(0, Volatile.Read(ref _lastStartLatencyTicks));

    /// <summary>Quantas falas começaram a tocar (sem contar os bipes).</summary>
    public long PlayedCount => Volatile.Read(ref _playedCount);

    /// <summary>
    /// Pede para tocar <paramref name="clip"/>. Somente uma thread produtora deve chamar.
    /// O clipe precisa estar na taxa do dispositivo (ver <see cref="AudioClip.ResampleTo"/>).
    /// </summary>
    public bool TryPlay(AudioClip clip, VoicePriority priority, bool applyRadio)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return _commands.TryEnqueue(new PlayCommand(clip, priority, applyRadio, Stopwatch.GetTimestamp(), Beep.None));
    }

    public void Prepare(int sampleRate, int channels)
    {
        _channels = Math.Max(1, channels);
        _fadeSamples = Math.Max(1, (int)(FadeSeconds * sampleRate));
        _radio.Prepare(sampleRate);
    }

    public void Render(Span<float> interleaved)
    {
        DrainCommands();

        var volume = _volume;
        var radio = _radioSettings;
        var channels = _channels;
        var frames = interleaved.Length / channels;

        for (var frame = 0; frame < frames; frame++)
        {
            var sample = NextSample(radio) * volume;
            var offset = frame * channels;
            for (var c = 0; c < channels; c++)
            {
                interleaved[offset + c] = sample;
            }
        }
    }

    private void DrainCommands()
    {
        while (_commands.TryDequeue(out var command))
        {
            if (_current.Clip is null)
            {
                Open(command);
            }
            else if (_current.Beep == Beep.End)
            {
                // O canal ainda está aberto: corta o bipe de fechamento e fala direto.
                Start(command);
            }
            else if (command.Priority == VoicePriority.Spotter)
            {
                // Interrompe com fade curto; a fala nova entra quando o fade terminar.
                _next = command;
                _hasNext = true;
                _hasAfterBeep = false;
                _fadeRemaining = _fadeSamples;
            }
            else if (_pendingCount < PendingCapacity)
            {
                _pending[(_pendingHead + _pendingCount) % PendingCapacity] = command;
                _pendingCount++;
            }
        }
    }

    private float NextSample(RadioSettings radio)
    {
        var clip = _current.Clip;
        if (clip is null)
        {
            return 0f;
        }

        var raw = clip.Samples[_position++];
        var value = _current.ApplyRadio ? _radio.Process(raw, radio) : raw;

        if (_hasNext)
        {
            value *= (float)_fadeRemaining / _fadeSamples;
            if (--_fadeRemaining <= 0)
            {
                _hasNext = false;
                Start(_next);
                _next = default;
                return value;
            }
        }

        if (_position >= clip.Samples.Length)
        {
            Advance();
        }

        return value;
    }

    /// <summary>O clipe atual terminou: decide o que vem depois.</summary>
    private void Advance()
    {
        var finished = _current;
        _current = default;

        if (finished.Beep == Beep.Start && _hasAfterBeep)
        {
            _hasAfterBeep = false;
            Start(_afterBeep);
            _afterBeep = default;
        }
        else if (_pendingCount > 0)
        {
            var pending = _pending[_pendingHead];
            _pending[_pendingHead] = default;
            _pendingHead = (_pendingHead + 1) % PendingCapacity;
            _pendingCount--;
            Start(pending);
        }
        else if (finished.Beep == Beep.None && _endBeep is { } endBeep)
        {
            StartBeepClip(endBeep, Beep.End);
        }
    }

    /// <summary>Canal fechado e chega uma fala: abre com bipe, exceto para o spotter.</summary>
    private void Open(in PlayCommand command)
    {
        if (command.Priority == VoicePriority.Normal && _startBeep is { } startBeep)
        {
            _afterBeep = command;
            _hasAfterBeep = true;
            StartBeepClip(startBeep, Beep.Start);
        }
        else
        {
            Start(command);
        }
    }

    private void Start(in PlayCommand command)
    {
        _current = command;
        _position = 0;
        _radio.Reset();
        Volatile.Write(ref _lastStartLatencyTicks, Stopwatch.GetTimestamp() - command.EnqueuedTimestamp);
        Interlocked.Increment(ref _playedCount);
    }

    private void StartBeepClip(AudioClip clip, Beep kind)
    {
        _current = new PlayCommand(clip, VoicePriority.Normal, ApplyRadio: false, 0, kind);
        _position = 0;
    }

    private enum Beep : byte
    {
        None,
        Start,
        End,
    }

    private readonly record struct PlayCommand(AudioClip? Clip, VoicePriority Priority, bool ApplyRadio, long EnqueuedTimestamp, Beep Beep);
}
