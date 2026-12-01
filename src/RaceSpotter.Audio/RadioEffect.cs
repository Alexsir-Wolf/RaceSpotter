namespace RaceSpotter.Audio;

/// <summary>Parâmetros do efeito de rádio (RF-13), todos de 0 a 1.</summary>
public sealed record RadioSettings
{
    public static RadioSettings Default { get; } = new();

    /// <summary>Mistura entre o sinal original (0) e o processado (1).</summary>
    public float Intensity { get; init; } = 0.6f;

    /// <summary>Quanto comprimir a dinâmica da voz.</summary>
    public float Compression { get; init; } = 0.5f;

    /// <summary>Nível do chiado de fundo.</summary>
    public float Noise { get; init; } = 0.15f;
}

/// <summary>
/// Efeito de rádio em tempo real: faixa de voz de 300 a 3400 Hz, compressão, saturação leve e chiado.
/// Processa amostra a amostra sem alocar. Uma instância por voz.
/// </summary>
internal sealed class RadioEffect
{
    private const float LowCutHz = 300f;
    private const float HighCutHz = 3400f;
    private const float ThresholdDb = -18f;

    private Biquad _highPass;
    private Biquad _lowPass;
    private float _envelope;
    private float _attack;
    private float _release;
    private uint _noiseState = 0x9E3779B9;

    public void Prepare(int sampleRate)
    {
        _highPass = Biquad.HighPass(LowCutHz, sampleRate);
        _lowPass = Biquad.LowPass(HighCutHz, sampleRate);
        _attack = 1f - MathF.Exp(-1f / (0.005f * sampleRate));
        _release = 1f - MathF.Exp(-1f / (0.080f * sampleRate));
        Reset();
    }

    public void Reset()
    {
        _highPass.Reset();
        _lowPass.Reset();
        _envelope = 0;
    }

    public float Process(float input, RadioSettings settings)
    {
        var noise = NextNoise() * settings.Noise * 0.03f;
        var band = _lowPass.Process(_highPass.Process(input + noise));

        // Compressor simples por envoltória: acima do limiar, reduz o ganho na razão escolhida.
        var level = MathF.Abs(band);
        _envelope += (level > _envelope ? _attack : _release) * (level - _envelope);
        var ratio = 1f + (settings.Compression * 5f);
        var gain = 1f;
        if (_envelope > 1e-6f)
        {
            var overDb = (20f * MathF.Log10(_envelope)) - ThresholdDb;
            if (overDb > 0)
            {
                gain = MathF.Pow(10f, -overDb * (1f - (1f / ratio)) / 20f);
            }
        }

        var makeup = 1f + (settings.Compression * 1.5f);
        var driven = band * gain * makeup * 1.4f;
        var saturated = driven / (1f + MathF.Abs(driven));

        return (input * (1f - settings.Intensity)) + (saturated * settings.Intensity);
    }

    private float NextNoise()
    {
        var x = _noiseState;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _noiseState = x;
        return (x / (float)uint.MaxValue * 2f) - 1f;
    }

    /// <summary>Filtro biquad (fórmulas do "Audio EQ Cookbook" de R. Bristow-Johnson), Q = 0,707.</summary>
    private struct Biquad
    {
        private float _b0, _b1, _b2, _a1, _a2;
        private float _z1, _z2;

        public static Biquad LowPass(float hz, int sampleRate)
        {
            var (cos, alpha) = Coefficients(hz, sampleRate);
            return Create((1 - cos) / 2, 1 - cos, (1 - cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
        }

        public static Biquad HighPass(float hz, int sampleRate)
        {
            var (cos, alpha) = Coefficients(hz, sampleRate);
            return Create((1 + cos) / 2, -(1 + cos), (1 + cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
        }

        public void Reset()
        {
            _z1 = 0;
            _z2 = 0;
        }

        public float Process(float x)
        {
            // Forma direta transposta II.
            var y = (_b0 * x) + _z1;
            _z1 = (_b1 * x) - (_a1 * y) + _z2;
            _z2 = (_b2 * x) - (_a2 * y);
            return y;
        }

        private static (float Cos, float Alpha) Coefficients(float hz, int sampleRate)
        {
            var w0 = 2f * MathF.PI * hz / sampleRate;
            return (MathF.Cos(w0), MathF.Sin(w0) / (2f * 0.7071f));
        }

        private static Biquad Create(float b0, float b1, float b2, float a0, float a1, float a2) => new()
        {
            _b0 = b0 / a0,
            _b1 = b1 / a0,
            _b2 = b2 / a0,
            _a1 = a1 / a0,
            _a2 = a2 / a0,
        };
    }
}
