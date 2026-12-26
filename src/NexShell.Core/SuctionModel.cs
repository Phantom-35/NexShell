namespace NexShell.Core;

/// <summary>One horizontal slice of a window on its way into the Dock.</summary>
public readonly record struct SuctionStrip(double SourceTop, double SourceBottom, PixelRect Area);

/// <summary>The funnel between a window and its place in the Dock. Progress 0 is the window, 1 is the Dock.</summary>
public static class SuctionModel
{
    public static double Ease(double value)
    {
        value = Math.Clamp(value, 0, 1);
        return value * value * (3 - 2 * value);
    }

    /// <summary>
    /// Slices of one layer. The layer is the window itself or an own piece above it, given in shares of the window.
    /// More slices go where the edge runs at an angle, because that is where steps would show.
    /// </summary>
    public static void Slice(PixelRect window, PixelRect target, double progress, Span<SuctionStrip> strips,
        double left = 0, double top = 0, double right = 1, double bottom = 1)
    {
        double bend = Ease(progress / .45), slide = Ease((progress - .22) / .78), reach = Ease(progress / .62);
        double upper = window.Y + (target.Y - window.Y) * slide;
        double lower = window.Y + window.Height + (target.Y + target.Height - window.Y - window.Height) * reach;
        double span = Math.Max(1, target.Y - window.Y);

        double Narrow(double y) => Ease((y - window.Y) / span) * bend;
        double Row(double share) => upper + (lower - upper) * share;
        double Weight(double share) => share + 2.5 * Narrow(Row(share));

        double first = Weight(top), whole = Weight(bottom) - first, share = top;
        int count = strips.Length, y0 = (int)Math.Round(Row(top));
        for (int i = 0; i < count; i++)
        {
            double next = bottom;
            if (i < count - 1)
            {
                // Weight never falls, so a short search finds the slice border.
                double goal = first + whole * (i + 1) / count, low = share, high = bottom;
                for (int step = 0; step < 12; step++)
                {
                    double middle = (low + high) / 2;
                    if (Weight(middle) < goal) low = middle; else high = middle;
                }
                next = (low + high) / 2;
            }
            int y1 = Math.Max(y0 + 1, (int)Math.Round(Row(next)));
            double narrow = Narrow((y0 + y1) / 2d);
            double x = window.X + (target.X - window.X) * narrow, width = window.Width + (target.Width - window.Width) * narrow;
            int x0 = (int)Math.Round(x + width * left), x1 = Math.Max(x0 + 1, (int)Math.Round(x + width * right));
            double size = Math.Max(1e-6, bottom - top);
            strips[i] = new((share - top) / size, (next - top) / size, new(x0, y0, x1 - x0, y1 - y0));
            share = next;
            y0 = y1;
        }
    }
}
