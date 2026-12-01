using System.Windows;
using System.Windows.Interop;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

public class OverlayWindow : Window
{
    private Display? _display;
    private double _width;
    private double _height;
    private OverlayEdge _edge;
    private bool _placing;
    private nint _handle;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var source = (HwndSource)PresentationSource.FromVisual(this);
        _handle = source.Handle;
        NativeWindows.SetPassive(_handle);
        source.AddHook(WindowMessage);
    }

    internal void Present(Display display, double width, double height, OverlayEdge edge)
    {
        _display = display;
        _width = width;
        _height = height;
        _edge = edge;
        if (!IsVisible)
        {
            Opacity = 0;
            Show();
        }
        Place();
        Opacity = 1;
    }

    private void Place()
    {
        if (_display is null || _handle == 0 || !IsVisible || _placing)
            return;
        _placing = true;
        try { NativeWindows.PlaceOverlay(_handle, _display, _width, _height, _edge); }
        finally { _placing = false; }
    }

    private nint WindowMessage(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
    {
        const int MouseActivate = 0x0021;
        const int DpiChanged = 0x02E0;
        if (message == MouseActivate)
        {
            handled = true;
            return 3; // MA_NOACTIVATE keeps the mouse click while the current app keeps focus.
        }
        if (message == DpiChanged)
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, Place);
        return 0;
    }

    protected override void OnClosed(EventArgs e)
    {
        if (_handle != 0 && HwndSource.FromHwnd(_handle) is { IsDisposed: false } source)
            source.RemoveHook(WindowMessage);
        _handle = 0;
        base.OnClosed(e);
    }
}
