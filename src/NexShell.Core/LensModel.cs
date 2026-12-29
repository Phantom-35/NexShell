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
    /// <summary>Keep the outer five percent out of the range unless a whole band needs the contrast.</summary>
    public static (double Dark, double Bright) Contrast(ReadOnlySpan<byte> light, int bandSize)
    {
        if (light.IsEmpty || bandSize <= 0 || light.Length % bandSize != 0)
            throw new ArgumentException("Expected complete bands of brightness samples.");

        int samples = light.Length;
        Span<int> counts = stackalloc int[256];
        counts.Clear();
        double dark = 255, bright = 0;
        while (!light.IsEmpty)
        {
            long sum = 0;
            foreach (byte value in light[..bandSize])
            {
                counts[value]++;
                sum += value;
            }
            double mean = (double)sum / bandSize;
            dark = Math.Min(dark, mean);
            bright = Math.Max(bright, mean);
            light = light[bandSize..];
        }
        var (low, high) = Percentiles(counts, samples);
        return (Math.Min(low, dark) / 255, Math.Max(high, bright) / 255);
    }

    /// <summary>Five percent from each end of a nonempty histogram of byte values.</summary>
    public static (int Low, int High) Percentiles(ReadOnlySpan<int> counts, int samples)
    {
        int low = 0, high = 255;
        int skip = samples / 20;
        while (skip >= counts[low]) skip -= counts[low++];
        skip = samples / 20;
        while (skip >= counts[high]) skip -= counts[high--];
        return (low, high);
    }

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

    /// <summary>
    /// The layer above the picture of a small field with one line of text. It takes its colour from the surroundings,
    /// so a bright spot of the wallpaper turns into a dark shade of its colours and not into flat grey.
    /// </summary>
    /// <param name="tone">The average colour around the field, each part from 0 to 1.</param>
    public static (double Cover, double Red, double Green, double Blue) Shade(double dark, double bright, (double Red, double Green, double Blue) tone, bool light)
    {
        const double Darkest = .74, Night = .13, Day = .95;
        double own = Luminance(tone);
        if (!light)
        {
            // White needs a deep shade. A middle one would look like a disabled control.
            double brightest = .31 - .10 * Math.Clamp((bright - .5) / .5, 0, 1), cover = 1 - Math.Clamp(brightest / Math.Max(bright, .01), .2, 1);
            // A black wallpaper has no colour to take over.
            double scale = own < .02 ? 0 : Night / own;
            return (cover, Deep(tone.Red), Deep(tone.Green), Deep(tone.Blue));

            double Deep(double value) => Math.Clamp((own + (value - own) * 1.6) * scale, 0, .5);
        }
        double lift = Math.Clamp((Darkest - dark) / (Day - Math.Min(dark, .9)), .12, .80);
        // The colour as a pastel: its difference to grey stays small next to white.
        double part = .22 / Math.Max(.35, Math.Max(tone.Red, Math.Max(tone.Green, tone.Blue)));
        return (lift, Pastel(tone.Red), Pastel(tone.Green), Pastel(tone.Blue));

        double Pastel(double value) => Math.Clamp(Day + (value - own) * part, 0, 1);
    }

    public static double Luminance((double Red, double Green, double Blue) tone) => .2126 * tone.Red + .7152 * tone.Green + .0722 * tone.Blue;
}
