using RaceSpotter.Core.Telemetry;

namespace RaceSpotter.Core.Spotter;

/// <summary>
/// Motor do spotter: recebe frames de telemetria e decide o que falar.
/// </summary>
/// <remarks>
/// <para>Funcionamento em três etapas por frame:</para>
/// <list type="number">
/// <item>Atualiza o rastro de cada carro, indexado pelo id do jogo, e estima a velocidade por Δposição/Δtempo.</item>
/// <item>Conta os carros ao lado (geometria no referencial do jogador ou indicação nativa do jogo).</item>
/// <item>Para cada lado, compara o observado com o que já foi anunciado. Aumentos exigem confirmação,
/// reduções exigem o atraso do "livre". O "livre" só sai para algo anunciado (RF-03).</item>
/// </list>
/// <para>Não aloca memória em <see cref="Update"/>. Não é thread-safe: use a partir de uma única thread.
/// Só <see cref="Options"/> pode ser trocado de outra thread.</para>
/// </remarks>
public sealed class SpotterEngine
{
    /// <summary>Maior id de carro aceito por padrão.</summary>
    public const int DefaultMaxCarId = 1023;

    private const int MaxPerSide = 2;
    private const float MaxPlausibleSpeed = 150f; // m/s; acima disso é teletransporte (reset, replay).

    private readonly CarTrack[] _tracks;
    private SpotterOptions _options;
    private long _frameNumber;
    private SideState _left;
    private SideState _right;
    private long _lastCallMicros;
    private SpotterCall _lastStateCall;

