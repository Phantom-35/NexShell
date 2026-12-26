using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal enum StatusSymbol { None, Chevron, Stick, Wireless, Wired, Offline, Sound, Muted, Battery, Charging, Controls, Play, Pause }

/// <summary>
/// One status symbol, drawn by NexShell itself. Straight edges lie on whole screen pixels at every scale. Glyphs of a symbol font
/// have their thin lines between two pixels, which turned them grey and frayed.
/// </summary>
internal sealed class StatusGlyph : FrameworkElement
{
    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(typeof(StatusGlyph),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));
    private static readonly Brush Low = Theme.Brush(Color.FromRgb(255, 69, 58)), Power = Theme.Brush(Color.FromRgb(48, 209, 88));
    private StatusSymbol _symbol;
    private int _level;
    private double _size = 16, _scale = 1;

    public StatusGlyph()
    {
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        IsHitTestVisible = false;
        SetResourceReference(ForegroundProperty, "Text");
        LayoutUpdated += (_, _) => Snap();
    }

    // Text beside it has any width, so the layout may put the symbol between two pixels.
    private void Snap()
    {
        if (!IsVisible || PresentationSource.FromVisual(this) is not { CompositionTarget: { } target, RootVisual: { } root } || !root.IsAncestorOf(this)) return;
        var now = RenderTransform as TranslateTransform;
        var place = target.TransformToDevice.Transform(TransformToAncestor(root).Transform(new Point(-(now?.X ?? 0), -(now?.Y ?? 0))));
        double x = (Math.Round(place.X) - place.X) / _scale, y = (Math.Round(place.Y) - place.Y) / _scale;
        if (Math.Abs(x - (now?.X ?? 0)) > .01 || Math.Abs(y - (now?.Y ?? 0)) > .01) RenderTransform = new TranslateTransform(x, y);
    }

    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public StatusSymbol Symbol => _symbol;
    public double Size => _size;
    public double PixelScale => _scale;

    /// <summary>The level is a percentage for the battery and a number of waves for sound.</summary>
    public void Show(StatusSymbol symbol, int level = 0)
    {
        if (_symbol == symbol && _level == level) return;
        (_symbol, _level) = (symbol, level);
        InvalidateMeasure();
        InvalidateVisual();
    }

    /// <summary>The height of the drawing area and the number of screen pixels for each unit.</summary>
    public void Fit(double size, double scale)
    {
        if (_size == size && _scale == scale) return;
        (_size, _scale) = (size, scale);
        InvalidateMeasure();
        InvalidateVisual();
    }

    // Everything below counts in screen pixels. One unit is a sixteenth of the height.
    private double Unit => _size * _scale / 16;
    private double Whole(double units) => Math.Max(1, Math.Round(units * Unit));

    private (double Width, double Height) Extent()
    {
        double height = Math.Round(16 * Unit);
        return (_symbol switch
        {
            StatusSymbol.None => 0,
            StatusSymbol.Battery or StatusSymbol.Charging => Whole(22) + Whole(1) + Whole(1.5),
            StatusSymbol.Wireless or StatusSymbol.Offline => Whole(16),
            StatusSymbol.Sound or StatusSymbol.Muted => Whole(18),
            StatusSymbol.Chevron => Whole(12),
            StatusSymbol.Stick => Whole(8),
            _ => Whole(14)
        }, height);
    }

    protected override Size MeasureOverride(Size available)
    {
        var (width, height) = Extent();
        return new(width / _scale, height / _scale);
    }

    protected override void OnRender(DrawingContext drawing)
    {
        if (_symbol == StatusSymbol.None) return;
        var (width, height) = Extent();
        drawing.PushTransform(new ScaleTransform(1 / _scale, 1 / _scale));
        switch (_symbol)
        {
            case StatusSymbol.Battery or StatusSymbol.Charging: Battery(drawing, height); break;
            case StatusSymbol.Wireless: Fan(drawing, width, height, 1); break;
            case StatusSymbol.Offline:
                Fan(drawing, width, height, .38);
                Mark(drawing, width, height);
                break;
            case StatusSymbol.Wired: Socket(drawing, width, height); break;
            case StatusSymbol.Sound or StatusSymbol.Muted: Speaker(drawing, height); break;
            case StatusSymbol.Stick: Stick(drawing, width, height); break;
            case StatusSymbol.Chevron:
                Line(drawing, 1.6, (width / 2 - 4 * Unit, height / 2 + 2 * Unit), (width / 2, height / 2 - 2 * Unit), (width / 2 + 4 * Unit, height / 2 + 2 * Unit));
                break;
            case StatusSymbol.Controls: Sliders(drawing, width, height); break;
            case StatusSymbol.Play:
                double left = Math.Round(3.4 * Unit), reach = 5.6 * Unit;
                var pen = new Pen(Foreground, 1.6 * Unit) { LineJoin = PenLineJoin.Round };
                drawing.DrawGeometry(Foreground, pen, Shape((left, height / 2 - reach + Unit), (left + 1.7 * reach, height / 2), (left, height / 2 + reach - Unit)));
                break;
            case StatusSymbol.Pause:
                double bar = Whole(3), gap = Whole(3), tall = Even(12, height), start = Math.Floor((width - 2 * bar - gap) / 2);
                foreach (double x in new[] { start, start + bar + gap }) Block(drawing, Foreground, x, (height - tall) / 2, bar, tall, .9 * Unit);
                break;
        }
        drawing.Pop();
    }

    // A height with the same parity as the area, so its centre does not fall between two pixels.
    private double Even(double units, double area)
    {
        double value = Whole(units);
        return (area - value) % 2 == 0 ? value : value - 1;
    }

    private static void Block(DrawingContext drawing, Brush brush, double x, double y, double width, double height, double radius) =>
        drawing.DrawRoundedRectangle(brush, null, new Rect(x, y, Math.Max(0, width), Math.Max(0, height)), radius, radius);

    // The frame lies completely inside its rectangle.
    private static void Frame(DrawingContext drawing, Brush brush, double x, double y, double width, double height, double radius, double line) =>
        drawing.DrawRoundedRectangle(null, new Pen(brush, line), new Rect(x + line / 2, y + line / 2, width - line, height - line), radius - line / 2, radius - line / 2);

    private void Line(DrawingContext drawing, double thickness, params (double X, double Y)[] points)
    {
        var pen = new Pen(Foreground, Math.Max(1, thickness * Unit)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        drawing.DrawGeometry(null, pen, Shape(false, points));
    }

    private static StreamGeometry Shape(params (double X, double Y)[] points) => Shape(true, points);
    private static StreamGeometry Shape(bool closed, (double X, double Y)[] points)
    {
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            path.BeginFigure(new Point(points[0].X, points[0].Y), closed, closed);
            path.PolyLineTo(points.Skip(1).Select(point => new Point(point.X, point.Y)).ToArray(), true, true);
        }
        geometry.Freeze();
        return geometry;
    }

    private void Battery(DrawingContext drawing, double height)
    {
        double line = Whole(1), body = Whole(22), tall = Even(11, height), top = (height - tall) / 2, inset = line + Whole(1);
        drawing.PushOpacity(.45);
        Frame(drawing, Foreground, 0, top, body, tall, 3.4 * Unit, line);
        double cap = Even(4, height), side = Whole(1.5);
        Block(drawing, Foreground, body + Whole(1), (height - cap) / 2, side, cap, side / 2);
        drawing.Pop();
        double room = body - 2 * inset, filled = Math.Max(Whole(2), Math.Round(room * Math.Clamp(_level, 0, 100) / 100));
        bool charging = _symbol == StatusSymbol.Charging;
        Block(drawing, charging ? Power : _level <= 20 ? Low : Foreground, inset, top + inset, filled, tall - 2 * inset, 1.7 * Unit);
        if (!charging) return;
        double x = body / 2, y = height / 2;
        var bolt = Shape((x + 1.2 * Unit, y - 4.6 * Unit), (x - 3.2 * Unit, y + .7 * Unit), (x - .3 * Unit, y + .7 * Unit),
            (x - 1.2 * Unit, y + 4.6 * Unit), (x + 3.2 * Unit, y - .7 * Unit), (x + .3 * Unit, y - .7 * Unit));
        drawing.DrawGeometry(Foreground, new Pen(Foreground, .5 * Unit) { LineJoin = PenLineJoin.Round }, bolt);
    }

    // Three solid rings of a quarter circle. Wide bands stay clear where three hairlines would blur into each other.
    private void Fan(DrawingContext drawing, double width, double height, double opacity)
    {
        var foot = new Point(width / 2, Math.Round(13.6 * Unit));
        drawing.PushOpacity(opacity);
        foreach (var (inner, outer) in new[] { (0d, 3.3), (5.1, 7.3), (9.1, 11.3) }) drawing.DrawGeometry(Foreground, null, Ring(foot, inner * Unit, outer * Unit, -135, 90));
        drawing.Pop();
    }

    private static StreamGeometry Ring(Point centre, double inner, double outer, double start, double sweep)
    {
        Point At(double radius, double angle) => new(centre.X + radius * Math.Cos(angle * Math.PI / 180), centre.Y + radius * Math.Sin(angle * Math.PI / 180));
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            path.BeginFigure(At(outer, start), true, true);
            path.ArcTo(At(outer, start + sweep), new Size(outer, outer), 0, false, SweepDirection.Clockwise, true, true);
            path.LineTo(At(inner, start + sweep), true, true);
            if (inner > 0) path.ArcTo(At(inner, start), new Size(inner, inner), 0, false, SweepDirection.Counterclockwise, true, true);
        }
        geometry.Freeze();
        return geometry;
    }

    private void Mark(DrawingContext drawing, double width, double height)
    {
        double thick = Whole(2), x = width - thick, foot = Math.Round(14 * Unit), dot = Whole(2);
        Block(drawing, Foreground, x, foot - dot - Whole(1.5) - Whole(5), thick, Whole(5), thick / 2);
        Block(drawing, Foreground, x, foot - dot, thick, dot, thick / 2);
    }

    // A network socket: frame, contacts above and the notch for the plug below.
    private void Socket(DrawingContext drawing, double width, double height)
    {
        double line = Whole(1.3), tall = Even(13, height), top = (height - tall) / 2;
        Frame(drawing, Foreground, 0, top, width, tall, 3 * Unit, line);
        double pin = Whole(1.2), gap = Whole(1.6), all = 3 * pin + 2 * gap;
        if ((width - all) % 2 != 0) { gap += .5; all += 1; }
        double x = (width - all) / 2;
        for (int i = 0; i < 3; i++) Block(drawing, Foreground, Math.Round(x + i * (pin + gap)), top + line, pin, Whole(3.4), 0);
        double notch = width - 2 * Whole(3.4);
        Block(drawing, Foreground, (width - notch) / 2, top + tall - line - Whole(2.6), notch, Whole(2.6), .8 * Unit);
    }

    private void Speaker(DrawingContext drawing, double height)
    {
        double y = height / 2, box = Math.Round(5 * Unit) / 2 + .5;
        var body = Shape((1 * Unit, y - box), (3.2 * Unit, y - box), (7 * Unit, y - 5 * Unit), (7 * Unit, y + 5 * Unit), (3.2 * Unit, y + box), (1 * Unit, y + box));
        drawing.DrawGeometry(Foreground, new Pen(Foreground, 1.2 * Unit) { LineJoin = PenLineJoin.Round }, body);
        if (_symbol == StatusSymbol.Muted)
        {
            double x = 12.8 * Unit, reach = 2.5 * Unit;
            Line(drawing, 1.6, (x - reach, y - reach), (x + reach, y + reach));
            Line(drawing, 1.6, (x - reach, y + reach), (x + reach, y - reach));
            return;
        }
        var centre = new Point(6.2 * Unit, y);
        double[] waves = [4, 7.1, 10.2];
        for (int i = 0; i < waves.Length; i++)
        {
            drawing.PushOpacity(i < _level ? 1 : .3);
            double radius = waves[i] * Unit, angle = 40 * Math.PI / 180, across = radius * Math.Cos(angle), up = radius * Math.Sin(angle);
            var arc = new StreamGeometry();
            using (var path = arc.Open())
            {
                path.BeginFigure(new Point(centre.X + across, y - up), false, false);
                path.ArcTo(new Point(centre.X + across, y + up), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
            }
            arc.Freeze();
            drawing.DrawGeometry(null, new Pen(Foreground, Math.Max(1, 1.5 * Unit)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, arc);
            drawing.Pop();
        }
    }

    private void Stick(DrawingContext drawing, double width, double height)
    {
        double line = Whole(1.3), plug = width - 2 * Whole(1.4), top = Math.Round(1 * Unit), neck = Whole(4.4), foot = Math.Round(15 * Unit);
        Frame(drawing, Foreground, (width - plug) / 2, top, plug, neck + line, 1.2 * Unit, line);
        Block(drawing, Foreground, 0, top + neck, width, foot - top - neck, 2.2 * Unit);
    }

    // Two sliders: the quick settings without a value of their own.
    private void Sliders(DrawingContext drawing, double width, double height)
    {
        double line = Whole(1.3), tall = Even(5, height), knob = tall - 2 * line;
        double[] tops = [height / 2 - tall - Whole(1), height / 2 + Whole(1)];
        for (int i = 0; i < 2; i++)
        {
            Frame(drawing, Foreground, 0, Math.Round(tops[i]), width, tall, tall / 2, line);
            Block(drawing, Foreground, i == 0 ? width - line - 2 * knob : line, Math.Round(tops[i]) + line, 2 * knob, knob, knob / 2);
        }
    }
}

/// <summary>Network, sound and battery. Shared by the capsule beside the Dock and the menu bar.</summary>
internal static class StatusSymbols
{
    public static StatusGlyph Create(StatusSymbol symbol = StatusSymbol.None)
    {
        var glyph = new StatusGlyph();
        glyph.Show(symbol);
        return glyph;
    }

    // Shows only what Windows reported. An unknown value has no symbol.
    public static string Paint(StackPanel host, SystemStatus? status, double size, double scale)
    {
        var symbols = new List<(StatusSymbol Symbol, int Level)>();
        var words = new List<string> { Ui.Text("Schnellsteuerung") };
        switch (status?.Network)
        {
            case NetworkKind.Wireless: symbols.Add((StatusSymbol.Wireless, 0)); words.Add(Ui.Text("WLAN")); break;
            case NetworkKind.Wired: symbols.Add((StatusSymbol.Wired, 0)); words.Add(Ui.Text("Netzwerkkabel")); break;
            case NetworkKind.Offline: symbols.Add((StatusSymbol.Offline, 0)); words.Add(Ui.Text("Kein Internet")); break;
        }
        if (status?.Volume is { } volume)
        {
            symbols.Add(volume.Muted ? (StatusSymbol.Muted, 0) : (StatusSymbol.Sound, volume.Percent == 0 ? 0 : Math.Min(3, 1 + volume.Percent / 34)));
            words.Add(volume.Muted ? Ui.Text("Stumm") : Ui.Format("Lautstärke {0} %", volume.Percent));
        }
        if (status?.Battery is { } battery)
        {
            symbols.Add((battery.Charging ? StatusSymbol.Charging : StatusSymbol.Battery, battery.Percent ?? 100));
            if (battery.Percent is int level) words.Add(Ui.Format("Akku {0} %", level));
        }
        if (symbols.Count == 0) symbols.Add((StatusSymbol.Controls, 0));
        while (host.Children.Count > symbols.Count) host.Children.RemoveAt(symbols.Count);
        for (int index = 0; index < symbols.Count; index++)
        {
            if (index == host.Children.Count) host.Children.Add(Create());
            var glyph = (StatusGlyph)host.Children[index];
            glyph.Show(symbols[index].Symbol, symbols[index].Level);
            glyph.Fit(size, scale);
            glyph.Margin = new Thickness(index == 0 ? 0 : Math.Round(11 * scale) / scale, 0, 0, 0);
        }
        return string.Join(" · ", words);
    }
}
