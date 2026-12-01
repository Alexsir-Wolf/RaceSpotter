using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RaceSpotter.Telemetry.Games.Lmu;

namespace RaceSpotter.Telemetry.Tests.Lmu;

/// <summary>
/// Confere o layout gerado pelo compilador contra o cálculo feito à mão a partir dos headers do SDK
/// (pack(4) nas structs V01, alinhamento padrão nas de SharedMemoryInterface).
/// </summary>
public unsafe class LmuLayoutTests
{
    [Theory]
    [InlineData(nameof(LmuVect3), 24)]
    [InlineData(nameof(LmuWheel), 260)]
    [InlineData(nameof(LmuTelemInfo), 1888)]
    [InlineData(nameof(LmuVehicleScoring), 584)]
    [InlineData(nameof(LmuScoringInfo), 548)]
    [InlineData(nameof(LmuApplicationState), 260)]
    [InlineData(nameof(LmuGeneric), 332)]
    [InlineData(nameof(LmuPaths), 1300)]
    [InlineData(nameof(LmuScoringData), 126832)]
    [InlineData(nameof(LmuTelemetryData), 196356)]
    [InlineData(nameof(LmuSharedMemory), 324824)]
    public void Tamanho_bate_com_o_calculo_do_header(string type, int expected)
    {
        var actual = type switch
        {
            nameof(LmuVect3) => Unsafe.SizeOf<LmuVect3>(),
            nameof(LmuWheel) => Unsafe.SizeOf<LmuWheel>(),
            nameof(LmuTelemInfo) => Unsafe.SizeOf<LmuTelemInfo>(),
            nameof(LmuVehicleScoring) => Unsafe.SizeOf<LmuVehicleScoring>(),
            nameof(LmuScoringInfo) => Unsafe.SizeOf<LmuScoringInfo>(),
            nameof(LmuApplicationState) => Unsafe.SizeOf<LmuApplicationState>(),
            nameof(LmuGeneric) => Unsafe.SizeOf<LmuGeneric>(),
            nameof(LmuPaths) => Unsafe.SizeOf<LmuPaths>(),
            nameof(LmuScoringData) => Unsafe.SizeOf<LmuScoringData>(),
            nameof(LmuTelemetryData) => Unsafe.SizeOf<LmuTelemetryData>(),
            nameof(LmuSharedMemory) => Unsafe.SizeOf<LmuSharedMemory>(),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Offsets_dos_campos_usados_pelo_spotter()
    {
        var telem = default(LmuTelemInfo);
        Assert.Equal(0, Offset(ref telem, ref telem.Id));
        Assert.Equal(12, Offset(ref telem, ref telem.ElapsedTime));
        Assert.Equal(160, Offset(ref telem, ref telem.Pos));
        Assert.Equal(184, Offset(ref telem, ref telem.LocalVel));
        Assert.Equal(232, Offset(ref telem, ref Unsafe.As<LmuVect3x3, byte>(ref telem.Ori)));
        Assert.Equal(848, Offset(ref telem, ref Unsafe.As<LmuWheel4, byte>(ref telem.Wheels)));

        var vehicle = default(LmuVehicleScoring);
        Assert.Equal(197, Offset(ref vehicle, ref vehicle.Control));
        Assert.Equal(198, Offset(ref vehicle, ref vehicle.InPits));
        Assert.Equal(264, Offset(ref vehicle, ref vehicle.Pos));
        Assert.Equal(536, Offset(ref vehicle, ref vehicle.SteamId));

        var info = default(LmuScoringInfo);
        Assert.Equal(104, Offset(ref info, ref info.NumVehicles));
        Assert.Equal(108, Offset(ref info, ref info.GamePhase));
        Assert.Equal(115, Offset(ref info, ref info.InRealtime));
        Assert.Equal(540, Offset(ref info, ref info.VehiclePointer));
    }

    [Fact]
    public void Offsets_das_secoes_da_memoria_compartilhada()
    {
        var memory = (LmuSharedMemory*)NativeMemory.AllocZeroed((nuint)Unsafe.SizeOf<LmuSharedMemory>());
        try
        {
            var start = (byte*)memory;
            Assert.Equal(332, (byte*)&memory->Paths - start);
            Assert.Equal(1632, (byte*)&memory->Scoring - start);
            Assert.Equal(1632 + 552, (byte*)&memory->Scoring.ScoringStreamSize - start);
            Assert.Equal(1632 + 560, (byte*)&memory->Scoring.Vehicles - start);
            Assert.Equal(128464, (byte*)&memory->Telemetry - start);
            Assert.Equal(128464 + 4, (byte*)&memory->Telemetry.TelemInfo - start);
        }
        finally
        {
            NativeMemory.Free(memory);
        }
    }

    private static int Offset<TStruct, TField>(ref TStruct owner, ref TField field) =>
        (int)Unsafe.ByteOffset(ref Unsafe.As<TStruct, byte>(ref owner), ref Unsafe.As<TField, byte>(ref field));
}
