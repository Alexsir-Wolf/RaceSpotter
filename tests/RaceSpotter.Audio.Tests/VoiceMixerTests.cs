namespace RaceSpotter.Audio.Tests;

public class VoiceMixerTests
{
    private const int Rate = 48_000;
    private const int Fade = 144; // 3 ms a 48 kHz

    private static AudioClip Constant(string key, float value, int samples) =>
        new(key, Enumerable.Repeat(value, samples).ToArray(), Rate);

    private static VoiceMixer CreateMixer(int channels = 1)
    {
        var mixer = new VoiceMixer();
        mixer.Prepare(Rate, channels);
        return mixer;
    }

    private static float[] Render(VoiceMixer mixer, int frames, int channels = 1)
    {
        var buffer = new float[frames * channels];
        mixer.Render(buffer);
        return buffer;
    }

    [Fact]
    public void Toca_o_clipe_inteiro_e_depois_silencio()
    {
        var mixer = CreateMixer();
        mixer.TryPlay(Constant("a", 0.5f, 100), VoicePriority.Normal, applyRadio: false);

        var output = Render(mixer, 150);

        Assert.All(output[..100], s => Assert.Equal(0.5f, s));
        Assert.All(output[100..], s => Assert.Equal(0f, s));
        Assert.Equal(1, mixer.PlayedCount);
    }

    [Fact]
    public void Escreve_o_mesmo_sinal_em_todos_os_canais()
    {
        var mixer = CreateMixer(channels: 2);
        mixer.TryPlay(Constant("a", 0.25f, 10), VoicePriority.Normal, applyRadio: false);

        var output = Render(mixer, 10, channels: 2);

        Assert.All(output, s => Assert.Equal(0.25f, s));
    }

    [Fact]
    public void Spotter_interrompe_fala_normal_com_fade_curto()
    {
        var mixer = CreateMixer();
        mixer.TryPlay(Constant("chefe", 0.5f, 10_000), VoicePriority.Normal, applyRadio: false);
        Render(mixer, 1000);

        mixer.TryPlay(Constant("spotter", -0.25f, 2000), VoicePriority.Spotter, applyRadio: false);
        var output = Render(mixer, 1000);

        // Durante o fade o volume da fala antiga cai até zero; depois só a fala do spotter.
        Assert.True(output[0] is > 0f and <= 0.5f);
        Assert.True(output[Fade / 2] < output[0]);
        Assert.All(output[(Fade + 1)..], s => Assert.Equal(-0.25f, s));
        Assert.Equal(2, mixer.PlayedCount);
    }

    [Fact]
    public void Spotter_novo_substitui_aviso_do_spotter_em_andamento()
    {
        var mixer = CreateMixer();
        mixer.TryPlay(Constant("carro_esquerda", 0.3f, 5000), VoicePriority.Spotter, applyRadio: false);
        Render(mixer, 500);

        mixer.TryPlay(Constant("livre", 0.7f, 5000), VoicePriority.Spotter, applyRadio: false);
        var output = Render(mixer, 500);

        Assert.Equal(0.7f, output[^1]);
    }

    [Fact]
    public void Fala_normal_espera_a_atual_terminar()
    {
        var mixer = CreateMixer();
        mixer.TryPlay(Constant("primeira", 0.5f, 100), VoicePriority.Normal, applyRadio: false);
        Render(mixer, 10);
        mixer.TryPlay(Constant("segunda", 0.2f, 100), VoicePriority.Normal, applyRadio: false);

        var output = Render(mixer, 200);

        Assert.All(output[..90], s => Assert.Equal(0.5f, s));
        Assert.All(output[90..190], s => Assert.Equal(0.2f, s));
        Assert.Equal(0f, output[^1]);
    }

    [Fact]
    public void Volume_escala_a_saida()
    {
        var mixer = CreateMixer();
        mixer.Volume = 0.5f;
        mixer.TryPlay(Constant("a", 0.8f, 10), VoicePriority.Normal, applyRadio: false);

        var output = Render(mixer, 10);

        Assert.All(output, s => Assert.Equal(0.4f, s, 1e-6f));
    }

