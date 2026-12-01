using RaceSpotter.Core.Telemetry;
using RaceSpotter.Telemetry.Recording;

namespace RaceSpotter.Telemetry.Tests;

public class RecordingAndDetectionTests
{
    [Fact]
    public void Gravacao_ida_e_volta_preserva_os_frames()
    {
        var original = new TelemetryFrame
        {
            TimeMicros = 123_456,
            PlayerIndex = 1,
            CarCount = 2,
            Status = FrameStatus.Formation,
            SideHint = SideHint.CarLeft,
            PlayerCarLength = 4.6f,
            PlayerCarWidth = 1.9f,
        };
        original.Cars[0] = new CarSample { Id = 5, X = 1.5f, Z = -2.25f, Yaw = 0.3f, Speed = 41f, HasYaw = true, Valid = true };
        original.Cars[1] = new CarSample { Id = 9, X = -3f, Z = 7f, Yaw = -1.2f, Speed = 0f, InPit = true, Valid = true };

        using var stream = new MemoryStream();
        using (var writer = new TelemetryRecordingWriter(stream, GameId.LeMansUltimate, leaveOpen: true))
        {
            writer.Write(original);
            original.TimeMicros += 16_667;
            writer.Write(original);
            Assert.Equal(2, writer.FrameCount);
        }

        stream.Position = 0;
        using var reader = new TelemetryRecordingReader(stream);
        var read = new TelemetryFrame();

        Assert.Equal(GameId.LeMansUltimate, reader.Game);
        Assert.True(reader.TryReadNext(read));
        Assert.Equal(123_456, read.TimeMicros);
        Assert.Equal(1, read.PlayerIndex);
        Assert.Equal(FrameStatus.Formation, read.Status);
        Assert.Equal(SideHint.CarLeft, read.SideHint);
        Assert.Equal(4.6f, read.PlayerCarLength);
        Assert.Equal(1.9f, read.PlayerCarWidth);
        Assert.Equal(2, read.CarCount);
        Assert.Equal(original.Cars[0], read.Cars[0]);
        Assert.Equal(original.Cars[1], read.Cars[1]);

        Assert.True(reader.TryReadNext(read));
        Assert.Equal(123_456 + 16_667, read.TimeMicros);
        Assert.False(reader.TryReadNext(read));
    }

    [Fact]
    public void Arquivo_que_nao_e_gravacao_e_rejeitado()
    {
        using var stream = new MemoryStream("NOTRS-123"u8.ToArray());

        Assert.Throws<InvalidDataException>(() => new TelemetryRecordingReader(stream));
    }

    [Fact]
    public void Detector_devolve_o_primeiro_jogo_em_execucao_do_catalogo()
    {
        (GameId, string[])[] catalog =
        [
            (GameId.LeMansUltimate, ["Le Mans Ultimate"]),
            (GameId.Automobilista2, ["AMS2AVX", "AMS2"]),
        ];

        Assert.Equal(GameId.Automobilista2, new GameDetector(catalog, name => name == "AMS2").Detect());
        Assert.Equal(GameId.None, new GameDetector(catalog, _ => false).Detect());
    }
}
