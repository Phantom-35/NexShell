namespace NexShell.Core;

public readonly record struct PixelRect(int X, int Y, int Width, int Height);
public sealed record Display(string Id, string Name, bool Primary, PixelRect WorkArea)
{
    public PixelRect? Bounds { get; init; }
}
public enum OverlayEdge { Top, Bottom }
public enum OverlayAlignment { Center, Left, Right, Stretch }

public static class OverlayPlacement
{
    public const string PrimaryMonitor = "@primary";

    public static string? NormalizeMonitor(string? id) => id is { Length: > 0 and <= 512 }
        && !string.IsNullOrWhiteSpace(id) && !id.Any(char.IsControl) ? id : null;

    public static Display? ResolveTarget(IReadOnlyList<Display> displays, string? choice, string? shared)
        => Resolve(displays, choice == PrimaryMonitor ? null : choice ?? shared);

    public static Display? Resolve(IReadOnlyList<Display> displays, string? id)
    {
        return displays.FirstOrDefault(display => display.Id == id)
            ?? displays.FirstOrDefault(display => display.Primary)
            ?? displays.FirstOrDefault();
    }

    public static PixelRect Calculate(PixelRect workArea, double width, double height, uint dpi, OverlayEdge edge,
        int gap = 8, OverlayAlignment alignment = OverlayAlignment.Center)
    {
        double pixelsPerDip = Math.Max(1u, dpi) / 96d;
        int sideGap = Math.Min((int)Math.Round(8 * pixelsPerDip), Math.Max(0, (workArea.Width - 1) / 2));
        int edgeGap = Math.Min((int)Math.Round(Math.Max(0, gap) * pixelsPerDip), Math.Max(0, workArea.Height - 1));
        int pixelWidth = Math.Clamp((int)Math.Round(width * pixelsPerDip), 1, Math.Max(1, workArea.Width - 2 * sideGap));
        int pixelHeight = Math.Clamp((int)Math.Round(height * pixelsPerDip), 1, Math.Max(1, workArea.Height - edgeGap));
        int x = workArea.X + (alignment switch
        {
            OverlayAlignment.Left => sideGap,
            OverlayAlignment.Right => workArea.Width - sideGap - pixelWidth,
            _ => (workArea.Width - pixelWidth) / 2
        });
        int y = edge == OverlayEdge.Top
            ? workArea.Y + edgeGap
            : workArea.Y + workArea.Height - edgeGap - pixelHeight;
        return alignment == OverlayAlignment.Stretch ? new(workArea.X, y, workArea.Width, pixelHeight) : new(x, y, pixelWidth, pixelHeight);
    }

    /// <summary>
    /// Where a window has to go so that its title bar is below a strip at the upper edge. Null means it may stay.
    /// The frame is what one sees, the outer area includes the invisible grip Windows keeps around it.
    /// </summary>
    public static PixelRect? BelowTop(PixelRect outer, PixelRect frame, PixelRect bounds, PixelRect work, bool sizable)
    {
        bool covers = frame.X <= bounds.X && frame.Y <= bounds.Y && frame.X + frame.Width >= bounds.X + bounds.Width
            && frame.Y + frame.Height >= bounds.Y + bounds.Height;
        if (work.Y <= bounds.Y || frame.Y >= work.Y || covers) return null;
        int over = sizable ? Math.Max(0, frame.Height - work.Height) : 0;
        return outer with { Y = outer.Y + work.Y - frame.Y, Height = outer.Height - over };
    }

    /// <summary>The middle of the room. A window that is larger than the room gets smaller.</summary>
    public static PixelRect Fit(int width, int height, PixelRect room)
    {
        (width, height) = (Math.Min(width, room.Width), Math.Min(height, room.Height));
        return new(room.X + (room.Width - width) / 2, room.Y + (room.Height - height) / 2, width, height);
    }

    public static bool ContainsCenter(PixelRect outer, PixelRect inner)
    {
        int x = inner.X + inner.Width / 2;
        int y = inner.Y + inner.Height / 2;
        return x >= outer.X && y >= outer.Y && (long)x < (long)outer.X + outer.Width && (long)y < (long)outer.Y + outer.Height;
    }
}
