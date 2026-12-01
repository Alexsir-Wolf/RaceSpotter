using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using RaceSpotter.App.Ui;
using RaceSpotter.Core.Spotter;
using RaceSpotter.Runtime;
using static RaceSpotter.App.Ui.UiKit;
using static RaceSpotter.Localization.UiText;

namespace RaceSpotter.App.Pages;

/// <summary>Painel: status, radar lateral ao vivo, voz ativa, desempenho e últimos avisos.</summary>
internal sealed class DashboardPage
{
    private readonly SpotterService _service;
    private readonly SettingsController _settings;
    private readonly Ellipse _statusDot = new() { Width = 10, Height = 10 };
    private readonly TextBlock _statusText = Label("", 14, Palette.TextSecondary);
    private readonly ToggleSwitch _spotterToggle = new() { OnContent = null, OffContent = null };
    private readonly Border _leftZone = Zone();
    private readonly Border _rightZone = Zone();
    private readonly TextBlock _leftLabel = ZoneLabel(Get("dashboard.left"));
    private readonly TextBlock _rightLabel = ZoneLabel(Get("dashboard.right"));
    private readonly TextBlock _lastCall = Label("—", 17, Palette.AmberText);
    private readonly TextBlock _voiceName = Label("", 16);
    private readonly TextBlock _rate = new() { FontFamily = Palette.Mono, FontSize = 20, Foreground = Palette.Text };
    private readonly StackPanel _history = new() { Spacing = 2 };
    private readonly TextBlock _audioError = Label("", 13, Palette.Danger);
    private int _renderedCallCount = -1;

    public DashboardPage(SpotterService service, SettingsController settings)
    {
        _service = service;
        _settings = settings;
        _spotterToggle.IsChecked = settings.Current.SpotterEnabled;
        _spotterToggle.IsCheckedChanged += (_, _) => _settings.Update(s => s with { SpotterEnabled = _spotterToggle.IsChecked == true });
        View = Build();
        Refresh();
    }

    public Control View { get; }

