using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using RaceSpotter.Core.Telemetry;
using RaceSpotter.Telemetry.Games.Lmu;

namespace RaceSpotter.Telemetry.Tests.Lmu;

/// <summary>Conexão do LMU contra memória sintética com nomes próprios do teste (RN-23).</summary>
[SupportedOSPlatform("windows")]
public sealed class LmuConnectionTests : IDisposable
{
    private const long ActiveVehiclesOffset = 128464;
    private const long NumVehiclesOffset = 1632 + 104;
    private const long InRealtimeOffset = 1632 + 115;
    private const long GamePhaseOffset = 1632 + 108;
    private const long PlayerVehicleIdxOffset = ActiveVehiclesOffset + 1;
    private const long PlayerHasVehicleOffset = ActiveVehiclesOffset + 2;
    private const long ElapsedTimeOffset = ActiveVehiclesOffset + 4 + 12;

    private readonly LmuNames _names;
    private readonly List<IDisposable> _resources = [];
    private readonly TelemetryFrame _frame = new();

    public LmuConnectionTests()
    {
        var prefix = $"RaceSpotterTest_{Guid.NewGuid():N}";
        _names = new LmuNames($"{prefix}_Data", $"{prefix}_Lock", $"{prefix}_LockEvent", $"{prefix}_Hold", $"{prefix}_DataEvent");
    }

    public void Dispose()
    {
        foreach (var resource in _resources)
        {
            resource.Dispose();
        }
    }

    [Fact]
    public void CA_21_mapeamento_menor_que_o_layout_nao_conecta_e_marca_incompativel()
    {
        CreateMaps(dataSize: 64 * 1024);
        using var source = new LmuTelemetrySource(_names);

        Assert.False(source.TryConnect());
        Assert.False(source.IsConnected);
        Assert.True(source.IsLayoutIncompatible);
    }

    [Fact]
    public void CA_21_contagens_impossiveis_por_varios_frames_viram_layout_incompativel()
    {
        var data = CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        data.Write(ActiveVehiclesOffset, (byte)1);
        data.Write(NumVehiclesOffset, 5000);
        using var source = new LmuTelemetrySource(_names);
        Assert.True(source.TryConnect());

        for (var i = 1; i < LmuTelemetrySource.ImplausibleFramesLimit; i++)
        {
            Assert.Equal(ReadResult.NoNewData, source.Read(_frame));
        }

        Assert.Equal(ReadResult.LayoutMismatch, source.Read(_frame));
        Assert.True(source.IsLayoutIncompatible);
    }

    [Fact]
    public void CA_21_mapeamento_maior_que_o_layout_nao_conecta_e_marca_incompativel()
    {
        CreateMaps(dataSize: LmuTelemetrySource.ExpectedCapacity + 8192);
        using var source = new LmuTelemetrySource(_names);

        Assert.False(source.TryConnect());
        Assert.True(source.IsLayoutIncompatible);
    }

    [Theory]
    [InlineData("fase acima de 9")]
    [InlineData("realtime acima de 1")]
    [InlineData("jogador no limite dos ativos")]
    [InlineData("contagem negativa")]
    [InlineData("contagem acima do máximo")]
    [InlineData("ativos acima do máximo")]
    public void CA_21_invariante_quebrada_por_varios_frames_vira_layout_incompativel(string invariante)
    {
        var data = CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        WritePlausibleSession(data);
        switch (invariante)
        {
            case "fase acima de 9":
                data.Write(GamePhaseOffset, (byte)10);
                break;
            case "realtime acima de 1":
                data.Write(InRealtimeOffset, (byte)2);
                break;
            case "jogador no limite dos ativos":
                // Índice igual à contagem de ativos já está fora (0..ativos−1).
                data.Write(PlayerHasVehicleOffset, (byte)1);
                data.Write(PlayerVehicleIdxOffset, (byte)1);
                break;
            case "contagem negativa":
                data.Write(NumVehiclesOffset, -1);
                break;
            case "contagem acima do máximo":
                data.Write(NumVehiclesOffset, LmuSharedMemory.MaxVehicles + 1);
                break;
            default:
                data.Write(ActiveVehiclesOffset, (byte)(LmuSharedMemory.MaxVehicles + 1));
                break;
        }

        using var source = new LmuTelemetrySource(_names);
        Assert.True(source.TryConnect());
        for (var i = 1; i < LmuTelemetrySource.ImplausibleFramesLimit; i++)
        {
            Assert.Equal(ReadResult.NoNewData, source.Read(_frame));
        }

        Assert.Equal(ReadResult.LayoutMismatch, source.Read(_frame));
    }

