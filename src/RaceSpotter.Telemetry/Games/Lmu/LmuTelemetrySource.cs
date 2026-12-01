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

    /// <summary>Frames seguidos com dados impossíveis antes de declarar o layout incompatível.</summary>
    internal const int ImplausibleFramesLimit = 10;

    private readonly LmuMapper _mapper = new();
    private readonly LmuNames _names;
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
    private int _implausibleFrames;

    public LmuTelemetrySource()
        : this(LmuNames.Game)
    {
    }

    /// <summary>Nomes alternativos dos objetos do jogo, para testes com memória sintética.</summary>
    internal LmuTelemetrySource(LmuNames names)
    {
        _names = names;
    }

    public GameId Game => GameId.LeMansUltimate;

    public bool IsConnected => _memory != null;

    public bool IsLayoutIncompatible { get; private set; }

    public bool TryConnect()
    {
        if (IsConnected)
        {
            return true;
        }

        try
        {
            _dataMap = MemoryMappedFile.OpenExisting(_names.Data, MemoryMappedFileRights.Read);

            // Mapeia o objeto inteiro para saber o tamanho publicado pelo jogo. Menor que o layout = versão
            // diferente da conhecida: não ler (RN-23). A capacidade vem arredondada para a página de 4 KB.
            _dataView = _dataMap.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            if (_dataView.Capacity < Unsafe.SizeOf<LmuSharedMemory>())
            {
                Disconnect();
                IsLayoutIncompatible = true;
                return false;
            }

            _lockMap = MemoryMappedFile.OpenExisting(_names.Lock, MemoryMappedFileRights.ReadWrite);
            _lockView = _lockMap.CreateViewAccessor(0, Unsafe.SizeOf<LmuLockData>(), MemoryMappedFileAccess.ReadWrite);
            _lockEvent = TryOpenEvent(_names.LockEvent);
            _holdEvent = TryOpenEvent(_names.HoldEvent);
            _dataEvent = TryOpenEvent(_names.DataEvent);

            byte* data = null;
            _dataView.SafeMemoryMappedViewHandle.AcquirePointer(ref data);
            byte* lockPtr = null;
            _lockView.SafeMemoryMappedViewHandle.AcquirePointer(ref lockPtr);

            _memory = (LmuSharedMemory*)(data + _dataView.PointerOffset);
            _lock = (LmuLockData*)(lockPtr + _lockView.PointerOffset);
            _lastElapsed = double.NaN;
            _implausibleFrames = 0;
            IsLayoutIncompatible = false;
            return true;
        }
        catch (Exception ex) when (ex is FileNotFoundException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            // Jogo fechado ou versão sem a interface.
            Disconnect();
            IsLayoutIncompatible = false;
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
            if (!IsPlausible(_memory))
            {
                // Contagens fora do limite do SDK indicam campos em outros offsets (layout de outra versão).
                // Exige vários frames seguidos para não reagir a um frame isolado.
                if (++_implausibleFrames < ImplausibleFramesLimit)
                {
                    return ReadResult.NoNewData;
                }

                IsLayoutIncompatible = true;
                return ReadResult.LayoutMismatch;
            }

            _implausibleFrames = 0;
            if (telemetry.ActiveVehicles == 0)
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

    /// <summary>Invariantes do layout: as contagens de carros nunca passam do máximo do SDK.</summary>
    private static bool IsPlausible(LmuSharedMemory* memory) =>
        memory->Telemetry.ActiveVehicles <= LmuSharedMemory.MaxVehicles
        && (uint)memory->Scoring.ScoringInfo.NumVehicles <= LmuSharedMemory.MaxVehicles;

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

/// <summary>Nomes dos objetos de memória compartilhada e eventos do LMU.</summary>
internal sealed record LmuNames(string Data, string Lock, string LockEvent, string HoldEvent, string DataEvent)
{
    public static LmuNames Game { get; } = new(
        LmuSharedMemory.MapName,
        LmuSharedMemory.LockMapName,
        LmuSharedMemory.LockEventName,
        LmuSharedMemory.HoldEventName,
        LmuSharedMemory.DataEventName);
}
