using System.Buffers.Binary;
using System.Text;
using RaceSpotter.Audio.Packs;
using RaceSpotter.Audio.Packs.Building;

namespace RaceSpotter.Audio.Tests;

public sealed class WavFileTests : IDisposable
{
    private readonly string _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"rs-{Guid.NewGuid():N}")).FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Estereo_16_bits_vira_mono_pela_media_dos_canais()
    {
        // Esquerda 0,5 e direita 0,25 em todos os quadros: a média é 0,375.
        var path = Path.Combine(_dir, "estereo.wav");
        File.WriteAllBytes(path, TestWav.Build(format: 1, bits: 16, channels: 2, rate: 44_100, frames: 10, (_, channel) => channel == 0 ? 0.5 : 0.25));

        var (samples, rate) = WavFile.ReadMono(path);

        Assert.Equal(44_100, rate);
        Assert.Equal(10, samples.Length);
        Assert.All(samples, s => Assert.Equal(0.375f, s, 0.001f));
    }

    [Theory]
    [InlineData(1, 24)]
    [InlineData(1, 32)]
    [InlineData(3, 32)]
    public void Le_PCM_24_e_32_bits_e_float32(int format, int bits)
    {
        var path = Path.Combine(_dir, "formato.wav");
        File.WriteAllBytes(path, TestWav.Build(format, bits, channels: 1, rate: 48_000, frames: 4, (frame, _) => frame % 2 == 0 ? 0.5 : -0.25));

        var (samples, _) = WavFile.ReadMono(path);

        Assert.Equal([0.5f, -0.25f, 0.5f, -0.25f], samples.Select(s => MathF.Round(s, 3)));
    }

    [Fact]
    public void Le_float32_no_formato_extensivel()
    {
        var path = Path.Combine(_dir, "extensivel.wav");
        File.WriteAllBytes(path, TestWav.Build(format: 3, bits: 32, channels: 1, rate: 48_000, frames: 3, (_, _) => -0.75, extensible: true));

        var (samples, _) = WavFile.ReadMono(path);

        Assert.All(samples, s => Assert.Equal(-0.75f, s, 0.0001f));
    }

    [Fact]
    public void Gravar_e_ler_mono_16_bits_preserva_as_amostras()
    {
        var path = Path.Combine(_dir, "ida-e-volta.wav");
        float[] input = [0f, 0.5f, -0.5f, 0.999f, -1f];

        WavFile.WriteMono16(path, input, 22_050);
        var (samples, rate) = WavFile.ReadMono(path);

        Assert.Equal(22_050, rate);
        Assert.Equal(input.Length, samples.Length);
        for (var i = 0; i < input.Length; i++)
        {
            Assert.Equal(input[i], samples[i], 0.0001f);
        }
    }

    [Fact]
    public void Arquivo_que_nao_e_WAV_e_recusado()
    {
        var path = Path.Combine(_dir, "texto.wav");
        File.WriteAllText(path, "não sou um áudio, só um texto com o nome errado");

        Assert.Throws<InvalidDataException>(() => WavFile.ReadMono(path));
    }
}

public class VoicePackManifestFieldsTests
{
    [Fact]
    public void Autor_licenca_e_credito_fazem_ida_e_volta_pelo_JSON()
    {
        var manifest = new VoicePackManifest
        {
            Id = "user-minha-voz",
            Name = "Minha voz",
            Locale = "pt-BR",
            Type = VoicePackType.Human,
            Author = "Fulana",
            License = "CC BY 4.0",
            Credit = "Gravado em casa",
            Phrases = new() { ["spotter.car_left"] = ["spotter.car_left_1.rsop"] },
        };

        var read = VoicePackManifest.Parse(manifest.ToJson());

        Assert.Equal("Fulana", read.Author);
        Assert.Equal("CC BY 4.0", read.License);
        Assert.Equal("Gravado em casa", read.Credit);
    }

    [Fact]
    public void Manifesto_sem_os_campos_novos_continua_valido()
    {
        var json = """
            {
              "format": 1,
              "id": "ptbr-piper-faber",
              "name": "Faber",
              "locale": "pt-BR",
              "type": "tts",
              "phrases": { "spotter.car_left": ["spotter.car_left_1.rsop"] }
            }
            """u8;

        var read = VoicePackManifest.Parse(json);

        Assert.Equal("Faber", read.Name);
        Assert.Null(read.Author);
        Assert.Null(read.License);
        Assert.Null(read.Credit);
    }

