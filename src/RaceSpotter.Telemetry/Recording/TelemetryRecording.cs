using System.Text;
using RaceSpotter.Core.Telemetry;

namespace RaceSpotter.Telemetry.Recording;

/// <summary>
/// Formato <c>.rsrec</c>: sequência de <see cref="TelemetryFrame"/> já normalizados, para replay em testes.
/// </summary>
/// <remarks>
/// <para>Little-endian. Cabeçalho: <c>"RSREC"</c>, versão (byte), <see cref="GameId"/> (int32).</para>
/// <para>Cada frame: tempo em µs (int64), índice do jogador, status e indicação de lado (int32 cada),
/// comprimento e largura do carro (float32 cada), quantidade de carros (int32). Depois, por carro:
/// id (int32), X, Z, yaw, velocidade (float32 cada) e flags (byte: 1 = yaw, 2 = pit, 4 = válido).</para>
/// </remarks>
public static class TelemetryRecording
{
    internal const byte Version = 1;
    internal static readonly byte[] Magic = "RSREC"u8.ToArray();

    internal const byte FlagHasYaw = 1;
    internal const byte FlagInPit = 2;
    internal const byte FlagValid = 4;
}

/// <summary>Grava frames num arquivo <c>.rsrec</c>.</summary>
public sealed class TelemetryRecordingWriter : IDisposable
{
    private readonly BinaryWriter _writer;

    public TelemetryRecordingWriter(Stream stream, GameId game, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen);
        _writer.Write(TelemetryRecording.Magic);
        _writer.Write(TelemetryRecording.Version);
        _writer.Write((int)game);
    }

    /// <summary>Quantidade de frames gravados.</summary>
    public long FrameCount { get; private set; }

    public void Write(TelemetryFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var count = Math.Clamp(frame.CarCount, 0, frame.Cars.Length);

        _writer.Write(frame.TimeMicros);
        _writer.Write(frame.PlayerIndex);
        _writer.Write((int)frame.Status);
        _writer.Write((int)frame.SideHint);
        _writer.Write(frame.PlayerCarLength);
        _writer.Write(frame.PlayerCarWidth);
        _writer.Write(count);

        for (var i = 0; i < count; i++)
        {
            ref readonly var car = ref frame.Cars[i];
            _writer.Write(car.Id);
            _writer.Write(car.X);
            _writer.Write(car.Z);
            _writer.Write(car.Yaw);
            _writer.Write(car.Speed);
            _writer.Write((byte)((car.HasYaw ? TelemetryRecording.FlagHasYaw : 0)
                | (car.InPit ? TelemetryRecording.FlagInPit : 0)
                | (car.Valid ? TelemetryRecording.FlagValid : 0)));
        }

        FrameCount++;
    }

    public void Flush() => _writer.Flush();

    public void Dispose() => _writer.Dispose();
}

/// <summary>Lê frames de um arquivo <c>.rsrec</c>.</summary>
public sealed class TelemetryRecordingReader : IDisposable
{
    private readonly BinaryReader _reader;

    public TelemetryRecordingReader(Stream stream, bool leaveOpen = false)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen);

        var magic = _reader.ReadBytes(TelemetryRecording.Magic.Length);
        if (!magic.AsSpan().SequenceEqual(TelemetryRecording.Magic))
        {
            throw new InvalidDataException("Arquivo não é uma gravação .rsrec.");
        }

        var version = _reader.ReadByte();
        if (version != TelemetryRecording.Version)
        {
            throw new InvalidDataException($"Versão de gravação não suportada: {version}.");
        }

        Game = (GameId)_reader.ReadInt32();
    }

    /// <summary>Jogo de origem da gravação.</summary>
    public GameId Game { get; }

    /// <summary>Lê o próximo frame. Devolve <c>false</c> no fim do arquivo.</summary>
    public bool TryReadNext(TelemetryFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (_reader.BaseStream.Position >= _reader.BaseStream.Length)
        {
            return false;
        }

        frame.TimeMicros = _reader.ReadInt64();
        frame.PlayerIndex = _reader.ReadInt32();
        frame.Status = (FrameStatus)_reader.ReadInt32();
        frame.SideHint = (SideHint)_reader.ReadInt32();
        frame.PlayerCarLength = _reader.ReadSingle();
        frame.PlayerCarWidth = _reader.ReadSingle();

        var count = _reader.ReadInt32();
        if (count < 0 || count > frame.Cars.Length)
        {
            throw new InvalidDataException($"Frame com {count} carros excede a capacidade de {frame.Cars.Length}.");
        }

        for (var i = 0; i < count; i++)
        {
            var id = _reader.ReadInt32();
            var x = _reader.ReadSingle();
            var z = _reader.ReadSingle();
            var yaw = _reader.ReadSingle();
            var speed = _reader.ReadSingle();
            var flags = _reader.ReadByte();
            frame.Cars[i] = new CarSample
            {
                Id = id,
                X = x,
                Z = z,
                Yaw = yaw,
                Speed = speed,
                HasYaw = (flags & TelemetryRecording.FlagHasYaw) != 0,
                InPit = (flags & TelemetryRecording.FlagInPit) != 0,
                Valid = (flags & TelemetryRecording.FlagValid) != 0,
            };
        }

        frame.CarCount = count;
        return true;
    }

    public void Dispose() => _reader.Dispose();
}
