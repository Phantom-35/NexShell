using System.Runtime.InteropServices;
using System.Text;
using NexShell.Core;

namespace NexShell.Windows;

public enum WallpaperLayout { Center, Tile, Stretch, Fit, Fill, Span }

public sealed record MonitorWallpaper(PixelRect Bounds, string? Path);
public sealed record WallpaperSnapshot(MonitorWallpaper[] Monitors, WallpaperLayout Layout, string? Fallback);

public static class DesktopWallpaper
{
    private static readonly Guid DesktopWallpaperClass = new("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD");

    public static WallpaperSnapshot Read()
    {
        IDesktopWallpaper? shell = null;
        try
        {
            shell = (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(DesktopWallpaperClass, true)!)!;
            if (shell.GetMonitorCount(out uint count) < 0 || count == 0) return Fallback();
            var monitors = new List<MonitorWallpaper>();
            for (uint index = 0; index < Math.Min(count, 24); index++)
            {
                if (shell.GetMonitor(index, out string id) < 0 || shell.GetBounds(id, out Rect bounds) < 0
                    || bounds.Right <= bounds.Left || bounds.Bottom <= bounds.Top) continue;
                string? path = shell.GetWallpaper(id, out string file) >= 0 ? file : null;
                monitors.Add(new(new(bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top), path));
            }
            if (monitors.Count == 0) return Fallback();
            WallpaperLayout layout = shell.GetPosition(out var position) >= 0 && Enum.IsDefined(position) ? position : WallpaperLayout.Fill;
            return new(monitors.ToArray(), layout, null);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException)
        { return Fallback(); }
        finally { if (shell is not null) Marshal.ReleaseComObject(shell); }
    }

    private static WallpaperSnapshot Fallback()
    {
        var path = new StringBuilder(260);
        return new([], WallpaperLayout.Fill,
            SystemParametersInfoW(0x0073, (uint)path.Capacity, path, 0) ? path.ToString() : null);
    }

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        // Setter slots are included for vtable layout. This adapter invokes only getters.
        [PreserveSig] int SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] string path);
        [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.LPWStr)] out string path);
        [PreserveSig] int GetMonitor(uint index, [MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetMonitorCount(out uint count);
        [PreserveSig] int GetBounds([MarshalAs(UnmanagedType.LPWStr)] string id, out Rect bounds);
        [PreserveSig] int SetBackgroundColor(uint color);
        [PreserveSig] int GetBackgroundColor(out uint color);
        [PreserveSig] int SetPosition(WallpaperLayout position);
        [PreserveSig] int GetPosition(out WallpaperLayout position);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool SystemParametersInfoW(uint action, uint count, StringBuilder buffer, uint flags);
}