    [Theory]
    [InlineData("jogo pausado (fase 9)")]
    [InlineData("contagens no máximo do SDK")]
    [InlineData("jogador no último carro ativo")]
    [InlineData("sem carro do jogador, com índice antigo")]
    [InlineData("carro do jogador marcado sem carros ativos")]
    public void Valores_validos_no_limite_nao_viram_incompativel(string caso)
    {
        var data = CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        WritePlausibleSession(data);
        switch (caso)
        {
            case "jogo pausado (fase 9)":
                data.Write(GamePhaseOffset, (byte)9);
                break;
            case "contagens no máximo do SDK":
                data.Write(ActiveVehiclesOffset, (byte)LmuSharedMemory.MaxVehicles);
                data.Write(NumVehiclesOffset, LmuSharedMemory.MaxVehicles);
                break;
            case "sem carro do jogador, com índice antigo":
                // Espectador ou replay: o índice pode ficar fora dos ativos sem quebrar o layout.
                data.Write(ActiveVehiclesOffset, (byte)3);
                data.Write(PlayerHasVehicleOffset, (byte)0);
                data.Write(PlayerVehicleIdxOffset, (byte)7);
                break;
            case "carro do jogador marcado sem carros ativos":
                // Saída da sessão: a flag do jogador pode ficar ligada com zero carros.
                data.Write(ActiveVehiclesOffset, (byte)0);
                data.Write(PlayerHasVehicleOffset, (byte)1);
                data.Write(PlayerVehicleIdxOffset, (byte)0);
                break;
            default:
                data.Write(ActiveVehiclesOffset, (byte)3);
                data.Write(PlayerHasVehicleOffset, (byte)1);
                data.Write(PlayerVehicleIdxOffset, (byte)2);
                break;
        }

        using var source = new LmuTelemetrySource(_names);
        Assert.True(source.TryConnect());
        for (var i = 0; i < LmuTelemetrySource.ImplausibleFramesLimit * 2; i++)
        {
            Assert.NotEqual(ReadResult.LayoutMismatch, source.Read(_frame));
        }

        Assert.False(source.IsLayoutIncompatible);
    }

    [Fact]
    public void Aviso_da_fonte_some_quando_o_jogo_incompativel_fecha()
    {
        var maps = CreateMaps(dataSize: 64 * 1024, track: false);
        using var source = new LmuTelemetrySource(_names);
        Assert.False(source.TryConnect());
        Assert.True(source.IsLayoutIncompatible);

        // O jogo fecha: os objetos de memória deixam de existir.
        maps.Dispose();

        Assert.False(source.TryConnect());
        Assert.False(source.IsLayoutIncompatible);
    }

    [Fact]
    public void CA_21_reconexao_depois_das_invariantes_recomeca_a_contagem_e_apaga_o_aviso()
    {
        var data = CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        WritePlausibleSession(data);
        using var source = new LmuTelemetrySource(_names);
        Assert.True(source.TryConnect());

        data.Write(NumVehiclesOffset, 5000);
        for (var i = 1; i < LmuTelemetrySource.ImplausibleFramesLimit; i++)
        {
            source.Read(_frame);
        }

        Assert.Equal(ReadResult.LayoutMismatch, source.Read(_frame));
        source.Disconnect();

        // O loop reconecta a mesma instância depois da espera: o aviso some se a memória voltou ao normal.
        data.Write(NumVehiclesOffset, 1);
        Assert.True(source.TryConnect());
        Assert.False(source.IsLayoutIncompatible);

        // E a contagem recomeça: um frame ruim isolado não basta.
        data.Write(NumVehiclesOffset, 5000);
        for (var i = 1; i < LmuTelemetrySource.ImplausibleFramesLimit; i++)
        {
            Assert.Equal(ReadResult.NoNewData, source.Read(_frame));
        }

        Assert.Equal(ReadResult.LayoutMismatch, source.Read(_frame));
    }

