using RaceSpotter.Localization;
using RaceSpotter.Runtime;
using RaceSpotter.Telemetry;

namespace RaceSpotter.Runtime.Tests;

[Collection(UiTextCollection.Name)]
public class StatusTextTests
{
    public StatusTextTests()
    {
        // O idioma é global: esta coleção roda sem paralelismo com quem o troca (UiTextTests).
        UiText.Language = "pt-BR";
    }

    private static string Name(GameId game) => game.ToString();

    private static ServiceStatus Status(
        GameId game = GameId.None,
        bool connected = false,
        int fps = 0,
        DateTime? pausedUntil = null,
        GameId incompatible = GameId.None) =>
        new(game, connected, fps, 0, 0, SpotterEnabled: true, pausedUntil, VoicePackName: null, AudioError: null, incompatible);

    [Fact]
    public void CA_21_layout_incompativel_tem_prioridade_no_status()
    {
        var status = Status(pausedUntil: DateTime.Now.AddMinutes(5), incompatible: GameId.LeMansUltimate);

        Assert.Equal(
            "LeMansUltimate: versão do jogo incompatível. Verifique se há atualização do RaceSpotter.",
            StatusText.Line(status, Name, withRate: true));
    }

    [Fact]
    public void Conectado_mostra_a_frequencia_so_no_painel()
    {
        var status = Status(GameId.LeMansUltimate, connected: true, fps: 51);

        Assert.Equal("Conectado ao LeMansUltimate · 51 Hz", StatusText.Line(status, Name, withRate: true));
        Assert.Equal("Conectado ao LeMansUltimate", StatusText.Line(status, Name, withRate: false));
    }

    [Fact]
    public void Sem_jogo_mostra_aguardando()
    {
        Assert.Equal("Aguardando um jogo", StatusText.Line(Status(), Name, withRate: true));
    }

    [Fact]
    public void Textos_de_status_existem_nos_dois_idiomas()
    {
        Assert.DoesNotContain("status.incompatible", UiText.MissingKeys("en"));
    }
}
