using RaceSpotter.Core.Telemetry;
using RaceSpotter.Telemetry;

namespace RaceSpotter.Runtime.Tests;

/// <summary>Fonte de telemetria controlada pelo teste.</summary>
internal sealed class FakeTelemetrySource : ITelemetrySource
{
    public Queue<ReadResult> Reads { get; } = new();

    public bool ConnectResult { get; set; } = true;

    public int ConnectAttempts { get; private set; }

    public int Disconnects { get; private set; }

    public int ReadCount { get; private set; }

    public GameId Game => GameId.LeMansUltimate;

    public bool IsConnected { get; private set; }

    public bool IsLayoutIncompatible { get; set; }

    public bool IsAwaitingSession { get; set; }

    public bool TryConnect()
    {
        ConnectAttempts++;
        IsConnected = ConnectResult;
        return ConnectResult;
    }

    public bool WaitForData(TimeSpan timeout) => true;

    public ReadResult Read(TelemetryFrame frame)
    {
        ReadCount++;
        return Reads.Count > 0 ? Reads.Dequeue() : ReadResult.NoNewData;
    }

    public void Disconnect()
    {
        Disconnects++;
        IsConnected = false;
    }

    public void Dispose()
    {
    }
}
