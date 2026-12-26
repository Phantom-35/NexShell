using System.Runtime.InteropServices;
using System.Windows.Interop;
using NexShell.Core;

namespace NexShell.Desktop;

/// <summary>Reserves the strip of the menu bar, so maximized windows begin below it. Windows gives the space back
/// when the bar's window is gone, also after a crash.</summary>
internal sealed class TopSpace : IDisposable
{
    private readonly HwndSource _window;
    private readonly Action _moved;
    private readonly uint _callback = RegisterWindowMessageW("NexShell.MenuBar.AppBar");
    private readonly uint _taskbar = RegisterWindowMessageW("TaskbarCreated");
    private PixelRect _area;
    private (PixelRect Monitor, int Height, int Top)? _known;
    private bool _registered;

    public TopSpace(nint window, Action moved)
    {
        (_window, _moved) = (HwndSource.FromHwnd(window)!, moved);
        _window.AddHook(Message);
    }

    /// <summary>Returns the first free row. Another bar at the same edge pushes the own one down.</summary>
    public int Reserve(PixelRect monitor, int height)
    {
        // Asking Windows takes a round trip to Explorer. Only a changed display or another bar needs it.
        if (_known is { } known && known.Monitor == monitor && known.Height == height) return known.Top;
        var data = Info();
        data.Callback = _callback;
        if (!_registered && !(_registered = SHAppBarMessage(0, ref data) != 0)) return monitor.Y;
        (data.Edge, data.Left, data.Top, data.Right, data.Bottom) = (1, monitor.X, monitor.Y, monitor.X + monitor.Width, monitor.Y + height);
        _ = SHAppBarMessage(2, ref data);
        data.Bottom = data.Top + height;
        var area = new PixelRect(data.Left, data.Top, data.Right - data.Left, height);
        if (_area != area)
        {
            _area = area;
            _ = SHAppBarMessage(3, ref data);
        }
        _known = (monitor, height, data.Top);
        return data.Top;
    }

    private nint Message(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
    {
        if (_callback != 0 && message == _callback && wparam == 1) // ABN_POSCHANGED
        {
            _known = null;
            _moved();
        }
        else if (_taskbar != 0 && message == _taskbar)
        {
            // A new Explorer knows nothing of the strip.
            (_registered, _known, _area) = (false, null, default);
            _moved();
        }
        return 0;
    }

    public void Dispose()
    {
        if (_registered)
        {
            var data = Info();
            _ = SHAppBarMessage(1, ref data);
            _registered = false;
        }
        if (!_window.IsDisposed) _window.RemoveHook(Message);
    }

    private AppBarData Info() => new() { Size = (uint)Marshal.SizeOf<AppBarData>(), Window = _window.Handle };

    [StructLayout(LayoutKind.Sequential)] private struct AppBarData
    {
        public uint Size;
        public nint Window;
        public uint Callback, Edge;
        public int Left, Top, Right, Bottom;
        public nint Parameter;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessageW(string message);
    [DllImport("shell32.dll")] private static extern nuint SHAppBarMessage(uint message, ref AppBarData data);
}
