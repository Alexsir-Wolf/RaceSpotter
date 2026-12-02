namespace RaceSpotter.Audio;

/// <summary>Dispositivo de saída de áudio ativo: id do Windows e nome amigável.</summary>
public sealed record AudioDevice(string Id, string Name);

/// <summary>Lista os dispositivos de saída ativos (RN-29).</summary>
public interface IAudioDeviceList
{
    /// <summary>Dispositivos de saída conectados agora. Lança se a enumeração falhar.</summary>
    IReadOnlyList<AudioDevice> List();
}

/// <summary>Saída de áudio que toca o mixer num dispositivo.</summary>
public interface IAudioOutput : IDisposable
{
    /// <summary>
    /// Abre o dispositivo e começa a tocar. Lança <see cref="InvalidOperationException"/> se ele não puder ser aberto.
    /// </summary>
    AudioOutputInfo Start();

    /// <summary>A reprodução parou sozinha (ex.: dispositivo removido) e a saída precisa ser reaberta.</summary>
    bool IsFaulted { get; }
}

/// <summary>Formato e tempos negociados com o dispositivo.</summary>
public sealed record AudioOutputInfo(int SampleRate, int Channels, int BufferFrames, TimeSpan DevicePeriod, TimeSpan MinimumPeriod, TimeSpan StreamLatency)
{
    public TimeSpan BufferDuration => TimeSpan.FromSeconds((double)BufferFrames / SampleRate);
}
