using RaceSpotter.Core.Spotter;
using RaceSpotter.Core.Telemetry;
using RaceSpotter.Runtime;
using RaceSpotter.Telemetry;

namespace RaceSpotter.Runtime.Tests;

/// <summary>Conexão, leitura e aviso de layout incompatível no loop de telemetria (RN-20, RN-21, RN-23).</summary>
public sealed class TelemetryPumpTests : IDisposable
{
    private readonly FakeSource _source = new();
    private readonly List<SpotterCall> _calls = [];
    private readonly TelemetryPump _pump;
    private bool _enabled = true;
    private GameId _running = GameId.LeMansUltimate;

    private readonly List<bool> _connectionChanges = [];

    public TelemetryPumpTests()
    {
        _pump = new TelemetryPump(
            [(GameId.LeMansUltimate, _source)],
            _ => _enabled,
            () => _running,
            new SpotterEngine(),
            _calls.Add,
            _connectionChanges.Add);
    }

    public void Dispose() => _pump.Dispose();

    private static TimeSpan At(double seconds) => TimeSpan.FromSeconds(seconds);

    [Fact]
    public void CA_21_conexao_recusada_por_layout_mostra_o_aviso()
    {
        _source.ConnectResult = false;
        _source.IsLayoutIncompatible = true;

        Assert.False(_pump.Step(At(0)));

        Assert.False(_pump.Connected);
        Assert.Equal(GameId.LeMansUltimate, _pump.IncompatibleGame);

        // O aviso continua aceso entre as tentativas, sem piscar, e a tentativa é uma por segundo.
        _pump.Step(At(0.5));
        Assert.Equal(GameId.LeMansUltimate, _pump.IncompatibleGame);
        Assert.Equal(1, _source.ConnectAttempts);
        _pump.Step(TelemetryPump.ConnectInterval);
        Assert.Equal(GameId.LeMansUltimate, _pump.IncompatibleGame);
        Assert.Equal(2, _source.ConnectAttempts);
    }

    [Fact]
    public void CA_21_layout_incompativel_na_leitura_mostra_o_aviso_e_adia_a_nova_tentativa()
    {
        _source.Reads.Enqueue(ReadResult.LayoutMismatch);

        Assert.True(_pump.Step(At(0)));

        Assert.False(_pump.Connected);
        Assert.Equal(1, _source.Disconnects);
        Assert.Equal(GameId.LeMansUltimate, _pump.IncompatibleGame);

        // Antes de 30 s não tenta o jogo de novo, e o aviso continua aceso; depois, tenta.
        _pump.Step(At(1));
        Assert.Equal(GameId.LeMansUltimate, _pump.IncompatibleGame);
        _pump.Step(At(29.9));
        Assert.Equal(GameId.LeMansUltimate, _pump.IncompatibleGame);
        Assert.Equal(1, _source.ConnectAttempts);
        _pump.Step(TelemetryPump.IncompatibleRetry);
        Assert.Equal(2, _source.ConnectAttempts);

        // Reconectou, mas sem dado novo (ex.: jogo parado no menu): o aviso continua até haver dado válido.
        Assert.True(_pump.Connected);
        Assert.Equal(GameId.LeMansUltimate, _pump.IncompatibleGame);
    }

    [Fact]
    public void Aviso_some_quando_chega_dado_novo()
    {
        _source.Reads.Enqueue(ReadResult.LayoutMismatch);
        _pump.Step(At(0));

        // Reconecta sem dado: o aviso continua.
        _pump.Step(TelemetryPump.IncompatibleRetry);
        Assert.True(_pump.Connected);
        Assert.Equal(GameId.LeMansUltimate, _pump.IncompatibleGame);

        // Primeiro dado válido: o aviso some.
        _source.Reads.Enqueue(ReadResult.NewData);
        _pump.Step(TelemetryPump.IncompatibleRetry + At(0.1));
        Assert.Equal(GameId.None, _pump.IncompatibleGame);
    }

