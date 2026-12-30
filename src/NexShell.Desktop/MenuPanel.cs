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
    private readonly Grid _stage;
    private Button? _parent, _next;
    private Action<MenuList>? _fill;
    private AppSettings _settings = new();
    private DockUtilities? _utilities;
    private SearchView? _search;
    private (Display Display, int Left, bool Right)? _place;

    /// <summary>The bar handles its own clicks: the same entry closes, another one switches.</summary>
    internal Func<bool>? PointerOnBar { get; set; }
    internal event Action? Dismissed;
    /// <summary>Left or right with no submenu in that direction: the neighbouring menu of the bar.</summary>
    internal event Action<int>? Stepped;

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
        Content = _stage = new Grid { Children = { _shade, _surface, _sideShade, _side } };
        _chrome.TrackBackdrop(_surface, this);
        _sideChrome.TrackBackdrop(_side, this);
        _hover.Tick += (_, _) => { _hover.Stop(); Side(_next, _fill); };
        _side.MouseEnter += (_, _) => _hover.Stop();
        PreviewTextInput += (_, e) => e.Handled = Find(e.Text);
        PreviewKeyDown += (_, e) =>
        {
            // A held key answers only once. Otherwise the same press would open a question and answer it.
            if (e.Key == Key.Enter && e.IsRepeat) { e.Handled = true; return; }
            if (e.Key == Key.Right && Keyboard.FocusedElement is Button { Tag: Action<MenuList> fill } row)
            {
                e.Handled = true;
                Side(row, fill);
                _side.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                return;
            }
            if (e.Key == Key.Left && _parent is { } parent)
            {
                e.Handled = true;
                Side(null, null);
                parent.Focus();
                return;
            }
            if (e.Key is Key.Left or Key.Right && Rows is { Question: false })
            {
                e.Handled = true;
                Stepped?.Invoke(e.Key == Key.Right ? 1 : -1);
                return;
            }
            if (_utilities is not null || _search is not null || e.Key is not (Key.Down or Key.Up)) return;
            e.Handled = true;
            if (Keyboard.FocusedElement is UIElement focused && !ReferenceEquals(focused, this))
                focused.MoveFocus(new TraversalRequest(e.Key == Key.Down ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous));
            else _surface.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
            LeaveSide();
        };
    }

    /// <summary>The rows of the open menu, or null for the devices and the quick settings.</summary>
    internal MenuList? Rows => (_surface.Child as ScrollViewer)?.Content as MenuList;

    private bool Asks => Rows is { Question: true };
    /// <summary>A question or the search stands alone in the middle of the display.</summary>
    private bool Alone => Asks || _search is not null;

    // Arrow keys and letters move on like the pointer does: a submenu they leave closes.
    private void LeaveSide()
    {
        if (_parent is { IsKeyboardFocused: false } && !_side.IsKeyboardFocusWithin) Side(null, null);
    }

    /// <summary>A typed letter goes to the next row that starts with it.</summary>
    private bool Find(string text)
    {
        var list = _side.IsKeyboardFocusWithin ? (_side.Child as ScrollViewer)?.Content as MenuList : Rows;
        if (list is null || list.Question || string.IsNullOrWhiteSpace(text)) return false;
        var rows = list.Children.OfType<Button>().Where(row => row.IsEnabled).ToArray();
        int at = Array.FindIndex(rows, row => row.IsKeyboardFocused);
        for (int step = 1; step <= rows.Length; step++)
        {
            var row = rows[(at + step + rows.Length) % rows.Length];
            if (!AutomationProperties.GetName(row).TrimStart('‹', ' ', '„').StartsWith(text, StringComparison.CurrentCultureIgnoreCase)) continue;
            row.Focus();
            LeaveSide();
            break;
        }
        return true;
    }

    // A list longer than the display scrolls inside its sheet.
    private static ScrollViewer Scroll(MenuList list) => new() { Content = list, Focusable = false,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };

    // The shadow is its own shape around the sheet, so it never softens the text.
    private static Border Shade()
    {
        var shade = new Border { Background = Brushes.Black, CornerRadius = new CornerRadius(12), IsHitTestVisible = false,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = Reach, ShadowDepth = 3, Direction = 270, Opacity = .34 } };
        shade.SizeChanged += (_, _) =>
        {
            var sheet = new Rect(shade.RenderSize);
            double round = shade.CornerRadius.TopLeft;
            var ring = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(Rect.Inflate(sheet, 2 * Reach, 2 * Reach)),
                new RectangleGeometry(sheet, round, round));
            ring.Freeze();
            shade.Clip = ring;
        };
        return shade;
    }

    private bool _open;
    internal bool IsOpen => _open;
    internal bool Shows(Display? display) => _open && _place?.Display.Id == display?.Id;
    /// <summary>Length of the usual panel movement. Zero turns it off.</summary>
    internal double MotionMs { get; set; }
    private int _leaving;
    internal nint Handle => new WindowInteropHelper(this).Handle;

    internal void Open(Display display, AppSettings settings, FrameworkElement content, int left, bool right)
    {
        // Still on its way out: the new content must not inherit that.
        bool again = IsVisible;
        _leaving++;
        Release();
        _open = true;
        _stage.IsHitTestVisible = true;
        _utilities = content as DockUtilities;
        _search = content as SearchView;
        _settings = settings;
        if (content is MenuList rows) rows.Pointed += Point;
        KeyboardNavigation.SetTabNavigation(content, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetDirectionalNavigation(content, KeyboardNavigationMode.Cycle);
        _surface.Child = content is MenuList rows_ ? Scroll(rows_) : content;
        _chrome.Pieces = _utilities is { } separate ? () => separate.Pieces : null;
        Dress(_surface, _shade, _chrome, sheet: _utilities is null);
        bool switching = again && !Alone;
        // Even a reused window can present a frame during Show(), before Fade has started.
        if (!switching) _chrome.Hold(_surface, _shade, all: true);
        // The picture of the menu before must not travel to the new place.
        bool moved = again && _place is { } before && (before.Left != left || before.Display.Id != display.Id || before.Right != right);
        if (moved)
        {
            // Clear both layers together. Otherwise the new tall lens can still be clipped by the old short host.
            if (switching)
            {
                _chrome.Hold(_surface, _shade);
                if (LiveScene.Enabled) _chrome.HideForMove();
            }
            NativeWindows.ForgetPicture(Handle);
        }
        _place = (display, left, right);
        Settle(Fit);
        WatchDismiss(true);
        SetKeyboardMode(true);
        ResetDismissFocus();
        // An already visible backdrop skips Present. Give it the new menu bounds before the text is drawn.
        _chrome.PresentBackdrop(refresh: switching);
        Edge(_surface, sheet: _utilities is null);
        // As on the Mac a menu stands almost at once, the quick settings come up softly. A new menu waits four pictures
        // for its glass, or it would be grey first and take the colours of its background before the eyes.
        bool menu = !Alone && _utilities is null;
        if (switching && moved) _chrome.Fade(_surface, true, 0, shade: _shade);
        else if (switching) _chrome.SwitchMenu(_surface, _shade);
        else _chrome.Fade(_surface, true, menu ? Math.Min(MotionMs, 80) : MotionMs, shade: _shade, pictures: menu ? 4 : 2);
    }

    // On a white window the light rim alone would leave the sheet without an edge.
    // The first blur of a window paints the rim again, so this comes after it.
    private void Edge(Border surface, bool sheet)
    {
        if (sheet && TryFindResource("Text") is SolidColorBrush { Color: { R: < 128 } } && !SystemParameters.HighContrast)
            surface.BorderBrush = Theme.Brush(Color.FromArgb(38, 0, 0, 0));
    }

    private void Dress(Border surface, Border shade, OverlayChrome chrome, bool sheet)
    {
        surface.Padding = sheet ? new Thickness(5) : default;
        double round = !sheet ? 28 : ReferenceEquals(surface, _surface) && Alone ? 26 : 12;
        shade.CornerRadius = new CornerRadius(round);
        chrome.Apply(surface, new SurfaceStyle { Material = SurfaceMaterial.Glass, Opacity = _settings.Customization.Dock.Surface.Opacity,
            Radius = (int)round, BorderWidth = 1, Shadow = 0 }, !sheet ? GlassDensity.Controls : _search is not null && ReferenceEquals(surface, _surface) ? GlassDensity.Search : GlassDensity.Launcher);
        shade.Visibility = sheet && !SystemParameters.HighContrast ? Visibility.Visible : Visibility.Collapsed;
        Edge(surface, sheet);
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
        _sideChrome.Hold(_side);
        if (row is null || fill is null) _side.Visibility = _sideShade.Visibility = Visibility.Collapsed;
        else
        {
            var list = new MenuList();
            fill(list);
            KeyboardNavigation.SetTabNavigation(list, KeyboardNavigationMode.Cycle);
            KeyboardNavigation.SetDirectionalNavigation(list, KeyboardNavigationMode.Cycle);
            MenuPointer.SetOpen(row, true);
            if (IsActive) row.Focus();
            _side.Child = Scroll(list);
            _side.Visibility = Visibility.Visible;
            Dress(_side, _sideShade, _sideChrome, sheet: true);
        }
        Fit();
        if (row is null) return;
        _sideChrome.PresentBackdrop();
        _sideChrome.Fade(_side, true, 0, shade: _sideShade);
        Edge(_side, sheet: true);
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
            int above = !shaded ? 0 : Alone ? Reach : Below, around = shaded ? Reach : 0;
            int top = (int)Math.Round((MenuBarWindow.BarHeight + Below - above) * scale);
            double room = (bounds.Height - top) / scale - 24;
            // Padding and border of the sheet, the shadow below it.
            double tallest = Math.Max(80, room - above - around - 12);
            foreach (var sheet in new[] { _surface, _side })
                if (sheet.Child is ScrollViewer { Content: MenuList list } scroll)
                {
                    scroll.MaxHeight = tallest;
                    // A new page only marks the list. Without this the sheet would keep the size of the page before.
                    for (DependencyObject? part = list; part is UIElement element; part = ReferenceEquals(part, sheet) ? null : VisualTreeHelper.GetParent(part))
                        element.InvalidateMeasure();
                }
            if (_search is not null) Remeasure(_surface);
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
                drop = Math.Clamp(drop, 0, Math.Max(0, tallest + 12 - side.Height));
                size = new Size(size.Width + side.Width - Overlap, Math.Max(size.Height, drop + side.Height));
            }
            // The menu starts under its entry and never leaves the display.
            int gap = (int)Math.Round(8 * scale), width = (int)Math.Ceiling(size.Width * scale);
            int last = Math.Max(gap, bounds.Width - gap - width);
            int left = place.Right ? last : Math.Clamp(place.Left, gap, last);
            if (Alone)
            {
                left = (bounds.Width - width) / 2;
                // A little above the middle looks centred. The search keeps its line in place and grows downwards.
                double free = _search is null ? (bounds.Height - size.Height * scale) * .45 : Math.Min(bounds.Height * .2, bounds.Height - (Tallest + 24) * scale);
                top = Math.Max(top, (int)Math.Round(free) - (int)Math.Round(above * scale));
                room = (bounds.Height - top) / scale - 24;
            }
            // Near an edge of the display the shadow gets the room that is there.
            int before = Math.Min(left, (int)Math.Round(around * scale));
            int after = Math.Clamp(bounds.Width - left - width, 0, (int)Math.Round(around * scale));
            _surface.Margin = _shade.Margin = new Thickness(before / scale, above, after / scale + size.Width - main.Width, around + size.Height - main.Height);
            if (side.Width > 0) _side.Margin = _sideShade.Margin = new Thickness(before / scale + main.Width - Overlap, above + drop, after / scale,
                around + size.Height - drop - side.Height);
            size = new Size(size.Width + (before + after) / scale, size.Height + above + around);
            // The placement keeps a gap at both sides on its own, so the area starts that much further out.
            Present(place.Display with { WorkArea = new(bounds.X + left - before - gap, bounds.Y + top, bounds.Width - left + before + 2 * gap, bounds.Height - top) },
                size.Width, Math.Min(size.Height, room), OverlayEdge.Top, 0, OverlayAlignment.Left);
            // Moving onto a different DPI requires another sizing pass.
            if (ScreenScale == scale) break;
        }
    }

    // Room for a full list of results, so the line never has to move up.
    private const double Tallest = 540;

    private static void Remeasure(UIElement part)
    {
        part.InvalidateMeasure();
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(part); i++)
            if (VisualTreeHelper.GetChild(part, i) is UIElement child) Remeasure(child);
    }

    internal void Dismiss()
    {
        if (!IsOpen) return;
        _open = false;
        _hover.Stop();
        _stage.IsHitTestVisible = false;
        WatchDismiss(false);
        SetKeyboardMode(false);
        int leaving = ++_leaving;
        void Gone()
        {
            if (leaving != _leaving || IsClosing) return;
            Release();
            _place = null;
            Hide();
        }
        if (_parent is not null) _sideChrome.Fade(_side, false, MotionMs * .8, shade: _sideShade);
        _chrome.Fade(_surface, false, MotionMs * .8, Gone, _shade);
        Dismissed?.Invoke();
    }

    private void Release()
    {
        _utilities?.Dispose();
        _utilities = null;
        _search = null;
        _hover.Stop();
        _side.BeginAnimation(OpacityProperty, null);
        _sideShade.BeginAnimation(OpacityProperty, null);
        (_parent, _side.Child) = (null, null);
        _side.Visibility = _sideShade.Visibility = Visibility.Collapsed;
        if (_surface.Child is ScrollViewer { Content: MenuList list } scroll)
        {
            list.Pointed -= Point;
            scroll.Content = null;
        }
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

    /// <summary>A question waits for its answer. Nothing but the answer, Escape or a click outside ends it.</summary>
    internal bool Question { get; private set; }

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

    /// <summary>A question takes the place of the rows and stands in the middle of the display.</summary>
    public void Ask(StackPanel card)
    {
        MinWidth = 0;
        Question = true;
        card.Margin = new Thickness(17);
        Children.Add(card);
    }

    public Button Row(string text, Action run, string? detail = null, bool enabled = true, ImageSource? icon = null)
    {
        Question = false;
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
            note.Opacity = .92;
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
