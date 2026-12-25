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

public partial class DockWindow : OverlayWindow
{
    private sealed record Tile(Button Button, Border Indicator, TextBlock Count, Grid Artwork)
    {
        public int IconRevision { get; set; }
        public string? IconKey { get; set; }
    }
    private readonly record struct Metrics(int Icon, int Gap, int Padding, bool System, bool Clock, bool Overflow,
        bool TaskView, bool Tray, bool Devices, bool Desktop, bool Seconds)
    {
        public int Width => Math.Max(36, Icon + 18);
        public int Height => Math.Max(40, Icon + 22);
    }
    private const string PinFormat = "NexShell.SmartDock.Pin";
    private readonly Dictionary<string, Tile> _tiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _collapse = new() { Interval = TimeSpan.FromMilliseconds(650) };
    private readonly DispatcherTimer _reveal = new();
    private readonly DispatcherTimer _clock = new(DispatcherPriority.Background);
    private readonly TextBlock _time = new() { FontSize = 15, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center };
    private readonly TextBlock _date = new() { FontSize = 11, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.NoWrap };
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
    private Button? _searchButton;
    private Button? _overflowButton;
    private Button? _quickButton;
    private Button? _clockButton;
    private Button? _taskViewButton;
    private Button? _trayButton;
    private Button? _deviceButton;
    private Button? _desktopButton;
    private readonly StackPanel _statusIcons = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
    private SystemStatus? _status;
    private RemovableDevice[] _devices = [];
    private DockDevices? _devicePanel;
    private IReadOnlySet<nint> _attention = new HashSet<nint>();
    private readonly HashSet<string> _alerted = new(StringComparer.OrdinalIgnoreCase);
    private Border? _startDivider;
    private Border? _endDivider;
    private Button? _panelAnchor;
    private string? _windowGroup;
    private DockEntry? _windowGroupData;
    private bool _windowActions;
    private string? _hoverKey;
    private Button? _hoverButton;
    private DockPreviewHost? _preview;
    private string? _previewKey;
    private const int PreviewHoverMilliseconds = 600;
    private bool _previewUnavailable;
    private TrackedWindow[] _previewSources = [];
    private long _previewDeadline;
    private nint _previewForeground;
    private bool _previewPointerDown;
    private readonly DispatcherTimer _previewPulse = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly OverlayChrome _inlineChrome = new();
    private readonly OverlayChrome _hintChrome = new();
    private readonly OverlayChrome _chrome = new();
    private Metrics _layout;
    private bool? _wasSmall;
    private readonly List<LensItem> _lens = [];
    private sealed record LensItem(string Key, Button Slot, ScaleTransform Scale, TranslateTransform Offset);
    private readonly Dictionary<string, long> _launches = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _launchHoverLocks = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _launchPulse = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
    private Point _launchPointer;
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
            return (int)Math.Ceiling((_layout.Height + 2 * layout.Padding + 2 * layout.Surface.BorderWidth +
                OverlayChrome.Margin(layout.Surface) + 10) * VisualTreeHelper.GetDpi(this).DpiScaleY * _settings.DockScale / 100d);
        }
    }

    internal DockWindow(OutputAudio outputAudio)
    {
        _outputAudio = outputAudio;
        InitializeComponent();
        _chrome.TrackBackdrop(Surface, this);
        _inlineChrome.TrackBackdrop(InlinePanel, this);
        _hintChrome.TrackBackdrop(HoverLabel, this);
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
            if (!IsMouseOver && !_dragging && _preview is null && InlinePanel.Visibility != Visibility.Visible)
            {
                _expanded = false;
                Position();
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
            if (_launchHoverLocks.Count > 0 && (e.GetPosition(this) - _launchPointer).Length > 3)
                _launchHoverLocks.Clear();
            _lensHasPointer = true;
            _lensPointer = e.GetPosition(Items).X;
            StartLens();
        };
        Surface.MouseLeave += (_, _) =>
        {
            _chrome.ResetLight();
            _lensHasPointer = false;
            StartLens();
        };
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
        if (_dragging || InlinePanel.Visibility != Visibility.Visible) return false;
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
        _chrome.TransitionMs = _inlineChrome.TransitionMs = animate ? Theme.Motion(settings, 115) : 0;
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
        _hintChrome.Apply(HoverLabel, dock.Surface with { Radius = 15, Shadow = 0 }, GlassDensity.Hint);
        _inlineChrome.Apply(InlinePanel, InlineMaterial, InlineDensity);
        if (_collapse.Interval.TotalMilliseconds != dock.CollapseDelay)
            _collapse.Interval = TimeSpan.FromMilliseconds(dock.CollapseDelay);
        var candidates = entries.Where(entry => dock.ShowRunning || entry.Pin is not null || entry.Key == LocalProgram.Explorer).ToArray();
        var metrics = new Metrics(dock.IconSize, dock.ItemSpacing, dock.Padding, dock.ShowSystem, dock.ShowClock, false,
            dock.ShowTaskView, dock.ShowTray && ReplacesTaskbar, dock.ShowDevices && _devices.Length > 0, dock.ShowDesktop, dock.ShowSeconds);
        int extras = (metrics.TaskView ? 1 : 0) + (metrics.Tray ? 1 : 0) + (metrics.Devices ? 1 : 0)
            + (_playing is not null ? 1 : 0);
        double width = display.WorkArea.Width / VisualTreeHelper.GetDpi(this).DpiScaleX / (settings.DockScale / 100d);
        int visible = DockCapacity.Fit(width, candidates.Length, metrics.Width + metrics.Gap,
            (dock.ShowClock ? ClockWidth(dock) : 0) + (dock.ShowSystem ? 92 + metrics.Gap : 0)
            + extras * (metrics.Width + metrics.Gap) + (dock.ShowDesktop ? 18 : 0)
            + metrics.Padding * 2 + metrics.Width + metrics.Gap + (dock.ShowSystem || dock.ShowClock ? 22 : 11)
            + OverlayChrome.Margin(dock.Surface) * 2 + dock.Surface.BorderWidth * 2 + MotionReserve(dock) * 2 + 20);
        metrics = metrics with { Overflow = visible < candidates.Length };
        var shown = candidates.Take(visible).ToArray();
        if (reloadIcons || _languageRevision != Ui.Revision || _layout != metrics || !_shown.Select(e => (e.Key, e.Name, e.Pin)).SequenceEqual(shown.Select(e => (e.Key, e.Name, e.Pin))))
        {
            if (_dragging || InlinePanel.Visibility == Visibility.Visible)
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
                ? (entry.Active ? dock.IndicatorSize + 2 : dock.IndicatorSize) : entry.Active ? 18 : 6;
            tile.Indicator.Opacity = entry.Active ? 1 : 0.6;
            tile.Count.Text = entry.Windows.Length > 1 ? entry.Windows.Length.ToString(CultureInfo.CurrentCulture) : "";
            string description = entry.Windows.Length == 0 ? entry.Name
                : entry.Name + " · " + Ui.Format("{0} Fenster", entry.Windows.Length) + (entry.Active ? " · " + Ui.Text("aktiv") : "");
            PaintAttention(entry, tile);
            if (entry.Active || ReferenceEquals(_panelAnchor, tile.Button)) tile.Button.SetResourceReference(Control.BackgroundProperty, "AccentFill");
            else tile.Button.ClearValue(Control.BackgroundProperty);
            AutomationProperties.SetName(tile.Button, description);
            if (entry.Windows.Length > 0) FinishLaunch(entry.Key);
            else if (_launches.ContainsKey(entry.Key)) PaintLaunch(entry.Key);

        }
        RefreshInlineWindows();
        RefreshLabel();
        if (!_animate) StopLens(reset: true);
        Position();
        _chrome.PresentBackdrop();
        _inlineChrome.PrepareBackdrop();
    }

    internal void Suspend()
    {
        _suspended = true;
        StopLaunches();
        _chrome.Dispose();
        _hintChrome.Dispose();
        StopLens(reset: true);
        _collapse.Stop();
        _reveal.Stop();
        _clock.Stop();
        CloseInline(reposition: false);
        _inlineChrome.Dispose();
        StopPreview();
        ClearLabel();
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
        Surface.Margin = new Thickness(shadow + reserve, shadow + reserve, shadow + reserve, shadow);
        if (small) StopLens(reset: true);
        Surface.Visibility = small ? Visibility.Collapsed : Visibility.Visible;
        Reveal.Visibility = small ? Visibility.Visible : Visibility.Collapsed;
        double scale = _settings.DockScale / 100d;
        var shown = small ? (FrameworkElement)Reveal : Surface;
        if (small)
        {
            CloseInline(reposition: false);
            ClearLabel();
        }
        var align = layout.Alignment switch
        {
            OverlayAlignment.Left => HorizontalAlignment.Left, OverlayAlignment.Right => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center
        };
        Surface.HorizontalAlignment = InlinePanel.HorizontalAlignment = HoverLabel.HorizontalAlignment = align;
        var dpiScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double available = _display.WorkArea.Width / (dpiScale * scale);
        bool library = _libraryPanel is not null;
        bool utilities = _utilities is not null;
        InlinePanel.MaxWidth = Math.Min(library ? 652 : 420, Math.Max(100, available - 16));
        InlinePanel.MaxHeight = Math.Max(100, Math.Min(library ? 680 : utilities ? 560 : 320, _display.WorkArea.Height / (dpiScale * scale) - 115));
        int width = library ? 636 : utilities ? 420 : _windowGroup is not null || _devicePanel is not null ? 340 : 0;
        int height = library ? 656 : utilities ? 0 : _windowGroupData is { } group
            ? 60 + 40 * Math.Max(1, group.Windows.Length) + (_windowActions ? 8 + 36 * WindowActionCount(group) : 0) : 0;
        InlinePanel.Width = width > 0 ? Math.Min(width, InlinePanel.MaxWidth) : double.NaN;
        InlinePanel.Height = height > 0 ? Math.Min(height, InlinePanel.MaxHeight) : double.NaN;
        _libraryPanel?.UpdateViewport(InlinePanel.Height);
        if (_utilities is not null)
            _utilities.MaxHeight = InlinePanel.MaxHeight - InlinePanel.Padding.Top - InlinePanel.Padding.Bottom - 2 * InlinePanel.BorderThickness.Top;
        Surface.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        HoverLabel.Visibility = small || InlinePanel.Visibility == Visibility.Visible ? Visibility.Collapsed
            : CanShowLabel ? Visibility.Visible : Visibility.Hidden;
        if (!small) HoverLabel.MaxWidth = Math.Max(40, Math.Min(360, Surface.DesiredSize.Width - 16));
        DockFrame.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = DockFrame.DesiredSize;
        var placement = _display;
        if (ReplacesTaskbar && _display.Bounds is { Height: > 0 } bounds)
        {
            var work = placement.WorkArea;
            placement = placement with { WorkArea = work with { Height = bounds.Y + bounds.Height - work.Y } };
        }
        Present(placement, size.Width * scale, (size.Height + (_utilities?.Reserve ?? 0)) * scale, OverlayEdge.Bottom,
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
        if (small || !layout.ShowClock)
            _clock.Stop();
        else if (!_clock.IsEnabled)
            RefreshClock();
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
        Position();
        _collapse.Stop();
        QueueCollapse();
    }

    private void QueueCollapse()
    {
        if (_suspended || !_settings.DockAutoHide || !_expanded || _dragging || _preview is not null || InlinePanel.Visibility == Visibility.Visible)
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
        Surface.Padding = new Thickness(_layout.Padding, Math.Max(5, _layout.Padding - 1), _layout.Padding, Math.Max(5, _layout.Padding - 1));
        var desiredKeys = shown.Select(entry => entry.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var key in _tiles.Keys.Where(key => !desiredKeys.Contains(key)).ToArray())
        {
            if (_hoverKey == key) { StopPreview(); ClearLabel(); }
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
                glyph.Width = glyph.Height = Math.Max(15, _layout.Icon * .75);
            else if (tile.Artwork.Children[0] is Image image)
                image.Width = image.Height = _layout.Icon;
            children.Add(tile.Button);
        }

        if (_layout.Overflow) children.Add(_overflowButton!);
        if (_layout.System || _layout.Clock || _layout.Tray || _layout.Devices || _layout.Desktop || _playing is not null) children.Add(_endDivider!);
        if (_layout.Tray) children.Add(_trayButton!);
        if (_layout.Devices) children.Add(_deviceButton!);
        if (_playing is not null) children.Add(_mediaButton!);
        if (_layout.System) children.Add(_quickButton!);
        if (_layout.Clock) children.Add(_clockButton!);
        if (_layout.Desktop) children.Add(_desktopButton!);
        var desired = children.ToHashSet();
        for (int i = Items.Children.Count - 1; i >= 0; i--)
            if (!desired.Contains(Items.Children[i])) Items.Children.RemoveAt(i);

        // Only app tiles move around the fixed Start and Control Center controls.
        for (int i = 0; i < children.Count; i++)
        {
            var child = children[i];
            if (i < Items.Children.Count && ReferenceEquals(Items.Children[i], child)) continue;
            if (Items.Children.Contains(child)) Items.Children.Remove(child);
            Items.Children.Insert(i, child);
        }
        foreach (var entry in shown)
        {
            var tile = _tiles[entry.Key];
            string? iconKey = entry.CanLaunch ? entry.Key : entry.Executable;
            if (iconKey is null || _icons is null || !reloadIcons && tile.IconKey == iconKey) continue;
            tile.IconKey = iconKey;
            _ = SetIcon(tile, _icons.Get(iconKey, entry.Executable), ++tile.IconRevision);
        }
        if (_layout.Clock) RefreshClock();
        _lensHasPointer = Surface.IsMouseOver;
        if (_lensHasPointer) _lensPointer = Mouse.GetPosition(Items).X;
        StartLens();
    }

    private Tile CreateTile(DockEntry entry)
    {
        var artwork = CreateGlyph(entry.Key == LocalProgram.Explorer ? "IconFolder" : "IconApp");
        var indicator = new Border
        {
            Height = 2, Width = 6, CornerRadius = new CornerRadius(1), VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4)
        };
        indicator.SetResourceReference(Border.BackgroundProperty, "Accent");
        var count = new TextBlock { FontSize = 9, HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 4, 0) };
        count.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        var imageArea = new Grid();
        imageArea.Children.Add(artwork);
        var contents = new Grid { IsHitTestVisible = false };
        contents.Children.Add(imageArea);
        contents.Children.Add(indicator);
        contents.Children.Add(count);
        var tile = CreateButton(entry.Name, "IconApp", (sender, _) => UseEntry(entry.Key, (Button)sender));
        tile.Content = contents;
        var result = new Tile(tile, indicator, count, imageArea);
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
        _lens.Add(new(entry.Key, tile, scale, offset));
        return result;
    }

    private void EnsureFixedControls()
    {
        if (_searchButton is null)
        {
            _searchButton = CreateButton("", "IconLauncher", (sender, _) => ToggleLibrary((Button)sender, false));
            _overflowButton = CreateButton("", "IconOverview", (sender, _) => ToggleLibrary((Button)sender, true));
            _quickButton = CreateButton("", "IconSettings", (sender, _) => ShowUtilities((Button)sender));
            var pill = new Border { Child = _statusIcons, CornerRadius = new CornerRadius(12), Padding = new Thickness(8, 0, 8, 0), Height = 36 };
            pill.SetResourceReference(Border.BackgroundProperty, "ListHover");
            _quickButton.Content = pill;
            _quickButton.PreviewMouseWheel += (_, e) =>
            {
                e.Handled = true;
                _status?.Step(Math.Sign(e.Delta));
            };
            _taskViewButton = CreateButton("", "PartTaskView", (_, _) => Shell(ShellActions.OpenTaskView()));
            _trayButton = CreateButton("", "PartTray", (_, _) => _ = OpenTray());
            _deviceButton = CreateButton("", "PartUsb", (sender, _) => ShowDevices((Button)sender));
            _mediaButton = CreateButton("", "IconPlay", (_, _) => MediaRequested?.Invoke(MediaAction.Toggle));
            _mediaButton.PreviewMouseWheel += (_, e) =>
            {
                e.Handled = true;
                MediaRequested?.Invoke(e.Delta > 0 ? MediaAction.Previous : MediaAction.Next);
            };
            _mediaButton.PreviewMouseRightButtonUp += (sender, e) =>
            {
                e.Handled = true;
                ShowMenu((Button)sender,
                [
                    ("Vorheriger Titel", "IconPrevious", () => MediaRequested?.Invoke(MediaAction.Previous)),
                    ("Nächster Titel", "IconNext", () => MediaRequested?.Invoke(MediaAction.Next))
                ]);
            };
            _desktopButton = CreateButton("", "IconApp", (_, _) => Shell(ShellActions.ShowDesktop()));
            var edge = new Border { Width = 2, Height = 18, CornerRadius = new CornerRadius(1) };
            edge.SetResourceReference(Border.BackgroundProperty, "Muted");
            _desktopButton.Content = edge;
            _searchButton.PreviewMouseRightButtonUp += (sender, e) => { e.Handled = true; ShowDockMenu((Button)sender); };
            foreach (var glyph in new[] { _taskViewButton, _trayButton, _deviceButton, _mediaButton }.Select(button => (WpfPath)button.Content))
                glyph.SetResourceReference(WpfPath.StrokeProperty, "Text");
            _startDivider = Divider();
            _endDivider = Divider();
            _clockButton = new Button { Width = 80, Padding = new Thickness(0), Style = (Style)FindResource("DockIconButton") };
            _clockButton.PreviewMouseRightButtonUp += (sender, e) => { e.Handled = true; ShowClockMenu((Button)sender); };
            var clockText = new StackPanel();
            clockText.Children.Add(_time);
            clockText.Children.Add(_date);
            _clockButton.Content = clockText;
            _clockButton.Click += (_, _) => Shell(ShellActions.OpenNotifications());
            foreach (var control in new[] { _searchButton, _overflowButton, _quickButton, _clockButton, _taskViewButton, _trayButton, _deviceButton, _desktopButton, _mediaButton }) WatchLabel(control);
        }
        AutomationProperties.SetName(_searchButton, Ui.Text("NexShell Start"));
        AutomationProperties.SetName(_overflowButton!, Ui.Text("Weitere Apps"));
        AutomationProperties.SetName(_quickButton!, Ui.Text("System-Schnellzugriffe"));
        AutomationProperties.SetName(_taskViewButton!, Ui.Text("Aufgabenansicht"));
        AutomationProperties.SetName(_trayButton!, Ui.Text("Ausgeblendete Symbole"));
        AutomationProperties.SetName(_deviceButton!, Ui.Text("Geräte auswerfen"));
        AutomationProperties.SetName(_desktopButton!, Ui.Text("Desktop anzeigen"));
        PaintStatus();
        PaintMedia();
        foreach (var button in new[] { _searchButton, _overflowButton!, _quickButton!, _taskViewButton!, _trayButton!, _deviceButton!, _desktopButton!, _mediaButton! })
        {
            SizeButton(button);
            if (button.Content is WpfPath glyph) glyph.Width = glyph.Height = Math.Max(15, _layout.Icon * .75);
        }
        // Status symbols are quieter than app icons and share one size, so their lines stay crisp.
        foreach (var button in new[] { _deviceButton!, _mediaButton! })
        {
            button.Width = 36;
            ((WpfPath)button.Content).Width = ((WpfPath)button.Content).Height = 18;
        }
        ((WpfPath)_trayButton!.Content).Width = ((WpfPath)_trayButton.Content).Height = 14;
        _trayButton.Width = 28;
        _quickButton!.Width = double.NaN;
        _quickButton.MinWidth = 0;
        _quickButton.Margin = _clockButton!.Margin = new Thickness(4, 0, 0, 0);
        _desktopButton!.Width = 16;
        _desktopButton.Margin = new Thickness(2, 0, 0, 0);
        _clockButton.Height = _layout.Height;
        _clockButton.Width = ClockWidth(_settings.Customization.Dock);
    }

    private void SizeButton(Button button)
    {
        button.Width = _layout.Width;
        button.Height = _layout.Height;
        button.Margin = new Thickness(_layout.Gap / 2d, 0, _layout.Gap / 2d, 0);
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
        var line = new Border { Width = 1, Height = 24, Margin = new Thickness(5, 0, 5, 0) };
        line.SetResourceReference(Border.BackgroundProperty, "Outline");
        return line;
    }

    private Button CreateButton(string label, string geometry, RoutedEventHandler action)
    {
        var button = new Button
        {
            Width = _layout.Width, Height = _layout.Height, Padding = new Thickness(0),
            Margin = new Thickness(_layout.Gap / 2d, 0, _layout.Gap / 2d, 0),
            Style = (Style)FindResource("DockIconButton"),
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
            Width = Math.Max(15, _layout.Icon * .75), Height = Math.Max(15, _layout.Icon * .75),
            StrokeThickness = 1.65, StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        GlassParts.SetIcon(path, geometry);
        path.SetResourceReference(WpfPath.StrokeProperty, "Accent");
        return path;
    }

    private int MotionReserve(DockLayout dock) => _animate ? Math.Max(20, (int)Math.Ceiling((dock.IconSize + 22) * dock.HoverZoom / 100d)) : 0;

    private void StartLens()
    {
        if (_lensRunning || !_animate || _lens.Count == 0 || _dragging || InlinePanel.Visibility == Visibility.Visible)
            return;
        _lensRunning = true;
        _lensFrame = Stopwatch.GetTimestamp();
        CompositionTarget.Rendering += LensFrame;
    }

    private void LensFrame(object? sender, EventArgs e)
    {
        int count = _lens.Count;
        if (!IsVisible || count == 0 || _dragging || InlinePanel.Visibility == Visibility.Visible)
        {
            StopLens(reset: false);
            return;
        }
        double pitch = _layout.Width + _layout.Gap;
        long now = Stopwatch.GetTimestamp();
        double blend = 1 - Math.Exp(-Math.Clamp(Stopwatch.GetElapsedTime(_lensFrame, now).TotalMilliseconds, 1, 40)
            / Theme.Motion(_settings, 37));
        _lensFrame = now;
        bool inFlight = false;
        foreach (var item in _lens)
        {
            var slot = LayoutInformation.GetLayoutSlot(item.Slot);
            double distance = slot.X + slot.Width / 2 - _lensPointer;
            double target = _lensHasPointer && !_launchHoverLocks.Contains(item.Key) && !_launches.ContainsKey(item.Key)
                ? DockMagnification.Scale(distance, pitch, _settings.Customization.Dock.HoverZoom / 100d) : 1;
            double scale = Step(item.Scale.ScaleX, target, .001);
            item.Scale.ScaleX = item.Scale.ScaleY = scale;
            item.Offset.X = Step(item.Offset.X, Math.Clamp(distance / pitch, -1, 1) * (target - 1) * 5, .08);
        }
        if (!inFlight) StopLens(reset: false);

        double Step(double current, double target, double tolerance)
        {
            if (Math.Abs(current - target) <= tolerance) return target;
            inFlight = true;
            return current + (target - current) * blend;
        }
    }

    private void StopLens(bool reset)
    {
        if (_lensRunning) CompositionTarget.Rendering -= LensFrame;
        _lensRunning = false;
        if (!reset) return;
        _lensHasPointer = false;
        foreach (var item in _lens)
        {
            item.Scale.ScaleX = item.Scale.ScaleY = 1;
            item.Offset.X = 0;
            item.Offset.BeginAnimation(TranslateTransform.YProperty, null);
        }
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
            WindowAction?.Invoke(window, window.Active);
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
        _launchHoverLocks.Add(key);
        _launchPointer = Mouse.GetPosition(this);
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
        _launchHoverLocks.Clear();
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
        body.Children.Add(new TextBlock { Text = entry.Name, FontWeight = FontWeights.SemiBold, FontSize = 14, Height = 28,
            Padding = new Thickness(0, 3, 0, 0), Margin = new Thickness(10, 0, 10, 6), TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis });
        if (entry.Windows.Length == 0)
        {
            var empty = new TextBlock { Text = Ui.Text("Keine geöffneten Fenster"), Height = 40, Padding = new Thickness(0, 10, 0, 0),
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
            if (window.Active) restore.SetResourceReference(Control.ForegroundProperty, "Accent");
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
            var detail = new TextBlock { Text = state, FontSize = 12, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            detail.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            DockPanel.SetDock(detail, System.Windows.Controls.Dock.Right);
            content.Children.Add(detail);
        }
        content.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center,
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
        OpenInline(anchor, _utilities);
        SetKeyboardMode(true);
    }

    private static int ClockWidth(DockLayout dock) => dock.ShowSeconds ? 96 : 76;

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

    private Button? _mediaButton;
    private MediaItem? _playing;
    internal event Action<MediaAction>? MediaRequested;

    // Present only while a program offers a session that can be paused or resumed.
    internal bool SetMedia(MediaItem? media)
    {
        if (media is not { CanToggle: true }) media = null;
        bool moved = media is null != _playing is null;
        if (media?.Title == _playing?.Title && media?.Status == _playing?.Status && !moved) return false;
        _playing = media;
        PaintMedia();
        return moved;
    }

    private void PaintMedia()
    {
        if (_mediaButton is null || _playing is not { } media) return;
        GlassParts.SetIcon((WpfPath)_mediaButton.Content, media.Status == Playback.Playing ? "IconPause" : "IconPlay");
        AutomationProperties.SetName(_mediaButton, Ui.Text(media.Status == Playback.Playing ? "Pause" : "Wiedergabe"));
        AutomationProperties.SetHelpText(_mediaButton, string.Join(" · ", new[] { media.Title, media.Artist }.Where(part => !string.IsNullOrWhiteSpace(part))));
        if (ReferenceEquals(_hoverButton, _mediaButton)) RefreshLabel();
    }

    // Shows only what Windows reported. An unknown value has no icon.
    private void PaintStatus()
    {
        if (_quickButton is null) return;
        var icons = new List<string>();
        var words = new List<string> { Ui.Text("Schnellsteuerung") };
        switch (_status?.Network)
        {
            case NetworkKind.Wireless: icons.Add("IconWifi"); words.Add(Ui.Text("WLAN")); break;
            case NetworkKind.Wired: icons.Add("PartEthernet"); words.Add(Ui.Text("Netzwerkkabel")); break;
            case NetworkKind.Offline: icons.Add("PartOffline"); words.Add(Ui.Text("Kein Internet")); break;
        }
        if (_status?.Volume is { } volume)
        {
            icons.Add(volume.Muted || volume.Percent == 0 ? "IconVolumeOff" : "IconVolume");
            words.Add(volume.Muted ? Ui.Text("Stumm") : Ui.Format("Lautstärke {0} %", volume.Percent));
        }
        if (_status?.Battery is { } battery)
        {
            icons.Add(battery.Charging ? "PartBolt" : "IconBattery");
            if (battery.Percent is int level) words.Add(Ui.Format("Akku {0} %", level));
        }
        if (icons.Count == 0) icons.Add("IconSettings");
        while (_statusIcons.Children.Count > icons.Count) _statusIcons.Children.RemoveAt(icons.Count);
        for (int index = 0; index < icons.Count; index++)
        {
            if (index == _statusIcons.Children.Count)
                _statusIcons.Children.Add(GlassParts.Icon(icons[index], 18));
            else GlassParts.SetIcon((WpfPath)_statusIcons.Children[index], icons[index]);
            ((WpfPath)_statusIcons.Children[index]).Margin = new Thickness(4, 0, 4, 0);
        }
        AutomationProperties.SetHelpText(_quickButton, string.Join(" · ", words));
        if (ReferenceEquals(_hoverButton, _quickButton)) RefreshLabel();
    }

    // A program that waits for the user gets a warm indicator and one bounce, no endless blinking.
    private void PaintAttention(DockEntry entry, Tile tile)
    {
        bool waiting = entry.Windows.Any(window => _attention.Contains(window.Handle));
        tile.Indicator.SetResourceReference(Border.BackgroundProperty, waiting ? "Warning" : "Accent");
        AutomationProperties.SetItemStatus(tile.Button, waiting ? Ui.Text("Braucht deine Aufmerksamkeit") : "");
        if (!waiting) { _alerted.Remove(entry.Key); return; }
        tile.Indicator.Width = 18;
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
        StopLens(reset: true);
        StopPreview();
        ClearLabel();
        _collapse.Stop();
        _panelAnchor = anchor;
        anchor.SetResourceReference(Control.ForegroundProperty, "Accent");
        InlineContent.Content = content;
        _inlineChrome.Apply(InlinePanel, InlineMaterial, InlineDensity);
        InlinePanel.Visibility = Visibility.Visible;
        WatchDismiss(true);
        Position();
        _inlineChrome.PresentBackdrop();
    }

    private GlassDensity InlineDensity => _utilities is null ? GlassDensity.Launcher : GlassDensity.Controls;
    private SurfaceStyle InlineMaterial => new()
    {
        Material = SurfaceMaterial.Glass, Opacity = _settings.Customization.Dock.Surface.Opacity,
        Radius = 26, BorderWidth = 1
    };

    private void CloseInline(bool reposition = true)
    {
        if (InlinePanel.Visibility != Visibility.Visible) return;
        InlinePanel.Visibility = Visibility.Collapsed;
        WatchDismiss(false);
        InlinePanel.BeginAnimation(OpacityProperty, null);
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
        InlineContent.Content = null;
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

    private void WatchLabel(Button button, string? app = null)
    {
        button.MouseEnter += (_, _) =>
        {
            if (InlinePanel.Visibility == Visibility.Visible || _dragging) return;
            _hoverButton = button;
            _hoverKey = app;
            if (_settings.DockPreviews && app is not null && FindEntry(app)?.Windows.Length > 0)
            {
                if (_previewKey != app) StopPreview();
                _previewUnavailable = false;
                _previewDeadline = NativeWindows.ElapsedMilliseconds + PreviewHoverMilliseconds;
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

    private bool CanShowLabel => _hoverButton is not null && _preview is null &&
        (!_settings.DockPreviews || _previewUnavailable || _hoverKey is not { } key || FindEntry(key)?.Windows.Length is not > 0);

    private void RefreshLabel()
    {
        if (_hoverButton is null || InlinePanel.Visibility == Visibility.Visible || _dragging) return;
        var entry = _hoverKey is { } key ? FindEntry(key) : null;
        if (!CanShowLabel)
        {
            HoverLabel.Visibility = Visibility.Hidden;
            return;
        }
        HoverText.Text = entry?.Name ?? (AutomationProperties.GetHelpText(_hoverButton) is { Length: > 0 } status ? status : AutomationProperties.GetName(_hoverButton));
        HoverLabel.Visibility = Visibility.Visible;
    }

    private void UpdatePreview()
    {
        bool down = NativeWindows.PointerButtonDown;
        long now = NativeWindows.ElapsedMilliseconds;
        if (_preview is not null)
        {
            bool inside = _preview.PointerInside || _hoverKey == _previewKey && _hoverButton?.IsMouseOver == true;
            bool sourceChanged = _previewKey is not { } current || FindEntry(current) is not { } entry ||
                !_previewSources.Select(PreviewIdentity).SequenceEqual(entry.Windows.Select(PreviewIdentity));
            if (inside) _previewDeadline = now + 275;
            if (NativeWindows.EscapeDown || NativeWindows.ForegroundWindow != _previewForeground ||
                down && !_previewPointerDown && !inside || now >= _previewDeadline || sourceChanged)
            {
                StopPreview();
                RefreshLabel();
                if (sourceChanged && _hoverButton?.IsMouseOver == true && _hoverKey is { } hovered && FindEntry(hovered)?.Windows.Length > 0)
                {
                    _previewDeadline = now + PreviewHoverMilliseconds;
                    _previewPulse.Start();
                }
            }
            _previewPointerDown = down;
            return;
        }

        if (_suspended || _dragging || !_settings.DockPreviews || InlinePanel.Visibility == Visibility.Visible ||
            _hoverButton is not { IsMouseOver: true } button || _hoverKey is not { } key ||
            _display is not { } display || FindEntry(key) is not { Windows.Length: > 0 } candidate)
        {
            StopPreview();
            return;
        }
        if (now < _previewDeadline || down) return;

        _previewForeground = NativeWindows.ForegroundWindow;
        _previewPointerDown = down;
        var sources = candidate.Windows.OrderByDescending(window => window.Active).ThenBy(window => window.Minimized).ToArray();
        _preview = DockPreviewHost.Open(this, button, Surface, display, sources, _icons, candidate,
            source =>
            {
                StopPreview();
                WindowAction?.Invoke(source, false);
            }, source =>
            {
                StopPreview();
                if (!WindowTracker.RequestClose(source)) Report?.Invoke("Das Fenster konnte nicht geschlossen werden.");
            });
        if (_preview is null)
        {
            StopPreview();
            _previewUnavailable = true;
            RefreshLabel();
            return;
        }
        _previewKey = key;
        _previewSources = candidate.Windows;
        HoverLabel.Visibility = Visibility.Hidden;
        _collapse.Stop();
        _previewDeadline = now + 275;
    }

    private static (nint Handle, uint ProcessId, bool Minimized, string Title) PreviewIdentity(TrackedWindow source) =>
        (source.Handle, source.ProcessId, source.Minimized, source.Title);

    private void StopPreview()
    {
        _previewPulse.Stop();
        if (_preview is null) return;
        _preview.Dispose();
        _preview = null;
        _previewKey = null;
        _previewSources = [];
        QueueCollapse();
    }

    private void ClearLabel()
    {
        _hoverButton = null;
        _hoverKey = null;
        if (HoverLabel.Visibility != Visibility.Visible) return;
        HoverLabel.Visibility = Visibility.Hidden;
    }

    private static Button InlineButton(string label, Action click, object? content = null, bool localized = false)
    {
        string name = localized ? label : Ui.Text(label);
        var button = new Button { Content = content ?? name, MinHeight = 36, Padding = new Thickness(10, 3, 10, 3), FontSize = 13 };
        button.SetResourceReference(StyleProperty, "TextAction");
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
            ClearLabel();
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
        Update(_display, _settings, _entries, _animate, false, _icons, reload);
    }

    protected override void OnEffectiveDpiChanged()
    {
        StopPreview();
        RefreshAfterInteraction();
    }

    protected override void OnClosed(EventArgs e)
    {
        _suspended = true;
        if (_status is not null) _status.Changed -= PaintStatus;
        _status = null;
        StopLaunches();
        StopLens(reset: true);
        _chrome.Dispose();
        _hintChrome.Dispose();
        _reveal.Stop();
        _collapse.Stop();
        _clock.Stop();
        StopPreview();
        CloseInline(reposition: false);
        _inlineChrome.Dispose();
        base.OnClosed(e);
    }
}
