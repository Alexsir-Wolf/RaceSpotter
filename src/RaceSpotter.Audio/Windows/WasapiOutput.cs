using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using static RaceSpotter.Audio.Windows.WasapiNative;

namespace RaceSpotter.Audio.Windows;

/// <summary>Formato e tempos negociados com o dispositivo.</summary>
public sealed record AudioOutputInfo(int SampleRate, int Channels, int BufferFrames, TimeSpan DevicePeriod, TimeSpan MinimumPeriod, TimeSpan StreamLatency)
{
    public TimeSpan BufferDuration => TimeSpan.FromSeconds((double)BufferFrames / SampleRate);
}

/// <summary>
/// Saída WASAPI em shared mode, orientada a evento, numa thread de render própria com MMCSS "Pro Audio".
/// Toda a parte COM roda nessa thread.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed unsafe class WasapiOutput : IDisposable
{
    private static readonly StrategyBasedComWrappers ComWrappers = new();
    private static readonly long RequestedBuffer = TimeSpan.FromMilliseconds(10).Ticks; // unidades de 100 ns

    private readonly IAudioRenderer _renderer;
    private readonly ManualResetEventSlim _ready = new();
    private Thread? _thread;
    private volatile bool _running;
    private Exception? _startError;

    public WasapiOutput(IAudioRenderer renderer)
    {
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
    }

    /// <summary>Formato negociado; disponível depois de <see cref="Start"/>.</summary>
    public AudioOutputInfo? Info { get; private set; }

    /// <summary>Tentar o modo de baixa latência (IAudioClient3, Windows 10+). Definir antes de <see cref="Start"/>.</summary>
    public bool LowLatency { get; init; } = true;

    /// <summary>O motor de áudio do Windows passou a rodar no período mínimo do dispositivo.</summary>
    public bool UsingLowLatency { get; private set; }

    /// <summary>Período em frames que o motor de áudio do Windows está usando (0 = desconhecido).</summary>
    public int EnginePeriodFrames { get; private set; }

    /// <summary>Erro que encerrou a reprodução, se houver.</summary>
    public Exception? Fault { get; private set; }

    /// <summary>Frames já entregues ao dispositivo e ainda não tocados, medidos no último ciclo.</summary>
    public int LastPaddingFrames { get; private set; }

    /// <summary>Abre o dispositivo padrão e começa a tocar. Lança se o dispositivo não puder ser aberto.</summary>
    public AudioOutputInfo Start()
    {
        if (_thread is not null)
        {
            throw new InvalidOperationException("A saída já foi iniciada.");
        }

        _running = true;
        _thread = new Thread(RenderThread) { IsBackground = true, Name = "RaceSpotter áudio", Priority = ThreadPriority.Highest };
        _thread.Start();
        _ready.Wait();

        if (_startError is not null)
        {
            _thread.Join();
            _thread = null;
            throw new InvalidOperationException("Não foi possível abrir a saída de áudio.", _startError);
        }

        return Info!;
    }

    public void Stop()
    {
        _running = false;
        _thread?.Join();
        _thread = null;
    }

    public void Dispose()
    {
        Stop();
        _ready.Dispose();
    }

    private void RenderThread()
    {
        Check(CoInitializeEx(0, CoInitMultithreaded));
        uint taskIndex = 0;
        var mmcss = AvSetMmThreadCharacteristics("Pro Audio", ref taskIndex);
        using var dataReady = new EventWaitHandle(false, EventResetMode.AutoReset);
        IAudioClient? client = null;
        IAudioRenderClient? render = null;

        try
        {
            (client, render) = Open(dataReady);
            _ready.Set();
            Loop(client, render, dataReady);
        }
        catch (Exception ex)
        {
            if (_ready.IsSet)
            {
                Fault = ex; // falha durante a reprodução: a camada Runtime decide reabrir.
            }
            else
            {
                _startError = ex;
                _ready.Set();
            }
        }
        finally
        {
            client?.Stop();
            if (mmcss != 0)
            {
                AvRevertMmThreadCharacteristics(mmcss);
            }

            CoUninitialize();
        }
    }

    private (IAudioClient Client, IAudioRenderClient Render) Open(EventWaitHandle dataReady)
    {
        Check(CoCreateInstance(ClsidMMDeviceEnumerator, 0, ClsCtxAll, IidMMDeviceEnumerator, out var enumeratorPtr));
        var enumerator = Wrap<IMMDeviceEnumerator>(enumeratorPtr);
        Check(enumerator.GetDefaultAudioEndpoint(EDataFlowRender, ERoleConsole, out var device));

        // Prefere IAudioClient3 (período mínimo do dispositivo); senão, o IAudioClient clássico.
        IAudioClient3? lowLatency = null;
        IAudioClient client;
        if (LowLatency && device.Activate(IidAudioClient3, ClsCtxAll, 0, out var client3Ptr) >= 0)
        {
            lowLatency = Wrap<IAudioClient3>(client3Ptr);
            client = lowLatency;
        }
        else
        {
            Check(device.Activate(IidAudioClient, ClsCtxAll, 0, out var clientPtr));
            client = Wrap<IAudioClient>(clientPtr);
        }

        Check(client.GetMixFormat(out var formatPtr));
        try
        {
            var format = (WaveFormatExtensible*)formatPtr;
            var isFloat = format->BitsPerSample == 32
                && (format->FormatTag == WaveFormatIeeeFloat
                    || (format->FormatTag == WaveFormatExtensibleTag && format->SubFormat == SubTypeIeeeFloat));
            if (!isFloat)
            {
                throw new NotSupportedException($"Formato do dispositivo não suportado (tag {format->FormatTag}, {format->BitsPerSample} bits).");
            }

            var initialized = false;
            if (lowLatency is not null
                && lowLatency.GetSharedModeEnginePeriod(formatPtr, out var defaultFrames, out _, out var minFrames, out _) >= 0
                && lowLatency.InitializeSharedAudioStream(StreamFlagsEventCallback, minFrames, formatPtr, 0) >= 0)
            {
                initialized = true;
                if (lowLatency.GetCurrentSharedModeEnginePeriod(out var currentFormat, out var currentFrames) >= 0)
                {
                    Marshal.FreeCoTaskMem(currentFormat);
                    EnginePeriodFrames = (int)currentFrames;

                    // Só conta como baixa latência se o motor realmente rodar abaixo do período padrão.
                    UsingLowLatency = currentFrames < defaultFrames;
                }
            }

            if (!initialized)
            {
                Check(client.Initialize(ShareModeShared, StreamFlagsEventCallback, RequestedBuffer, 0, formatPtr, 0));
            }
            Check(client.SetEventHandle(dataReady.SafeWaitHandle.DangerousGetHandle()));
            Check(client.GetBufferSize(out var bufferFrames));
            Check(client.GetDevicePeriod(out var defaultPeriod, out var minimumPeriod));
            Check(client.GetStreamLatency(out var latency));
            Check(client.GetService(IidAudioRenderClient, out var renderPtr));
            var render = Wrap<IAudioRenderClient>(renderPtr);

            Info = new AudioOutputInfo(
                (int)format->SamplesPerSec,
                format->Channels,
                (int)bufferFrames,
                TimeSpan.FromTicks(defaultPeriod),
                TimeSpan.FromTicks(minimumPeriod),
                TimeSpan.FromTicks(latency));
            _renderer.Prepare(Info.SampleRate, Info.Channels);

            // Começa com o buffer em silêncio para não tocar lixo.
            Check(render.GetBuffer(bufferFrames, out _));
            Check(render.ReleaseBuffer(bufferFrames, BufferFlagsSilent));
            Check(client.Start());
            return (client, render);
        }
        finally
        {
            Marshal.FreeCoTaskMem(formatPtr);
        }
    }

    private void Loop(IAudioClient client, IAudioRenderClient render, EventWaitHandle dataReady)
    {
        var info = Info!;
        while (_running)
        {
            if (!dataReady.WaitOne(200))
            {
                continue;
            }

            if (client.GetCurrentPadding(out var padding) < 0)
            {
                break; // dispositivo removido ou invalidado: a camada Runtime reabre a saída.
            }

            LastPaddingFrames = (int)padding;
            var available = info.BufferFrames - (int)padding;
            if (available <= 0 || render.GetBuffer((uint)available, out var data) < 0)
            {
                continue;
            }

            _renderer.Render(new Span<float>((void*)data, available * info.Channels));
            render.ReleaseBuffer((uint)available, 0);
        }
    }

    private static T Wrap<T>(nint pointer)
    {
        try
        {
            return (T)ComWrappers.GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.None);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }

    private static void Check(int hresult)
    {
        // S_FALSE (1) no CoInitializeEx significa "já inicializado": não é erro.
        if (hresult < 0)
        {
            Marshal.ThrowExceptionForHR(hresult);
        }
    }
}
