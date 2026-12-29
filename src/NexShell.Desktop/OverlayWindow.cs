using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

public class OverlayWindow : Window
{
    private Display? _display;
    private double _width;
    private double _height;
    private OverlayEdge _edge;
    private int _gap;
    private OverlayAlignment _alignment;
    private bool _placing, _returning;
    private nint _handle;
    private nint _previousFocus;
    private bool _keyboard;
    private readonly DispatcherTimer _dismissWatch = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(20) };
    private bool _pointerDown;
    private nint _watchedForeground;
    internal bool IsClosing { get; private set; }

    public OverlayWindow()
    {
        _dismissWatch.Tick += (_, _) => CheckDismiss();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && DismissTransient(explicitRequest: true)) e.Handled = true;
        };
        IsVisibleChanged += (_, _) => { if (!IsVisible) _dismissWatch.Stop(); };
    }

    protected void WatchDismiss(bool enabled)
    {
        if (!enabled) { _dismissWatch.Stop(); return; }
        if (_dismissWatch.IsEnabled || IsClosing) return;
        _pointerDown = NativeWindows.PointerButtonDown;
        _escapeDown = NativeWindows.EscapeDown;
        _watchedForeground = NativeWindows.ForegroundWindow;
        _dismissWatch.Start();
    }

    protected void ResetDismissFocus() => _watchedForeground = NativeWindows.ForegroundWindow;

    protected virtual void ObserveDismissPointer() { }
    protected virtual bool EscapeDismisses => false;
    private bool _escapeDown;
    protected virtual bool IgnoreForegroundDismiss => false;

    private void CheckDismiss()
    {
        bool down = NativeWindows.PointerButtonDown;
        bool outside = down && !_pointerDown && !NativeWindows.PointerOnWindow(_handle);
        _pointerDown = down;
        nint foreground = NativeWindows.ForegroundWindow;
        bool lost = foreground != 0 && foreground != _watchedForeground &&
            !NativeWindows.BelongsToWindow(foreground, _handle);
        _watchedForeground = foreground;
        // A menu that leaves the keyboard with the program below still closes with Escape, like every menu of Windows.
        bool escape = NativeWindows.EscapeDown, asked = escape && !_escapeDown && !_keyboard && EscapeDismisses;
        _escapeDown = escape;
        if (asked) { DismissTransient(explicitRequest: true); return; }
        if (outside || lost && !_claiming && !IgnoreForegroundDismiss) DismissTransient(explicitRequest: false);
        else ObserveDismissPointer();
    }

    protected virtual bool DismissTransient(bool explicitRequest) => false;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        NativeWindows.SetPassive(_handle);
        HwndSource.FromHwnd(_handle)?.AddHook(WindowMessage);
        ApplyScale();
    }

    private double _scale = 1;

    /// <summary>The scale of the screen itself. The visual tree also carries the user's chosen size.</summary>
    internal double ScreenScale => _handle == 0 ? 1 : HwndSource.FromHwnd(_handle)?.CompositionTarget?.TransformToDevice.M11 ?? 1;

    // Layout rounds to the pixel grid of the DPI it knows. With the chosen size included, lines and
    // letters land on real pixels at 105 % as well.
    protected void ScaleContent(PixelHost stage, int percent)
    {
        _scale = percent / 100d;
        stage.Scale = _scale;
        ApplyScale();
    }

    private void ApplyScale()
    {
        if (_handle == 0) return;
        double dpi = ScreenScale * _scale;
        if (Math.Abs(System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX - dpi) > .0001)
            System.Windows.Media.VisualTreeHelper.SetRootDpi(this, new DpiScale(dpi, dpi));
    }

    internal void Present(Display display, double width, double height, OverlayEdge edge, int gap = 8,
        OverlayAlignment alignment = OverlayAlignment.Center)
    {
        if (IsClosing || Dispatcher.HasShutdownStarted) return;
        if (IsVisible && (_display, _width, _height, _edge, _gap, _alignment) == (display, width, height, edge, gap, alignment))
            return;
        _display = display;
        _width = width;
        _height = height;
        _edge = edge;
        _gap = gap;
        _alignment = alignment;
        if (!IsVisible)
        {
            // Windows would show the last picture of this window until the new one is drawn.
            if (_handle != 0) NativeWindows.ForgetPicture(_handle);
            Show();
        }
        Place();
    }

    private void Place()
    {
        if (_display is null || _handle == 0 || !IsVisible || _placing)
            return;
        _placing = true;
        try { NativeWindows.PlaceOverlay(_handle, _display, _width, _height, _edge, _gap, _alignment); }
        finally { _placing = false; }
    }

    /// <summary>Displays come and go while Windows still rearranges them. A refused placement is tried once more when that is over.</summary>
    protected async void Settle(Action place)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (IsClosing || Dispatcher.HasShutdownStarted) return;
            try { place(); return; }
            catch (System.ComponentModel.Win32Exception) { }
            if (attempt == 0) await Task.Delay(900);
        }
    }

    private nint WindowMessage(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
    {
        const int MouseActivate = 0x0021;
        const int DpiChanged = 0x02E0;
        const int PositionChanged = 0x0047;
        if (message == MouseActivate && !_keyboard)
        {
            handled = true;
            return 3; // MA_NOACTIVATE keeps the mouse click while the current app keeps focus.
        }
        if (message == PositionChanged && !_placing && !_returning && _display is not null && IsVisible && NativeWindows.MovedOrResized(lparam))
        {
            // Windows moves windows on its own when a display goes to sleep, comes back or changes its size.
            _returning = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => { _returning = false; Settle(Place); });
        }
        if (message == DpiChanged)
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () => Settle(() =>
            {
                ApplyScale();
                Place();
                if (IsVisible) OnEffectiveDpiChanged();
            }));
        return 0;
    }

    // Windows gives the keyboard away only once its own panel is gone. Until then the changing foreground means nothing.
    private bool _claiming;
    private async Task Claim()
    {
        if (_claiming) return;
        _claiming = true;
        try
        {
            for (int attempt = 0; attempt < 25; attempt++)
            {
                await Task.Delay(20);
                if (!_keyboard || IsClosing || !IsVisible || NativeWindows.ForegroundWindow == _handle) return;
                bool stuck = ShellActions.FlyoutInFront;
                // Windows sometimes leaves a closed panel in front, where no key reaches anything any more.
                if (stuck && attempt < 6) continue;
                _previousFocus = stuck ? 0 : NativeWindows.ForegroundWindow;
                Activate();
            }
        }
        finally
        {
            _claiming = false;
            ResetDismissFocus();
        }
    }

    internal event Action? ReturningFocus;
    internal event Action? KeyboardModeChanged;

    protected void SetKeyboardMode(bool enabled)
    {
        if (IsClosing || _keyboard == enabled || _handle == 0)
            return;
        _keyboard = enabled;
        if (enabled)
        {
            _previousFocus = NativeWindows.ForegroundWindow;
            NativeWindows.SetPassive(_handle, allowActivation: true);
            Activate();
            if (NativeWindows.ForegroundWindow != _handle && ShellActions.CloseFlyout()) _ = Claim();
        }
        else
        {
            if (IsKeyboardFocusWithin)
                System.Windows.Input.Keyboard.ClearFocus();
            NativeWindows.SetPassive(_handle);
            ReturningFocus?.Invoke();
            NativeWindows.RestoreForeground(_handle, _previousFocus);
            _previousFocus = 0;
        }
        KeyboardModeChanged?.Invoke();
    }

    protected virtual void OnEffectiveDpiChanged() { }

    protected override void OnClosing(CancelEventArgs e)
    {
        IsClosing = true;
        base.OnClosing(e);
        if (e.Cancel) IsClosing = false;
    }

    protected override void OnClosed(EventArgs e)
    {
        IsClosing = true;
        _dismissWatch.Stop();
        if (_handle != 0 && HwndSource.FromHwnd(_handle) is { IsDisposed: false } source)
            source.RemoveHook(WindowMessage);
        _handle = 0;
        base.OnClosed(e);
    }
}
