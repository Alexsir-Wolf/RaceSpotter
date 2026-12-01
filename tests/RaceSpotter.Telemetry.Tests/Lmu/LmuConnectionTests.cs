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
    [InlineData("fase")]
    [InlineData("realtime")]
    [InlineData("jogador")]
    public void CA_21_invariante_quebrada_por_varios_frames_vira_layout_incompativel(string invariante)
    {
        var data = CreateMaps(dataSize: Unsafe.SizeOf<LmuSharedMemory>());
        WritePlausibleSession(data);
        switch (invariante)
        {
            case "fase":
                data.Write(GamePhaseOffset, (byte)200);
                break;
            case "realtime":
                data.Write(InRealtimeOffset, (byte)7);
                break;
            default:
                data.Write(PlayerHasVehicleOffset, (byte)1);
                data.Write(PlayerVehicleIdxOffset, (byte)3);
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

    private MemoryMappedViewAccessor CreateMaps(long dataSize)
    {
        var data = MemoryMappedFile.CreateNew(_names.Data, dataSize);
        var lockMap = MemoryMappedFile.CreateNew(_names.Lock, Unsafe.SizeOf<LmuLockData>());
        var view = data.CreateViewAccessor();
        _resources.Add(view);
        _resources.Add(data);
        _resources.Add(lockMap);
        return view;
    }
}
