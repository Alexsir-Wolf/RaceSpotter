using System.IO.Compression;
using System.Text;
using RaceSpotter.Audio.Packs;

namespace RaceSpotter.Audio.Tests;

public class VoicePackTests
{
    private const int Rate = OpusClipCodec.SampleRate;

    private static float[] Sine(float hz, double seconds)
    {
        var samples = new float[(int)(seconds * Rate)];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = 0.4f * MathF.Sin(2 * MathF.PI * hz * i / Rate);
        }

        return samples;
    }

    [Fact]
    public void Codec_opus_ida_e_volta_preserva_comprimento_e_sinal()
    {
        // Varredura de 200 Hz a 2 kHz: não é periódica, então o atraso medido não é ambíguo.
        var original = new float[(int)(0.73 * Rate)];
        for (var i = 0; i < original.Length; i++)
        {
            var t = (double)i / Rate;
            original[i] = (float)(0.4 * Math.Sin(2 * Math.PI * ((200 * t) + (1800 / (2 * 0.73) * t * t))));
        }

        var decoded = OpusClipCodec.Decode(OpusClipCodec.Encode(original));

        Assert.Equal(original.Length, decoded.Length);

        // Codec com perdas: o melhor alinhamento tem que ficar a poucas amostras de zero (pre-skip correto;
        // medido: 3 amostras = 0,06 ms) e o sinal tem que ser muito parecido.
        var (bestLag, bestCorrelation) = Enumerable.Range(-400, 801)
            .Select(lag => (lag, Correlation(original, decoded, lag)))
            .MaxBy(x => x.Item2);

        Assert.True(Math.Abs(bestLag) <= 8, $"atraso de {bestLag} amostras");
        Assert.True(bestCorrelation > 0.97, $"correlação {bestCorrelation:F4}");
    }

    private static double Correlation(float[] a, float[] b, int lag)
    {
        double dot = 0, a2 = 0, b2 = 0;
        for (var i = Math.Max(0, -lag); i < a.Length && i + lag < b.Length; i++)
        {
            dot += a[i] * b[i + lag];
            a2 += a[i] * a[i];
            b2 += b[i + lag] * b[i + lag];
        }

        return dot / Math.Sqrt(a2 * b2);
    }

    [Fact]
    public void Codec_rejeita_dados_que_nao_sao_rsop()
    {
        Assert.Throws<InvalidDataException>(() => OpusClipCodec.Decode("nada disso"u8));
    }

    [Fact]
    public void Manifesto_le_campos_e_tipo_de_voz()
    {
        var json = """
            {
              "format": 1,
              "id": "ptbr-piper-faber",
              "name": "Faber",
              "locale": "pt-BR",
              "type": "tts",
              "radioPrerendered": false,
              "phrases": { "spotter.car_left": ["car_left_1.rsop", "car_left_2.rsop"] }, // comentário permitido
            }
            """;

        var manifest = VoicePackManifest.Parse(Encoding.UTF8.GetBytes(json));

        Assert.Equal("ptbr-piper-faber", manifest.Id);
        Assert.Equal("pt-BR", manifest.Locale);
        Assert.Equal(VoicePackType.Tts, manifest.Type);
        Assert.False(manifest.RadioPrerendered);
        Assert.Equal(2, manifest.Phrases["spotter.car_left"].Length);
        Assert.Equal(manifest, VoicePackManifest.Parse(manifest.ToJson()) with { Phrases = manifest.Phrases });
    }

    [Fact]
    public void Carrega_rspack_zip_e_converte_para_a_taxa_do_dispositivo()
    {
        var path = Path.Combine(Path.GetTempPath(), $"rs-{Guid.NewGuid():N}.rspack");
        try
        {
            WritePack(path, Manifest("a", "pt-BR", "spotter.car_left", "spotter.clear_left"), ("car_left.rsop", 0.4), ("clear_left.rsop", 0.25));

            var pack = VoicePack.Load(path, deviceSampleRate: 44_100);

            Assert.Equal("a", pack.Manifest.Id);
            var clip = Assert.Single(pack.Phrases["spotter.car_left"]);
            Assert.Equal(44_100, clip.SampleRate);
            Assert.InRange(clip.Duration.TotalSeconds, 0.39, 0.41);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Pacote_com_caminho_fora_da_pasta_e_rejeitado()
    {
        var manifest = new VoicePackManifest
        {
            Id = "x",
            Name = "x",
            Locale = "pt-BR",
            Type = VoicePackType.Human,
            Phrases = new() { ["spotter.car_left"] = ["../fora.rsop"] },
        };

        Assert.Throws<InvalidDataException>(() => VoicePack.Load(name => name == "pack.json" ? manifest.ToJson() : [], 48_000));
    }

    [Fact]
    public void Tabela_resolve_reservas_na_ordem_da_spec_e_lista_ausentes()
    {
        var principal = InMemoryPack(Manifest("humano", "pt-BR", "spotter.car_left") with { Type = VoicePackType.Human, RadioPrerendered = true });
        var outroPtBr = InMemoryPack(Manifest("tts-ptbr", "pt-BR", "spotter.car_left", "spotter.clear_left"));
        var ingles = InMemoryPack(Manifest("tts-en", "en-US", "spotter.car_left", "spotter.clear_left", "spotter.three_wide_middle"));
        var espanhol = InMemoryPack(Manifest("tts-es", "es-ES", "spotter.still_there"));

        var table = PhraseTable.Build(
            ["spotter.car_left", "spotter.clear_left", "spotter.three_wide_middle", "spotter.still_there"],
            principal,
            [ingles, espanhol, outroPtBr]);

        Assert.True(table.TryGet("spotter.car_left", out var carLeft));
        Assert.Equal("humano", carLeft.PackId);
        Assert.False(carLeft.ApplyRadio); // rádio já gravado no pacote humano
        Assert.False(carLeft.IsFallback);

        Assert.True(table.TryGet("spotter.clear_left", out var clearLeft));
        Assert.Equal("tts-ptbr", clearLeft.PackId); // mesmo idioma antes do inglês
        Assert.True(clearLeft.ApplyRadio);

        Assert.True(table.TryGet("spotter.three_wide_middle", out var threeWide));
        Assert.Equal("tts-en", threeWide.PackId);

        Assert.Equal(["spotter.still_there"], table.Missing); // espanhol não é reserva
        Assert.Equal(2, table.Fallbacks.Count);
    }

    [Fact]
    public void Variacao_nunca_repete_a_anterior()
    {
        var pack = InMemoryPack(Manifest("a", "pt-BR", "spotter.car_left"), variants: 3);
        var table = PhraseTable.Build(["spotter.car_left"], pack, []);
        Assert.True(table.TryGet("spotter.car_left", out var phrase));

        var previous = phrase.Next();
        var seen = new HashSet<AudioClip> { previous };
        for (var i = 0; i < 200; i++)
        {
            var next = phrase.Next();
            Assert.NotSame(previous, next);
            seen.Add(next);
            previous = next;
        }

        Assert.Equal(3, seen.Count);
    }

    private static VoicePackManifest Manifest(string id, string locale, params string[] keys) => new()
    {
        Id = id,
        Name = id,
        Locale = locale,
        Type = VoicePackType.Tts,
        Phrases = keys.ToDictionary(k => k, k => new[] { k + ".rsop" }),
    };

    private static VoicePack InMemoryPack(VoicePackManifest manifest, int variants = 1)
    {
        var clip = OpusClipCodec.Encode(Sine(300f, 0.1));
        manifest = manifest with
        {
            Phrases = manifest.Phrases.ToDictionary(
                p => p.Key,
                p => Enumerable.Range(0, variants).Select(v => $"{p.Key}_{v}.rsop").ToArray()),
        };

        return VoicePack.Load(name => name == "pack.json" ? manifest.ToJson() : clip, Rate);
    }

    private static void WritePack(string path, VoicePackManifest manifest, params (string File, double Seconds)[] clips)
    {
        var phrases = manifest.Phrases.Keys.Zip(clips, (key, clip) => (key, clip.File)).ToDictionary(x => x.key, x => new[] { x.File });
        manifest = manifest with { Phrases = phrases };

        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using (var stream = zip.CreateEntry("pack.json").Open())
        {
            stream.Write(manifest.ToJson());
        }

        foreach (var (file, seconds) in clips)
        {
            using var stream = zip.CreateEntry(file, CompressionLevel.NoCompression).Open();
            stream.Write(OpusClipCodec.Encode(Sine(220f, seconds)));
        }
    }
}
