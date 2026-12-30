using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal enum CaptionButton { Close, Minimize, Fill, Zoom }
internal readonly record struct CaptionLook(bool Dark, bool Active, double Scale, bool CanMaximize, bool Full)
{
    public Brush Surface => Dark ? CaptionColors.DarkSurface : CaptionColors.LightSurface;
    public Brush Text => Dark ? Active ? CaptionColors.DarkText : CaptionColors.DarkQuiet : Active ? CaptionColors.LightText : CaptionColors.LightQuiet;
}

internal static class CaptionColors
{
    public static readonly Brush DarkSurface = Solid("#FF202124"), LightSurface = Solid("#FFF3F3F4");
    public static readonly Brush DarkText = Solid("#FFF1F1F2"), LightText = Solid("#FF1C1C1E");
    public static readonly Brush DarkQuiet = Solid("#FFA2A3A8"), LightQuiet = Solid("#FF66676B");
    public static readonly Brush DarkIdle = Solid("#FF6B6C72"), LightIdle = Solid("#FF8B8C91");
    public static readonly Brush Red = Solid("#FFFF5F57"), Yellow = Solid("#FFFEBC2E"), Green = Solid("#FF28C840");
    public static readonly Brush RedDown = Solid("#FFC9453F"), YellowDown = Solid("#FFC99022"), GreenDown = Solid("#FF1D9A30");
    public static readonly Brush RedInk = Solid("#FF7A0F0B"), YellowInk = Solid("#FF7A4B00"), GreenInk = Solid("#FF0A5216");
    // A thin rim in a deeper tone of the same colour keeps the edge crisp on every background.
    public static readonly Pen RedRim = Rim("#FFD9453E"), YellowRim = Rim("#FFDB9A17"), GreenRim = Rim("#FF17A22D"), DarkRim = Rim("#FF5D5E64"), LightRim = Rim("#FF7D7E83");
    public static readonly Brush DarkLine = Solid("#33FFFFFF"), LightLine = Solid("#26000000");
    public static readonly Brush Highlight = Solid("#FF0A64E4");
    public static readonly Brush DarkHover = Solid("#24FFFFFF"), LightHover = Solid("#14000000");
    public static readonly Brush Catch = Solid("#01000000");
    public static readonly FontFamily Font = new(new Uri("pack://application:,,,/"), "/NexShell;component/Assets/Fonts/#Inter, Segoe UI Variable Text, Segoe UI");

    private static Pen Rim(string value)
    {
        var pen = new Pen(Solid(value), .75);
        pen.Freeze();
        return pen;
    }

    private static Brush Solid(string value)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
        brush.Freeze();
        return brush;
    }
}

/// <summary>One small passive window over a foreign title bar.</summary>
internal sealed class CaptionPiece : IDisposable
{
    private readonly HwndSource _source;
    private readonly FrameworkElement _content;
    private bool _shown;

    public CaptionPiece(FrameworkElement content, bool clicksThrough = false, bool topmost = false)
    {
        _content = content;
        _source = new HwndSource(new HwndSourceParameters("NexShell window buttons")
        {
            WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x08000080 | (topmost ? 8 : 0),
            Width = 1, Height = 1, PositionX = -32000, PositionY = -32000, UsesPerPixelTransparency = true
        });
        _source.AddHook((nint _, int message, nint _, nint _, ref bool handled) =>
        {
            if (message != 0x0021) return 0;
            handled = true;
            return 3; // MA_NOACTIVATE
        });
        content.UseLayoutRounding = content.SnapsToDevicePixels = true;
        _source.RootVisual = content;
        if (clicksThrough) CaptionWindows.LetClicksThrough(Handle);
    }

    public nint Handle => _source.Handle;
    public FrameworkElement Content => _content;
    public PixelRect Area { get; private set; }

    public void Shift(int dx, int dy)
    {
        if (!_shown || _source.IsDisposed || Area.Width == 0) return;
        Area = Area with { X = Area.X + dx, Y = Area.Y + dy };
        CaptionWindows.Move(Handle, Area, true);
    }

