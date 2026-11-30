namespace RaceSpotter.Core.Spotter;

/// <summary>
/// Aviso que o spotter decidiu falar. É o significado, não a frase: o modo oval
/// (por dentro/por fora) e o idioma são resolvidos na camada de voz.
/// </summary>
public enum SpotterCall
{
    /// <summary>Nada a falar neste tick.</summary>
    None = 0,

    /// <summary>Um carro à esquerda.</summary>
    CarLeft,

    /// <summary>Um carro à direita.</summary>
    CarRight,

    /// <summary>Três lado a lado, com você no meio.</summary>
    ThreeWideMiddle,

    /// <summary>Três lado a lado, você na ponta esquerda (dois carros à sua direita).</summary>
    ThreeWideYouOnLeft,

    /// <summary>Três lado a lado, você na ponta direita (dois carros à sua esquerda).</summary>
    ThreeWideYouOnRight,

    /// <summary>A sobreposição anunciada continua.</summary>
    StillThere,

    /// <summary>A esquerda ficou livre.</summary>
    ClearLeft,

    /// <summary>A direita ficou livre.</summary>
    ClearRight,

    /// <summary>Os dois lados ficaram livres ao mesmo tempo.</summary>
    ClearAllRound,
}
