using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;
using Windows.Devices.Radios;
using Windows.Networking.Connectivity;
using Windows.System.Power;
using Path = System.Windows.Shapes.Path;

namespace NexShell.Desktop;

internal sealed class DockUtilities : UserControl, IDisposable
{
    /// <summary>Space right of the groups in which the scroll bar floats.</summary>
    private const double Gutter = 14;
    private const double Gap = 10, TileHeight = 62, TileRadius = 16, SheetRadius = 28, Pad = 12;
    /// <summary>Monitors that answered a brightness request, so the slider is there at once next time.</summary>
    private static readonly HashSet<string> Dimmable = [];

    private enum Page { Home, Wifi, Bluetooth, Audio, Accessibility, Display, Energy, More }

    private readonly Display _display;
    private readonly Action<SystemPage> _openSystem;
    private readonly Action _openSettings;
    private readonly double _motion;
    /// <summary>The room the panel may use. The panel stands at its bottom, right above the Dock. The rest stays
    /// see-through, so opening a page never resizes the window.</summary>
    private readonly Grid _stage = new();
    private readonly Viewbox _homeFit = new() { VerticalAlignment = VerticalAlignment.Top, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(Pad) };
    private readonly Grid _home = new();
    /// <summary>The one glass panel behind the tiles and the pages. It changes its height, the content fades over.</summary>
    private readonly Border _sheet = new() { CornerRadius = new CornerRadius(SheetRadius), BorderThickness = new Thickness(1) };
    private readonly Grid _frame = new() { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(14, 13, 14, 13) };
    private readonly StackPanel _content = new() { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, Gutter, 0) };
    private readonly ScrollViewer _scroll;
    private readonly TextBlock _title;
    private readonly TextBlock _notice = GlassParts.Text("", 12, wrap: true);
    private readonly Border _noticeRow;
    private readonly TextBlock _homeNotice = GlassParts.Text("", 12, wrap: true);
    private readonly Border _homeNoticeTile = Tile();
    private Page _current = Page.Home;
    private MediaItem? _media;
    private Action? _paintMedia, _paintFocus;
    private bool? _focus;
    private readonly FrameworkElement _header;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly DispatcherTimer _brightnessDelay = new() { Interval = TimeSpan.FromMilliseconds(225) };
    private readonly Dictionary<RadioKind, Radio[]> _radios = [];
    private readonly Dictionary<RadioKind, Button> _radioButtons = [];
    private readonly Dictionary<RadioKind, ReportedSwitch> _radioSwitches = [];
    private readonly Dictionary<RadioKind, TextBlock> _radioCaptions = [];
    private readonly Dictionary<RadioKind, string> _connections = [];
    private readonly Button _back;
    private OutputAudio.Lease? _audio;
    private ConnectedBluetooth? _bluetooth;
    private Action? _audioRefresh;
    private EventHandler? _applyBrightness;
    private Action? _flushBrightness;
    private CancellationTokenSource? _page;
    private CancellationTokenSource? _wifiRequest;
    private GlassParts.Group? _wirelessList;
    private bool _wifiDisclosed;
    private bool _changingRadio;
    private bool _radiosRead;
    private Rect _target = Rect.Empty;
    private int _movement;
    /// <summary>The page still waits for its content. It may grow, but shrinks only once it is complete.</summary>
    private bool _loading;
    private double _loadingHeight;
    private bool _disposed;

    /// <summary>The panel hangs below the menu bar instead of standing on the Dock.</summary>
    internal bool Hanging { get; init; }

    internal event Action<MediaAction>? MediaRequested;
    internal event Action? FocusRequested;

    /// <summary>The glass shape that is on screen right now. Live glass follows WPF a few frames late, so a closed
    /// body carries the shape while the panel changes its height.</summary>
    internal IEnumerable<Border> Pieces => _covered ? [] : [_sheet];
    internal Border Sheet => _sheet;
    private bool _covered;
    private readonly Border _solid = new() { CornerRadius = new CornerRadius(SheetRadius - 1), Opacity = 0 };
    private const double Cover = 60;

    // A lighter field on the panel. Only the panel itself is glass.
    private static Border Tile()
    {
        var tile = new Border { CornerRadius = new CornerRadius(TileRadius) };
        tile.SetResourceReference(BackgroundProperty, "ControlTile");
        return tile;
    }

    public DockUtilities(Display display, OutputAudio outputAudio, Action<SystemPage> openSystem, Action openSettings, double motion)
    {
        _display = display;
        _openSystem = openSystem;
        _openSettings = openSettings;
        _motion = motion;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        _frame.RowDefinitions.Add(new() { Height = GridLength.Auto });
        _frame.RowDefinitions.Add(new());
        _frame.RowDefinitions.Add(new() { Height = GridLength.Auto });
        // Rows lie directly on the grown tile. A second box around them would be a box inside a box.
        _sheet.Resources["GlassGroup"] = GlassParts.Style("PartPlainGroup");

        _title = GlassParts.Text("", 17, strong: true);
        _title.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
        AutomationProperties.SetHeadingLevel(_title, AutomationHeadingLevel.Level1);
        _back = GlassParts.Round(Ui.Text("Zurück"), "PartBack", () => Show(Page.Home));
        _back.Margin = new Thickness(0, 0, 12, 0);
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(_back, Dock.Left);
        header.Children.Add(_back);
        header.Children.Add(_title);
        _header = header;
        _frame.Children.Add(header);

        _scroll = new ScrollViewer { Content = _content, Style = GlassParts.Style("PartScroll"),
            Margin = new Thickness(0, 0, -Gutter, 0) };
        _scroll.ScrollChanged += (_, _) => FadeEdges();
        Grid.SetRow(_scroll, 1);
        _frame.Children.Add(_scroll);

        AutomationProperties.SetLiveSetting(_notice, AutomationLiveSetting.Polite);
        _noticeRow = new Border { Child = GlassParts.Line(GlassParts.Icon("PartInfo", 18), _notice),
            Padding = new Thickness(12, 12, 12, 2), Visibility = Visibility.Collapsed };
        Grid.SetRow(_noticeRow, 2);
        _frame.Children.Add(_noticeRow);
        _sheet.SetResourceReference(BackgroundProperty, "PieceFill");
        _sheet.SetResourceReference(BorderBrushProperty, "PieceEdge");
        _solid.SetResourceReference(BackgroundProperty, "PieceSolid");
        var layers = new Grid();
        layers.Children.Add(_solid);
        layers.Children.Add(_homeFit);
        layers.Children.Add(_frame);
        _sheet.Child = layers;
        _sheet.ClipToBounds = true;
        _sheet.HorizontalAlignment = HorizontalAlignment.Left;
        _sheet.VerticalAlignment = VerticalAlignment.Top;
        (_frame.Visibility, _frame.Opacity, _frame.IsEnabled) = (Visibility.Hidden, 0, false);
        _homeNoticeTile.Child = GlassParts.Line(GlassParts.Icon("PartInfo", 18), _homeNotice);
        _homeNoticeTile.Padding = new Thickness(14, 11, 14, 11);
        _homeNoticeTile.Margin = new Thickness(0, 0, 0, Gap);
        _homeNoticeTile.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(_homeNotice, AutomationLiveSetting.Polite);
        for (int i = 0; i < 7; i++) _home.ColumnDefinitions.Add(new() { Width = i % 2 == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(Gap) });
        _homeFit.Child = _home;
        _stage.Children.Add(_sheet);
        Content = _stage;
        _home.SizeChanged += (_, _) => QueueFit();
        _content.SizeChanged += (_, _) => QueueFit();
        _noticeRow.SizeChanged += (_, _) => QueueFit();
        _noticeRow.IsVisibleChanged += (_, _) => QueueFit();
        _stage.SizeChanged += (_, _) =>
        {
            _home.Width = Math.Max(1, _stage.ActualWidth - 2 * Pad - 2);
            Fit(animate: false);
        };
        try { _audio = outputAudio.Attach(() => Post(() => RefreshAudio(true)), () => Post(() => RefreshAudio(false))); }
        catch (Exception ex) when (AccessError(ex) || ex is InvalidCastException) { }
        SystemParameters.StaticPropertyChanged += ParametersChanged;
        NetworkInformation.NetworkStatusChanged += NetworkChanged;
        Show(Page.Home);
        _ = ReadRadios(_lifetime.Token);
    }

    private void Show(Page page)
    {
        ClosePage();
        var request = new CancellationTokenSource();
        _page = request;
        var token = request.Token;
        bool focused = IsKeyboardFocusWithin;
        _current = page;
        Message("");
        if (page == Page.Home)
        {
            Home(token);
            PaintRadios();
            Turn(_homeFit, _frame);
            if (focused) _home.MoveFocus(new(FocusNavigationDirection.First));
            return;
        }
        _title.Text = Ui.Text(page switch
        {
            Page.Wifi => "WLAN", Page.Bluetooth => "Bluetooth", Page.Audio => "Audio-Ausgabe",
            Page.Accessibility => "Bedienhilfen", Page.Display => "Anzeige",
            Page.Energy => "Energie",
            _ => "Weitere Systemaktionen"
        });
        _content.Children.Clear();
        switch (page)
        {
            case Page.Wifi: Wifi(); break;
            case Page.Bluetooth: Bluetooth(token); break;
            case Page.Audio: AudioDetails(); break;
            case Page.Accessibility: Accessibility(); break;
            case Page.Display: _ = Brightness(token, details: true, new StackPanel()); break;
            case Page.Energy: Energy(); break;
            case Page.More: More(); break;
        }
        PaintRadios();
        _scroll.ScrollToTop();
        Turn(_frame, _homeFit);
        if (focused) _back.Focus();
    }

    private static readonly DependencyProperty FrameProperty = DependencyProperty.Register("Frame", typeof(Rect), typeof(DockUtilities),
        new PropertyMetadata(new Rect(), (owner, change) => ((DockUtilities)owner).Place((Rect)change.NewValue)));

    private void Place(Rect frame)
    {
        _sheet.Margin = new Thickness(frame.X, frame.Y, 0, 0);
        _sheet.Width = Math.Max(1, frame.Width);
        _sheet.Height = Math.Max(1, frame.Height);
    }

    // The panel stays and changes its height, while the overview and the page fade over.
    private void Turn(FrameworkElement next, FrameworkElement last)
    {
        (next.IsHitTestVisible, next.IsEnabled, last.IsHitTestVisible, last.IsEnabled) = (true, true, false, false);
        next.Visibility = Visibility.Visible;
        // Keep the overview's height as a floor until the paired list replaces the loading row.
        // Set the detail frame even if the outer size stays the same.
        _loadingHeight = _loading ? (_target.IsEmpty ? _sheet.ActualHeight : _target.Height) : 0;
        _target = Rect.Empty;
        if (_stage.IsLoaded)
        {
            _sheet.UpdateLayout();
            Fit();
        }
        double motion = _stage.IsLoaded ? PageMotion : 0;
        Fade(last, 0, motion * .5, finished: () => { if (!last.IsEnabled) last.Visibility = Visibility.Hidden; });
        Fade(next, 1, motion);
    }

    private static void Fade(UIElement element, double to, double milliseconds, double? from = null, Action? finished = null)
    {
        // Read first: without its animation the element would report the value it was heading for.
        double start = from ?? element.Opacity;
        element.BeginAnimation(OpacityProperty, null);
        element.Opacity = to;
        if (milliseconds <= 0) { finished?.Invoke(); return; }
        var change = Motion.Curve(start, to, milliseconds);
        change.FillBehavior = FillBehavior.Stop;
        if (finished is not null) change.Completed += (_, _) => finished();
        element.BeginAnimation(OpacityProperty, change);
    }

    private void Hold(Rect frame)
    {
        BeginAnimation(FrameProperty, null);
        SetValue(FrameProperty, frame);
        Place(frame);
    }

    private void Move(Rect target, Action? finished = null)
    {
        var from = (Rect)GetValue(FrameProperty);
        SetValue(FrameProperty, target);
        var change = new RectAnimation(from, target, TimeSpan.FromMilliseconds(PageMotion))
            { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }, FillBehavior = FillBehavior.Stop };
        change.Completed += (_, _) => { if (!_disposed) finished?.Invoke(); };
        BeginAnimation(FrameProperty, change);
    }

    private double PageMotion => _motion * 1.7;

    private bool _fitPending;

    private void QueueFit()
    {
        if (_disposed || _fitPending) return;
        _fitPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            _fitPending = false;
            Fit();
        });
    }

    // Moves the page to the height its content needs. Its lower edge stays above the Dock.
    private void Fit(bool animate = true)
    {
        if (_disposed || _stage.ActualHeight < 1) return;
        bool home = _current == Page.Home;
        if (home) _home.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double natural = home ? _home.DesiredSize.Height + 2 * Pad + 2 : _frame.Margin.Top + _header.DesiredSize.Height + _content.DesiredSize.Height +
            _noticeRow.DesiredSize.Height + _frame.Margin.Bottom + 2;
        if (_loading && !home) natural = _loadingHeight = Math.Max(natural, _loadingHeight);
        double height = Math.Min(natural, _stage.ActualHeight);
        var target = new Rect(0, Hanging ? 0 : _stage.ActualHeight - height, _stage.ActualWidth, height);
        if (!_target.IsEmpty && Math.Abs(target.Height - _target.Height) < .5 && Math.Abs(target.Width - _target.Width) < .5 && animate) return;
        _target = target;
        _movement++;
        if (home) _homeFit.Height = Math.Max(1, height - 2 * Pad - 2);
        else
        {
            _frame.Width = Math.Max(1, target.Width - _frame.Margin.Left - _frame.Margin.Right - 2);
            _frame.Height = Math.Max(1, height - _frame.Margin.Top - _frame.Margin.Bottom - 2);
        }
        if (!animate || _motion <= 0 || target == (Rect)GetValue(FrameProperty))
        {
            _covered = false;
            Fade(_solid, 0, 0);
            Hold(target);
            return;
        }
        int current = _movement;
        // Clear glass follows the page by itself. A grey cover in between would look as if it had to load.
        bool clear = LiquidLens.Enabled;
        if (clear) { _covered = false; Fade(_solid, 0, 0); }
        else Fade(_solid, 1, Cover * (1 - _solid.Opacity), finished: () => { if (current == _movement) _covered = true; });
        Move(target, () =>
        {
            if (current != _movement) return;
            _covered = false;
            _stage.InvalidateArrange();
            if (!clear) Fade(_solid, 0, Cover * 3);
        });
    }

    // Rows run out softly where the list continues.
    private void FadeEdges()
    {
        bool above = _scroll.VerticalOffset > .5, below = _scroll.VerticalOffset < _scroll.ScrollableHeight - .5;
        if (SystemParameters.HighContrast || !above && !below) { _scroll.OpacityMask = null; return; }
        double edge = Math.Min(.3, 22 / Math.Max(1, _scroll.ViewportHeight));
        var mask = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        mask.GradientStops.Add(new(above ? Colors.Transparent : Colors.Black, 0));
        mask.GradientStops.Add(new(Colors.Black, edge));
        mask.GradientStops.Add(new(Colors.Black, 1 - edge));
        mask.GradientStops.Add(new(below ? Colors.Transparent : Colors.Black, 1));
        mask.Freeze();
        _scroll.OpacityMask = mask;
    }

    private void Home(CancellationToken token)
    {
        _home.Children.Clear();
        _home.RowDefinitions.Clear();
        Put(_homeNoticeTile, Row(GridLength.Auto), 0, 4);

        int first = Row(TileHeight), second = Row(TileHeight, Gap), third = Row(TileHeight, Gap);
        Add(Connection("WLAN", "IconWifi", Page.Wifi, RadioKind.WiFi), first, 0, 2);
        Add(Connection("Bluetooth", "IconBluetooth", Page.Bluetooth, RadioKind.Bluetooth), second, 0, 2);
        Grid.SetRowSpan(Add(Music(), first, 2, 2), second - first + 1);
        Add(FocusSwitch(), third, 0, 2);
        var battery = SystemPower.Read();
        int screens = System.Windows.Forms.SystemInformation.MonitorCount;
        Shortcut(third, 2, "Anzeige", "Anzeige", "IconDisplay", Page.Display,
            screens == 1 ? Ui.Text("1 Bildschirm") : Ui.Format("{0} Bildschirme", screens));
        Shortcut(third, 3, "Energie", battery?.Percent is int level ? level + " %" : "Energie", battery is null ? "PartBolt" : "IconBattery", Page.Energy, PowerCaption(battery));

        var brightness = new StackPanel();
        Put(brightness, Row(GridLength.Auto), 0, 4);
        _ = Brightness(token, details: false, brightness);
        Add(Volume(), Row(GridLength.Auto), 0, 4).Margin = new Thickness(0, Gap, 0, 0);

        int last = Row(TileHeight, Gap);
        // Windows offers no switch for these two, so the tile leads straight to its setting.
        Tool(last, 0, "Flugmodus in Windows öffnen", "Flugmodus", "IconPlane", () => _openSystem(SystemPage.Airplane));
        Tool(last, 1, "Nachtmodus in Windows öffnen", "Nachtmodus", "IconFocus", () => _openSystem(SystemPage.NightLight));
        Shortcut(last, 2, "Bedienhilfen", "Bedienhilfen", "IconAccessibility", Page.Accessibility);
        Shortcut(last, 3, "Weitere Systemaktionen", "Mehr", "IconMore", Page.More);
        // Device discovery can start after layout. A closed page never starts a watcher.
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (!_disposed && !token.IsCancellationRequested) ReadConnections(token);
        });

        int Row(object height, double above = 0)
        {
            if (above > 0) _home.RowDefinitions.Add(new() { Height = new GridLength(above) });
            _home.RowDefinitions.Add(new() { Height = height is GridLength length ? length : new GridLength((double)height) });
            return _home.RowDefinitions.Count - 1;
        }

        void Put(UIElement element, int row, int column, int span)
        {
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column * 2);
            Grid.SetColumnSpan(element, span * 2 - 1);
            _home.Children.Add(element);
        }

        Border Add(UIElement content, int row, int column, int span)
        {
            var tile = Tile();
            tile.Child = content;
            Put(tile, row, column, span);
            return tile;
        }

        void Shortcut(int row, int column, string label, string caption, string icon, Page page, string status = "") =>
            Tool(row, column, label, caption, icon, () => Show(page), status);

        void Tool(int row, int column, string label, string caption, string icon, Action open, string status = "")
        {
            var button = GlassParts.Button("PartSquare", Ui.Text(label), open);
            var body = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var glyph = GlassParts.Icon(icon, 19);
            glyph.HorizontalAlignment = HorizontalAlignment.Center;
            var name = GlassParts.Text(Ui.Text(caption), 11);
            name.Margin = new Thickness(0, 5, 0, 0);
            body.Children.Add(glyph);
            body.Children.Add(name);
            button.Content = body;
            button.ToolTip = status.Length > 0 ? $"{Ui.Text(label)} · {status}" : Ui.Text(label);
            if (status.Length > 0) AutomationProperties.SetItemStatus(button, status);
            Add(button, row, column, 1);
        }
    }

    // The disc switches the adapter, everything right of it leads to the details.
    // The whole tile lights up like its neighbours. The disc is a switch of its own and lies on top.
    private Grid Connection(string label, string icon, Page destination, RadioKind kind)
    {
        var row = new Grid();
        var toggle = GlassParts.Round(Ui.Text(label), icon, () => _ = ChangeRadio(kind), 38, 19);
        toggle.Margin = new Thickness(11, 0, 0, 0);
        toggle.HorizontalAlignment = HorizontalAlignment.Left;
        _radioButtons[kind] = toggle;
        var caption = GlassParts.Text("", 12, "Muted");
        _radioCaptions[kind] = caption;
        var detail = GlassParts.Button("PartSquare", Ui.Format("{0} · Details", Ui.Text(label)), () => Show(destination));
        detail.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var lines = Lines(GlassParts.Text(Ui.Text(label), strong: true), caption);
        lines.Margin = new Thickness(59, 0, 10, 0);
        detail.Content = lines;
        row.Children.Add(detail);
        row.Children.Add(toggle);
        return row;
    }

    private static StackPanel Lines(params UIElement[] lines)
    {
        var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var line in lines) body.Children.Add(line);
        return body;
    }

    private Button FocusSwitch()
    {
        var button = GlassParts.Button("PartSquare", Ui.Text("Fokus"), () => FocusRequested?.Invoke());
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var glyph = GlassParts.Icon("IconFocus", 19);
        var disc = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(19), Child = glyph, Margin = new Thickness(11, 0, 10, 0) };
        glyph.HorizontalAlignment = HorizontalAlignment.Center;
        var caption = GlassParts.Text("", 12, "Muted");
        var row = new DockPanel();
        DockPanel.SetDock(disc, Dock.Left);
        row.Children.Add(disc);
        row.Children.Add(Lines(GlassParts.Text(Ui.Text("Fokus"), strong: true), caption));
        button.Content = row;
        _paintFocus = () =>
        {
            bool on = _focus == true;
            button.IsEnabled = _focus.HasValue;
            disc.SetResourceReference(BackgroundProperty, on ? "ControlTileOn" : "Raised");
            glyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, on ? "ControlTileText" : "Text");
            caption.Text = Ui.Text(_focus switch { true => "Ein", false => "Aus", _ => "Nicht verfügbar" });
            AutomationProperties.SetItemStatus(button, caption.Text);
        };
        _paintFocus();
        return button;
    }

    internal void SetFocus(bool? active)
    {
        _focus = active;
        _paintFocus?.Invoke();
    }

    internal void SetMedia(MediaItem? media)
    {
        _media = media;
        _paintMedia?.Invoke();
    }

    private Grid Music()
    {
        var cover = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(10) };
        var note = GlassParts.Icon("IconMusic", 20, "Muted");
        note.HorizontalAlignment = HorizontalAlignment.Center;
        var title = GlassParts.Text("", strong: true);
        var artist = GlassParts.Text("", 12, "Muted");
        var head = new DockPanel { Margin = new Thickness(12, 12, 12, 0), VerticalAlignment = VerticalAlignment.Top };
        var words = Lines(title, artist);
        words.Margin = new Thickness(10, 0, 0, 0);
        head.Children.Add(cover);
        head.Children.Add(words);

        var controls = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 9) };
        var back = Control("Vorheriger Titel", "IconPrevious", MediaAction.Previous, 17);
        var play = Control("Wiedergabe", "IconPlay", MediaAction.Toggle, 22);
        var next = Control("Nächster Titel", "IconNext", MediaAction.Next, 17);
        play.Margin = new Thickness(6, 0, 6, 0);
        var area = new Grid();
        area.Children.Add(head);
        area.Children.Add(controls);
        byte[]? shown = null;
        _paintMedia = () =>
        {
            var media = _media;
            if (!ReferenceEquals(shown, media?.Cover) || media?.Cover is null)
            {
                shown = media?.Cover;
                ImageBrush? image = null;
                try { image = shown is null ? null : IslandCover.Decode(shown)?.Image; }
                catch (Exception ex) when (ex is System.IO.IOException or NotSupportedException or ArgumentException or InvalidOperationException or System.IO.FileFormatException) { }
                if (image is null) cover.SetResourceReference(BackgroundProperty, "Raised");
                else cover.Background = image;
                cover.Child = image is null ? note : null;
            }
            bool playing = media?.Status == Playback.Playing;
            title.Text = media is null ? Ui.Text("Keine Musik") : string.IsNullOrWhiteSpace(media.Title) ? Ui.Text("Unbekannter Titel") : media.Title;
            artist.Text = media?.Artist ?? "";
            artist.Visibility = artist.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            back.IsEnabled = media?.Controls.HasFlag(MediaControls.Previous) == true;
            next.IsEnabled = media?.Controls.HasFlag(MediaControls.Next) == true;
            play.IsEnabled = media?.CanToggle == true;
            GlassParts.SetIcon((Path)play.Content, playing ? "IconPause" : "IconPlay");
            AutomationProperties.SetName(play, Ui.Text(playing ? "Pause" : "Wiedergabe"));
            play.ToolTip = AutomationProperties.GetName(play);
        };
        _paintMedia();
        return area;

        Button Control(string name, string icon, MediaAction action, double size)
        {
            var button = GlassParts.Round(Ui.Text(name), icon, () => MediaRequested?.Invoke(action), 38, size);
            button.Background = Brushes.Transparent;
            var glyph = (Path)button.Content;
            glyph.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Text");
            glyph.StrokeThickness = 1;
            controls.Children.Add(button);
            return button;
        }
    }

    private static string PowerCaption(NexShell.Core.BatteryStatus? battery)
    {
        if (battery is { Percent: int level }) return Ui.Format(battery.Charging ? "{0} % · lädt" : "{0} %", level);
        try { return PowerManager.PowerSupplyStatus == PowerSupplyStatus.Adequate ? Ui.Text("Netzbetrieb") : ""; }
        catch (Exception ex) when (AccessError(ex)) { return ""; }
    }

    private void ReadConnections(CancellationToken token)
    {
        ReadWirelessConnection(token);
        try
        {
            _bluetooth = new ConnectedBluetooth(action => Post(action, token));
            _bluetooth.Changed += snapshot =>
            {
                if (token.IsCancellationRequested) return;
                Connected(RadioKind.Bluetooth, snapshot.Devices.Length switch
                {
                    0 => null, 1 => snapshot.Devices[0].Name, var count => Ui.Format("{0} verbunden", count)
                });
            };
            _bluetooth.Start();
        }
        catch (Exception ex) when (AccessError(ex)) { }
    }

    private void ReadWirelessConnection(CancellationToken token) => _ = Task.Run(() =>
    {
        bool active = false;
        try { active = NetworkInformation.GetInternetConnectionProfile() is { IsWlanConnectionProfile: true }; }
        catch (Exception ex) when (AccessError(ex)) { }
        Post(() => Connected(RadioKind.WiFi, active ? Ui.Text("Verbunden") : null), token);
    });

    private void Connected(RadioKind kind, string? description)
    {
        if (description is null) _connections.Remove(kind);
        else _connections[kind] = description;
        PaintRadios();
    }

    private async Task ReadRadios(CancellationToken token)
    {
        try
        {
            var devices = await Radio.GetRadiosAsync().AsTask(token);
            token.ThrowIfCancellationRequested();
            _radiosRead = true;
            foreach (var group in devices.Where(radio => radio.Kind is RadioKind.WiFi or RadioKind.Bluetooth).GroupBy(radio => radio.Kind))
            {
                _radios[group.Key] = group.ToArray();
                foreach (var radio in group) radio.StateChanged += RadioChanged;
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex) when (AccessError(ex)) { _radiosRead = true; Message("Windows-Funkstatus nicht verfügbar"); }
        PaintRadios();
    }

    private void RadioChanged(Radio sender, object args) => Post(PaintRadios);

    private async Task ChangeRadio(RadioKind kind)
    {
        if (_changingRadio || !_radios.TryGetValue(kind, out var matches) || matches.Length != 1) return;
        var radio = matches[0];
        if (radio.State is not (RadioState.On or RadioState.Off)) return;
        var next = radio.State == RadioState.On ? RadioState.Off : RadioState.On;
        var token = _lifetime.Token;
        _changingRadio = true;
        Message("");
        PaintRadios();
        try
        {
            var access = await Radio.RequestAccessAsync().AsTask(token);
            if (access != RadioAccessStatus.Allowed || await radio.SetStateAsync(next).AsTask(token) != RadioAccessStatus.Allowed)
            {
                Message("Windows hat die Änderung abgelehnt.");
                return;
            }
            for (int attempt = 0; attempt < 8 && radio.State != next; attempt++)
                await Task.Delay(150, token);
            if (radio.State != next) Message("Windows hat den neuen Zustand nicht bestätigt.");
            else if (kind == RadioKind.WiFi)
            {
                _wifiRequest?.Cancel();
                WifiIntroduction();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (AccessError(ex)) { Message("Windows hat die Änderung abgelehnt."); }
        finally
        {
            _changingRadio = false;
            if (!_disposed) PaintRadios();
        }
    }

    private void PaintRadios()
    {
        foreach (var kind in _radioButtons.Keys.Concat(_radioSwitches.Keys))
        {
            var devices = _radios.GetValueOrDefault(kind) ?? [];
            var state = devices.Length == 1 ? devices[0].State : RadioState.Unknown;
            string label = Ui.Text(kind == RadioKind.WiFi ? "WLAN" : "Bluetooth");
            string status = Ui.Text(state switch
            {
                RadioState.On => "Ein", RadioState.Off => "Aus", RadioState.Disabled => "Von Windows gesperrt", _ => "Funkstatus nicht verfügbar"
            });
            string brief = _changingRadio ? Ui.Text("Wird geändert …") : state switch
            {
                RadioState.On or RadioState.Off => status, RadioState.Disabled => Ui.Text("Gesperrt"),
                _ => _radiosRead ? Ui.Text("Nicht verfügbar") : ""
            };
            Control target = _radioSwitches.TryGetValue(kind, out var toggle) ? toggle : _radioButtons[kind];
            // A change in progress ignores further presses. Disabling the switch would throw the keyboard focus away.
            target.IsEnabled = state is RadioState.On or RadioState.Off;
            target.ToolTip = $"{label} · {status}";
            ToolTipService.SetShowOnDisabled(target, true);
            AutomationProperties.SetName(target, label);
            AutomationProperties.SetItemStatus(target, status);
            if (toggle is not null)
            {
                toggle.IsChecked = state switch { RadioState.On => true, RadioState.Off => false, _ => null };
                toggle.Content = brief;
                // Beside a cable the row already says how the PC is connected. A dead switch only cuts that off.
                toggle.Visibility = kind == RadioKind.WiFi && _wired && _radiosRead && devices.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                continue;
            }
            var button = (Button)target;
            button.SetResourceReference(ForegroundProperty, state == RadioState.On ? "ControlTileText" : "Text");
            button.SetResourceReference(BackgroundProperty, state == RadioState.On ? "ControlTileOn" : "Raised");
            GlassParts.Filled(button, state == RadioState.On);
            _radioCaptions[kind].Text = state == RadioState.On && !_changingRadio ? _connections.GetValueOrDefault(kind) ?? brief : brief;
        }
    }

    private bool _wired;

    private void Wifi()
    {
        ConnectionProfile? active = null;
        try { active = NetworkInformation.GetInternetConnectionProfile(); }
        catch (Exception ex) when (AccessError(ex)) { }
        _wired = active is { IsWlanConnectionProfile: false };
        RadioRow("WLAN", "IconWifi", RadioKind.WiFi, active is null ? null
            : active.IsWlanConnectionProfile ? "WLAN-Verbindung aktiv" : "Über Kabel verbunden");

        var refresh = GlassParts.Round(Ui.Text("Liste aktualisieren"), "IconRefresh", () => _ = ReadWifi(true), 32, 14);
        refresh.SetResourceReference(BackgroundProperty, "ControlTile");
        var heading = new DockPanel { Margin = new Thickness(0, 10, 0, 6) };
        DockPanel.SetDock(refresh, Dock.Right);
        heading.Children.Add(refresh);
        var caption = GlassParts.Caption(Ui.Text("Netzwerke"));
        caption.Margin = new Thickness(12, 0, 12, 0);
        heading.Children.Add(caption);
        _content.Children.Add(heading);
        _wirelessList = new GlassParts.Group();
        WifiIntroduction();
        _content.Children.Add(_wirelessList);
        Links(("WLAN-Einstellungen", "IconWifi", SystemPage.Wifi, null));
    }

    private void WifiIntroduction() => WifiState("Die Netzwerkliste benötigt möglicherweise Windows-Standortzugriff.",
        GlassParts.Pill(Ui.Text("Netzwerke anzeigen"), () => _ = ReadWifi(false)));

    private void WifiState(string text, UIElement? action = null, bool busy = false)
    {
        _wirelessNetworks = false;
        _wirelessList?.Clear();
        _wirelessList?.Add(GlassParts.State(Ui.Text(text), busy, _motion, action));
    }

    // Without a list the group itself explains what happened. An existing list stays readable.
    private void WifiFailure(string text)
    {
        if (_wirelessNetworks) { Message(text); return; }
        Message("");
        WifiState(text, GlassParts.Pill(Ui.Text("Erneut versuchen"), () => _ = ReadWifi(false)));
    }

    private bool _wirelessNetworks;

    private async Task ReadWifi(bool scan, WirelessNetwork? change = null)
    {
        if (_wirelessList is not { } target || _page is null) return;
        if (change is not null && _wifiRequest is not null) return;
        _wifiDisclosed = true;
        _wifiRequest?.Cancel();
        var request = CancellationTokenSource.CreateLinkedTokenSource(_page.Token);
        _wifiRequest = request;
        var token = request.Token;
        bool held = target.IsKeyboardFocusWithin;
        if (_wirelessNetworks) Message(change is null ? "Netzwerke werden gelesen …" : "Windows verarbeitet die Verbindungsanfrage …");
        else WifiState("Netzwerke werden gelesen …", busy: true);
        try
        {
            if (change is not null || scan)
            {
                await Task.Run(() =>
                {
                    if (change is not null) WirelessNetworks.Change(change, token);
                    else WirelessNetworks.Refresh(token);
                }, token);
                await Task.Delay(change is null ? 1800 : 850, token);
            }
            var entries = await Task.Run(() => WirelessNetworks.Read(token), token);
            if (change is not null)
            {
                for (int attempt = 0; attempt < 4 && !ConnectionConfirmed(entries, change); attempt++)
                {
                    await Task.Delay(700, token);
                    entries = await Task.Run(() => WirelessNetworks.Read(token), token);
                }
            }
            token.ThrowIfCancellationRequested();
            if (entries.Length == 0) WifiState("Keine sichtbaren WLAN-Netze gemeldet");
            else
            {
                target.Clear();
                _wirelessNetworks = true;
                foreach (var item in entries)
                {
                    string state = Ui.Text(item.Connected ? "Verbunden" : item.Secured ? "Geschützt" : "Offen");
                    UIElement? action = item.Connected || item.Connectable && item.Profile is not null
                        ? GlassParts.Pill(Ui.Text(item.Connected ? "Trennen" : "Verbinden"), () => _ = ReadWifi(false, item)) : null;
                    if (action is not null) AutomationProperties.SetHelpText(action, item.Name);
                    target.Add(GlassParts.Row("IconWifi", item.Name, Ui.Format("{0}, Signal {1} %", state, item.Signal), action));
                }
            }
            Message(change is null || ConnectionConfirmed(entries, change) ? "" : "Windows hat den Verbindungswechsel noch nicht bestätigt.");
        }
        catch (OperationCanceledException) { }
        catch (UnauthorizedAccessException)
        {
            if (!token.IsCancellationRequested) WifiFailure("Windows erlaubt die WLAN-Abfrage nicht. Prüfe den Standortzugriff.");
        }
        catch (Exception ex) when (AccessError(ex))
        {
            if (!token.IsCancellationRequested) WifiFailure("Der WLAN-Adapter ist nicht verfügbar oder Windows hat die Anfrage abgelehnt.");
        }
        finally
        {
            if (ReferenceEquals(_wifiRequest, request)) _wifiRequest = null;
            request.Dispose();
            // The button that was pressed is gone. The keyboard stays in the list instead of starting over.
            if (held && !_disposed && ReferenceEquals(target, _wirelessList) && !IsKeyboardFocusWithin && Window.GetWindow(this)?.IsActive == true)
                _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => target.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)));
        }
    }

    private static bool ConnectionConfirmed(WirelessNetwork[] list, WirelessNetwork requested) =>
        list.Any(item => item.Adapter == requested.Adapter && item.Profile == requested.Profile &&
            StringComparer.Ordinal.Equals(item.Name, requested.Name) && item.Connected) != requested.Connected;

    private void NetworkChanged(object sender) => Post(() =>
    {
        if (_wifiDisclosed && _wifiRequest is null) _ = ReadWifi(false);
        if (_radioCaptions.ContainsKey(RadioKind.WiFi) && _page is { } page) ReadWirelessConnection(page.Token);
    });

    internal Func<CancellationToken, Task<BluetoothDeviceStatus[]>> ReadPairedDevices { get; set; } = ConnectedBluetooth.ReadPaired;

    private void Bluetooth(CancellationToken token)
    {
        RadioRow("Bluetooth", "IconBluetooth", RadioKind.Bluetooth);
        var devices = new StackPanel();
        _content.Children.Add(devices);
        BluetoothDeviceStatus[] connected = [], paired = [];
        _loading = true;
        bool ready = false, connectedFailed = false, pairedLoaded = false, pairedFailed = false, queued = false;
        try
        {
            _bluetooth = new ConnectedBluetooth(action => Post(action, token));
            _bluetooth.Changed += snapshot =>
            {
                if (token.IsCancellationRequested) return;
                connected = snapshot.Devices;
                ready = snapshot.Ready;
                connectedFailed = snapshot.Failed;
                QueueDevices();
            };
            _bluetooth.Start();
        }
        catch (Exception ex) when (AccessError(ex)) { connectedFailed = true; }
        RenderDevices();
        _ = ReadPaired();
        Links(("Gerät hinzufügen", "IconPlus", SystemPage.Bluetooth, null));

        async Task ReadPaired()
        {
            try
            {
                paired = await ReadPairedDevices(token);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (AccessError(ex)) { pairedFailed = true; }
            finally
            {
                pairedLoaded = true;
                if (!token.IsCancellationRequested) QueueDevices();
            }
        }

        // Multiple watcher notifications can describe the same frame.
        void QueueDevices()
        {
            if (queued) return;
            queued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
            {
                queued = false;
                if (token.IsCancellationRequested) return;
                RenderDevices();
                if (!pairedLoaded || !_loading) return;
                _loading = false;
                QueueFit();
            });
        }

        void RenderDevices()
        {
            devices.Children.Clear();
            var others = paired.Where(item => !connected.Any(current => StringComparer.OrdinalIgnoreCase.Equals(current.Key, item.Key))).Take(24).ToArray();
            if (connected.Length > 0) Section("Verbunden", connected.Take(24), "Verbunden", null);
            if (others.Length > 0)
                Section("Gekoppelt", others, ready ? "Gekoppelt" : "Verbindung unbekannt", connectedFailed ? "Verbindung unbekannt" : null);
            if (connected.Length > 0 || others.Length > 0) return;
            bool failed = pairedFailed || connectedFailed;
            devices.Children.Add(GlassParts.Caption(Ui.Text("Meine Geräte")));
            devices.Children.Add(new GlassParts.Group().Add(GlassParts.State(Ui.Text(!pairedLoaded ? "Bluetooth-Status wird geladen …" :
                failed ? "Bluetooth-Status nicht verfügbar" : "Noch kein Gerät gekoppelt"), !pairedLoaded, _motion)));
        }

        void Section(string caption, IEnumerable<BluetoothDeviceStatus> items, string status, string? note)
        {
            devices.Children.Add(GlassParts.Caption(Ui.Text(caption)));
            var group = new GlassParts.Group();
            foreach (var item in items)
            {
                var row = GlassParts.Row(BluetoothIcon(item.Kind), item.Name, note is null ? null : Ui.Text(note));
                AutomationProperties.SetName(row, item.Name);
                AutomationProperties.SetItemStatus(row, Ui.Text(status));
                group.Add(row);
            }
            devices.Children.Add(group);
        }
    }

    private static string BluetoothIcon(BluetoothDeviceKind kind) => kind switch
    {
        BluetoothDeviceKind.Audio => "IconVolume", BluetoothDeviceKind.Phone => "IconPhone",
        BluetoothDeviceKind.Gamepad => "IconGame", BluetoothDeviceKind.Keyboard => "IconKeyboard",
        BluetoothDeviceKind.Mouse => "IconMouse", _ => "IconBluetooth"
    };

    private void RadioRow(string title, string glyph, RadioKind kind, string? detail = null)
    {
        var toggle = Switch(() => _ = ChangeRadio(kind));
        _radioSwitches[kind] = toggle;
        _content.Children.Add(new GlassParts.Group().Add(GlassParts.Row(glyph, Ui.Text(title), detail is null ? null : Ui.Text(detail), toggle)));
    }

    private static ReportedSwitch Switch(Action request)
    {
        var toggle = new ReportedSwitch { IsThreeState = true, IsChecked = null, FontSize = 12, Margin = new Thickness(8, -4, -7, -4) };
        toggle.SetResourceReference(StyleProperty, "ReportedSwitch");
        toggle.Requested += (_, _) => request();
        return toggle;
    }

    /// <summary>Title line above a slim slider. The title line leads to the details if there are any.</summary>
    private static StackPanel Level(TextBlock value, Slider slider, FrameworkElement symbol, FrameworkElement title, Button? link)
    {
        var line = new DockPanel();
        value.Margin = new Thickness(12, 0, 0, 0);
        DockPanel.SetDock(value, Dock.Right);
        line.Children.Add(value);
        line.Children.Add(title);
        FrameworkElement head = line;
        if (link is null) line.Margin = new Thickness(8, 6, 8, 2);
        else
        {
            link.MinHeight = 0;
            link.Height = 26;
            link.Padding = new Thickness(8, 0, 8, 0);
            link.Content = line;
            head = link;
        }
        slider.Style = GlassParts.Style("PartSlider");
        var lane = new DockPanel { Margin = new Thickness(0, 0, 8, 0), Height = 32 };
        symbol.Width = 32;
        DockPanel.SetDock(symbol, Dock.Left);
        lane.Children.Add(symbol);
        lane.Children.Add(slider);
        var body = new StackPanel();
        body.Children.Add(head);
        body.Children.Add(lane);
        return body;
    }

    private FrameworkElement Volume(GlassParts.Group? outputDevices = null)
    {
        var mute = GlassParts.Round(Ui.Text("Stumm"), "IconVolume", () =>
        {
            if (_audio?.Read() is not { } state) return;
            if (!_audio.SetMuted(!state.Muted)) Message("Windows hat die Änderung abgelehnt.");
            RefreshAudio(false);
        }, 32, 18);
        mute.Background = Brushes.Transparent;
        var glyph = (Path)mute.Content;
        var value = GlassParts.Text("", 12, "Muted");
        var slider = new Slider();
        AutomationProperties.SetName(slider, Ui.Text("Systemlautstärke"));

        var title = new DockPanel();
        var name = GlassParts.Text(Ui.Text(outputDevices is null ? "Ton" : "Systemlautstärke"), strong: true);
        DockPanel.SetDock(name, Dock.Left);
        title.Children.Add(name);
        var output = GlassParts.Text("", 12, "Muted");
        output.Margin = new Thickness(8, 1, 0, 0);
        title.Children.Add(output);
        Button? link = null;
        if (outputDevices is null)
        {
            link = GlassParts.Button("PartRow", Ui.Text("Audio-Ausgabe"), () => Show(Page.Audio));
            link.ToolTip = Ui.Text("Audio-Ausgabe");
        }
        var group = Level(value, slider, mute, title, link);
        if (outputDevices is null) group.Margin = new Thickness(6, 5, 6, 5);

        bool read = false;
        slider.ValueChanged += (_, e) =>
        {
            if (read || _disposed || _audio is null) return;
            if (!_audio.SetVolume((int)Math.Round(e.NewValue))) Message("Windows hat die Änderung abgelehnt.");
            RefreshAudio(false);
        };
        _audioRefresh = () =>
        {
            var state = _audio?.Read();
            bool muted = state?.Muted == true;
            read = true;
            slider.IsEnabled = mute.IsEnabled = state is not null;
            // A drag keeps its precise position while Windows reports whole percents.
            if (state is not null && (int)Math.Round(slider.Value) != state.Percent) slider.Value = state.Percent;
            slider.SetResourceReference(ForegroundProperty, state is null ? "DisabledText" : muted ? "Muted" : "SliderFill");
            value.Text = state is null ? Ui.Text("Nicht verfügbar") : muted ? Ui.Text("Stumm") : state.Percent + " %";
            GlassParts.SetIcon(glyph, muted ? "IconVolumeOff" : "IconVolume");
            mute.ToolTip = Ui.Text(muted ? "Ton einschalten" : "Stumm");
            AutomationProperties.SetName(mute, (string)mute.ToolTip);
            read = false;
        };
        _audioCatalog = () =>
        {
            if (outputDevices is null)
            {
                try { output.Text = _audio?.BoundOutputName() is { } name ? DeviceName(name).Name : ""; }
                catch (COMException) { output.Text = ""; }
                return;
            }
            AudioOutput[] entries;
            try { entries = _audio?.RenderDevices() ?? []; }
            catch (COMException) { entries = []; }
            outputDevices.Clear();
            foreach (var item in entries)
            {
                var (label, driver) = DeviceName(item.Name);
                var device = GlassParts.Row("IconVolume", label, driver, item.Default ? GlassParts.Icon("IconCheck", 16, "Accent") : null);
                AutomationProperties.SetName(device, item.Name);
                if (item.Default) AutomationProperties.SetItemStatus(device, Ui.Text("Standardausgabe"));
                outputDevices.Add(device);
            }
            if (entries.Length == 0) outputDevices.Add(GlassParts.State(Ui.Text("Keine Audioausgabe verfügbar"), false, _motion));
        };
        RefreshAudio(true);
        return group;
    }

    // Windows reports "Name (Treiber)".
    private static (string Name, string? Driver) DeviceName(string name)
    {
        int split = name.IndexOf(" (", StringComparison.Ordinal);
        return split > 0 && name.EndsWith(')') ? (name[..split], name[(split + 2)..^1]) : (name, null);
    }

    private Action? _audioCatalog;
    private Display? _brightnessTarget;

    private void RefreshAudio(bool rebind)
    {
        if (rebind) _audio?.Rebind();
        _audioRefresh?.Invoke();
        if (rebind) _audioCatalog?.Invoke();
    }

    private void AudioDetails()
    {
        var devices = new GlassParts.Group();
        _content.Children.Add(new GlassParts.Group().Add(Volume(devices)));
        _content.Children.Add(GlassParts.Caption(Ui.Text("Ausgabegeräte")));
        _content.Children.Add(devices);
        Links(("Toneinstellungen", "IconSettings", SystemPage.Sound, "Standardgerät und App-Mixer"));
    }

    private async Task Brightness(CancellationToken token, bool details, StackPanel host)
    {
        var target = details ? _brightnessTarget ?? _display : _display;
        if (details)
        {
            var displays = NativeWindows.GetDisplays();
            target = displays.FirstOrDefault(display => display.Id == target.Id) ?? _display;
            var screens = new GlassParts.Group();
            if (displays.Count > 1) _content.Children.Add(GlassParts.Caption(Ui.Text("Zielbildschirm")));
            foreach (var item in displays.Count > 1 ? displays : [target])
            {
                string? size = item.Bounds is { } bounds ? $"{bounds.Width} × {bounds.Height}" : null;
                if (displays.Count <= 1) { screens.Add(GlassParts.Row("IconDisplay", item.Name, size)); continue; }
                bool chosen = item.Id == target.Id;
                var choice = GlassParts.Button("PartRow", item.Name, () =>
                {
                    if (chosen) return;
                    _brightnessTarget = item;
                    Show(Page.Display);
                });
                choice.Content = GlassParts.Line(GlassParts.Icon("IconDisplay", 18), GlassParts.Text(item.Name),
                    size is null ? null : GlassParts.Text(size, 12, "Muted"), chosen ? GlassParts.Icon("IconCheck", 16, "Accent") : null);
                if (chosen) AutomationProperties.SetItemStatus(choice, Ui.Text("Zielbildschirm"));
                screens.Add(choice);
            }
            _content.Children.Add(screens);
            if (_content.Children[0] is TextBlock first) first.Margin = new Thickness(12, 0, 12, 6);
            _content.Children.Add(host);
            Links(("Anzeigeeinstellungen", "IconDisplay", SystemPage.Display, null));
        }
        var slider = new Slider { IsEnabled = false };
        slider.SetResourceReference(ForegroundProperty, "DisabledText");
        AutomationProperties.SetName(slider, Ui.Text("Bildschirmhelligkeit"));
        var percent = GlassParts.Text("", 12, "Muted");
        var sun = GlassParts.Icon("IconAppearance", 18);
        var symbol = new Grid();
        sun.HorizontalAlignment = HorizontalAlignment.Center;
        symbol.Children.Add(sun);
        var lane = Level(percent, slider, symbol, GlassParts.Text(Ui.Text(details ? "Bildschirmhelligkeit" : "Helligkeit"), strong: true), null);
        var spaced = new Thickness(0, 12, 0, 0);
        FrameworkElement level;
        if (details) level = new GlassParts.Group { Margin = spaced }.Add(lane);
        else
        {
            var tile = Tile();
            lane.Margin = new Thickness(6, 3, 6, 5);
            tile.Child = lane;
            tile.Margin = new Thickness(0, Gap, 0, 0);
            level = tile;
        }
        if (Dimmable.Contains(target.Id)) host.Children.Add(level);
        else if (details)
            host.Children.Add(new GlassParts.Group { Margin = spaced }.Add(GlassParts.State(Ui.Text("Helligkeit wird geprüft …"), true, _motion)));

        MonitorBrightnessReading? state;
        try
        {
            var reading = MonitorBrightness.Read(target, token);
            // Some monitors answer after many seconds or never. A late answer still brings the slider back.
            if (await Task.WhenAny(reading, Task.Delay(4000, token)) != reading && !token.IsCancellationRequested) Unavailable();
            state = await reading;
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex)
        {
            // Nobody awaits this task, so any escaping error would leave the page loading forever.
            System.Diagnostics.Trace.TraceWarning("NexShell brightness read failed: {0}", ex.GetType().Name);
            state = null;
        }
        if (token.IsCancellationRequested) return;
        if (state is null)
        {
            Unavailable();
            return;
        }
        Dimmable.Add(target.Id);
        slider.Value = state.Percent;
        slider.IsEnabled = true;
        slider.SetResourceReference(ForegroundProperty, "SliderFill");
        percent.Text = state.Percent + " %";
        if (level.Parent is null)
        {
            host.Children.Clear();
            host.Children.Add(level);
        }
        bool busy = false;
        _flushBrightness = () => _ = Last();
        async Task Last()
        {
            try { await state.Set((int)Math.Round(slider.Value), CancellationToken.None); }
            catch (Exception ex) when (AccessError(ex)) { System.Diagnostics.Trace.TraceWarning("NexShell brightness write failed: {0}", ex.GetType().Name); }
        }
        slider.ValueChanged += (_, _) => { if (!busy && !token.IsCancellationRequested) { _brightnessDelay.Stop(); _brightnessDelay.Start(); } };
        _applyBrightness = async (_, _) =>
        {
            _brightnessDelay.Stop();
            if (token.IsCancellationRequested) return;
            busy = true;
            int value = (int)Math.Round(slider.Value);
            try
            {
                bool changed = await state.Set(value, CancellationToken.None);
                if (!token.IsCancellationRequested)
                {
                    var current = changed ? await MonitorBrightness.Read(target, token) : null;
                    if (!token.IsCancellationRequested)
                    {
                        if (current is not null) percent.Text = current.Percent + " %";
                        else Message("Helligkeit konnte nicht bestätigt werden");
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (AccessError(ex)) { Message("Helligkeit konnte nicht bestätigt werden"); }
            finally
            {
                busy = false;
                if (!token.IsCancellationRequested && Math.Round(slider.Value) != value) _brightnessDelay.Start();
            }
        };
        _brightnessDelay.Tick += _applyBrightness;

        void Unavailable()
        {
            Dimmable.Remove(target.Id);
            host.Children.Clear();
            if (details) host.Children.Add(new GlassParts.Group { Margin = spaced }.Add(
                GlassParts.State(Ui.Text("Helligkeit für diesen Bildschirm nicht verfügbar"), false, _motion)));
        }
    }

    private Action? _accessibilityRefresh;

    private void Accessibility()
    {
        var group = new GlassParts.Group();
        AddFeature("Einrastfunktion", SystemAccessibility.StickyKeys, SystemAccessibility.SetStickyKeys);
        AddFeature("Umschalttasten", SystemAccessibility.ToggleKeys, SystemAccessibility.SetToggleKeys);
        _content.Children.Add(group);
        _accessibilityRefresh?.Invoke();
        Links(("Alle Bedienhilfen", "IconAccessibility", SystemPage.Accessibility, null),
            ("Untertitel", "PartCaptions", SystemPage.Captions, null));

        void AddFeature(string label, Func<bool?> read, Func<bool, bool> write)
        {
            var toggle = Switch(() =>
            {
                if (read() is bool state && !write(!state)) Message("Windows hat die Änderung abgelehnt.");
                _accessibilityRefresh?.Invoke();
            });
            AutomationProperties.SetName(toggle, Ui.Text(label));
            group.Add(GlassParts.Row("IconKeyboard", Ui.Text(label), null, toggle));
            _accessibilityRefresh += () =>
            {
                bool? state = read();
                toggle.IsEnabled = state.HasValue;
                toggle.IsChecked = state;
                toggle.Content = Ui.Text(state.HasValue ? state.Value ? "Ein" : "Aus" : "Nicht verfügbar");
                AutomationProperties.SetItemStatus(toggle, (string)toggle.Content);
            };
        }
    }

    private void ParametersChanged(object? sender, PropertyChangedEventArgs e) => Post(() => _accessibilityRefresh?.Invoke());

    private void Energy()
    {
        var group = new GlassParts.Group();
        var battery = SystemPower.Read();
        if (battery is { Percent: int })
            group.Add(GlassParts.Row("IconBattery", Ui.Text("Akku"), null, Value(PowerCaption(battery))));
        else if (PowerCaption(null) is { Length: > 0 } supply)
            group.Add(GlassParts.Row("PartBolt", Ui.Text("Stromversorgung"), null, Value(supply)));
        try
        {
            if (PowerManager.EnergySaverStatus is EnergySaverStatus.On or EnergySaverStatus.Off)
                group.Add(GlassParts.Row("IconBattery", Ui.Text("Energiesparmodus"), null,
                    Value(Ui.Text(PowerManager.EnergySaverStatus == EnergySaverStatus.On ? "Ein" : "Aus"))));
        }
        catch (Exception ex) when (AccessError(ex)) { }
        if (!group.Empty) _content.Children.Add(group);
        Links(("Energieeinstellungen", "IconPower", SystemPage.Energy, null));

        static TextBlock Value(string text) => GlassParts.Text(text, 13, "Muted");
    }

    private void More()
    {
        var own = GlassParts.Button("PartRow", Ui.Text("NexShell-Einstellungen"), _openSettings);
        own.Content = GlassParts.Line(GlassParts.Icon("IconSettings", 18), GlassParts.Text(Ui.Text("NexShell-Einstellungen")));
        _content.Children.Add(new GlassParts.Group().Add(own));
        Links(("VPN", "IconShield", SystemPage.Vpn, null),
        ("Mobiler Hotspot", "PartHotspot", SystemPage.Hotspot, null), ("Projizieren", "PartProject", SystemPage.Projection, null));
    }

    private void Links(params (string Label, string Icon, SystemPage Page, string? Detail)[] links)
    {
        var group = new GlassParts.Group();
        if (_content.Children.Count > 0) group.Margin = new Thickness(0, 12, 0, 0);
        foreach (var link in links) group.Add(Link(link.Label, link.Icon, link.Page, link.Detail));
        _content.Children.Add(group);
    }

    /// <summary>A row that leaves NexShell and opens Windows.</summary>
    private Button Link(string label, string icon, SystemPage page, string? detail = null)
    {
        var link = GlassParts.Button("PartRow", Ui.Text(label), () => _openSystem(page));
        link.Content = GlassParts.Line(GlassParts.Icon(icon, 18), GlassParts.Text(Ui.Text(label)),
            detail is null ? null : GlassParts.Text(Ui.Text(detail), 12, "Muted"), GlassParts.Icon("IconExternal", 14, "Muted"));
        return link;
    }

    private void Message(string status)
    {
        if (_disposed) return;
        _notice.Text = _homeNotice.Text = Ui.Text(status);
        _homeNoticeTile.Visibility = status.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        _noticeRow.Visibility = status.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Post(Action action, CancellationToken token = default)
    {
        if (!Dispatcher.HasShutdownStarted && !token.IsCancellationRequested)
            Dispatcher.BeginInvoke(() => { if (!_disposed && !token.IsCancellationRequested) action(); });
    }

    private static bool AccessError(Exception ex) =>
        ex is COMException or UnauthorizedAccessException or InvalidOperationException or Win32Exception;

    private void ClosePage()
    {
        _page?.Cancel();
        _page?.Dispose();
        _page = null;
        _wirelessList = null;
        _loading = false;
        _wirelessNetworks = false;
        _wifiRequest?.Cancel();
        _wifiDisclosed = false;
        _radioButtons.Clear();
        _radioSwitches.Clear();
        _radioCaptions.Clear();
        _connections.Clear();
        _audioRefresh = _audioCatalog = _accessibilityRefresh = _paintMedia = _paintFocus = null;
        _bluetooth?.Dispose();
        _bluetooth = null;
        // Leaving right after the last step still sends it.
        if (_brightnessDelay.IsEnabled) _flushBrightness?.Invoke();
        _flushBrightness = null;
        _brightnessDelay.Stop();
        if (_applyBrightness is not null) _brightnessDelay.Tick -= _applyBrightness;
        _applyBrightness = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _lifetime.Cancel();
        ClosePage();
        _lifetime.Dispose();
        foreach (var radio in _radios.Values.SelectMany(items => items)) radio.StateChanged -= RadioChanged;
        _radios.Clear();
        _audio?.Dispose();
        _audio = null;
        SystemParameters.StaticPropertyChanged -= ParametersChanged;
        NetworkInformation.NetworkStatusChanged -= NetworkChanged;
    }
}
