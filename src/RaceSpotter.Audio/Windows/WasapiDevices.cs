using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using static RaceSpotter.Audio.Windows.WasapiNative;

namespace RaceSpotter.Audio.Windows;

/// <summary>Dispositivos de saída ativos pelo enumerador do Windows (MMDevice API).</summary>
/// <remarks>Fora do caminho crítico: chamado pela UI e pela checagem periódica da saída.</remarks>
[SupportedOSPlatform("windows")]
public sealed class WasapiDevices : IAudioDeviceList
{
    private static readonly StrategyBasedComWrappers ComWrappers = new();

    public IReadOnlyList<AudioDevice> List()
    {
        Check(CoCreateInstance(ClsidMMDeviceEnumerator, 0, ClsCtxAll, IidMMDeviceEnumerator, out var enumeratorPtr));
        var enumerator = Wrap<IMMDeviceEnumerator>(enumeratorPtr);
        Check(enumerator.EnumAudioEndpoints(EDataFlowRender, DeviceStateActive, out var collection));
        Check(collection.GetCount(out var count));

        var devices = new List<AudioDevice>((int)count);
        for (uint i = 0; i < count; i++)
        {
            Check(collection.Item(i, out var device));
            Check(device.GetId(out var idPtr));
            string id;
            try
            {
                id = Marshal.PtrToStringUni(idPtr) ?? string.Empty;
            }
            finally
            {
                Marshal.FreeCoTaskMem(idPtr);
            }

            devices.Add(new AudioDevice(id, FriendlyName(device) ?? id));
        }

        return devices;
    }

    private static string? FriendlyName(IMMDevice device)
    {
        if (device.OpenPropertyStore(StgmRead, out var properties) < 0)
        {
            return null;
        }

        if (properties.GetValue(DeviceFriendlyName, out var value) < 0)
        {
            return null;
        }

        try
        {
            return value.Type == VtLpwstr ? Marshal.PtrToStringUni(value.Value) : null;
        }
        finally
        {
            PropVariantClear(ref value);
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
        if (hresult < 0)
        {
            Marshal.ThrowExceptionForHR(hresult);
        }
    }
}
