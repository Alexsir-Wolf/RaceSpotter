using RaceSpotter.Core.Spotter;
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
        GameId incompatible = GameId.None,
        bool awaitingSession = false) =>
        new(game, connected, fps, 0, 0, SpotterEnabled: true, pausedUntil, VoicePackName: null, AudioError: null, incompatible, awaitingSession);

    [Fact]
    public void CA_20_jogo_no_menu_mostra_aguardando_sessao_sem_frequencia()
    {
        var status = Status(GameId.LeMansUltimate, connected: true, fps: 0, awaitingSession: true);

        Assert.Equal("Jogo aberto, aguardando sessão", StatusText.Line(status, Name, withRate: true));
        Assert.Equal("Jogo aberto, aguardando sessão", StatusText.Line(status, Name, withRate: false));
    }

    [Fact]
    public void CA_20_status_do_servico_leva_o_aguardando_sessao_do_loop_ate_o_texto()
    {
        var source = new FakeTelemetrySource { IsAwaitingSession = true };
        using var pump = new TelemetryPump(
            [(GameId.LeMansUltimate, source)], _ => true, () => GameId.LeMansUltimate, new SpotterEngine(), _ => { });
        pump.Step(TimeSpan.Zero);

        var status = ServiceStatus.Of(pump, 0, 0, spotterEnabled: true, pausedUntil: null, voicePackName: null, audioError: null);

        Assert.True(status.Connected);
        Assert.Equal(GameId.LeMansUltimate, status.Game);
        Assert.True(status.AwaitingSession);
        Assert.Equal("Jogo aberto, aguardando sessão", StatusText.Line(status, Name, withRate: true));

        // Entrou na pista: três frames no primeiro segundo.
        source.IsAwaitingSession = false;
        source.Reads.Enqueue(ReadResult.NewData);
        source.Reads.Enqueue(ReadResult.NewData);
        source.Reads.Enqueue(ReadResult.NewData);
        pump.Step(TimeSpan.FromSeconds(0.1));
        pump.Step(TimeSpan.FromSeconds(0.6));
        pump.Step(TimeSpan.FromSeconds(1.2));

        status = ServiceStatus.Of(pump, 0, 0, spotterEnabled: true, pausedUntil: null, voicePackName: null, audioError: null);
        Assert.False(status.AwaitingSession);
        Assert.Equal(3, status.FramesPerSecond);
        Assert.Equal("Conectado ao LeMansUltimate · 3 Hz", StatusText.Line(status, Name, withRate: true));
    }

    [Fact]
    public void Status_do_servico_leva_o_aviso_de_layout_do_loop()
    {
        var source = new FakeTelemetrySource { ConnectResult = false, IsLayoutIncompatible = true };
        using var pump = new TelemetryPump(
            [(GameId.LeMansUltimate, source)], _ => true, () => GameId.LeMansUltimate, new SpotterEngine(), _ => { });
        pump.Step(TimeSpan.Zero);

        var until = new DateTime(2026, 12, 2, 15, 30, 0);
        var status = ServiceStatus.Of(pump, 2, 1, spotterEnabled: false, pausedUntil: until, voicePackName: "Voz", audioError: "erro");

        Assert.Equal(GameId.LeMansUltimate, status.IncompatibleGame);
        Assert.False(status.Connected);
        Assert.Equal(2, status.AnnouncedLeft);
        Assert.Equal(1, status.AnnouncedRight);
        Assert.False(status.SpotterEnabled);
        Assert.Equal("Voz", status.VoicePackName);
        Assert.Equal("erro", status.AudioError);
        Assert.Equal(until, status.PausedUntil);
    }

    [Fact]
    public void Status_do_servico_parado_aguarda_um_jogo()
    {
        var until = new DateTime(2026, 12, 2, 16, 0, 0);
        var status = ServiceStatus.Of(null, 2, 1, spotterEnabled: false, pausedUntil: until, voicePackName: "Voz", audioError: "erro");

        Assert.Equal(GameId.None, status.Game);
        Assert.False(status.Connected);
        Assert.Equal(0, status.FramesPerSecond);
        Assert.False(status.AwaitingSession);
        Assert.Equal(GameId.None, status.IncompatibleGame);
        Assert.Equal(2, status.AnnouncedLeft);
        Assert.Equal(1, status.AnnouncedRight);
        Assert.False(status.SpotterEnabled);
        Assert.Equal(until, status.PausedUntil);
        Assert.Equal("Voz", status.VoicePackName);
        Assert.Equal("erro", status.AudioError);

        var idle = ServiceStatus.Of(null, 0, 0, spotterEnabled: true, pausedUntil: null, voicePackName: null, audioError: null);
        Assert.Equal("Aguardando um jogo", StatusText.Line(idle, Name, withRate: true));
    }

    [Fact]
    public void Aguardando_sessao_sem_conexao_mostra_aguardando_um_jogo()
    {
        Assert.Equal("Aguardando um jogo", StatusText.Line(Status(awaitingSession: true), Name, withRate: true));
    }

    [Fact]
    public void Incompativel_e_silenciado_tem_prioridade_sobre_aguardando_sessao()
    {
        var until = new DateTime(2026, 12, 2, 15, 30, 0);
        var paused = Status(GameId.LeMansUltimate, connected: true, pausedUntil: until, awaitingSession: true);
        var incompatible = Status(GameId.LeMansUltimate, connected: true, incompatible: GameId.LeMansUltimate, awaitingSession: true);

        Assert.StartsWith("Silenciado até", StatusText.Line(paused, Name, withRate: true));
        Assert.StartsWith("LeMansUltimate: versão do jogo incompatível", StatusText.Line(incompatible, Name, withRate: true));
    }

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
        Assert.DoesNotContain("status.awaitingSession", UiText.MissingKeys("en"));
    }
}
