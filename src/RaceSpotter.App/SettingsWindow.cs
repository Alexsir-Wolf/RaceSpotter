using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using RaceSpotter.App.Pages;
using RaceSpotter.App.Ui;
using RaceSpotter.Runtime;
using RaceSpotter.Telemetry;
using static RaceSpotter.Localization.UiText;

namespace RaceSpotter.App;

/// <summary>
/// Janela de configurações com menu lateral. É criada sob demanda e descartada ao fechar: durante a corrida
/// o app fica só no tray, sem árvore visual nem timer de UI.
/// </summary>
internal sealed class SettingsWindow : Window
{
    private static readonly string[] Sections = ["nav.dashboard", "nav.games", "nav.spotter", "nav.voice", "nav.audio"];

    private readonly SpotterService _service;
    private readonly SettingsController _settings;
    private readonly ContentControl _content = new();
    private readonly StackPanel _nav = new() { Spacing = 4 };
    private readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private DashboardPage? _dashboard;
    private int _section;
    private GameId _profileGame;
    private SettingsPageState _shownState;

    public SettingsWindow(SpotterService service, SettingsController settings, int section = 0)
    {
        _service = service;
        _settings = settings;

        // Começa no perfil do jogo conectado; sem jogo, no do LMU (RN-26).
        _profileGame = service.ActiveProfileGame is GameId.None ? GameId.LeMansUltimate : service.ActiveProfileGame;

        Title = "RaceSpotter";
        Width = 1180;
        Height = 780;
        MinWidth = 900;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = AppIcons.App();
        Background = Palette.Background;
        FontFamily = Palette.Heading;

        var sidebar = new Border
        {
            Background = Palette.Background,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(14, 22),
            Child = BuildSidebar(),
        };

        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("240,*") };
        root.Children.Add(sidebar);
        Grid.SetColumn(_content, 1);
        root.Children.Add(_content);
        Content = root;

        _refresh.Tick += (_, _) =>
        {
            _dashboard?.Refresh();
            RefreshLivePage();
        };
        LanguageChanged += OnLanguageChanged;
        _service.PacksLoaded += OnPacksLoaded;
        Opened += (_, _) => _refresh.Start();
        Closed += (_, _) =>
        {
            _refresh.Stop();
            LanguageChanged -= OnLanguageChanged;
            _service.PacksLoaded -= OnPacksLoaded;

            // Solta a árvore visual na hora, para a coleta depois do fechamento encontrar tudo livre.
            _dashboard = null;
            _content.Content = null;
            Content = null;
        };

        Show(Math.Clamp(section, 0, Sections.Length - 1));
    }

    private Control BuildSidebar()
    {
        var logo = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(8, 0, 0, 24) };
        logo.Children.Add(new Image { Source = AppIcons.SymbolForDarkBackground(), Width = 28, Height = 28 });
        logo.Children.Add(new TextBlock { Text = "RaceSpotter", FontSize = 20, FontWeight = FontWeight.Bold, Foreground = Palette.Text, VerticalAlignment = VerticalAlignment.Center });

        var footer = new TextBlock
        {
            Text = $"{Get("app.tagline")}\n{typeof(SettingsWindow).Assembly.GetName().Version?.ToString(3)}",
            FontSize = 12,
            Foreground = Palette.TextMuted,
            Margin = new Thickness(8, 0),
            TextWrapping = TextWrapping.Wrap,
        };

        var dock = new DockPanel();
        DockPanel.SetDock(logo, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        dock.Children.Add(logo);
        dock.Children.Add(footer);
        dock.Children.Add(_nav);
        RebuildNav();
        return dock;
    }

    private void RebuildNav()
    {
        _nav.Children.Clear();
        for (var i = 0; i < Sections.Length; i++)
        {
            var index = i;
            var active = i == _section;
            var button = new Button
            {
                Content = Get(Sections[i]),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                MinHeight = 44,
                Padding = new Thickness(14, 0),
                CornerRadius = new CornerRadius(10),
                FontSize = 15,
                Background = active ? Palette.SurfaceRaised : Brushes.Transparent,
                Foreground = active ? Palette.Amber : Palette.TextSecondary,
                BorderThickness = new Thickness(0),
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            button.Click += (_, _) => Show(index);
            _nav.Children.Add(button);
        }
    }

    private SettingsPageState CurrentState() => new(_service.ActiveProfileGame, _service.AudioDeviceMissing);

    /// <summary>Remonta a página Spotter ou Áudio e rádio aberta quando o que ela mostra muda no serviço (T-30).</summary>
    private void RefreshLivePage()
    {
        var now = CurrentState();
        if ((_section == 2 && now.ChangesSpotterPage(_shownState)) || (_section == 4 && now.ChangesAudioPage(_shownState)))
        {
            Show(_section);
        }
    }

    private void Show(int section)
    {
        _section = section;
        _shownState = CurrentState();
        _dashboard = null;
        _content.Content = section switch
        {
            0 => (_dashboard = new DashboardPage(_service, _settings)).View,
            1 => SettingsPages.Games(_settings),
            2 => SettingsPages.Spotter(_settings, _service, _profileGame, game =>
            {
                _profileGame = game;
                Show(2);
            }),
            3 => SettingsPages.Voice(_settings, _service, () => Show(3)),
            _ => SettingsPages.Audio(_settings, _service, () => Show(4)),
        };
        RebuildNav();
    }

    /// <summary>Pacotes carregaram depois da tela montada: remonta a seção de voz, se aberta.</summary>
    private void OnPacksLoaded() => Dispatcher.UIThread.Post(() =>
    {
        if (_section == 3)
        {
            Show(3);
        }
    });

    private void OnLanguageChanged()
    {
        Show(_section);
        if (Content is Grid { Children: [Border sidebar, ..] })
        {
            sidebar.Child = BuildSidebar();
        }
    }
}
