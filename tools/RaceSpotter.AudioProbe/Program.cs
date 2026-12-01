using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using RaceSpotter.Audio;
using RaceSpotter.Audio.Windows;

[assembly: SupportedOSPlatform("windows")]

// audioprobe: abre a saída de áudio padrão (WASAPI) e mede a latência de interrupção do spotter.
//   audioprobe          mede em silêncio (volume 0)
//   audioprobe --som    toca de verdade (volume baixo) para ouvir o efeito de rádio e a interrupção
Console.OutputEncoding = System.Text.Encoding.UTF8;
var audible = args.Contains("--som");
const int Rounds = 30;

var mixer = new VoiceMixer { Volume = audible ? 0.25f : 0f };
using var output = new WasapiOutput(mixer) { LowLatency = !args.Contains("--classico") };
var info = output.Start();
var inv = CultureInfo.InvariantCulture;

Console.WriteLine(string.Create(inv, $"Dispositivo: {info.SampleRate} Hz, {info.Channels} canais · modo {(output.UsingLowLatency ? "baixa latência (IAudioClient3)" : "clássico")} · período do motor {(output.EnginePeriodFrames > 0 ? (output.EnginePeriodFrames * 1000.0 / info.SampleRate).ToString("F2", inv) + " ms" : "padrão")}"));
Console.WriteLine(string.Create(inv, $"Buffer: {info.BufferFrames} frames ({info.BufferDuration.TotalMilliseconds:F2} ms) · período padrão {info.DevicePeriod.TotalMilliseconds:F2} ms · mínimo {info.MinimumPeriod.TotalMilliseconds:F2} ms · latência do stream {info.StreamLatency.TotalMilliseconds:F2} ms"));
Console.WriteLine(audible ? "Tocando (volume 25%)…" : "Medindo em silêncio (use --som para ouvir)…");

var chief = Synthetic("chefe", seconds: 2.0, pitch: 140, info.SampleRate);
var spotter = Synthetic("spotter", seconds: 0.5, pitch: 220, info.SampleRate);

var queueMs = new List<double>();
var totalMs = new List<double>();
for (var round = 0; round < Rounds; round++)
{
    mixer.TryPlay(chief, VoicePriority.Normal, applyRadio: true);
    Thread.Sleep(250);

    var before = mixer.PlayedCount;
    mixer.TryPlay(spotter, VoicePriority.Spotter, applyRadio: true);
    var waited = Stopwatch.StartNew();
    while (mixer.PlayedCount == before && waited.ElapsedMilliseconds < 500)
    {
        Thread.SpinWait(50);
    }

    // Do pedido até a fala nova começar a ser escrita no buffer, mais o áudio que já estava na fila do
    // dispositivo (padding) e o fade de 3 ms do corte.
    var queue = mixer.LastStartLatency.TotalMilliseconds;
    var buffered = output.LastPaddingFrames * 1000.0 / info.SampleRate;
    queueMs.Add(queue);
    totalMs.Add(queue + buffered + 3.0);
    Thread.Sleep(600);
}

output.Stop();
if (output.Fault is not null)
{
    Console.Error.WriteLine($"A saída falhou durante a medição: {output.Fault.Message}");
    return 1;
}

Console.WriteLine();
Console.WriteLine(string.Create(inv, $"Interrupção ({Rounds} rodadas):"));
Console.WriteLine(string.Create(inv, $"  até o render começar a fala nova   p50 {Percentile(queueMs, 50):F2} ms · p99 {Percentile(queueMs, 99):F2} ms"));
Console.WriteLine(string.Create(inv, $"  até soar (com buffer do dispositivo) p50 {Percentile(totalMs, 50):F2} ms · p99 {Percentile(totalMs, 99):F2} ms"));
return 0;

static double Percentile(List<double> values, int p)
{
    var sorted = values.Order().ToArray();
    var index = (int)Math.Ceiling(p / 100.0 * sorted.Length) - 1;
    return sorted[Math.Clamp(index, 0, sorted.Length - 1)];
}

// Sinal sintético parecido com voz: fundamental com harmônicos e modulação de sílabas.
static AudioClip Synthetic(string key, double seconds, double pitch, int sampleRate)
{
    var samples = new float[(int)(seconds * sampleRate)];
    for (var i = 0; i < samples.Length; i++)
    {
        var t = (double)i / sampleRate;
        var syllables = 0.5 + (0.5 * Math.Sin(2 * Math.PI * 4 * t));
        var tone = Math.Sin(2 * Math.PI * pitch * t) + (0.5 * Math.Sin(2 * Math.PI * pitch * 2 * t)) + (0.25 * Math.Sin(2 * Math.PI * pitch * 3 * t));
        var edge = Math.Min(1, Math.Min(t, seconds - t) / 0.02);
        samples[i] = (float)(0.3 * tone * syllables * edge);
    }

    return new AudioClip(key, samples, sampleRate);
}
