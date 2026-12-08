namespace RaceSpotter.Runtime.Tests;

/// <summary>Limpeza de memória depois de fechar a janela (T-29, RN-33, ADR-002).</summary>
public sealed class MemoryTrimPolicyTests
{
    [Fact]
    public void Com_o_jogo_conectado_a_limpeza_nao_pausa_o_caminho_critico()
    {
        Assert.Equal(MemoryTrimMode.Background, MemoryTrimPolicy.For(gameConnected: true));
    }

    [Fact]
    public void Sem_jogo_a_limpeza_compacta_e_reduz_o_working_set()
    {
        Assert.Equal(MemoryTrimMode.Full, MemoryTrimPolicy.For(gameConnected: false));
    }
}
