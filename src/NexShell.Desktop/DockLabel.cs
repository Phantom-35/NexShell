using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using NexShell.Core;

namespace NexShell.Desktop;

/// <summary>
/// The name above a tile: a calm capsule of fixed height whose small tip points at the picture. Its glass lies in
/// <see cref="DockWindow"/>. Without glass it is solid, because a name has to be legible on every wallpaper.
/// </summary>
public sealed class DockLabel : FrameworkElement
{
    internal const double Body = 28, Tip = 6;
    internal const double Radius = 10;
    private const double TipHalf = 7.5, Side = 13, CapitalHeight = .727;
    private readonly SoftText _text = new() { FontSize = 13, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly DispatcherTimer _leave = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(70) };
    private double _tip, _motion;
    private bool _dark = true, _leaving, _glass;

    /// <summary>The name comes (true) or goes, over so many milliseconds. The glass below it does the same.</summary>
    internal event Action<bool, double>? Faded;

    /// <summary>Frosted glass lies below, so only a tint is painted.</summary>
    internal bool Glass { set { if (_glass != value) { _glass = value; InvalidateVisual(); } } }

    public DockLabel()
    {
        IsHitTestVisible = false;
        Visibility = Visibility.Hidden;
        AddVisualChild(_text);
        AddLogicalChild(_text);
        _leave.Tick += (_, _) =>
        {
            _leave.Stop();
            _leaving = true;
            var fade = Motion.Curve(Opacity, 0, _motion);
            fade.Completed += (_, _) => { if (_leaving) Vanish(); };
            BeginAnimation(OpacityProperty, fade);
            Faded?.Invoke(false, _motion);
        };
    }

    internal string Text => _text.Text;

    // Without this the text never learns the typeface of the window and falls back to the one of Windows.
    protected override System.Collections.IEnumerator LogicalChildren { get { yield return _text; } }
    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => _text;

    protected override Size MeasureOverride(Size available)
    {
        double most = Math.Min(MaxWidth, 340) - 2 * Side;
        _text.Measure(new Size(most, double.PositiveInfinity));
        // Even widths keep the tip in the middle on a whole pixel.
        return new(Math.Max(2 * (Radius + TipHalf) + 8, Math.Ceiling((_text.DesiredSize.Width + 2 * Side) / 2) * 2), Body + Tip);
    }

    protected override Size ArrangeOverride(Size size)
    {
        // Letters look centred when their capitals are, not the line with its room for accents.
        double top = (Body + _text.FontSize * CapitalHeight) / 2 - _text.BaselineOffset;
        double pixel = VisualTreeHelper.GetDpi(this).DpiScaleX;
        _text.Arrange(new Rect((size.Width - _text.DesiredSize.Width) / 2, Math.Round(top * pixel) / pixel, _text.DesiredSize.Width, _text.DesiredSize.Height));
        return size;
    }

    /// <summary>Appears softly the first time. From tile to tile it changes at once.</summary>
    internal void Show(string text, double milliseconds)
    {
        _leave.Stop();
        _motion = milliseconds;
        bool standing = Visibility == Visibility.Visible, fading = _leaving;
        _leaving = false;
        if (_text.Text != text) _text.Text = text;
        bool dark = Theme.Readable(((SolidColorBrush)FindResource("Overlay")).Color) == Colors.White;
        if (dark != _dark || !standing)
        {
            _dark = dark;
            _text.Foreground = SystemParameters.HighContrast ? SystemColors.WindowTextBrush : dark ? Brushes.White : Theme.Brush(Color.FromRgb(29, 29, 31));
            InvalidateVisual();
        }
        Visibility = Visibility.Visible;
        BeginAnimation(OpacityProperty, standing || milliseconds <= 0 ? null : Motion.Curve(0, 1, milliseconds));
        if (!standing || fading) Faded?.Invoke(true, standing ? 0 : milliseconds);
    }

