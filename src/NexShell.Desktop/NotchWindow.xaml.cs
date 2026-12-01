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
using NexShell.Windows;

namespace NexShell.Desktop;

public partial class NotchWindow : OverlayWindow
{
    private readonly DispatcherTimer _clock = new(DispatcherPriority.Background);
    private readonly DispatcherTimer _progress = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly DispatcherTimer _hover = new() { Interval = TimeSpan.FromMilliseconds(260) };
    private readonly DispatcherTimer _collapse = new() { Interval = TimeSpan.FromMilliseconds(1050) };
    private readonly DispatcherTimer _dragLeave = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private AppSettings _settings = new();
    private NotchPresentation _view = new(false, false, null, null);
    private IReadOnlyList<MediaItem> _sources = [];
    private Func<MediaItem, string> _sourceName = _ => "";
    private ContextMenu? _sourceMenu;
    private bool _animate = true;
    private bool _painting;
    private bool _seekPointer;
    private bool _brightnessPointer;
    private double? _seekValue;
    private double? _brightnessValue;
    private long? _seekSession;
    private int _animationVersion;
    private (double Width, double Height, bool Expanded) _shape = (244, 48, false);
    private byte[]? _coverBytes;
    private ImageBrush? _cover;
    private CancellationTokenSource? _decoding;
    private HwndSource? _powerSource;
    private readonly OverlayChrome _chrome = new();

    internal event Action? OpenSettings;
    internal event Action<bool>? ExpansionChanged;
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
        _clock.Tick += (_, _) => RefreshClock();
        _progress.Tick += (_, _) => PaintTimeline();
        _dragLeave.Tick += (_, _) =>
        {
            _dragLeave.Stop();
            if (_view.FileDrag) FileDragChanged?.Invoke(false);
        };
        _hover.Tick += (_, _) =>
        {
            _hover.Stop();
            if (IsMouseOver && !_view.Expanded && _settings.NotchOpenOnHover)
                ExpansionChanged?.Invoke(true);
        };
        _collapse.Tick += (_, _) =>
        {
            _collapse.Stop();
            if (!_settings.NotchAutoCollapse || !_view.Expanded || _view.FileDrag)
                return;
            if (!_seekPointer && !_brightnessPointer && !IsMouseOver && _sourceMenu?.IsOpen != true)
                ExpansionChanged?.Invoke(false);
            else if (!IsMouseOver)
                _collapse.Start();
        };
        MouseEnter += (_, _) =>
        {
            _collapse.Stop();
            if (_settings.NotchOpenOnHover && !_view.Expanded)
                _hover.Start();
        };
        MouseLeave += (_, _) =>
        {
            _hover.Stop();
            QueueCollapse();
        };

