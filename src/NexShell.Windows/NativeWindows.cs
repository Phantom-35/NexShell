using System.ComponentModel;
using System.Runtime.InteropServices;
using NexShell.Core;

namespace NexShell.Windows;

public static class NativeWindows
{
    // This Windows timebase continues through sleep and is independent of wall-clock changes.
    public static long ElapsedMilliseconds => (long)GetTickCount64();

    [DllImport("kernel32.dll")]
    private static extern ulong GetTickCount64();
    private const uint NoActivate = 0x0010;
    private const uint NoOwnerZOrder = 0x0200;

    public static IReadOnlyList<Display> GetDisplays()
    {
        var displays = new List<Display>();
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfoW(monitor, ref info))
                return true;

            var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
            bool identified = EnumDisplayDevicesW(info.Device, 0, ref device, 1);
            string id = identified && !string.IsNullOrEmpty(device.Id) ? device.Id : info.Device;
            string name = identified && !string.IsNullOrWhiteSpace(device.Name) ? device.Name : "Bildschirm";
            string number = info.Device.StartsWith(@"\\.\DISPLAY", StringComparison.OrdinalIgnoreCase)
                ? info.Device[11..]
                : info.Device;
            var work = info.Work;
            displays.Add(new Display(id, $"{number} · {name}", (info.Flags & 1) != 0,
                new(work.Left, work.Top, work.Right - work.Left, work.Bottom - work.Top))
            {
                Bounds = new(info.Bounds.Left, info.Bounds.Top, info.Bounds.Right - info.Bounds.Left, info.Bounds.Bottom - info.Bounds.Top)
            });
            return true;
        }, 0);
        return displays.OrderByDescending(display => display.Primary).ThenBy(display => display.Name).ToArray();
    }

    public static nint ForegroundWindow => GetForegroundWindow();
    public static bool EscapeDown => (GetAsyncKeyState(0x1B) & 0x8000) != 0;
    public static bool PointerButtonDown => (GetAsyncKeyState(1) & 0x8000) != 0 ||
        (GetAsyncKeyState(2) & 0x8000) != 0 || (GetAsyncKeyState(4) & 0x8000) != 0;
    public static bool PointerOnWindow(nint window) =>
        GetCursorPos(out var point) && BelongsToWindow(WindowFromPoint(point), window);
    /// <summary>The pointer rests on a passive NexShell surface such as an open Dock menu or the Island.</summary>
    public static bool PointerOnOverlay
    {
        get
        {
            if (!GetCursorPos(out var point)) return false;
            nint window = GetAncestor(WindowFromPoint(point), 2);
            return window != 0 && CaptionWindows.ProcessOf(window) == (uint)Environment.ProcessId &&
                (GetWindowLongPtrW(window, -20) & 0x80) != 0 && CaptionWindows.Title(window) != "NexShell window buttons";
        }
    }
    public static (int X, int Y)? PointerPosition =>
        GetCursorPos(out var point) ? (point.X, point.Y) : null;
    public static bool BelongsToWindow(nint candidate, nint window) =>
        candidate != 0 && window != 0 &&
        (candidate == window || GetAncestor(candidate, 2) == window || GetAncestor(candidate, 3) == window);

    [StructLayout(LayoutKind.Sequential)]
    private struct PointerPoint { public int X, Y; }
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out PointerPoint point);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(PointerPoint point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);

    public static void RestoreForeground(nint overlay, nint previous)
    {
        if (GetForegroundWindow() != overlay)
            return;

        // The keyboard goes back to where it was, also to the desktop and to small tool windows. Otherwise the next program
        // would come to the front. Only the search for a replacement below leaves tool windows out.
        if (CanActivate(previous, tools: true) && SetForegroundWindow(previous))
            return;

        // A previous owner may have closed while the Island was active.
        const uint nextWindow = 2;
        for (nint candidate = GetWindow(overlay, nextWindow); candidate != 0; candidate = GetWindow(candidate, nextWindow))
            if (CanActivate(candidate) && SetForegroundWindow(candidate))
                return;

        bool CanActivate(nint window, bool tools = false) => window != 0 && window != overlay && IsWindowVisible(window)
            && !IsIconic(window) && (GetWindowLongPtrW(window, -20) & (tools ? 0x08000000 : 0x08000080)) == 0;
    }

    /// <summary>
    /// Hides the picture a layered window still holds from its last use. The next one the window draws is visible again.
    /// </summary>
    public static void ForgetPicture(nint window)
    {
        var none = new Blend { Format = 1 };
        _ = UpdateLayeredWindow(window, 0, 0, 0, 0, 0, 0, in none, 2);
    }

    [StructLayout(LayoutKind.Sequential)] private struct Blend { public byte Operation, Flags, Alpha, Format; }
    [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(nint window, nint screen, nint place, nint size, nint source,
        nint start, uint key, in Blend blend, uint flags);

    public static void SetPassive(nint window, bool allowActivation = false)
    {
        const int extendedStyle = -20;
        const int toolWindow = 0x80;
        const int noActivate = 0x08000000;
        nint style = GetWindowLongPtrW(window, extendedStyle);
        Marshal.SetLastPInvokeError(0);
        nint previous = SetWindowLongPtrW(window, extendedStyle, allowActivation ? (style | toolWindow) & ~noActivate : style | toolWindow | noActivate);
        if (previous == 0 && Marshal.GetLastPInvokeError() != 0)
            throw new Win32Exception();
    }

    public static void PlaceOverlay(nint window, Display display, double width, double height, OverlayEdge edge,
        int gap, OverlayAlignment alignment)
    {
        uint dpi = GetDpiForWindow(window);
        SetBounds(window, OverlayPlacement.Calculate(display.WorkArea, width, height, dpi == 0 ? 96u : dpi, edge, gap, alignment));

        // Moving the HWND to the chosen display also updates its effective DPI.
        uint actual = GetDpiForWindow(window);
        if (actual != 0 && actual != dpi)
            SetBounds(window, OverlayPlacement.Calculate(display.WorkArea, width, height, actual, edge, gap, alignment));
    }

    public static void SetCaptionTheme(nint window, bool dark)
    {
        int value = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(window, 20, ref value, sizeof(int));
    }

    /// <summary>Hides an own window from everybody while Windows goes on composing it. DWMWA_CLOAK.</summary>
    public static void Cloak(nint window)
    {
        int value = 1;
        System.Runtime.InteropServices.Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(window, 13, ref value, sizeof(int)));
    }

    public static void PreferRoundedCorners(nint window)
    {
        int rounded = 2;
        _ = DwmSetWindowAttribute(window, 33, ref rounded, sizeof(int));
    }

    public static PixelRect MonitorBounds(nint window)
    {
        var monitor = MonitorFromWindow(window, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == 0 || !GetMonitorInfoW(monitor, ref info))
            return default;
        var rect = info.Bounds;
        return new(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    /// <summary>The part of the window's display that bars leave free.</summary>
    public static PixelRect? WorkArea(nint window)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(MonitorFromWindow(window, 2), ref info)) return null;
        var rect = info.Work;
        return new(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    /// <summary>Reads the data of WM_WINDOWPOSCHANGED.</summary>
    public static bool MovedOrResized(nint data) => (Marshal.ReadInt32(data, 2 * nint.Size + 4 * sizeof(int)) & 3) != 3; // SWP_NOSIZE, SWP_NOMOVE

    public static void SetBounds(nint window, PixelRect area)
    {
        if (!SetWindowPos(window, -1, area.X, area.Y, area.Width, area.Height, NoActivate | NoOwnerZOrder))
            throw new Win32Exception();
    }

    /// <summary>Moves a window behind all other topmost windows of this program, still in front of ordinary ones.</summary>
    public static void PlaceBehindOwn(nint window)
    {
        nint last = 0, owner = GetWindow(window, 4);
        for (nint next = GetWindow(window, 0); next != 0; next = GetWindow(next, 2)) // GW_HWNDFIRST, GW_HWNDNEXT
        {
            if (next == owner || (GetWindowLongPtrW(next, -20) & 8) == 0) break; // Topmost windows come first.
            if (next != window && IsWindowVisible(next) && GetWindowThreadProcessId(next, out uint process) != 0 && process == (uint)Environment.ProcessId)
                last = next;
        }
        // The own glass always follows directly behind its window.
        if (last != 0 && last != GetWindow(window, 2)) _ = SetWindowPos(window, last, 0, 0, 0, 0, 0x0213);
    }
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Bounds, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Key;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string RegistryKey;
    }

    private delegate bool MonitorCallback(nint monitor, nint deviceContext, nint area, nint data);

    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint hdc, nint clip, MonitorCallback callback, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool EnumDisplayDevicesW(string name, uint index, ref DisplayDevice device, uint flags);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint window, uint command);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll")] private static extern nint GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetWindowLongPtrW(nint window, int index, nint value);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