    /// <summary>Waits a moment before it fades, because the pointer often only crosses the gap between two tiles.</summary>
    internal void Leave(bool now)
    {
        if (now || _motion <= 0) Vanish();
        else if (Visibility == Visibility.Visible && !_leaving) _leave.Start();
    }

    private void Vanish()
    {
        _leave.Stop();
        _leaving = false;
        BeginAnimation(OpacityProperty, null);
        Visibility = Visibility.Hidden;
        Faded?.Invoke(false, 0);
    }

    /// <param name="tip">Where the tip points, counted from the left side of the capsule.</param>
    internal void Point(double tip)
    {
        if (Math.Abs(_tip - tip) < .01) return;
        _tip = tip;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext context)
    {
        double width = RenderSize.Width;
        if (width < 2 * (Radius + TipHalf)) return;
        var shape = Outline(width, Math.Clamp(_tip, Radius + TipHalf, width - Radius - TipHalf));
        if (SystemParameters.HighContrast)
        {
            context.DrawGeometry(SystemColors.WindowBrush, new Pen(SystemColors.WindowTextBrush, 1), shape);
            return;
        }
        context.PushTransform(new TranslateTransform(0, 1));
        // Below glass the shadow must stay outside, or it would darken the picture the glass shows.
        var outside = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(-10, -10, width + 20, Body + Tip + 20)), shape);
        context.PushClip(outside);
        foreach (double wide in new[] { 9d, 6, 3 })
            context.DrawGeometry(null, new Pen(Theme.Brush(Color.FromArgb(_dark ? (byte)20 : (byte)11, 0, 0, 0)), wide) { LineJoin = PenLineJoin.Round }, shape);
        context.Pop();
        context.DrawGeometry(null, new Pen(Theme.Brush(_dark ? Color.FromArgb(66, 255, 255, 255) : Color.FromArgb(38, 0, 0, 0)), 2) { LineJoin = PenLineJoin.Round }, shape);
        context.Pop();
        context.DrawGeometry(Theme.Brush(_dark ? Color.FromArgb(_glass ? (byte)84 : (byte)255, 46, 48, 54) : Color.FromArgb(_glass ? (byte)84 : (byte)255, 250, 250, 252)), null, shape);
        if (!_glass) return;
        // The tip is too small for glass of its own and takes over the brightness of the capsule.
        context.PushClip(new RectangleGeometry(new Rect(0, Body, width, Tip + 1)));
        context.DrawGeometry(Theme.Brush(_dark ? Color.FromArgb(120, 46, 48, 54) : Color.FromArgb(150, 250, 250, 252)), null, shape);
        context.Pop();
    }

    // The sides of the tip run into the capsule in a curve, and its end is round.
    private static StreamGeometry Outline(double width, double tip)
    {
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            var corner = new Size(Radius, Radius);
            path.BeginFigure(new(Radius, 0), true, true);
            path.LineTo(new(width - Radius, 0), true, true);
            path.ArcTo(new(width, Radius), corner, 0, false, SweepDirection.Clockwise, true, true);
            path.LineTo(new(width, Body - Radius), true, true);
            path.ArcTo(new(width - Radius, Body), corner, 0, false, SweepDirection.Clockwise, true, true);
            path.LineTo(new(tip + TipHalf, Body), true, true);
            path.BezierTo(new(tip + 4, Body), new(tip + 2.6, Body + Tip), new(tip, Body + Tip), true, true);
            path.BezierTo(new(tip - 2.6, Body + Tip), new(tip - 4, Body), new(tip - TipHalf, Body), true, true);
            path.LineTo(new(Radius, Body), true, true);
            path.ArcTo(new(0, Body - Radius), corner, 0, false, SweepDirection.Clockwise, true, true);
            path.LineTo(new(0, Radius), true, true);
            path.ArcTo(new(Radius, 0), corner, 0, false, SweepDirection.Clockwise, true, true);
        }
        shape.Freeze();
        return shape;
    }
}
