using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RaceSpotter.Core.Telemetry;
using RaceSpotter.Telemetry.Games.Lmu;

namespace RaceSpotter.Telemetry.Tests.Lmu;

public sealed unsafe class LmuMapperTests : IDisposable
{
    private readonly LmuSharedMemory* _memory;
    private readonly LmuMapper _mapper = new();
    private readonly TelemetryFrame _frame = new();

    public LmuMapperTests()
    {
        var size = (nuint)Unsafe.SizeOf<LmuSharedMemory>();
        _memory = (LmuSharedMemory*)NativeMemory.AllocZeroed(size);
        _memory->Scoring.ScoringInfo.InRealtime = 1;
        _memory->Scoring.ScoringInfo.GamePhase = 5;
    }

    public void Dispose() => NativeMemory.Free(_memory);

    [Fact]
    public void Converte_posicao_rumo_e_velocidade()
    {
        AddCar(slot: 0, id: 7, x: 10, z: -20, yaw: 0f, speed: 30);
        AddCar(slot: 1, id: 3, x: -5, z: 40, yaw: MathF.PI / 2, speed: 50);
        SetPlayer(slot: 1);

        Assert.True(_mapper.Map(_memory, _frame, timeMicros: 1234));

        Assert.Equal(1234, _frame.TimeMicros);
        Assert.Equal(2, _frame.CarCount);
        Assert.Equal(1, _frame.PlayerIndex);
        Assert.Equal(FrameStatus.None, _frame.Status);

        var car = _frame.Cars[0];
        Assert.Equal(7, car.Id);
        Assert.Equal(10f, car.X);
        Assert.Equal(-20f, car.Z);
        Assert.Equal(0f, car.Yaw, 1e-5f);
        Assert.Equal(30f, car.Speed, 1e-4f);
        Assert.True(car.HasYaw);
        Assert.True(car.Valid);

        var player = _frame.Cars[1];
        Assert.Equal(3, player.Id);
        Assert.Equal(MathF.PI / 2, player.Yaw, 1e-5f);
        Assert.Equal(50f, player.Speed, 1e-4f);
    }

    [Fact]
    public void Pit_vem_do_scoring_casado_pelo_id_e_nao_pela_posicao()
    {
        AddCar(slot: 0, id: 7, x: 0, z: 0, yaw: 0, speed: 40);
        AddCar(slot: 1, id: 3, x: 3, z: 0, yaw: 0, speed: 40);
        SetPlayer(slot: 0);

        // Scoring em ordem diferente da telemetria.
        AddScoring(slot: 0, id: 3, inPits: true);
        AddScoring(slot: 1, id: 7, inPits: false);

        _mapper.Map(_memory, _frame, 0);

        Assert.False(_frame.Cars[0].InPit);
        Assert.True(_frame.Cars[1].InPit);
        Assert.Equal(FrameStatus.None, _frame.Status);
    }

    [Fact]
    public void Status_reflete_pit_formacao_replay_e_menus()
    {
        AddCar(slot: 0, id: 1, x: 0, z: 0, yaw: 0, speed: 40);
        SetPlayer(slot: 0);
        AddScoring(slot: 0, id: 1, inPits: true, control: 3);
        _memory->Scoring.ScoringInfo.GamePhase = 3;
        _memory->Scoring.ScoringInfo.InRealtime = 0;

        _mapper.Map(_memory, _frame, 0);

        Assert.Equal(
            FrameStatus.PlayerInPit | FrameStatus.Formation | FrameStatus.Replay | FrameStatus.NotInSession,
            _frame.Status);
    }

    [Fact]
    public void Sem_carro_do_jogador_fica_fora_de_sessao()
    {
        AddCar(slot: 0, id: 1, x: 0, z: 0, yaw: 0, speed: 40);
        _memory->Telemetry.PlayerHasVehicle = 0;

        _mapper.Map(_memory, _frame, 0);

        Assert.Equal(-1, _frame.PlayerIndex);
        Assert.True(_frame.Status.HasFlag(FrameStatus.NotInSession));
    }

    [Fact]
    public void Posicao_invalida_vira_amostra_invalida()
    {
        AddCar(slot: 0, id: 1, x: double.NaN, z: 0, yaw: 0, speed: 40);

        _mapper.Map(_memory, _frame, 0);

        Assert.False(_frame.Cars[0].Valid);
    }

    [Fact]
    public void Map_nao_aloca_memoria()
    {
        for (var i = 0; i < 60; i++)
        {
            AddCar(slot: i, id: i, x: i * 3, z: i * 5, yaw: 0.1f * i, speed: 40);
            AddScoring(slot: i, id: i, inPits: i % 7 == 0);
        }

        SetPlayer(slot: 0);
        _mapper.Map(_memory, _frame, 0);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var n = 0; n < 500; n++)
        {
            _mapper.Map(_memory, _frame, n);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private void AddCar(int slot, int id, double x, double z, float yaw, double speed)
    {
        ref var info = ref _memory->Telemetry.TelemInfo[slot];
        info.Id = id;
        info.Pos = new LmuVect3 { X = x, Y = 0, Z = z };

        // O +Z local aponta para trás: no mundo ele vira −(sin yaw, cos yaw).
        info.Ori[0] = new LmuVect3 { X = Math.Cos(yaw), Y = 0, Z = -Math.Sin(yaw) };
        info.Ori[1] = new LmuVect3 { X = 0, Y = 1, Z = 0 };
        info.Ori[2] = new LmuVect3 { X = Math.Sin(yaw), Y = 0, Z = -Math.Cos(yaw) };
        info.LocalVel = new LmuVect3 { X = 0, Y = 0, Z = -speed };

        _memory->Telemetry.ActiveVehicles = (byte)Math.Max(_memory->Telemetry.ActiveVehicles, slot + 1);
    }

    private void SetPlayer(int slot)
    {
        _memory->Telemetry.PlayerHasVehicle = 1;
        _memory->Telemetry.PlayerVehicleIdx = (byte)slot;
    }

    private void AddScoring(int slot, int id, bool inPits, sbyte control = 0)
    {
        ref var vehicle = ref _memory->Scoring.Vehicles[slot];
        vehicle.Id = id;
        vehicle.InPits = inPits ? (byte)1 : (byte)0;
        vehicle.Control = control;
        _memory->Scoring.ScoringInfo.NumVehicles = Math.Max(_memory->Scoring.ScoringInfo.NumVehicles, slot + 1);
    }
}