    public void Refresh()
    {
        var status = _service.Status;
        _statusDot.Fill = status.Connected ? Palette.Connected : Palette.Idle;
        _statusText.Text = status.PausedUntil is { } until ? Format("status.paused", until.ToString("t", System.Globalization.CultureInfo.CurrentCulture))
            : status.Connected ? $"{Format("status.connected", GameName(status.Game))} · {Format("status.rate", status.FramesPerSecond)}"
            : status.Game != Telemetry.GameId.None ? Format("status.detected", GameName(status.Game))
            : Get("status.waiting");

        Light(_leftZone, _leftLabel, status.AnnouncedLeft > 0, Palette.Left, Palette.LeftSoft, Palette.LeftText);
        Light(_rightZone, _rightLabel, status.AnnouncedRight > 0, Palette.Right, Palette.RightSoft, Palette.RightText);
        _voiceName.Text = status.VoicePackName ?? Get("dashboard.noPack");
        _rate.Text = Format("status.rate", status.FramesPerSecond);
        _audioError.Text = status.AudioError is { } error ? Format("dashboard.audioError", error) : "";
        _audioError.IsVisible = status.AudioError is not null;

        // O histórico só muda quando há aviso novo: remontar a lista a 4 Hz custava CPU à toa.
        var callCount = _service.CallCount;
        if (callCount == _renderedCallCount && _history.Children.Count > 0)
        {
            return;
        }

        _renderedCallCount = callCount;
        var history = _service.History();
        _lastCall.Text = history.Count > 0 ? Describe(history[0].Call) : "—";
        _history.Children.Clear();
        if (history.Count == 0)
        {
            _history.Children.Add(Hint(Get("dashboard.noHistory")));
        }

        foreach (var item in history.Take(6))
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Margin = new Thickness(0, 6) };
            row.Children.Add(new TextBlock { Text = item.Time.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture), FontFamily = Palette.Mono, FontSize = 13, Foreground = Palette.TextMuted });
            row.Children.Add(Label(Describe(item.Call), 14.5));
            _history.Children.Add(row);
        }
    }

    private Control Build()
    {
        var status = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        status.Children.Add(_statusDot);
        status.Children.Add(_statusText);
        _statusDot.VerticalAlignment = VerticalAlignment.Center;

        var toggleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        toggleRow.Children.Add(Label(Get("spotter.active"), 15));
        toggleRow.Children.Add(_spotterToggle);

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var titles = new StackPanel { Spacing = 6 };
        titles.Children.Add(Title(Get("nav.dashboard")));
        titles.Children.Add(status);
        header.Children.Add(titles);
        Grid.SetColumn(toggleRow, 1);
        toggleRow.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(toggleRow);

        var car = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        car.Children.Add(new Border { Width = 44, Height = 88, CornerRadius = new CornerRadius(12), Background = Palette.Text });
        car.Children.Add(ZoneLabel(Get("dashboard.you")));

        var radar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, HorizontalAlignment = HorizontalAlignment.Center };
        radar.Children.Add(WithLabel(_leftZone, _leftLabel));
        radar.Children.Add(car);
        radar.Children.Add(WithLabel(_rightZone, _rightLabel));

        var lastCall = new Border
        {
            Background = Palette.AmberSoft,
            BorderBrush = Brush.Parse("#4A3A10"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16, 12),
            Child = _lastCall,
        };

        var radarCard = Card(Get("dashboard.radar"), new Border
        {
            Height = 260,
            Background = Palette.SurfaceSunken,
            CornerRadius = new CornerRadius(12),
            Child = radar,
        }, lastCall);

        var voiceButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        voiceButtons.Children.Add(PrimaryButton(Get("tray.test"), () => _service.Say("radio.check")));
        var voiceCard = Card(Get("dashboard.voice"), _voiceName, voiceButtons);

        var rateBlock = new StackPanel { Spacing = 4 };
        rateBlock.Children.Add(Hint(Get("dashboard.readRate")));
        rateBlock.Children.Add(_rate);
        var performanceCard = Card(Get("dashboard.performance"), rateBlock);

        var side = new StackPanel { Spacing = 20 };
        side.Children.Add(voiceCard);
        side.Children.Add(performanceCard);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("3*,2*") };
        grid.Children.Add(radarCard);
        side.Margin = new Thickness(20, 0, 0, 0);
        Grid.SetColumn(side, 1);
        grid.Children.Add(side);

        return Page(null, null, header, _audioError, grid, Card(Get("dashboard.history"), _history));
    }

    private static Border Zone() => new()
    {
        Width = 92,
        Height = 200,
        CornerRadius = new CornerRadius(12),
        BorderThickness = new Thickness(2),
    };

    private static TextBlock ZoneLabel(string text) => new()
    {
        Text = text,
        FontFamily = Palette.Mono,
        FontSize = 12,
        FontWeight = FontWeight.SemiBold,
        Foreground = Palette.TextMuted,
        HorizontalAlignment = HorizontalAlignment.Center,
    };

    private static StackPanel WithLabel(Border zone, TextBlock label)
    {
        var stack = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(zone);
        stack.Children.Add(label);
        return stack;
    }

    private static void Light(Border zone, TextBlock label, bool on, IBrush color, IBrush soft, IBrush text)
    {
        zone.Background = on ? soft : Palette.Surface;
        zone.BorderBrush = on ? color : Palette.Border;
        label.Foreground = on ? text : Palette.TextMuted;
    }

    private static string Describe(SpotterCall call) => call switch
    {
        SpotterCall.CarLeft => Localization.PhraseCatalog.Spotter.Texts("spotter.car_left", Language).FirstOrDefault() ?? "←",
        SpotterCall.CarRight => Localization.PhraseCatalog.Spotter.Texts("spotter.car_right", Language).FirstOrDefault() ?? "→",
        SpotterCall.ThreeWideMiddle => Localization.PhraseCatalog.Spotter.Texts("spotter.three_wide_middle", Language).FirstOrDefault() ?? "3×",
        SpotterCall.ThreeWideYouOnLeft => Localization.PhraseCatalog.Spotter.Texts("spotter.three_wide_you_on_left", Language).FirstOrDefault() ?? "3×",
        SpotterCall.ThreeWideYouOnRight => Localization.PhraseCatalog.Spotter.Texts("spotter.three_wide_you_on_right", Language).FirstOrDefault() ?? "3×",
        SpotterCall.StillThere => Localization.PhraseCatalog.Spotter.Texts("spotter.still_there", Language).FirstOrDefault() ?? "…",
        SpotterCall.ClearLeft => Localization.PhraseCatalog.Spotter.Texts("spotter.clear_left", Language).FirstOrDefault() ?? "✓",
        SpotterCall.ClearRight => Localization.PhraseCatalog.Spotter.Texts("spotter.clear_right", Language).FirstOrDefault() ?? "✓",
        SpotterCall.ClearAllRound => Localization.PhraseCatalog.Spotter.Texts("spotter.clear_all_round", Language).FirstOrDefault() ?? "✓",
        _ => "",
    };
}
