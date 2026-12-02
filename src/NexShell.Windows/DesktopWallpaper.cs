using System.Runtime.InteropServices;
using System.Text;

namespace NexShell.Windows;

public static class DesktopWallpaper
{
    // SPI_GETDESKWALLPAPER returns a file path; it does not read desktop pixels.
    public static string? Path()
    {
        var path = new StringBuilder(260);
        return SystemParametersInfoW(0x0073, (uint)path.Capacity, path, 0) ? path.ToString() : null;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool SystemParametersInfoW(uint action, uint count, StringBuilder buffer, uint flags);
}
