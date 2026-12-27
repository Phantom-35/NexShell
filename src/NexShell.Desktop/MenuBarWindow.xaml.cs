using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal enum BarMenu { Logo, App, Window, Arrange, Devices, Status, Clock }

/// <summary>The strip along the upper edge of one display. Menus open in a <see cref="MenuPanel"/>.</summary>
public partial class MenuBarWindow
{
    internal const double BarHeight = 38;

    private readonly OverlayChrome _chrome = new();
    private readonly DispatcherTimer _clock = new(DispatcherPriority.Background);
    private readonly Dictionary<BarMenu, Button> _buttons;
    private AppSettings _settings = new();
    private Display? _display;
    private SystemStatus? _status;
    private TopSpace? _space;
    private bool _reserve;

    internal event Action<BarMenu>? MenuRequested;
    /// <summary>The pointer moved to another menu while one is open.</summary>
    internal event Action<BarMenu>? MenuHovered;
    internal event Action? Dismissed;
    internal event Action? SearchPressed;
    internal event Action? SearchRequested;
    internal event Action? TrayRequested;
    internal event Action? NotificationsRequested;

    internal nint Handle => new WindowInteropHelper(this).Handle;
    internal Display? Display => _display;

    internal MenuBarWindow()
    {
        InitializeComponent();
        _chrome.TrackBackdrop(Surface, this);
        TrayButton.Content = StatusSymbols.Create(StatusSymbol.Chevron);
        DeviceButton.Content = StatusSymbols.Create(StatusSymbol.Stick);
        _buttons = new()
        {
            [BarMenu.Logo] = LogoButton, [BarMenu.App] = AppButton, [BarMenu.Window] = WindowButton, [BarMenu.Arrange] = ArrangeButton,
            [BarMenu.Devices] = DeviceButton, [BarMenu.Status] = StatusButton
        };
        foreach (var (menu, button) in _buttons)
        {
            button.Click += (_, _) => MenuRequested?.Invoke(menu);
            button.MouseEnter += (_, _) => MenuHovered?.Invoke(menu);
        }
        SearchButton.PreviewMouseLeftButtonDown += (_, _) => SearchPressed?.Invoke();
        SearchButton.Click += (_, _) => SearchRequested?.Invoke();
        TrayButton.Click += (_, _) => TrayRequested?.Invoke();
        ClockButton.Click += (_, _) => NotificationsRequested?.Invoke();
        ClockButton.PreviewMouseRightButtonUp += (_, e) => { e.Handled = true; MenuRequested?.Invoke(BarMenu.Clock); };
        StatusButton.PreviewMouseWheel += (_, e) =>
        {
            e.Handled = true;
            _status?.Step(Math.Sign(e.Delta));
        };
        Surface.MouseDown += (_, _) => Dismissed?.Invoke();
        _clock.Tick += (_, _) => RefreshClock();
    }

    internal void Update(Display display, AppSettings settings, SystemStatus? status, bool devices, bool tray, DockEntry? front, bool reserve, bool animate)
    {
        (_display, _settings, _reserve) = (display, settings, reserve);
        _suspended = false;
        if (!ReferenceEquals(_status, status))
        {
            if (_status is not null) _status.Changed -= PaintStatus;
            _status = status;
            if (status is not null) status.Changed += PaintStatus;
        }
        _chrome.TransitionMs = animate ? Theme.Motion(settings, 115) : 0;
        _chrome.Apply(Surface, new SurfaceStyle { Material = SurfaceMaterial.Glass, Opacity = settings.Customization.Dock.Surface.Opacity,
            Radius = 0, BorderWidth = 0, Shadow = 0 });

        AppName.Text = front?.Name ?? Ui.Text("Schreibtisch");
        WindowText.Text = Ui.Text("Fenster");
        ArrangeText.Text = Ui.Text("Anordnen");
        WindowButton.Visibility = ArrangeButton.Visibility = front is null ? Visibility.Collapsed : Visibility.Visible;
        DeviceButton.Visibility = devices ? Visibility.Visible : Visibility.Collapsed;
        TrayButton.Visibility = tray ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(LogoButton, Ui.Text("NexShell-Menü"));
        AutomationProperties.SetName(AppButton, AppName.Text);
        AutomationProperties.SetName(WindowButton, WindowText.Text);
        AutomationProperties.SetName(ArrangeButton, ArrangeText.Text);
        AutomationProperties.SetName(StatusButton, Ui.Text("Schnellsteuerung"));
        AutomationProperties.SetName(DeviceButton, Ui.Text("Geräte"));
        AutomationProperties.SetName(SearchButton, Ui.Text("Apps und Dateien suchen"));
        AutomationProperties.SetName(TrayButton, Ui.Text("Ausgeblendete Symbole"));

        Place();
        foreach (var button in new[] { TrayButton, DeviceButton })
            ((StatusGlyph)button.Content).Fit(16, ScreenScale);
        PaintStatus();
        RefreshClock();
        _chrome.PresentBackdrop();
    }