    [Fact]
    public void CA_21_reconexao_depois_da_recusa_por_tamanho_conecta_e_apaga_o_aviso()
    {
        var wrong = CreateMaps(dataSize: 64 * 1024, track: false);
        using var source = new LmuTelemetrySource(_names);
        Assert.False(source.TryConnect());
        Assert.True(source.IsLayoutIncompatible);

        // O jogo foi atualizado e voltou a publicar o tamanho esperado.
        wrong.Dispose();
        CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());

        Assert.True(source.TryConnect());
        Assert.False(source.IsLayoutIncompatible);
    }

    [Fact]
    public void CA_21_frames_implausiveis_que_nao_sao_seguidos_nao_viram_incompativel()
    {
        var data = CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        WritePlausibleSession(data);
        using var source = new LmuTelemetrySource(_names);
        Assert.True(source.TryConnect());

        var elapsed = 1.0;
        for (var round = 0; round < 3; round++)
        {
            data.Write(NumVehiclesOffset, 5000);
            for (var i = 1; i < LmuTelemetrySource.ImplausibleFramesLimit; i++)
            {
                Assert.NotEqual(ReadResult.LayoutMismatch, source.Read(_frame));
            }

            // Um frame plausível no meio zera a contagem.
            data.Write(NumVehiclesOffset, 1);
            data.Write(ElapsedTimeOffset, elapsed++);
            Assert.Equal(ReadResult.NewData, source.Read(_frame));
        }

        Assert.False(source.IsLayoutIncompatible);
    }

    [Fact]
    public void Mapeamento_do_tamanho_do_layout_conecta_e_le()
    {
        var data = CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        data.Write(ActiveVehiclesOffset, (byte)1);
        data.Write(NumVehiclesOffset, 1);
        data.Write(InRealtimeOffset, (byte)1);
        data.Write(ElapsedTimeOffset, 12.5);
        using var source = new LmuTelemetrySource(_names);

        Assert.True(source.TryConnect());
        Assert.False(source.IsLayoutIncompatible);
        Assert.Equal(ReadResult.NewData, source.Read(_frame));
        Assert.Equal(1, _frame.CarCount);
    }

    [Fact]
    public void Memoria_zerada_do_menu_nao_e_incompativel()
    {
        CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        using var source = new LmuTelemetrySource(_names);
        Assert.True(source.TryConnect());

        for (var i = 0; i < LmuTelemetrySource.ImplausibleFramesLimit * 2; i++)
        {
            Assert.Equal(ReadResult.NoNewData, source.Read(_frame));
        }

        Assert.False(source.IsLayoutIncompatible);
    }

    [Fact]
    public void CA_20_memoria_zerada_do_menu_fica_aguardando_sessao()
    {
        var data = CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        using var source = new LmuTelemetrySource(_names);
        Assert.True(source.TryConnect());
        Assert.False(source.IsAwaitingSession);

        Assert.Equal(ReadResult.NoNewData, source.Read(_frame));
        Assert.True(source.IsAwaitingSession);

        // Entrou na pista.
        WritePlausibleSession(data);
        Assert.Equal(ReadResult.NewData, source.Read(_frame));
        Assert.False(source.IsAwaitingSession);

        // Voltou ao menu.
        data.Write(ActiveVehiclesOffset, (byte)0);
        Assert.Equal(ReadResult.NoNewData, source.Read(_frame));
        Assert.True(source.IsAwaitingSession);

        source.Disconnect();
        Assert.False(source.IsAwaitingSession);
    }

    [Fact]
    public void CA_20_eventos_do_jogo_que_aparecem_depois_sao_abertos_sem_reconectar()
    {
        var data = CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        using var source = new LmuTelemetrySource(_names, TimeSpan.Zero);
        Assert.True(source.TryConnect());
        Assert.False(source.UsesGameEvents);

        // No menu: sem eventos, a espera é polling.
        Assert.True(source.WaitForData(TimeSpan.FromMilliseconds(1)));
        Assert.False(source.UsesGameEvents);
        Assert.Equal(ReadResult.NoNewData, source.Read(_frame));
        Assert.True(source.IsAwaitingSession);

        // O jogo cria os eventos.
        var (hold, dataEvent) = CreateGameEvents();
        source.WaitForData(TimeSpan.FromMilliseconds(1));

        Assert.True(source.UsesGameEvents);
        Assert.True(source.IsConnected);

        // Sem reconectar: o estado lido antes continua (uma reconexão o apagaria).
        Assert.True(source.IsAwaitingSession);

        // A espera segue os eventos: sem sinal, expira; com os dois sinais, volta na hora.
        Assert.False(source.WaitForData(TimeSpan.FromMilliseconds(20)));
        hold.Set();
        dataEvent.Set();
        Assert.True(source.WaitForData(TimeSpan.FromSeconds(5)));

        // E a leitura continua na mesma conexão.
        WritePlausibleSession(data);
        Assert.Equal(ReadResult.NewData, source.Read(_frame));
    }

    [Theory]
    [InlineData("hold")]
    [InlineData("data")]
    public void CA_20_so_um_evento_do_jogo_mantem_o_polling_ate_o_outro_aparecer(string primeiro)
    {
        CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        using var source = new LmuTelemetrySource(_names, TimeSpan.Zero);
        Assert.True(source.TryConnect());

        // O jogo criou só um dos dois eventos: continua em polling, sem esperar num evento ausente.
        CreateGameEvent(primeiro == "hold" ? _names.HoldEvent : _names.DataEvent);
        Assert.True(source.WaitForData(TimeSpan.FromMilliseconds(1)));
        Assert.False(source.UsesGameEvents);
        Assert.True(source.WaitForData(TimeSpan.FromMilliseconds(1)));

        // O outro aparece: a fonte passa a segui-los na mesma conexão.
        CreateGameEvent(primeiro == "hold" ? _names.DataEvent : _names.HoldEvent);
        source.WaitForData(TimeSpan.FromMilliseconds(1));

        Assert.True(source.UsesGameEvents);
        Assert.True(source.IsConnected);
    }

    [Theory]
    [InlineData("hold")]
    [InlineData("data")]
    public void Procura_repetida_nao_reabre_os_eventos_ja_abertos(string presente)
    {
        CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        CreateGameEvent(_names.LockEvent);
        CreateGameEvent(presente == "hold" ? _names.HoldEvent : _names.DataEvent);
        using var source = new LmuTelemetrySource(_names, TimeSpan.Zero);
        Assert.True(source.TryConnect());
        source.WaitForData(TimeSpan.Zero);

        // Falta um evento, então a procura se repete; os já abertos não podem ganhar um handle novo a cada vez.
        var before = HandleCount();
        for (var i = 0; i < 500; i++)
        {
            source.WaitForData(TimeSpan.Zero);
        }

        Assert.InRange(HandleCount() - before, -250, 250);
    }

    [Fact]
    public void Eventos_ausentes_sao_procurados_no_maximo_uma_vez_por_intervalo()
    {
        CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        using var source = new LmuTelemetrySource(_names, TimeSpan.FromHours(1));
        Assert.True(source.TryConnect());

        CreateGameEvents();
        source.WaitForData(TimeSpan.FromMilliseconds(1));

        Assert.False(source.UsesGameEvents);
    }

    [Fact]
    public void Procura_dos_eventos_espera_o_intervalo_depois_de_cada_tentativa()
    {
        CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        var interval = TimeSpan.FromSeconds(1);
        var ticks = (long)(interval.TotalSeconds * Stopwatch.Frequency);
        long now = 0;
        using var source = new LmuTelemetrySource(_names, interval, () => now);
        Assert.True(source.TryConnect());

        // Passou o intervalo: procura e não acha.
        now = ticks;
        source.WaitForData(TimeSpan.FromMilliseconds(1));
        Assert.False(source.UsesGameEvents);

        // Os eventos aparecem logo depois: só são procurados de novo no próximo intervalo.
        CreateGameEvents();
        now = (2 * ticks) - 1;
        source.WaitForData(TimeSpan.FromMilliseconds(1));
        Assert.False(source.UsesGameEvents);

        now = 2 * ticks;
        source.WaitForData(TimeSpan.FromMilliseconds(1));
        Assert.True(source.UsesGameEvents);
    }

    [Fact]
    public void Espera_com_os_eventos_do_jogo_nao_aloca_memoria()
    {
        CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        var (hold, data) = CreateGameEvents();
        using var source = new LmuTelemetrySource(_names, TimeSpan.Zero);
        Assert.True(source.TryConnect());
        hold.Set();
        data.Set();
        source.WaitForData(TimeSpan.FromSeconds(1));

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var n = 0; n < 200; n++)
        {
            hold.Set();
            data.Set();
            source.WaitForData(TimeSpan.FromSeconds(1));
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void Fonte_desconectada_nao_abre_os_eventos()
    {
        CreateGameEvents();
        using var source = new LmuTelemetrySource(_names, TimeSpan.Zero);

        source.WaitForData(TimeSpan.FromMilliseconds(1));

        Assert.False(source.UsesGameEvents);
    }

    [Fact]
    public void Evento_da_trava_que_aparece_depois_e_sinalizado_ao_liberar()
    {
        var maps = CreateMaps(Unsafe.SizeOf<LmuSharedMemory>(), track: true);
        using var source = new LmuTelemetrySource(_names, TimeSpan.Zero);
        Assert.True(source.TryConnect());

        using var lockEvent = new EventWaitHandle(false, EventResetMode.AutoReset, _names.LockEvent);
        CreateGameEvents();
        source.WaitForData(TimeSpan.FromMilliseconds(1));

        // O jogo espera a trava: ao liberar, a fonte sinaliza o evento dela.
        using (var lockView = maps.Lock.CreateViewAccessor())
        {
            lockView.Write(0, 1);
        }

        source.Read(_frame);

        Assert.True(lockEvent.WaitOne(0));
    }

    [Fact]
    public void Eventos_existentes_na_conexao_sao_usados_direto()
    {
        CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        CreateGameEvents();
        using var source = new LmuTelemetrySource(_names, TimeSpan.FromHours(1));

        Assert.True(source.TryConnect());

        Assert.True(source.UsesGameEvents);
    }

    [Fact]
    public void Desconectar_fecha_os_eventos_e_procura_de_novo_na_proxima_conexao()
    {
        CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        CreateGameEvents();
        using var source = new LmuTelemetrySource(_names, TimeSpan.FromHours(1));
        Assert.True(source.TryConnect());

        source.Disconnect();

        Assert.False(source.UsesGameEvents);
        Assert.True(source.TryConnect());
        Assert.True(source.UsesGameEvents);
    }

    [Fact]
    public void Jogo_fechado_nao_e_incompativel()
    {
        using var source = new LmuTelemetrySource(_names);

        Assert.False(source.TryConnect());
        Assert.False(source.IsLayoutIncompatible);
    }

    private static void WritePlausibleSession(MemoryMappedViewAccessor data)
    {
        data.Write(ActiveVehiclesOffset, (byte)1);
        data.Write(NumVehiclesOffset, 1);
        data.Write(InRealtimeOffset, (byte)1);
        data.Write(GamePhaseOffset, (byte)5);
        data.Write(ElapsedTimeOffset, 0.5);
    }

    private static int HandleCount()
    {
        using var process = Process.GetCurrentProcess();
        return process.HandleCount;
    }

    private EventWaitHandle CreateGameEvent(string name)
    {
        var handle = new EventWaitHandle(false, EventResetMode.AutoReset, name);
        _resources.Add(handle);
        return handle;
    }

    private (EventWaitHandle Hold, EventWaitHandle Data) CreateGameEvents()
    {
        var hold = new EventWaitHandle(false, EventResetMode.AutoReset, _names.HoldEvent);
        var data = new EventWaitHandle(false, EventResetMode.AutoReset, _names.DataEvent);
        _resources.Add(hold);
        _resources.Add(data);
        return (hold, data);
    }

    private MemoryMappedViewAccessor CreateMaps(long dataSize) => CreateMaps(dataSize, track: true).View;

    private Maps CreateMaps(long dataSize, bool track)
    {
        var data = MemoryMappedFile.CreateNew(_names.Data, dataSize);
        var lockMap = MemoryMappedFile.CreateNew(_names.Lock, Unsafe.SizeOf<LmuLockData>());
        var maps = new Maps(data.CreateViewAccessor(), data, lockMap);
        if (track)
        {
            _resources.Add(maps);
        }

        return maps;
    }

    private sealed record Maps(MemoryMappedViewAccessor View, MemoryMappedFile Data, MemoryMappedFile Lock) : IDisposable
    {
        public void Dispose()
        {
            View.Dispose();
            Data.Dispose();
            Lock.Dispose();
        }
    }
}