    [Fact]
    public void Render_nao_aloca_memoria()
    {
        var mixer = CreateMixer(channels: 2);
        var clip = Constant("a", 0.3f, Rate * 10);
        var buffer = new float[480 * 2];
        mixer.TryPlay(clip, VoicePriority.Normal, applyRadio: true);
        mixer.Render(buffer);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 200; i++)
        {
            mixer.Render(buffer);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void Fala_normal_abre_o_radio_com_bipe_e_fecha_com_bipe()
    {
        var mixer = CreateMixer();
        mixer.StartBeep = Constant("bipe_abre", 0.9f, 20);
        mixer.EndBeep = Constant("bipe_fecha", -0.9f, 10);
        mixer.TryPlay(Constant("chefe", 0.5f, 50), VoicePriority.Normal, applyRadio: false);

        var output = Render(mixer, 100);

        Assert.All(output[..20], s => Assert.Equal(0.9f, s));
        Assert.All(output[20..70], s => Assert.Equal(0.5f, s));
        Assert.All(output[70..80], s => Assert.Equal(-0.9f, s));
        Assert.All(output[80..], s => Assert.Equal(0f, s));
    }

    [Fact]
    public void Spotter_nao_espera_o_bipe_de_abertura()
    {
        var mixer = CreateMixer();
        mixer.StartBeep = Constant("bipe_abre", 0.9f, 20);
        mixer.TryPlay(Constant("carro_esquerda", 0.5f, 50), VoicePriority.Spotter, applyRadio: false);

        var output = Render(mixer, 10);

        Assert.All(output, s => Assert.Equal(0.5f, s));
    }

    [Fact]
    public void Fala_nova_corta_o_bipe_de_fechamento()
    {
        var mixer = CreateMixer();
        mixer.EndBeep = Constant("bipe_fecha", -0.9f, 100);
        mixer.TryPlay(Constant("livre", 0.5f, 10), VoicePriority.Spotter, applyRadio: false);
        Render(mixer, 20); // fala e começo do bipe de fechamento

        mixer.TryPlay(Constant("carro_direita", 0.3f, 10), VoicePriority.Spotter, applyRadio: false);
        var output = Render(mixer, 10);

        Assert.All(output, s => Assert.Equal(0.3f, s));
    }
}

public class RadioEffectTests
{
    private const int Rate = 48_000;

    [Theory]
    [InlineData(50f)]
    [InlineData(12_000f)]
    public void Corta_frequencias_fora_da_faixa_de_voz(float outOfBandHz)
    {
        var settings = new RadioSettings { Intensity = 1f, Compression = 0f, Noise = 0f };

        var inBand = Rms(1000f, settings);
        var outOfBand = Rms(outOfBandHz, settings);

        Assert.True(outOfBand < inBand * 0.25f, $"fora da faixa {outOfBand:F4} vs na faixa {inBand:F4}");
    }

    [Fact]
    public void Intensidade_zero_devolve_o_sinal_original()
    {
        var effect = new RadioEffect();
        effect.Prepare(Rate);
        var settings = new RadioSettings { Intensity = 0f };

        Assert.Equal(0.42f, effect.Process(0.42f, settings));
    }

    private static float Rms(float hz, RadioSettings settings)
    {
        var effect = new RadioEffect();
        effect.Prepare(Rate);
        double sum = 0;
        const int Total = Rate / 2;
        const int Warmup = Rate / 10;
        for (var i = 0; i < Total; i++)
        {
            var x = 0.5f * MathF.Sin(2 * MathF.PI * hz * i / Rate);
            var y = effect.Process(x, settings);
            if (i >= Warmup)
            {
                sum += y * y;
            }
        }

        return (float)Math.Sqrt(sum / (Total - Warmup));
    }
}

public class SpscQueueTests
{
    [Fact]
    public void Mantem_a_ordem_e_respeita_a_capacidade()
    {
        var queue = new SpscQueue<int>(4);

        for (var i = 0; i < 4; i++)
        {
            Assert.True(queue.TryEnqueue(i));
        }

        Assert.False(queue.TryEnqueue(99));
        for (var i = 0; i < 4; i++)
        {
            Assert.True(queue.TryDequeue(out var value));
            Assert.Equal(i, value);
        }

        Assert.False(queue.TryDequeue(out _));
    }

    [Fact]
    public async Task Produtor_e_consumidor_em_threads_diferentes_nao_perdem_itens()
    {
        const int Count = 200_000;
        var queue = new SpscQueue<int>(64);

        var producer = Task.Run(() =>
        {
            for (var i = 0; i < Count; i++)
            {
                while (!queue.TryEnqueue(i))
                {
                    Thread.SpinWait(1);
                }
            }
        }, TestContext.Current.CancellationToken);

        long sum = 0;
        var expectedNext = 0;
        var ordered = true;
        var consumer = Task.Run(() =>
        {
            while (expectedNext < Count)
            {
                if (queue.TryDequeue(out var value))
                {
                    ordered &= value == expectedNext;
                    sum += value;
                    expectedNext++;
                }
            }
        }, TestContext.Current.CancellationToken);

        await Task.WhenAll(producer, consumer);

        Assert.True(ordered);
        Assert.Equal((long)Count * (Count - 1) / 2, sum);
    }
}
