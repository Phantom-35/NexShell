using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NexShell.Desktop;

/// <summary>
/// Gives every program the same rounded tile. An icon that already is a full tile only gets the common outline,
/// any other shape stands on a plate. All drawing is local and nothing is stored.
/// </summary>
internal static class AppTile
{
    internal const int Size = 192;
    private const double Edge = Size * .05, Side = Size - 2 * Edge;

    /// <summary>A rounded square whose sides run into the corners without a visible joint.</summary>
    internal static Geometry Outline(Rect area)
    {
        const int steps = 96;
        const double power = 2d / 5;
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            for (int i = 0; i < steps; i++)
            {
                double angle = i * 2 * Math.PI / steps, x = Math.Cos(angle), y = Math.Sin(angle);
                var point = new Point(area.X + area.Width / 2 * (1 + Math.Sign(x) * Math.Pow(Math.Abs(x), power)),
                    area.Y + area.Height / 2 * (1 + Math.Sign(y) * Math.Pow(Math.Abs(y), power)));
                if (i == 0) path.BeginFigure(point, isFilled: true, isClosed: true);
                else path.LineTo(point, isStroked: true, isSmoothJoin: true);
            }
        }
        shape.Freeze();
        return shape;
    }

    internal static BitmapSource Create(BitmapSource icon)
    {
        var look = Look(icon);
        if (look.Box.IsEmpty) return icon;
        var tile = new Rect(Edge, Edge, Side, Side);
        var outline = Outline(tile);
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var draw = visual.RenderOpen())
        {
            // A short soft shadow lifts the tile off the glass.
            for (int i = 3; i > 0; i--)
                draw.DrawGeometry(Solid(Color.FromArgb(16, 0, 0, 0)), null, Outline(new Rect(Edge - i, Edge - i + 3, Side + 2 * i, Side + 2 * i)));
            draw.DrawGeometry(look.Full ? Solid(look.Ground) : look.Bright ? Fade(Color.FromRgb(74, 77, 85), Color.FromRgb(32, 34, 39))
                : Fade(Colors.White, Color.FromRgb(228, 231, 237)), null, outline);
            draw.PushClip(outline);
            // The picture may be cropped to its content. The rest of the bitmap lies outside of the clip.
            double room = look.Full ? Side * 1.035 : Side * (look.Round ? .80 : .74);
            double scale = room / Math.Max(look.Box.Width, look.Box.Height);
            draw.DrawImage(icon, new Rect(Size / 2d - (look.Box.X + look.Box.Width / 2) * scale, Size / 2d - (look.Box.Y + look.Box.Height / 2) * scale,
                icon.PixelWidth * scale, icon.PixelHeight * scale));
            draw.Pop();
            var light = new LinearGradientBrush(Color.FromArgb(120, 255, 255, 255), Color.FromArgb(18, 255, 255, 255), 90);
            light.Freeze();
            var rim = new Pen(light, 2);
            rim.Freeze();
            draw.DrawGeometry(null, rim, Outline(Rect.Inflate(tile, -1, -1)));
        }
        var result = new RenderTargetBitmap(Size, Size, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }

    /// <param name="Full">The icon already is a filled rounded square.</param>
    /// <param name="Ground">Its color along the sides, for corners that are rounder than the common outline.</param>
    /// <param name="Bright">Nearly white drawings need a dark plate.</param>
    internal readonly record struct Kind(Rect Box, bool Full, bool Round, bool Bright, Color Ground);

    internal static Kind Look(BitmapSource icon)
    {
        int width = icon.PixelWidth, height = icon.PixelHeight;
        var source = icon.Format == PixelFormats.Bgra32 ? icon : new FormatConvertedBitmap(icon, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[width * height * 4];
        source.CopyPixels(pixels, width * 4, 0);
        int left = width, top = height, right = -1, bottom = -1;
        long solid = 0, bright = 0;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int at = (y * width + x) * 4;
                if (pixels[at + 3] < 128) continue;
                solid++;
                if (.114 * pixels[at] + .587 * pixels[at + 1] + .299 * pixels[at + 2] > 205) bright++;
                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
            }
        if (right < 0) return new(Rect.Empty, false, false, false, default);
        var box = new Rect(left, top, right - left + 1, bottom - top + 1);
        double filled = solid / (box.Width * box.Height), shape = box.Width / box.Height;
        bool square = shape is > .94 and < 1.06;
        // A disc covers 79 percent of its box, a rounded square clearly more.
        bool full = square && filled > .90;
        long red = 0, green = 0, blue = 0, count = 0;
        if (full)
        {
            int inset = Math.Max(1, (int)(box.Width * .04));
            for (int step = 35; step <= 65; step += 3)
            {
                int x = left + (int)((box.Width - 1) * step / 100), y = top + (int)((box.Height - 1) * step / 100);
                foreach (var (px, py) in new[] { (x, top + inset), (x, bottom - inset), (left + inset, y), (right - inset, y) })
                {
                    int at = (Math.Clamp(py, 0, height - 1) * width + Math.Clamp(px, 0, width - 1)) * 4;
                    if (pixels[at + 3] < 128) continue;
                    (blue, green, red, count) = (blue + pixels[at], green + pixels[at + 1], red + pixels[at + 2], count + 1);
                }
            }
        }
        var ground = count == 0 ? Colors.White : Color.FromRgb((byte)(red / count), (byte)(green / count), (byte)(blue / count));
        return new(box, full && count > 0, square && filled is > .74 and <= .90, bright > solid * .72, ground);
    }

    private static Brush Solid(Color color) => Theme.Brush(color);
    private static Brush Fade(Color top, Color bottom)
    {
        var brush = new LinearGradientBrush(top, bottom, 90);
        brush.Freeze();
        return brush;
    }
}
