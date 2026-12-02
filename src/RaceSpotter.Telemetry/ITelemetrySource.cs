using RaceSpotter.Core.Telemetry;

namespace RaceSpotter.Telemetry;

/// <summary>Resultado de uma leitura de telemetria.</summary>
public enum ReadResult
{
    /// <summary>O frame foi preenchido com dados novos.</summary>
    NewData,

    /// <summary>O jogo não publicou nada novo desde a última leitura; o frame não foi alterado.</summary>
    NoNewData,

    /// <summary>A fonte não está conectada (jogo fechado ou memória indisponível).</summary>
    NotConnected,

    /// <summary>O layout publicado pelo jogo não é o esperado (versão incompatível). Nada foi lido.</summary>
    LayoutMismatch,
}

/// <summary>
/// Fonte de telemetria de um jogo. Uma instância é usada por uma única thread (a de telemetria).
/// </summary>
public interface ITelemetrySource : IDisposable
{
    /// <summary>Jogo desta fonte.</summary>
    GameId Game { get; }

    /// <summary>Conectada à memória compartilhada do jogo.</summary>
    bool IsConnected { get; }

    /// <summary>
    /// A última tentativa de conectar ou de ler encontrou o jogo aberto, mas com um layout diferente do esperado
    /// (RN-23): a fonte não lê os dados e a UI deve avisar o usuário em vez de tratar como "jogo fechado".
    /// </summary>
    bool IsLayoutIncompatible { get; }

    /// <summary>
    /// Conectada, mas a última leitura encontrou o jogo sem sessão (menu ou carregamento): a UI mostra "aguardando
    /// sessão" em vez de "conectado" (RN-22).
    /// </summary>
    bool IsAwaitingSession { get; }

    /// <summary>Tenta conectar. Barato quando o jogo não está aberto; pode ser chamado periodicamente.</summary>
    bool TryConnect();

    /// <summary>
    /// Espera o jogo sinalizar dados novos, no máximo <paramref name="timeout"/>. Fontes sem sinal do jogo
    /// apenas aguardam o tempo e devolvem <c>true</c>; a leitura decide se há dado novo.
    /// </summary>
    bool WaitForData(TimeSpan timeout);

    /// <summary>Lê o estado atual para <paramref name="frame"/> sem alocar memória.</summary>
    ReadResult Read(TelemetryFrame frame);

    /// <summary>Libera os recursos do jogo, mantendo a fonte reutilizável.</summary>
    void Disconnect();
}
