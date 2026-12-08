namespace RaceSpotter.Runtime;

/// <summary>Como devolver a memória da janela de configurações depois que ela fecha (RN-33, T-29).</summary>
public enum MemoryTrimMode
{
    /// <summary>
    /// Com o jogo conectado: só uma coleta em segundo plano, sem pausar as threads de telemetria e áudio, e sem tirar
    /// páginas do working set, para o próximo aviso não pagar faltas de página (ADR-002, RN-30).
    /// </summary>
    Background,

    /// <summary>Sem jogo: coleta bloqueante e compactadora, inclusive do LOH, e redução do working set.</summary>
    Full,
}

/// <summary>Escolhe o modo da limpeza no momento em que ela roda, e não quando a janela fecha (T-29).</summary>
public static class MemoryTrimPolicy
{
    /// <summary>O modo para o estado da conexão; o jogo pode ter conectado entre o fechamento e a limpeza.</summary>
    public static MemoryTrimMode For(bool gameConnected) =>
        gameConnected ? MemoryTrimMode.Background : MemoryTrimMode.Full;
}
