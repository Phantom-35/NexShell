using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace NexShell.Windows;

/// <summary>
/// The invisible grip around a window. Windows reports the size of a live picture without it, but counts the source
/// rectangle from its corner. Without this offset a picture stands 7 pixels beside the window it replaces.
/// </summary>
internal static class WindowGrip
{
    private static readonly ConcurrentDictionary<nint, (uint Process, int X, int Y)> Known = new();

    /// <summary>Call it before the window goes. A minimized one no longer tells.</summary>
    public static (int X, int Y) Of(nint window)
    {
        _ = GetWindowThreadProcessId(window, out uint process);
        if (!IsIconic(window) && GetWindowRect(window, out var whole) && DwmGetWindowAttribute(window, 9, out Rect frame, Marshal.SizeOf<Rect>()) >= 0)
        {
            foreach (nint gone in Known.Keys.Where(item => !IsWindow(item))) Known.TryRemove(gone, out _);
            var grip = (Math.Clamp(frame.Left - whole.Left, 0, 40), Math.Clamp(frame.Top - whole.Top, 0, 40));
            Known[window] = (process, grip.Item1, grip.Item2);
            return grip;
        }
        if (Known.TryGetValue(window, out var known) && known.Process == process) return (known.X, known.Y);
        // Sizable windows have 7 pixels at 100 % on both sides and none above.
        return (GetWindowLongPtrW(window, -16) & 0x40000) != 0 ? ((int)Math.Round(7 * GetDpiForWindow(window) / 96d), 0) : (0, 0);
    }

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, uint attribute, out Rect value, int size);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindow(nint window);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")] private static extern nint GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);
}
