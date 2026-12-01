using RaceSpotter.Localization;
using RaceSpotter.Runtime;
using RaceSpotter.Telemetry;

namespace RaceSpotter.Runtime.Tests;

public class StatusTextTests
{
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
            UiText.Format("status.incompatible", nameof(GameId.LeMansUltimate)),
            StatusText.Line(status, Name, withRate: true));
    }

    [Fact]
    public void Conectado_mostra_a_frequencia_so_no_painel()
    {
        var status = Status(GameId.LeMansUltimate, connected: true, fps: 51);
        var connected = UiText.Format("status.connected", nameof(GameId.LeMansUltimate));

        Assert.Equal($"{connected} · {UiText.Format("status.rate", 51)}", StatusText.Line(status, Name, withRate: true));
        Assert.Equal(connected, StatusText.Line(status, Name, withRate: false));
    }

    [Fact]
    public void Sem_jogo_mostra_aguardando()
    {
        Assert.Equal(UiText.Get("status.waiting"), StatusText.Line(Status(), Name, withRate: true));
    }

    [Fact]
    public void Textos_de_status_existem_nos_dois_idiomas()
    {
        Assert.DoesNotContain("status.incompatible", UiText.MissingKeys("en"));
    }
}