    [Fact]
    public void Aviso_some_quando_o_jogo_fecha()
    {
        _source.ConnectResult = false;
        _source.IsLayoutIncompatible = true;
        _pump.Step(At(0));

        _source.IsLayoutIncompatible = false;
        _pump.Step(TelemetryPump.ConnectInterval);

        Assert.Equal(GameId.None, _pump.IncompatibleGame);
    }

    [Fact]
    public void Aviso_some_quando_o_jogo_e_desabilitado()
    {
        _source.ConnectResult = false;
        _source.IsLayoutIncompatible = true;
        _pump.Step(At(0));

        _enabled = false;
        _pump.Step(TelemetryPump.ConnectInterval);

        Assert.Equal(GameId.None, _pump.IncompatibleGame);
    }

    [Fact]
    public void Aviso_some_ao_desabilitar_o_jogo_durante_a_espera_de_30s()
    {
        _source.Reads.Enqueue(ReadResult.LayoutMismatch);
        _pump.Step(At(0));
        Assert.Equal(GameId.LeMansUltimate, _pump.IncompatibleGame);

        _enabled = false;
        _pump.Step(At(2));

        Assert.Equal(GameId.None, _pump.IncompatibleGame);
    }

    [Fact]
    public void CA_20_jogo_no_menu_fica_aguardando_sessao_ate_entrar_na_pista()
    {
        _source.IsAwaitingSession = true;

        _pump.Step(At(0));

        Assert.True(_pump.Connected);
        Assert.True(_pump.AwaitingSession);

        // Entrou na pista: a leitura seguinte já traz a sessão.
        _source.IsAwaitingSession = false;
        _source.Reads.Enqueue(ReadResult.NewData);
        _pump.Step(At(0.1));

        Assert.False(_pump.AwaitingSession);
    }

    [Fact]
    public void CA_20_aguardando_sessao_apaga_ao_desconectar()
    {
        _source.IsAwaitingSession = true;
        _pump.Step(At(0));
        Assert.True(_pump.AwaitingSession);

        // A fonte ainda diria "aguardando", mas o jogo fechou.
        _source.Reads.Enqueue(ReadResult.NotConnected);
        _pump.Step(At(0.1));

        Assert.False(_pump.Connected);
        Assert.False(_pump.AwaitingSession);
    }

    [Fact]
    public void Jogo_aberto_conecta_e_entrega_o_frame_ao_motor()
    {
        _source.Reads.Enqueue(ReadResult.NewData);

        Assert.True(_pump.Step(At(0)));

        Assert.True(_pump.Connected);
        Assert.Equal(GameId.LeMansUltimate, _pump.Game);
        Assert.Equal(1, _source.ReadCount);
        Assert.Equal(GameId.None, _pump.IncompatibleGame);
    }

    [Fact]
    public void CA_22_jogo_desabilitado_nao_conecta()
    {
        _enabled = false;

        Assert.False(_pump.Step(At(0)));

        Assert.Equal(0, _source.ConnectAttempts);
        Assert.False(_pump.Connected);
    }

    [Fact]
    public void Jogo_desabilitado_com_conexao_aberta_desconecta()
    {
        _pump.Step(At(0));
        Assert.True(_pump.Connected);

        _enabled = false;
        _pump.Step(At(0.1));

        Assert.False(_pump.Connected);
        Assert.Equal(1, _source.Disconnects);
    }

    [Fact]
    public void Fonte_desconectada_volta_a_aguardar_sem_aviso()
    {
        _source.Reads.Enqueue(ReadResult.NotConnected);

        _pump.Step(At(0));

        Assert.False(_pump.Connected);
        Assert.Equal(GameId.None, _pump.IncompatibleGame);

        // Tenta de novo depois de 1 s, não de 30 s.
        _pump.Step(TelemetryPump.ConnectInterval);
        Assert.Equal(2, _source.ConnectAttempts);
    }

