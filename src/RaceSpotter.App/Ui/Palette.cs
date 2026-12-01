using Avalonia.Media;

namespace RaceSpotter.App.Ui;

/// <summary>Cores do design aprovado (tema escuro de cockpit; âmbar = rádio/spotter).</summary>
internal static class Palette
{
    public static readonly Color AmberColor = Color.Parse("#FFB020");

    public static readonly IBrush Background = Brush("#0B0E13");
    public static readonly IBrush Surface = Brush("#12161D");
    public static readonly IBrush SurfaceSunken = Brush("#0E1218");
    public static readonly IBrush SurfaceRaised = Brush("#1D2530");
    public static readonly IBrush Border = Brush("#222A35");
    public static readonly IBrush Divider = Brush("#1D2430");
    public static readonly IBrush Text = Brush("#E8ECF2");
    public static readonly IBrush TextSecondary = Brush("#B4BECC");
    public static readonly IBrush TextMuted = Brush("#8C97A7");
    public static readonly IBrush Amber = new SolidColorBrush(AmberColor);
    public static readonly IBrush AmberText = Brush("#FFD27A");
    public static readonly IBrush AmberSoft = Brush("#1A1608");
    public static readonly IBrush OnAmber = Brush("#1A1200");
    public static readonly IBrush Left = Brush("#FF8A3D");
    public static readonly IBrush LeftSoft = Brush("#2A1C10");
    public static readonly IBrush LeftText = Brush("#FFB27A");
    public static readonly IBrush Right = Brush("#4DA3FF");
    public static readonly IBrush RightSoft = Brush("#10213A");
    public static readonly IBrush RightText = Brush("#8CC4FF");
    public static readonly IBrush Connected = Brush("#3DDC97");
    public static readonly IBrush Idle = Brush("#6B7686");
    public static readonly IBrush Danger = Brush("#FF9B9B");

    public static readonly FontFamily Heading = new("fonts:Inter#Inter");
    public static readonly FontFamily Mono = new("Consolas, Cascadia Mono, monospace");

    private static SolidColorBrush Brush(string hex) => new(Color.Parse(hex));
}
