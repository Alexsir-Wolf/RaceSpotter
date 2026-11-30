namespace RaceSpotter.Core.Telemetry;

/// <summary>Situações da sessão em que o spotter deve ficar em silêncio (RF-05).</summary>
[Flags]
public enum FrameStatus
{
    /// <summary>Pilotando normalmente.</summary>
    None = 0,

    /// <summary>O jogador está no pit lane ou na garagem.</summary>
    PlayerInPit = 1 << 0,

    /// <summary>O jogo está exibindo um replay.</summary>
    Replay = 1 << 1,

    /// <summary>A câmera está acompanhando outro carro.</summary>
    SpectatingOtherCar = 1 << 2,

    /// <summary>Volta de formação.</summary>
    Formation = 1 << 3,

    /// <summary>Fora de uma sessão ativa (menus, carregamento).</summary>
    NotInSession = 1 << 4,

    /// <summary>Silenciado por configuração (ex.: classificação, bandeira amarela geral).</summary>
    SuppressedBySettings = 1 << 5,
}