    public void Update(PixelRect area, CaptionLook look, Action<FrameworkElement> paint)
    {
        if (_source.IsDisposed || area.Width <= 0 || area.Height <= 0) return;
        if (Math.Abs(VisualTreeHelper.GetDpi(_content).DpiScaleX - look.Scale) > .001)
            VisualTreeHelper.SetRootDpi(_content, new DpiScale(look.Scale, look.Scale));
        paint(_content);
        if (area != Area || !_shown) CaptionWindows.Move(Handle, area, area.Width == Area.Width && area.Height == Area.Height);
        Area = area;
        if (_shown) return;
        _shown = true;
        CaptionWindows.Show(Handle, true);
    }

    /// <summary>Keeps the piece alive outside of every screen.</summary>
    public void Park()
    {
        if (_source.IsDisposed || Area.Width == 0) return;
        CaptionWindows.Move(Handle, Area with { X = -32000, Y = -32000 }, true);
        Area = default;
    }

    public void Dispose()
    {
        if (!_source.IsDisposed) _source.Dispose();
    }
}

/// <summary>Neutral bar with the centred title. Clicks go to the real title bar below.</summary>
internal sealed class CaptionBar : FrameworkElement
{
    private CaptionLook _look;
    private string _title = "";
    private bool _round;

    public void Set(CaptionLook look, string title, bool round)
    {
        if (_look == look && _title == title && _round == round) return;
        (_look, _title, _round) = (look, title, round);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext context)
    {
        context.DrawGeometry(_look.Surface, null, CaptionShapes.TopRounded(RenderSize, _round, _round));
        double room = RenderSize.Width - 2 * 150;
        if (room < 40 || _title.Length == 0) return;
        var text = new FormattedText(_title, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(CaptionColors.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 12.5, _look.Text, _look.Scale)
            { MaxTextWidth = room, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center };
        // Outlines are smooth in both directions, see SmoothText in Styles.xaml.
        context.DrawGeometry(_look.Text, null, text.BuildGeometry(new Point(150, Math.Round((RenderSize.Height - text.Height) / 2))));
    }
}

internal static class CaptionShapes
{
    private const double Radius = 7;

    public static Geometry TopRounded(Size size, bool left, bool right)
    {
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(new(0, size.Height), true, true);
            path.LineTo(new(0, left ? Radius : 0), false, false);
            if (left) path.ArcTo(new(Radius, 0), new(Radius, Radius), 0, false, SweepDirection.Clockwise, false, false);
            path.LineTo(new(right ? size.Width - Radius : size.Width, 0), false, false);
            if (right) path.ArcTo(new(size.Width, Radius), new(Radius, Radius), 0, false, SweepDirection.Clockwise, false, false);
            path.LineTo(new(size.Width, size.Height), false, false);
        }
        shape.Freeze();
        return shape;
    }
}

/// <summary>Covered area that still moves the window like the title bar it replaces.</summary>
internal abstract class CaptionSurface : FrameworkElement
{
    private Point? _press;
    private (int X, int Y)? _drag;
    public event Action<(int X, int Y)>? DragStarted;
    public event Action<(int X, int Y)>? DragMoved;
    public event Action? ZoomRequested;

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (e.Handled) return;
        if (e.ClickCount == 2) { _press = null; ZoomRequested?.Invoke(); }
        else { _press = e.GetPosition(this); CaptureMouse(); }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (e.LeftButton != MouseButtonState.Pressed || NativeWindows.PointerPosition is not { } point)
        {
            _press = null;
            if (e.LeftButton != MouseButtonState.Pressed && IsMouseCaptured) ReleaseMouseCapture();
            return;
        }
        if (_drag is not null) { DragMoved?.Invoke(point); return; }
        if (_press is not { } start || (e.GetPosition(this) - start).Length < 3) return;
        _drag = point;
        DragStarted?.Invoke(point);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        bool pressed = _press is not null;
        // A move can arrive between button and release and end the press first. Keeping the mouse would swallow the next click.
        if (IsMouseCaptured) ReleaseMouseCapture();
        e.Handled = pressed;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _press = null;
        _drag = null;
    }
}

