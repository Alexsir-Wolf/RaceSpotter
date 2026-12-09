using System.Buffers.Binary;

namespace RaceSpotter.Audio.Packs.Building;

/// <summary>Leitura e escrita de WAV (PCM 16/24/32 bits ou float32, qualquer número de canais → mono).</summary>
public static class WavFile
{
    /// <summary>Grava WAV PCM 16 bits mono.</summary>
    public static void WriteMono16(string path, ReadOnlySpan<float> samples, int sampleRate)
    {
        var data = new byte[44 + (samples.Length * 2)];
        var span = data.AsSpan();
        "RIFF"u8.CopyTo(span);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], data.Length - 8);
        "WAVEfmt "u8.CopyTo(span[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(span[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(span[22..], 1);
        BinaryPrimitives.WriteInt32LittleEndian(span[24..], sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(span[28..], sampleRate * 2);
        BinaryPrimitives.WriteInt16LittleEndian(span[32..], 2);
        BinaryPrimitives.WriteInt16LittleEndian(span[34..], 16);
        "data"u8.CopyTo(span[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[40..], samples.Length * 2);
        for (var i = 0; i < samples.Length; i++)
        {
            var value = (short)Math.Round(Math.Clamp(samples[i], -1f, 1f) * short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(span[(44 + (i * 2))..], value);
        }

        File.WriteAllBytes(path, data);
    }

    public static (float[] Samples, int SampleRate) ReadMono(string path)
    {
        var data = File.ReadAllBytes(path);
        if (data.Length < 12 || !data.AsSpan(0, 4).SequenceEqual("RIFF"u8) || !data.AsSpan(8, 4).SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException($"{path}: não é um WAV.");
        }

        int format = 0, channels = 0, rate = 0, bits = 0;
        ReadOnlySpan<byte> pcm = default;
        var position = 12;
        while (position + 8 <= data.Length)
        {
            var id = data.AsSpan(position, 4);
            var size = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(position + 4));
            var body = data.AsSpan(position + 8, Math.Min(size, data.Length - position - 8));
            if (id.SequenceEqual("fmt "u8))
            {
                format = BinaryPrimitives.ReadUInt16LittleEndian(body);
                channels = BinaryPrimitives.ReadUInt16LittleEndian(body[2..]);
                rate = BinaryPrimitives.ReadInt32LittleEndian(body[4..]);
                bits = BinaryPrimitives.ReadUInt16LittleEndian(body[14..]);
                if (format == 0xFFFE && body.Length >= 26)
                {
                    format = BinaryPrimitives.ReadUInt16LittleEndian(body[24..]); // subformato
                }
            }
            else if (id.SequenceEqual("data"u8))
            {
                pcm = body;
            }

            position += 8 + size + (size & 1);
        }

        if (channels <= 0 || rate <= 0 || pcm.IsEmpty)
        {
            throw new InvalidDataException($"{path}: WAV sem formato ou sem dados.");
        }

        var bytesPerSample = bits / 8;
        var frames = pcm.Length / (bytesPerSample * channels);
        var mono = new float[frames];
        for (var f = 0; f < frames; f++)
        {
            float sum = 0;
            for (var c = 0; c < channels; c++)
            {
                var s = pcm.Slice(((f * channels) + c) * bytesPerSample, bytesPerSample);
                sum += (format, bits) switch
                {
                    (1, 16) => BinaryPrimitives.ReadInt16LittleEndian(s) / 32768f,
                    (1, 24) => ((s[0] << 8) | (s[1] << 16) | (s[2] << 24)) / 2147483648f,
                    (1, 32) => BinaryPrimitives.ReadInt32LittleEndian(s) / 2147483648f,
                    (3, 32) => BinaryPrimitives.ReadSingleLittleEndian(s),
                    _ => throw new InvalidDataException($"{path}: formato WAV não suportado (tipo {format}, {bits} bits)."),
                };
            }

            mono[f] = sum / channels;
        }

        return (mono, rate);
    }
}

/// <summary>Processamento da montagem de pacotes (fora do caminho crítico): reamostragem, corte de silêncio e loudness (ADR-010).</summary>
public static class AudioProcessing
{
    /// <summary>Reamostragem por sinc janelada (Lanczos, a = 16). Lenta, mas é offline e preserva a voz.</summary>
    public static float[] Resample(float[] input, int fromRate, int toRate)
    {
        if (fromRate == toRate)
        {
            return input;
        }

        const int A = 16;
        var ratio = (double)toRate / fromRate;
        var cutoff = Math.Min(1.0, ratio); // passa-baixa ao reduzir a taxa
        var output = new float[(int)Math.Ceiling(input.Length * ratio)];
        for (var i = 0; i < output.Length; i++)
        {
            var center = i / ratio;
            var first = (int)Math.Floor(center - (A / cutoff)) + 1;
            var last = (int)Math.Floor(center + (A / cutoff));
            double sum = 0, weight = 0;
            for (var j = first; j <= last; j++)
            {
                if (j < 0 || j >= input.Length)
                {
                    continue;
                }

                var x = (center - j) * cutoff;
                var w = Sinc(x) * Sinc(x / A) * cutoff;
                sum += input[j] * w;
                weight += w;
            }

            output[i] = weight != 0 ? (float)(sum / weight) : 0f;
        }

        return output;

        static double Sinc(double x) => Math.Abs(x) < 1e-9 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x);
    }

    /// <summary>Remove silêncio no começo e no fim (abaixo de −45 dBFS), deixando 10 ms de margem.</summary>
    public static float[] TrimSilence(float[] samples, int sampleRate)
    {
        const float Threshold = 0.0056f; // −45 dBFS
        var margin = sampleRate / 100;
        var first = Array.FindIndex(samples, s => MathF.Abs(s) > Threshold);
        if (first < 0)
        {
            return samples;
        }

        var last = Array.FindLastIndex(samples, s => MathF.Abs(s) > Threshold);
        var start = Math.Max(0, first - margin);
        var end = Math.Min(samples.Length, last + margin + 1);
        return samples[start..end];
    }

    /// <summary>Loudness integrada (LUFS) pela ITU-R BS.1770-4, para áudio a 48 kHz.</summary>
    public static double IntegratedLoudness(float[] samples)
    {
        // Filtro K em 48 kHz (coeficientes da norma): shelf de alta + passa-alta RLB.
        var stage1 = new Biquad(1.53512485958697, -2.69169618940638, 1.19839281085285, -1.69065929318241, 0.73248077421585);
        var stage2 = new Biquad(1.0, -2.0, 1.0, -1.99004745483398, 0.99007225036621);
        var weighted = new double[samples.Length];
        for (var i = 0; i < samples.Length; i++)
        {
            weighted[i] = stage2.Process(stage1.Process(samples[i]));
        }

        const int Block = 19_200; // 400 ms
        const int Step = 4_800;   // 75% de sobreposição
        var powers = new List<double>();
        if (weighted.Length < Block)
        {
            powers.Add(weighted.Average(v => v * v));
        }
        else
        {
            for (var start = 0; start + Block <= weighted.Length; start += Step)
            {
                double sum = 0;
                for (var i = start; i < start + Block; i++)
                {
                    sum += weighted[i] * weighted[i];
                }

                powers.Add(sum / Block);
            }
        }

        static double Lufs(double power) => -0.691 + (10 * Math.Log10(Math.Max(power, 1e-12)));

        var absolute = powers.Where(p => Lufs(p) > -70).ToList();
        if (absolute.Count == 0)
        {
            return -70;
        }

        var relativeGate = Lufs(absolute.Average()) - 10;
        var gated = absolute.Where(p => Lufs(p) > relativeGate).ToList();
        return Lufs((gated.Count > 0 ? gated : absolute).Average());
    }

    /// <summary>Ajusta o ganho para <paramref name="targetLufs"/>, limitando o pico a −1 dBFS.</summary>
    public static float[] Normalize(float[] samples, double targetLufs)
    {
        var gain = Math.Pow(10, (targetLufs - IntegratedLoudness(samples)) / 20);
        var peak = samples.Max(MathF.Abs);
        if (peak * gain > 0.891)
        {
            gain = 0.891 / peak; // −1 dBFS
        }

        return [.. samples.Select(s => (float)(s * gain))];
    }

    private sealed class Biquad(double b0, double b1, double b2, double a1, double a2)
    {
        private double _z1;
        private double _z2;

        public double Process(double x)
        {
            var y = (b0 * x) + _z1;
            _z1 = (b1 * x) - (a1 * y) + _z2;
            _z2 = (b2 * x) - (a2 * y);
            return y;
        }
    }
}
