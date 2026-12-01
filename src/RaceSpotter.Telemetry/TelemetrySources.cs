using System.Runtime.Versioning;
using RaceSpotter.Telemetry.Games.Lmu;

namespace RaceSpotter.Telemetry;

/// <summary>Cria a fonte de telemetria de cada jogo.</summary>
[SupportedOSPlatform("windows")]
public static class TelemetrySources
{
    /// <summary>Jogos com adaptador implementado.</summary>
    public static IReadOnlyList<GameId> Supported { get; } = [GameId.LeMansUltimate];

    /// <summary>Cria a fonte do jogo, ou <c>null</c> se o adaptador ainda não existe.</summary>
    public static ITelemetrySource? Create(GameId game) => game switch
    {
        GameId.LeMansUltimate => new LmuTelemetrySource(),
        _ => null,
    };
}
