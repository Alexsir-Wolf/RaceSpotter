using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using Avalonia.Threading;
using RaceSpotter.Runtime;

namespace RaceSpotter.App;

/// <summary>
/// Devolve ao Windows a memória da janela de configurações depois que ela fecha (RN-33, T-29).
/// </summary>
/// <remarks>
/// <para>Sem isso, a árvore visual descartada e os buffers do Skia continuam no heap e no working set até a próxima
/// coleta grande, e o processo fica perto de 265 MB depois de abrir a janela uma vez.</para>
/// <para>Com o jogo conectado, a limpeza não pausa as threads nem tira páginas do working set (ADR-002, RN-30): só
/// pede uma coleta em segundo plano, igual às que o GC já faz em <c>SustainedLowLatency</c>. A coleta compactadora e a
/// redução do working set ficam para quando não há jogo (<see cref="MemoryTrimPolicy"/>).</para>
/// </remarks>
internal static class MemoryTrim
{
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(3);
    private static DispatcherTimer? _pending;

    /// <summary>
    /// Agenda a limpeza; fechar e abrir a janela de novo antes do prazo cancela a anterior. O estado da conexão é lido
    /// na hora da limpeza, porque o jogo pode conectar nesse intervalo.
    /// </summary>
    public static void AfterWindowClosed(Func<bool> gameConnected)
    {
        _pending?.Stop();
        _pending = new DispatcherTimer { Interval = Delay };
        _pending.Tick += (_, _) =>
        {
            _pending?.Stop();
            _pending = null;
            Run(MemoryTrimPolicy.For(gameConnected()));
        };
        _pending.Start();
    }

    /// <summary>Cancela uma limpeza pendente (a janela reabriu).</summary>
    public static void Cancel()
    {
        _pending?.Stop();
        _pending = null;
    }

    private static void Run(MemoryTrimMode mode)
    {
        using var self = Process.GetCurrentProcess();
        var workingSetBefore = self.WorkingSet64;
        var pauseBefore = GC.GetTotalPauseDuration();

        if (mode == MemoryTrimMode.Full)
        {
            // Compacta o LOH também: bitmaps e glifos da janela costumam ir para ele.
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: false);

            // Tira do working set as páginas que o processo não está usando; as que voltarem a ser usadas retornam sob demanda.
            SetProcessWorkingSetSizeEx(self.Handle, -1, -1, 0);
        }
        else
        {
            // Coleta de geração 2 em segundo plano: as threads gerenciadas seguem rodando durante a marcação.
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: false);
        }

        self.Refresh();
        var pause = GC.GetTotalPauseDuration() - pauseBefore;
        Trace.TraceInformation(
            $"Limpeza depois de fechar a janela ({mode}): {workingSetBefore / (1024 * 1024)} MB → {self.WorkingSet64 / (1024 * 1024)} MB (working set), pausa de GC {pause.TotalMilliseconds:F1} ms.");
    }

    // DllImport com tipos blittable (o LibraryImport gera código unsafe, que o projeto do app não habilita). Retorno
    // BOOL (0 = falha), ignorado: se o Windows recusar, a memória só não sai do working set.
    [DllImport("kernel32.dll")]
    private static extern int SetProcessWorkingSetSizeEx(nint process, nint minimum, nint maximum, uint flags);
}
