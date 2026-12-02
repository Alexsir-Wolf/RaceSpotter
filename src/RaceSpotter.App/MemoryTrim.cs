using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace RaceSpotter.App;

/// <summary>
/// Devolve ao Windows a memória da janela de configurações depois que ela fecha (RN-33, T-29).
/// </summary>
/// <remarks>
/// <para>Sem isso, a árvore visual descartada e os buffers do Skia continuam no heap e no working set até a próxima
/// coleta grande, e o processo fica perto de 265 MB depois de abrir a janela uma vez.</para>
/// <para>A coleta compactadora pausa as threads por alguns milissegundos. Ela roda uma vez, alguns segundos depois de
/// fechar a janela, com o usuário saindo da tela de configuração; nunca no caminho crítico (ADR-002).</para>
/// </remarks>
internal static class MemoryTrim
{
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(3);
    private static DispatcherTimer? _pending;

    /// <summary>Agenda a limpeza; fechar e abrir a janela de novo antes do prazo cancela a anterior.</summary>
    public static void AfterWindowClosed()
    {
        _pending?.Stop();
        _pending = new DispatcherTimer { Interval = Delay };
        _pending.Tick += (_, _) =>
        {
            _pending?.Stop();
            _pending = null;
            Run();
        };
        _pending.Start();
    }

    /// <summary>Cancela uma limpeza pendente (a janela reabriu).</summary>
    public static void Cancel()
    {
        _pending?.Stop();
        _pending = null;
    }

    private static void Run()
    {
        var before = Process.GetCurrentProcess();
        var workingSetBefore = before.WorkingSet64;

        // Compacta o LOH também: bitmaps e glifos da janela costumam ir para ele.
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: false);

        // Tira do working set as páginas que o processo não está usando; as que voltarem a ser usadas retornam sob demanda.
        SetProcessWorkingSetSizeEx(Process.GetCurrentProcess().Handle, -1, -1, 0);

        var after = Process.GetCurrentProcess();
        Trace.TraceInformation($"Memória depois de fechar a janela: {workingSetBefore / (1024 * 1024)} MB → {after.WorkingSet64 / (1024 * 1024)} MB (working set).");
    }

    // DllImport com tipos blittable (o LibraryImport gera código unsafe, que o projeto do app não habilita). Retorno
    // BOOL (0 = falha), ignorado: se o Windows recusar, a memória só não sai do working set.
    [DllImport("kernel32.dll")]
    private static extern int SetProcessWorkingSetSizeEx(nint process, nint minimum, nint maximum, uint flags);
}
