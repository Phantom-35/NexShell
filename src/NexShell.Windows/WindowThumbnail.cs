using System.Runtime.InteropServices;
using NexShell.Core;

namespace NexShell.Windows;

/// <summary>
/// A live picture of a window, drawn by Windows. Windows shrinks it without a filter, which turns text into noise.
/// Several links on top of each other look at different places inside every pixel. Their average is smooth.
/// </summary>
public sealed class WindowThumbnail : IDisposable
{
    private const int RowPictures = 4;
    private readonly nint[] _corners, _pictures;
    private readonly int _round;
    private PixelRect? _shown;
    private (int X, int Y) _grip;

    private WindowThumbnail(nint[] corners, nint[] pictures, int round) => (_corners, _pictures, _round) = (corners, pictures, round);
    public int Width { get; private init; }
    public int Height { get; private init; }

    /// <summary>The last picture of a minimized window. Null when Windows only kept its small title stub.</summary>
    /// <param name="round">Radius of the corners in pixels. Only straight slices are possible, so a line has to run over them.</param>
    public static WindowThumbnail? Rest(nint destination, TrackedWindow source, int round = 0, int pictures = 12)
    {
        if (!WindowTracker.IsCurrent(source) || GetWindowDisplayAffinity(source.Handle, out uint affinity) && affinity != 0) return null;
        return Link(destination, source.Handle, round, pictures) is { } link ? link.Width >= 100 && link.Height >= 60 ? link : Drop(link) : null;
    }

    /// <summary>A picture of an own window. It keeps its transparent parts.</summary>
    public static WindowThumbnail? Own(nint destination, nint source) => Link(destination, source, 0, 1);

    public static WindowThumbnail? Show(nint destination, TrackedWindow source, PixelRect area, int round = 0)
    {
        if (Rest(destination, source, round, 8) is not { } link) return null;
        link.Move(area);
        return link._shown is null ? Drop(link) : link;
    }

    private static WindowThumbnail? Drop(WindowThumbnail link)
    {
        link.Dispose();
        return null;
    }

    private static WindowThumbnail? Link(nint destination, nint source, int round, int pictures)
    {
        int rows = 0;
        while (Inset(rows, round) > 1) rows++;
        var links = new nint[2 * rows * RowPictures + pictures];
        for (int i = 0; i < links.Length; i++)
            if (DwmRegisterThumbnail(destination, source, out links[i]) < 0)
            {
                foreach (nint link in links.Take(i)) _ = DwmUnregisterThumbnail(link);
                return null;
            }
        var result = new WindowThumbnail(links[..^pictures], links[^pictures..], round);
        if (DwmQueryThumbnailSourceSize(links[0], out Size native) >= 0 && native.Width > 0 && native.Height > 0)
            return new(result._corners, result._pictures, round) { Width = native.Width, Height = native.Height, _grip = WindowGrip.Of(source) };
        return Drop(result);
    }

    // How far a circle leaves the corner in the given row. One pixel disappears below the line that runs over it.
    private static int Inset(int row, int round)
    {
        double y = round - row - .5;
        return y <= 0 ? 0 : (int)Math.Round(round - Math.Sqrt(round * round - y * y));
    }

    /// <summary>Shows the picture as large as it fits into the area.</summary>
    public void Move(PixelRect area) => Place(DockPreviewPlacement.Letterbox(area, Width, Height), new(0, 0, Width, Height), 255);

    /// <summary>Shows a part of the source exactly in the given place.</summary>
    public void Place(PixelRect place, PixelRect part, byte opacity)
    {
        if (place.Width <= 0 || place.Height <= 0 || (place, part, opacity) == (_shown, _part, _opacity)) return;
        (_shown, _part, _opacity) = (place, part, opacity);
        int slots = _corners.Length / (2 * RowPictures), rows = slots;
        if (place.Height <= 2 * rows + 2) rows = 0;
        int left = _grip.X + part.X, top = _grip.Y + part.Y;
        double across = part.Width / (double)place.Width, down = part.Height / (double)place.Height;
        for (int i = 0; i < slots; i++)
        {
            int inset = Inset(i, _round);
            foreach (bool upper in new[] { true, false })
            {
                int y = upper ? i : place.Height - 1 - i;
                var links = _corners.AsSpan((2 * i + (upper ? 0 : 1)) * RowPictures, RowPictures);
                for (int n = 0; n < links.Length; n++)
                {
                    if (i >= rows || place.Width <= 2 * inset + 2) { Hide(links[n]); continue; }
                    var (x, z) = SuctionModel.Sample(n, links.Length);
                    int side = (int)Math.Round(inset * across), first = (int)Math.Round(y * down);
                    var (x0, x1) = SuctionModel.Shift(side, part.Width - side, part.Width, x, across);
                    var (y0, y1) = SuctionModel.Shift(first, Math.Max(first + 1, (int)Math.Round((y + 1) * down)), part.Height, z, down);
                    Set(links[n], new(place.X + inset, place.Y + y, place.X + place.Width - inset, place.Y + y + 1),
                        new(left + x0, top + y0, left + x1, top + y1), (byte)Math.Round(opacity / (n + 1d)));
                }
            }
        }
        int skipped = (int)Math.Round(rows * down);
        for (int i = 0; i < _pictures.Length; i++)
        {
            var (x, y) = SuctionModel.Sample(i, _pictures.Length);
            var (x0, x1) = SuctionModel.Shift(0, part.Width, part.Width, x, across);
            var (y0, y1) = SuctionModel.Shift(skipped, part.Height - skipped, part.Height, y, down);
            Set(_pictures[i], new(place.X, place.Y + rows, place.X + place.Width, place.Y + place.Height - rows),
                new(left + x0, top + y0, left + x1, top + y1), (byte)Math.Round(opacity / (i + 1d)));
        }

        static void Set(nint link, Rect destination, Rect source, byte opacity) => _ = DwmUpdateThumbnailProperties(link,
            new ThumbnailProperties { Flags = 1 | 2 | 4 | 8, Opacity = opacity, Visible = true, Destination = destination, Source = source });
    }
    private PixelRect _part;
    private byte _opacity;

    public void Hide()
    {
        if (_shown is null) return;
        _shown = null;
        foreach (nint link in _corners.Concat(_pictures)) Hide(link);
    }
    private static void Hide(nint link) => _ = DwmUpdateThumbnailProperties(link, new ThumbnailProperties { Flags = 8 });

    private bool _disposed;
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _shown = null;
        foreach (nint link in _corners.Concat(_pictures)) _ = DwmUnregisterThumbnail(link);
    }

    [StructLayout(LayoutKind.Sequential)] private readonly record struct Rect(int Left, int Top, int Right, int Bottom);
    [StructLayout(LayoutKind.Sequential)] private struct Size { public int Width, Height; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct ThumbnailProperties
    {
        public uint Flags;
        public Rect Destination;
        public Rect Source;
        public byte Opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool Visible;
        [MarshalAs(UnmanagedType.Bool)] public bool SourceOnly;
    }
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowDisplayAffinity(nint window, out uint affinity);
    [DllImport("dwmapi.dll")] private static extern int DwmRegisterThumbnail(nint destination, nint source, out nint thumbnail);
    [DllImport("dwmapi.dll")] private static extern int DwmUnregisterThumbnail(nint thumbnail);
    [DllImport("dwmapi.dll")] private static extern int DwmQueryThumbnailSourceSize(nint thumbnail, out Size size);
    [DllImport("dwmapi.dll")] private static extern int DwmUpdateThumbnailProperties(nint thumbnail, in ThumbnailProperties data);
}
