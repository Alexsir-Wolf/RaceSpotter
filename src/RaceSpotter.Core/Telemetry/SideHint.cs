namespace RaceSpotter.Core.Telemetry;

/// <summary>
/// Indicação de carros ao lado fornecida pelo próprio jogo (ex.: iRacing). Quando presente,
/// substitui o cálculo geométrico, mas passa pela mesma máquina de estados.
/// </summary>
public enum SideHint
{
    /// <summary>O jogo não fornece a indicação: usar geometria.</summary>
    Unavailable = 0,

    /// <summary>Nenhum carro ao lado.</summary>
    Clear,

    /// <summary>Um carro à esquerda.</summary>
    CarLeft,

    /// <summary>Um carro à direita.</summary>
    CarRight,

    /// <summary>Um carro de cada lado.</summary>
    CarLeftRight,

    /// <summary>Dois carros à esquerda.</summary>
    TwoCarsLeft,

    /// <summary>Dois carros à direita.</summary>
    TwoCarsRight,
}