    private void Place()
    {
        if (_display is not { } display) return;
        var bounds = display.Bounds ?? display.WorkArea;
        // The first pass brings the window to its display, the second one uses the scale found there.
        for (int pass = 0; pass < 2; pass++)
        {
            int height = (int)Math.Round(BarHeight * ScreenScale);
            int top = bounds.Y;
            if (_reserve && Handle != 0 && IsVisible) top = (_space ??= new TopSpace(Handle, () => Dispatcher.BeginInvoke(() => { if (!_suspended) Settle(Place); }))).Reserve(bounds, height);
            Present(display with { WorkArea = bounds with { Y = top, Height = height } }, bounds.Width / ScreenScale, BarHeight,
                OverlayEdge.Top, 0, OverlayAlignment.Stretch);
        }
        // The Island and open panels stay in front of the bar.
        NativeWindows.PlaceBehindOwn(Handle);
    }

    /// <summary>A full-screen window gets the whole display. The reserved strip stays, so nothing else jumps.</summary>
    internal void Suspend()
    {
        _suspended = true;
        Hide();
    }

    // Windows still tells a hidden bar about other bars. That must not bring it back over a game.
    private bool _suspended;

    internal void MarkSearch(bool open) => SearchButton.Tag = open ? "open" : null;

    internal void Mark(BarMenu? open)
    {
        foreach (var (menu, button) in _buttons) button.Tag = menu == open ? "open" : null;
        ClockButton.Tag = open == BarMenu.Clock ? "open" : null;
    }

    /// <summary>The visible menu beside the given one. The row of menus is closed to a ring.</summary>
    internal BarMenu Beside(BarMenu menu, int step)
    {
        var shown = _buttons.Where(entry => entry.Value.IsVisible).Select(entry => entry.Key).ToArray();
        int at = Array.IndexOf(shown, menu);
        return at < 0 ? menu : shown[(at + step + shown.Length) % shown.Length];
    }

    /// <summary>Distance of an entry from the left edge of the display in screen pixels.</summary>
    internal int Offset(BarMenu menu)
    {
        var button = menu == BarMenu.Clock ? ClockButton : _buttons[menu];
        return (int)Math.Round(button.TranslatePoint(new Point(), this).X * ScreenScale);
    }

    private void PaintStatus() =>
        AutomationProperties.SetHelpText(StatusButton, StatusSymbols.Paint(StatusIcons, _status, 16, ScreenScale));

    internal void RefreshClock()
    {
        _clock.Stop();
        if (!IsVisible) return;
        var now = DateTime.Now;
        bool seconds = _settings.Customization.Dock.ShowSeconds;
        var culture = CultureInfo.CurrentCulture;
        string date = culture.DateTimeFormat.MonthDayPattern.Replace("MMMM", "MMM", StringComparison.Ordinal);
        Clock.Text = now.ToString("ddd", culture) + " " + now.ToString(date, culture) + "   " + now.ToString(seconds ? "T" : "t", culture);
        AutomationProperties.SetName(ClockButton, now.ToString("f", culture) + " · " + Ui.Text("Benachrichtigungen und Kalender"));
        _clock.Interval = TimeSpan.FromMilliseconds(seconds ? 1000 - now.Millisecond : 60000 - now.Second * 1000 - now.Millisecond);
        _clock.Start();
    }

    protected override void OnEffectiveDpiChanged() => Place();

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel) return;
        // Windows only accepts this from a window that still exists. Afterwards the strip would stay empty.
        _suspended = true;
        _space?.Dispose();
        _space = null;
    }

    protected override void OnClosed(EventArgs e)
    {
        _clock.Stop();
        if (_status is not null) _status.Changed -= PaintStatus;
        _status = null;
        _chrome.Dispose();
        base.OnClosed(e);
    }
}
