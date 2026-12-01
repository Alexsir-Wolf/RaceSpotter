using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using RaceSpotter.App.Ui;
using RaceSpotter.Runtime;
using static RaceSpotter.Localization.UiText;

namespace RaceSpotter.App;

/// <summary>
/// App de tray: sem janela ao iniciar. O serviço do spotter roda desde o início; a janela de configurações
/// é criada sob demanda e descartada ao fechar, para não consumir recursos durante a corrida.
/// </summary>
internal sealed class App : Application
{
    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private SettingsWindow? _window;
    private SpotterService? _service;
    private SettingsController? _settings;
    private TrayIcon? _tray;
    private NativeMenuItem? _statusItem;
    private NativeMenuItem? _toggleItem;
    private NativeMenuItem? _pauseItem;
    private NativeMenuItem? _updateItem;
    private bool _lightTaskbar;
    private readonly UpdateChecker _updates = new();

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
        Resources["SystemAccentColor"] = Palette.AmberColor;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            var store = new SettingsStore();
            var settings = store.Load();
            Language = settings.UiLanguage;

            _service = new SpotterService(settings);
            if (Environment.GetEnvironmentVariable(StartupProbe.EnvironmentVariable) is null)
            {
                _service.Start();
            }

            _settings = new SettingsController(store, _service, settings);
            _tray = CreateTrayIcon();
            TrayIcon.SetIcons(this, [_tray]);
            LanguageChanged += RefreshTrayTexts;

            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += (_, _) => RefreshTrayTexts();
            timer.Start();

            desktop.ShutdownRequested += (_, _) =>
            {
                _settings.Flush();
                _service.Dispose();
            };

            if (desktop.Args?.Contains("--abrir") == true)
            {
                var index = Array.IndexOf(desktop.Args, "--secao");
                ShowSettings(index >= 0 && index + 1 < desktop.Args.Length && int.TryParse(desktop.Args[index + 1], out var section) ? section : 0);
            }

            _updates.UpdateReady += () => Dispatcher.UIThread.Post(ShowUpdateItem);
            _updates.CheckInBackground();

            StartupProbe.ReportWhenIdle(desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Atualização baixada: aparece no topo do menu do tray; nunca reinicia sozinho no meio de uma corrida.</summary>
    private void ShowUpdateItem()
    {
        if (_updateItem is not null || _tray?.Menu is not { } menu)
        {
            return;
        }

        _updateItem = new NativeMenuItem { Header = Format("tray.update", _updates.ReadyVersion) };
        _updateItem.Click += (_, _) =>
        {
            _settings?.Flush();
            _service?.Dispose();
            _updates.ApplyAndRestart();
        };
        menu.Items.Insert(0, _updateItem);
        menu.Items.Insert(1, new NativeMenuItemSeparator());
    }

    private TrayIcon CreateTrayIcon()
    {
        _statusItem = new NativeMenuItem { IsEnabled = false };
        _toggleItem = new NativeMenuItem { ToggleType = MenuItemToggleType.CheckBox };
        _toggleItem.Click += (_, _) => _settings!.Update(s => s with { SpotterEnabled = !s.SpotterEnabled });

        var test = new NativeMenuItem();
        test.Click += (_, _) => _service!.Say("radio.check");

        _pauseItem = new NativeMenuItem();
        _pauseItem.Click += (_, _) =>
        {
            if (_service!.Status.PausedUntil is null)
            {
                _service.PauseFor(TimeSpan.FromMinutes(10));
            }
            else
            {
                _service.Resume();
            }

            RefreshTrayTexts();
        };

        var open = new NativeMenuItem();
        open.Click += (_, _) => ShowSettings();
        var exit = new NativeMenuItem();
        exit.Click += (_, _) => _desktop?.Shutdown();

        var menu = new NativeMenu();
        foreach (var item in new NativeMenuItemBase[] { _statusItem, new NativeMenuItemSeparator(), _toggleItem, test, _pauseItem, new NativeMenuItemSeparator(), open, exit })
        {
            menu.Items.Add(item);
        }

        // Textos dos itens fixos: guardados para atualizar ao trocar o idioma.
        _fixedItems = [(test, "tray.test"), (open, "tray.settings"), (exit, "tray.exit")];

        _lightTaskbar = AppIcons.IsTaskbarLight();
        var tray = new TrayIcon { Icon = AppIcons.Tray(_lightTaskbar), Menu = menu, IsVisible = true };
        tray.Clicked += (_, _) => ShowSettings();
        RefreshTrayTexts(tray);
        return tray;
    }

    private (NativeMenuItem Item, string Key)[] _fixedItems = [];

    private void RefreshTrayTexts() => RefreshTrayTexts(_tray);

    private void RefreshTrayTexts(TrayIcon? tray)
    {
        if (_service is null || tray is null)
        {
            return;
        }

        var status = _service.Status;
        var line = status.PausedUntil is { } until ? Format("status.paused", until.ToString("t", System.Globalization.CultureInfo.CurrentCulture))
            : status.Connected ? Format("status.connected", UiKit.GameName(status.Game))
            : Get("status.waiting");

        _statusItem!.Header = line;
        _toggleItem!.Header = Get("spotter.active");
        _toggleItem.IsChecked = status.SpotterEnabled;
        _pauseItem!.Header = Get(status.PausedUntil is null ? "tray.pause" : "tray.resume");
        foreach (var (item, key) in _fixedItems)
        {
            item.Header = Get(key);
        }

        if (_updateItem is not null)
        {
            _updateItem.Header = Format("tray.update", _updates.ReadyVersion);
        }

        tray.ToolTipText = $"RaceSpotter · {line}";

        // O usuário pode trocar o tema do Windows com o app aberto: o ícone do tray acompanha.
        var lightTaskbar = AppIcons.IsTaskbarLight();
        if (lightTaskbar != _lightTaskbar)
        {
            _lightTaskbar = lightTaskbar;
            tray.Icon = AppIcons.Tray(lightTaskbar);
        }
    }

    private void ShowSettings(int section = 0)
    {
        if (_window is not null)
        {
            _window.Activate();
            return;
        }

        _window = new SettingsWindow(_service!, _settings!, section);
        _window.Closed += (_, _) => _window = null;
        _window.Show();
        Dispatcher.UIThread.Post(() => _window?.Activate());
    }
}
