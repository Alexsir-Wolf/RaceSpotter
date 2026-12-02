using System.IO.MemoryMappedFiles;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using RaceSpotter.Core.Telemetry;
using RaceSpotter.Telemetry.Games.Lmu;

namespace RaceSpotter.Telemetry.Tests.Lmu;

/// <summary>Leitura do LMU pela memória compartilhada sem alocar memória por frame (RN-34, ADR-002).</summary>
[SupportedOSPlatform("windows")]
public sealed unsafe class LmuReadAllocationTests : IDisposable
{
    private const int Cars = 64;
    private const int Frames = 500;

    private readonly LmuNames _names;
    private readonly MemoryMappedFile _dataMap;
    private readonly MemoryMappedFile _lockMap;
    private readonly MemoryMappedViewAccessor _view;
    private readonly MemoryMappedViewAccessor _lockView;
    private readonly LmuSharedMemory* _memory;
    private readonly LmuLockData* _lock;
    private readonly TelemetryFrame _frame = new();

    public LmuReadAllocationTests()
    {
        var prefix = $"RaceSpotterTest_{Guid.NewGuid():N}";
        _names = new LmuNames($"{prefix}_Data", $"{prefix}_Lock", $"{prefix}_LockEvent", $"{prefix}_Hold", $"{prefix}_DataEvent");
        _dataMap = MemoryMappedFile.CreateNew(_names.Data, Unsafe.SizeOf<LmuSharedMemory>());
        _lockMap = MemoryMappedFile.CreateNew(_names.Lock, Unsafe.SizeOf<LmuLockData>());
        _view = _dataMap.CreateViewAccessor();
        _lockView = _lockMap.CreateViewAccessor();

        byte* pointer = null;
        _view.SafeMemoryMappedViewHandle.AcquirePointer(ref pointer);
        _memory = (LmuSharedMemory*)(pointer + _view.PointerOffset);
        byte* lockPointer = null;
        _lockView.SafeMemoryMappedViewHandle.AcquirePointer(ref lockPointer);
        _lock = (LmuLockData*)(lockPointer + _lockView.PointerOffset);
        WriteSession();
    }

    public void Dispose()
    {
        _view.SafeMemoryMappedViewHandle.ReleasePointer();
        _lockView.SafeMemoryMappedViewHandle.ReleasePointer();
        _view.Dispose();
        _lockView.Dispose();
        _dataMap.Dispose();
        _lockMap.Dispose();
    }

    /// <summary>
    /// Cada caminho do <c>Read</c> que roda por frame: frame novo (lê e converte os 64 carros), frame repetido,
    /// jogo no menu, layout incompatível, trava ocupada pelo jogo e jogo esperando a trava.
    /// </summary>
    [Theory]
    [InlineData("frame novo")]
    [InlineData("frame repetido")]
    [InlineData("menu")]
    [InlineData("layout incompativel")]
    [InlineData("trava ocupada")]
    [InlineData("jogo esperando a trava")]
    public void Read_nao_aloca_memoria(string caminho)
    {
        var expected = caminho switch
        {
            "frame novo" or "jogo esperando a trava" => ReadResult.NewData,
            "layout incompativel" => ReadResult.LayoutMismatch,
            _ => ReadResult.NoNewData,
        };
        var newFrames = expected == ReadResult.NewData;
        using var lockEvent = new EventWaitHandle(false, EventResetMode.AutoReset, _names.LockEvent);
        switch (caminho)
        {
            case "menu":
                _memory->Telemetry.ActiveVehicles = 0;
                break;
            case "layout incompativel":
                _memory->Scoring.ScoringInfo.NumVehicles = 5000;
                break;
            case "jogo esperando a trava":
                _lock->Waiters = 1;
                break;
        }

        using var source = new LmuTelemetrySource(_names);
        Assert.True(source.TryConnect());

        // Aquece o caminho: no layout incompatível, até a contagem de frames implausíveis chegar ao limite.
        var warmup = caminho == "layout incompativel" ? LmuTelemetrySource.ImplausibleFramesLimit : 1;
        for (var n = 0; n < warmup; n++)
        {
            ReadFrame(source, 0);
        }

        if (caminho == "trava ocupada")
        {
            _lock->Busy = 1;
        }

        lockEvent.Reset();
        long allocated = 0;
        for (var n = 1; n <= Frames; n++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            var result = ReadFrame(source, newFrames ? n : 0);
            allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal(expected, result);
        }

        Assert.Equal(0, allocated);

        // Confere que as leituras passaram pelo caminho do caso, e não por outro que também não aloca.
        Assert.Equal(caminho == "menu", source.IsAwaitingSession);
        Assert.Equal(caminho == "layout incompativel", source.IsLayoutIncompatible);
        Assert.Equal(caminho == "jogo esperando a trava", lockEvent.WaitOne(0));
        Assert.Equal(caminho == "trava ocupada" ? 1 : 0, _lock->Busy);
        if (newFrames)
        {
            Assert.Equal(Cars, _frame.CarCount);
        }
    }

    private ReadResult ReadFrame(LmuTelemetrySource source, int tick)
    {
        _memory->Telemetry.TelemInfo[0].ElapsedTime = 0.5 + (tick * 0.01);
        return source.Read(_frame);
    }

    private void WriteSession()
    {
        _memory->Scoring.ScoringInfo.InRealtime = 1;
        _memory->Scoring.ScoringInfo.GamePhase = 5;
        _memory->Scoring.ScoringInfo.NumVehicles = Cars;
        _memory->Telemetry.ActiveVehicles = Cars;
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
}
