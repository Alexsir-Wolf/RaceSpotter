using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using RaceSpotter.Core.Telemetry;

namespace RaceSpotter.Telemetry.Games.Lmu;

/// <summary>
/// Telemetria do Le Mans Ultimate pela memória compartilhada nativa do jogo (sem plugin).
/// </summary>
/// <remarks>
/// Protocolo do SDK: esperar o evento de "hold" e depois o de "data" sinaliza um frame novo; a leitura
/// é feita com a trava compartilhada. Aqui a trava é só tentada por spin curto: se o jogo estiver
/// escrevendo, o frame é pulado em vez de bloquear a thread de telemetria.
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed unsafe class LmuTelemetrySource : ITelemetrySource
{
    private const int LockSpins = 4000;

    private readonly LmuMapper _mapper = new();
    private MemoryMappedFile? _dataMap;
    private MemoryMappedViewAccessor? _dataView;
    private MemoryMappedFile? _lockMap;
    private MemoryMappedViewAccessor? _lockView;
    private EventWaitHandle? _lockEvent;
    private EventWaitHandle? _holdEvent;
    private EventWaitHandle? _dataEvent;
    private LmuSharedMemory* _memory;
    private LmuLockData* _lock;
    private double _lastElapsed = double.NaN;

    public GameId Game => GameId.LeMansUltimate;

    public bool IsConnected => _memory != null;

    public bool TryConnect()
    {
        if (IsConnected)
        {
            return true;
        }

        try
        {
            var size = Unsafe.SizeOf<LmuSharedMemory>();
            _dataMap = MemoryMappedFile.OpenExisting(LmuSharedMemory.MapName, MemoryMappedFileRights.Read);
            _dataView = _dataMap.CreateViewAccessor(0, size, MemoryMappedFileAccess.Read);
            _lockMap = MemoryMappedFile.OpenExisting(LmuSharedMemory.LockMapName, MemoryMappedFileRights.ReadWrite);
            _lockView = _lockMap.CreateViewAccessor(0, Unsafe.SizeOf<LmuLockData>(), MemoryMappedFileAccess.ReadWrite);
            _lockEvent = TryOpenEvent(LmuSharedMemory.LockEventName);
            _holdEvent = TryOpenEvent(LmuSharedMemory.HoldEventName);
            _dataEvent = TryOpenEvent(LmuSharedMemory.DataEventName);

            byte* data = null;
            _dataView.SafeMemoryMappedViewHandle.AcquirePointer(ref data);
            byte* lockPtr = null;
            _lockView.SafeMemoryMappedViewHandle.AcquirePointer(ref lockPtr);

            _memory = (LmuSharedMemory*)(data + _dataView.PointerOffset);
            _lock = (LmuLockData*)(lockPtr + _lockView.PointerOffset);
            _lastElapsed = double.NaN;
            return true;
        }
        catch (Exception ex) when (ex is FileNotFoundException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            // Jogo fechado, versão sem a interface, ou mapeamento menor que o layout esperado.
            Disconnect();
            return false;
        }
    }

    public bool WaitForData(TimeSpan timeout)
    {
        if (_holdEvent is null || _dataEvent is null)
        {
            Thread.Sleep(timeout < TimeSpan.FromMilliseconds(10) ? timeout : TimeSpan.FromMilliseconds(10));
            return true;
        }

        return _holdEvent.WaitOne(timeout) && _dataEvent.WaitOne(timeout);
    }

    public ReadResult Read(TelemetryFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (_memory == null || _lock == null)
        {
            return ReadResult.NotConnected;
        }

        if (!TryLock())
        {
            return ReadResult.NoNewData;
        }

        try
        {
            ref var telemetry = ref _memory->Telemetry;
            if (telemetry.ActiveVehicles == 0 || telemetry.ActiveVehicles > LmuSharedMemory.MaxVehicles)
            {
                return ReadResult.NoNewData;
            }

            var elapsed = telemetry.TelemInfo[0].ElapsedTime;
            if (elapsed == _lastElapsed)
            {
                return ReadResult.NoNewData;
            }

            _lastElapsed = elapsed;
            var now = Stopwatch.GetTimestamp() * 1_000_000 / Stopwatch.Frequency;
            return _mapper.Map(_memory, frame, now) ? ReadResult.NewData : ReadResult.LayoutMismatch;
        }
        finally
        {
            Unlock();
        }
    }

    public void Disconnect()
    {
        if (_dataView is not null && _memory != null)
        {
            _dataView.SafeMemoryMappedViewHandle.ReleasePointer();
        }

        if (_lockView is not null && _lock != null)
        {
            _lockView.SafeMemoryMappedViewHandle.ReleasePointer();
        }

        _memory = null;
        _lock = null;
        _dataView?.Dispose();
        _dataMap?.Dispose();
        _lockView?.Dispose();
        _lockMap?.Dispose();
        _lockEvent?.Dispose();
        _holdEvent?.Dispose();
        _dataEvent?.Dispose();
        _dataView = null;
        _dataMap = null;
        _lockView = null;
        _lockMap = null;
        _lockEvent = null;
        _holdEvent = null;
        _dataEvent = null;
    }

    public void Dispose() => Disconnect();

    private bool TryLock()
    {
        ref var busy = ref _lock->Busy;
        for (var i = 0; i < LockSpins; i++)
        {
            if (Interlocked.CompareExchange(ref busy, 1, 0) == 0)
            {
                return true;
            }

            Thread.SpinWait(1);
        }

        return false;
    }

    private void Unlock()
    {
        Interlocked.Exchange(ref _lock->Busy, 0);
        if (Volatile.Read(ref _lock->Waiters) > 0)
        {
            _lockEvent?.Set();
        }
    }

    private static EventWaitHandle? TryOpenEvent(string name)
    {
        try
        {
            return EventWaitHandle.OpenExisting(name);
        }
        catch (Exception ex) when (ex is WaitHandleCannotBeOpenedException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }
}
