namespace NexShell.Core;

/// <summary>One horizontal slice of a window on its way into the Dock. Source rows are given in shares of the layer.</summary>
public readonly record struct SuctionStrip(double SourceTop, double SourceBottom, PixelRect Area);

/// <summary>
/// The way of a window into the Dock. Progress 0 is the window, 1 is the Dock. The lower rows run ahead of the upper
/// ones, which bends the sides. Windows only draws upright slices, so a slanted side always consists of steps. The bend
/// is therefore limited to what the slices can follow in steps of about one pixel.
/// </summary>
public sealed class SuctionModel
{
    // Widest difference in pixels between the first and the last row on one side.
    private const double Bend = 190;
    private double[] _shares = new double[1200], _lefts = new double[1200], _rights = new double[1200];
    private PixelRect _window, _target;
    private double _lag, _spread;
    private int _top, _rows;

    public static double Ease(double value)
    {
        value = Math.Clamp(value, 0, 1);
        return value * value * (3 - 2 * value);
    }

    /// <summary>Where one of several pictures on top of each other looks inside a pixel, from -0.5 to 0.5. Their average is smooth.</summary>
    public static (double X, double Y) Sample(int index, int count) =>
        count < 2 ? default : ((index + .5) / count - .5, (index * .6180339887 + .5) % 1 - .5);

    /// <summary>
    /// Several pictures on top of each other only average cleanly when they look at different places. How far they may
    /// look depends on how many source pixels fall on one pixel of the screen.
    /// </summary>
    public static (int First, int Last) Shift(int first, int last, int size, double offset, double perPixel)
    {
        int shift = (int)Math.Round(offset * Math.Max(0, perPixel - 1));
        first = Math.Clamp(first + shift, 0, size - 1);
        return (first, Math.Clamp(last + shift, first + 1, size));
    }

    /// <summary>Average width of the picture and the length of its longer side line, counted sideways.</summary>
    public (double Width, double Travel) Pose(PixelRect window, PixelRect target, double progress)
    {
        (_window, _target) = (window, target);
        double far = Math.Max(Math.Abs(target.X - window.X), Math.Abs(target.X + target.Width - window.X - window.Width));
        double lead = Ease(progress / .76), lag = Ease((progress - .24) / .76);
        double most = Ease(.5 / .76) - Ease(.26 / .76), part = Math.Min(1, Bend / Math.Max(1, far * most));
        _spread = (lead - lag) * part;
        _lag = (lead + lag - _spread) / 2;
        _top = (int)Math.Round(Row(0));
        _rows = Math.Max(1, (int)Math.Round(Row(1)) - _top);
        if (_shares.Length <= _rows) (_shares, _lefts, _rights) = (new double[_rows + 256], new double[_rows + 256], new double[_rows + 256]);
        double share = 0, travelLeft = 0, travelRight = 0;
        for (int i = 0; i <= _rows; i++)
        {
            if (i == _rows) share = 1;
            else if (i > 0)
            {
                double low = share, high = 1;
                for (int step = 0; step < 14; step++)
                {
                    double middle = (low + high) / 2;
                    if (Row(middle) < _top + i) low = middle; else high = middle;
                }
                share = (low + high) / 2;
            }
            _shares[i] = share;
            (_lefts[i], _rights[i]) = Sides(share);
            if (i == 0) continue;
            travelLeft += Math.Abs(_lefts[i] - _lefts[i - 1]);
            travelRight += Math.Abs(_rights[i] - _rights[i - 1]);
        }
        return ((_rights[0] - _lefts[0] + _rights[_rows] - _lefts[_rows]) / 2, Math.Max(travelLeft, travelRight));
    }

    /// <summary>
    /// Slices of one layer in the last pose. The layer is the window itself or an own piece above it, given in shares of
    /// the window. A new slice starts where the side has moved by the same distance again. Phase moves these places, so
    /// that several pictures on top of each other have their steps at different rows. Returns the number of slices.
    /// </summary>
    /// <param name="inner">Never reaches beyond the side. For the lowest of several pictures, which is not transparent.</param>
    public int Slice(Span<SuctionStrip> strips, double phase = 0, bool inner = false, double left = 0, double top = 0, double right = 1, double bottom = 1)
    {
        int first = 0, last = _rows;
        if (top > 0) while (first < _rows - 1 && _shares[first + 1] <= top) first++;
        if (bottom < 1) { last = first + 1; while (last < _rows && _shares[last] < bottom) last++; }
        double whole = 0;
        for (int i = first; i < last; i++) whole += Cost(i);
        double step = Math.Max(1, whole / Math.Max(1, strips.Length - 1)), paid = phase * step, size = Math.Max(1e-6, bottom - top);
        int count = 0, from = first;
        double start = 0;
        for (int i = first; i < last; i++)
        {
            paid += Cost(i);
            bool end = i == last - 1;
            if (!end && (paid < step || count >= strips.Length - 1)) continue;
            if (paid >= step) paid -= step;
            int to = i + 1;
            double x = inner ? Math.Max(_lefts[from], _lefts[to]) : (_lefts[from] + _lefts[to]) / 2;
            double width = (inner ? Math.Min(_rights[from], _rights[to]) : (_rights[from] + _rights[to]) / 2) - x;
            int x0 = (int)Math.Round(x + width * left), x1 = Math.Max(x0 + 1, (int)Math.Round(x + width * right));
            double stop = end ? 1 : Math.Clamp((_shares[to] - top) / size, start, 1);
            strips[count++] = new(start, stop, new(x0, _top + from, x1 - x0, to - from));
            (from, start) = (to, stop);
        }
        return count;
    }

    // Straight parts need few slices, but the picture inside is bent as well.
    private double Cost(int row) => Math.Max(Math.Abs(_lefts[row + 1] - _lefts[row]), Math.Abs(_rights[row + 1] - _rights[row])) + (_spread > .001 ? .05 : 0);

    private double Part(double share) => _lag + _spread * Ease(share);
    private double Row(double share)
    {
        double from = _window.Y + _window.Height * share, to = _target.Y + _target.Height * share;
        return from + (to - from) * Part(share);
    }
    private (double Left, double Right) Sides(double share)
    {
        double part = Part(share);
        return (_window.X + (_target.X - _window.X) * part,
            _window.X + _window.Width + (_target.X + _target.Width - _window.X - _window.Width) * part);
    }
}
