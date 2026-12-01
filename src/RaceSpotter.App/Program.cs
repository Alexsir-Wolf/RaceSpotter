using Avalonia;
using Avalonia.Controls;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows")]

namespace RaceSpotter.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Precisa ser a primeira coisa do app: trata os ganchos de instalação, atualização e desinstalação do Velopack.
        Velopack.VelopackApp.Build().Run();
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }

    // Usado também pelo designer/ferramentas do Avalonia.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
