using RaceSpotter.Core.Spotter;
using RaceSpotter.Core.Telemetry;

namespace RaceSpotter.Core.Tests.Spotter;

/// <summary>Posição de um rival relativa ao jogador no instante t: lateral (&gt;0 = direita) e longitudinal (&gt;0 = à frente).</summary>
internal readonly record struct Relative(float Lateral, float Longitudinal, float YawOffset = 0f, bool InPit = false);

/// <summary>
/// Simula uma corrida simples a 60 Hz: o jogador anda em linha reta com rumo fixo e os rivais
/// seguem posições relativas a ele. Devolve os avisos emitidos com o instante em segundos.
/// </summary>
internal sealed class Scenario
{
    public const double Hz = 60;

    public float PlayerYaw { get; init; }
    public float PlayerSpeed { get; init; } = 40f;
    public FrameStatus Status { get; init; }
    public double Duration { get; init; } = 12;
    public SpotterOptions Options { get; init; } = SpotterOptions.Default;

    /// <summary>Embaralha a ordem dos carros no array a cada frame (os ids não mudam).</summary>
    public bool ShuffleOrder { get; init; }

    /// <summary>Indicação nativa por instante; quando definida, o jogo "fornece" os lados.</summary>
    public Func<double, SideHint>? Hint { get; init; }

    public List<(double Time, SpotterCall Call)> Run(params Func<double, Relative?>[] rivals)
    {
        var engine = new SpotterEngine(Options);
        var frame = new TelemetryFrame();
        var calls = new List<(double, SpotterCall)>();
        var random = new Random(42);
        var order = Enumerable.Range(0, rivals.Length + 1).ToArray();

        var frames = (int)(Duration * Hz);
        for (var n = 0; n <= frames; n++)
        {
            var t = n / Hz;
            Fill(frame, t, rivals, order);
            if (ShuffleOrder)
            {
                random.Shuffle(order);
            }

            var call = engine.Update(frame);
            if (call != SpotterCall.None)
            {
                calls.Add((t, call));
            }
        }

        return calls;
    }

    private void Fill(TelemetryFrame frame, double t, Func<double, Relative?>[] rivals, int[] order)
    {
        var sin = MathF.Sin(PlayerYaw);
        var cos = MathF.Cos(PlayerYaw);
        var travelled = (float)(PlayerSpeed * t);
        var px = 100f + (sin * travelled);
        var pz = -50f + (cos * travelled);

        frame.TimeMicros = (long)(t * 1_000_000);
        frame.Status = Status;
        frame.SideHint = Hint?.Invoke(t) ?? SideHint.Unavailable;
        frame.CarCount = 0;

        for (var slot = 0; slot < order.Length; slot++)
        {
            var id = order[slot];
            CarSample sample;
            if (id == 0)
            {
                sample = new CarSample { Id = 0, X = px, Z = pz, Yaw = PlayerYaw, HasYaw = true, Speed = PlayerSpeed, Valid = true };
                frame.PlayerIndex = frame.CarCount;
            }
            else
            {
                var rel = rivals[id - 1](t);
                if (rel is null)
                {
                    continue;
                }

                var r = rel.Value;
                sample = new CarSample
                {
                    Id = id,
                    X = px + (sin * r.Longitudinal) + (cos * r.Lateral),
                    Z = pz + (cos * r.Longitudinal) - (sin * r.Lateral),
                    Yaw = PlayerYaw + r.YawOffset,
                    HasYaw = true,
                    Speed = PlayerSpeed,
                    InPit = r.InPit,
                    Valid = true,
                };
            }

            frame.Cars[frame.CarCount++] = sample;
        }
    }
}
