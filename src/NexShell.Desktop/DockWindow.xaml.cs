using System.Globalization;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;
using WpfPath = System.Windows.Shapes.Path;

namespace NexShell.Desktop;

/// <summary>A row whose pictures may leave it. Tiles that move aside must never be cut at the resting width.</summary>
public sealed class OpenRow : StackPanel
{
    protected override Geometry? GetLayoutClip(Size layoutSlotSize) => null;
}

public partial class DockWindow : OverlayWindow
{
    private sealed record Tile(Button Button, Border Indicator, Grid Artwork)
    {
        public int IconRevision { get; set; }
        public string? IconKey { get; set; }
    }
    private readonly record struct Metrics(int Icon, int Gap, int Padding, bool System, bool Clock, bool Overflow,
        bool TaskView, bool Tray, bool Devices, bool Desktop, bool Seconds, double Pixel)
    {
        // Tiles nearly touch, so the Dock is only as long as its programs need.
        public double Width => Snap(Math.Max(26, Icon + 4));
        public double Height => Snap(Math.Max(30, Icon + 10));

        // Layout rounds every size to whole pixels. A tile that wants more than its rounded place is cut at its edge
        // as soon as the magnification moves the picture, so all sizes are whole pixels from the start.
        public double Snap(double size) => Pixel > 0 ? Math.Round(size / Pixel) * Pixel : size;
    }
    private const string PinFormat = "NexShell.SmartDock.Pin";
    private readonly Dictionary<string, Tile> _tiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _collapse = new() { Interval = TimeSpan.FromMilliseconds(650) };
    private readonly DispatcherTimer _reveal = new();
    private readonly DispatcherTimer _clock = new(DispatcherPriority.Background);
    private readonly TextBlock _time = new SoftText() { FontSize = 14, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Right };
    private readonly TextBlock _date = new SoftText() { FontSize = 12, TextAlignment = TextAlignment.Right, TextWrapping = TextWrapping.NoWrap };
    private DockEntry[] _shown = [];
    private int _languageRevision;
    private DockEntry[] _entries = [];
    private Display? _display;
    private AppSettings _settings = new();
    private DockIcons? _icons;
    private bool _animate;
    private bool _expanded = true;
    private bool _dragging;
    private bool _suspended = true;
    private bool _reloadAfterInteraction;
    private Point? _dragStart;
    private DockUtilities? _utilities;
    private readonly OutputAudio _outputAudio;
    private AppLibrary? _libraryPanel;
    private bool _libraryDrawn;
    private Button? _searchButton;
    private Button? _overflowButton;
    private Button? _quickButton;
    private Button? _clockButton;
    private Button? _taskViewButton;
    private Button? _trayButton;
    private Button? _deviceButton;
    private Button? _desktopButton;
    private readonly StackPanel _statusIcons = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private SystemStatus? _status;
    private RemovableDevice[] _devices = [];
    private DockDevices? _devicePanel;
    private IReadOnlySet<nint> _attention = new HashSet<nint>();
    private readonly HashSet<string> _alerted = new(StringComparer.OrdinalIgnoreCase);
    private Border? _startDivider;
    private Button? _panelAnchor;
    private string? _windowGroup;
    private DockEntry? _windowGroupData;
    private bool _windowActions;
    private string? _hoverKey;
    private Button? _hoverButton;
    private DockPreviewHost? _preview;
    private Resting? _hoverRest;
    private Button? _labelTile;
    private Button? _previewTile;
    private Func<TrackedWindow[]> _previewWindows = () => [];
    private const int PreviewHoverMilliseconds = 600;
    private bool _previewUnavailable;
    private TrackedWindow[] _previewSources = [];
    private long _previewDeadline;
    private nint _previewForeground;
    private bool _previewPointerDown;
    private readonly DispatcherTimer _previewPulse = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly OverlayChrome _inlineChrome = new();
    private readonly LiveBackdrop _labelGlass;
    private readonly OverlayChrome _chrome = new() { Moves = true };
    private readonly OverlayChrome _statusChrome = new() { Moves = true };
    private const int Rim = 4, StatusGap = 10;
    private double _growth, _lensPower, _lensCentre;
    private Metrics _layout;
    private bool? _wasSmall;
    private readonly List<LensItem> _lens = [];
    private sealed record LensItem(string Key, FrameworkElement Slot, ScaleTransform? Scale, TranslateTransform Offset, TranslateTransform Shift);
    private LensItem[] _line = [];
    private readonly Dictionary<string, long> _arrived = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _launches = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _launchPulse = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
    private bool _lensRunning;
    private bool _lensHasPointer;
    private double _lensPointer;
    private long _lensFrame;

    internal event Action<bool>? OpenLibrary;
    internal event Action? OpeningPanel;
    internal event Action<AppLibrary>? LibraryClosed;
    internal event Action? OpenSettings;
    internal event Action<string>? LaunchProgram;
    internal event Action<string>? TogglePin;
    internal event Action<string, string, bool>? MovePin;
    internal event Action<TrackedWindow, bool>? WindowAction;
    internal event Action<SystemPage>? OpenSystemPage;
    internal event Action<string>? Report;
    internal event Action? RestoreTaskbar;
    internal event Action? OpenDockSettings;
    internal event Action<TrackedWindow>? CloseWindow;
    internal bool ReplacesTaskbar { get; set; }
    internal nint OverlayHandle => new System.Windows.Interop.WindowInteropHelper(this).Handle;
    internal int TaskbarHeight
    {
        get
        {
            var layout = _settings.Customization.Dock;
            return (int)Math.Ceiling((_layout.Height + 2 * Rim + 2 * layout.Surface.BorderWidth +
                OverlayChrome.Margin(layout.Surface) + 10) * ScreenScale * _settings.DockScale / 100d);
        }
    }

    internal DockWindow(OutputAudio outputAudio)
    {
        _outputAudio = outputAudio;
        InitializeComponent();
        _chrome.TrackBackdrop(Surface, this);
        _statusChrome.TrackBackdrop(StatusSurface, this);
        _inlineChrome.TrackBackdrop(InlinePanel, this);
        _labelGlass = new LiveBackdrop(LabelGlass, this, active => HoverLabel.Glass = active, null, true) { Density = GlassDensity.Hint };
        HoverLabel.Faded += (show, milliseconds) =>
        {
            LabelGlass.Visibility = HoverLabel.Visibility;
            if (show) _labelGlass.Fade(milliseconds > 0 ? 0 : 1, 1, milliseconds);
            else _labelGlass.Fade(1, 0, milliseconds);
        };
        Surface.MouseRightButtonUp += (_, e) =>
        {
            if (e.Handled || _searchButton is not { } anchor) return;
            ShowDockMenu(anchor);
            e.Handled = true;
        };
        _reveal.Tick += (_, _) =>
        {
            _reveal.Stop();
            if (Reveal.IsMouseOver) Expand();
        };
        _date.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        _collapse.Tick += (_, _) =>
        {
            _collapse.Stop();
            if (!IsMouseOver && !_dragging && _preview is null && !_inlineOpen)
            {
                _expanded = false;
                Settle(Position);
            }
        };
        _clock.Tick += (_, _) => RefreshClock();
        _previewPulse.Tick += (_, _) => UpdatePreview();
        _launchPulse.Tick += (_, _) =>
        {
            long now = NativeWindows.ElapsedMilliseconds;
            foreach (var key in _launches.Where(item => item.Value <= now).Select(item => item.Key).ToArray())
                FinishLaunch(key);
        };
        MouseEnter += (_, _) => _collapse.Stop();
        Surface.MouseMove += (_, e) =>
        {
            _chrome.Light(Surface, e.GetPosition(Surface));
            _lensHasPointer = true;
            _lensWatch.Start();
            _lensPointer = e.GetPosition(Items).X;
            StartLens();
        };
        Surface.MouseLeave += (_, _) => LeaveLens();
        _lensWatch.Tick += (_, _) => { if (!PointerOnBar()) { LeaveLens(); ClearLabel(); QueueCollapse(); } };
        MouseLeave += (_, _) =>
        {
            ClearLabel();
            QueueCollapse();
        };
    }

    protected override bool DismissTransient(bool explicitRequest)
    {
        if (_preview is not null)
        {
            StopPreview();
            return true;
        }
        if (_dragging || !_inlineOpen) return false;
        if (_libraryPanel?.DismissFlyout() == true) return true;
        CloseInline();
        return true;
    }

    internal void SetSystem(SystemStatus? status, RemovableDevice[] devices, IReadOnlySet<nint> attention)
    {
        if (!ReferenceEquals(_status, status))
        {
            if (_status is not null) _status.Changed -= PaintStatus;
            _status = status;
            if (status is not null) status.Changed += PaintStatus;
        }
        _attention = attention;
        if (ReferenceEquals(_devices, devices)) return;
        _devices = devices;
        _devicePanel?.Update(devices);
    }

