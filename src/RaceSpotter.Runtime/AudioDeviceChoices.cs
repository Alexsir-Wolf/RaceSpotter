using RaceSpotter.Audio;

namespace RaceSpotter.Runtime;

/// <summary>Tipo de cada opção do seletor de saída.</summary>
public enum AudioChoiceKind
{
    /// <summary>Padrão do Windows (sem id salvo).</summary>
    WindowsDefault,

    /// <summary>Um dispositivo conectado.</summary>
    Device,

    /// <summary>O dispositivo escolhido, que não está conectado agora.</summary>
    Disconnected,
}

/// <summary>Uma opção do seletor de saída.</summary>
public sealed record AudioDeviceChoice(AudioChoiceKind Kind, string? Id, string? Name);

/// <summary>
/// Opções do seletor de dispositivo de saída na página Áudio e rádio (UI-06.dispositivo, RN-29): o padrão do Windows
/// primeiro, depois os dispositivos conectados e, se o escolhido sumiu, ele mesmo como desconectado.
/// </summary>
public sealed record AudioDeviceChoices(IReadOnlyList<AudioDeviceChoice> Items, int Selected, bool ShowSelector)
{
    public static AudioDeviceChoices For(IReadOnlyList<AudioDevice> devices, string? chosenId)
    {
        ArgumentNullException.ThrowIfNull(devices);
        var items = new List<AudioDeviceChoice> { new(AudioChoiceKind.WindowsDefault, null, null) };
        var selected = 0;
        foreach (var device in devices)
        {
            if (device.Id == chosenId)
            {
                selected = items.Count;
            }

            items.Add(new AudioDeviceChoice(AudioChoiceKind.Device, device.Id, device.Name));
        }

        if (chosenId is not null && selected == 0)
        {
            selected = items.Count;
            items.Add(new AudioDeviceChoice(AudioChoiceKind.Disconnected, chosenId, null));
        }

        // Com um dispositivo só não há o que escolher, a menos que haja uma escolha salva para desfazer.
        return new AudioDeviceChoices(items, selected, devices.Count > 1 || chosenId is not null);
    }
}
