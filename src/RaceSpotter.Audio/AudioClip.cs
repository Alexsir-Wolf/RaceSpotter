namespace RaceSpotter.Audio;

/// <summary>Clipe de voz já decodificado: PCM float mono, pronto para tocar sem processamento extra.</summary>
public sealed class AudioClip
{
    public AudioClip(string key, float[] samples, int sampleRate)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentOutOfRangeException.ThrowIfZero(samples.Length, nameof(samples));
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 8000);
        Key = key;
        Samples = samples;
        SampleRate = sampleRate;
    }

    /// <summary>Chave da frase (ex.: <c>spotter.car_left</c>) ou nome do efeito.</summary>
    public string Key { get; }

    /// <summary>Amostras mono em [−1, 1].</summary>
#pragma warning disable CA1819 // Buffer imutável compartilhado com a thread de áudio, sem cópia.
    public float[] Samples { get; }
#pragma warning restore CA1819

    public int SampleRate { get; }

    public TimeSpan Duration => TimeSpan.FromSeconds((double)Samples.Length / SampleRate);

    /// <summary>Converte para outra taxa por interpolação linear. Feito no carregamento, nunca durante a reprodução.</summary>
    public AudioClip ResampleTo(int sampleRate)
    {
        if (sampleRate == SampleRate)
        {
            return this;
        }

        var ratio = (double)SampleRate / sampleRate;
        var length = (int)Math.Ceiling(Samples.Length / ratio);
        var output = new float[length];
        for (var i = 0; i < length; i++)
        {
            var position = i * ratio;
            var index = (int)position;
            var frac = (float)(position - index);
            var a = Samples[Math.Min(index, Samples.Length - 1)];
            var b = Samples[Math.Min(index + 1, Samples.Length - 1)];
            output[i] = a + ((b - a) * frac);
        }

        return new AudioClip(Key, output, sampleRate);
    }
}
