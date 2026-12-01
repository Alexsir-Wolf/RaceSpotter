using RaceSpotter.Localization;
using RaceSpotter.PackTool;

namespace RaceSpotter.Audio.Tests;

public class PhraseCatalogTests
{
    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en")]
    [InlineData("en-US")]
    public void Todas_as_chaves_tem_texto_nos_idiomas_do_MVP(string locale)
    {
        Assert.Empty(PhraseCatalog.Spotter.MissingFor(locale));
    }

    [Fact]
    public void Cobre_todos_os_avisos_do_spotter_inclusive_oval()
    {
        string[] expected =
        [
            "spotter.car_left", "spotter.car_right", "spotter.three_wide_middle", "spotter.three_wide_you_on_left",
            "spotter.three_wide_you_on_right", "spotter.still_there", "spotter.clear_left", "spotter.clear_right",
            "spotter.clear_all_round", "spotter.car_inside", "spotter.car_outside", "spotter.clear_inside",
            "spotter.clear_outside", "spotter.three_wide_you_on_inside", "spotter.three_wide_you_on_outside",
        ];

        Assert.Empty(expected.Except(PhraseCatalog.Spotter.Keys));
    }

    [Fact]
    public void Idioma_cai_para_a_lingua_quando_a_regiao_nao_existe()
    {
        Assert.Equal(PhraseCatalog.Spotter.Texts("spotter.car_left", "en"), PhraseCatalog.Spotter.Texts("spotter.car_left", "en-GB"));
        Assert.Equal("Carro na esquerda!", PhraseCatalog.Spotter.Texts("spotter.car_left", "pt-BR")[0]);
        Assert.Empty(PhraseCatalog.Spotter.Texts("chave.inexistente", "pt-BR"));
    }
}

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public class AudioProcessingTests
{
    private const int Rate = 48_000;

    private static float[] Sine(float hz, float amplitude, double seconds = 3)
    {
        var samples = new float[(int)(seconds * Rate)];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = amplitude * MathF.Sin(2 * MathF.PI * hz * i / Rate);
        }

        return samples;
    }

    [Fact]
    public void Loudness_de_referencia_da_BS1770()
    {
        // A norma define: seno de 997 Hz em escala cheia (0 dBFS) mede −3,01 LUFS.
        Assert.Equal(-3.01, AudioProcessing.IntegratedLoudness(Sine(997f, 1f)), precision: 1);
        Assert.Equal(-23.01, AudioProcessing.IntegratedLoudness(Sine(997f, 0.1f)), precision: 1);
    }

    [Fact]
    public void Normaliza_para_o_alvo_sem_passar_de_menos_1_dBFS()
    {
        var normalized = AudioProcessing.Normalize(Sine(997f, 0.05f), targetLufs: -16);

        Assert.Equal(-16, AudioProcessing.IntegratedLoudness(normalized), precision: 0);
        Assert.True(normalized.Max(MathF.Abs) <= 0.892f);
    }

    [Fact]
    public void Corta_silencio_mantendo_10_ms_de_margem()
    {
        var silence = new float[Rate / 2];
        var voice = Sine(300f, 0.3f, seconds: 0.2);
        float[] input = [.. silence, .. voice, .. silence];

        var trimmed = AudioProcessing.TrimSilence(input, Rate);

        Assert.InRange(trimmed.Length, voice.Length, voice.Length + (Rate / 50) + 2);
    }

    [Fact]
    public void Reamostragem_preserva_frequencia_e_duracao()
    {
        const int From = 22_050;
        var input = new float[From];
        for (var i = 0; i < input.Length; i++)
        {
            input[i] = MathF.Sin(2 * MathF.PI * 440f * i / From);
        }

        var output = AudioProcessing.Resample(input, From, Rate);

        Assert.InRange(output.Length, Rate - 2, Rate + 2);

        // Cruzamentos de zero ascendentes em 1 s ≈ 440.
        var crossings = 0;
        for (var i = 1; i < output.Length; i++)
        {
            if (output[i - 1] < 0 && output[i] >= 0)
            {
                crossings++;
            }
        }

        Assert.InRange(crossings, 438, 442);
    }
}