    internal void Update(Display display, AppSettings settings, DockEntry[] entries, bool animate,
        bool fullscreen, DockIcons icons, bool reloadIcons)
    {
        bool changeInHideMode = _settings.DockAutoHide != settings.DockAutoHide;
        if (_display != display || settings.DockScale != _settings.DockScale || _settings.DockPreviews && !settings.DockPreviews)
            StopPreview();
        if (_display?.Id != display.Id || _languageRevision != Ui.Revision && _libraryPanel is null
            || _utilities is not null && !settings.Customization.Dock.ShowSystem || !settings.ShowDock)
            CloseInline(reposition: false);

        _display = display;
        _settings = settings;
        _animate = animate;
        _chrome.TransitionMs = _statusChrome.TransitionMs = _inlineChrome.TransitionMs = animate ? Theme.Motion(settings, 115) : 0;
        _suspended = fullscreen;
        _entries = entries;
        _icons = icons;
        if (changeInHideMode)
            _expanded = !settings.DockAutoHide;
        if (fullscreen)
        {
            Suspend();
            return;
        }

        var dock = settings.Customization.Dock;
        _chrome.Apply(Surface, dock.Surface);
        _labelGlass.Request(dock.Surface.Material == SurfaceMaterial.Glass && !SystemParameters.HighContrast, (int)DockLabel.Radius,
            Theme.Readable(((SolidColorBrush)FindResource("Overlay")).Color) == Colors.Black);
        _statusChrome.Apply(StatusSurface, dock.Surface);
        SyncMinimized(entries);
        _inlineChrome.Apply(InlinePanel, InlineMaterial, InlineDensity);
        if (_collapse.Interval.TotalMilliseconds != dock.CollapseDelay)
            _collapse.Interval = TimeSpan.FromMilliseconds(dock.CollapseDelay);
        var candidates = entries.Where(entry => dock.ShowRunning || entry.Pin is not null || entry.Key == LocalProgram.Explorer).ToArray();
        var metrics = new Metrics(dock.IconSize, dock.ItemSpacing, dock.Padding, dock.ShowSystem, dock.ShowClock, false,
            dock.ShowTaskView, dock.ShowTray && ReplacesTaskbar, dock.ShowDevices && _devices.Length > 0, dock.ShowDesktop, dock.ShowSeconds, 1 / Math.Max(.1, ScreenScale * settings.DockScale / 100d));
        int extras = metrics.TaskView ? 1 : 0;
        double width = display.WorkArea.Width / ScreenScale / (settings.DockScale / 100d);
        int visible = DockCapacity.Fit(width, candidates.Length, (int)Math.Ceiling(metrics.Width) + metrics.Gap,
            (int)Math.Ceiling(StatusWidth(metrics)
            + (extras + 1 + _resting.Count) * (metrics.Width + metrics.Gap) + (dock.ShowDesktop ? 18 : 0)
            + metrics.Padding * 2 + metrics.Width + metrics.Gap + 22 + StatusGap
            + OverlayChrome.Margin(dock.Surface) * 2 + dock.Surface.BorderWidth * 2 + MotionReserve(dock) * 2 + 20));
        metrics = metrics with { Overflow = visible < candidates.Length };
        var shown = candidates.Take(visible).ToArray();
        if (reloadIcons || _languageRevision != Ui.Revision || _layout != metrics || !RestShown || !_shown.Select(e => (e.Key, e.Name, e.Pin)).SequenceEqual(shown.Select(e => (e.Key, e.Name, e.Pin))))
        {
            if (_dragging || _inlineOpen)
            {
                _reloadAfterInteraction |= reloadIcons;
                shown = _shown;
            }
            else
            {
                _layout = metrics;
                Build(shown, reloadIcons);
            }
        }
        foreach (var entry in shown)
        {
            if (!_tiles.TryGetValue(entry.Key, out var tile))
                continue;
            tile.Indicator.Visibility = entry.Windows.Length == 0 ? Visibility.Hidden : Visibility.Visible;
            tile.Indicator.Height = dock.IndicatorSize;
            tile.Indicator.CornerRadius = new CornerRadius(dock.IndicatorSize / 2d);
            tile.Indicator.Width = dock.Indicator == DockIndicator.Dot
                ? (dock.IndicatorSize) : entry.Active ? 18 : 6;
            tile.Indicator.Opacity = entry.Active ? 1 : 0.6;
            string description = entry.Windows.Length == 0 ? entry.Name
                : entry.Name + " · " + Ui.Format("{0} Fenster", entry.Windows.Length) + (entry.Active ? " · " + Ui.Text("aktiv") : "");
            PaintAttention(entry, tile);
            AutomationProperties.SetName(tile.Button, description);
            if (entry.Windows.Length > 0)
            {
                if (_launches.ContainsKey(entry.Key)) _arrived[entry.Key] = NativeWindows.ElapsedMilliseconds;
                FinishLaunch(entry.Key);
            }
            else if (_launches.ContainsKey(entry.Key)) PaintLaunch(entry.Key);

        }
        RefreshInlineWindows();
        RefreshLabel();
        if (!_animate) StopLens(reset: true);
        Position();
        _chrome.PresentBackdrop();
        _statusChrome.PresentBackdrop();
        PaintMinimized();
        _inlineChrome.PrepareBackdrop();
    }

    internal void Suspend()
    {
        _suspended = true;
        StopLaunches();
        _chrome.Dispose();
        _statusChrome.Dispose();
        _labelGlass.Dispose();
        StopLens(reset: true);
        PaintMinimized();
        _collapse.Stop();
        _reveal.Stop();
        _clock.Stop();
        CloseInline(reposition: false);
        _inlineChrome.Dispose();
        StopPreview();
        ClearLabel(now: true);
        Hide();
    }

    private void Position()
    {
        if (_display is null || _suspended)
            return;

        bool small = _settings.DockAutoHide && !_expanded;
        var layout = _settings.Customization.Dock;
        int shadow = OverlayChrome.Margin(layout.Surface);
        int reserve = MotionReserve(layout);
        if (small) StopLens(reset: true);
        Surface.Visibility = small ? Visibility.Collapsed : Visibility.Visible;
        StatusSurface.Visibility = small || _statusItems.Children.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ApplyGrowth();
        Reveal.Visibility = small ? Visibility.Visible : Visibility.Collapsed;
        double scale = _settings.DockScale / 100d;
        ScaleContent(Stage, _settings.DockScale);
        var shown = small ? (FrameworkElement)Reveal : Surface;
        if (small)
        {
            CloseInline(reposition: false);
            ClearLabel(now: true);
        }
        var align = layout.Alignment switch
        {
            OverlayAlignment.Left => HorizontalAlignment.Left, OverlayAlignment.Right => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center
        };
        Row.HorizontalAlignment = align;
        var dpiScale = ScreenScale;
        double available = _display.WorkArea.Width / (dpiScale * scale);
        bool library = _libraryPanel is not null;
        bool utilities = _utilities is not null;
        if (_inlineOpen) InlinePanel.MaxWidth = Math.Min(library ? 796 : 420, Math.Max(100, available - 16));
        if (_inlineOpen) InlinePanel.MaxHeight = Math.Max(100, Math.Min(library ? 712 : utilities ? 604 : 320, _display.WorkArea.Height / (dpiScale * scale) - 115));
        bool leaving = !_inlineOpen && InlinePanel.Visibility == Visibility.Visible;
        int width = library ? 780 : utilities ? 368 : _windowGroup is not null || _devicePanel is not null ? 340 : 0;
        int height = library ? 688 : utilities ? 604 : _windowGroupData is { } group
            ? 60 + 40 * Math.Max(1, group.Windows.Length) + (_windowActions ? 8 + 36 * WindowActionCount(group) : 0) : 0;
        // A panel on its way out keeps its size and place.
        if (!leaving) InlinePanel.Width = width > 0 ? Math.Min(width, InlinePanel.MaxWidth) : double.NaN;
        if (!leaving) InlinePanel.Height = height > 0 ? Math.Min(height, InlinePanel.MaxHeight) : double.NaN;
        // Items that just arrived deep inside the Dock have to reach the measured size of the whole frame.
        DockFrame.UpdateLayout();
        Row.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        if (_inlineOpen || leaving) HoverLabel.Leave(now: true);
        AnchorPanel();
        DockFrame.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = DockFrame.DesiredSize;
        var placement = _display;
        if (ReplacesTaskbar && _display.Bounds is { Height: > 0 } bounds)
        {
            var work = placement.WorkArea;
            placement = placement with { WorkArea = work with { Height = bounds.Y + bounds.Height - work.Y } };
        }
        Stage.Side = layout.Alignment;
        size = Room(size, new Size(available, _display.WorkArea.Height / (dpiScale * scale)));
        Present(placement, size.Width * scale, size.Height * scale, OverlayEdge.Bottom,
            TaskbarIntegration.DockGap(_settings.TaskbarIntegration, layout.EdgeGap, small && layout.RevealOnHover, ReplacesTaskbar), layout.Alignment);
        // The guard process reserves this height for maximized windows. Zero means that the Dock floats.
        DockSpace.Set(OverlayHandle, _settings.ReplaceTaskbar
            ? _settings.DockAutoHide || !_settings.ReserveReplacementDockSpace ? 0 : TaskbarHeight : null);
        if (_wasSmall is bool previous && previous != small && _animate)
            shown.BeginAnimation(OpacityProperty, new DoubleAnimation(0.55, 1, TimeSpan.FromMilliseconds(Theme.Motion(_settings, 115)))
                { FillBehavior = FillBehavior.Stop });
        if (!_animate)
            shown.BeginAnimation(OpacityProperty, null);
        _wasSmall = small;
        Placed?.Invoke();
        if (small || !layout.ShowClock)
            _clock.Stop();
        else if (!_clock.IsEnabled)
            RefreshClock();
    }

