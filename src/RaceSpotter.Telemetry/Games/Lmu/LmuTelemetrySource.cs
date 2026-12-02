using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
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

    /// <summary>Última fase de jogo documentada no SDK (9 = pausado).</summary>
    private const byte MaxGamePhase = 9;

    private const int PageSize = 4096;

    /// <summary>Sem os eventos do jogo (menu), intervalo entre as tentativas de abri-los.</summary>
    internal static readonly TimeSpan DefaultEventProbeInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Capacidade esperada do <c>LMU_Data</c>: o tamanho do layout arredondado para a página, que é como o
    /// Windows informa o tamanho de um mapeamento.
    /// </summary>
    internal static readonly long ExpectedCapacity =
        (Unsafe.SizeOf<LmuSharedMemory>() + PageSize - 1) / PageSize * PageSize;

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
    private readonly long _eventProbeTicks;
    private readonly Func<long> _clock;
    private long _nextEventProbe;

    public LmuTelemetrySource()
        : this(LmuNames.Game, DefaultEventProbeInterval)
    {
    }

    /// <summary>
    /// Nomes alternativos dos objetos do jogo, intervalo de procura dos eventos e relógio (em ticks do
    /// <see cref="Stopwatch"/>), para testes.
    /// </summary>
    internal LmuTelemetrySource(LmuNames names, TimeSpan eventProbeInterval, Func<long>? clock = null)
    {
        _names = names;
        _eventProbeTicks = (long)(eventProbeInterval.TotalSeconds * Stopwatch.Frequency);
        _clock = clock ?? Stopwatch.GetTimestamp;
    }

    /// <inheritdoc cref="LmuTelemetrySource(LmuNames, TimeSpan, Func{long})"/>
    internal LmuTelemetrySource(LmuNames names)
        : this(names, DefaultEventProbeInterval)
    {
    }

    public GameId Game => GameId.LeMansUltimate;

    public bool IsConnected => _memory != null;

    public bool IsLayoutIncompatible { get; private set; }

    public bool IsAwaitingSession { get; private set; }

    /// <summary>A leitura segue os eventos de dado novo do jogo, em vez de polling de 10 ms (RN-31).</summary>
    [MemberNotNullWhen(true, nameof(_holdEvent), nameof(_dataEvent))]
    internal bool UsesGameEvents => _holdEvent is not null && _dataEvent is not null;

    public bool TryConnect()
    {
        if (IsConnected)
        {
            return true;
        }

        try
        {
            _dataMap = MemoryMappedFile.OpenExisting(_names.Data, MemoryMappedFileRights.Read);

            // Mapeia o objeto inteiro para saber o tamanho publicado pelo jogo (RN-23). O Windows informa o
            // tamanho arredondado para a página de 4 KB: tamanho diferente desse = layout de outra versão.
            // Uma mudança menor que o resto da página passa por aqui e fica com as invariantes do Read.
            _dataView = _dataMap.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            if (_dataView.Capacity != ExpectedCapacity)
            {
                Disconnect();
                IsLayoutIncompatible = true;
                return false;
            }

            _lockMap = MemoryMappedFile.OpenExisting(_names.Lock, MemoryMappedFileRights.ReadWrite);
            _lockView = _lockMap.CreateViewAccessor(0, Unsafe.SizeOf<LmuLockData>(), MemoryMappedFileAccess.ReadWrite);
            OpenEvents();
            _nextEventProbe = _clock() + _eventProbeTicks;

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
        if (!UsesGameEvents && IsConnected && _clock() >= _nextEventProbe)
        {
            // No menu o jogo ainda não criou os eventos: quando aparecerem, passa a usá-los sem reconectar (RN-31).
            // Exceção registrada ao ADR-002: cada procura sem sucesso aloca ~96 B (o SafeWaitHandle do P/Invoke),
            // no máximo uma vez por intervalo e só enquanto os eventos não existem. Com eventos, a espera não aloca.
            _nextEventProbe = _clock() + _eventProbeTicks;
            OpenEvents();
        }

        if (!UsesGameEvents)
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

            // Memória zerada: jogo no menu ou carregando, sem sessão (RN-22).
            IsAwaitingSession = telemetry.ActiveVehicles == 0;
            if (IsAwaitingSession)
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
        IsAwaitingSession = false;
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

    /// <summary>
    /// Invariantes do layout, tiradas dos limites documentados no SDK: contagens de carros até o máximo, índice
    /// do jogador dentro dos carros ativos, fase de jogo de 0 a 9 e <c>mInRealtime</c> booleano. Campos em
    /// outros offsets quebram alguma delas.
    /// </summary>
    private static bool IsPlausible(LmuSharedMemory* memory)
    {
        ref var telemetry = ref memory->Telemetry;
        ref var info = ref memory->Scoring.ScoringInfo;
        return telemetry.ActiveVehicles <= LmuSharedMemory.MaxVehicles
            && (uint)info.NumVehicles <= LmuSharedMemory.MaxVehicles
            && (telemetry.PlayerHasVehicle == 0 || telemetry.ActiveVehicles == 0 || telemetry.PlayerVehicleIdx < telemetry.ActiveVehicles)
            && info.GamePhase <= MaxGamePhase
            && info.InRealtime <= 1;
    }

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

    /// <summary>Abre os eventos do jogo que ainda não foram abertos.</summary>
    private void OpenEvents()
    {
        _lockEvent ??= TryOpenEvent(_names.LockEvent);
        _holdEvent ??= TryOpenEvent(_names.HoldEvent);
        _dataEvent ??= TryOpenEvent(_names.DataEvent);
    }

    private static EventWaitHandle? TryOpenEvent(string name)
    {
        try
        {
            // TryOpenExisting não lança exceção quando o evento ainda não existe (caso comum no menu).
            return EventWaitHandle.TryOpenExisting(name, out var handle) ? handle : null;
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
