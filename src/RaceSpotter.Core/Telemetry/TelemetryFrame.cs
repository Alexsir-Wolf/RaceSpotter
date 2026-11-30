namespace RaceSpotter.Core.Telemetry;

/// <summary>
/// Um frame de telemetria normalizado. É pré-alocado e reutilizado pelo adaptador a cada leitura,
/// para não alocar no caminho crítico.
/// </summary>
/// <remarks>Entregue ao motor só quando o jogo tiver dados novos: frames repetidos distorcem a velocidade estimada.</remarks>
public sealed class TelemetryFrame
{
    /// <summary>Capacidade padrão de carros por frame.</summary>
    public const int DefaultCapacity = 128;

    public TelemetryFrame(int capacity = DefaultCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        Cars = new CarSample[capacity];
    }

    /// <summary>Instante do frame em microssegundos, de um relógio monotônico.</summary>
    public long TimeMicros { get; set; }

    /// <summary>Índice do jogador em <see cref="Cars"/>, ou −1 se desconhecido.</summary>
    public int PlayerIndex { get; set; } = -1;

    /// <summary>Quantidade de posições preenchidas em <see cref="Cars"/>.</summary>
    public int CarCount { get; set; }

    /// <summary>Situação da sessão.</summary>
    public FrameStatus Status { get; set; }

    /// <summary>Comprimento do carro do jogador informado pelo jogo, em metros; 0 = usar o padrão.</summary>
    public float PlayerCarLength { get; set; }

    /// <summary>Largura do carro do jogador informada pelo jogo, em metros; 0 = usar o padrão.</summary>
    public float PlayerCarWidth { get; set; }

    /// <summary>Indicação nativa de carros ao lado, quando o jogo fornece.</summary>
    public SideHint SideHint { get; set; }

    /// <summary>Buffer de carros. Somente as primeiras <see cref="CarCount"/> posições valem.</summary>
#pragma warning disable CA1819 // Buffer pré-alocado e reutilizado de propósito (zero alocação).
    public CarSample[] Cars { get; }
#pragma warning restore CA1819
}
