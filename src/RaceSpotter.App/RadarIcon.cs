using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace RaceSpotter.App;

/// <summary>Desenha o ícone de radar do RaceSpotter em tempo de execução (sem asset binário).</summary>
internal static class RadarIcon
{
    private static readonly Color Amber = Color.FromRgb(0xFF, 0xB0, 0x20);

    public static WindowIcon Create(int size = 64)
    {
        using var bitmap = CreateBitmap(size);
        using var png = new MemoryStream();
        bitmap.Save(png, PngBitmapEncoderOptions.Default);
        png.Position = 0;
        return new WindowIcon(png);
    }

    /// <summary>O mesmo desenho como bitmap (para exibir na interface).</summary>
    public static RenderTargetBitmap CreateBitmap(int size)
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(size, size), new Vector(96, 96));
        using (var ctx = bitmap.CreateDrawingContext())
        {
            var center = new Point(size / 2.0, size / 2.0);
            var stroke = size / 12.0;
            var solid = new SolidColorBrush(Amber);
            var faded = new SolidColorBrush(Color.FromArgb(0x8C, Amber.R, Amber.G, Amber.B));

            ctx.DrawEllipse(null, new Pen(solid, stroke), center, size * 0.42, size * 0.42);
            ctx.DrawEllipse(null, new Pen(faded, stroke), center, size * 0.21, size * 0.21);
            ctx.DrawLine(new Pen(solid, stroke, lineCap: PenLineCap.Round), center, new Point(size * 0.86, size * 0.28));
            ctx.DrawEllipse(solid, null, center, stroke * 0.9, stroke * 0.9);
        }

        return bitmap;
    }
}