    [Fact]
    public void Campos_vazios_nao_sao_gravados_no_JSON()
    {
        // Um pacote oficial remontado não muda de pack.json só porque o formato ganhou campos.
        var manifest = new VoicePackManifest
        {
            Id = "ptbr-piper-faber",
            Name = "Faber",
            Locale = "pt-BR",
            Type = VoicePackType.Tts,
            Phrases = [],
        };

        var json = Encoding.UTF8.GetString(manifest.ToJson());

        Assert.DoesNotContain("author", json, StringComparison.Ordinal);
        Assert.DoesNotContain("license", json, StringComparison.Ordinal);
        Assert.DoesNotContain("credit", json, StringComparison.Ordinal);
    }
}

public sealed class PackBuilderTests : IDisposable
{
    private const int Rate = OpusClipCodec.SampleRate;

    private static readonly string[] Keys = ["spotter.car_left", "spotter.clear_left", "spotter.car_right"];

    private readonly string _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"rs-{Guid.NewGuid():N}")).FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static PackBuildOptions Options => new()
    {
        Id = "user-minha-voz",
        Name = "Minha voz",
        Locale = "pt-BR",
        Type = VoicePackType.Human,
        Version = "2.1.0",
        RadioPrerendered = true,
        Author = "Fulana",
        License = "CC0",
        Credit = "Teste",
    };

    [Fact]
    public void Monta_pacote_de_WAVs_sinteticos_que_o_VoicePack_carrega()
    {
        var sources = Path.Combine(_dir, "wav");
        Directory.CreateDirectory(sources);
        // 22,05 kHz estéreo 16 bits com silêncio nas pontas, e 48 kHz float mono: cobre reamostragem, mixagem e corte.
        File.WriteAllBytes(Path.Combine(sources, "spotter.car_left_1.wav"), Tone(format: 1, bits: 16, channels: 2, rate: 22_050, amplitude: 0.05));
        File.WriteAllBytes(Path.Combine(sources, "spotter.car_left_2.wav"), Tone(format: 3, bits: 32, channels: 1, rate: Rate, amplitude: 0.5));
        File.WriteAllBytes(Path.Combine(sources, "spotter.clear_left_1.wav"), Tone(format: 1, bits: 24, channels: 1, rate: 44_100, amplitude: 0.2));
        File.WriteAllText(Path.Combine(sources, "leia-me.txt"), "fora do formato do roteiro");
        var output = Path.Combine(_dir, "minha-voz.rspack");

        PackBuildReport report;
        using (var stream = File.Create(output))
        {
            report = PackBuilder.Build(sources, Options, Keys, stream);
        }

        var pack = VoicePack.Load(output, Rate);

        Assert.Equal(["spotter.car_left", "spotter.clear_left"], pack.Phrases.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(["spotter.car_left_1.rsop", "spotter.car_left_2.rsop"], pack.Manifest.Phrases["spotter.car_left"]);
        Assert.Equal(3, report.Clips.Count);
        Assert.Empty(report.Skipped);
        Assert.Equal(("user-minha-voz", "Minha voz", "pt-BR", VoicePackType.Human), (pack.Manifest.Id, pack.Manifest.Name, pack.Manifest.Locale, pack.Manifest.Type));
        Assert.Equal(("Fulana", "CC0", "Teste"), (pack.Manifest.Author, pack.Manifest.License, pack.Manifest.Credit));
        // Rádio gravado repassado errado faz o app aplicar o efeito em dobro ou não aplicar (RN-61).
        Assert.Equal(("2.1.0", true), (pack.Manifest.Version, pack.Manifest.RadioPrerendered));

        foreach (var clip in pack.Phrases.Values.SelectMany(c => c))
        {
            // Três volumes de origem diferentes saem todos a −16 LUFS (RN-61); o corte tira os 300 ms de silêncio de cada ponta.
            Assert.InRange(AudioProcessing.IntegratedLoudness(clip.Samples), -17, -15);
            Assert.InRange(clip.Duration.TotalSeconds, 0.5, 0.6);
        }
    }

    [Fact]
    public void Arquivo_com_chave_fora_do_catalogo_fica_fora_do_pacote()
    {
        var sources = Path.Combine(_dir, "wav");
        Directory.CreateDirectory(sources);
        File.WriteAllBytes(Path.Combine(sources, "spotter.car_left_1.wav"), Tone(format: 1, bits: 16, channels: 1, rate: Rate, amplitude: 0.3));
        File.WriteAllBytes(Path.Combine(sources, "chave.inventada_1.wav"), Tone(format: 1, bits: 16, channels: 1, rate: Rate, amplitude: 0.3));

        using var stream = new MemoryStream();
        var report = PackBuilder.Build(sources, Options, Keys, stream);

        var skipped = Assert.Single(report.Skipped);
        Assert.Equal(("chave.inventada_1.wav", PackSkipReason.UnknownKey), (Path.GetFileName(skipped.SourceFile), skipped.Reason));
        Assert.Equal(["spotter.car_left"], report.Manifest.Phrases.Keys);
    }

    [Fact]
    public void Variacoes_seguem_a_ordem_numerica_e_comecam_em_1()
    {
        foreach (var name in new[] { "spotter.car_left_10.wav", "spotter.car_left_2.wav", "spotter.car_left_1.wav", "spotter.car_left_0.wav", "spotter.car_left.wav" })
        {
            File.WriteAllBytes(Path.Combine(_dir, name), []);
        }

        var sources = PackBuilder.FindSources(_dir);

        Assert.Equal(["spotter.car_left_1.wav", "spotter.car_left_2.wav", "spotter.car_left_10.wav"], sources.Select(s => Path.GetFileName(s.Path)));
        Assert.All(sources, s => Assert.Equal("spotter.car_left", s.Key));
    }

    [Fact]
    public void Remontar_o_Faber_preserva_arquivos_chaves_e_loudness()
    {
        // Os WAVs de origem do Faber não estão no repositório: os clipes decodificados do pacote atual fazem o papel deles.
        var original = VoicePack.Load(Path.Combine(RepoRoot(), "packs", "ptbr-piper-faber.rspack"), Rate);
        var sources = Path.Combine(_dir, "faber");
        Directory.CreateDirectory(sources);
        foreach (var (key, files) in original.Manifest.Phrases)
        {
            for (var i = 0; i < files.Length; i++)
            {
                WavFile.WriteMono16(Path.Combine(sources, Path.ChangeExtension(files[i], ".wav")), original.Phrases[key][i].Samples, Rate);
            }
        }

        var options = new PackBuildOptions
        {
            Id = original.Manifest.Id,
            Name = original.Manifest.Name,
            Locale = original.Manifest.Locale,
            Type = original.Manifest.Type,
            RadioPrerendered = original.Manifest.RadioPrerendered,
        };
        var output = Path.Combine(_dir, "faber.rspack");
        using (var stream = File.Create(output))
        {
            PackBuilder.Build(sources, options, original.Manifest.Phrases.Keys, stream);
        }

        var rebuilt = VoicePack.Load(output, Rate);

        // O Faber não tem rádio gravado: confere o outro valor do booleano repassado.
        Assert.False(rebuilt.Manifest.RadioPrerendered);

        Assert.Equal(original.Manifest.Phrases.Keys.Order(StringComparer.Ordinal), rebuilt.Manifest.Phrases.Keys.Order(StringComparer.Ordinal));
        var unlimited = 0;
        foreach (var (key, files) in original.Manifest.Phrases)
        {
            Assert.Equal(files, rebuilt.Manifest.Phrases[key]);
            for (var i = 0; i < files.Length; i++)
            {
                var samples = original.Phrases[key][i].Samples;
                var before = AudioProcessing.IntegratedLoudness(samples);
                var after = AudioProcessing.IntegratedLoudness(rebuilt.Phrases[key][i].Samples);
                if (samples.Max(MathF.Abs) < 0.891f)
                {
                    // Sem o limitador de −1 dBFS, a nova montagem devolve o clipe à mesma loudness.
                    Assert.True(Math.Abs(after - before) <= 0.5, $"{files[i]}: {before:F2} → {after:F2} LUFS");
                    unlimited++;
                }
                else
                {
                    // O Opus decodificado passa de −1 dBFS, e o limitador corta de novo a cada geração:
                    // o clipe pode ficar mais baixo, nunca mais alto. A maior perda medida foi 1,33 LU.
                    Assert.InRange(after, before - 1.5, before + 0.5);
                }
            }
        }

        Assert.True(unlimited >= 10, $"Só {unlimited} clipes sem limitador: o teste perdeu poder de comparação.");
    }

    /// <summary>Tom de 440 Hz de 0,5 s com 300 ms de silêncio antes e depois.</summary>
    private static byte[] Tone(int format, int bits, int channels, int rate, double amplitude)
    {
        var silence = (int)(rate * 0.3);
        var tone = rate / 2;
        return TestWav.Build(format, bits, channels, rate, silence + tone + silence, (frame, _) =>
            frame < silence || frame >= silence + tone ? 0 : amplitude * Math.Sin(2 * Math.PI * 440 * (frame - silence) / rate));
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "RaceSpotter.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("Raiz do repositório não encontrada.");
    }
}

