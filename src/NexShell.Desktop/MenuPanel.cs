using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>The glass sheet below the menu bar. One menu, the devices or the quick settings at a time.</summary>
internal sealed class MenuPanel : OverlayWindow
{
    private const int Below = 6;
    private const int Reach = 16;
    private const int Overlap = 4;
    private readonly Border _surface = new(), _shade = Shade();
    private readonly OverlayChrome _chrome = new();
    // One level of submenu beside the row it belongs to, in the same window.
    private readonly Border _side = new() { Visibility = Visibility.Collapsed }, _sideShade = Shade();
    private readonly OverlayChrome _sideChrome = new();
    private readonly System.Windows.Threading.DispatcherTimer _hover = new();
    private Button? _parent, _next;
    private Action<MenuList>? _fill;
    private AppSettings _settings = new();
    private DockUtilities? _utilities;
    private (Display Display, int Left, bool Right)? _place;

    /// <summary>The bar handles its own clicks: the same entry closes, another one switches.</summary>
    internal Func<bool>? PointerOnBar { get; set; }
    internal event Action? Dismissed;

    public MenuPanel()
    {
        Title = "NexShell Menu";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = ShowInTaskbar = false;
        AllowsTransparency = Topmost = UseLayoutRounding = true;
        Background = Brushes.Transparent;
        FontWeight = FontWeights.Normal;
        FontSize = 13;
        SetResourceReference(FontFamilyProperty, "InterfaceFont");
        SetResourceReference(ForegroundProperty, "Text");
        _sideShade.Visibility = Visibility.Collapsed;
        Content = new Grid { Children = { _shade, _surface, _sideShade, _side } };
        _chrome.TrackBackdrop(_surface, this);
        _sideChrome.TrackBackdrop(_side, this);
        _hover.Tick += (_, _) => { _hover.Stop(); Side(_next, _fill); };
        _side.MouseEnter += (_, _) => _hover.Stop();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Right && Keyboard.FocusedElement is Button { Tag: Action<MenuList> fill } row)
            {
                e.Handled = true;
                Side(row, fill);
                _side.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                return;
            }
            if (e.Key == Key.Left && _parent is { } parent && _side.IsKeyboardFocusWithin)
            {
                e.Handled = true;
                Side(null, null);
                parent.Focus();
                return;
            }
            if (_utilities is not null || e.Key is not (Key.Down or Key.Up)) return;
            e.Handled = true;
            if (Keyboard.FocusedElement is UIElement focused && !ReferenceEquals(focused, this))
                focused.MoveFocus(new TraversalRequest(e.Key == Key.Down ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous));
            else _surface.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        };
    }

    // The shadow is its own shape around the sheet, so it never softens the text.
    private static Border Shade()
    {
        var shade = new Border { Background = Brushes.Black, CornerRadius = new CornerRadius(12), IsHitTestVisible = false,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = Reach, ShadowDepth = 3, Direction = 270, Opacity = .34 } };
        shade.SizeChanged += (_, _) =>
        {
            var sheet = new Rect(shade.RenderSize);
            var ring = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(Rect.Inflate(sheet, 2 * Reach, 2 * Reach)),
                new RectangleGeometry(sheet, 12, 12));
            ring.Freeze();
            shade.Clip = ring;
        };
        return shade;
    }

    internal bool IsOpen => _surface.Child is not null;
    internal nint Handle => new WindowInteropHelper(this).Handle;

    internal void Open(Display display, AppSettings settings, FrameworkElement content, int left, bool right)
    {
        Release();
        _utilities = content as DockUtilities;
        _settings = settings;
        if (content is MenuList rows) rows.Pointed += Point;
        KeyboardNavigation.SetTabNavigation(content, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetDirectionalNavigation(content, KeyboardNavigationMode.Cycle);
        _surface.Child = content;
        _chrome.Pieces = _utilities is { } separate ? () => separate.Pieces : null;
        Dress(_surface, _shade, _chrome, sheet: _utilities is null);
        _place = (display, left, right);
        Fit();
        WatchDismiss(true);
        SetKeyboardMode(true);
        ResetDismissFocus();
        _chrome.PresentBackdrop();
    }

    private void Dress(Border surface, Border shade, OverlayChrome chrome, bool sheet)
    {
        surface.Padding = sheet ? new Thickness(5) : default;
        chrome.Apply(surface, new SurfaceStyle { Material = SurfaceMaterial.Glass, Opacity = _settings.Customization.Dock.Surface.Opacity,
            Radius = sheet ? 12 : 28, BorderWidth = 1, Shadow = 0 }, sheet ? GlassDensity.Launcher : GlassDensity.Controls);
        shade.Visibility = sheet && !SystemParameters.HighContrast ? Visibility.Visible : Visibility.Collapsed;
        // On a white window the light rim alone would leave the sheet without an edge.
        if (sheet && TryFindResource("Text") is SolidColorBrush { Color: { R: < 128 } } && !SystemParameters.HighContrast)
            surface.BorderBrush = Theme.Brush(Color.FromArgb(38, 0, 0, 0));
    }

    // The pointer may cross other rows on its way into the submenu, so an open one waits a little longer.
    private void Point(Button? row, Action<MenuList>? fill, bool now)
    {
        _hover.Stop();
        if (ReferenceEquals(row, _parent)) return;
        (_next, _fill) = (row, fill);
        if (now) { Side(row, fill); return; }
        _hover.Interval = TimeSpan.FromMilliseconds(_parent is null ? 110 : 260);
        _hover.Start();
    }

    private void Side(Button? row, Action<MenuList>? fill)
    {
        _hover.Stop();
        if (ReferenceEquals(row, _parent)) return;
        if (_parent is not null) MenuPointer.SetOpen(_parent, false);
        _parent = row;
        _side.Child = null;
        if (row is null || fill is null) _side.Visibility = _sideShade.Visibility = Visibility.Collapsed;
        else
        {
            var list = new MenuList();
            fill(list);
            KeyboardNavigation.SetTabNavigation(list, KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetDirectionalNavigation(list, KeyboardNavigationMode.Cycle);
            MenuPointer.SetOpen(row, true);
            if (IsActive) row.Focus();
            _side.Child = list;
            _side.Visibility = Visibility.Visible;
            Dress(_side, _sideShade, _sideChrome, sheet: true);
        }
        Fit();
        if (row is not null) _sideChrome.PresentBackdrop();
    }

    /// <summary>Measures the content again, for example after a page of the menu changed.</summary>
    internal void Fit()
    {
        if (_place is not { } place) return;
        var bounds = place.Display.Bounds ?? place.Display.WorkArea;
        for (int pass = 0; pass < 2; pass++)
        {
            double scale = ScreenScale;
            bool shaded = _shade.Visibility == Visibility.Visible;
            int above = shaded ? Below : 0, around = shaded ? Reach : 0;
            int top = (int)Math.Round((MenuBarWindow.BarHeight + Below - above) * scale);
            double room = (bounds.Height - top) / scale - 24;
            _surface.Margin = default;
            _surface.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var size = _utilities is null ? _surface.DesiredSize : new Size(368, 604);
            var main = size;
            Size side = default;
            double drop = 0;
            if (_parent is { IsLoaded: true } parent)
            {
                _side.Margin = default;
                _side.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                side = _side.DesiredSize;
                // Its first row lines up with the row it belongs to.
                drop = parent.TransformToAncestor(_surface).Transform(new Point()).Y - 6;
                size = new Size(size.Width + side.Width - Overlap, Math.Max(size.Height, drop + side.Height));
            }
            // The menu starts under its entry and never leaves the display.
            int free = Math.Max(0, bounds.Width - (int)Math.Ceiling((size.Width + 16 + around) * scale));
            int shift = place.Right ? 0 : Math.Clamp(place.Left - (int)Math.Round(8 * scale), 0, free);
            // Near the left edge the shadow gets only the room that is there.
            int before = Math.Min(shift, (int)Math.Round(around * scale));
            shift -= before;
            _surface.Margin = _shade.Margin = new Thickness(before / scale, above, around + size.Width - main.Width, around + size.Height - main.Height);
            if (side.Width > 0) _side.Margin = _sideShade.Margin = new Thickness(before / scale + main.Width - Overlap, above + drop, around,
                around + size.Height - drop - side.Height);
            size = new Size(size.Width + before / scale + around, size.Height + above + around);
            Present(place.Display with { WorkArea = new(bounds.X + shift, bounds.Y + top, bounds.Width - shift, bounds.Height - top) },
                size.Width, Math.Min(size.Height, room), OverlayEdge.Top, 0, place.Right ? OverlayAlignment.Right : OverlayAlignment.Left);
        }
    }

    internal void Dismiss()
    {
        if (!IsOpen) return;
        Release();
        WatchDismiss(false);
        SetKeyboardMode(false);
        _place = null;
        Hide();
        Dismissed?.Invoke();
    }

    private void Release()
    {
        _utilities?.Dispose();
        _utilities = null;
        _hover.Stop();
        (_parent, _side.Child) = (null, null);
        _side.Visibility = _sideShade.Visibility = Visibility.Collapsed;
        _surface.Child = null;
    }

    protected override bool DismissTransient(bool explicitRequest)
    {
        if (!IsOpen || !explicitRequest && PointerOnBar?.Invoke() == true) return false;
        Dismiss();
        return true;
    }

    protected override void OnClosed(EventArgs e)
    {
        Release();
        _chrome.Dispose();
        _sideChrome.Dispose();
        base.OnClosed(e);
    }
}

/// <summary>Plain text rows in groups, the way a menu under a bar reads best.</summary>
internal sealed class MenuList : StackPanel
{
    public MenuList() => MinWidth = 220;

    /// <summary>The row the pointer rests on and what its submenu holds. The last value asks for the submenu at once.</summary>
    internal event Action<Button?, Action<MenuList>?, bool>? Pointed;

    /// <summary>A row that opens a submenu beside it.</summary>
    public void More(string text, Action<MenuList> fill)
    {
        Button? row = null;
        row = Row(text, () => Pointed?.Invoke(row, fill, true));
        row.Tag = fill;
        var arrow = new System.Windows.Shapes.Path { Data = Geometry.Parse("M 0,0 L 4,4 0,8"), StrokeThickness = 1.6, Width = 6, Height = 10, Stretch = Stretch.None,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
            Margin = new Thickness(20, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        arrow.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding(nameof(Control.Foreground)) { Source = row });
        DockPanel.SetDock(arrow, Dock.Right);
        ((DockPanel)row.Content).Children.Insert(0, arrow);
    }

    /// <summary>A question with its answer on the right and the way out on the left.</summary>
    public void Ask(string question, string note, string answer, Action run, Action cancel)
    {
        MinWidth = 0;
        var title = new SoftText { Text = question, FontSize = 13, FontWeight = FontWeights.SemiBold };
        var body = new SoftText { Text = note, FontSize = 12, Margin = new Thickness(0, 6, 0, 0) };
        body.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        var no = GlassParts.Pill(Ui.Text("Abbrechen"), cancel);
        var yes = GlassParts.Pill(answer, run);
        // The usual light fill would vanish on a white sheet.
        no.SetResourceReference(Control.BackgroundProperty, "Outline");
        yes.SetResourceReference(Control.BackgroundProperty, "MenuHighlight");
        var ink = new SoftText { Text = answer, FontSize = 12, FontWeight = FontWeights.SemiBold };
        ink.SetResourceReference(TextBlock.ForegroundProperty, "MenuHighlightText");
        yes.Content = ink;
        no.Margin = new Thickness(0, 0, 4, 0);
        yes.Margin = new Thickness(4, 0, 0, 0);
        var answers = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 16, 0, 0) };
        answers.Children.Add(no);
        answers.Children.Add(yes);
        Children.Add(new StackPanel { Width = 252, Margin = new Thickness(11), Children = { title, body, answers } });
        yes.Loaded += (_, _) => yes.Focus();
    }

    public Button Row(string text, Action run, string? detail = null, bool enabled = true, ImageSource? icon = null)
    {
        var content = new DockPanel();
        if (icon is not null)
        {
            var image = new Image { Source = icon, Width = 16, Height = 16, Margin = new Thickness(0, 0, 8, 0) };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            content.Children.Add(image);
        }
        if (detail is not null)
        {
            var note = new SoftText { Text = detail, FontSize = 12, Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            note.Opacity = .85;
            DockPanel.SetDock(note, Dock.Right);
            content.Children.Add(note);
        }
        content.Children.Add(new SoftText { Text = text, MaxWidth = 300, VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis });
        var button = new Button { Content = content, Height = 24, Padding = new Thickness(10, 0, 10, 0), FontSize = 13, IsEnabled = enabled };
        button.SetResourceReference(StyleProperty, "MenuRow");
        AutomationProperties.SetName(button, detail is null ? text : text + " · " + detail);
        button.Click += (_, _) =>
        {
            if (button.Tag is null) Pointed?.Invoke(null, null, true);
            run();
        };
        button.MouseEnter += (_, _) => Pointed?.Invoke(button.Tag is Action<MenuList> ? button : null, button.Tag as Action<MenuList>, false);
        Children.Add(button);
        return button;
    }

    public void Line()
    {
        var line = new Border { Height = 1, Margin = new Thickness(10, 5, 10, 5), SnapsToDevicePixels = true, Opacity = .6 };
        line.SetResourceReference(Border.BackgroundProperty, "Outline");
        Children.Add(line);
    }

    public void Title(string text)
    {
        var title = new SoftText { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 6, 10, 6) };
        title.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        Children.Add(title);
    }

    public void Note(string text)
    {
        var note = new SoftText { Text = text, FontSize = 12, MaxWidth = 250, Margin = new Thickness(10, 2, 10, 8), TextWrapping = TextWrapping.Wrap };
        note.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        Children.Add(note);
    }
}
