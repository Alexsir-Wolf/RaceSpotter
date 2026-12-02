using RaceSpotter.Audio;

namespace RaceSpotter.Runtime.Tests;

/// <summary>Opções do seletor de saída na página Áudio e rádio (UI-06.dispositivo, RN-29).</summary>
public sealed class AudioDeviceChoicesTests
{
    private static readonly AudioDevice Speakers = new("{speakers}", "Alto-falantes");
    private static readonly AudioDevice Headset = new("{headset}", "Headset");

    [Fact]
    public void CA_30_padrao_do_windows_vem_primeiro_e_depois_os_dispositivos()
    {
        var choices = AudioDeviceChoices.For([Speakers, Headset], null);

        Assert.Equal(
            [
                new AudioDeviceChoice(AudioChoiceKind.WindowsDefault, null, null),
                new AudioDeviceChoice(AudioChoiceKind.Device, Speakers.Id, Speakers.Name),
                new AudioDeviceChoice(AudioChoiceKind.Device, Headset.Id, Headset.Name),
            ],
            choices.Items);
        Assert.Equal(0, choices.Selected);
        Assert.True(choices.ShowSelector);
    }

    [Fact]
    public void CA_30_dispositivo_escolhido_fica_selecionado()
    {
        var choices = AudioDeviceChoices.For([Speakers, Headset], Headset.Id);

        Assert.Equal(2, choices.Selected);
        Assert.Equal(Headset.Id, choices.Items[choices.Selected].Id);
        Assert.Equal(3, choices.Items.Count);
    }

    [Fact]
    public void Dispositivo_escolhido_desconectado_aparece_como_desconectado_e_selecionado()
    {
        var choices = AudioDeviceChoices.For([Speakers], Headset.Id);

        Assert.Equal(3, choices.Items.Count);
        Assert.Equal(new AudioDeviceChoice(AudioChoiceKind.Disconnected, Headset.Id, null), choices.Items[2]);
        Assert.Equal(2, choices.Selected);
        Assert.True(choices.ShowSelector);
    }

    [Fact]
    public void Um_dispositivo_so_sem_escolha_salva_nao_mostra_o_seletor()
    {
        Assert.False(AudioDeviceChoices.For([Speakers], null).ShowSelector);
        Assert.False(AudioDeviceChoices.For([], null).ShowSelector);
    }

    [Fact]
    public void Um_dispositivo_so_com_escolha_salva_mostra_o_seletor_para_desfazer()
    {
        var choices = AudioDeviceChoices.For([Speakers], Speakers.Id);

        Assert.True(choices.ShowSelector);
        Assert.Equal(1, choices.Selected);
        Assert.Equal(2, choices.Items.Count);
    }
}
