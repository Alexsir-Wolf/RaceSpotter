namespace RaceSpotter.Core.Telemetry;

/// <summary>
/// Um carro num frame de telemetria, já convertido para a convenção do RaceSpotter.
/// </summary>
/// <remarks>
/// <para>Convenção de coordenadas (plano horizontal, em metros): <c>X</c> cresce para a direita de quem
/// olha para <c>+Z</c>. <c>Yaw</c> é o rumo em radianos: 0 aponta para <c>+Z</c> e π/2 aponta para <c>+X</c>.
/// Assim, a frente do carro é <c>(sin Yaw, cos Yaw)</c> e a direita é <c>(cos Yaw, −sin Yaw)</c>.</para>
/// <para>Cada adaptador de jogo é responsável por converter o sistema do jogo para esta convenção.</para>
/// </remarks>
public struct CarSample
{
    /// <summary>Identificador estável do carro no jogo (slot). Não é a posição na lista.</summary>
    public int Id { get; set; }

    /// <summary>Posição lateral no mundo, em metros.</summary>
    public float X { get; set; }

    /// <summary>Posição longitudinal no mundo, em metros.</summary>
    public float Z { get; set; }

    /// <summary>Rumo em radianos (ver convenção). Só vale se <see cref="HasYaw"/>.</summary>
    public float Yaw { get; set; }

    /// <summary>Velocidade escalar em m/s.</summary>
    public float Speed { get; set; }

    /// <summary>O jogo forneceu um rumo confiável para este carro.</summary>
    public bool HasYaw { get; set; }

    /// <summary>Carro no pit lane ou na garagem.</summary>
    public bool InPit { get; set; }

    /// <summary>Amostra utilizável (posição válida e carro ativo na sessão).</summary>
    public bool Valid { get; set; }
}
