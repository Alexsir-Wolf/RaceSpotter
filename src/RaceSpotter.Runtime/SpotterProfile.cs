using RaceSpotter.Core.Spotter;

namespace RaceSpotter.Runtime;

/// <summary>
/// Configurações do spotter de um jogo (RN-26): tempos, comportamento e dimensões do carro (RN-10). Os valores padrão
/// são os de fábrica, usados por "Restaurar padrão".
/// </summary>
public sealed record SpotterProfile
{
    public double StillThereSeconds { get; init; } = 3;
    public int ClearDelayMs { get; init; } = 150;
    public int OvalClearDelayMs { get; init; } = 500;
    public int OverlapConfirmMs { get; init; }
    public int MinSpeedKmh { get; init; } = 36;
    public bool ThreeWideCalls { get; init; } = true;
    public bool OvalMode { get; init; }
    public bool OvalInsideIsLeft { get; init; } = true;
    public bool IgnoreCarsInPit { get; init; } = true;
    public double CarLength { get; init; } = 4.5;
    public double CarWidth { get; init; } = 1.8;

    /// <summary>Converte para as opções do motor do spotter.</summary>
    public SpotterOptions ToSpotterOptions() => SpotterOptions.Default with
    {
        CarLength = (float)CarLength,
        CarWidth = (float)CarWidth,
        MinPlayerSpeed = MinSpeedKmh / 3.6f,
        IgnoreCarsInPit = IgnoreCarsInPit,
        OverlapConfirm = TimeSpan.FromMilliseconds(OverlapConfirmMs),
        ClearDelay = TimeSpan.FromMilliseconds(OvalMode ? OvalClearDelayMs : ClearDelayMs),
        StillThereInterval = TimeSpan.FromSeconds(StillThereSeconds),
    };
}