/// <summary>Monta WAVs sintéticos em qualquer formato aceito pelo <see cref="WavFile"/>.</summary>
internal static class TestWav
{
    public static byte[] Build(int format, int bits, int channels, int rate, int frames, Func<int, int, double> sample, bool extensible = false)
    {
        var bytesPerSample = bits / 8;
        var dataLength = frames * channels * bytesPerSample;
        var fmtLength = extensible ? 40 : 16;
        var data = new byte[12 + 8 + fmtLength + 8 + dataLength];
        var span = data.AsSpan();
        "RIFF"u8.CopyTo(span);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], data.Length - 8);
        "WAVE"u8.CopyTo(span[8..]);
        "fmt "u8.CopyTo(span[12..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[16..], fmtLength);
        BinaryPrimitives.WriteUInt16LittleEndian(span[20..], (ushort)(extensible ? 0xFFFE : format));
        BinaryPrimitives.WriteUInt16LittleEndian(span[22..], (ushort)channels);
        BinaryPrimitives.WriteInt32LittleEndian(span[24..], rate);
        BinaryPrimitives.WriteInt32LittleEndian(span[28..], rate * channels * bytesPerSample);
        BinaryPrimitives.WriteUInt16LittleEndian(span[32..], (ushort)(channels * bytesPerSample));
        BinaryPrimitives.WriteUInt16LittleEndian(span[34..], (ushort)bits);
        if (extensible)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(span[36..], 22);
            BinaryPrimitives.WriteUInt16LittleEndian(span[38..], (ushort)bits);
            BinaryPrimitives.WriteUInt16LittleEndian(span[44..], (ushort)format); // subformato (início do GUID)
        }

        var dataStart = 20 + fmtLength;
        "data"u8.CopyTo(span[dataStart..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[(dataStart + 4)..], dataLength);
        var position = dataStart + 8;
        for (var frame = 0; frame < frames; frame++)
        {
            for (var channel = 0; channel < channels; channel++)
            {
                var value = Math.Clamp(sample(frame, channel), -1, 1);
                var target = span[position..];
                switch ((format, bits))
                {
                    case (1, 16):
                        BinaryPrimitives.WriteInt16LittleEndian(target, (short)Math.Round(value * 32767));
                        break;
                    case (1, 24):
                        var v24 = (int)Math.Round(value * 8_388_607);
                        target[0] = (byte)v24;
                        target[1] = (byte)(v24 >> 8);
                        target[2] = (byte)(v24 >> 16);
                        break;
                    case (1, 32):
                        BinaryPrimitives.WriteInt32LittleEndian(target, (int)Math.Round(value * int.MaxValue));
                        break;
                    case (3, 32):
                        BinaryPrimitives.WriteSingleLittleEndian(target, (float)value);
                        break;
                    default:
                        throw new ArgumentException($"Formato de teste não suportado: {format}/{bits}.");
                }

                position += bytesPerSample;
            }
        }

        return data;
    }
}
