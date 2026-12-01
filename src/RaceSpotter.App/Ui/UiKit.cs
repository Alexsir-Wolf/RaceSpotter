using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static RaceSpotter.Localization.UiText;

namespace RaceSpotter.App.Ui;

/// <summary>Blocos de interface reutilizáveis, montados em código (sem XAML, compatível com AOT).</summary>
internal static class UiKit
{
    public static TextBlock Title(string text) => new()
    {
        Text = text,
        FontSize = 28,
        FontWeight = FontWeight.SemiBold,
        Foreground = Palette.Text,
    };

    public static TextBlock Subtitle(string text) => new()
    {
        Text = text,
        FontSize = 14,
        Foreground = Palette.TextSecondary,
        TextWrapping = TextWrapping.Wrap,
    };

    public static TextBlock Label(string text, double size = 14, IBrush? color = null) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = color ?? Palette.Text,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static TextBlock Hint(string text) => Label(text, 12.5, Palette.TextMuted);

    /// <summary>Página com título, subtítulo e conteúdo rolável.</summary>
    public static Control Page(string? title, string? subtitle, params Control[] content)
    {
        var stack = new StackPanel { Spacing = 20, Margin = new Thickness(36, 30, 36, 36) };
        var header = new StackPanel { Spacing = 6 };
        if (title is not null)
        {
            header.Children.Add(Title(title));
        }

        if (subtitle is not null)
        {
            header.Children.Add(Subtitle(subtitle));
        }

        stack.Children.Add(header);
        foreach (var item in content)
        {
            stack.Children.Add(item);
        }

        return new ScrollViewer { Content = stack };
    }

    /// <summary>Cartão com título opcional.</summary>
    public static Border Card(string? title, params Control[] content)
    {
        var stack = new StackPanel { Spacing = 14 };
        if (title is not null)
        {
            stack.Children.Add(new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeight.SemiBold, Foreground = Palette.Text });
        }

        foreach (var item in content)
        {
            stack.Children.Add(item);
        }

        return new Border
        {
            Background = Palette.Surface,
            BorderBrush = Palette.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(22),
            Child = stack,
        };
    }

    /// <summary>Linha com rótulo, dica e um interruptor.</summary>
    public static Control ToggleRow(string label, string? hint, bool value, Action<bool> changed)
    {
        var toggle = new ToggleSwitch { IsChecked = value, OnContent = null, OffContent = null, VerticalAlignment = VerticalAlignment.Center };
        AutomationLabel(toggle, label);
        toggle.IsCheckedChanged += (_, _) => changed(toggle.IsChecked == true);

        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(Label(label, 14.5));
        if (hint is not null)
        {
            text.Children.Add(Hint(hint));
        }

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinHeight = 48 };
        grid.Children.Add(text);
        Grid.SetColumn(toggle, 1);
        grid.Children.Add(toggle);
        return grid;
    }

    /// <summary>Controle deslizante com rótulo e valor formatado.</summary>
    public static Control SliderRow(string label, double min, double max, double step, double value, Func<double, string> format, Action<double> changed)
    {
        var display = new TextBlock { Text = format(value), FontFamily = Palette.Mono, FontSize = 14, Foreground = Palette.AmberText, VerticalAlignment = VerticalAlignment.Center };
        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            Value = value,
            TickFrequency = step,
            IsSnapToTickEnabled = true,
        };
        AutomationLabel(slider, label);
        slider.ValueChanged += (_, e) =>
        {
            display.Text = format(e.NewValue);
            changed(e.NewValue);
        };

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Children.Add(Label(label, 14.5));
        Grid.SetColumn(display, 1);
        header.Children.Add(display);

        var stack = new StackPanel { Spacing = 2 };
        stack.Children.Add(header);
        stack.Children.Add(slider);
        return stack;
    }

    public static Button PrimaryButton(string text, Action click)
    {
        var button = new Button
        {
            Content = text,
            Background = Palette.Amber,
            Foreground = Palette.OnAmber,
            FontWeight = FontWeight.SemiBold,
            Padding = new Thickness(18, 10),
            CornerRadius = new CornerRadius(10),
            MinHeight = 44,
        };
        button.Click += (_, _) => click();
        return button;
    }

    public static Button SecondaryButton(string text, Action click)
    {
        var button = new Button
        {
            Content = text,
            Background = Brushes.Transparent,
            BorderBrush = Brush.Parse("#2E3744"),
            BorderThickness = new Thickness(1),
            Foreground = Palette.Text,
            Padding = new Thickness(16, 10),
            CornerRadius = new CornerRadius(10),
            MinHeight = 44,
        };
        button.Click += (_, _) => click();
        return button;
    }

    public static Control Divider() => new Border { Height = 1, Background = Palette.Divider };

    public static string Ms(double value) => string.Create(CultureInfo.CurrentCulture, $"{value:0} ms");

    public static string Seconds(double value) => string.Create(CultureInfo.CurrentCulture, $"{value:0.0} s");

    public static string Percent(double value) => string.Create(CultureInfo.CurrentCulture, $"{value * 100:0}%");

    public static string Meters(double value) => string.Create(CultureInfo.CurrentCulture, $"{value:0.0} m");

    public static string Kmh(double value) => string.Create(CultureInfo.CurrentCulture, $"{value:0} km/h");

    public static string GameName(Telemetry.GameId game) => game switch
    {
        Telemetry.GameId.LeMansUltimate => "Le Mans Ultimate",
        Telemetry.GameId.Automobilista2 => "Automobilista 2",
        Telemetry.GameId.AssettoCorsaCompetizione => "Assetto Corsa Competizione",
        Telemetry.GameId.IRacing => "iRacing",
        _ => Get("status.waiting"),
    };

    private static void AutomationLabel(Control control, string label) =>
        Avalonia.Automation.AutomationProperties.SetName(control, label);
}
