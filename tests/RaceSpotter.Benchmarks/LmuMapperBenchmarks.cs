using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BenchmarkDotNet.Attributes;
using RaceSpotter.Core.Telemetry;
using RaceSpotter.Telemetry.Games.Lmu;

namespace RaceSpotter.Benchmarks;

/// <summary>T027: custo de converter a memória do LMU num frame (sem a trava nem o jogo). Meta: 0 B.</summary>
[MemoryDiagnoser]
[InProcess]
public unsafe class LmuMapperBenchmarks
{
    private LmuSharedMemory* _memory;
    private readonly LmuMapper _mapper = new();
    private readonly TelemetryFrame _frame = new();

    [Params(30, 60)]
    public int Cars { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _memory = (LmuSharedMemory*)NativeMemory.AllocZeroed((nuint)Unsafe.SizeOf<LmuSharedMemory>());
        _memory->Scoring.ScoringInfo.InRealtime = 1;
        _memory->Scoring.ScoringInfo.GamePhase = 5;
        _memory->Scoring.ScoringInfo.NumVehicles = Cars;
        _memory->Telemetry.ActiveVehicles = (byte)Cars;
        _memory->Telemetry.PlayerHasVehicle = 1;

        for (var i = 0; i < Cars; i++)
        {
            ref var info = ref _memory->Telemetry.TelemInfo[i];
            info.Id = i;
            info.Pos = new LmuVect3 { X = i * 3, Z = i * 7 };
            info.Ori[0] = new LmuVect3 { X = 1 };
            info.Ori[1] = new LmuVect3 { Y = 1 };
            info.Ori[2] = new LmuVect3 { Z = -1 };
            info.LocalVel = new LmuVect3 { Z = -40 };
            _memory->Scoring.Vehicles[Cars - 1 - i].Id = i;
        }
    }

    [GlobalCleanup]
    public void Cleanup() => NativeMemory.Free(_memory);

    [Benchmark]
    public bool Map() => _mapper.Map(_memory, _frame, 0);
}