        Timeline.AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((_, _) =>
        {
            _seekPointer = true;
            _seekSession = _view.Media?.Id;
            _seekValue = null;
        }), true);
        Timeline.AddHandler(PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler((_, _) =>
        {
            _seekPointer = false;
            if (_seekValue is double value && _seekSession is long session && _view.Media?.Id == session)
                MediaCommand?.Invoke(session, MediaAction.Seek, value);
            _seekValue = null;
            QueueCollapse();
        }), true);
        Timeline.LostMouseCapture += (_, _) =>
        {
            if (Mouse.LeftButton == MouseButtonState.Pressed)
            {
                _seekPointer = false;
                _seekValue = null;
                PaintTimeline();
            }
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
            QueueCollapse();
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
        BatteryStatus? battery, BrightnessStatus? brightness, BluetoothSnapshot? bluetooth)
    {
        if (view.Hidden)
        {
            Suspend();
            return;
        }
        var layout = settings.Customization.Notch;
        if (_view.Media?.Id != view.Media?.Id)
        {
            _seekValue = null;
            _seekSession = null;
            _seekPointer = false;
        }
        bool motionChanged = _animate != animate || settings.Customization.MotionPercent != _settings.Customization.MotionPercent;
        _settings = settings;
        _view = view;
        _sources = sources;
        _sourceName = sourceName;
        _animate = animate;
        _chrome.Apply(Surface, layout.Surface);
        int shadow = OverlayChrome.Margin(layout.Surface);
        Envelope.Width = layout.ExpandedWidth + 2 * shadow;
        AllowDrop = Surface.AllowDrop = settings.Productivity.Shelf && settings.Productivity.ShelfDrop;
        ShelfLink.Visibility = LinkVisibility(settings.Productivity.Shelf);
        ClipboardLink.Visibility = LinkVisibility(settings.Productivity.Clipboard);
        NotesLink.Visibility = LinkVisibility(settings.Productivity.Notes);
        TasksLink.Visibility = LinkVisibility(settings.Productivity.Tasks);
        bool hasProductivity = settings.Productivity.Shelf || settings.Productivity.Clipboard || settings.Productivity.Notes || settings.Productivity.Tasks;
        ProductivityBar.Visibility = LinkVisibility(hasProductivity);
        Envelope.Height = (hasProductivity ? 391 : 349) + layout.CompactHeight - 48 + 2 * shadow;
        DropZone.Visibility = LinkVisibility(view.FileDrag);
        NotchContent.Visibility = LinkVisibility(!view.FileDrag);
        Surface.Margin = new Thickness(shadow, shadow, shadow, 0);
        HeaderRow.Height = new GridLength(layout.CompactHeight - 2 * layout.Surface.BorderWidth);
        Details.Width = layout.ExpandedWidth - 38;
        SetInterval(_hover, layout.HoverDelay);
        SetInterval(_collapse, layout.CollapseDelay);

        _painting = true;
        try
        {
            PaintCover(view.Media?.Cover);
            PaintHeader();
            PaintMedia();
            PaintSystem(volume, battery, brightness, bluetooth);
            SetShape(motionChanged);
            RefreshClock();
            PaintTimeline();
        }
        finally { _painting = false; }

        double ratio = settings.NotchScale / 100d;
        Present(display, Envelope.Width * ratio, Envelope.Height * ratio, OverlayEdge.Top, layout.EdgeGap);
        bool liveProgress = view.Expanded && !view.FileDrag && view.Media is { Status: Playback.Playing, Timeline: not null };
        if (liveProgress && !_progress.IsEnabled) _progress.Start();
        else if (!liveProgress) _progress.Stop();

        if (!view.Expanded)
            _collapse.Stop();
        else if (_settings.NotchAutoCollapse && !IsMouseOver && !_collapse.IsEnabled)
            QueueCollapse();
    }

    private void PaintHeader()
    {
        var media = _view.Media;
        var notice = _view.Notice;
        bool titleInHeader = media is not null && _settings.NotchCompactMedia && !_view.Expanded && notice is null;
        bool art = titleInHeader && _cover is not null;
        Cover(HeaderCover, HeaderGlyph, art ? _cover : null);
        HeaderGlyph.Text = _view.FileDrag ? "\uE8B7" : notice?.Kind switch
        {
            NotchNoticeKind.Volume => notice.Detail == "Stumm" ? "\uE74F" : "\uE767",
            NotchNoticeKind.CriticalBattery or NotchNoticeKind.LowBattery or NotchNoticeKind.Power => "\uE850",
            NotchNoticeKind.Bluetooth => "\uE702",
            NotchNoticeKind.Reminder => "\uE739",
            NotchNoticeKind.Shelf => "\uE8B7",
            _ => media is null ? "\uE823" : "\uE189"
        };
        HeaderTitle.Text = _view.FileDrag ? Ui.Text("Dateiablage") : notice is not null ? Ui.Text(notice.Label) : media is null ? "NexShell"
            : titleInHeader ? media.Title ?? _sourceName(media) : _view.Expanded ? Ui.Text("Medien") : "NexShell";
        HeaderTitle.ToolTip = HeaderTitle.Text;
        HeaderValue.Text = _view.FileDrag ? "" : notice is null ? (media is null ? LocalTime() : PlaybackLabel(media.Status))
            : notice.Kind == NotchNoticeKind.Volume ? Ui.Text(notice.Detail) : notice.Detail;
        ShelfBadge.Visibility = LinkVisibility(_view.ShelfCount > 0 && !_view.Expanded && notice is null);
        ShelfBadge.Text = Ui.Format("↥ {0}", _view.ShelfCount);
        ShelfBadge.ToolTip = Ui.Format("{0} Dateien in der Ablage", _view.ShelfCount);
        bool isLevel = notice?.Kind == NotchNoticeKind.Volume
            && int.TryParse(notice.Detail.TrimEnd(' ', '%'), CultureInfo.InvariantCulture, out _);
        NoticeMeter.Visibility = isLevel ? Visibility.Visible : Visibility.Collapsed;
        if (isLevel && notice is not null)
        {
            int amount = int.Parse(notice.Detail.TrimEnd(' ', '%'), CultureInfo.InvariantCulture);
            NoticeMeter.Width = 2.45 * Math.Clamp(amount, 0, 100);
        }
        AutomationProperties.SetName(Toggle, Ui.Text(_view.Expanded ? "Notch einklappen" : "Notch ausklappen"));
        AutomationProperties.SetHelpText(Toggle, $"{HeaderTitle.Text} · {HeaderValue.Text}");
    }

    private void PaintMedia()
    {
        var media = _view.Media;
        ClockPanel.Visibility = media is null ? Visibility.Visible : Visibility.Collapsed;
        MediaPanel.Visibility = media is null ? Visibility.Collapsed : Visibility.Visible;
        if (media is null)
            return;
        Cover(LargeCover, LargeGlyph, _cover);
        MediaTitle.Text = media.Title ?? Ui.Text("Unbekannter Titel");
        MediaTitle.ToolTip = MediaTitle.Text;
        MediaArtist.Text = string.Join(" · ", new[] { media.Artist, media.Album }.OfType<string>());
        MediaArtist.Visibility = MediaArtist.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        MediaArtist.ToolTip = MediaArtist.Text;
        MediaSource.Text = _sourceName(media) + " · " + PlaybackLabel(media.Status);
        PlayPause.Content = media.Status == Playback.Playing ? "\uE769" : "\uE768";
        AutomationProperties.SetName(PlayPause, Ui.Text(media.Status == Playback.Playing ? "Wiedergabe pausieren" : "Wiedergabe starten"));
        PlayPause.IsEnabled = media.CanToggle;
        Previous.IsEnabled = media.Controls.HasFlag(MediaControls.Previous);
        Next.IsEnabled = media.Controls.HasFlag(MediaControls.Next);
        SourcePicker.Visibility = _sources.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        SourcePicker.ToolTip = Ui.Format("{0} Medienquellen", _sources.Count);
        Timeline.Visibility = media.CanSeek ? Visibility.Visible : Visibility.Collapsed;
        Progress.Visibility = media.CanSeek ? Visibility.Collapsed : Visibility.Visible;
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
            Duration.Text = duration is { } length ? FormatTime(length) : "–";
        }
        finally { _painting = painting; }
    }

    private void PaintSystem(OutputVolume? volume, BatteryStatus? battery, BrightnessStatus? brightness, BluetoothSnapshot? bluetooth)
    {
        VolumePanel.Visibility = volume is null ? Visibility.Collapsed : Visibility.Visible;
        if (volume is not null)
        {
            if (!Volume.IsMouseCaptureWithin) Volume.Value = volume.Percent;
            VolumeValue.Text = $"{volume.Percent} %";
            Mute.Content = volume.Muted ? "\uE74F" : "\uE767";
            AutomationProperties.SetName(Mute, Ui.Text(volume.Muted ? "Stummschaltung aufheben" : "Stummschalten"));
        }

        BrightnessPanel.Visibility = brightness is null ? Visibility.Collapsed : Visibility.Visible;
        if (brightness is not null)
        {
            if (!_brightnessPointer) Brightness.Value = brightness.Percent;
            BrightnessValue.Text = $"{brightness.Percent} %";
        }
        StatusPanel.Visibility = battery is not null || bluetooth is { Ready: true } ? Visibility.Visible : Visibility.Collapsed;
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

    private void SetShape(bool motionChanged)
    {
        var layout = _settings.Customization.Notch;
        var next = (_view.Expanded ? layout.ExpandedWidth : _view.Notice is not null ? Math.Min(layout.ExpandedWidth - 12, Math.Max(258, layout.CompactWidth + 42))
            : _view.Media is not null && _settings.NotchCompactMedia ? Math.Min(layout.ExpandedWidth - 12, layout.CompactWidth + 74) : layout.CompactWidth,
            !_view.Expanded ? layout.CompactHeight : layout.CompactHeight + (_view.FileDrag ? 87 : 1 + (_view.Media is null ? 76 : 157)
              + (VolumePanel.Visibility == Visibility.Visible ? 40 : 0)
              + (BrightnessPanel.Visibility == Visibility.Visible ? 36 : 0)
              + (StatusPanel.Visibility == Visibility.Visible ? 29 : 0)
              + (ProductivityBar.Visibility == Visibility.Visible ? 42 : 0) + 10), _view.Expanded);
        if (_shape == next && !motionChanged)
            return;

        int version = ++_animationVersion;
        _shape = next;
        double milliseconds = IsVisible && _animate ? Theme.Motion(_settings, 195) : 0;
        if (_view.Expanded)
            Details.Visibility = Visibility.Visible;
        Details.IsHitTestVisible = _view.Expanded;
        Details.IsEnabled = _view.Expanded;

        Animate(Surface, WidthProperty, next.Item1, milliseconds);
        Animate(Surface, HeightProperty, next.Item2, milliseconds);
        var rotate = (RotateTransform)Chevron.RenderTransform;
        double oldAngle = rotate.Angle;
        rotate.BeginAnimation(RotateTransform.AngleProperty, null);
        rotate.Angle = _view.Expanded ? 180 : 0;
        if (milliseconds > 0)
            rotate.BeginAnimation(RotateTransform.AngleProperty, Transition(oldAngle, rotate.Angle, milliseconds));

        Animate(Details, OpacityProperty, _view.Expanded ? 1 : 0, milliseconds, () =>
        {
            if (version == _animationVersion && !_view.Expanded)
                Details.Visibility = Visibility.Collapsed;
        });
    }

    private static void Animate(UIElement target, DependencyProperty property, double value, double milliseconds, Action? complete = null)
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
        if (complete is not null)
            transition.Completed += (_, _) => complete();
        target.BeginAnimation(property, transition);
    }

    private static DoubleAnimation Transition(double from, double to, double milliseconds) =>
        new(from, to, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop
        };

    private void PaintCover(byte[]? bytes)
    {
        if (ReferenceEquals(_coverBytes, bytes))
            return;
        _decoding?.Cancel();
        _coverBytes = bytes;
        _cover = null;
        if (bytes is null)
            return;
        var request = new CancellationTokenSource();
        _decoding = request;
        _ = DecodeCoverAsync(bytes, request);
    }

    private async Task DecodeCoverAsync(byte[] bytes, CancellationTokenSource request)
    {
        var token = request.Token;
        try
        {
            var image = await Task.Run(() => DecodeCover(bytes), token);
            if (token.IsCancellationRequested || !ReferenceEquals(_coverBytes, bytes))
                return;
            _cover = image;
            if (IsVisible)
            {
                PaintHeader();
                Cover(LargeCover, LargeGlyph, image);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or NotSupportedException or ArgumentException or
                                   InvalidOperationException or System.Runtime.InteropServices.ExternalException) { }
        finally
        {
            if (_decoding == request)
                _decoding = null;
            request.Dispose();
        }
    }

    private static ImageBrush? DecodeCover(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.OnDemand).Frames[0];
        int width = frame.PixelWidth, height = frame.PixelHeight;
        if (width is < 1 or > 8192 || height is < 1 or > 8192)
            return null;
        stream.Position = 0;
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        if (width >= height)
            bitmap.DecodePixelWidth = Math.Min(width, 160);
        else
            bitmap.DecodePixelHeight = Math.Min(height, 160);
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        var brush = new ImageBrush(bitmap) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        return brush;
    }

    private static void Cover(Border frame, TextBlock glyph, ImageBrush? image)
    {
        if (image is null && frame.Background is ImageBrush)
            frame.SetResourceReference(Border.BackgroundProperty, "AccentFill");
        else if (image is not null && !ReferenceEquals(frame.Background, image))
            frame.Background = image;
        glyph.Visibility = image is null ? Visibility.Visible : Visibility.Hidden;
    }

    private static string PlaybackLabel(Playback state) => Ui.Text(state switch
    {
        Playback.Playing => "Spielt", Playback.Paused => "Pausiert", Playback.Stopped => "Beendet", _ => "Bereit"
    });

    private static string FormatTime(TimeSpan time) => time.TotalHours >= 1
        ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}" : $"{time.Minutes}:{time.Seconds:00}";

    private static string LocalTime() => DateTime.Now.ToString("t", CultureInfo.CurrentCulture);

    internal void RefreshClock()
    {
        _clock.Stop();
        if (_view.Media is not null || _view.FileDrag)
            return;
        var now = DateTime.Now;
        if (_view.Notice is null) HeaderValue.Text = now.ToString("t", CultureInfo.CurrentCulture);
        ExpandedTime.Text = now.ToString("t", CultureInfo.CurrentCulture);
        DateText.Text = now.ToString("D", CultureInfo.CurrentCulture);
        _clock.Interval = TimeSpan.FromMilliseconds(60000 - now.Second * 1000 - now.Millisecond);
        _clock.Start();
    }

    private void QueueCollapse()
    {
        if (_settings.NotchAutoCollapse && _view.Expanded && !_view.FileDrag && _sourceMenu?.IsOpen != true)
        {
            _collapse.Stop();
            _collapse.Start();
        }
    }

    private static void SetInterval(DispatcherTimer timer, int milliseconds)
    {
        var interval = TimeSpan.FromMilliseconds(milliseconds);
        if (timer.Interval != interval)
            timer.Interval = interval;
    }

    private void ToggleClicked(object sender, RoutedEventArgs e) => ExpansionChanged?.Invoke(!_view.Expanded);
    private static Visibility LinkVisibility(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private void ProductivityClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && Enum.TryParse<ProductivityModule>(tag, out var module))
            ProductivityRequested?.Invoke(module);
    }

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
        if (_seekPointer)
            _seekValue = e.NewValue;
        else
            MediaCommand?.Invoke(media.Id, MediaAction.Seek, e.NewValue);
    }

    private void SourceClicked(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = SourcePicker };
        menu.SetResourceReference(Control.BackgroundProperty, "Surface");
        AddChoice(Ui.Text("Automatisch auswählen"), null);
        foreach (var source in _sources)
            AddChoice(source.Title is { } title ? $"{_sourceName(source)} · {title}" : _sourceName(source), source.Id);

        _sourceMenu = menu;
        _collapse.Stop();
        menu.Closed += (_, _) => { _sourceMenu = null; QueueCollapse(); };
        menu.IsOpen = true;

        void AddChoice(string title, long? id)
        {
            var item = new MenuItem { Header = title.Length > 72 ? title[..69] + "…" : title };
            item.SetResourceReference(Control.ForegroundProperty, "Text");
            item.Click += (_, _) => SourceChanged?.Invoke(id);
            menu.Items.Add(item);
        }
    }

    internal void Suspend()
    {
        if (_sourceMenu is not null) _sourceMenu.IsOpen = false;
        _clock.Stop();
        _progress.Stop();
        _hover.Stop();
        _dragLeave.Stop();
        _collapse.Stop();
        _view = new(false, true, null, null);
        _sources = [];
        PaintCover(null);
        Cover(HeaderCover, HeaderGlyph, null);
        Cover(LargeCover, LargeGlyph, null);
        Hide();
    }

    protected override void OnClosed(EventArgs e)
    {
        DetachPower();
        _clock.Stop();
        _progress.Stop();
        _hover.Stop();
        _dragLeave.Stop();
        _collapse.Stop();
        _decoding?.Cancel();
        base.OnClosed(e);
    }
}
