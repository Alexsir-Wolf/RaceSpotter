using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using RaceSpotter.Core.Spotter;
using RaceSpotter.Core.Telemetry;
using RaceSpotter.Telemetry;
using RaceSpotter.Telemetry.Recording;

[assembly: SupportedOSPlatform("windows")]

// rsrecorder: grava a telemetria de um jogo (.rsrec) mostrando ao vivo o que o spotter falaria,
// ou reproduz uma gravação pelo motor do spotter.
//
//   rsrecorder record <arquivo.rsrec> [jogo]   (jogo: lmu; sem jogo = detecta o que estiver aberto)
//   rsrecorder replay <arquivo.rsrec>
Console.OutputEncoding = System.Text.Encoding.UTF8;

return args switch
{
    ["record", var path] => Record(path, game: null),
    ["record", var path, var game] => Record(path, ParseGame(game)),
    ["replay", var path] => Replay(path),
    _ => Usage(),
};

static int Usage()
{
    Console.Error.WriteLine("uso:");
    Console.Error.WriteLine("  rsrecorder record <arquivo.rsrec> [lmu]   grava e mostra os avisos ao vivo (Ctrl+C para parar)");
    Console.Error.WriteLine("  rsrecorder replay <arquivo.rsrec>         reproduz a gravação pelo motor do spotter");
    return 1;
}

static GameId? ParseGame(string value) => value.ToLowerInvariant() switch
{
    "lmu" => GameId.LeMansUltimate,
    _ => throw new ArgumentException($"Jogo desconhecido: {value}. Disponíveis: lmu."),
};

static int Record(string path, GameId? game)
{
    var detector = new GameDetector();
    Console.WriteLine("Aguardando um jogo suportado… (Ctrl+C para cancelar)");

    using var cancel = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        cancel.Cancel();
    };

    var target = GameId.None;
    ITelemetrySource? source = null;
    while (!cancel.IsCancellationRequested)
    {
        target = game ?? detector.Detect();
        if (target != GameId.None)
        {
            source ??= TelemetrySources.Create(target);
            if (source is null)
            {
                Console.Error.WriteLine($"{target}: adaptador ainda não implementado.");
                return 2;
            }

            if (source.TryConnect())
            {
                break;
            }
        }

        Thread.Sleep(1000);
    }

    if (source is null || !source.IsConnected)
    {
        source?.Dispose();
        return 0;
    }

    using (source)
    {
        Console.WriteLine($"Conectado: {target}. Gravando em {Path.GetFullPath(path)}");
        using var file = File.Create(path);
        using var writer = new TelemetryRecordingWriter(file, target);
        var frame = new TelemetryFrame();
        var engine = new SpotterEngine();
        var clock = Stopwatch.StartNew();
        var lastReport = TimeSpan.Zero;
        long framesThisSecond = 0;

        while (!cancel.IsCancellationRequested)
        {
            source.WaitForData(TimeSpan.FromMilliseconds(200));
            var result = source.Read(frame);
            if (result is ReadResult.NotConnected or ReadResult.LayoutMismatch)
            {
                Console.Error.WriteLine($"Leitura interrompida: {result}.");
                break;
            }

            if (result != ReadResult.NewData)
            {
                continue;
            }

            writer.Write(frame);
            framesThisSecond++;

            var call = engine.Update(frame);
            if (call != SpotterCall.None)
            {
                Console.WriteLine($"{clock.Elapsed:mm\\:ss\\.fff}  >> {call}");
            }

            if (clock.Elapsed - lastReport >= TimeSpan.FromSeconds(1))
            {
                Console.WriteLine($"{clock.Elapsed:mm\\:ss}  {framesThisSecond,3} Hz  {Describe(frame)}");
                framesThisSecond = 0;
                lastReport = clock.Elapsed;
            }
        }

        writer.Flush();
        Console.WriteLine($"{writer.FrameCount} frames gravados.");
    }

    return 0;
}

static int Replay(string path)
{
    using var file = File.OpenRead(path);
    using var reader = new TelemetryRecordingReader(file);
    var frame = new TelemetryFrame();
    var engine = new SpotterEngine();
    long frames = 0;
    long? start = null;

    Console.WriteLine($"Gravação de {reader.Game}");
    while (reader.TryReadNext(frame))
    {
        frames++;
        start ??= frame.TimeMicros;
        var call = engine.Update(frame);
        if (call != SpotterCall.None)
        {
            var t = TimeSpan.FromMicroseconds(frame.TimeMicros - start.Value);
            Console.WriteLine($"{t:mm\\:ss\\.fff}  >> {call}");
        }
    }

    Console.WriteLine($"{frames} frames reproduzidos.");
    return 0;
}

static string Describe(TelemetryFrame frame)
{
    if ((uint)frame.PlayerIndex >= (uint)frame.CarCount)
    {
        return $"sem carro do jogador · {frame.CarCount} carros · {frame.Status}";
    }

    var p = frame.Cars[frame.PlayerIndex];
    var nearest = float.MaxValue;
    for (var i = 0; i < frame.CarCount; i++)
    {
        if (i == frame.PlayerIndex || !frame.Cars[i].Valid)
        {
            continue;
        }

        var dx = frame.Cars[i].X - p.X;
        var dz = frame.Cars[i].Z - p.Z;
        nearest = MathF.Min(nearest, MathF.Sqrt((dx * dx) + (dz * dz)));
    }

    var inv = CultureInfo.InvariantCulture;
    var near = nearest == float.MaxValue ? "—" : nearest.ToString("F1", inv) + " m";
    return string.Create(inv, $"{frame.CarCount} carros · {p.Speed * 3.6f:F0} km/h · rumo {p.Yaw * 180 / MathF.PI:F0}° · mais próximo {near} · {frame.Status}");
}
