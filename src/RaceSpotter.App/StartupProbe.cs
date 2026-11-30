using System.Diagnostics;
using System.Globalization;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace RaceSpotter.App;

/// <summary>
/// Medição de inicialização (RNF-08). Se a variável RACESPOTTER_STARTUP_PROBE apontar para um arquivo,
/// grava ali os milissegundos entre o início do processo e o app ficar ocioso com o tray criado, e encerra.
/// </summary>
internal static class StartupProbe
{
    public const string EnvironmentVariable = "RACESPOTTER_STARTUP_PROBE";

    public static void ReportWhenIdle(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var target = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (string.IsNullOrWhiteSpace(target))
        {
            return;
        }

        Dispatcher.UIThread.Post(
            () =>
            {
                var elapsed = DateTime.Now - Process.GetCurrentProcess().StartTime;
                File.WriteAllText(target, elapsed.TotalMilliseconds.ToString("F0", CultureInfo.InvariantCulture));
                desktop.Shutdown();
            },
            DispatcherPriority.ApplicationIdle);
    }
}
