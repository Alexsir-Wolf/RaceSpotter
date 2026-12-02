using System.Runtime.Versioning;
using RaceSpotter.Audio;
using RaceSpotter.Audio.Windows;

namespace RaceSpotter.Runtime.Tests;

/// <summary>A saída criada pelo serviço usa o dispositivo escolhido (RN-29, CA-30).</summary>
[SupportedOSPlatform("windows")]
public sealed class SpotterServiceAudioTests
{
    [Theory]
    [InlineData("{headset}")]
    [InlineData(null)]
    public void CA_30_saida_do_servico_abre_no_dispositivo_pedido(string? deviceId)
    {
        using var output = SpotterService.CreateOutput(new VoiceMixer(), deviceId);

        var wasapi = Assert.IsType<WasapiOutput>(output);
        Assert.Equal(deviceId, wasapi.DeviceId);
        Assert.False(wasapi.IsFaulted);
    }
}
