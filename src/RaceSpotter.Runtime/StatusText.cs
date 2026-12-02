using RaceSpotter.Localization;
using RaceSpotter.Telemetry;

namespace RaceSpotter.Runtime;

/// <summary>Linha de status mostrada no Painel e no tray (RN-22, RN-23).</summary>
public static class StatusText
{
    /// <summary>
    /// Texto do status atual. A ordem de prioridade é: layout incompatível, silenciado, aguardando sessão,
    /// conectado e aguardando um jogo.
    /// </summary>
    /// <param name="status">Estado do serviço.</param>
    /// <param name="gameName">Nome de exibição de cada jogo.</param>
    /// <param name="withRate">Acrescenta a frequência dos dados quando conectado (Painel).</param>
    public static string Line(ServiceStatus status, Func<GameId, string> gameName, bool withRate)
    {
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(gameName);

        if (status.IncompatibleGame != GameId.None)
        {
            return UiText.Format("status.incompatible", gameName(status.IncompatibleGame));
        }

        if (status.PausedUntil is { } until)
        {
            return UiText.Format("status.paused", until.ToString("t", System.Globalization.CultureInfo.CurrentCulture));
        }

        if (status.Connected && status.AwaitingSession)
        {
            // Jogo no menu: sem frequência, porque 0 Hz pareceria falha (RN-22).
            return UiText.Get("status.awaitingSession");
        }

        if (status.Connected)
        {
            var connected = UiText.Format("status.connected", gameName(status.Game));
            return withRate ? $"{connected} · {UiText.Format("status.rate", status.FramesPerSecond)}" : connected;
        }

        // Sem estado "conectando": o app só reconhece o jogo ao conectar (SPEC-UI-001, lacuna 7).
        return UiText.Get("status.waiting");
    }
}
