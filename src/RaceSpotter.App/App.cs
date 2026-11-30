using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace RaceSpotter.App;

/// <summary>
/// App de tray: sem janela ao iniciar. A janela de configurações é criada sob demanda
/// e descartada ao fechar, para não consumir recursos durante a corrida.
/// </summary>
internal sealed class App : Application
{
    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private SettingsWindow? _settings;

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            TrayIcon.SetIcons(this, [CreateTrayIcon()]);
            StartupProbe.ReportWhenIdle(desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private TrayIcon CreateTrayIcon()
    {
        var open = new NativeMenuItem("Abrir configurações");
        open.Click += (_, _) => ShowSettings();

        var exit = new NativeMenuItem("Sair do RaceSpotter");
        exit.Click += (_, _) => _desktop?.Shutdown();

        var menu = new NativeMenu();
        menu.Items.Add(open);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(exit);

        var tray = new TrayIcon
        {
            Icon = RadarIcon.Create(),
            ToolTipText = "RaceSpotter",
            Menu = menu,
            IsVisible = true,
        };
        tray.Clicked += (_, _) => ShowSettings();
        return tray;
    }

    private void ShowSettings()
    {
        if (_settings is not null)
        {
            _settings.Activate();
            return;
        }

        _settings = new SettingsWindow();
        _settings.Closed += (_, _) => _settings = null;
        _settings.Show();
        Dispatcher.UIThread.Post(() => _settings?.Activate());
    }
}
