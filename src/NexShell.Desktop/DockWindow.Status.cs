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
    private readonly StackPanel _statusItems = new() { Orientation = Orientation.Horizontal };
    private MediaItem? _playing;
    internal event Action<MediaAction>? MediaRequested;

    private void CreateStatus()
    {
        _trayButton = StatusButton(StatusSymbols.Create(StatusSymbol.Chevron), (_, _) => _ = OpenTray());
        _deviceButton = StatusButton(StatusSymbols.Create(StatusSymbol.Stick), (sender, _) => ShowDevices((Button)sender));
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

    private double SymbolScale => ScreenScale * _settings.DockScale / 100d;

    private void SizeStatus()
    {
        foreach (var symbol in new[] { (StatusGlyph)_trayButton!.Content, (StatusGlyph)_deviceButton!.Content }
                     .Concat(_statusIcons.Children.Cast<StatusGlyph>())) symbol.Fit(16, SymbolScale);
        double height = Math.Min(44, _layout.Height - 4);
        foreach (var button in new[] { _trayButton, _deviceButton, _quickButton!, _clockButton! }) button.Height = height;
        _trayButton.Width = 28;
        _deviceButton.Width = 32;
        StatusSurface.Padding = new Thickness(6, 0, 6, 0);
    }

    private static int StatusWidth(Metrics metrics) => (metrics.Tray ? 28 : 0) + (metrics.Devices ? 32 : 0) + (metrics.System ? 96 : 0)
        + (metrics.Clock ? metrics.Seconds ? 92 : 78 : 0) + 24;

    private void PaintStatus()
    {
        if (_quickButton is null) return;
        AutomationProperties.SetHelpText(_quickButton, StatusSymbols.Paint(_statusIcons, _status, 16, SymbolScale));
        if (ReferenceEquals(_hoverButton, _quickButton)) RefreshLabel();
    }

    /// <summary>For the quick settings. The Dock itself shows no music, the Island does.</summary>
    internal void SetMedia(MediaItem? media)
    {
        _playing = media is { CanToggle: true } ? media : null;
        _utilities?.SetMedia(_playing);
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
}
