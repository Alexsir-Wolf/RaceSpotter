using System.Buffers.Binary;
using Concentus;
using Concentus.Enums;

namespace RaceSpotter.Audio.Packs;

/// <summary>
/// Formato <c>.rsop</c>: clipe mono em pacotes Opus de 20 ms, sem contêiner Ogg.
/// </summary>
/// <remarks>
/// <para>Cabeçalho (little-endian): <c>"RSOP"</c>, versão (byte), taxa (int32), amostras por pacote (int32),
/// total de amostras do áudio original (int32), pre-skip do codificador (int32).</para>
/// <para>Depois, para cada pacote: tamanho (uint16) seguido dos bytes.</para>
/// <para>A decodificação descarta o pre-skip e corta no total original, então o clipe volta com o mesmo comprimento.</para>
/// </remarks>
public static class OpusClipCodec
{
    public const int SampleRate = 48_000;
    private const int FrameSize = 960; // 20 ms a 48 kHz
    private const byte Version = 1;
    private const int HeaderSize = 4 + 1 + 4 + 4 + 4 + 4;
    private const int MaxPacketBytes = 1275;
    private const int MaxFrameSize = 5760; // 120 ms, o maior quadro do Opus
    private static readonly byte[] Magic = "RSOP"u8.ToArray();

    /// <summary>Codifica amostras mono a 48 kHz. Usado pelo PackTool.</summary>
    public static byte[] Encode(ReadOnlySpan<float> samples, int bitrate = 32_000)
    {
        var encoder = OpusCodecFactory.CreateEncoder(SampleRate, 1, OpusApplication.OPUS_APPLICATION_VOIP);
        encoder.Bitrate = bitrate;
        encoder.Complexity = 10;
        var preSkip = encoder.Lookahead;

        // Completa com zeros para o codificador soltar as últimas amostras (lookahead) e fechar o último pacote.
        var padded = new float[(((samples.Length + preSkip) / FrameSize) + 1) * FrameSize];
        samples.CopyTo(padded);

        using var output = new MemoryStream();
        Span<byte> header = stackalloc byte[HeaderSize];
        Magic.CopyTo(header);
        header[4] = Version;
        BinaryPrimitives.WriteInt32LittleEndian(header[5..], SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(header[9..], FrameSize);
        BinaryPrimitives.WriteInt32LittleEndian(header[13..], samples.Length);
        BinaryPrimitives.WriteInt32LittleEndian(header[17..], preSkip);
        output.Write(header);

        var packet = new byte[MaxPacketBytes];
        Span<byte> length = stackalloc byte[2];
        for (var offset = 0; offset < padded.Length; offset += FrameSize)
        {
            var size = encoder.Encode(padded.AsSpan(offset, FrameSize), FrameSize, packet, packet.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(length, (ushort)size);
            output.Write(length);
            output.Write(packet, 0, size);
        }

        return output.ToArray();
    }

    /// <summary>Decodifica um <c>.rsop</c> para amostras mono a 48 kHz.</summary>
    public static float[] Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length < HeaderSize || !data[..4].SequenceEqual(Magic))
        {
            throw new InvalidDataException("Clipe não está no formato .rsop.");
        }

        if (data[4] != Version)
        {
            throw new InvalidDataException($"Versão de clipe não suportada: {data[4]}.");
        }

        var rate = BinaryPrimitives.ReadInt32LittleEndian(data[5..]);
        var frameSize = BinaryPrimitives.ReadInt32LittleEndian(data[9..]);
        var total = BinaryPrimitives.ReadInt32LittleEndian(data[13..]);
        var preSkip = BinaryPrimitives.ReadInt32LittleEndian(data[17..]);
        if (rate != SampleRate || frameSize <= 0 || frameSize > MaxFrameSize || total <= 0 || preSkip < 0)
        {
            throw new InvalidDataException("Cabeçalho de clipe inválido.");
        }

        // Conferido no cabeçalho, antes de alocar: um clipe hostil não reserva memória para horas de áudio (RN-69).
        if (total > VoicePackLimits.MaxClipSeconds * SampleRate)
        {
            throw new InvalidDataException($"Clipe com mais de {VoicePackLimits.MaxClipSeconds} s.");
        }

        var decoder = OpusCodecFactory.CreateDecoder(SampleRate, 1);
        var output = new float[total];
        var frame = new float[frameSize];
        var skip = preSkip;
        var written = 0;
        var position = HeaderSize;

        while (position + 2 <= data.Length && written < total)
        {
            int size = BinaryPrimitives.ReadUInt16LittleEndian(data[position..]);
            position += 2;
            if (position + size > data.Length)
            {
                throw new InvalidDataException("Clipe truncado.");
            }

            var decoded = decoder.Decode(data.Slice(position, size), frame, frameSize, false);
            position += size;

            var start = Math.Min(skip, decoded);
            skip -= start;
            var take = Math.Min(decoded - start, total - written);
            frame.AsSpan(start, take).CopyTo(output.AsSpan(written));
            written += take;
        }

        if (written < total)
        {
            throw new InvalidDataException("Clipe terminou antes do previsto.");
        }

        return output;
    }
}
