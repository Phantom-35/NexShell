using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Phone;
using NexShell.Windows;

namespace NexShell.Desktop;

public partial class NotchWindow : OverlayWindow
{
    private readonly DispatcherTimer _clock = new(DispatcherPriority.Background);
    private readonly DispatcherTimer _progress = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly DispatcherTimer _dragLeave = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private AppSettings _settings = new();
    private NotchPresentation _view = new(false, false, null, null);
    private IReadOnlyList<MediaItem> _sources = [];
    private Func<MediaItem, string> _sourceName = _ => "";
    private ProductivityPanel? _panel;
    private WidgetPanel? _widgetPanel;
    private PhonePanel? _phonePanel;
    private GamingPanel? _gamingPanel;
    private PrivacyPanel? _privacyPanel;
    private bool _privacyStatus;
    private readonly IslandReturn _return = new();
    internal bool Returning => _return.Active;
    protected override bool IgnoreForegroundDismiss => _return.Active;
    internal event Action? QuickMicrophone;
    internal event Action? QuickGameMode;
    internal event Action? QuickTimer;
    internal event Action<bool>? OutsideDismissed;
    private bool ProtectedInteraction => _view.FileDrag || _seekPointer || _phonePanel?.Pairing == true ||
        _privacyPanel?.ProtectOutsideDismiss == true ||
        IsKeyboardFocusWithin && Keyboard.FocusedElement is TextBox;

    protected override bool DismissTransient(bool explicitRequest)
    {
        if (!_view.Expanded || _view.FileDrag || _phonePanel?.Pairing == true ||
            _privacyPanel?.ProtectOutsideDismiss == true || !explicitRequest && ProtectedInteraction) return false;
        _return.Reset();
        if (_showSources)
        {
            _showSources = false;
            ModuleLayoutChanged?.Invoke();
        }
        else if (HasModule) RequestModuleClose(navigate: false);
        else OutsideDismissed?.Invoke(explicitRequest);
        return true;
    }

    protected override void ObserveDismissPointer()
    {
        int tolerance = (int)Math.Ceiling(3 * ScreenScale);
        if (!_return.Observe(NativeWindows.PointerPosition, Environment.TickCount64, tolerance)) return;
        HoverChanged?.Invoke(Surface.IsMouseOver);
    }
    private GamingWorkspace? _gamingWork;
    private bool _gamingCompact;
    /// <summary>A full-screen program lies over the menu bar and hides its clock.</summary>
    internal bool BarCovered { get; set; }
    private bool _blank;
    private GamingWorkspace? _gamingValues;
    private bool _showSources;
    private IReadOnlyList<MediaItem>? _listedSources;
    private bool _animate = true;
    private bool _painting;
    private bool _seekPointer;
    private bool _brightnessPointer;
    private double? _brightnessValue;
    private (long Session, string? Title)? _seekTrack;
    private int _animationVersion;
    private (double Width, double Height, bool Expanded) _shape = (244, 48, false);
    private byte[]? _coverBytes;
    private IslandCover? _cover;
    private CancellationTokenSource? _decoding;
    private readonly SemaphoreSlim _coverWorker = new(1, 1);
    private HwndSource? _powerSource;
    private readonly OverlayChrome _chrome = new() { Body = GlassBody.Island };

    internal event Action? OpenSettings;
    internal event Action? ToggleRequested;
    internal event Action<bool>? HoverChanged;
    internal event Action? ModuleClosed;
    internal event Action? ModuleLayoutChanged;
    internal ProductivityModule? Module => _panel?.Module;
    internal WidgetView? Widget => _widgetPanel?.View;
    internal bool PhoneOpen => _phonePanel is not null;
    internal bool PrivacyOpen => _privacyPanel is not null;
    internal event Action? PrivacyRequested;
    internal bool GamingOpen => _gamingPanel is not null;
    internal bool HasModule => _panel is not null || _widgetPanel is not null || PhoneOpen || GamingOpen || PrivacyOpen || ModeOpen;
    internal event Action? GamingRequested;
    internal event Action? PhoneRequested;
    internal event Action<WidgetView>? WidgetRequested;
    internal event Action<long?, MediaAction, double>? MediaCommand;
    internal event Action<long?>? SourceChanged;
    internal event Action<int>? VolumeCommand;
    internal event Action? MuteCommand;
    internal event Action<double>? BrightnessCommand;
    internal event Action? PowerChanged;
    internal event Action<ProductivityModule>? ProductivityRequested;
    internal event Action<bool>? FileDragChanged;
    internal event Action<string[]>? FilesDropped;