/// <summary>Invisible, but it keeps the pointer away from the covered buttons.</summary>
internal sealed class CaptionStrip : CaptionSurface
{
    protected override void OnRender(DrawingContext context) => context.DrawRectangle(CaptionColors.Catch, null, new Rect(RenderSize));
}

internal sealed class CaptionDots : CaptionSurface
{
    public const double BarWidth = 84;
    private const double Dot = 14, Pitch = 23;
    private readonly bool _capsule;
    private readonly DispatcherTimer _hold;
    private CaptionLook _look;
    private bool _round, _held;
    private int _hover = -1, _down = -1;
    private bool _inside;

    public event Action<CaptionButton>? Pressed;
    public event Action? ArrangeRequested;

    public CaptionDots(bool capsule)
    {
        _capsule = capsule;
        _hold = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(550) };
        _hold.Tick += (_, _) =>
        {
            _hold.Stop();
            if (_hover != 2 || !_look.CanMaximize) return;
            _held = _down == 2;
            // Without the capture the menu feels the pointer, so press, drag to a row and let go works.
            if (_held) ReleaseMouseCapture();
            ArrangeRequested?.Invoke();
        };
        AutomationProperties.SetName(this, Ui.Text("Fensterknöpfe"));
    }

    private double _edge;

    /// <param name="edge">Covered on both sides, but not part of the capsule.</param>
    public void Set(CaptionLook look, bool round, double edge = 0)
    {
        if (_look == look && _round == round && _edge == edge) return;
        (_look, _round, _edge) = (look, round, edge);
        InvalidateVisual();
    }

    public double GreenCentre => Centre(2).X;

    private Point Centre(int index)
    {
        double first = _capsule ? RenderSize.Width / 2 - Pitch : 12 + Dot / 2;
        return new(first + index * Pitch, RenderSize.Height / 2);
    }

    private int At(Point point)
    {
        for (int i = 0; i < 3; i++)
        {
            var centre = Centre(i);
            // The whole height counts, so the pointer does not have to aim.
            if (Math.Abs(point.X - centre.X) <= Pitch / 2 && Math.Abs(point.Y - centre.Y) <= 13) return i;
        }
        return -1;
    }

    protected override void OnRender(DrawingContext context)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, Fade);
        if (RenderSize.Width < 20 || RenderSize.Height < 10) return;
        if (_capsule)
        {
            // Opaque and wide enough for all three original symbols below.
            double inset = _edge + Math.Clamp((RenderSize.Width - 2 * _edge) / 6 - 15, 3, 12), height = Math.Min(26, RenderSize.Height - 2);
            var area = new Rect(inset, Math.Round((RenderSize.Height - height) / 2), Math.Max(1, RenderSize.Width - 2 * inset), height);
            context.DrawRoundedRectangle(_look.Surface, null, area, height / 2, height / 2);
            // Keeps the corners between capsule and edge from reaching the covered buttons.
            context.DrawRectangle(CaptionColors.Catch, null, new Rect(RenderSize));
        }
        else context.DrawGeometry(_look.Surface, null, CaptionShapes.TopRounded(RenderSize, _round, false));

        for (int i = 0; i < 3; i++)
        {
            bool coloured = (_look.Active || _inside) && (i != 2 || _look.CanMaximize);
            Brush fill = !coloured ? _look.Dark ? CaptionColors.DarkIdle : CaptionColors.LightIdle
                : i switch
                {
                    0 => _down == 0 ? CaptionColors.RedDown : CaptionColors.Red,
                    1 => _down == 1 ? CaptionColors.YellowDown : CaptionColors.Yellow,
                    _ => _down == 2 ? CaptionColors.GreenDown : CaptionColors.Green
                };
            var centre = Centre(i);
            var rim = !coloured ? _look.Dark ? CaptionColors.DarkRim : CaptionColors.LightRim
                : i switch { 0 => CaptionColors.RedRim, 1 => CaptionColors.YellowRim, _ => CaptionColors.GreenRim };
            context.DrawEllipse(fill, rim, centre, Dot / 2 - .375, Dot / 2 - .375);
            if (Symbols <= 0 || !coloured) continue;
            context.PushOpacity(Symbols);
            Symbol(context, i, centre);
            context.Pop();
        }
    }

    private void Symbol(DrawingContext context, int index, Point c)
    {
        var ink = index switch { 0 => CaptionColors.RedInk, 1 => CaptionColors.YellowInk, _ => CaptionColors.GreenInk };
        var pen = new Pen(ink, 1.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        const double r = 2.7;
        if (index == 0)
        {
            context.DrawLine(pen, new(c.X - r, c.Y - r), new(c.X + r, c.Y + r));
            context.DrawLine(pen, new(c.X + r, c.Y - r), new(c.X - r, c.Y + r));
        }
        else if (index == 1) context.DrawLine(pen, new(c.X - 3.3, c.Y), new(c.X + 3.3, c.Y));
        else if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0)
        {
            context.DrawLine(pen, new(c.X - 3.3, c.Y), new(c.X + 3.3, c.Y));
            context.DrawLine(pen, new(c.X, c.Y - 3.3), new(c.X, c.Y + 3.3));
        }
        else
        {
            // Two filled corners with a diagonal gap. They point out to grow and in to shrink.
            foreach (int side in new[] { -1, 1 })
            {
                double tip = side * (_look.Full ? .7 : 3.2), far = side * (_look.Full ? 4.6 : -2);
                var corner = new StreamGeometry();
                using (var path = corner.Open())
                {
                    path.BeginFigure(new(c.X + tip, c.Y + tip), true, true);
                    path.LineTo(new(c.X + far, c.Y + tip), false, false);
                    path.LineTo(new(c.X + tip, c.Y + far), false, false);
                }
                context.DrawGeometry(ink, null, corner);
            }
        }
    }

    /// <summary>Paints the state under the pointer for the visual check.</summary>
    internal void ShowSymbols() { _inside = true; Fade(); InvalidateVisual(); }

    private static readonly DependencyProperty SymbolsProperty = DependencyProperty.Register(nameof(Symbols), typeof(double), typeof(CaptionDots),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    private double Symbols => (double)GetValue(SymbolsProperty);
    private bool _symbols;

    // The symbols come softly and leave a little slower.
    private void Fade()
    {
        if (_symbols == _inside) return;
        _symbols = _inside;
        double to = _inside ? 1 : 0;
        if (SystemParameters.ClientAreaAnimation)
            BeginAnimation(SymbolsProperty, new System.Windows.Media.Animation.DoubleAnimation(to, TimeSpan.FromMilliseconds(_inside ? 110 : 170)));
        else { BeginAnimation(SymbolsProperty, null); SetValue(SymbolsProperty, to); }
    }

    private void Hover(int index)
    {
        if (_hover == index) return;
        _hover = index;
        _hold.Stop();
        if (index == 2) _hold.Start();
        ToolTip = null;
        InvalidateVisual();
    }

    protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); _inside = At(e.GetPosition(this)) >= 0; InvalidateVisual(); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int index = At(e.GetPosition(this));
        bool inside = index >= 0 || _down >= 0;
        if (inside != _inside) { _inside = inside; InvalidateVisual(); }
        Hover(index);
        if (_down < 0) base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_down >= 0) return;
        _inside = false;
        Hover(-1);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        int index = At(e.GetPosition(this));
        if (index < 0) { base.OnMouseLeftButtonDown(e); return; }
        e.Handled = true;
        _down = index;
        _held = false;
        CaptureMouse();
        if (index == 2) { _hold.Stop(); _hold.Start(); }
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (_down < 0) { base.OnMouseLeftButtonUp(e); return; }
        int pressed = _down;
        bool hit = At(e.GetPosition(this)) == pressed, held = _held;
        _hold.Stop();
        ReleaseMouseCapture();
        e.Handled = true;
        if (!hit || held || pressed == 2 && !_look.CanMaximize) return;
        Pressed?.Invoke(pressed switch
        {
            0 => CaptionButton.Close,
            1 => CaptionButton.Minimize,
            _ => (Keyboard.Modifiers & ModifierKeys.Alt) != 0 ? CaptionButton.Zoom : CaptionButton.Fill
        });
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _down = -1;
        _inside = IsMouseOver && At(Mouse.GetPosition(this)) >= 0;
        InvalidateVisual();
    }
}

