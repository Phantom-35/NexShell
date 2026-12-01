using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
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
    private sealed record Tile(Button Button, Border Indicator, TextBlock Count);
    private const int VisibleApps = 14;
    private const string PinFormat = "NexShell.SmartDock.Pin";
    private readonly Dictionary<string, Tile> _tiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _collapse = new() { Interval = TimeSpan.FromMilliseconds(650) };
    private readonly DispatcherTimer _clock = new(DispatcherPriority.Background);
    private readonly TextBlock _time = new() { FontSize = 14, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center };
    private readonly TextBlock _date = new() { FontSize = 10, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.NoWrap };
    private DockEntry[] _shown = [];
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
    private ContextMenu? _menu;
    private DockPreview? _preview;

    internal event Action? OpenLibrary;
    internal event Action? OpenSettings;
    internal event Action<string>? LaunchProgram;
    internal event Action<string>? TogglePin;
    internal event Action<string, string, bool>? MovePin;
    internal event Action<TrackedWindow, bool>? WindowAction;
    internal event Action<SystemPage>? OpenSystemPage;
    internal event Action<string>? Report;

    public DockWindow()
    {
        InitializeComponent();
        _date.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        _collapse.Tick += (_, _) =>
        {
            _collapse.Stop();
            if (!IsMouseOver && !_dragging && _menu?.IsOpen != true)
            {
                _expanded = false;
                Position();
            }
        };
        _clock.Tick += (_, _) => RefreshClock();
        MouseEnter += (_, _) => _collapse.Stop();
        MouseLeave += (_, _) => QueueCollapse();
    }

    internal void Update(Display display, AppSettings settings, DockEntry[] entries, bool animate,
        bool fullscreen, DockIcons icons, bool reloadIcons)
    {
        bool changeInHideMode = _settings.DockAutoHide != settings.DockAutoHide;
        if (_display?.Id != display.Id || !settings.DockPreviews
            || _preview is not null && !entries.SelectMany(entry => entry.Windows)
                .Any(window => window.Handle == _preview.Source && !window.Minimized))
            ClosePreview();

        _display = display;
        _settings = settings;
        _animate = animate;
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

        var shown = entries.Take(VisibleApps).ToArray();
        if (reloadIcons || !_shown.Select(e => (e.Key, e.Name, e.Pin)).SequenceEqual(shown.Select(e => (e.Key, e.Name, e.Pin))))
        {
            if (_dragging || _menu?.IsOpen == true)
            {
                _reloadAfterInteraction |= reloadIcons;
                shown = _shown;
            }
            else
                Build(shown);
        }
        foreach (var entry in shown)
        {
            if (!_tiles.TryGetValue(entry.Key, out var tile))
                continue;
            tile.Indicator.Visibility = entry.Windows.Length == 0 ? Visibility.Hidden : Visibility.Visible;
            tile.Indicator.Width = entry.Active ? 18 : 6;
            tile.Indicator.Opacity = entry.Active ? 1 : 0.6;
            tile.Count.Text = entry.Windows.Length > 1 ? entry.Windows.Length.ToString(CultureInfo.CurrentCulture) : "";
            string description = entry.Windows.Length == 0 ? entry.Name
                : $"{entry.Name} · {entry.Windows.Length} Fenster" + (entry.Active ? " · aktiv" : "");
            tile.Button.ToolTip = description;
            AutomationProperties.SetName(tile.Button, description);
            if (!_animate)
                SetHover(tile.Button, false);
        }
        Position();
    }

    internal void Suspend()
    {
        _suspended = true;
        _collapse.Stop();
        _clock.Stop();
        if (_menu is not null)
            _menu.IsOpen = false;
        ClosePreview();
        Hide();
    }

    private void Position()
    {
        if (_display is null || _suspended)
            return;

        bool small = _settings.DockAutoHide && !_expanded;
        Surface.Visibility = small ? Visibility.Collapsed : Visibility.Visible;
        Reveal.Visibility = small ? Visibility.Visible : Visibility.Collapsed;
        double scale = _settings.DockScale / 100d;
        double width = small ? 110 : 20 + 48 * (_shown.Length + 2) + 22 + 80;
        Present(_display, width * scale, (small ? 11 : 65) * scale, OverlayEdge.Bottom);
        if (small)
            _clock.Stop();
        else if (!_clock.IsEnabled)
            RefreshClock();
    }

    private void RevealDock(object sender, RoutedEventArgs e)
    {
        _expanded = true;
        Position();
        _collapse.Stop();
        QueueCollapse();
    }

    private void QueueCollapse()
    {
        if (_suspended || !_settings.DockAutoHide || !_expanded || _dragging || _menu?.IsOpen == true)
            return;
        _collapse.Stop();
        _collapse.Start();
    }

    internal void RefreshClock()
    {
        if (!IsVisible || Surface.Visibility != Visibility.Visible)
            return;
        var now = DateTime.Now;
        _time.Text = now.ToString("t", CultureInfo.CurrentCulture);
        _date.Text = now.ToString("ddd, dd.MM.", CultureInfo.CurrentCulture);
        ClockHelp = now.ToString("f", CultureInfo.CurrentCulture);
        _clock.Stop();
        _clock.Interval = TimeSpan.FromMilliseconds(60000 - now.Second * 1000 - now.Millisecond);
        _clock.Start();
    }

    private string ClockHelp
    {
        set
        {
            if (_time.Parent is StackPanel { Parent: Button clock })
            {
                clock.ToolTip = value;
                AutomationProperties.SetName(clock, value + " · Datum und Uhrzeit öffnen");
            }
        }
    }

    private void Build(DockEntry[] shown)
    {
        Items.Children.Clear();
        _tiles.Clear();
        _shown = shown;
        Items.Children.Add(CreateButton("App-Suche", "IconSearch", (_, _) => OpenLibrary?.Invoke()));
        Items.Children.Add(Divider());
        foreach (var entry in shown)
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
            _tiles.Add(entry.Key, new Tile(tile, indicator, count));
            tile.ContextMenuOpening += (_, e) =>
            {
                e.Handled = true;
                OpenEntryMenu(entry.Key, tile);
            };
            tile.ContextMenu = new ContextMenu(); // Allows the standard keyboard and pointer context-menu gesture.
            if (entry.Pin is not null)
                EnableReorder(tile, entry.Pin);
            Items.Children.Add(tile);
            if (_icons is not null && entry.Key != LocalProgram.Explorer && (entry.CanLaunch || entry.Executable is not null))
                _ = SetIcon(imageArea, _icons.Get(entry.CanLaunch ? entry.Key : entry.Executable!, entry.Executable));
        }
        Items.Children.Add(Divider());
        var quick = CreateButton("System-Schnellzugriffe", "IconSettings", (sender, _) => ShowQuickMenu((Button)sender));
        Items.Children.Add(quick);
        var clock = new Button { Width = 80, Height = 43, Padding = new Thickness(0), ToolTip = "Datum und Uhrzeit" };
        if (_time.Parent is StackPanel old)
            old.Children.Clear();
        var clockText = new StackPanel();
        clockText.Children.Add(_time);
        clockText.Children.Add(_date);
        clock.Content = clockText;
        clock.Click += (_, _) => OpenSystemPage?.Invoke(SystemPage.DateTime);
        Items.Children.Add(clock);
        RefreshClock();
    }

    private static async Task SetIcon(Grid host, Task<ImageSource?> iconTask)
    {
        if (await iconTask is { } icon && host.IsLoaded)
        {
            host.Children.Clear();
            host.Children.Add(new Image { Source = icon, Width = 24, Height = 24, Stretch = Stretch.Uniform });
        }
        else if (iconTask.IsCompletedSuccessfully && iconTask.Result is { } deferred)
        {
            host.Loaded += (_, _) =>
            {
                host.Children.Clear();
                host.Children.Add(new Image { Source = deferred, Width = 24, Height = 24, Stretch = Stretch.Uniform });
            };
        }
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
            Width = 42, Height = 46, Padding = new Thickness(0), Margin = new Thickness(3, 0, 3, 0),
            ToolTip = label, RenderTransformOrigin = new Point(0.5, 0.6), RenderTransform = new ScaleTransform(1, 1),
            Content = CreateGlyph(geometry), HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        AutomationProperties.SetName(button, label);
        button.MouseEnter += (_, _) => SetHover(button, true);
        button.MouseLeave += (_, _) => SetHover(button, false);
        button.Click += action;
        return button;
    }

    private WpfPath CreateGlyph(string geometry)
    {
        var path = new WpfPath
        {
            Data = (Geometry)FindResource(geometry), Stretch = Stretch.Uniform, Width = 18, Height = 18,
            StrokeThickness = 1.65, StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        path.SetResourceReference(WpfPath.StrokeProperty, "Accent");
        return path;
    }

    private void SetHover(Button button, bool hovered)
    {
        var transform = (ScaleTransform)button.RenderTransform;
        double target = hovered && _animate ? 1.13 : 1;
        double start = transform.ScaleX;
        if (Math.Abs(start - target) < 0.0001)
            return;
        Panel.SetZIndex(button, hovered ? 1 : 0);
        transform.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        transform.ScaleX = transform.ScaleY = target;
        if (!_animate)
            return;
        var tween = new DoubleAnimation(start, target, TimeSpan.FromMilliseconds(125))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop
        };
        transform.BeginAnimation(ScaleTransform.ScaleXProperty, tween);
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, tween);
    }

    private void UseEntry(string key, Button anchor)
    {
        var entry = FindEntry(key);
        if (entry is null)
            return;
        if (entry.Windows.Length > 1)
            OpenEntryMenu(key, anchor);
        else if (entry.Windows.SingleOrDefault() is { } window)
            WindowAction?.Invoke(window, window.Active);
        else if (entry.CanLaunch)
            LaunchProgram?.Invoke(key);
        else
            Report?.Invoke("Die angeheftete App ist in Windows nicht verfügbar.");
    }

    private DockEntry? FindEntry(string key) => _entries.FirstOrDefault(entry =>
        StringComparer.OrdinalIgnoreCase.Equals(entry.Key, key));

    private void OpenEntryMenu(string key, Button anchor)
    {
        if (FindEntry(key) is not { } entry)
            return;

        var menu = NewMenu();
        foreach (var window in entry.Windows)
        {
            string caption = window.Title.Length > 56 ? window.Title[..55] + "…" : window.Title;
            var options = new MenuItem { Header = caption + (window.Active ? "  ·  aktiv" : window.Minimized ? "  ·  minimiert" : "") };
            options.SetResourceReference(Control.ForegroundProperty, "Text");
            Option(options.Items, window.Minimized ? "Wiederherstellen" : "Fenster wechseln", () => WindowAction?.Invoke(window, false));
            if (!window.Minimized)
                Option(options.Items, "Minimieren", () => WindowAction?.Invoke(window, true));
            if (_settings.DockPreviews && !window.Minimized)
                Option(options.Items, "Vorschau", () => Dispatcher.BeginInvoke(() => ShowPreview(window, anchor)));
            menu.Items.Add(options);
        }
        if (entry.Windows.Length != 0)
            menu.Items.Add(new Separator());
        if (entry.CanLaunch)
            Option(menu.Items, "App starten", () => LaunchProgram?.Invoke(entry.Key));
        if (entry.Key != LocalProgram.Explorer && (entry.Pin is not null || entry.CanLaunch))
            Option(menu.Items, entry.Pin is null ? "Anpinnen" : "Vom Dock lösen", () => TogglePin?.Invoke(entry.Pin ?? entry.Key));
        OpenMenu(menu, anchor);
    }

    private void ShowPreview(TrackedWindow window, Button anchor)
    {
        ClosePreview();
        if (_display is null || !anchor.IsVisible)
            return;
        _preview = DockPreview.Open(window, anchor, _display);
        if (_preview is null)
            Report?.Invoke("Windows konnte keine Fenstervorschau anzeigen.");
    }

    private void ClosePreview()
    {
        _preview?.Dispose();
        _preview = null;
    }

    private void ShowQuickMenu(Button anchor)
    {
        var menu = NewMenu();
        Option(menu.Items, "Audio", () => OpenSystemPage?.Invoke(SystemPage.Sound));
        Option(menu.Items, "Netzwerk", () => OpenSystemPage?.Invoke(SystemPage.Network));
        Option(menu.Items, "Bluetooth", () => OpenSystemPage?.Invoke(SystemPage.Bluetooth));
        Option(menu.Items, "Anzeige", () => OpenSystemPage?.Invoke(SystemPage.Display));
        menu.Items.Add(new Separator());
        Option(menu.Items, "NexShell-Einstellungen", () => OpenSettings?.Invoke());
        OpenMenu(menu, anchor);
    }

    private static ContextMenu NewMenu()
    {
        var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
        menu.SetResourceReference(Control.BackgroundProperty, "Surface");
        return menu;
    }

    private static void Option(ItemCollection target, string label, Action action)
    {
        var item = new MenuItem { Header = label };
        item.SetResourceReference(Control.ForegroundProperty, "Text");
        item.Click += (_, _) => action();
        target.Add(item);
    }

    private void OpenMenu(ContextMenu menu, Button anchor)
    {
        if (_menu is not null)
            _menu.IsOpen = false;
        _collapse.Stop();
        _menu = menu;
        menu.PlacementTarget = anchor;
        menu.Closed += (_, _) =>
        {
            _menu = null;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, RefreshAfterInteraction);
            QueueCollapse();
        };
        menu.IsOpen = true;
    }

    private void EnableReorder(Button button, string pin)
    {
        button.AllowDrop = true;
        button.PreviewMouseLeftButtonDown += (_, e) => _dragStart = e.GetPosition(this);
        button.PreviewMouseLeftButtonUp += (_, _) => _dragStart = null;
        button.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragging || _dragStart is not Point start || !button.IsMouseCaptured)
                return;
            var position = e.GetPosition(this);
            if (Math.Abs(position.X - start.X) < SystemParameters.MinimumHorizontalDragDistance
                && Math.Abs(position.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;
            _dragStart = null;
            _dragging = true;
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
            if (_dragging && e.Data.GetData(PinFormat) is string source)
            {
                bool after = e.GetPosition(button).X >= button.ActualWidth / 2;
                Dispatcher.BeginInvoke(() => MovePin?.Invoke(source, pin, after));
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

    protected override void OnClosed(EventArgs e)
    {
        _collapse.Stop();
        _clock.Stop();
        ClosePreview();
        base.OnClosed(e);
    }
}
