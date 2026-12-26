using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>A small glass capsule beside the Dock: symbols, network, sound and the clock.</summary>
public partial class DockWindow
{
    private const string PlayGlyph = "\uF5B0", PauseGlyph = "\uF8AE";

    private readonly StackPanel _statusItems = new() { Orientation = Orientation.Horizontal };
    private readonly TextBlock _mediaGlyph = StatusSymbols.Create("");
    private readonly Border _mediaVeil = new() { CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)) };
    private Border? _mediaCover;
    private Button? _mediaButton;
    private MediaItem? _playing;
    private byte[]? _coverBytes;
    internal event Action<MediaAction>? MediaRequested;

    private void CreateStatus()
    {
        _trayButton = StatusButton(StatusSymbols.Create(StatusSymbols.Chevron), (_, _) => _ = OpenTray());
        _deviceButton = StatusButton(StatusSymbols.Create(StatusSymbols.Usb), (sender, _) => ShowDevices((Button)sender));
        _quickButton = StatusButton(_statusIcons, (sender, _) => ShowUtilities((Button)sender));
        _quickButton.PreviewMouseWheel += (_, e) =>
        {
            e.Handled = true;
            _status?.Step(Math.Sign(e.Delta));
        };
        var clock = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        clock.Children.Add(_time);
        clock.Children.Add(_date);
        _clockButton = StatusButton(clock, (_, _) => Shell(ShellActions.OpenNotifications()));
        _clockButton.PreviewMouseRightButtonUp += (sender, e) => { e.Handled = true; ShowClockMenu((Button)sender); };
        StatusSurface.Child = _statusItems;

        _mediaCover = new Border { CornerRadius = new CornerRadius(9) };
        var artwork = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        artwork.Children.Add(_mediaCover);
        artwork.Children.Add(_mediaVeil);
        artwork.Children.Add(_mediaGlyph);
        _mediaButton = new Button
        {
            Content = artwork, Padding = new Thickness(0), Style = (Style)FindResource("DockAppButton"),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center
        };
        _mediaButton.Click += (_, _) => MediaRequested?.Invoke(MediaAction.Toggle);
        _mediaButton.MouseEnter += (_, _) => PaintMedia();
        _mediaButton.MouseLeave += (_, _) => PaintMedia();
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
    }

    private Button StatusButton(UIElement content, RoutedEventHandler action)
    {
        var button = new Button { Content = content, Style = (Style)FindResource("DockStatusButton") };
        button.Click += action;
        return button;
    }

    private bool ArrangeStatus()
    {
        var wanted = new List<Button>();
        if (_layout.Tray) wanted.Add(_trayButton!);
        if (_layout.Devices) wanted.Add(_deviceButton!);
        if (_layout.System) wanted.Add(_quickButton!);
        if (_layout.Clock) wanted.Add(_clockButton!);
        if (!wanted.SequenceEqual(_statusItems.Children.Cast<Button>()))
        {
            _statusItems.Children.Clear();
            foreach (var button in wanted) _statusItems.Children.Add(button);
        }
        return wanted.Count > 0;
    }

    private void SizeStatus()
    {
        double size = StatusSymbols.Size(16.5, ScreenScale * _settings.DockScale / 100d);
        foreach (var symbol in new[] { (TextBlock)_trayButton!.Content, (TextBlock)_deviceButton!.Content, _mediaGlyph }
                     .Concat(_statusIcons.Children.Cast<TextBlock>())) symbol.FontSize = size;
        ((TextBlock)_trayButton.Content).FontSize = size * .75;
        double height = Math.Min(44, _layout.Height - 4);
        foreach (var button in new[] { _trayButton, _deviceButton, _quickButton!, _clockButton! }) button.Height = height;
        _trayButton.Width = 28;
        _deviceButton.Width = 32;
        StatusSurface.Padding = new Thickness(6, 0, 6, 0);
        double cover = _layout.Icon * .9;
        _mediaCover!.Width = _mediaCover.Height = _mediaVeil.Width = _mediaVeil.Height = cover;
        SizeButton(_mediaButton!);
    }

    private static int StatusWidth(Metrics metrics) => (metrics.Tray ? 28 : 0) + (metrics.Devices ? 32 : 0) + (metrics.System ? 96 : 0)
        + (metrics.Clock ? metrics.Seconds ? 92 : 78 : 0) + 24;

    private void PaintStatus()
    {
        if (_quickButton is null) return;
        AutomationProperties.SetHelpText(_quickButton, StatusSymbols.Paint(_statusIcons, _status, ((TextBlock)_deviceButton!.Content).FontSize));
        if (ReferenceEquals(_hoverButton, _quickButton)) RefreshLabel();
    }

    /// <summary>True when the button has to appear or disappear. It exists only while a session can be paused or resumed.</summary>
    internal bool SetMedia(MediaItem? media)
    {
        if (media is not { CanToggle: true }) media = null;
        bool moved = media is null != _playing is null;
        if (media?.Title == _playing?.Title && media?.Status == _playing?.Status && ReferenceEquals(media?.Cover, _playing?.Cover) && !moved) return false;
        _playing = media;
        PaintMedia();
        _utilities?.SetMedia(media);
        return moved;
    }

    internal event Action? FocusRequested;
    private bool? _focusActive;

    /// <summary>Null while the focus mode cannot be used.</summary>
    internal void SetFocus(bool? active)
    {
        if (_focusActive == active) return;
        _focusActive = active;
        _utilities?.SetFocus(active);
    }

    private void PaintMedia()
    {
        if (_mediaButton is null || _playing is not { } media) return;
        if (!ReferenceEquals(_coverBytes, media.Cover))
        {
            _coverBytes = media.Cover;
            try { _mediaCover!.Background = media.Cover is { } bytes ? IslandCover.Decode(bytes)?.Image : null; }
            catch (Exception ex) when (ex is IOException or NotSupportedException or ArgumentException or InvalidOperationException or FileFormatException)
            { _mediaCover!.Background = null; }
        }
        bool playing = media.Status == Playback.Playing, cover = _mediaCover!.Background is ImageBrush;
        if (!cover) _mediaCover.SetResourceReference(Border.BackgroundProperty, "ListHover");
        // A playing cover stands alone. The symbol appears when it is needed.
        bool symbol = !cover || !playing || _mediaButton.IsMouseOver;
        _mediaVeil.Visibility = cover && symbol ? Visibility.Visible : Visibility.Collapsed;
        _mediaGlyph.Visibility = symbol ? Visibility.Visible : Visibility.Collapsed;
        _mediaGlyph.Text = playing ? PauseGlyph : PlayGlyph;
        if (cover) _mediaGlyph.Foreground = Brushes.White;
        else _mediaGlyph.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        AutomationProperties.SetName(_mediaButton, Ui.Text(playing ? "Pause" : "Wiedergabe"));
        AutomationProperties.SetHelpText(_mediaButton, string.Join(" · ", new[] { media.Title, media.Artist }.Where(part => !string.IsNullOrWhiteSpace(part))));
        if (ReferenceEquals(_hoverButton, _mediaButton)) RefreshLabel();
    }
}
