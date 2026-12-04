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

    [StructLayout(LayoutKind.Sequential)] private struct AppBarData
    {
        public uint Size;
        public nint Window;
        public uint Callback, Edge;
        public int Left, Top, Right, Bottom;
        public nint Parameter;
    }

    [DllImport("shell32.dll")] private static extern nuint SHAppBarMessage(uint message, ref AppBarData data);
}