    public NotchWindow()
    {
        InitializeComponent();
        BuildPlaces();
        ConnectDay();
        // Every module view scrolls with the same slim Island bar.
        ModuleHost.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = FindResource("IslandWidgetScrollBar");
        SourcesPanel.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = FindResource("IslandWidgetScrollBar");
        _chrome.TrackBackdrop(Surface, this, PrepareOpening);
        Surface.SizeChanged += (_, _) => FitCorners();
        _clock.Tick += (_, _) => RefreshClock();
        _progress.Tick += (_, _) => { if (ModeActivityHost.IsVisible && _gamingValues is { } values) PaintRun(values); else PaintTimeline(); };
        _dragLeave.Tick += (_, _) =>
        {
            _dragLeave.Stop();
            if (_view.FileDrag) FileDragChanged?.Invoke(false);
        };
        Surface.MouseMove += (_, e) => _chrome.Light(Surface, e.GetPosition(Surface));
        Surface.MouseEnter += (_, _) => HoverChanged?.Invoke(true);
        Surface.MouseLeave += (_, _) =>
        {
            _showSources = false;
            _chrome.ResetLight();
            HoverChanged?.Invoke(false);
        };

        Timeline.AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((_, e) =>
        {
            if (_view.Media is not { CanSeek: true } media || !Timeline.CaptureMouse()) return;
            _seekPointer = true;
            _seekTrack = (media.Id, media.Title);
            MoveSeek(e);
            e.Handled = true;
        }), true);
        Timeline.PreviewMouseMove += (_, e) => { if (_seekPointer) MoveSeek(e); };
        Timeline.AddHandler(PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler((_, e) =>
        {
            if (!_seekPointer) return;
            MoveSeek(e);
            if (_view.Media is { CanSeek: true } media && _seekTrack == (media.Id, media.Title))
                MediaCommand?.Invoke(media.Id, MediaAction.Seek, Timeline.Value);
            CancelSeek();
            e.Handled = true;
        }), true);
        Timeline.LostMouseCapture += (_, _) =>
        {
            if (!_seekPointer) return;
            CancelSeek();
            PaintTimeline();
        };
        Brightness.AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((_, _) =>
        {
            _brightnessPointer = true;
            _brightnessValue = null;
        }), true);
        Brightness.AddHandler(PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler((_, _) =>
        {
            _brightnessPointer = false;
            if (_brightnessValue is double value)
                BrightnessCommand?.Invoke(value);
            _brightnessValue = null;
        }), true);
        Brightness.LostMouseCapture += (_, _) =>
        {
            if (Mouse.LeftButton == MouseButtonState.Pressed)
            {
                _brightnessPointer = false;
                _brightnessValue = null;
            }
        };
        Brightness.ValueChanged += (_, e) =>
        {
            if (_painting)
                return;
            if (_brightnessPointer)
                _brightnessValue = e.NewValue;
            else
                BrightnessCommand?.Invoke(e.NewValue);
        };
    }

    internal nint AttachPower()
    {
        nint handle = new WindowInteropHelper(this).EnsureHandle();
        _powerSource = HwndSource.FromHwnd(handle);
        _powerSource?.AddHook(PowerMessage);
        return handle;
    }

    internal void DetachPower()
    {
        if (_powerSource is { IsDisposed: false } source)
            source.RemoveHook(PowerMessage);
        _powerSource = null;
    }

    private nint PowerMessage(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
    {
        if (SystemPower.IsPowerUpdate(message, wparam))
            Dispatcher.BeginInvoke(() => PowerChanged?.Invoke());

        return 0;
    }

    internal void Update(Display display, AppSettings settings, bool animate, NotchPresentation view,
        IReadOnlyList<MediaItem> sources, Func<MediaItem, string> sourceName, OutputVolume? volume,
        BatteryStatus? battery, BrightnessStatus? brightness, BluetoothSnapshot? bluetooth, GamingWorkspace gaming,
        PrivacyWorkspace privacy, WidgetWorkspace widgets, ProductivityWorkspace productivity, IModes? modes)
    {
        if (view.Hidden)
        {
            Suspend();
            return;
        }
        var layout = settings.Customization.Notch;
        if (_seekPointer && (!view.Expanded || view.FileDrag || view.Media is not { CanSeek: true } seekMedia ||
            _seekTrack != (seekMedia.Id, seekMedia.Title)))
            CancelSeek();
        bool motionChanged = _animate != animate || settings.Customization.MotionPercent != _settings.Customization.MotionPercent;
        _settings = settings;
        _view = view;
        _gamingCompact = gaming.Active && !view.Expanded && view.Notice is null && !view.FileDrag;
        _sources = sources;
        _sourceName = sourceName;
        if (view.Expanded) Details.Visibility = Visibility.Visible;
        PaintActivity(gaming, widgets, productivity, modes);
        _animate = animate;
        bool morph = animate && IsVisible && _shape.Expanded != view.Expanded;
        if (!view.Expanded) GlassToolTipFrame.Close(this);
        FrameworkElement frame = view.Expanded ? Envelope : Surface;
        var clockFrom = morph ? IslandMotion.Bounds(view.Expanded ? CompactTime : ExpandedTime, frame, view.Expanded) : null;
        var coverFrom = morph && view.Media is not null ? IslandMotion.Bounds(view.Expanded ? HeaderCover : LargeCover, frame, view.Expanded) : null;
        if (view.Expanded) ExpandedTime.Opacity = LargeCover.Opacity = 1;
        var material = layout.EffectiveSurface;
        // The compact capsule is limited by its height; the open Island shows the wider corner.
        if (material.Radius >= 20) material = material with { Radius = Math.Min(32, material.Radius + 7) };
        _radius = material.Radius;
        _chrome.TransitionMs = animate ? Theme.Motion(settings, 125) : 0;
        _chrome.Apply(Surface, material, !view.Expanded ? GlassDensity.Compact
            : _activity == IslandActivity.Media && !HasModule && !_showSources && !view.FileDrag
                ? GlassDensity.Media : GlassDensity.Expanded);
        FitCorners();
        IslandPalette.Apply(Surface, view.Media is null ? null : _cover?.Tone);
        int shadow = OverlayChrome.Margin(material);
        AllowDrop = Surface.AllowDrop = settings.Productivity.Shelf && settings.Productivity.ShelfDrop;
        _privacyStatus = privacy.StatusVisible;
        PaintPages(gaming, privacy);
        int width = PageWidth, body = Page?.MeasuredHeight(width) ?? 0;
        double preferredHeight = !HasModule ? 391 + layout.CompactHeight - 48 : body + layout.CompactHeight + BarHeight + RailRoom;
        Envelope.Width = Math.Max(width, Surface.Width) + 2 * shadow + SpringRoom;
        Envelope.Height = Math.Max(preferredHeight, Surface.Height) + 2 * shadow + SpringRoom;
        bool moduleVisible = HasModule && !view.FileDrag;
        ModuleHost.Visibility = LinkVisibility(moduleVisible);
        ModuleHost.Height = Math.Max(0, body - 2 * layout.Surface.BorderWidth);
        if (!moduleVisible && !HasModule) ModuleHost.BeginAnimation(OpacityProperty, null);
        DropZone.Visibility = LinkVisibility(view.FileDrag);
        SourcesPanel.Visibility = LinkVisibility(_showSources && !view.FileDrag && !moduleVisible);
        NotchContent.Visibility = LinkVisibility(!view.FileDrag && !_showSources && !moduleVisible);
        Surface.Margin = new Thickness(shadow, settings.MenuBar ? 0 : shadow, shadow, 0);
        HeaderRow.Height = new GridLength(layout.CompactHeight + RailRoom - 2 * material.BorderWidth);
        Details.Width = width - 2 * IslandParts.Inset - 2;
        if (_showSources && !ReferenceEquals(_listedSources, sources)) PaintSources();

        _painting = true;
        try
        {
            PaintCover(view.Media?.Cover);
            PaintHeader();
            PaintGaming(gaming);
            PaintPrivacy(privacy);
            PaintMedia();
            PaintAtmosphere();
            PaintSystem(volume, battery, brightness, bluetooth);
            PaintTimer(widgets);
            SetShape(motionChanged, body);
            Envelope.Height = Math.Max(Envelope.Height, _shape.Height + 2 * shadow + SpringRoom);
            Choreograph(morph, clockFrom, coverFrom);
            RefreshClock();
            PaintTimeline();
        }
        finally { _painting = false; }

        double ratio = settings.NotchScale / 100d;
        ScaleContent(Stage, settings.NotchScale);
        Present(display, Envelope.Width * ratio, Envelope.Height * ratio, OverlayEdge.Top, layout.EdgeGap);
        _chrome.PresentBackdrop();
        WatchDismiss(view.Expanded && !view.FileDrag);
        if (!_openingScheduled)
        {
            _openingScheduled = true;
            if (!view.Expanded) Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, PrepareLayout);
        }
        bool liveProgress = _activity == IslandActivity.Media && view.Expanded && !view.FileDrag && !moduleVisible && !_showSources && view.Media is { Status: Playback.Playing, Timeline: not null };
        liveProgress |= view.Expanded && ModeActivityHost.Visibility == Visibility.Visible;
        if (liveProgress && !_progress.IsEnabled) _progress.Start();
        else if (!liveProgress) _progress.Stop();
    }

    private bool _openingScheduled;

    private void PrepareLayout()
    {
        if (!IsVisible || IsClosing || _view.Expanded || HasModule || Details.Visibility != Visibility.Collapsed) return;
        if (_activityWidgets is { } widgets && _activityProductivity is { } productivity && _view.Media is null)
            PaintDay(widgets, productivity);
        // Realize templates once, without changing focus, the current page or the compact size.
        foreach (var panel in new FrameworkElement[] { Rail, Details })
        {
            if (panel.Visibility != Visibility.Collapsed) continue;
            panel.Visibility = Visibility.Hidden;
            try { panel.Measure(new Size(PageWidth, double.PositiveInfinity)); }
            finally { panel.Visibility = Visibility.Collapsed; }
        }
    }

    // Transparent space for the overshoot of the spring.
    private const double SpringRoom = 20;
    private FramePulse? _pulse;
    private double _radius = 30;
    private string _content = "";
    private NotchNoticeKind? _message;

    private void FitCorners()
    {
        if (Surface.ActualHeight <= 0) return;
        // In the menu bar it hangs from the edge of the display: straight above, round below.
        bool hangs = _settings.MenuBar;
        double radius = hangs ? Math.Min(_radius, Surface.ActualHeight * .38) : GlassBody.Fit(Surface, _radius);
        double line = Surface.BorderThickness.Left, inner = Math.Max(0, radius - line), above = hangs ? inner : 0;
        var corners = hangs ? new CornerRadius(0, 0, radius, radius) : new CornerRadius(radius);
        if (Surface.CornerRadius != corners) Surface.CornerRadius = corners;
        var border = new Thickness(line, hangs ? 0 : line, line, line);
        if (Surface.BorderThickness != border) Surface.BorderThickness = border;
        var clip = new RectangleGeometry(new Rect(0, -above, Math.Max(0, Surface.ActualWidth - 2 * line),
            Math.Max(0, Surface.ActualHeight - border.Top - line) + above), inner, inner);
        clip.Freeze();
        Body.Clip = clip;
    }

    /// <summary>The clock and the cover travel between both shapes; everything else follows once there is room.</summary>
    private void Choreograph(bool morph, Rect? clock, Rect? cover)
    {
        string content = PageKey;
        bool changed = _content != content;
        _content = content;
        var message = _view.Notice?.Kind;
        bool spoke = _message != message;
        _message = message;
        if (!morph)
        {
            // A message comes and goes with its own width. Its words appear once the shape has room for them.
            if (spoke && _animate && IsVisible && !_view.Expanded)
                foreach (FrameworkElement part in new FrameworkElement[] { HeaderCover, CompactTime, HeaderTitle, HeaderValue, NoticeLevel, CompactDate, Glance, CompactMode, PlayingBars, FocusSlot, GamingValues })
                    if (part.Visibility == Visibility.Visible) IslandMotion.Reveal(part, Theme.Motion(_settings, 70), Theme.Motion(_settings, 150), 0);
            if (!changed || !_animate || !IsVisible || !_view.Expanded) return;
            double change = Theme.Motion(_settings, 220);
            IslandMotion.Reveal(ModuleHost.IsVisible ? ModuleHost : _showSources ? SourcesPanel : NotchContent, 40, change, 8);
            return;
        }
        Surface.UpdateLayout();
        bool open = _view.Expanded;
        double travel = Theme.Motion(_settings, open ? IslandMotion.Open : IslandMotion.Close);
        double fade = Theme.Motion(_settings, open ? 240 : 170), wait = Theme.Motion(_settings, open ? 70 : 60);
        var spring = open ? IslandSpring.Open : IslandSpring.Close;
        FrameworkElement time = open ? ExpandedTime : CompactTime, art = open ? LargeCover : HeaderCover;
        bool timeFlies = clock is not null && time.IsVisible, artFlies = cover is not null && art.IsVisible;
        if (timeFlies) IslandMotion.Fly(time, clock!.Value, open ? Envelope : Surface, open, travel, spring);
        else if (time.IsVisible) IslandMotion.Reveal(time, wait, fade, 0);
        if (artFlies) IslandMotion.Fly(art, cover!.Value, open ? Envelope : Surface, open, travel, spring);
        else if (art.IsVisible) IslandMotion.Reveal(art, wait, fade, 0);
        foreach (FrameworkElement part in new FrameworkElement[] { HeaderTitle, HeaderValue, CompactDate, Glance, CompactMode, PlayingBars, FocusSlot, GamingValues })
            if (part.IsVisible) IslandMotion.Reveal(part, open ? wait : Theme.Motion(_settings, 150), fade, 0); // The clock lands first.
        if (!open)
        {
            // Their compact counterparts have taken over; a fading second copy would read as a ghost.
            if (timeFlies) ExpandedTime.Opacity = 0;
            if (artFlies) LargeCover.Opacity = 0;
            return;
        }
        if (HeaderCover.IsVisible) IslandMotion.Reveal(HeaderCover, wait, fade, 0);
        int order = 0;
        foreach (FrameworkElement part in new FrameworkElement[] { Rail, PageBar, FocusMoment, ClockSide, ModeActivityHost, MediaText, MediaTime, MediaKeys, Day, ModeTiles,
                     SystemGroup, SourcesPanel, ModuleHost })
            if (part.IsVisible) IslandMotion.Reveal(part, wait + Theme.Motion(_settings, 35) * order++, fade, 12);
    }

    private void PaintHeader()
    {
        var media = _view.Media;
        var notice = _view.Notice;
        bool titleInHeader = media is not null && _settings.NotchCompactMedia && !_view.Expanded && notice is null;
        bool art = titleInHeader && !_gamingCompact && _cover is not null;
        InterfaceIcon.Set(HeaderGlyph, _view.FileDrag ? "IconFolder" : notice?.Kind switch
        {
            NotchNoticeKind.Microphone => "IconMic",
            NotchNoticeKind.Clipboard => "IconClipboard",
            NotchNoticeKind.Volume => notice.Detail == "Stumm" ? "IconVolumeOff" : "IconVolume",
            NotchNoticeKind.CriticalBattery or NotchNoticeKind.LowBattery or NotchNoticeKind.Power => "IconBattery",
            NotchNoticeKind.Bluetooth => "IconBluetooth",
            NotchNoticeKind.Focus => "IconClock",
            NotchNoticeKind.Phone => "IconPhone",
            NotchNoticeKind.Reminder => "IconBell",
            NotchNoticeKind.Shelf or NotchNoticeKind.Download => "IconFolder",
            _ => media is null ? "IconClock" : "IconMusic"
        });
        // The open Island shows its tabs here. This row then only speaks for messages and files.
        HeaderTitle.Text = _view.FileDrag ? Ui.Text("Dateiablage") : notice is not null ? Ui.Text(notice.Label)
            : titleInHeader ? media!.Title ?? _sourceName(media) : "NexShell";
        bool clockFirst = !_view.Expanded && notice is null && !_view.FileDrag;
        var mode = clockFirst && !_gamingCompact ? _modes?.Current?.Profile : null;
        bool mediaCompact = titleInHeader && !_gamingCompact;
        bool timer = clockFirst && _activityWidgets?.TimerActive == true;
        if (_gamingCompact) InterfaceIcon.Set(HeaderGlyph, "IconGame");
        else if (mode is not null && !mediaCompact) InterfaceIcon.Set(HeaderGlyph, ModeText.Icon(mode.Kind));
        // Left live slot: the cover, otherwise the running mode.
        bool lead = clockFirst && (mediaCompact || _gamingCompact || mode is not null);
        double slot = lead ? Math.Clamp(_settings.Customization.Notch.CompactHeight - (_settings.MenuBar ? 12 : 16), _settings.MenuBar ? 24 : 26, 40) : 24;
        HeaderCover.Width = HeaderCover.Height = slot;
        HeaderCover.CornerRadius = new CornerRadius(mediaCompact ? Math.Min(10, slot * .32) : slot / 2);
        HeaderCover.Visibility = LinkVisibility(!clockFirst || lead);
        Cover(HeaderCover, HeaderGlyph, art ? _cover?.Image : null);
        if (!art)
        {
            if (lead) HeaderCover.SetResourceReference(Border.BackgroundProperty, mediaCompact ? "IslandDisc" : "AccentFill");
            else HeaderCover.Background = Brushes.Transparent;
        }
        if (lead && !mediaCompact) HeaderGlyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Accent");
        else HeaderGlyph.ClearValue(System.Windows.Shapes.Shape.StrokeProperty);
        Toggle.Padding = clockFirst ? new Thickness(lead ? 7 : 16, 0, 14, 0) : new Thickness(15, 0, 15, 0);
        CompactTime.Margin = new Thickness(lead ? 10 : 0, 0, 0, 0);
        // The menu bar already shows time and date. Only a game covers it and needs its own clock.
        CompactTime.Visibility = LinkVisibility(clockFirst && (!_settings.MenuBar || _gamingCompact && BarCovered));
        CompactTime.FontSize = Math.Clamp(_settings.Customization.Notch.CompactHeight * (mediaCompact ? .44 : .54), 19, 32);
        HeaderTitle.Visibility = LinkVisibility(!clockFirst || mediaCompact && !string.IsNullOrWhiteSpace(media?.Title));
        HeaderTitle.FontWeight = mediaCompact ? FontWeights.Normal : FontWeights.SemiBold;
        HeaderTitle.Margin = new Thickness(mediaCompact ? 12 : 9, 0, notice is not null ? 14 : 0, 0);
        HeaderValue.Visibility = LinkVisibility(!clockFirst);
        // Right live slots: running mode beside music, focus ring, playback.
        CompactMode.Visibility = LinkVisibility(mode is not null && mediaCompact);
        if (mode is not null) InterfaceIcon.Set(CompactMode, ModeText.Icon(mode.Kind));
        bool idle = clockFirst && !mediaCompact && !_gamingCompact && !timer && !_privacyStatus && _view.ShelfCount == 0;
        _compactMode = idle && mode is not null ? ModeWorkspace.Name(mode) : null;
        PaintGlance(idle && _compactMode is null);
        bool glance = Glance.Visibility == Visibility.Visible;
        CompactDate.Visibility = LinkVisibility(idle && !glance && (!_settings.MenuBar || _compactMode is not null));
        _blank = idle && !glance && _settings.MenuBar && _compactMode is null;
        bool playing = media?.Status == Playback.Playing;
        PlayingBars.Visibility = LinkVisibility(mediaCompact);
        PlayingBars.Opacity = playing ? 1 : .6;
        PlayingBars.Set(playing, _animate);
        Chevron.Visibility = LinkVisibility(_view.Expanded);
        GamingValues.HorizontalAlignment = HorizontalAlignment.Right;
        HeaderCover.ToolTip = mediaCompact ? media?.Title ?? "" : null;
        GamingValues.Visibility = LinkVisibility(_gamingCompact);
        HeaderTitle.ToolTip = HeaderTitle.Text;
        HeaderValue.Text = notice is null || _view.FileDrag ? "" : notice.Kind == NotchNoticeKind.Volume ? Ui.Text(notice.Detail) : notice.Detail;
        ShelfBadge.Visibility = LinkVisibility(_view.ShelfCount > 0 && !_view.Expanded && notice is null);
        ShelfCount.Text = _view.ShelfCount.ToString(CultureInfo.CurrentCulture);
        ShelfBadge.ToolTip = Ui.Format("{0} Dateien in der Ablage", _view.ShelfCount);
        // Muted keeps the empty meter, and the number has room for 100 %. The shape stays still while the level moves.
        bool isLevel = notice?.Kind == NotchNoticeKind.Volume;
        NoticeLevel.Visibility = LinkVisibility(isLevel);
        HeaderValue.MinWidth = isLevel ? 46 : 0;
        if (isLevel && notice is not null)
        {
            _ = int.TryParse(notice.Detail.TrimEnd(' ', '%'), CultureInfo.InvariantCulture, out int amount);
            NoticeMeter.Width = NoticeLevel.Width * Math.Clamp(amount, 0, 100) / 100;
        }
        AutomationProperties.SetName(Toggle, Ui.Text(_view.Expanded ? "Notch einklappen" : "Notch ausklappen"));
        AutomationProperties.SetHelpText(Toggle, clockFirst
            ? string.Join(" · ", new[] { LocalTime(), _gamingCompact ? "Gaming" : titleInHeader ? media?.Title : null }.OfType<string>())
            : $"{HeaderTitle.Text} · {HeaderValue.Text}");
    }

    private void PaintMedia()
    {
        var media = _view.Media;
        if (media is null)
            return;
        Cover(LargeCover, LargeGlyph, _cover?.Image);
        MediaTitle.Text = media.Title ?? Ui.Text("Unbekannter Titel");
        MediaTitle.ToolTip = MediaTitle.Text;
        MediaArtist.Text = string.Join(" · ", new[] { media.Artist, media.Album }.OfType<string>());
        MediaArtist.Visibility = MediaArtist.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        MediaArtist.ToolTip = MediaArtist.Text;
        PlaybackGlyph.Data = (Geometry)FindResource(media.Status == Playback.Playing ? "IconPause" : "IconPlay");
        PlayPause.ToolTip = Ui.Text(media.Status == Playback.Playing ? "Wiedergabe pausieren" : "Wiedergabe starten");
        AutomationProperties.SetName(PlayPause, (string)PlayPause.ToolTip);
        PlayPause.IsEnabled = media.CanToggle;
        Previous.IsEnabled = media.Controls.HasFlag(MediaControls.Previous);
        Next.IsEnabled = media.Controls.HasFlag(MediaControls.Next);
        SourcePicker.Visibility = _sources.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        SourcePicker.ToolTip = Ui.Format("{0} Medienquellen", _sources.Count);
        Timeline.Visibility = media.CanSeek ? Visibility.Visible : Visibility.Collapsed;
        Progress.Visibility = !media.CanSeek && media.Timeline?.Duration is not null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PaintTimeline()
    {
        if (_view.Media is not { } media || !_view.Expanded)
            return;
        bool painting = _painting;
        _painting = true;
        try
        {
            var timeline = media.Timeline;
            if (timeline is null)
            {
                Elapsed.Text = Duration.Text = "–";
                Progress.Value = 0;
                return;
            }

            var position = timeline.Elapsed(DateTimeOffset.UtcNow, media.Status == Playback.Playing);
            var duration = timeline.Duration;
            Progress.Maximum = Math.Max(1, duration?.TotalSeconds ?? position.TotalSeconds);
            Progress.Value = duration is null ? 0 : position.TotalSeconds;
            if (!_seekPointer && media.CanSeek)
            {
                Timeline.Maximum = Progress.Maximum;
                Timeline.Value = Math.Min(position.TotalSeconds, Timeline.Maximum);
            }
            if (!_seekPointer)
                Elapsed.Text = FormatTime(position);
            Duration.Text = duration is { } length ? "−" + FormatTime(MaxRemaining(length, position)) : "–";
        }
        finally { _painting = painting; }
    }

    private static TimeSpan MaxRemaining(TimeSpan length, TimeSpan position) => length > position ? length - position : TimeSpan.Zero;

    private void PaintSystem(OutputVolume? volume, BatteryStatus? battery, BrightnessStatus? brightness, BluetoothSnapshot? bluetooth)
    {
        VolumePanel.Visibility = volume is null ? Visibility.Collapsed : Visibility.Visible;
        if (volume is not null)
        {
            if (!Volume.IsMouseCaptureWithin) Volume.Value = volume.Percent;
            VolumeValue.Text = $"{volume.Percent} %";
            InterfaceIcon.Set(Mute, volume.Muted ? "IconVolumeOff" : "IconVolume");
            AutomationProperties.SetName(Mute, Ui.Text(volume.Muted ? "Stummschaltung aufheben" : "Stummschalten"));
        }

        BrightnessPanel.Visibility = brightness is null ? Visibility.Collapsed : Visibility.Visible;
        if (brightness is not null)
        {
            if (!_brightnessPointer) Brightness.Value = brightness.Percent;
            BrightnessValue.Text = $"{brightness.Percent} %";
        }
        StatusPanel.Visibility = battery is not null || bluetooth is { Ready: true } ? Visibility.Visible : Visibility.Collapsed;
        SystemGroup.Visibility = LinkVisibility(volume is not null || brightness is not null || StatusPanel.Visibility == Visibility.Visible);
        BatteryText.Text = battery is null ? "" : string.Join(" · ", new[]
        {
            battery.Percent is int percent ? Ui.Format("Akku {0} %", percent) : Ui.Text("Akku"),
            battery.Charging ? Ui.Text("Lädt") : battery.PluggedIn == true ? Ui.Text("Netzbetrieb") : null
        }.OfType<string>());
        BatteryText.ToolTip = battery?.Remaining is { } rest ? Ui.Format("Geschätzte Restlaufzeit: {0} min", (int)rest.TotalMinutes) : BatteryText.Text;
        BluetoothText.Text = bluetooth is not { Ready: true } ? "" : bluetooth.Devices.Length switch
        {
            0 => Ui.Text("Bluetooth · getrennt"),
            1 => bluetooth.Devices[0].Name,
            _ => Ui.Format("Bluetooth · {0} verbunden", bluetooth.Devices.Length)
        };
        BluetoothText.ToolTip = bluetooth?.Devices.Length > 0
            ? string.Join("\n", bluetooth.Devices.Select(device => $"{device.Name} ({(device.LowEnergy ? "LE" : "Classic")})"))
            : BluetoothText.Text;
    }

    private string? _compactMode;
    // In the menu bar the Island is as wide as what it shows. A fixed width looked like a stretched strip.
    private int HeaderWidth(int least = 150, int most = 330)
    {
        Toggle.Width = double.NaN;
        Toggle.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double wanted = Toggle.DesiredSize.Width;
        Toggle.InvalidateMeasure();
        return (int)Math.Clamp(Math.Ceiling(wanted) + 4, Glance.Visibility == Visibility.Visible ? 64 : least, most);
    }

    private void SetShape(bool motionChanged, int body)
    {
        var layout = _settings.Customization.Notch;
        // Only the activity needs a measured height. Pages and file drops already supply their own.
        if (_view.Expanded && !_view.FileDrag && !HasModule)
            Details.Measure(new Size(Details.Width, double.PositiveInfinity));
        var next = (_view.Expanded ? PageWidth : _view.Notice is not null ? HeaderWidth(Math.Min(150, layout.ExpandedWidth - 12), layout.ExpandedWidth - 12)
            : _blank ? 132
            : _gamingCompact ? GamingWidth(layout.ExpandedWidth - 12)
            : _settings.MenuBar && (_privacyStatus || Glance.Visibility == Visibility.Visible || _view.Media is not null && _settings.NotchCompactMedia) ? HeaderWidth()
            : _privacyStatus || _view.Media is not null && _settings.NotchCompactMedia ? Math.Min(layout.ExpandedWidth - 12, layout.CompactWidth + (_activityWidgets?.TimerActive == true || _modes?.Current is not null ? 124 : 84)) : layout.CompactWidth,
            !_view.Expanded ? layout.CompactHeight : layout.CompactHeight + (int)(BarHeight + RailRoom) +
                (_view.FileDrag ? 97 : HasModule ? body : (int)Math.Ceiling(Details.DesiredSize.Height) + 20), _view.Expanded);
        // The small header is laid out for its final width at once and stays centered. Otherwise the words shorten to dots
        // and slide along while the shape grows around them.
        Toggle.HorizontalAlignment = next.Item3 ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
        Toggle.Width = next.Item3 ? double.NaN : Math.Max(0, next.Item1 - Surface.BorderThickness.Left - Surface.BorderThickness.Right);
        if (_shape == next && !motionChanged)
            return;

        int version = ++_animationVersion;
        bool morph = _shape.Expanded != next.Item3;
        bool shrinks = next.Item1 < _shape.Width || next.Item2 < _shape.Height;
        var before = _shape;
        _shape = next;
        double milliseconds = IsVisible && _animate ? Theme.Motion(_settings, !morph ? IslandMotion.Change : _view.Expanded ? IslandMotion.Open : IslandMotion.Close) : 0;
        var spring = morph && _view.Expanded ? IslandSpring.Open : IslandSpring.Close;
        if (_view.Expanded)
            Details.Visibility = Visibility.Visible;
        Details.IsHitTestVisible = _view.Expanded && ModuleHost.Visibility != Visibility.Visible;
        Details.IsEnabled = Details.IsHitTestVisible;

        Animate(Surface, WidthProperty, next.Item1, milliseconds, spring: spring);
        Animate(Surface, HeightProperty, next.Item2, milliseconds, () =>
        {
            if (version != _animationVersion) return;
            if (IsVisible)
                Dispatcher.BeginInvoke(() => { if (IsVisible && version == _animationVersion) ModuleLayoutChanged?.Invoke(); });
        }, spring: morph && _view.Expanded ? IslandSpring.Height : null);
        Settle(milliseconds, shrinks, morph, shrinks ? before : next);
        (_pulse ??= new(Surface)).Run(milliseconds);
        var rotate = (RotateTransform)Chevron.RenderTransform;
        if (rotate.IsFrozen)
        {
            rotate = rotate.CloneCurrentValue();
            Chevron.RenderTransform = rotate;
        }
        double oldAngle = rotate.Angle;
        rotate.BeginAnimation(RotateTransform.AngleProperty, null);
        rotate.Angle = _view.Expanded ? 180 : 0;
        if (milliseconds > 0)
            rotate.BeginAnimation(RotateTransform.AngleProperty, Transition(oldAngle, rotate.Angle, milliseconds));

        // Opening content reveals itself piece by piece; closing content leaves before the shape does.
        Animate(Details, OpacityProperty, _view.Expanded ? 1 : 0, _view.Expanded ? 0 : milliseconds * .2, () =>
        {
            if (version == _animationVersion && !_view.Expanded)
                Details.Visibility = Visibility.Collapsed;
        });
    }

    // The live glass belongs to another window and trails a moving shape by a few frames. The body closes
    // for the journey and clears up again once both agree.
    private void Settle(double milliseconds, bool shrinks, bool morph, (double Width, double Height, bool Expanded) large)
    {
        MotionBody.BeginAnimation(OpacityProperty, null);
        if (milliseconds <= 0 || SystemParameters.HighContrast ||
            _settings.Customization.Notch.EffectiveSurface.Material != SurfaceMaterial.Glass) return;
        // The body shows what lies below it from the first picture on. A plain dark one would turn into glass before the eyes.
        var scenery = Scenery(large.Width, large.Height);
        MotionBody.Background = scenery ?? (Brush)GlassBody.Island.Solid(IslandPalette.IsLight(Surface));
        bool light = IslandPalette.IsLight(Surface);
        var body = GlassBody.Island;
        // The tint of the open body. The surface itself may still wear the one of the closed Island.
        MotionBody.Child = scenery is null ? null : new Border { Background = body.Fill(light ? body.Light : body.Dark,
            (byte)Math.Round(255 * LensModel.Tint(_settings.Customization.Notch.EffectiveSurface.Opacity, light, true)), light) };
        var hold = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        // Clear glass next to a black body looks as if it still had to load. The shape is almost complete after a third
        // of the spring, so the glass clears up on the way.
        bool clear = _view.Expanded && LiquidLens.Enabled;
        // Without its scenery a page change stays clear: a dark flash would be worse than the late edge of the glass.
        if (clear && !morph && scenery is null) return;
        const double cover = 1; // The glass follows below it, unseen.
        double until = clear ? milliseconds * .40 : milliseconds + 80, fade = Theme.Motion(_settings, clear ? 170 : 220);
        // A shrinking shape closes at once, or the glass is seen running ahead inside it.
        hold.KeyFrames.Add(new LinearDoubleKeyFrame(cover, TimeSpan.FromMilliseconds(shrinks || scenery is not null ? 0 : 40)));
        hold.KeyFrames.Add(new LinearDoubleKeyFrame(cover, TimeSpan.FromMilliseconds(until)));
        hold.KeyFrames.Add(new EasingDoubleKeyFrame(0, TimeSpan.FromMilliseconds(until + fade), new CubicEase { EasingMode = EasingMode.EaseOut }));
        MotionBody.BeginAnimation(OpacityProperty, hold);
    }

    private void PrepareOpening(LiquidLens.Scene scene)
    {
        if (_animate && !_view.Expanded && !SystemParameters.HighContrast && OpeningRoom() is { } area)
            scene.Prepare(area.Room, area.Scale);
    }

    private (PixelRect Room, double Scale)? OpeningRoom()
    {
        if (PresentationSource.FromVisual(Envelope) is null) return null;
        Point start = Envelope.PointToScreen(new Point()), end = Envelope.PointToScreen(new Point(Envelope.ActualWidth, Envelope.ActualHeight));
        double scale = (end.X - start.X) / Math.Max(1, Envelope.ActualWidth), top = start.Y + Surface.BorderThickness.Top * scale;
        if (scale <= 0) return null;
        var room = new PixelRect((int)Math.Round(start.X), (int)Math.Round(top), (int)Math.Round(end.X - start.X), (int)Math.Round(end.Y - top));
        return (room, scale);
    }

    private ImageBrush? Scenery(double width, double height)
    {
        if (OpeningRoom() is not { } area) return null;
        var (room, scale) = area;
        var shape = new PixelRect(room.X + (int)((room.Width - width * scale) / 2), room.Y, (int)(width * scale), (int)(height * scale));
        if (_chrome.Below(room)?.Blurred(room, shape, IslandPalette.IsLight(Surface), scale) is not { } picture) return null;
        RenderOptions.SetBitmapScalingMode(MotionBody, BitmapScalingMode.HighQuality);
        // The body grows from the middle of the upper edge, so the picture stays in place on the screen.
        var brush = new ImageBrush(picture) { Stretch = Stretch.None, AlignmentX = AlignmentX.Center, AlignmentY = AlignmentY.Top };
        brush.Freeze();
        return brush;
    }

    internal void PaintGaming(GamingWorkspace work)
    {
        if (_activity == IslandActivity.Gaming && ModeActivityHost.Visibility == Visibility.Visible) PaintRun(work);
        if (!_gamingCompact || !work.Active) return;
        var metrics = Enum.GetValues<GamingMetric>().Where(bit => work.Options.Compact.HasFlag(bit)).ToArray();
        while (GamingValues.Children.Count > metrics.Length + 1) GamingValues.Children.RemoveAt(GamingValues.Children.Count - 1);
        while (GamingValues.Children.Count < metrics.Length + 1) GamingValues.Children.Add(new MetricCell());
        string shape = "";
        for (int i = 0; i < metrics.Length; i++)
        {
            var (label, value) = metrics[i] switch
            {
                GamingMetric.Fps => ("FPS", GamingPanel.Numeric(work.Fps)),
                GamingMetric.Gpu => ("GPU", GamingPanel.Percent(work.Gpu?.Busy)),
                GamingMetric.Vram => ("VRAM", GamingPanel.Percent(work.Gpu?.DedicatedPercent)),
                GamingMetric.Cpu => ("CPU", GamingPanel.Percent(work.Latest?.Cpu.Usage)),
                GamingMetric.Ram => ("RAM", GamingPanel.Percent(work.Latest?.Ram?.Usage)),
                _ => ("", GamingPanel.Numeric(work.Gpu?.Temperature, " °C"))
            };
            // A value nobody measures, such as FPS before a game runs, takes no room.
            bool known = value != "—";
            ((MetricCell)GamingValues.Children[i]).Paint(label, value, known && (_painting || i < _gamingRoom));
            shape += known ? value.Length.ToString(CultureInfo.InvariantCulture) : "-";
        }
        bool none = shape.All(sign => sign == '-');
        ((MetricCell)GamingValues.Children[^1]).Paint(_modes?.Current is { } run ? ModeWorkspace.Name(run.Profile) : Ui.Text("Zocken"), "", none);
        if (_gamingShape == shape) return;
        _gamingShape = shape;
        if (!_painting) ModuleLayoutChanged?.Invoke();
    }

    private string? _gamingShape;
    private int _gamingRoom;

    /// <summary>As wide as its values. What finds no room beside the other signs leaves from the right.</summary>
    private int GamingWidth(int most)
    {
        _gamingRoom = GamingValues.Children.Count;
        for (int i = GamingValues.Children.Count - 2; i > 0; i--)
        {
            Toggle.Width = double.NaN;
            Toggle.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (Toggle.DesiredSize.Width + 4 <= most) break;
            GamingValues.Children[i].Visibility = Visibility.Collapsed;
            _gamingRoom = i;
        }
        return HeaderWidth(150, most);
    }

    private sealed class MetricCell : StackPanel
    {
        private readonly SoftText _label = new() { FontSize = 12, TextWrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center };
        private readonly SoftText _value = new() { FontSize = 14, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center };

        public MetricCell()
        {
            Orientation = Orientation.Horizontal;
            Margin = new Thickness(14, 0, 0, 0);
            _label.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            _value.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
            Children.Add(_label);
            Children.Add(_value);
        }

        public void Paint(string label, string value, bool visible)
        {
            _label.Text = label;
            _value.Text = value;
            _value.Margin = new Thickness(label.Length > 0 && value.Length > 0 ? 5 : 0, 0, 0, 0);
            Visibility = LinkVisibility(visible);
        }
    }

    internal void PaintPhone(PhoneWorkspace work)
    {
        var device = work.Device;
        bool pending = work.Pending is not null;
        bool remote = device is not null && (device.Permissions & (PhonePermission.Trackpad | PhonePermission.Slides | PhonePermission.Media)) != 0;
        var active = work.Items.FirstOrDefault(x => x.State == TransferState.Active);
        PhoneBadge.Visibility = LinkVisibility(!_view.Hidden && !_view.FileDrag && (device is not null || pending));
        PhoneBadge.Text = active is { Size: > 0 } ? $"{100 * active.Sent / active.Size}%"
            : pending ? "↗" : remote ? Ui.Text("Fernsteuerung") : "↔";
        PhoneBadge.ToolTip = pending ? Ui.Text("Verbindungsanfrage") : remote
            ? Ui.Format("Fernsteuerung · {0}", device?.Name) : device?.Name;
    }

    internal void PaintTimer(WidgetWorkspace widgets)
    {
        bool visible = widgets.TimerActive && !_view.FileDrag && !_view.Hidden;
        string remaining = visible ? WidgetPanel.Duration(widgets.TimerSeconds) : "";
        FocusRing.Visibility = FocusBadge.Visibility = LinkVisibility(visible && !_view.Expanded && _view.Notice is null);
        FocusMoment.Visibility = LinkVisibility(visible && _view.Expanded && _activity != IslandActivity.Focus &&
            !HasModule && !_showSources && _activity != IslandActivity.Gaming);
        if (FocusMoment.Visibility == Visibility.Visible)
        {
            FocusMomentName.Text = widgets.TimerName;
            FocusMomentLabel.Text = remaining;
            MomentRing.Set(widgets.Progress, !widgets.TimerRunning);
            AutomationProperties.SetName(FocusMoment, $"{widgets.TimerName} · {remaining}");
        }
        if (_activity == IslandActivity.Focus && _view.Expanded && ModeActivityHost.Visibility == Visibility.Visible && _gamingValues is { } values) PaintRun(values);
        if (!visible) return;
        FocusBadge.Text = remaining;
        FocusRing.Set(widgets.Progress, !widgets.TimerRunning);
        FocusBadge.ToolTip = Ui.Text("Fokus-Timer");
    }

    private static void Animate(UIElement target, DependencyProperty property, double value, double milliseconds, Action? complete = null, IEasingFunction? spring = null)
    {
        double from = (double)target.GetValue(property);
        target.BeginAnimation(property, null);
        target.SetValue(property, value);
        if (milliseconds <= 0 || Math.Abs(from - value) < 0.001)
        {
            complete?.Invoke();
            return;
        }
        var transition = Transition(from, value, milliseconds);
        if (spring is not null) transition.EasingFunction = spring;
        if (complete is not null)
            transition.Completed += (_, _) => complete();
        target.BeginAnimation(property, transition);
    }

    private static DoubleAnimation Transition(double from, double to, double milliseconds) =>
        Motion.Curve(from, to, milliseconds);

    private void PaintCover(byte[]? bytes)
    {
        if (ReferenceEquals(_coverBytes, bytes))
            return;
        _decoding?.Cancel();
        _coverBytes = bytes;
        _cover = null;
        if (bytes is null)
        {
            SwapAlbumImage(null);
            return;
        }
        var request = new CancellationTokenSource();
        _decoding = request;
        _ = DecodeCoverAsync(bytes, request);
    }

    private async Task DecodeCoverAsync(byte[] bytes, CancellationTokenSource request)
    {
        var token = request.Token;
        try
        {
            await _coverWorker.WaitAsync(token);
            IslandCover? decoded;
            try { decoded = await Task.Run(() => IslandCover.Decode(bytes), token); }
            finally { _coverWorker.Release(); }
            if (token.IsCancellationRequested || !ReferenceEquals(_coverBytes, bytes))
                return;
            _cover = decoded;
            if (IsVisible)
            {
                IslandPalette.Apply(Surface, decoded?.Tone);
                PaintHeader();
                Cover(LargeCover, LargeGlyph, decoded?.Image);
                PaintAtmosphere();
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or NotSupportedException or ArgumentException or
                                   InvalidOperationException or System.Runtime.InteropServices.ExternalException)
        {
            if (!token.IsCancellationRequested && ReferenceEquals(_coverBytes, bytes))
            {
                SwapAlbumImage(null);
                PaintAtmosphere();
            }
        }
        finally
        {
            if (_decoding == request)
                _decoding = null;
            request.Dispose();
        }
    }

    /// <summary>The cover lights the glass from its own side. It is a blurred copy of the picture, never of the desktop.</summary>
    private void PaintAtmosphere()
    {
        bool open = _view.Expanded && _activity == IslandActivity.Media && !_showSources && !HasModule;
        bool compact = !_view.Expanded && _settings.NotchCompactMedia && _view.Notice is null && !_gamingCompact;
        bool show = (open || compact) && _view.Media is not null && !_view.FileDrag && !SystemParameters.HighContrast;
        AlbumImages.Visibility = LinkVisibility(show);
        if (!show || _cover is not null || _decoding is null)
            SwapAlbumImage(!show ? null : IslandPalette.IsLight(Surface) ? _cover?.GlowLight : _cover?.GlowDark);
    }

    private void SwapAlbumImage(ImageBrush? image)
    {
        if (ReferenceEquals(NewCoverImage.Background, image))
        {
            if (AlbumImages.Visibility != Visibility.Visible)
            {
                NewCoverImage.BeginAnimation(OpacityProperty, null);
                OldCoverImage.BeginAnimation(OpacityProperty, null);
                OldCoverImage.Background = null;
            }
            return;
        }
        var old = NewCoverImage.Background;
        NewCoverImage.BeginAnimation(OpacityProperty, null);
        OldCoverImage.BeginAnimation(OpacityProperty, null);
        NewCoverImage.Background = image;
        OldCoverImage.Background = null;
        if (!_animate || AlbumImages.Visibility != Visibility.Visible) return;
        OldCoverImage.Background = old;
        double duration = Theme.Motion(_settings, 240);
        if (image is not null) NewCoverImage.BeginAnimation(OpacityProperty, Motion.Curve(0, 1, duration));
        if (old is not null)
        {
            var fade = Motion.Curve(1, 0, duration);
            fade.Completed += (_, _) =>
            {
                if (ReferenceEquals(OldCoverImage.Background, old))
                    OldCoverImage.Background = null;
            };
            OldCoverImage.BeginAnimation(OpacityProperty, fade);
        }
    }

    private static void Cover(Border frame, UIElement glyph, ImageBrush? image)
    {
        if (image is null && frame.Background is ImageBrush)
            frame.ClearValue(Border.BackgroundProperty);
        else if (image is not null && !ReferenceEquals(frame.Background, image))
            frame.Background = image;
        glyph.Visibility = image is null ? Visibility.Visible : Visibility.Hidden;
    }

    private static string FormatTime(TimeSpan time) => time.TotalHours >= 1
        ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}" : $"{time.Minutes}:{time.Seconds:00}";

    private static string LongDate() => DateTime.Now.ToString(CultureInfo.CurrentCulture.TwoLetterISOLanguageName == "de" ? "dddd, d. MMMM" : "dddd, MMMM d", CultureInfo.CurrentCulture);

    private static string LocalTime() => DateTime.Now.ToString("t", CultureInfo.CurrentCulture);

    internal void RefreshClock()
    {
        _clock.Stop();
        if (_view.Hidden || _view.FileDrag)
            return;
        var now = DateTime.Now;
        string time = now.ToString("t", CultureInfo.CurrentCulture);
        CompactTime.Text = time;
        ExpandedTime.Text = time;
        CompactDate.Text = _compactMode ?? now.ToString(CultureInfo.CurrentCulture.TwoLetterISOLanguageName == "de" ? "ddd, d. MMM" : "ddd, MMM d", CultureInfo.CurrentCulture);
        HomeDate.Text = LongDate();
        if (!_painting && GlanceStale) Dispatcher.BeginInvoke(() => ModuleLayoutChanged?.Invoke());
        _clock.Interval = TimeSpan.FromMilliseconds(60000 - now.Second * 1000 - now.Millisecond);
        _clock.Start();
    }

    private void ToggleClicked(object sender, RoutedEventArgs e) => ToggleRequested?.Invoke();

    internal void PaintPrivacy(PrivacyWorkspace work)
    {
        bool output = work.Streaming || work.Recording;
        var label = work.Streaming ? "Stream läuft" : work.Recording ? work.Paused ? "Aufnahme pausiert" : "Aufnahme läuft" : "Windows-Mikrofon stumm";
        PrivacyBadge.Visibility = LinkVisibility(work.StatusVisible);
        PrivacyBadge.Text = output
            ? "● " + PrivacyPanel.Duration(work.Streaming ? work.Stream : work.Record)
            : Ui.Text("Mic aus");
        PrivacyBadge.Foreground = !output ? (Brush)FindResource("Accent")
            : SystemParameters.HighContrast ? SystemColors.WindowTextBrush : (Brush)FindResource("RecordingDot");
        AutomationProperties.SetName(PrivacyBadge, Ui.Text(label));
        PrivacyBadge.ToolTip = Ui.Text(label);
    }

    private static Visibility LinkVisibility(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private void FileDragOver(object sender, DragEventArgs e)
    {
        bool allowed = false;
        try
        {
            allowed = Surface.AllowDrop && e.AllowedEffects.HasFlag(DragDropEffects.Copy)
                && e.Data.GetDataPresent(DataFormats.FileDrop, autoConvert: false);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException) { }
        e.Effects = allowed ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
        _dragLeave.Stop();
        if (_view.FileDrag != allowed) FileDragChanged?.Invoke(allowed);
    }

    private void FileDragLeave(object sender, DragEventArgs e)
    {
        if (_view.FileDrag)
        {
            _dragLeave.Stop();
            _dragLeave.Start();
        }
    }

    private void FilesDrop(object sender, DragEventArgs e)
    {
        _dragLeave.Stop();
        e.Effects = DragDropEffects.None;
        e.Handled = true;
        try
        {
            if (Surface.AllowDrop && e.AllowedEffects.HasFlag(DragDropEffects.Copy)
                && e.Data.GetData(DataFormats.FileDrop, autoConvert: false) is string[] paths)
            {
                var accepted = paths.Take(256).Where(ShelfFiles.LocalDrive).ToArray();
                if (accepted.Length > 0) e.Effects = DragDropEffects.Copy;
                FilesDropped?.Invoke(accepted);
                return;
            }
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException) { }
        FileDragChanged?.Invoke(false);
    }
    private void SettingsClicked(object sender, RoutedEventArgs e) => OpenSettings?.Invoke();
    private void PlayClicked(object sender, RoutedEventArgs e) => MediaCommand?.Invoke(_view.Media?.Id, MediaAction.Toggle, 0);
    private void PreviousClicked(object sender, RoutedEventArgs e) => MediaCommand?.Invoke(_view.Media?.Id, MediaAction.Previous, 0);
    private void NextClicked(object sender, RoutedEventArgs e) => MediaCommand?.Invoke(_view.Media?.Id, MediaAction.Next, 0);
    private void MuteClicked(object sender, RoutedEventArgs e) => MuteCommand?.Invoke();

    private void VolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_painting && IsLoaded)
            VolumeCommand?.Invoke((int)Math.Round(e.NewValue));
    }

    private void SeekChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_painting || _view.Media is not { CanSeek: true } media)
            return;
        Elapsed.Text = FormatTime(TimeSpan.FromSeconds(e.NewValue));
        if (!_seekPointer)
            MediaCommand?.Invoke(media.Id, MediaAction.Seek, e.NewValue);
    }

    private void MoveSeek(MouseEventArgs e)
    {
        double width = Timeline.ActualWidth;
        if (width <= 0) return;
        double fraction = Math.Clamp(e.GetPosition(Timeline).X / width, 0, 1);
        Timeline.Value = Timeline.Minimum + fraction * (Timeline.Maximum - Timeline.Minimum);
    }

    private void CancelSeek()
    {
        _seekPointer = false;
        _seekTrack = null;
        if (Timeline.IsMouseCaptured) Timeline.ReleaseMouseCapture();
    }

    private void SourceClicked(object sender, RoutedEventArgs e)
    {
        _showSources = true;
        PaintSources();
        ModuleLayoutChanged?.Invoke();
    }

    private void PaintSources()
    {
        _listedSources = _sources;
        SourcesPanel.Children.Clear();
        SourcesPanel.Margin = new Thickness(0, 4, 0, 0);
        var list = new StackPanel();
        var frame = IslandParts.Group(SourcesPanel);
        frame.Children.Add(new ScrollViewer { MaxHeight = 176, Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Add(Ui.Text("Automatisch auswählen"), null);
        foreach (var source in _sources)
            Add(source.Title is { } title ? $"{_sourceName(source)} · {title}" : _sourceName(source), source.Id);

        void Add(string label, long? id)
        {
            var choice = IslandParts.Button(list, label, () => { _showSources = false; ModuleLayoutChanged?.Invoke(); SourceChanged?.Invoke(id); });
            choice.MinHeight = 40;
            choice.Margin = new Thickness(0);
            choice.HorizontalContentAlignment = HorizontalAlignment.Left;
            choice.Content = new SoftText { Text = label, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };
        }
    }

    internal void Suspend()
    {
        _return.Reset();
        DismissModule();
        _chrome.Dispose();
        _showSources = false;
        _clock.Stop();
        _progress.Stop();
        _dragLeave.Stop();
        CancelSeek();
        _view = new(false, true, null, null);
        _sources = [];
        PaintCover(null);
        Cover(HeaderCover, HeaderGlyph, null);
        Cover(LargeCover, LargeGlyph, null);
        Hide();
    }

    protected override void OnClosed(EventArgs e)
    {
        // WPF raises Closed while the native window is being destroyed.
        DismissModule(restoreFocus: false);
        _chrome.Dispose();
        DetachPower();
        _clock.Stop();
        _progress.Stop();
        _dragLeave.Stop();
        _decoding?.Cancel();
        base.OnClosed(e);
    }
}
