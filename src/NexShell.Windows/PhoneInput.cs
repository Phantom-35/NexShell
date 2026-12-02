using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace NexShell.Windows;

public static class PhoneInput
{
    public static bool SafeDesktop()
    {
        if (!Environment.UserInteractive || !ProcessIdToSessionId((uint)Environment.ProcessId, out uint ours)
            || ours != WTSGetActiveConsoleSessionId()) return false;
        nint desktop = OpenInputDesktop(0, false, 1);
        if (desktop == 0) return false;
        try
        {
            var name = new StringBuilder(128);
            return GetUserObjectInformationW(desktop, 2, name, 256, out _) && name.ToString() == "Default";
        }
        finally { CloseDesktop(desktop); }
    }

    public static bool Pointer(string? action, double x, double y)
    {
        if (!SafeDesktop() || !double.IsFinite(x) || !double.IsFinite(y)) return false;
        // A granted pointer cannot confirm or grant its own rights through the NexShell UI.
        if (OwnWindow(GetForegroundWindow()) || action != "move" &&
            (!GetCursorPos(out var point) || OwnWindow(WindowFromPoint(point)))) return false;
        Input[] events = action switch
        {
            "move" when Math.Abs(x) <= 120 && Math.Abs(y) <= 120 => [Mouse(1, (int)Math.Round(x), (int)Math.Round(y))],
            "scroll" when Math.Abs(y) <= 3 => [Mouse(0x800, data: (int)Math.Round(120 * y))],
            "left" => [Mouse(2), Mouse(4)], "right" => [Mouse(8), Mouse(16)],
            "double" => [Mouse(2), Mouse(4), Mouse(2), Mouse(4)], _ => []
        };
        return events.Length != 0 && SendInput((uint)events.Length, events, Marshal.SizeOf<Input>()) == events.Length;
    }

    public static (nint Handle, uint Process)? ActiveSlideShow()
    {
        if (!SafeDesktop()) return null;
        var window = GetForegroundWindow();
        var name = new StringBuilder(128);
        if (window == 0 || GetClassNameW(window, name, name.Capacity) == 0 || name.ToString() != "screenClass"
            || GetWindowThreadProcessId(window, out uint processId) == 0) return null;
        try
        {
            using var process = Process.GetProcessById((int)processId);
            string? path = process.MainModule?.FileName;
            string[] roots = [Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)];
            return path is not null && roots.Any(root => root.Length > 0 && path.StartsWith(root + @"\Microsoft Office\", StringComparison.OrdinalIgnoreCase))
                && string.Equals(Path.GetFileName(path), "POWERPNT.EXE", StringComparison.OrdinalIgnoreCase) ? (window, processId) : null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or ArgumentException or NotSupportedException)
        { return null; }
    }

    public static bool Slides((nint Handle, uint Process) selected, string? action)
    {
        ushort key = action switch { "next" => 0x22, "previous" => 0x21, "end" => 0x1B, _ => 0 };
        if (key == 0 || ActiveSlideShow() != selected || GetForegroundWindow() != selected.Handle
            || (GetAsyncKeyState(0x10) & 0x8000) != 0 || (GetAsyncKeyState(0x11) & 0x8000) != 0
            || (GetAsyncKeyState(0x12) & 0x8000) != 0 || (GetAsyncKeyState(0x5B) & 0x8000) != 0
            || (GetAsyncKeyState(0x5C) & 0x8000) != 0) return false;
        uint flags = key == 0x1B ? 0u : 1u;
        Input[] events = [Keyboard(key, flags), Keyboard(key, flags | 2)];
        return SendInput(2, events, Marshal.SizeOf<Input>()) == 2;
    }

    private static bool OwnWindow(nint window)
    {
        if (window == 0) return false;
        uint process = 0;
        GetWindowThreadProcessId(window, out process);
        return process == (uint)Environment.ProcessId;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Input { public uint Type; public InputData Data; }
    [StructLayout(LayoutKind.Explicit)] private struct InputData
    {
        [FieldOffset(0)] public MouseData Mouse;
        [FieldOffset(0)] public KeyData Key;
    }
    [StructLayout(LayoutKind.Sequential)] private struct MouseData
    { public int X, Y, Value; public uint Flags, Time; public nuint Extra; }
    [StructLayout(LayoutKind.Sequential)] private struct KeyData
    { public ushort Key, Scan; public uint Flags, Time; public nuint Extra; }

    private static Input Mouse(uint flags, int x = 0, int y = 0, int data = 0) =>
        new() { Type = 0, Data = new() { Mouse = new() { Flags = flags, X = x, Y = y, Value = data } } };
    private static Input Keyboard(ushort key, uint flags) =>
        new() { Type = 1, Data = new() { Key = new() { Key = key, Flags = flags } } };

    [DllImport("kernel32.dll")] private static extern uint WTSGetActiveConsoleSessionId();
    [DllImport("kernel32.dll")] private static extern bool ProcessIdToSessionId(uint process, out uint session);
    [DllImport("user32.dll")] private static extern nint OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(nint desktop);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetUserObjectInformationW(nint handle, int index, StringBuilder name, int size, out int needed);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(nint hwnd, StringBuilder name, int length);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint process);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] events, int size);
}
