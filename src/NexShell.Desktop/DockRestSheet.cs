using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>
/// Edge and small program icon for the minimized windows in the Dock. Windows always draws live pictures above the
/// content of a window, so nothing of the Dock itself can stand in front of them. This sheet is cloaked: nobody sees or
/// clicks it, but Windows keeps its picture, and the Dock shows parts of it as live pictures too. Picture, edge and
/// icon then move in the same frame.
/// </summary>
internal sealed class DockRestSheet : IDisposable
{
    /// <summary>Room around the picture for an icon that hangs over its corner, in layout units.</summary>
    public const int Rim = 6;
    // Twice the resting size: half of it is exact, and it still has enough pixels under the magnification.
    private const int Detail = 2;
    private readonly HwndSource _source;
    private readonly Art[] _art;
    private readonly int _cell;

    /// <param name="icon">Size of a picture in the Dock in layout units.</param>
    /// <param name="scale">Pixels for one layout unit.</param>
    public DockRestSheet(int count, int icon, double scale)
    {
        Icon = icon;
        Scale = scale;
        _cell = (int)Math.Round((icon + 2 * Rim) * scale) * Detail;
        _source = new HwndSource(new HwndSourceParameters("NexShell Dock pictures")
        {
            WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x08000080 | 0x20,
            Width = _cell * count, Height = _cell, PositionX = 0, PositionY = 0, UsesPerPixelTransparency = true
        });
        CaptionWindows.LetClicksThrough(_source.Handle);
        // Outside of every screen Windows would only offer a wrong part of it.
        NativeWindows.Cloak(_source.Handle);
        double dpi = _source.CompositionTarget.TransformToDevice.M11;
        var row = new System.Windows.Controls.Canvas();
        RenderOptions.SetBitmapScalingMode(row, BitmapScalingMode.HighQuality);
        _art = [.. Enumerable.Range(0, count).Select(i =>
        {
            var art = new Art { Width = _cell / dpi, Height = _cell / dpi, Units = icon + 2 * Rim };
            System.Windows.Controls.Canvas.SetLeft(art, i * _cell / dpi);
            row.Children.Add(art);
            return art;
        })];
        _source.RootVisual = row;
        CaptionWindows.Show(_source.Handle, true);
    }

    public nint Handle => _source.Handle;
    public int Icon { get; }
    public double Scale { get; }

    public PixelRect Part(int slot) => new(slot * _cell, 0, _cell, _cell);

    /// <param name="picture">Place of the picture inside the tile in layout units.</param>
    public void Set(int slot, Rect picture, ImageSource? icon)
    {
        var art = _art[slot];
        if (art.Picture == picture && ReferenceEquals(art.Icon, icon)) return;
        (art.Picture, art.Icon) = (picture, icon);
        art.InvalidateVisual();
    }

    public void Dispose() => _source.Dispose();

    private sealed class Art : FrameworkElement
    {
        private static readonly Pen Light = Line(Color.FromArgb(130, 255, 255, 255)), Dark = Line(Color.FromArgb(70, 0, 0, 0));
        public double Units { get; init; }
        public Rect Picture { get; set; }
        public ImageSource? Icon { get; set; }

        protected override void OnRender(DrawingContext context)
        {
            if (Picture.Width < 1 || Picture.Height < 1) return;
            context.PushTransform(new ScaleTransform(Width / Units, Height / Units));
            var place = Rect.Offset(Picture, Rim, Rim);
            // Dark outside and light inside keep the edge visible on bright and on dark pictures.
            context.DrawRoundedRectangle(null, Dark, Grow(place, .5), 4.5, 4.5);
            context.DrawRoundedRectangle(null, Light, Grow(place, -.5), 3.5, 3.5);
            if (Icon is not null)
            {
                double size = Math.Round((Units - 2 * Rim) * .45);
                context.DrawImage(Icon, new Rect(Math.Min(Units - size, place.Right - size + 4), Math.Min(Units - size, place.Bottom - size + 4), size, size));
            }
            context.Pop();
        }

        private static Rect Grow(Rect rect, double by) { rect.Inflate(by, by); return rect; }
        private static Pen Line(Color color)
        {
            var pen = new Pen(Theme.Brush(color), 1);
            pen.Freeze();
            return pen;
        }
    }
}
