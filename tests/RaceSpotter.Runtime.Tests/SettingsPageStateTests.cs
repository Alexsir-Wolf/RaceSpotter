using RaceSpotter.Telemetry;

namespace RaceSpotter.Runtime.Tests;

/// <summary>Seletor de perfil e atualização das páginas abertas (T-30, UI-04.perfil, UI-06.dispositivoRemovido).</summary>
public sealed class SettingsPageStateTests
{
    private static readonly GameId[] Games = [GameId.LeMansUltimate, GameId.Automobilista2, GameId.AssettoCorsaCompetizione, GameId.IRacing];

    [Fact]
    public void CA_29_seletor_marca_os_jogos_sem_adaptador_e_o_conectado()
    {
        var choices = ProfileChoice.For(Games, [GameId.LeMansUltimate], GameId.LeMansUltimate);

        Assert.Equal(
            [
                new ProfileChoice(GameId.LeMansUltimate, Available: true, Connected: true),
                new ProfileChoice(GameId.Automobilista2, Available: false, Connected: false),
                new ProfileChoice(GameId.AssettoCorsaCompetizione, Available: false, Connected: false),
                new ProfileChoice(GameId.IRacing, Available: false, Connected: false),
            ],
            choices);
    }

    [Fact]
    public void Sem_jogo_conectado_nenhuma_opcao_e_a_conectada()
    {
        var choices = ProfileChoice.For(Games, [GameId.LeMansUltimate, GameId.IRacing], GameId.None);

        Assert.All(choices, c => Assert.False(c.Connected));
        Assert.Equal([true, false, false, true], choices.Select(c => c.Available));
    }

    [Fact]
    public void CA_29_pagina_spotter_remonta_quando_o_jogo_conectado_muda()
    {
        var shown = new SettingsPageState(GameId.None, AudioDeviceMissing: false);

        Assert.True(new SettingsPageState(GameId.LeMansUltimate, false).ChangesSpotterPage(shown));
        Assert.False(new SettingsPageState(GameId.None, false).ChangesSpotterPage(shown));
        Assert.False(new SettingsPageState(GameId.None, true).ChangesSpotterPage(shown));
    }

    [Fact]
    public void CA_30_pagina_de_audio_remonta_quando_o_dispositivo_some_ou_volta()
    {
        var shown = new SettingsPageState(GameId.None, AudioDeviceMissing: false);

        Assert.True(new SettingsPageState(GameId.None, true).ChangesAudioPage(shown));
        Assert.True(shown.ChangesAudioPage(new SettingsPageState(GameId.None, true)));
        Assert.False(new SettingsPageState(GameId.LeMansUltimate, false).ChangesAudioPage(shown));
    }
}
