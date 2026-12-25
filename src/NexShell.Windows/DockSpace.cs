using System.Runtime.InteropServices;
using NexShell.Core;

namespace NexShell.Windows;

/// <summary>
/// The app marks its Dock windows with the height they need. The separate taskbar guard reads the marks,
/// so a changed Dock size or display does not have to restart the replacement.
/// </summary>
public static class DockSpace
{
    private const string Mark = "NexShell.DockSpace";

    public static void Set(nint dock, int? height)
    {
        if (dock == 0) return;
        if (height is int value) _ = SetPropW(dock, Mark, value + 1);
        else _ = RemovePropW(dock, Mark);
    }

    public static (PixelRect Monitor, int Height)[] Read(uint process)
    {
        var result = new List<(PixelRect, int)>();
        _ = EnumWindows((window, _) =>
        {
            if (GetPropW(window, Mark) is var mark && mark > 0 && GetWindowThreadProcessId(window, out uint owner) != 0 && owner == process)
                result.Add((NativeWindows.MonitorBounds(window), (int)mark - 1));
            return true;
        }, 0);
        return result.ToArray();
    }

    private delegate bool Visitor(nint window, nint parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(Visitor visitor, nint parameter);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SetPropW(nint window, string name, nint value);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint GetPropW(nint window, string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint RemovePropW(nint window, string name);
}
