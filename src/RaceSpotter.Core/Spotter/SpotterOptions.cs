namespace RaceSpotter.Core.Spotter;

/// <summary>
/// Parâmetros do spotter. Imutável: para mudar em tempo real, crie outra instância e atribua a
/// <see cref="SpotterEngine.Options"/>, que troca a referência de forma atômica.
/// </summary>
public sealed record SpotterOptions
{
    /// <summary>Padrões do RaceSpotter.</summary>
    public static SpotterOptions Default { get; } = new();

    /// <summary>Comprimento do carro quando o jogo não informa (m).</summary>
    public float CarLength { get; init; } = 4.5f;

    /// <summary>Largura do carro quando o jogo não informa (m).</summary>
    public float CarWidth { get; init; } = 1.8f;

    /// <summary>Raio, em cada eixo do mundo, dentro do qual um rival é considerado (m).</summary>
    public float RegionRadius { get; init; } = 20f;

    /// <summary>Distância lateral máxima, centro a centro, para um rival contar como "ao lado" (m).</summary>
    public float MaxLateralDistance { get; init; } = 8f;

    /// <summary>Folga longitudinal extra antes de considerar o lado livre (histerese, m).</summary>
    public float ClearGap { get; init; } = 0.5f;

    /// <summary>Diferença máxima de velocidade para anunciar uma sobreposição nova (m/s).</summary>
    public float MaxClosingSpeed { get; init; } = 12f;

    /// <summary>Abaixo desta velocidade do jogador o spotter fica em silêncio (m/s).</summary>
    public float MinPlayerSpeed { get; init; } = 10f;

    /// <summary>Diferença máxima de rumo para anunciar uma sobreposição nova (graus). Ignorada se o jogo não informa o rumo.</summary>
    public float MaxHeadingDifferenceDegrees { get; init; } = 60f;

    /// <summary>Desconsiderar rivais no pit lane (RF-06).</summary>
    public bool IgnoreCarsInPit { get; init; } = true;

    /// <summary>Tempo que uma sobreposição nova precisa durar antes de ser anunciada.</summary>
    public TimeSpan OverlapConfirm { get; init; } = TimeSpan.Zero;

    /// <summary>Tempo que a mudança de um carro para dois do mesmo lado precisa durar antes de ser anunciada.</summary>
    public TimeSpan ThreeWideConfirm { get; init; } = TimeSpan.FromMilliseconds(500);

    /// <summary>Espera antes de anunciar que um lado ficou livre.</summary>
    public TimeSpan ClearDelay { get; init; } = TimeSpan.FromMilliseconds(150);

    /// <summary>Intervalo de repetição de "ainda aí" enquanto a sobreposição continua (RF-04).</summary>
    public TimeSpan StillThereInterval { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>Peso da amostra nova na média móvel da velocidade estimada (0–1].</summary>
    public float VelocitySmoothing { get; init; } = 0.5f;

    /// <summary>Intervalo máximo entre duas amostras do mesmo carro para estimar velocidade.</summary>
    public TimeSpan MaxSampleGap { get; init; } = TimeSpan.FromMilliseconds(500);
}
