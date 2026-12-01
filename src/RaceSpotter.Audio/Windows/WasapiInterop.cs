using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

// Interop mínimo do WASAPI com COM gerado em compilação (compatível com NativeAOT). Ver docs/architecture/adrs/ADR-004-saida-de-audio-wasapi.md.
// A ordem dos métodos espelha a vtable das interfaces do Windows SDK (mmdeviceapi.h, audioclient.h);
// métodos após o último usado foram omitidos.
namespace RaceSpotter.Audio.Windows;

[GeneratedComInterface]
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
internal partial interface IMMDeviceEnumerator
{
    [PreserveSig]
    int EnumAudioEndpoints(int dataFlow, int stateMask, out nint devices);

    [PreserveSig]
    int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
}

[GeneratedComInterface]
[Guid("D666063F-1587-4E43-81F1-B948E807363F")]
internal partial interface IMMDevice
{
    [PreserveSig]
    int Activate(in Guid iid, uint clsCtx, nint activationParams, out nint instance);
}

[GeneratedComInterface]
[Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2")]
internal partial interface IAudioClient
{
    [PreserveSig]
    int Initialize(int shareMode, uint streamFlags, long bufferDuration, long periodicity, nint format, nint audioSessionGuid);

    [PreserveSig]
    int GetBufferSize(out uint frames);

    [PreserveSig]
    int GetStreamLatency(out long latency);

    [PreserveSig]
    int GetCurrentPadding(out uint frames);

    [PreserveSig]
    int IsFormatSupported(int shareMode, nint format, out nint closestMatch);

    [PreserveSig]
    int GetMixFormat(out nint format);

    [PreserveSig]
    int GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);

    [PreserveSig]
    int Start();

    [PreserveSig]
    int Stop();

    [PreserveSig]
    int Reset();

    [PreserveSig]
    int SetEventHandle(nint eventHandle);

    [PreserveSig]
    int GetService(in Guid iid, out nint service);
}

[GeneratedComInterface]
[Guid("726778CD-F60A-4EDA-82DE-E47610CD78AA")]
internal partial interface IAudioClient2 : IAudioClient
{
    [PreserveSig]
    int IsOffloadCapable(int category, out int offloadCapable);

    [PreserveSig]
    int SetClientProperties(nint properties);

    [PreserveSig]
    int GetBufferSizeLimits(nint format, int eventDriven, out long minBufferDuration, out long maxBufferDuration);
}

/// <summary>Windows 10+: permite períodos menores que o padrão em shared mode.</summary>
[GeneratedComInterface]
[Guid("7ED4EE07-8E67-4CD4-8C1A-2B7A5987AD42")]
internal partial interface IAudioClient3 : IAudioClient2
{
    [PreserveSig]
    int GetSharedModeEnginePeriod(nint format, out uint defaultPeriodFrames, out uint fundamentalPeriodFrames, out uint minPeriodFrames, out uint maxPeriodFrames);

    [PreserveSig]
    int GetCurrentSharedModeEnginePeriod(out nint format, out uint currentPeriodFrames);

    [PreserveSig]
    int InitializeSharedAudioStream(uint streamFlags, uint periodInFrames, nint format, nint audioSessionGuid);
}

[GeneratedComInterface]
[Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2")]
internal partial interface IAudioRenderClient
{
    [PreserveSig]
    int GetBuffer(uint frames, out nint data);

    [PreserveSig]
    int ReleaseBuffer(uint frames, uint flags);
}

/// <summary>WAVEFORMATEX seguido dos campos de WAVEFORMATEXTENSIBLE.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct WaveFormatExtensible
{
    public ushort FormatTag;
    public ushort Channels;
    public uint SamplesPerSec;
    public uint AvgBytesPerSec;
    public ushort BlockAlign;
    public ushort BitsPerSample;
    public ushort ExtraSize;
    public ushort ValidBitsPerSample;
    public uint ChannelMask;
    public Guid SubFormat;
}

internal static partial class WasapiNative
{
    public const int EDataFlowRender = 0;
    public const int ERoleConsole = 0;
    public const int ShareModeShared = 0;
    public const uint ClsCtxAll = 0x17;
    public const uint StreamFlagsEventCallback = 0x0004_0000;
    public const uint CoInitMultithreaded = 0;
    public const ushort WaveFormatIeeeFloat = 3;
    public const ushort WaveFormatExtensibleTag = 0xFFFE;
    public const uint BufferFlagsSilent = 2;

    public static readonly Guid ClsidMMDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    public static readonly Guid IidMMDeviceEnumerator = new("A95664D2-9614-4F35-A746-DE8DB63617E6");
    public static readonly Guid IidAudioClient = new("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2");
    public static readonly Guid IidAudioClient3 = new("7ED4EE07-8E67-4CD4-8C1A-2B7A5987AD42");
    public static readonly Guid IidAudioRenderClient = new("F294ACFC-3146-4483-A7BF-ADDCA7C260E2");
    public static readonly Guid SubTypeIeeeFloat = new("00000003-0000-0010-8000-00AA00389B71");

    [LibraryImport("ole32.dll")]
    public static partial int CoInitializeEx(nint reserved, uint coInit);

    [LibraryImport("ole32.dll")]
    public static partial void CoUninitialize();

    [LibraryImport("ole32.dll")]
    public static partial int CoCreateInstance(in Guid clsid, nint outer, uint clsContext, in Guid iid, out nint instance);

    [LibraryImport("avrt.dll", EntryPoint = "AvSetMmThreadCharacteristicsW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint AvSetMmThreadCharacteristics(string taskName, ref uint taskIndex);

    [LibraryImport("avrt.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AvRevertMmThreadCharacteristics(nint handle);
}
