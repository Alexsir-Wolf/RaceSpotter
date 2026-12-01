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
/// <item>Uma fala de prioridade maior ou igual à atual que seja do spotter interrompe com um fade de 3 ms (sem estalo).</item>
/// <item>Falas normais esperam numa fila curta.</item>
/// <item>A fala interrompida é descartada, porque informação de spotter velha não serve.</item>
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

    private int _sampleRate = 48_000;
    private int _channels = 2;
    private int _fadeSamples = 144;

    private PlayCommand _current;
    private int _position;
    private int _fadeRemaining;
    private PlayCommand _next;
    private bool _hasNext;

    private volatile float _volume = 1f;
    private volatile RadioSettings _radioSettings = RadioSettings.Default;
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

    /// <summary>Tempo entre o último <see cref="TryPlay"/> atendido e o início do seu render. Não inclui o buffer do dispositivo.</summary>
    public TimeSpan LastStartLatency => Stopwatch.GetElapsedTime(0, Volatile.Read(ref _lastStartLatencyTicks));

    /// <summary>Quantas falas começaram a tocar.</summary>
    public long PlayedCount => Volatile.Read(ref _playedCount);

    /// <summary>Há fala tocando ou esperando (visão da thread de áudio).</summary>
    public bool IsBusy => _current.Clip is not null || _pendingCount > 0;

    /// <summary>
    /// Pede para tocar <paramref name="clip"/>. Somente uma thread produtora deve chamar.
    /// O clipe precisa estar na taxa do dispositivo (ver <see cref="AudioClip.ResampleTo"/>).
    /// </summary>
    public bool TryPlay(AudioClip clip, VoicePriority priority, bool applyRadio)
    {
        ArgumentNullException.ThrowIfNull(clip);
        return _commands.TryEnqueue(new PlayCommand(clip, priority, applyRadio, Stopwatch.GetTimestamp()));
    }

    public void Prepare(int sampleRate, int channels)
    {
        _sampleRate = sampleRate;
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
            var idle = _current.Clip is null;
            if (idle)
            {
                Start(command);
            }
            else if (command.Priority == VoicePriority.Spotter && command.Priority >= _current.Priority)
            {
                // Interrompe com fade curto; a próxima fala entra quando o fade terminar.
                _next = command;
                _hasNext = true;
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
            _current = default;
            if (_pendingCount > 0)
            {
                var pending = _pending[_pendingHead];
                _pending[_pendingHead] = default;
                _pendingHead = (_pendingHead + 1) % PendingCapacity;
                _pendingCount--;
                Start(pending);
            }
        }

        return value;
    }

    private void Start(in PlayCommand command)
    {
        _current = command;
        _position = 0;
        _radio.Reset();
        Volatile.Write(ref _lastStartLatencyTicks, Stopwatch.GetTimestamp() - command.EnqueuedTimestamp);
        Interlocked.Increment(ref _playedCount);
    }

    private readonly record struct PlayCommand(AudioClip? Clip, VoicePriority Priority, bool ApplyRadio, long EnqueuedTimestamp);
}