    // Windows moves the old picture of a window that grows upwards or to the left, and the new one follows a moment
    // later. The Dock jumped every time a panel opened. Its window therefore keeps the size that panels need.
    private (string Display, double Width, double Height) _room;
    private Size Room(Size wanted, Size available)
    {
        const double Step = 240, Panel = 840, Tall = 832;
        if (_room.Display != _display!.Id) _room = (_display.Id, 0, 0);
        double width = Math.Ceiling(Math.Max(wanted.Width + 60, Panel) / Step) * Step;
        _room = (_display.Id, Math.Min(Math.Max(width, _room.Width), Math.Max(wanted.Width, available.Width)),
            Math.Max(wanted.Height, Math.Min(Tall, available.Height)));
        return new(_room.Width, _room.Height);
    }

    private void RevealDock(object sender, RoutedEventArgs e) => Expand();

    private void QueueReveal(object sender, MouseEventArgs e)
    {
        if (!_settings.Customization.Dock.RevealOnHover)
            return;
        int delay = _settings.Customization.Dock.RevealDelay;
        if (delay == 0) Expand();
        else
        {
            _reveal.Interval = TimeSpan.FromMilliseconds(delay);
            _reveal.Start();
        }
    }

    private void CancelReveal(object sender, MouseEventArgs e) => _reveal.Stop();

    private void Expand()
    {
        _reveal.Stop();
        _expanded = true;
        Settle(Position);
        _collapse.Stop();
        QueueCollapse();
    }

    private void QueueCollapse()
    {
        if (_suspended || !_settings.DockAutoHide || !_expanded || _dragging || _preview is not null || _inlineOpen)
            return;
        _collapse.Stop();
        _collapse.Start();
    }

    internal void RefreshClock()
    {
        if (!IsVisible || Surface.Visibility != Visibility.Visible || !_settings.Customization.Dock.ShowClock)
            return;
        var now = DateTime.Now;
        bool seconds = _settings.Customization.Dock.ShowSeconds;
        _time.Text = now.ToString(seconds ? "T" : "t", CultureInfo.CurrentCulture);
        var dateFormat = CultureInfo.CurrentCulture.DateTimeFormat.MonthDayPattern.Replace("MMMM", "MMM", StringComparison.Ordinal);
        _date.Text = now.ToString(dateFormat, CultureInfo.CurrentCulture);
        ClockHelp = now.ToString("f", CultureInfo.CurrentCulture);
        _clock.Stop();
        _clock.Interval = TimeSpan.FromMilliseconds(seconds ? 1000 - now.Millisecond : 60000 - now.Second * 1000 - now.Millisecond);
        _clock.Start();
    }

    private string ClockHelp
    {
        set
        {
            if (_time.Parent is StackPanel { Parent: Button clock })
            {
                AutomationProperties.SetName(clock, value + " · " + Ui.Text("Benachrichtigungen und Kalender"));
            }
        }
    }

    private void Build(DockEntry[] shown, bool reloadIcons)
    {
        Surface.Height = double.NaN;
        Surface.Padding = new Thickness(_layout.Padding, Rim, _layout.Padding, Rim);
        var desiredKeys = shown.Select(entry => entry.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var key in _tiles.Keys.Where(key => !desiredKeys.Contains(key)).ToArray())
        {
            if (_hoverKey == key) { StopPreview(); ClearLabel(now: true); }
            _tiles.Remove(key);
            _lens.RemoveAll(item => item.Key == key);
        }

        _shown = shown;
        _languageRevision = Ui.Revision;
        EnsureFixedControls();
        var children = new List<UIElement> { _searchButton! };
        if (_layout.TaskView) children.Add(_taskViewButton!);
        children.Add(_startDivider!);
        foreach (var entry in shown)
        {
            if (!_tiles.TryGetValue(entry.Key, out var tile))
            {
                tile = CreateTile(entry);
                _tiles.Add(entry.Key, tile);
            }
            SizeButton(tile.Button);
            tile.Button.AllowDrop = entry.Pin is not null;
            if (tile.Artwork.Children[0] is WpfPath glyph)
                glyph.Width = glyph.Height = Math.Max(15, _layout.Icon * .62);
            else if (tile.Artwork.Children[0] is Image image)
                image.Width = image.Height = _layout.Icon;
            children.Add(tile.Button);
        }

        if (_layout.Overflow) children.Add(_overflowButton!);
        children.Add(_restDivider!);
        foreach (var item in _resting) { SizeButton(item.Button); children.Add(item.Button); }
        children.Add(_trashButton!);
        ArrangeStatus();
        if (_layout.Desktop) children.Add(_desktopButton!);
        var desired = children.ToHashSet();
        var known = Items.Children.Cast<UIElement>().ToHashSet();
        bool soft = _animate && IsVisible && known.Count > 0;
        for (int i = Items.Children.Count - 1; i >= 0; i--)
        {
            if (desired.Contains(Items.Children[i])) continue;
            var gone = Items.Children[i];
            Items.Children.RemoveAt(i);
            if (soft && gone is Button { ActualWidth: > 1 }) CloseGap(i);
        }

        // Only app tiles move around the fixed Start and Control Center controls.
        for (int i = 0, at = 0; i < children.Count; i++, at++)
        {
            var child = children[i];
            while (at < Items.Children.Count && Items.Children[at] is Border { Tag: "gap" }) at++;
            if (at < Items.Children.Count && ReferenceEquals(Items.Children[at], child)) continue;
            if (Items.Children.Contains(child)) Items.Children.Remove(child);
            Items.Children.Insert(Math.Min(at, Items.Children.Count), child);
            if (soft && !known.Contains(child) && child is Button added) OpenGap(added);
        }
        foreach (var entry in shown)
        {
            var tile = _tiles[entry.Key];
            string? iconKey = entry.CanLaunch ? entry.Key : entry.Executable;
            if (iconKey is null || _icons is null || !reloadIcons && tile.IconKey == iconKey) continue;
            tile.IconKey = iconKey;
            _ = SetIcon(tile, _icons.Get(iconKey, entry.Executable), ++tile.IconRevision);
        }
        _restShown = _resting.Select(item => item.Button).ToArray();
        _line = children.Cast<FrameworkElement>().Select(Lens).ToArray();
        // The bar grows beyond the row. Its first and last picture move along and answer there as well.
        var tiles = children.OfType<Button>().ToArray();
        double beyond = _layout.Padding + MotionReserve(_settings.Customization.Dock);
        foreach (var tile in tiles) tile.Padding = new Thickness(tile == tiles[0] ? -beyond : 0, 0, tile == tiles[^1] ? -beyond : 0, 0);
        if (_layout.Clock) RefreshClock();
        _lensHasPointer = Surface.IsMouseOver;
        if (_lensHasPointer) _lensPointer = Mouse.GetPosition(Items).X;
        StartLens();
    }

    // The Dock makes room for a new tile and closes the gap of one that left, instead of changing its width at once.
    private double GapTime => Theme.Motion(_settings, 240);
    private static readonly IEasingFunction GapEase = new CubicEase { EasingMode = EasingMode.EaseInOut };
    private int _gaps;

