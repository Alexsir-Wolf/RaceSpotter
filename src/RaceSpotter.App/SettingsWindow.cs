using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace RaceSpotter.App;

/// <summary>Janela de configurações. Por enquanto só a casca; as telas chegam na fase F5.</summary>
internal sealed class SettingsWindow : Window
{
    public SettingsWindow()
    {
        Title = "RaceSpotter";
        Width = 1040;
        Height = 680;
        MinWidth = 720;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = RadarIcon.Create();
        Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0E, 0x13));

        Content = new StackPanel
        {
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = "RaceSpotter",
                    FontSize = 30,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEC, 0xF2)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                },
                new TextBlock
                {
                    Text = "As telas de configuração chegam na fase F5.",
                    FontSize = 15,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xB4, 0xBE, 0xCC)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                },
            },
        };
    }
}