    [Fact]
    public void Conta_os_frames_por_segundo()
    {
        _source.Reads.Enqueue(ReadResult.NewData);
        _source.Reads.Enqueue(ReadResult.NewData);
        _source.Reads.Enqueue(ReadResult.NewData);
        _pump.Step(At(0));
        _pump.Step(At(0.3));
        _pump.Step(At(0.6));

        _pump.Step(At(1));

        Assert.Equal(3, _pump.FramesPerSecond);
    }

    [Fact]
    public void Avisa_a_conexao_e_a_desconexao()
    {
        _pump.Step(At(0));
        _enabled = false;
        _pump.Step(At(0.1));

        Assert.Equal([true, false], _connectionChanges);
    }

    [Fact]
    public void Sem_dados_com_o_jogo_aberto_continua_conectado()
    {
        _pump.Step(At(0));

        _pump.Step(At(5.1));

        Assert.True(_pump.Connected);
    }

    [Fact]
    public void Prazo_sem_dados_conta_a_partir_da_conexao()
    {
        // Mesmo com a consulta de processos dizendo "fechado", o prazo de 5 s começa na conexão.
        _running = GameId.None;
        _source.ConnectResult = false;
        _pump.Step(At(0));
        _source.ConnectResult = true;
        _pump.Step(At(10));
        Assert.True(_pump.Connected);

        _pump.Step(At(14));

        Assert.True(_pump.Connected);
    }

    [Fact]
    public void Prazo_sem_dados_recomeca_a_cada_dado_novo()
    {
        _source.Reads.Enqueue(ReadResult.NoNewData);
        _source.Reads.Enqueue(ReadResult.NewData);
        _pump.Step(At(0));
        _pump.Step(At(4));

        _running = GameId.None;
        _pump.Step(At(8));

        Assert.True(_pump.Connected);
    }

    [Fact]
    public void Frequencia_zera_ao_desconectar()
    {
        _source.Reads.Enqueue(ReadResult.NewData);
        _source.Reads.Enqueue(ReadResult.NewData);
        _pump.Step(At(0));
        _pump.Step(At(0.5));
        _pump.Step(At(1));
        Assert.Equal(2, _pump.FramesPerSecond);

        _source.Reads.Enqueue(ReadResult.NotConnected);
        _pump.Step(At(1.1));
        _source.ConnectResult = false;
        _pump.Step(At(1.2));

        Assert.Equal(0, _pump.FramesPerSecond);
    }

    [Fact]
    public void Sem_dados_por_5s_e_jogo_fechado_desconecta()
    {
        _pump.Step(At(0));
        Assert.True(_pump.Connected);

        _running = GameId.None;
        _pump.Step(At(4));
        Assert.True(_pump.Connected);
        _pump.Step(At(5.1));

        Assert.False(_pump.Connected);
    }

    private sealed class FakeSource : ITelemetrySource
    {
        public Queue<ReadResult> Reads { get; } = new();

        public bool ConnectResult { get; set; } = true;

        public int ConnectAttempts { get; private set; }

        public int Disconnects { get; private set; }

        public int ReadCount { get; private set; }

        public GameId Game => GameId.LeMansUltimate;

        public bool IsConnected { get; private set; }

        public bool IsLayoutIncompatible { get; set; }

        public bool IsAwaitingSession { get; set; }

        public bool TryConnect()
        {
            ConnectAttempts++;
            IsConnected = ConnectResult;
            return ConnectResult;
        }

        public bool WaitForData(TimeSpan timeout) => true;

        public ReadResult Read(TelemetryFrame frame)
        {
            ReadCount++;
            return Reads.Count > 0 ? Reads.Dequeue() : ReadResult.NoNewData;
        }

        public void Disconnect()
        {
            Disconnects++;
            IsConnected = false;
        }

        public void Dispose()
        {
        }
    }
}