    private void OpenGap(Button tile)
    {
        var time = TimeSpan.FromMilliseconds(GapTime);
        var margin = tile.Margin;
        var grow = new DoubleAnimation(0, tile.Width, time) { EasingFunction = GapEase, FillBehavior = FillBehavior.Stop };
        grow.Completed += (_, _) => EndGap();
        BeginGap();
        tile.BeginAnimation(MarginProperty, new ThicknessAnimation(new Thickness(0, margin.Top, 0, margin.Bottom), margin, time)
            { EasingFunction = GapEase, FillBehavior = FillBehavior.Stop });
        tile.BeginAnimation(WidthProperty, grow);
        if (tile.Content is UIElement picture)
            picture.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time) { EasingFunction = GapEase, FillBehavior = FillBehavior.Stop });
    }

    private void CloseGap(int index)
    {
        var gap = new Border { Tag = "gap", Width = _layout.Width + _layout.Gap, IsHitTestVisible = false };
        Items.Children.Insert(index, gap);
        var shrink = new DoubleAnimation(gap.Width, 0, TimeSpan.FromMilliseconds(GapTime)) { EasingFunction = GapEase };
        shrink.Completed += (_, _) => { Items.Children.Remove(gap); EndGap(); };
        BeginGap();
        gap.BeginAnimation(WidthProperty, shrink);
    }

    // A window on its way into the Dock follows its place while the row still moves.
    private void BeginGap() { if (_gaps++ == 0) CompositionTarget.Rendering += FollowGap; }
    private void EndGap()
    {
        if (--_gaps > 0) return;
        CompositionTarget.Rendering -= FollowGap;
        FollowGap(null, EventArgs.Empty);
    }
    private void FollowGap(object? sender, EventArgs e)
    {
        PaintMinimized();
        Placed?.Invoke();
    }

    private Tile CreateTile(DockEntry entry)
    {
        var artwork = CreateGlyph(entry.Key == LocalProgram.Explorer ? "IconFolder" : "IconApp");
        var indicator = new Border
        {
            Height = 2, Width = 6, CornerRadius = new CornerRadius(1), VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, -1)
        };
        indicator.SetResourceReference(Border.BackgroundProperty, "Text");
        // The dot has its place below the picture.
        var imageArea = new Grid { Margin = new Thickness(0, 0, 0, 3) };
        imageArea.Children.Add(artwork);
        var contents = new Grid { IsHitTestVisible = false };
        contents.Children.Add(imageArea);
        contents.Children.Add(indicator);
        var tile = CreateButton(entry.Name, "IconApp", (sender, _) => UseEntry(entry.Key, (Button)sender));
        tile.Content = contents;
        var result = new Tile(tile, indicator, imageArea);
        tile.PreviewMouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            ShowWindows(entry.Key, tile, actions: true);
        };
        tile.PreviewMouseDown += (_, e) =>
        {
            // As on the Windows taskbar, the middle button opens another window.
            if (e.ChangedButton != MouseButton.Middle || FindEntry(entry.Key) is not { CanLaunch: true }) return;
            e.Handled = true;
            StopPreview();
            CloseInline();
            LaunchProgram?.Invoke(entry.Key);
        };
        tile.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Apps && (e.Key != Key.F10 || Keyboard.Modifiers != ModifierKeys.Shift)) return;
            e.Handled = true;
            ShowWindows(entry.Key, tile, actions: true);
        };
        WatchLabel(tile, entry.Key);
        EnableReorder(tile, entry.Key);
        var scale = new ScaleTransform(1, 1);
        var offset = new TranslateTransform();
        var transform = new TransformGroup();
        transform.Children.Add(scale);
        transform.Children.Add(offset);
        imageArea.RenderTransformOrigin = new Point(.5, 1);
        imageArea.RenderTransform = transform;
        var shift = new TranslateTransform();
        contents.RenderTransform = shift;
        _lens.Add(new(entry.Key, tile, scale, offset, shift));
        return result;
    }

    private void EnsureFixedControls()
    {
        if (_searchButton is null)
        {
            _searchButton = CreateButton("", "IconLauncher", (sender, _) => ToggleLibrary((Button)sender, false));
            _searchButton.Content = new Grid { IsHitTestVisible = false, Children = { new DockArt(trash: false) } };
            CreateTrash();
            _overflowButton = CreateButton("", "IconOverview", (sender, _) => ToggleLibrary((Button)sender, true));
            _taskViewButton = CreateButton("", "PartTaskView", (_, _) => Shell(ShellActions.OpenTaskView()));
            CreateStatus();
            _desktopButton = CreateButton("", "IconApp", (_, _) => Shell(ShellActions.ShowDesktop()));
            var edge = new Border { Width = 2, Height = 18, CornerRadius = new CornerRadius(1) };
            edge.SetResourceReference(Border.BackgroundProperty, "Muted");
            _desktopButton.Content = edge;
            _searchButton.PreviewMouseRightButtonUp += (sender, e) => { e.Handled = true; ShowDockMenu((Button)sender); };
            ((WpfPath)_taskViewButton.Content).SetResourceReference(WpfPath.StrokeProperty, "Text");
            _startDivider = Divider();
            foreach (var control in new[] { _searchButton, _overflowButton, _quickButton!, _clockButton!, _taskViewButton, _trayButton!, _deviceButton!, _desktopButton }) WatchLabel(control);
        }
        AutomationProperties.SetName(_searchButton, Ui.Text("NexShell Start"));
        AutomationProperties.SetName(_trashButton!, Ui.Text("Papierkorb"));
        AutomationProperties.SetName(_overflowButton!, Ui.Text("Weitere Apps"));
        AutomationProperties.SetName(_quickButton!, Ui.Text("System-Schnellzugriffe"));
        AutomationProperties.SetName(_taskViewButton!, Ui.Text("Aufgabenansicht"));
        AutomationProperties.SetName(_trayButton!, Ui.Text("Ausgeblendete Symbole"));
        AutomationProperties.SetName(_deviceButton!, Ui.Text("Geräte auswerfen"));
        AutomationProperties.SetName(_desktopButton!, Ui.Text("Desktop anzeigen"));
        PaintStatus();
        foreach (var button in new[] { _searchButton, _overflowButton!, _taskViewButton!, _desktopButton!, _trashButton! })
        {
            SizeButton(button);
            if (button.Content is Grid { Children: [DockArt art] }) art.Width = art.Height = _layout.Icon;
            if (button.Content is WpfPath glyph) glyph.Width = glyph.Height = Math.Max(15, _layout.Icon * .62);
        }
        _desktopButton!.Width = 16;
        _desktopButton.Margin = new Thickness(2, 0, 0, 0);
        SizeStatus();
    }

    private void SizeButton(Button button)
    {
        button.Width = _layout.Width;
        button.Height = _layout.Height;
        double gap = _layout.Snap(_layout.Gap / 2d);
        button.Margin = new Thickness(gap, 0, gap, 0);
    }

    private async Task SetIcon(Tile tile, Task<ImageSource?> iconTask, int revision)
    {
        var icon = await iconTask;
        if (revision != tile.IconRevision || !Items.Children.Contains(tile.Button)) return;
        tile.Artwork.Children.Clear();
        tile.Artwork.Children.Add(icon is null ? CreateGlyph(tile.IconKey == LocalProgram.Explorer ? "IconFolder" : "IconApp")
            : new Image { Source = icon, Width = _layout.Icon, Height = _layout.Icon, Stretch = Stretch.Uniform });
    }

    private static Border Divider()
    {
        var line = new Border { Width = 1, Height = 32, Margin = new Thickness(5, 0, 5, 0) };
        line.SetResourceReference(Border.BackgroundProperty, "Outline");
        return line;
    }

    private Button CreateButton(string label, string geometry, RoutedEventHandler action)
    {
        var button = new Button
        {
            Width = _layout.Width, Height = _layout.Height, Padding = new Thickness(0),
            Margin = new Thickness(_layout.Gap / 2d, 0, _layout.Gap / 2d, 0),
            Style = (Style)FindResource("DockAppButton"),
            Content = CreateGlyph(geometry), HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        AutomationProperties.SetName(button, label);
        button.Click += action;
        return button;
    }

    private WpfPath CreateGlyph(string geometry)
    {
        var path = new WpfPath
        {
            Stretch = Stretch.Uniform,
            Width = Math.Max(15, _layout.Icon * .62), Height = Math.Max(15, _layout.Icon * .62),
            StrokeThickness = 1.65, StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        GlassParts.SetIcon(path, geometry);
        path.SetResourceReference(WpfPath.StrokeProperty, "Accent");
        return path;
    }

    private int MotionReserve(DockLayout dock) => _animate ? Math.Max(20, (int)Math.Ceiling(Math.Max((dock.IconSize + 14) * dock.HoverZoom / 100d * 1.12,
        DockMagnification.Growth(Math.Max(26, dock.IconSize + 4) + dock.ItemSpacing, dock.HoverZoom / 100d) + 3))) : 0;

    private void StartLens()
    {
        if (_lensRunning || !_animate || _line.Length == 0 || _dragging)
            return;
        _lensRunning = true;
        _lensFrame = Stopwatch.GetTimestamp();
        CompositionTarget.Rendering += LensFrame;
    }

    private LensItem Lens(FrameworkElement element)
    {
        if (_lens.FirstOrDefault(item => ReferenceEquals(item.Slot, element)) is { } known) return known;
        var shift = new TranslateTransform();
        if (element is not Button { Content: FrameworkElement picture })
        {
            element.RenderTransform = shift;
            return new("", element, null, new(), shift);
        }
        if (picture.RenderTransform is TransformGroup { Children: [ScaleTransform scale, TranslateTransform offset, TranslateTransform moved] })
            return new("", element, scale, offset, moved);
        (scale, offset) = (new(1, 1), new());
        picture.RenderTransformOrigin = new Point(.5, .9);
        picture.RenderTransform = new TransformGroup { Children = { scale, offset, shift } };
        return new("", element, scale, offset, shift);
    }

    // Tiles grow around the pointer and push their neighbours aside. The size follows the pointer itself and not each
    // tile on its own: tiles that lag behind pushed both ends of the bar to and fro while the pointer moved.
    private void LensFrame(object? sender, EventArgs e)
    {
        if (!IsVisible || _line.Length == 0 || _dragging)
        {
            StopLens(reset: false);
            return;
        }
        long now = Stopwatch.GetTimestamp();
        double passed = Math.Clamp(Stopwatch.GetElapsedTime(_lensFrame, now).TotalMilliseconds, 1, 40);
        _lensFrame = now;
        double target = _lensHasPointer && !_inlineOpen ? 1 : 0;
        // Coming from outside the lens opens where the pointer is. After that it glides there.
        if (_lensPower <= 0) _lensCentre = _lensPointer;
        _lensPower = Glide(_lensPower, target, 37, .002);
        if (_lensHasPointer) _lensCentre = Glide(_lensCentre, _lensPointer, 14, .1);
        double pitch = _layout.Width + _layout.Gap, strength = _settings.Customization.Dock.HoverZoom / 100d * _lensPower, width = Items.ActualWidth;
        foreach (var item in _line)
        {
            var slot = LayoutInformation.GetLayoutSlot(item.Slot);
            item.Shift.X = (Move(slot.Left) + Move(slot.Right)) / 2;
            if (item.Scale is null) continue;
            // A starting program stays as large as its neighbours and bounces, as long as the pointer is here.
            item.Scale.ScaleX = item.Scale.ScaleY = DockMagnification.Scale(slot.Left, slot.Right, _lensCentre, width, pitch, strength);
        }
        _growth = DockMagnification.Growth(pitch, strength);
        ApplyGrowth();
        PaintMinimized();
        PlaceLabel();
        if (WindowSuction.Moving) Placed?.Invoke();
        if (_lensPower == target && (!_lensHasPointer || _lensCentre == _lensPointer)) StopLens(reset: false);

        double Move(double x) => DockMagnification.Offset(x, _lensCentre, width, pitch, strength);
        double Glide(double from, double to, double time, double near) =>
            Math.Abs(to - from) <= near ? to : from + (to - from) * (1 - Math.Exp(-passed / Theme.Motion(_settings, time)));
    }

    // The bar grows with its tiles. Margin and padding change by the same whole pixels, so nothing else moves.
    private void ApplyGrowth()
    {
        double pixel = _layout.Pixel > 0 ? _layout.Pixel : 1;
        double grown = Math.Round(_growth / pixel) * pixel;
        var layout = _settings.Customization.Dock;
        int shadow = OverlayChrome.Margin(layout.Surface), edge = shadow + MotionReserve(layout);
        bool status = StatusSurface.Visibility == Visibility.Visible;
        Surface.Padding = new Thickness(_layout.Padding + grown, Rim, _layout.Padding + grown, Rim);
        Surface.Margin = new Thickness(edge - grown, edge, status ? 0 : edge - grown, shadow);
        StatusSurface.Margin = new Thickness(StatusGap, edge, edge - grown, shadow);
    }

    // Windows does not always report that the pointer left: after a fast move, or when a window opens in between.
    private readonly DispatcherTimer _lensWatch = new() { Interval = TimeSpan.FromMilliseconds(70) };

    private bool PointerOnBar()
    {
        if (!IsVisible || !_lensHasPointer || PresentationSource.FromVisual(Surface) is null ||
            NativeWindows.PointerPosition is not { } point) return false;
        var place = Surface.PointFromScreen(new Point(point.X, point.Y));
        return place.X >= -1 && place.Y >= -1 && place.X <= Surface.ActualWidth + 1 && place.Y <= Surface.ActualHeight + 1 &&
            NativeWindows.PointerOnWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle);
    }

    private void LeaveLens()
    {
        _lensWatch.Stop();
        _chrome.ResetLight();
        _lensHasPointer = false;
        StartLens();
    }

    private Button[] _restShown = [];
    private bool RestShown => _resting.Select(item => item.Button).SequenceEqual(_restShown);

    // Labels and small menus belong to the tile they come from.
    private void AnchorPanel()
    {
        double width = Row.DesiredSize.Width;
        if (_inlineOpen)
        {
            InlinePanel.Margin = new Thickness(8, 4, 8, 2);
            InlinePanel.HorizontalAlignment = _libraryPanel is null ? HorizontalAlignment.Left : HorizontalAlignment.Center;
            if (_libraryPanel is null && _panelAnchor is { IsVisible: true } anchor)
            {
                InlinePanel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                InlinePanel.Margin = new Thickness(Left(anchor, InlinePanel.DesiredSize.Width - 16, width), 4, 0, 2);
            }
        }
        PlaceLabel();

        double Left(FrameworkElement anchor, double size, double room)
        {
            double centre = anchor.TranslatePoint(new Point(anchor.ActualWidth / 2, 0), Row).X;
            // Near an end the picture stands beside its resting place.
            if (_animate && !_inlineOpen && Items.IsAncestorOf(anchor))
            {
                var slot = LayoutInformation.GetLayoutSlot(anchor);
                double middle = slot.X + slot.Width / 2;
                centre += DockMagnification.Offset(middle, middle, Items.ActualWidth, _layout.Width + _layout.Gap, _settings.Customization.Dock.HoverZoom / 100d);
            }
            return Math.Round(Math.Clamp(centre - size / 2, 8, Math.Max(8, room - size - 8)));
        }
    }

    // Centred above the picture as large as it gets, so the distance is the same for every tile.
    private void PlaceLabel()
    {
        if (HoverLabel.Visibility != Visibility.Visible || _labelTile is not { IsVisible: true, Content: FrameworkElement picture } tile ||
            !LabelLayer.IsAncestorOf(HoverLabel) || PresentationSource.FromVisual(tile) is null) return;
        HoverLabel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double width = HoverLabel.DesiredSize.Width;
        // The window is wider than the Dock. A name at one of its ends may use that room and stays in the middle.
        double first = Stage.TranslatePoint(new Point(), LabelLayer).X + 6, last = Stage.TranslatePoint(new Point(Stage.ActualWidth, 0), LabelLayer).X - 6;
        double centre = picture.TranslatePoint(new Point(picture.ActualWidth / 2, 0), LabelLayer).X;
        double top;
        if (Items.IsAncestorOf(tile))
        {
            var slot = LayoutInformation.GetLayoutSlot(tile);
            double middle = slot.X + slot.Width / 2, pitch = _layout.Width + _layout.Gap;
            double grown = _animate ? DockMagnification.Scale(slot.Left, slot.Right, middle, Items.ActualWidth, pitch, _settings.Customization.Dock.HoverZoom / 100d) - 1 : 0;
            // Programs stand a little higher than the other tiles because of their dot. The final size counts, so that
            // the name does not climb with the picture.
            var lifted = picture is Grid { Children: [Grid area, Border] } ? area : picture;
            double rest = (lifted.ActualHeight - _layout.Icon) / 2, foot = lifted.RenderTransformOrigin.Y * lifted.ActualHeight;
            top = foot - (foot - rest) * (1 + grown);
            for (Visual part = lifted; part != tile && VisualTreeHelper.GetParent(part) is Visual parent; part = parent) top += VisualTreeHelper.GetOffset(part).Y;
            top = tile.TranslatePoint(new Point(0, top), LabelLayer).Y;
        }
        else top = StatusSurface.TranslatePoint(new Point(), LabelLayer).Y;
        double left = Math.Clamp(centre - width / 2, first, Math.Max(first, last - width));
        Canvas.SetLeft(HoverLabel, _layout.Snap(left));
        Canvas.SetTop(HoverLabel, _layout.Snap(top - 5 - DockLabel.Body - DockLabel.Tip));
        HoverLabel.Point(centre - _layout.Snap(left));
        Canvas.SetLeft(LabelGlass, Canvas.GetLeft(HoverLabel));
        Canvas.SetTop(LabelGlass, Canvas.GetTop(HoverLabel));
        (LabelGlass.Width, LabelGlass.Height) = (width, DockLabel.Body);
    }

    private void StopLens(bool reset)
    {
        if (_lensRunning) CompositionTarget.Rendering -= LensFrame;
        _lensRunning = false;
        if (!reset) return;
        _lensHasPointer = false;
        foreach (var item in _line)
        {
            if (item.Scale is not null) item.Scale.ScaleX = item.Scale.ScaleY = 1;
            item.Shift.X = 0;
            item.Offset.BeginAnimation(TranslateTransform.YProperty, null);
        }
        _growth = _lensPower = 0;
        ApplyGrowth();
        PaintMinimized();
    }

    private void UseEntry(string key, Button anchor)
    {
        StopPreview();
        var entry = FindEntry(key);
        if (entry is null)
            return;
        if (entry.Windows.Length > 1)
            ShowWindows(key, anchor, actions: false);
        else if (entry.Windows.SingleOrDefault() is { } window)
        {
            CloseInline();
            // Impatient clicks while an app starts must not put its new window away again.
            if (window.Active && _arrived.TryGetValue(key, out long since) && NativeWindows.ElapsedMilliseconds - since < 1000) return;
            // During a movement the click means the other way, whatever the list still says.
            WindowAction?.Invoke(window, WindowSuction.Heading(window.Handle) ?? window.Active);
        }
        else if (entry.CanLaunch)
        {
            CloseInline();
            LaunchProgram?.Invoke(key);
        }
        else
            Report?.Invoke("Die angeheftete App ist in Windows nicht verfügbar.");
    }

    internal bool IsLaunching(string key) => _launches.ContainsKey(key);

    internal void BeginLaunch(string key)
    {
        if (!_tiles.ContainsKey(key) || FindEntry(key) is not { Windows.Length: 0 }) return;
        _launches[key] = NativeWindows.ElapsedMilliseconds + 10000;
        _launchPulse.Start();
        PaintLaunch(key);
        if (_animate) StartLens();
    }

    private void PaintLaunch(string key)
    {
        if (!_tiles.TryGetValue(key, out var tile)) return;
        tile.Indicator.Visibility = Visibility.Visible;
        tile.Indicator.Opacity = .48;
        AutomationProperties.SetItemStatus(tile.Button, Ui.Text("Wird gestartet …"));
        if (!_animate || _lens.FirstOrDefault(item => item.Key.Equals(key, StringComparison.OrdinalIgnoreCase)) is not { } item ||
            item.Offset.HasAnimatedProperties) return;
        var motion = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
        motion.KeyFrames.Add(new LinearDoubleKeyFrame(0, Time(0)));
        motion.KeyFrames.Add(new EasingDoubleKeyFrame(-19, Time(215),
            new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        motion.KeyFrames.Add(new EasingDoubleKeyFrame(0, Time(410),
            new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        motion.KeyFrames.Add(new EasingDoubleKeyFrame(-3, Time(470), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        motion.KeyFrames.Add(new EasingDoubleKeyFrame(0, Time(555), new QuadraticEase { EasingMode = EasingMode.EaseIn }));
        motion.KeyFrames.Add(new LinearDoubleKeyFrame(0, Time(720)));
        item.Offset.BeginAnimation(TranslateTransform.YProperty, motion);
        KeyTime Time(double duration) => KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(Theme.Motion(_settings, duration)));
    }

    internal void FinishLaunch(string key)
    {
        if (!_launches.Remove(key)) return;
        if (_launches.Count == 0) _launchPulse.Stop();
        if (_tiles.TryGetValue(key, out var tile))
        {
            if (FindEntry(key) is not { Windows.Length: > 0 }) tile.Indicator.Visibility = Visibility.Hidden;
            AutomationProperties.SetItemStatus(tile.Button, "");
        }
        if (_lens.FirstOrDefault(item => item.Key.Equals(key, StringComparison.OrdinalIgnoreCase)) is not { } pose) return;
        double from = pose.Offset.Y;
        pose.Offset.BeginAnimation(TranslateTransform.YProperty, null);
        if (_animate && from < -1)
            pose.Offset.BeginAnimation(TranslateTransform.YProperty, Motion.Curve(from, 0, Theme.Motion(_settings, 155)));
    }

    private void StopLaunches()
    {
        _launchPulse.Stop();
        _launches.Clear();
    }

    private DockEntry? FindEntry(string key) => _entries.FirstOrDefault(entry =>
        StringComparer.OrdinalIgnoreCase.Equals(entry.Key, key));

    private void ShowWindows(string key, Button anchor, bool actions)
    {
        if (FindEntry(key) is not { } entry) return;
        if (_windowGroup == key && _windowActions == actions) { CloseInline(); return; }
        CloseInline(reposition: false);
        _windowGroup = key;
        _windowActions = actions;
        OpenInline(anchor, WindowGroup(entry));
    }

    private FrameworkElement WindowGroup(DockEntry entry)
    {
        _windowGroupData = entry;
        var body = new StackPanel();
        // Fixed heights: Position() adds them up before the content is measured.
        body.Children.Add(new SoftText { Text = entry.Name, FontWeight = FontWeights.SemiBold, FontSize = 14, Height = 28,
            Padding = new Thickness(0, 3, 0, 0), Margin = new Thickness(10, 0, 10, 6), TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis });
        if (entry.Windows.Length == 0)
        {
            var empty = new SoftText { Text = Ui.Text("Keine geöffneten Fenster"), Height = 40, Padding = new Thickness(0, 10, 0, 0),
                Margin = new Thickness(10, 0, 10, 0) };
            empty.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            body.Children.Add(empty);
        }
        foreach (var window in entry.Windows.OrderByDescending(window => window.Active).ThenBy(window => window.Minimized))
        {
            var row = new DockPanel { Height = 40 };
            if (!window.Minimized)
            {
                // The default button template turns into a circle at this size.
                var minimize = new Button { Width = 32, Height = 32, MinHeight = 0, Padding = new Thickness(0), Margin = new Thickness(4, 0, 4, 0),
                    Background = Brushes.Transparent, ToolTip = Ui.Text("Minimieren"),
                    Content = new System.Windows.Shapes.Path { Data = Geometry.Parse("M 0,1 H 11"), Width = 11, Height = 2, StrokeThickness = 1.65,
                        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round } };
                ((System.Windows.Shapes.Path)minimize.Content).SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Text");
                AutomationProperties.SetName(minimize, Ui.Text("Minimieren"));
                minimize.Click += (_, _) => Act(window, true);
                DockPanel.SetDock(minimize, System.Windows.Controls.Dock.Right);
                row.Children.Add(minimize);
            }
            string? state = window.Active ? Ui.Text("aktiv") : window.Minimized ? Ui.Text("minimiert") : null;
            var restore = MenuRow(window.Title, "IconApp", () => Act(window, false), 40, state);
            row.Children.Add(restore);
            body.Children.Add(row);
        }
        if (_windowActions)
        {
            var actions = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            if (entry.CanLaunch)
                actions.Children.Add(MenuRow(Ui.Text(entry.Windows.Length == 0 ? "App starten" : "Neues Fenster"), "IconPlus", () => { CloseInline(); LaunchProgram?.Invoke(entry.Key); }));
            if (CanPin(entry))
                actions.Children.Add(MenuRow(Ui.Text(entry.Pin is null ? "Anpinnen" : "Vom Dock lösen"), entry.Pin is null ? "IconPin" : "IconUnpin",
                    () => { CloseInline(); TogglePin?.Invoke(entry.Pin ?? entry.Key); }));
            if (entry.Windows.Length > 0)
                actions.Children.Add(MenuRow(Ui.Text(entry.Windows.Length == 1 ? "Fenster schließen" : "Alle Fenster schließen"), "IconClose", () =>
                {
                    var open = FindEntry(entry.Key)?.Windows ?? [];
                    CloseInline();
                    foreach (var window in open) CloseWindow?.Invoke(window);
                }));
            body.Children.Add(actions);
        }
        return new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };

        void Act(TrackedWindow window, bool minimize)
        {
            var current = FindEntry(entry.Key)?.Windows.FirstOrDefault(candidate => candidate.Handle == window.Handle && candidate.ProcessId == window.ProcessId);
            CloseInline();
            if (current is not null) WindowAction?.Invoke(current, minimize && !current.Minimized);
        }
    }

    private static bool CanPin(DockEntry entry) => entry.Key != LocalProgram.Explorer && (entry.Pin is not null || entry.CanLaunch);
    private static int WindowActionCount(DockEntry entry) => (entry.CanLaunch ? 1 : 0) + (CanPin(entry) ? 1 : 0) + (entry.Windows.Length > 0 ? 1 : 0);

    private static Button MenuRow(string title, string glyph, Action click, double height = 36, string? state = null)
    {
        var content = new DockPanel();
        var icon = InterfaceIcon.Create(glyph, 16);
        icon.Margin = new Thickness(0, 0, 12, 0);
        DockPanel.SetDock(icon, System.Windows.Controls.Dock.Left);
        content.Children.Add(icon);
        if (state is not null)
        {
            var detail = new SoftText { Text = state, FontSize = 12, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            detail.Opacity = .85;
            DockPanel.SetDock(detail, System.Windows.Controls.Dock.Right);
            content.Children.Add(detail);
        }
        content.Children.Add(new SoftText { Text = title, VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis });
        var button = InlineButton(state is null ? title : title + " · " + state, click, content, localized: true);
        button.Height = height;
        button.Padding = new Thickness(10, 0, 10, 0);
        button.FontSize = 13;
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        return button;
    }

    private void RefreshInlineWindows()
    {
        if (_windowGroup is not { } key) return;
        if (FindEntry(key) is not { } current || !_entries.Any(entry => entry.Key == key && (_settings.Customization.Dock.ShowRunning || entry.Pin is not null || entry.Key == LocalProgram.Explorer)))
        {
            CloseInline(reposition: false);
            return;
        }
        if (_windowGroupData is { } result && current.Name == result.Name && current.Pin == result.Pin
            && current.Windows.SequenceEqual(result.Windows)) return;
        InlineContent.Content = WindowGroup(current);
    }

    // Keep the realized tiles in the collapsed panel. Moving Start to another
    // display must detach the old content before it joins the new visual tree.
    internal void ReleaseLibrary()
    {
        if (_libraryPanel is not null) return;
        _keepLibrary = false;
        if (InlinePanel.Visibility == Visibility.Collapsed && InlineContent.Content is AppLibrary)
            InlineContent.Content = null;
    }

    internal bool PrepareLibrary(AppLibrary library)
    {
        if (_inlineOpen || InlinePanel.Visibility != Visibility.Collapsed || InlineContent.Content is not null) return false;
        _keepLibrary = true;
        InlineContent.Content = library;
        var size = new Size(750, 664);
        InlineContent.Measure(size);
        InlineContent.Arrange(new Rect(size));
        library.Prepared = true;
        return true;
    }

    private bool _keepLibrary;

    internal bool PresentLibrary(AppLibrary library, bool overflow)
    {
        if (_suspended || _searchButton is null) return false;
        if (_libraryPanel != library)
        {
            Expand();
            CloseInline(reposition: false);
            _libraryPanel = library;
            OpenInline(overflow && _layout.Overflow ? _overflowButton ?? _searchButton : _searchButton, library);
            SetKeyboardMode(true);
        }
        library.FocusSearch(overflow);
        return true;
    }

    internal void DismissPanel() => CloseInline();

    internal void DismissLibrary()
    {
        if (_libraryPanel is not null) DismissPanel();
    }

    private void ToggleLibrary(Button anchor, bool overflow)
    {
        if (_libraryPanel is not null && ReferenceEquals(_panelAnchor, anchor)) CloseInline();
        else OpenLibrary?.Invoke(overflow);
    }

    private void ShowUtilities(Button anchor)
    {
        if (_utilities is not null) { CloseInline(); return; }
        if (_display is null) return;
        CloseInline(reposition: false);
        _utilities = new DockUtilities(_display, _outputAudio, page => { CloseInline(); OpenSystemPage?.Invoke(page); },
            () =>
            {
                CloseInline();
                Dispatcher.BeginInvoke(DispatcherPriority.Input, () => OpenSettings?.Invoke());
            }, _animate ? Theme.Motion(_settings, 145) : 0);
        _utilities.MediaRequested += action => MediaRequested?.Invoke(action);
        _utilities.FocusRequested += () => FocusRequested?.Invoke();
        _utilities.SetMedia(_playing);
        _utilities.SetFocus(_focusActive);
        OpenInline(anchor, _utilities);
        SetKeyboardMode(true);
    }

    private void Shell(bool accepted)
    {
        CloseInline();
        if (!accepted) Report?.Invoke("Windows hat die Aktion gerade nicht angenommen.");
    }

    private async Task OpenTray()
    {
        CloseInline();
        if (!await ShellActions.OpenTray()) Report?.Invoke("Windows hat die ausgeblendeten Symbole gerade nicht geöffnet.");
    }

    private void ShowDevices(Button anchor)
    {
        if (_devicePanel is not null) { CloseInline(); return; }
        CloseInline(reposition: false);
        _devicePanel = new DockDevices(_devices, _animate ? Theme.Motion(_settings, 145) : 0, _ => CloseInline());
        _devicePanel.SizeChanged += (_, _) => { if (_devicePanel is not null) Position(); };
        OpenInline(anchor, _devicePanel);
    }

    private void ShowDockMenu(Button anchor)
    {
        var rows = new List<(string, string, Action)>
        {
            ("Task-Manager", "IconPulse", () => Shell(ShellActions.OpenTaskManager())),
            ("Windows-Einstellungen", "IconSettings", () => OpenSystemPage?.Invoke(SystemPage.Home)),
            ("Aufgabenansicht", "IconOverview", () => Shell(ShellActions.OpenTaskView())),
            ("Desktop anzeigen", "IconDisplay", () => Shell(ShellActions.ShowDesktop())),
            ("Dock-Einstellungen", "IconDock", () => OpenDockSettings?.Invoke())
        };
        if (_settings.ReplaceTaskbar) rows.Add(("Windows-Taskleiste wiederherstellen", "IconRefresh", () => RestoreTaskbar?.Invoke()));
        ShowMenu(anchor, rows);
    }

    private void ShowClockMenu(Button anchor) => ShowMenu(anchor,
    [
        ("Datum und Uhrzeit einstellen", "IconClock", () => OpenSystemPage?.Invoke(SystemPage.DateTime)),
        ("Benachrichtigungen einstellen", "IconBell", () => OpenSystemPage?.Invoke(SystemPage.Notifications))
    ]);

    private void ShowMenu(Button anchor, IEnumerable<(string Label, string Icon, Action Run)> rows)
    {
        CloseInline(reposition: false);
        var body = new StackPanel { Width = 280 };
        foreach (var row in rows)
            body.Children.Add(MenuRow(Ui.Text(row.Label), row.Icon, () => { CloseInline(); row.Run(); }));
        OpenInline(anchor, body);
    }

    // A program that waits for the user gets a warm indicator and one bounce, no endless blinking.
    private void PaintAttention(DockEntry entry, Tile tile)
    {
        bool waiting = entry.Windows.Any(window => _attention.Contains(window.Handle));
        tile.Indicator.SetResourceReference(Border.BackgroundProperty, waiting ? "Warning" : "Text");
        AutomationProperties.SetItemStatus(tile.Button, waiting ? Ui.Text("Braucht deine Aufmerksamkeit") : "");
        if (!waiting) { _alerted.Remove(entry.Key); return; }
        tile.Indicator.Width = Math.Max(10, tile.Indicator.Width);
        tile.Indicator.Opacity = 1;
        if (!_alerted.Add(entry.Key) || !_animate || _launches.ContainsKey(entry.Key) ||
            _lens.FirstOrDefault(item => item.Key.Equals(entry.Key, StringComparison.OrdinalIgnoreCase)) is not { } pose) return;
        var bounce = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        foreach (var (time, value) in new[] { (0, 0d), (190, -14), (380, 0), (520, -6), (660, 0) })
            bounce.KeyFrames.Add(new EasingDoubleKeyFrame(value, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(Theme.Motion(_settings, time))),
                new QuadraticEase { EasingMode = value < 0 ? EasingMode.EaseOut : EasingMode.EaseIn }));
        pose.Offset.BeginAnimation(TranslateTransform.YProperty, bounce);
    }

    private void OpenInline(Button anchor, FrameworkElement content)
    {
        OpeningPanel?.Invoke();
        StopPreview();
        ClearLabel(now: true);
        _collapse.Stop();
        _panelAnchor = anchor;
        anchor.SetResourceReference(Control.ForegroundProperty, "Accent");
        _keepLibrary = content is AppLibrary;
        InlineContent.Content = content;
        _inlineChrome.Hold(InlinePanel);
        _inlineChrome.Pieces = _utilities is { } separate ? () => separate.Pieces : null;
        InlinePanel.Padding = _utilities is null ? new Thickness(14, 11, 14, 11) : default;
        _inlineChrome.Apply(InlinePanel, InlineMaterial, InlineDensity);
        _inlineLeaving++;
        _inlineOpen = true;
        InlinePanel.IsHitTestVisible = true;
        InlinePanel.Visibility = Visibility.Visible;
        // The tiles sink back softly instead of jumping when a menu opens.
        StartLens();
        WatchDismiss(true);
        Settle(Position);
        _inlineChrome.PresentBackdrop();
        // As on the Mac a menu stands almost at once, large panels come up softly. A menu waits four pictures for its
        // glass, or it would be grey first.
        bool menu = _utilities is null && _libraryPanel is null;
        _inlineChrome.Fade(InlinePanel, true, _animate ? Theme.Motion(_settings, menu ? 80 : 145) : 0,
            pictures: menu ? 4 : _libraryPanel is { } start && !_libraryDrawn ? (start.Prepared ? 3 : 4) : 2);
        // All its icons are new to the renderer the first time. Two pictures were too few, and an empty sheet of glass showed.
        _libraryDrawn |= _libraryPanel is not null;
    }

    private bool _inlineOpen;
    protected override bool EscapeDismisses => _inlineOpen;
    private int _inlineLeaving;

    private GlassDensity InlineDensity => _utilities is null ? GlassDensity.Launcher : GlassDensity.Controls;
    private SurfaceStyle InlineMaterial => new()
    {
        Material = SurfaceMaterial.Glass, Opacity = _settings.Customization.Dock.Surface.Opacity,
        Radius = 28, BorderWidth = 1
    };

    private void CloseInline(bool reposition = true)
    {
        if (!_inlineOpen) return;
        _inlineOpen = false;
        InlinePanel.IsHitTestVisible = false;
        WatchDismiss(false);
        _panelAnchor?.ClearValue(Control.ForegroundProperty);
        _panelAnchor = null;
        if (_utilities is not null)
        {
            _utilities.Dispose();
            SetKeyboardMode(false);
        }
        _utilities = null;
        _devicePanel = null;
        _windowGroup = null;
        _windowGroupData = null;
        int leaving = ++_inlineLeaving;
        _inlineChrome.Fade(InlinePanel, false, _animate && reposition ? Theme.Motion(_settings, 115) : 0, () =>
        {
            if (leaving != _inlineLeaving) return;
            InlinePanel.Visibility = Visibility.Collapsed;
            if (!_keepLibrary || IsClosing) InlineContent.Content = null;
            if (reposition && !IsClosing) Position();
        });
        if (_libraryPanel is { } library)
        {
            _libraryPanel = null;
            SetKeyboardMode(false);
            LibraryClosed?.Invoke(library);
        }
        if (reposition)
        {
            RefreshAfterInteraction();
            QueueCollapse();
        }
    }

    private void WatchLabel(Button button, string? app = null, Resting? rest = null)
    {
        button.MouseEnter += (_, _) =>
        {
            if (_inlineOpen || _dragging) return;
            _hoverButton = button;
            _hoverKey = app;
            _hoverRest = rest;
            if (_settings.DockPreviews && HoverWindows.Length > 0)
            {
                // From one preview to the next the way is short, as on the Windows taskbar.
                bool open = _preview is not null;
                if (_previewTile != button) StopPreview();
                _previewUnavailable = false;
                _previewDeadline = NativeWindows.ElapsedMilliseconds + (open ? 90 : PreviewHoverMilliseconds);
                _previewPulse.Start();
            }
            else StopPreview();
            RefreshLabel();
        };
        button.MouseLeave += (_, _) =>
        {
            if (ReferenceEquals(_hoverButton, button)) ClearLabel();
        };
    }

    /// <summary>The windows of the tile below the pointer: all of a program, or the one that rests behind the line.</summary>
    private TrackedWindow[] HoverWindows => _hoverRest is { } rest ? _resting.Contains(rest) ? [rest.Window] : []
        : _hoverKey is { } key ? FindEntry(key)?.Windows ?? [] : [];

    private DockEntry? HoverEntry => _hoverRest is { } rest
        ? _entries.FirstOrDefault(entry => entry.Windows.Any(window => window.Handle == rest.Window.Handle && window.ProcessId == rest.Window.ProcessId))
        : _hoverKey is { } key ? FindEntry(key) : null;

    private bool CanShowLabel => _hoverButton is not null && _preview is null &&
        (!_settings.DockPreviews || _previewUnavailable || HoverWindows.Length == 0);

    private void RefreshLabel()
    {
        if (_hoverButton is null || InlinePanel.Visibility == Visibility.Visible || _dragging) return;
        if (!CanShowLabel)
        {
            HoverLabel.Leave(now: true);
            return;
        }
        var entry = _hoverKey is { } key ? FindEntry(key) : null;
        string text = entry?.Name ?? (AutomationProperties.GetHelpText(_hoverButton) is { Length: > 0 } status ? status : AutomationProperties.GetName(_hoverButton));
        if (text.Length == 0) { HoverLabel.Leave(now: true); return; }
        _labelTile = _hoverButton;
        HoverLabel.Show(text, _animate ? Theme.Motion(_settings, 120) : 0);
        PlaceLabel();
    }

    private void UpdatePreview()
    {
        bool down = NativeWindows.PointerButtonDown;
        long now = NativeWindows.ElapsedMilliseconds;
        if (_preview is not null)
        {
            bool onTile = _hoverButton is { IsMouseOver: true } && _hoverButton == _previewTile;
            bool inside = _preview.PointerInside || onTile;
            var current = _previewWindows();
            bool sourceChanged = !_previewSources.Select(PreviewIdentity).SequenceEqual(current.Select(PreviewIdentity));
            if (inside) _previewDeadline = now + 275;
            if (NativeWindows.EscapeDown || NativeWindows.ForegroundWindow != _previewForeground ||
                down && !_previewPointerDown && !inside || now >= _previewDeadline || sourceChanged)
            {
                StopPreview();
                RefreshLabel();
                if (sourceChanged && onTile && HoverWindows.Length > 0)
                {
                    _previewDeadline = now + PreviewHoverMilliseconds;
                    _previewPulse.Start();
                }
            }
            else _preview.Retitle(current);
            _previewPointerDown = down;
            return;
        }

        if (_suspended || _dragging || !_settings.DockPreviews || _inlineOpen ||
            _hoverButton is not { IsMouseOver: true } button || _display is not { } display ||
            HoverWindows is not { Length: > 0 } windows || HoverEntry is not { } candidate)
        {
            StopPreview();
            return;
        }
        if (now < _previewDeadline || down || windows.Any(window => WindowSuction.Busy(window.Handle))) return;

        _previewForeground = NativeWindows.ForegroundWindow;
        _previewPointerDown = down;
        var sources = windows.OrderByDescending(window => window.Active).ThenBy(window => window.Minimized).ToArray();
        _preview = DockPreviewHost.Open(this, button, Surface, display, sources, _icons, candidate,
            source =>
            {
                StopPreview();
                WindowAction?.Invoke(source, false);
            }, source =>
            {
                StopPreview();
                if (!WindowTracker.RequestClose(source) && WindowTracker.IsCurrent(source)) Report?.Invoke("Das Fenster konnte nicht geschlossen werden.");
            });
        if (_preview is null)
        {
            StopPreview();
            _previewUnavailable = true;
            RefreshLabel();
            return;
        }
        _previewTile = button;
        _previewSources = windows;
        var (rest, app) = (_hoverRest, _hoverKey);
        _previewWindows = () => rest is not null ? _resting.Contains(rest) ? [rest.Window] : [] : app is not null ? FindEntry(app)?.Windows ?? [] : [];
        HoverLabel.Leave(now: true);
        _collapse.Stop();
        _previewDeadline = now + 275;
    }

    // Many programs change their title all the time. That is no reason to close the preview.
    private static (nint Handle, uint ProcessId, bool Minimized) PreviewIdentity(TrackedWindow source) =>
        (source.Handle, source.ProcessId, source.Minimized);

    private void StopPreview()
    {
        _previewPulse.Stop();
        if (_preview is null) return;
        _preview.Dispose();
        _preview = null;
        _previewTile = null;
        _previewSources = [];
        _previewWindows = () => [];
        QueueCollapse();
    }

    private void ClearLabel(bool now = false)
    {
        _hoverButton = null;
        _hoverKey = null;
        _hoverRest = null;
        HoverLabel.Leave(now);
    }

    private static Button InlineButton(string label, Action click, object? content = null, bool localized = false)
    {
        string name = localized ? label : Ui.Text(label);
        var button = new Button { Content = content ?? name, MinHeight = 28, Padding = new Thickness(10, 3, 10, 3), FontSize = 13 };
        button.SetResourceReference(StyleProperty, "MenuRow");
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => click();
        return button;
    }

    private void EnableReorder(Button button, string key)
    {
        button.AllowDrop = true;
        button.PreviewMouseLeftButtonDown += (_, e) => _dragStart = e.GetPosition(this);
        button.PreviewMouseLeftButtonUp += (_, _) => _dragStart = null;
        button.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragging || _dragStart is not Point start || !button.IsMouseCaptured || FindEntry(key)?.Pin is not { } pin)
                return;
            var position = e.GetPosition(this);
            if (Math.Abs(position.X - start.X) < SystemParameters.MinimumHorizontalDragDistance
                && Math.Abs(position.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;
            _dragStart = null;
            _dragging = true;
            StopPreview();
            CloseInline(reposition: false);
            ClearLabel(now: true);
            button.ReleaseMouseCapture();
            try { DragDrop.DoDragDrop(button, new DataObject(PinFormat, pin), DragDropEffects.Move); }
            finally
            {
                _dragging = false;
                Dispatcher.BeginInvoke(DispatcherPriority.Background, RefreshAfterInteraction);
                QueueCollapse();
            }
        };
        button.DragOver += (_, e) =>
        {
            e.Effects = _dragging && e.Data.GetDataPresent(PinFormat) ? DragDropEffects.Move : DragDropEffects.None;
            if (e.Effects == DragDropEffects.Move)
                button.SetResourceReference(Control.BorderBrushProperty, "Accent");
            e.Handled = true;
        };
        button.DragLeave += (_, _) => button.ClearValue(Control.BorderBrushProperty);
        button.Drop += (_, e) =>
        {
            button.ClearValue(Control.BorderBrushProperty);
            if (_dragging && e.Data.GetData(PinFormat) is string source && FindEntry(key)?.Pin is { } target)
            {
                bool after = e.GetPosition(button).X >= button.ActualWidth / 2;
                Dispatcher.BeginInvoke(() => MovePin?.Invoke(source, target, after));
            }
            e.Handled = true;
        };
    }

    private void RefreshAfterInteraction()
    {
        if (_suspended || _display is null || _icons is null)
            return;
        bool reload = _reloadAfterInteraction;
        _reloadAfterInteraction = false;
        Settle(() => Update(_display, _settings, _entries, _animate, false, _icons, reload));
    }

    protected override void OnEffectiveDpiChanged()
    {
        StopPreview();
        RefreshAfterInteraction();
    }

    protected override void OnClosed(EventArgs e)
    {
        _suspended = true;
        foreach (var item in _resting) item.Release();
        _resting.Clear();
        CompositionTarget.Rendering -= FadeRest;
        _restSheet?.Dispose();
        _restSheet = null;
        _statusChrome.Dispose();
        _labelGlass.Dispose();
        if (_status is not null) _status.Changed -= PaintStatus;
        _status = null;
        StopLaunches();
        StopLens(reset: true);
        _chrome.Dispose();
        _reveal.Stop();
        _collapse.Stop();
        _clock.Stop();
        StopPreview();
        CloseInline(reposition: false);
        _inlineChrome.Dispose();
        base.OnClosed(e);
    }
}