    public SpotterEngine(SpotterOptions? options = null, int maxCarId = DefaultMaxCarId)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxCarId);
        _options = options ?? SpotterOptions.Default;
        _tracks = new CarTrack[maxCarId + 1];
        _left = SideState.Empty;
        _right = SideState.Empty;
    }

    /// <summary>Parâmetros em uso. Pode ser trocado a qualquer momento, inclusive de outra thread.</summary>
    public SpotterOptions Options
    {
        get => Volatile.Read(ref _options);
        set => Volatile.Write(ref _options, value ?? throw new ArgumentNullException(nameof(value)));
    }

    /// <summary>Carros à esquerda já anunciados ao piloto (0–2). Útil para o radar da UI.</summary>
    public int AnnouncedLeft => _left.Announced;

    /// <summary>Carros à direita já anunciados ao piloto (0–2).</summary>
    public int AnnouncedRight => _right.Announced;

    /// <summary>Processa um frame novo e devolve o aviso a falar, ou <see cref="SpotterCall.None"/>.</summary>
    public SpotterCall Update(TelemetryFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        var options = Options;
        var now = frame.TimeMicros;
        _frameNumber++;

        var cars = frame.Cars.AsSpan(0, Math.Clamp(frame.CarCount, 0, frame.Cars.Length));
        UpdateTracks(cars, now, options);

        if (!TryGetActivePlayer(frame, cars, options, out var player))
        {
            ResetSilently(cars);
            return SpotterCall.None;
        }

        int left, right;
        if (frame.SideHint != SideHint.Unavailable)
        {
            (left, right) = FromHint(frame.SideHint);
        }
        else
        {
            CountSides(frame, cars, player, options, out left, out right);
        }

        return Advance(left, right, now, options);
    }

    /// <summary>Esquece tudo o que foi anunciado e os rastros dos carros (ex.: sessão nova).</summary>
    public void Reset()
    {
        Array.Clear(_tracks);
        _left = SideState.Empty;
        _right = SideState.Empty;
        _lastCallMicros = 0;
        _lastStateCall = SpotterCall.None;
    }

    private void UpdateTracks(ReadOnlySpan<CarSample> cars, long now, SpotterOptions options)
    {
        var maxGapMicros = ToMicros(options.MaxSampleGap);
        var smoothing = Math.Clamp(options.VelocitySmoothing, 0.01f, 1f);

        foreach (ref readonly var car in cars)
        {
            if (!car.Valid || (uint)car.Id >= (uint)_tracks.Length)
            {
                continue;
            }

            ref var track = ref _tracks[car.Id];
            var continuous = track.LastFrame == _frameNumber - 1;

            if (!continuous)
            {
                // Carro novo ou que sumiu por um tempo: começa do zero.
                track.HasVelocity = false;
                track.Side = 0;
            }
            else if (now > track.TimeMicros && now - track.TimeMicros <= maxGapMicros)
            {
                var dt = (now - track.TimeMicros) / 1_000_000f;
                var vx = (car.X - track.X) / dt;
                var vz = (car.Z - track.Z) / dt;

                if ((vx * vx) + (vz * vz) > MaxPlausibleSpeed * MaxPlausibleSpeed)
                {
                    track.HasVelocity = false;
                    track.Side = 0;
                }
                else if (track.HasVelocity)
                {
                    track.Vx += smoothing * (vx - track.Vx);
                    track.Vz += smoothing * (vz - track.Vz);
                }
                else
                {
                    track.Vx = vx;
                    track.Vz = vz;
                    track.HasVelocity = true;
                }
            }
            else if (now - track.TimeMicros > maxGapMicros)
            {
                track.HasVelocity = false;
            }

            track.X = car.X;
            track.Z = car.Z;
            track.TimeMicros = now;
            track.LastFrame = _frameNumber;
        }
    }

    private static bool TryGetActivePlayer(TelemetryFrame frame, ReadOnlySpan<CarSample> cars, SpotterOptions options, out CarSample player)
    {
        player = default;
        if (frame.Status != FrameStatus.None || (uint)frame.PlayerIndex >= (uint)cars.Length)
        {
            return false;
        }

        player = cars[frame.PlayerIndex];
        return player.Valid && !player.InPit && player.Speed >= options.MinPlayerSpeed;
    }

    private void CountSides(TelemetryFrame frame, ReadOnlySpan<CarSample> cars, in CarSample player, SpotterOptions options, out int left, out int right)
    {
        var length = frame.PlayerCarLength > 0 ? frame.PlayerCarLength : options.CarLength;
        var width = frame.PlayerCarWidth > 0 ? frame.PlayerCarWidth : options.CarWidth;
        var sin = MathF.Sin(player.Yaw);
        var cos = MathF.Cos(player.Yaw);
        var maxHeadingRad = options.MaxHeadingDifferenceDegrees * (MathF.PI / 180f);

        var hasPlayerTrack = (uint)player.Id < (uint)_tracks.Length;
        var playerTrack = hasPlayerTrack ? _tracks[player.Id] : default;

        var leftSpread = new SpreadCounter();
        var rightSpread = new SpreadCounter();

        for (var i = 0; i < cars.Length; i++)
        {
            ref readonly var car = ref cars[i];
            if (i == frame.PlayerIndex || !car.Valid || (uint)car.Id >= (uint)_tracks.Length)
            {
                continue;
            }

            ref var track = ref _tracks[car.Id];
            if (car.InPit && options.IgnoreCarsInPit)
            {
                track.Side = 0;
                continue;
            }

            var dx = car.X - player.X;
            var dz = car.Z - player.Z;
            if (MathF.Abs(dx) > options.RegionRadius || MathF.Abs(dz) > options.RegionRadius)
            {
                track.Side = 0;
                continue;
            }

            // Referencial do jogador: longitudinal > 0 = à frente; lateral > 0 = à direita.
            var longitudinal = (dx * sin) + (dz * cos);
            var lateral = (dx * cos) - (dz * sin);
            var absLateral = MathF.Abs(lateral);
            var side = lateral > 0 ? 1 : -1;
            var continuing = track.Side == side;

            var limit = continuing ? length + options.ClearGap : length;
            if (absLateral > options.MaxLateralDistance || MathF.Abs(longitudinal) >= limit)
            {
                track.Side = 0;
                continue;
            }

            if (!continuing && !IsNewOverlapPlausible(car, player, track, playerTrack, hasPlayerTrack, absLateral, width, maxHeadingRad, options))
            {
                track.Side = 0;
                continue;
            }

            track.Side = (sbyte)side;
            if (side < 0)
            {
                leftSpread.Add(absLateral);
            }
            else
            {
                rightSpread.Add(absLateral);
            }
        }

        left = leftSpread.Count(width);
        right = rightSpread.Count(width);
    }

    private static bool IsNewOverlapPlausible(
        in CarSample car,
        in CarSample player,
        in CarTrack track,
        in CarTrack playerTrack,
        bool hasPlayerTrack,
        float absLateral,
        float width,
        float maxHeadingRad,
        SpotterOptions options)
    {
        // Mais perto que uma largura é o mesmo "trilho" (atrás ou à frente), não ao lado.
        if (absLateral < width)
        {
            return false;
        }

        // Sem velocidade conhecida dos dois não dá para descartar quem passa muito rápido.
        if (!track.HasVelocity || !hasPlayerTrack || !playerTrack.HasVelocity)
        {
            return false;
        }

        var rvx = track.Vx - playerTrack.Vx;
        var rvz = track.Vz - playerTrack.Vz;
        if ((rvx * rvx) + (rvz * rvz) >= options.MaxClosingSpeed * options.MaxClosingSpeed)
        {
            return false;
        }

        if (car.HasYaw && player.HasYaw && AngleBetween(car.Yaw, player.Yaw) > maxHeadingRad)
        {
            return false;
        }

        return true;
    }

    private SpotterCall Advance(int observedLeft, int observedRight, long now, SpotterOptions options)
    {
        var oldLeft = _left.Announced;
        var oldRight = _right.Announced;

        _left.Step(observedLeft, now, options);
        _right.Step(observedRight, now, options);

        var newLeft = _left.Announced;
        var newRight = _right.Announced;

        if (newLeft == oldLeft && newRight == oldRight)
        {
            if ((newLeft | newRight) != 0 && now - _lastCallMicros >= ToMicros(options.StillThereInterval))
            {
                _lastCallMicros = now;
                return SpotterCall.StillThere;
            }

            return SpotterCall.None;
        }

        var call = Describe(oldLeft, oldRight, newLeft, newRight);
        if (IsClear(call))
        {
            _lastStateCall = SpotterCall.None;
        }
        else if (call == _lastStateCall)
        {
            // Ex.: dois à esquerda → um de cada lado continua "três lado a lado, no meio" já dito.
            return SpotterCall.None;
        }
        else
        {
            _lastStateCall = call;
        }

        _lastCallMicros = now;
        return call;
    }

    private static bool IsClear(SpotterCall call) =>
        call is SpotterCall.ClearLeft or SpotterCall.ClearRight or SpotterCall.ClearAllRound;

    private static SpotterCall Describe(int oldLeft, int oldRight, int newLeft, int newRight)
    {
        if (newLeft == 0 && newRight == 0)
        {
            return (oldLeft > 0 && oldRight > 0) ? SpotterCall.ClearAllRound
                : oldLeft > 0 ? SpotterCall.ClearLeft
                : SpotterCall.ClearRight;
        }

        var increased = newLeft > oldLeft || newRight > oldRight;
        if (!increased)
        {
            if (newLeft == 0 && oldLeft > 0)
            {
                return SpotterCall.ClearLeft;
            }

            if (newRight == 0 && oldRight > 0)
            {
                return SpotterCall.ClearRight;
            }
        }

        return (newLeft, newRight) switch
        {
            ( > 0, > 0) => SpotterCall.ThreeWideMiddle,
            ( >= 2, _) => SpotterCall.ThreeWideYouOnRight,
            (_, >= 2) => SpotterCall.ThreeWideYouOnLeft,
            ( > 0, _) => SpotterCall.CarLeft,
            _ => SpotterCall.CarRight,
        };
    }

    private void ResetSilently(ReadOnlySpan<CarSample> cars)
    {
        _left = SideState.Empty;
        _right = SideState.Empty;
        _lastStateCall = SpotterCall.None;
        foreach (ref readonly var car in cars)
        {
            if ((uint)car.Id < (uint)_tracks.Length)
            {
                _tracks[car.Id].Side = 0;
            }
        }
    }

    private static (int Left, int Right) FromHint(SideHint hint) => hint switch
    {
        SideHint.CarLeft => (1, 0),
        SideHint.CarRight => (0, 1),
        SideHint.CarLeftRight => (1, 1),
        SideHint.TwoCarsLeft => (2, 0),
        SideHint.TwoCarsRight => (0, 2),
        _ => (0, 0),
    };

    private static float AngleBetween(float a, float b)
    {
        var diff = MathF.Abs(a - b) % (2 * MathF.PI);
        return diff > MathF.PI ? (2 * MathF.PI) - diff : diff;
    }

    private static long ToMicros(TimeSpan value) => value.Ticks / TimeSpan.TicksPerMicrosecond;

    /// <summary>Rastro de um carro entre frames.</summary>
    private struct CarTrack
    {
        public long LastFrame;
        public long TimeMicros;
        public float X;
        public float Z;
        public float Vx;
        public float Vz;
        public bool HasVelocity;
        public sbyte Side; // −1 esquerda, 0 nenhum, +1 direita (no frame anterior)
    }

    /// <summary>Estado anunciado e mudança pendente de um lado.</summary>
    private struct SideState
    {
        public static readonly SideState Empty = new() { PendingSinceMicros = -1 };

        public int Announced;
        public int PendingTarget;
        public long PendingSinceMicros;

        public void Step(int observed, long now, SpotterOptions options)
        {
            observed = Math.Min(observed, MaxPerSide);
            if (observed == Announced)
            {
                PendingSinceMicros = -1;
                return;
            }

            if (PendingSinceMicros < 0 || observed != PendingTarget)
            {
                PendingTarget = observed;
                PendingSinceMicros = now;
            }

            var required = observed > Announced
                ? (Announced == 0 ? options.OverlapConfirm : options.ThreeWideConfirm)
                : options.ClearDelay;

            if (now - PendingSinceMicros >= ToMicros(required))
            {
                Announced = observed;
                PendingSinceMicros = -1;
            }
        }
    }

    /// <summary>Conta carros de um lado, tratando fila indiana (mesma faixa) como um só.</summary>
    private struct SpreadCounter
    {
        private int _count;
        private float _min;
        private float _max;

        public void Add(float absLateral)
        {
            if (_count == 0)
            {
                _min = absLateral;
                _max = absLateral;
            }
            else
            {
                _min = MathF.Min(_min, absLateral);
                _max = MathF.Max(_max, absLateral);
            }

            _count++;
        }

        public readonly int Count(float width) =>
            _count >= 2 && (_max - _min) < width ? 1 : Math.Min(_count, MaxPerSide);
    }
}
