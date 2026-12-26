namespace NexShell.Core;

public enum CaptionKind { None, Bar, Corner }
public enum WindowSpot { Left, Right, Top, Bottom, TopLeft, TopRight, BottomLeft, BottomRight }

/// <summary>Where the own window buttons go. All values are physical pixels.</summary>
public static class CaptionModel
{
    // Results of WM_NCHITTEST.
    public const int Minimize = 8, Maximize = 9, Close = 20;
    public const int MaxExcluded = 64;

    /// <summary>
    /// Reads the button strip from hit tests taken from the right edge to the left. The strip has to end at the
    /// right edge and carry a close and a minimize button. Everything else keeps its own buttons.
    /// </summary>
    public static int StripWidth(IReadOnlyList<int> hits, int step)
    {
        int first = -1, last = -1;
        bool close = false, minimize = false;
        for (int i = 0; i < hits.Count; i++)
        {
            if (hits[i] is not (Minimize or Maximize or Close))
            {
                // Some programs leave a thin gap between two buttons.
                if (first < 0 || i + 1 < hits.Count && hits[i + 1] is (Minimize or Maximize or Close)) continue;
                break;
            }
            if (first < 0) first = i;
            last = i;
            close |= hits[i] == Close;
            minimize |= hits[i] == Minimize;
        }
        return close && minimize && first * step <= 16 ? (last + 1) * step : 0;
    }

    /// <summary>Upper edge and height of the strip, read from hit tests on the close button from top to bottom.</summary>
    public static (int Top, int Height) StripHeight(IReadOnlyList<int> hits, int step)
    {
        int first = -1, last = -1;
        for (int i = 0; i < hits.Count; i++)
        {
            if (hits[i] == Close) { if (first < 0) first = i; last = i; }
            else if (first >= 0) break;
        }
        if (first < 0) return (0, 0);
        // The resize edge above the button belongs to the strip.
        int top = first * step <= 12 ? 0 : first * step;
        return (top, (last + 1) * step - top);
    }

    /// <summary>A window with a title bar of its own above the content gets a whole bar, all others only a corner.</summary>
    public static CaptionKind Classify(int strip, int captionHeight, double scale) =>
        strip <= 0 ? CaptionKind.None
        : captionHeight >= 20 * scale && captionHeight <= 48 * scale ? CaptionKind.Bar : CaptionKind.Corner;

    /// <summary>
    /// The content ends at the display. Windows keeps an invisible grip and a see-through line of one pixel around it.
    /// </summary>
    public static PixelRect FillDisplay(PixelRect outer, PixelRect frame, PixelRect display)
    {
        const int line = 1;
        int left = Grip(frame.X - outer.X) + line, top = Grip(frame.Y - outer.Y);
        int right = Grip(outer.X + outer.Width - frame.X - frame.Width) + line;
        int bottom = Grip(outer.Y + outer.Height - frame.Y - frame.Height) + line;
        return new(display.X - left, display.Y - top, display.Width + left + right, display.Height + top + bottom);
        static int Grip(int value) => Math.Clamp(value, 0, 32);
    }

    public static PixelRect Arrange(PixelRect work, WindowSpot spot)
    {
        int halfWidth = work.Width / 2, halfHeight = work.Height / 2;
        bool right = spot is WindowSpot.Right or WindowSpot.TopRight or WindowSpot.BottomRight;
        bool bottom = spot is WindowSpot.Bottom or WindowSpot.BottomLeft or WindowSpot.BottomRight;
        bool wide = spot is WindowSpot.Top or WindowSpot.Bottom;
        bool tall = spot is WindowSpot.Left or WindowSpot.Right;
        return new(right ? work.X + halfWidth : work.X, bottom ? work.Y + halfHeight : work.Y,
            wide ? work.Width : right ? work.Width - halfWidth : halfWidth,
            tall ? work.Height : bottom ? work.Height - halfHeight : halfHeight);
    }

    /// <summary>The Dock answers along the whole lower edge, the Island only around the middle of the upper one.</summary>
    public static bool AtEdge(PixelRect display, (int X, int Y) point, bool bottom, bool shown)
    {
        if (point.X < display.X || point.X >= display.X + display.Width || point.Y < display.Y || point.Y >= display.Y + display.Height) return false;
        if (bottom) return point.Y >= display.Y + display.Height - (shown ? 120 : 2);
        return point.Y < display.Y + (shown ? 70 : 2) && Math.Abs(point.X - display.X - display.Width / 2) < display.Width / 7;
    }

    public static string[] NormalizeExcluded(string[]? names) => (names ?? [])
        .Where(name => name is { Length: > 0 and <= 128 } && !name.Any(c => char.IsControl(c) || c is '\\' or '/'))
        .Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxExcluded).ToArray();
}
