using RaceSpotter.Core.Spotter;
using RaceSpotter.Core.Telemetry;
using RaceSpotter.Telemetry;

namespace RaceSpotter.Runtime;

/// <summary>
/// Um passo do loop de telemetria: conectar no jogo, ler, rodar o motor e entregar o aviso. Separado do
/// <see cref="SpotterService"/> para ser testado com fontes falsas e relógio controlado. Usado por uma única
/// thread; as propriedades de estado podem ser lidas de outras threads.
/// </summary>
internal sealed class TelemetryPump : IDisposable
{
    /// <summary>Intervalo entre tentativas de conexão.</summary>
    public static readonly TimeSpan ConnectInterval = TimeSpan.FromSeconds(1);

    /// <summary>Depois de um layout incompatível na leitura, espera este tempo antes de tentar o jogo de novo.</summary>
    public static readonly TimeSpan IncompatibleRetry = TimeSpan.FromSeconds(30);

    /// <summary>Sem dados por este tempo, confere se o jogo ainda está aberto.</summary>
    public static readonly TimeSpan LivenessTimeout = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan WaitTimeout = TimeSpan.FromMilliseconds(100);

    private readonly IReadOnlyList<(GameId Game, ITelemetrySource Source)> _sources;
    private readonly Func<GameId, bool> _isEnabled;
    private readonly Func<GameId> _runningGame;
    private readonly SpotterEngine _engine;
    private readonly Action<SpotterCall> _onCall;
    private readonly Action<bool, GameId>? _onConnectionChanged;
    private readonly TelemetryFrame _frame = new();

    private ITelemetrySource? _source;
    private TimeSpan _nextConnectAttempt;
    private TimeSpan _nextLivenessCheck;
    private TimeSpan _lastData;
    private TimeSpan _secondStart;
    private int _framesThisSecond;
    private int _fps;
    private volatile GameId _game;
    private volatile GameId _incompatibleGame;
    private volatile bool _awaitingSession;

    /// <param name="sources">Fontes de cada jogo, na ordem de tentativa.</param>
    /// <param name="isEnabled">Se o spotter está habilitado no jogo (configurações).</param>
    /// <param name="runningGame">Jogo aberto agora, consultado só quando os dados param.</param>
    /// <param name="engine">Motor do spotter.</param>
    /// <param name="onCall">Recebe cada aviso do motor.</param>
    /// <param name="onConnectionChanged">
    /// Avisado ao conectar (<c>true</c>, com o jogo conectado) e ao desconectar (<c>false</c>, com <see cref="GameId.None"/>).
    /// </param>
    public TelemetryPump(
        IReadOnlyList<(GameId Game, ITelemetrySource Source)> sources,
        Func<GameId, bool> isEnabled,
        Func<GameId> runningGame,
        SpotterEngine engine,
        Action<SpotterCall> onCall,
        Action<bool, GameId>? onConnectionChanged = null)
    {
        _sources = sources;
        _isEnabled = isEnabled;
        _runningGame = runningGame;
        _engine = engine;
        _onCall = onCall;
        _onConnectionChanged = onConnectionChanged;
    }

    /// <summary>Jogo conectado, ou <see cref="GameId.None"/>.</summary>
    public GameId Game => _game;

    public bool Connected => _game != GameId.None;

    /// <summary>Jogo aberto com layout incompatível (RN-23), ou <see cref="GameId.None"/>.</summary>
    public GameId IncompatibleGame => _incompatibleGame;

    /// <summary>Conectado com o jogo no menu, sem sessão (RN-22).</summary>
    public bool AwaitingSession => _awaitingSession;

    /// <summary>Frames de telemetria no último segundo.</summary>
    public int FramesPerSecond => Volatile.Read(ref _fps);

    /// <summary>
    /// Executa um passo. Devolve <c>false</c> quando não há jogo conectado: o chamador deve dormir um pouco
    /// antes do próximo passo.
    /// </summary>
    public bool Step(TimeSpan now)
    {
        if (_source is null)
        {
            Volatile.Write(ref _fps, 0);
            if (_incompatibleGame != GameId.None && !_isEnabled(_incompatibleGame))
            {
                // Jogo desligado nas configurações durante a espera de 30 s: o aviso some na hora.
                _incompatibleGame = GameId.None;
            }

            if (now < _nextConnectAttempt)
            {
                return false;
            }

            _nextConnectAttempt = now + ConnectInterval;
            if (TryConnectAny() is not { } source)
            {
                return false;
            }

            _source = source;
            _game = source.Game;
            _lastData = now;
            _engine.Reset();
            _onConnectionChanged?.Invoke(true, _game);
        }

        if (!_isEnabled(_source.Game))
        {
            Disconnect();
            return true;
        }

        _source.WaitForData(WaitTimeout);
        var result = _source.Read(_frame);
        if (result is ReadResult.NotConnected or ReadResult.LayoutMismatch)
        {
            if (result == ReadResult.LayoutMismatch)
            {
                // Não ler dados de outra versão (RN-23): avisa e só tenta esse jogo de novo mais tarde.
                _incompatibleGame = _source.Game;
                _nextConnectAttempt = now + IncompatibleRetry;
            }

            Disconnect();
            return true;
        }

        _awaitingSession = _source.IsAwaitingSession;
        if (result == ReadResult.NewData)
        {
            if (_incompatibleGame != GameId.None)
            {
                _incompatibleGame = GameId.None;
            }

            _lastData = now;
            _framesThisSecond++;
            var call = _engine.Update(_frame);
            if (call != SpotterCall.None)
            {
                _onCall(call);
            }
        }
        else if (now - _lastData > LivenessTimeout && now >= _nextLivenessCheck)
        {
            // Sem dados há 5 s: menu/pausa ou jogo fechado? Só aqui vale consultar os processos.
            _nextLivenessCheck = now + LivenessTimeout;
            if (_runningGame() != _source.Game)
            {
                Disconnect();
                return true;
            }
        }

        if (now - _secondStart >= TimeSpan.FromSeconds(1))
        {
            Volatile.Write(ref _fps, _framesThisSecond);
            _framesThisSecond = 0;
            _secondStart = now;
        }

        return true;
    }

    public void Dispose()
    {
        foreach (var (_, source) in _sources)
        {
            source.Dispose();
        }
    }

    private ITelemetrySource? TryConnectAny()
    {
        foreach (var (game, candidate) in _sources)
        {
            if (!_isEnabled(game))
            {
                // O aviso de um jogo desligado já foi apagado no início do Step.
                continue;
            }

            if (candidate.TryConnect())
            {
                return candidate;
            }

            if (candidate.IsLayoutIncompatible)
            {
                _incompatibleGame = game;
            }
            else if (_incompatibleGame == game)
            {
                // O jogo fechou: some o aviso.
                _incompatibleGame = GameId.None;
            }
        }

        return null;
    }

    private void Disconnect()
    {
        _source?.Disconnect();
        _source = null;
        _game = GameId.None;
        _awaitingSession = false;
        _engine.Reset();
        _onConnectionChanged?.Invoke(false, GameId.None);
    }
}
