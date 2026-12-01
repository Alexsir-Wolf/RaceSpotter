using System.Diagnostics;

namespace RaceSpotter.Telemetry;

/// <summary>
/// Descobre qual jogo suportado está aberto pelo nome do processo. Pensado para ser chamado
/// cerca de uma vez por segundo, fora do caminho crítico.
/// </summary>
public sealed class GameDetector
{
    private static readonly (GameId Game, string[] Processes)[] DefaultCatalog =
    [
        (GameId.LeMansUltimate, ["Le Mans Ultimate"]),
        (GameId.Automobilista2, ["AMS2AVX", "AMS2"]),
        (GameId.AssettoCorsaCompetizione, ["AC2-Win64-Shipping"]),
        (GameId.IRacing, ["iRacingSim64DX11"]),
    ];

    private readonly (GameId Game, string[] Processes)[] _catalog;
    private readonly Func<string, bool> _isRunning;

    public GameDetector()
        : this(DefaultCatalog, IsProcessRunning)
    {
    }

    internal GameDetector((GameId Game, string[] Processes)[] catalog, Func<string, bool> isRunning)
    {
        _catalog = catalog;
        _isRunning = isRunning;
    }

    /// <summary>Primeiro jogo suportado em execução, na ordem do catálogo, ou <see cref="GameId.None"/>.</summary>
    public GameId Detect()
    {
        foreach (var (game, processes) in _catalog)
        {
            foreach (var process in processes)
            {
                if (_isRunning(process))
                {
                    return game;
                }
            }
        }

        return GameId.None;
    }

    private static bool IsProcessRunning(string name)
    {
        var processes = Process.GetProcessesByName(name);
        var running = processes.Length > 0;
        foreach (var process in processes)
        {
            process.Dispose();
        }

        return running;
    }
}
