using System.Runtime.InteropServices;

namespace NexShell.Windows;

public static class SystemAccessibility
{
    public static bool? StickyKeys() => Read(0x003A);
    public static bool SetStickyKeys(bool enabled) => Set(0x003A, 0x003B, enabled);
    public static bool? ToggleKeys() => Read(0x0034);
    public static bool SetToggleKeys(bool enabled) => Set(0x0034, 0x0035, enabled);

    private static bool? Read(uint action)
    {
        var data = new KeyFeature { Size = 8 };
        return SystemParametersInfoW(action, data.Size, ref data, 0) ? (data.Flags & 1) != 0 : null;
    }

    private static bool Set(uint read, uint write, bool enabled)
    {
        var data = new KeyFeature { Size = 8 };
        if (!SystemParametersInfoW(read, data.Size, ref data, 0)) return false;
        data.Flags = enabled ? data.Flags | 1u : data.Flags & ~1u;
        return SystemParametersInfoW(write, data.Size, ref data, 3) && Read(read) == enabled;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyFeature { public uint Size, Flags; }
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfoW(uint action, uint size, ref KeyFeature value, uint flags);
}
