using System.Runtime.InteropServices;
using System.Text;
using NexShell.Core;

namespace NexShell.Windows;

/// <param name="Desktop">All displays together, for a wallpaper across them.</param>
/// <param name="Stamp">Windows overwrites the same file when a slide show moves on.</param>
public sealed record DesktopWallpaper(PixelRect Area, PixelRect Desktop, string File, WallpaperFit Fit, uint Background, long Stamp);

/// <summary>A visible window, the topmost first.</summary>
public readonly record struct SceneryWindow(nint Handle, PixelRect Area);

/// <summary>What lies behind glass: the wallpaper of every display and the windows in front of it. Reads no pixels of the screen.</summary>
public static class DesktopScenery
{
    public static DesktopWallpaper[] Wallpapers()
    {
        var shell = (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD"))!)!;
        try
        {
            var live = Live();
            shell.GetPosition(out int fit);
            shell.GetBackgroundColor(out uint background);
            shell.GetMonitorDevicePathCount(out uint count);
            var found = new List<(PixelRect Area, string File, bool Live)>();
            for (uint i = 0; i < count; i++)
            {
                shell.GetMonitorDevicePathAt(i, out string id);
                // Displays that are switched off stay in the list without a place.
                if (shell.GetMonitorRECT(id, out var area) != 0 || area.Right <= area.Left) continue;
                shell.GetWallpaper(id, out string file);
                found.Add((new(area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top), File.Exists(file) ? file : "",
                    live.Any(item => item.Left < area.Right && item.Right > area.Left && item.Top < area.Bottom && item.Bottom > area.Top)));
            }
            if (found.Count == 0) return [];
            int left = found.Min(item => item.Area.X), top = found.Min(item => item.Area.Y);
            var desktop = new PixelRect(left, top, found.Max(item => item.Area.X + item.Area.Width) - left, found.Max(item => item.Area.Y + item.Area.Height) - top);
            // A live wallpaper from another program is not the file Windows names. Its display still counts for the size of all.
            return [.. found.Where(item => !item.Live).Select(item => new DesktopWallpaper(item.Area, desktop, item.File, (WallpaperFit)Math.Clamp(fit, 0, 5), background,
                item.File.Length == 0 ? 0 : File.GetLastWriteTimeUtc(item.File).Ticks))];
        }
        finally { _ = Marshal.FinalReleaseComObject(shell); }
    }

    /// <summary>The visible places of all program windows. Passive overlays and the desktop itself do not count.</summary>
    public static List<SceneryWindow> Windows()
    {
        var found = new List<SceneryWindow>();
        var name = new StringBuilder(64);
        uint own = (uint)Environment.ProcessId;
        EnumWindows((window, data) =>
        {
            if (!IsWindowVisible(window) || IsIconic(window)) return true;
            long style = GetWindowLongPtrW(window, -20);
            _ = GetWindowThreadProcessId(window, out uint process);
            // Click-through layers of other programs, and everything of NexShell except its settings.
            if ((style & 0x80020) == 0x80020 || process == own && (style & 0x80) != 0) return true;
            if (DwmGetWindowAttribute(window, 14, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            name.Clear();
            _ = GetClassNameW(window, name, name.Capacity);
            if (name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return true;
            if (ProgramPlace(window) is { } place && !((style & 0x80000) != 0 && See(window, place))) found.Add(new(window, place));
            return true;
        }, 0);
        return found;
    }

    // Overlays of games and tools lie over the whole display and are clear almost everywhere. As a picture they would be black.
    private static bool See(nint window, PixelRect place)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        // A maximized window is a program, however it paints itself.
        if (IsZoomed(window) || !GetMonitorInfoW(MonitorFromWindow(window, 2), ref info) || place.X > info.Work.Left || place.Y > info.Work.Top ||
            place.X + place.Width < info.Work.Right || place.Y + place.Height < info.Work.Bottom) return false;
        // Without these attributes the window paints its own transparency.
        return !GetLayeredWindowAttributes(window, out _, out byte alpha, out uint kind) || (kind & 1) != 0 || (kind & 2) != 0 && alpha < 128;
    }

    /// <summary>Where a window can be seen, in pixels of the screen.</summary>
    public static PixelRect? Place(nint window)
    {
        if (window == Desktop()) return GetWindowRect(window, out var all) ? new(all.Left, all.Top, all.Right - all.Left, all.Bottom - all.Top) : null;
        return ProgramPlace(window);
    }

    /// <summary>For callers that already excluded the desktop.</summary>
    public static PixelRect? ProgramPlace(nint window)
    {
        if (DwmGetWindowAttribute(window, 9, out Rect frame, Marshal.SizeOf<Rect>()) != 0) return null;
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        // A maximized window reaches over its work area, but nothing is drawn there.
        if (IsZoomed(window) && GetMonitorInfoW(MonitorFromWindow(window, 2), ref info))
            frame = new() { Left = Math.Max(frame.Left, info.Work.Left), Top = Math.Max(frame.Top, info.Work.Top),
                Right = Math.Min(frame.Right, info.Work.Right), Bottom = Math.Min(frame.Bottom, info.Work.Bottom) };
        return frame.Right - frame.Left > 2 && frame.Bottom - frame.Top > 2
            ? new(frame.Left, frame.Top, frame.Right - frame.Left, frame.Bottom - frame.Top) : null;
    }

    /// <summary>The desktop with its wallpaper and icons, all displays together.</summary>
    public static nint Desktop() => FindWindowW("Progman", null);

    /// <summary>True for a window that forbids pictures of itself.</summary>
    public static bool Protected(nint window) => !GetWindowDisplayAffinity(window, out uint protection) || protection != 0;

    private static List<Rect> Live()
    {
        var live = new List<Rect>();
        nint desktop = FindWindowW("Progman", null);
        _ = GetWindowThreadProcessId(desktop, out uint explorer);
        if (desktop == 0) return live;
        EnumChildWindows(desktop, Check, 0);
        EnumWindows((window, data) =>
        {
            var name = new StringBuilder(16);
            _ = GetClassNameW(window, name, name.Capacity);
            if (name.ToString() == "WorkerW") EnumChildWindows(window, Check, 0);
            return true;
        }, 0);
        return live;

        bool Check(nint child, nint data)
        {
            _ = GetWindowThreadProcessId(child, out uint process);
            if (process != explorer && IsWindowVisible(child) && GetWindowRect(child, out var area) && area.Right - area.Left > 100) live.Add(area);
            return true;
        }
    }

    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitor, [MarshalAs(UnmanagedType.LPWStr)] string file);
        void GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitor, [MarshalAs(UnmanagedType.LPWStr)] out string file);
        void GetMonitorDevicePathAt(uint index, [MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetMonitorDevicePathCount(out uint count);
        [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor, out Rect area);
        void SetBackgroundColor(uint color);
        void GetBackgroundColor(out uint color);
        void SetPosition(int position);
        void GetPosition(out int position);
    }

    private delegate bool Visit(nint window, nint data);
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int Size; public Rect Bounds, Work; public uint Flags; }
    [DllImport("user32.dll")] private static extern bool EnumWindows(Visit visit, nint data);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(nint parent, Visit visit, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindowW(string name, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(nint window, StringBuilder name, int size);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out Rect area);
    [DllImport("user32.dll")] private static extern bool GetWindowDisplayAffinity(nint window, out uint affinity);
    [DllImport("user32.dll")] private static extern bool GetLayeredWindowAttributes(nint window, out uint key, out byte alpha, out uint kind);
    [DllImport("user32.dll")] private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")] private static extern nint GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, uint attribute, out Rect value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, uint attribute, out int value, int size);
}
