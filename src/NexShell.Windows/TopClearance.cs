using System.Runtime.InteropServices;
using System.Text;
using NexShell.Core;

namespace NexShell.Windows;

/// <summary>
/// Programs remember where their window was, also from a time without the menu bar, or open taller than a small display.
/// Then their title bar lies under the bar and cannot be reached. This brings such a window down once, when it appears,
/// comes to the front or was let go. It never follows a window and never touches one in full screen.
/// </summary>
public sealed class TopClearance : IDisposable
{
    private readonly WinEvent _callback;
    private readonly nint[] _hooks;

    /// <summary>A window that is worth a look. Programs often place it a moment later.</summary>
    public event Action<nint>? Appeared;

    public TopClearance()
    {
        _callback = OnEvent;
        _hooks =
        [
            SetWinEventHook(0x0003, 0x0003, 0, _callback, 0, 0, 0), // foreground
            SetWinEventHook(0x000B, 0x000B, 0, _callback, 0, 0, 0), // move or size ended
            SetWinEventHook(0x8002, 0x8002, 0, _callback, 0, 0, 0), // shown
            SetWinEventHook(0x8018, 0x8018, 0, _callback, 0, 0, 0)  // uncloaked
        ];
    }

    private void OnEvent(nint hook, uint type, nint window, int objectId, int childId, uint thread, uint time)
    {
        if (window != 0 && objectId == 0 && childId == 0 && Movable(window)) Appeared?.Invoke(window);
    }

    /// <summary>Looks at every open window, for the moment the bar appears.</summary>
    public static void ClearAll() => EnumWindows((window, data) =>
    {
        _ = Clear(window);
        return true;
    }, 0);

    public static bool Clear(nint window)
    {
        if (!Movable(window) || !GetWindowRect(window, out var outer) ||
            DwmGetWindowAttribute(window, 9, out Rect frame, Marshal.SizeOf<Rect>()) < 0) return false;
        nint display = MonitorFromWindow(window, 2);
        // Its title bar may be in plain sight on the display above.
        nint above = MonitorFromPoint(new Point { X = (frame.Left + frame.Right) / 2, Y = frame.Top + 4 }, 0);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (above != 0 && above != display || !GetMonitorInfoW(display, ref info)) return false;
        bool sizable = (GetWindowLongPtrW(window, -16) & 0x00040000) != 0;
        if (OverlayPlacement.BelowTop(ToPixels(outer), ToPixels(frame), ToPixels(info.Bounds), ToPixels(info.Work), sizable) is not { } target) return false;
        // Someone is just moving it. The end of that is reported.
        var thread = new ThreadState { Size = Marshal.SizeOf<ThreadState>() };
        if (GetGUIThreadInfo(GetWindowThreadProcessId(window, out _), ref thread) && (thread.Flags & 2) != 0) return false;
        // Asynchronous, so a busy program cannot hold NexShell up. One with administrator rights refuses and stays.
        return SetWindowPos(window, 0, target.X, target.Y, target.Width, target.Height, 0x4014);
    }

    private static bool Movable(nint window)
    {
        const long caption = 0x00C00000, sizable = 0x00040000, minimizeBox = 0x00020000, child = 0x40000000;
        if (!IsWindowVisible(window) || IsIconic(window) || IsZoomed(window)) return false;
        long style = GetWindowLongPtrW(window, -16);
        if ((style & child) != 0 || (style & caption) != caption && (style & (sizable | minimizeBox)) != (sizable | minimizeBox) ||
            (GetWindowLongPtrW(window, -20) & 0x08000080) != 0) return false;
        if (DwmGetWindowAttribute(window, 14, out int cloaked, sizeof(int)) >= 0 && cloaked != 0) return false;
        var name = new StringBuilder(64);
        _ = GetClassNameW(window, name, name.Capacity);
        return name.ToString() is not ("Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Progman" or "WorkerW" or "XamlExplorerHostIslandWindow" or "Windows.UI.Core.CoreWindow");
    }

    public void Dispose()
    {
        foreach (nint hook in _hooks.Where(hook => hook != 0)) UnhookWinEvent(hook);
        GC.KeepAlive(_callback);
    }

    private static PixelRect ToPixels(Rect rect) => new(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);

    private delegate bool EnumCallback(nint window, nint data);
    private delegate void WinEvent(nint hook, uint type, nint window, int objectId, int childId, uint thread, uint time);
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int Size; public Rect Bounds, Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] private struct ThreadState { public int Size; public uint Flags; public nint Active, Focus, Capture, Menu, Move, Caret; public Rect Area; }
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumCallback callback, nint data);
    [DllImport("user32.dll")] private static extern nint SetWinEventHook(uint first, uint last, nint module, WinEvent callback, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref ThreadState state);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll")] private static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern long GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(nint window, StringBuilder name, int size);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, uint attribute, out int value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, uint attribute, out Rect value, int size);
}