/// <summary>Arrangements below the green button. It closes when the pointer leaves or clicks elsewhere.</summary>
internal sealed class ArrangeMenu : IDisposable
{
    private readonly CaptionPiece _piece;
    private readonly DispatcherTimer _watch = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(60) };
    private readonly bool _dark;
    private int _away;
    private const double Tip = 8;

    public nint Target { get; }
    internal PixelRect Area => _piece.Area;

    public ArrangeMenu(nint target, bool dark, CaptionPlace place, CaptionPiece anchor, bool full, Action<WindowSpot> arrange, Action fill, Action screen, Action close)
    {
        Target = target;
        _dark = dark;
        const double width = 212;
        var rows = new StackPanel { Margin = new Thickness(8) };
        rows.Children.Add(Tiles(arrange, WindowSpot.Left, WindowSpot.Right, WindowSpot.Top, WindowSpot.Bottom));
        rows.Children.Add(Tiles(arrange, WindowSpot.TopLeft, WindowSpot.TopRight, WindowSpot.BottomLeft, WindowSpot.BottomRight));
        rows.Children.Add(new Border { Height = 1, Margin = new Thickness(6, 6, 6, 6), Background = dark ? CaptionColors.DarkLine : CaptionColors.LightLine });
        rows.Children.Add(Row(Ui.Text(place.Maximized ? "Vorherige Größe" : "Bis zum Dock füllen"), fill));
        rows.Children.Add(Row(Ui.Text(full ? "Vollbild beenden" : "Vollbild"), screen));
        var body = new Border
        {
            Child = rows, Width = width, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1),
            Background = dark ? CaptionColors.DarkSurface : CaptionColors.LightSurface,
            BorderBrush = dark ? CaptionColors.DarkLine : CaptionColors.LightLine
        };
        var root = new Grid { Children = { body } };
        body.Margin = new Thickness(0, Tip, 0, 0);
        var tip = new Path { Fill = body.Background, Stroke = body.BorderBrush, StrokeThickness = 1, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top, Data = Geometry.Parse("M0,8.5 L8,.7 16,8.5") };
        root.Children.Add(tip);
        root.Measure(new Size(width, 400));
        int w = (int)Math.Ceiling(width * place.Scale), h = (int)Math.Ceiling(root.DesiredSize.Height * place.Scale);
        double green = anchor.Area.X + ((CaptionDots)anchor.Content).GreenCentre * place.Scale;
        int x = Math.Clamp((int)(green - 34 * place.Scale), place.Display.X + 4, Math.Max(place.Display.X + 4, place.Display.X + place.Display.Width - w - 4));
        int y = anchor.Area.Y + anchor.Area.Height / 2 + (int)(9 * place.Scale);
        tip.Margin = new Thickness(Math.Clamp((green - x) / place.Scale - 8, 12, width - 28), 0, 0, 0);
        _piece = new CaptionPiece(root, topmost: true);
        _piece.Update(new(x, y, w, h), new(dark, true, place.Scale, true, full), _ => { });
        bool down = NativeWindows.PointerButtonDown;
        _watch.Tick += (_, _) =>
        {
            if (NativeWindows.PointerPosition is not { } point) return;
            bool on = Within(_piece.Area, point, 8) || Within(anchor.Area, point, 4);
            bool pressed = NativeWindows.PointerButtonDown, clicked = pressed && !down;
            down = pressed;
            _away = on ? 0 : _away + 1;
            if (_away > 6 || !on && clicked || NativeWindows.EscapeDown) close();
        };
        _watch.Start();
    }

    private static bool Within(PixelRect area, (int X, int Y) point, int margin) =>
        point.X >= area.X - margin && point.X < area.X + area.Width + margin && point.Y >= area.Y - margin && point.Y < area.Y + area.Height + margin;

    private UIElement Tiles(Action<WindowSpot> arrange, params WindowSpot[] spots)
    {
        var strip = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 };
        foreach (var spot in spots)
        {
            var part = CaptionModel.Arrange(new(0, 0, 24, 16), spot);
            var scene = new Canvas { Width = 28, Height = 20 };
            Brush ink = _dark ? CaptionColors.DarkText : CaptionColors.LightText;
            var outline = new Rectangle { Width = 28, Height = 20, RadiusX = 4, RadiusY = 4, Stroke = ink, StrokeThickness = 1, Opacity = .55 };
            var filled = new Rectangle { Width = part.Width - 1, Height = part.Height - 1, RadiusX = 2, RadiusY = 2, Fill = ink };
            Canvas.SetLeft(filled, part.X + 2.5);
            Canvas.SetTop(filled, part.Y + 2.5);
            scene.Children.Add(outline);
            scene.Children.Add(filled);
            strip.Children.Add(Item(scene, SpotName(spot), () => arrange(spot), new Thickness(9, 8, 9, 8)));
        }
        return strip;
    }

    private UIElement Row(string text, Action run) => Item(new SoftText
    {
        Text = text, FontFamily = CaptionColors.Font, FontSize = 13, FontWeight = FontWeights.Normal, CacheMode = new BitmapCache(2), Foreground = _dark ? CaptionColors.DarkText : CaptionColors.LightText
    }, text, run, new Thickness(8, 6, 8, 7));

    private Border Item(UIElement content, string name, Action run, Thickness padding)
    {
        var item = new Border { Child = content, Padding = padding, CornerRadius = new CornerRadius(7), Background = Brushes.Transparent };
        AutomationProperties.SetName(item, name);
        item.MouseEnter += (_, _) => Light(item, CaptionColors.Highlight, Brushes.White);
        item.MouseLeave += (_, _) => Light(item, Brushes.Transparent, _dark ? CaptionColors.DarkText : CaptionColors.LightText);
        // Release counts too: press green, drag to an arrangement and let go.
        item.MouseLeftButtonUp += (_, e) => { e.Handled = true; run(); };
        return item;
    }

    /// <summary>The item under the pointer turns blue, its text or picture white.</summary>
    private static void Light(Border item, Brush background, Brush ink)
    {
        item.Background = background;
        if (item.Child is TextBlock text) text.Foreground = ink;
        if (item.Child is not Canvas scene) return;
        foreach (var shape in scene.Children.OfType<Rectangle>())
            if (shape.Stroke is null) shape.Fill = ink;
            else shape.Stroke = ink;
    }

    private static string SpotName(WindowSpot spot) => Ui.Text(spot switch
    {
        WindowSpot.Left => "Linke Hälfte", WindowSpot.Right => "Rechte Hälfte", WindowSpot.Top => "Obere Hälfte", WindowSpot.Bottom => "Untere Hälfte",
        WindowSpot.TopLeft => "Viertel oben links", WindowSpot.TopRight => "Viertel oben rechts",
        WindowSpot.BottomLeft => "Viertel unten links", _ => "Viertel unten rechts"
    });

    public void Dispose() { _watch.Stop(); _piece.Dispose(); }
}
