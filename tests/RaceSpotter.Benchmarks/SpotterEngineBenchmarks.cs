using BenchmarkDotNet.Attributes;
using RaceSpotter.Core.Spotter;
using RaceSpotter.Core.Telemetry;

namespace RaceSpotter.Benchmarks;

/// <summary>
/// T018: custo de <see cref="SpotterEngine.Update"/> com um grid cheio. Meta: &lt; 5 µs e 0 B por frame.
/// </summary>
[MemoryDiagnoser]
[InProcess] // Sem processo filho: funciona também onde políticas bloqueiam exes recém-compilados.
public class SpotterEngineBenchmarks
{
    private const int FrameCount = 600;
    private const long FrameMicros = 16_667;

    private TelemetryFrame[] _frames = [];
    private SpotterEngine _engine = null!;
    private int _index;
    private long _lap;

    [Params(16, 64)]
    public int Cars { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _engine = new SpotterEngine();
        _frames = new TelemetryFrame[FrameCount];
        for (var n = 0; n < FrameCount; n++)
        {
            var frame = new TelemetryFrame { PlayerIndex = 0, CarCount = Cars };
            for (var i = 0; i < Cars; i++)
            {
                // Pelotão em 4 faixas; o jogador (id 0) no meio; rivais um pouco mais rápidos.
                var lane = i % 4;
                var row = (i / 4) - (Cars / 8);
                var speed = i == 0 ? 40f : 40f + (0.5f * lane);
                frame.Cars[i] = new CarSample
                {
                    Id = i,
                    X = i == 0 ? 0 : (lane - 1.5f) * 3f,
                    Z = (speed * n * FrameMicros / 1_000_000f) + (i == 0 ? 0 : row * 6f),
                    Yaw = 0,
                    HasYaw = true,
                    Speed = speed,
                    Valid = true,
                };
            }

            _frames[n] = frame;
        }
    }

    [Benchmark]
    public SpotterCall Update()
    {
        var frame = _frames[_index];
        frame.TimeMicros = ((_lap * FrameCount) + _index) * FrameMicros;

        if (++_index == FrameCount)
        {
            _index = 0;
            _lap++;
        }

        return _engine.Update(frame);
    }
}
