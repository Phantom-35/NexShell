namespace NexShell.Core;

public enum WallpaperFit { Center, Tile, Stretch, Fit, Fill, Span }

/// <summary>Where Windows puts a wallpaper. Places count from the upper left corner of the display.</summary>
public static class WallpaperPlacement
{
    public static IEnumerable<(double X, double Y, double Width, double Height)> Place(WallpaperFit fit, int width, int height, PixelRect display, PixelRect desktop)
    {
        if (width <= 0 || height <= 0) yield break;
        if (fit == WallpaperFit.Tile)
        {
            // The pattern begins at the upper left corner of the primary display.
            double left = -Wrap(display.X, width), top = -Wrap(display.Y, height);
            for (double y = top; y < display.Height; y += height)
                for (double x = left; x < display.Width; x += width) yield return (x, y, width, height);
            yield break;
        }
        var area = fit == WallpaperFit.Span ? desktop : display;
        double across = area.Width / (double)width, down = area.Height / (double)height;
        (double X, double Y) scale = fit switch
        {
            WallpaperFit.Center => (1, 1),
            WallpaperFit.Stretch => (across, down),
            WallpaperFit.Fit => (Math.Min(across, down), Math.Min(across, down)),
            _ => (Math.Max(across, down), Math.Max(across, down))
        };
        double w = width * scale.X, h = height * scale.Y;
        yield return (area.X - display.X + (area.Width - w) / 2, area.Y - display.Y + (area.Height - h) / 2, w, h);

        static double Wrap(double value, double size) => ((value % size) + size) % size;
    }
}

/// <summary>The shape of the liquid edge: a rounded rim that bends the scene more the closer it comes to the edge.</summary>
public static class LensModel
{
    /// <summary>Width of the bent rim and the largest shift, in layout units.</summary>
    public static (double Depth, double Shift) Rim(double height) =>
        (Math.Clamp(height * .30, 6, 22), Math.Clamp(height * .42, 7, 24));

    /// <summary>How far a point shows the scene from further inside. The slope of a quarter circle, like a drop of water.</summary>
    public static double Bend(double inset, double depth, double shift)
    {
        double part = 1 - Math.Clamp(inset / depth, 0, 1);
        return shift * (1 - Math.Sqrt(1 - part * part));
    }

    /// <summary>The bent picture is already dimmed for the text. Only a breath of tint remains, a little more in the Island.</summary>
    public static double Tint(int preference, bool light, bool deep) =>
        Math.Clamp((light ? .12 : .06) + (deep ? light ? .20 : .44 : 0) + (Math.Clamp(preference, 78, 100) - 88) / 90d, .02, .60);

    /// <summary>
    /// Keeps the colours of the scene and only dims it as far as the text needs. Black and white pictures behind
    /// the glass therefore look different, while the fixed range of the frosted glass turns both into grey.
    /// </summary>
    public static (double Gain, double Lift) Range(double dark, double bright, bool light)
    {
        const double Brightest = .42, Darkest = .70;
        if (!light) return (Math.Clamp(Brightest / Math.Max(bright, .01), .34, 1), .015);
        double lift = Math.Clamp((Darkest - dark) / Math.Max(1 - dark, .01), .12, .72);
        return (1 - lift, lift);
    }
}
