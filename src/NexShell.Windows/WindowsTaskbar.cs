using System.Runtime.InteropServices;

namespace NexShell.Windows;

public static class WindowsTaskbar
{
    // ABM_GETSTATE has a valid zero result. Confirm that there is a shell bar
    // via ABM_GETTASKBARPOS before displaying zero as "off".
    public static bool? AutoHide
    {
        get
        {
            var data = new AppBarData { Size = (uint)Marshal.SizeOf<AppBarData>() };
            if (SHAppBarMessage(5, ref data) == 0) return null;
            return (SHAppBarMessage(4, ref data) & 1) != 0;
        }
    }

    // ABM_SETSTATE is session-wide. The caller must journal its ownership
    // before setting the flag and confirm the resulting work area separately.
    public static bool SetAutoHide(bool enabled)
    {
        var tray = FindWindowW("Shell_TrayWnd", null);
        GetWindowThreadProcessId(GetShellWindow(), out uint shellProcess);
        GetWindowThreadProcessId(tray, out uint trayProcess);
        if (tray == 0 || shellProcess == 0 || trayProcess != shellProcess || AutoHide is null) return false;
        var data = new AppBarData
        {
            Size = (uint)Marshal.SizeOf<AppBarData>(), Window = tray, Parameter = enabled ? 1 : 0
        };
        return SHAppBarMessage(10, ref data) != 0;
    }

    [StructLayout(LayoutKind.Sequential)] private struct AppBarData
    {
        public uint Size;
        public nint Window;
        public uint Callback, Edge;
        public int Left, Top, Right, Bottom;
        public nint Parameter;
    }

    [DllImport("shell32.dll")] private static extern nuint SHAppBarMessage(uint message, ref AppBarData data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindowW(string className, string? windowName);
    [DllImport("user32.dll")] private static extern nint GetShellWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint pid);
}
