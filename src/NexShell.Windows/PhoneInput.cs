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

    // Where the held button went down.
    private static Point _pressed;

    public static bool Pointer(string? action, double x, double y)
    {
        if (!SafeDesktop() || !double.IsFinite(x) || !double.IsFinite(y)) return false;
        // A granted pointer cannot confirm or grant its own rights through the NexShell UI.
        if (OwnWindow(GetForegroundWindow()) || action is "left" or "right" or "double" or "down" or "scroll" &&
            (!GetCursorPos(out var point) || OwnWindow(WindowFromPoint(point)))) return false;
        if (action == "taskview") return ShellActions.OpenTaskView();
        if (action == "nextdesk") return ShellActions.NextDesktop();
        if (action == "prevdesk") return ShellActions.PreviousDesktop();
        if (action == "down") GetCursorPos(out _pressed);
        if (action == "move") return Math.Abs(x) <= 1000 && Math.Abs(y) <= 1000 && Move((int)Math.Round(x), (int)Math.Round(y));
        // Someone who swapped the mouse buttons still expects a tap to be the main button.
        bool swapped = GetSystemMetrics(23) != 0;
        uint main = swapped ? 8u : 2u, other = swapped ? 2u : 8u;
        Input[] events = action switch
        {
            "scroll" when Math.Abs(x) <= 20 && Math.Abs(y) <= 20 => Wheel((int)Math.Round(120 * x), (int)Math.Round(120 * y)),
            "down" => [Mouse(main)],
            "left" => [Mouse(main), Mouse(main * 2)], "right" => [Mouse(other), Mouse(other * 2)],
            "double" => [Mouse(main), Mouse(main * 2), Mouse(main), Mouse(main * 2)], _ => []
        };
        return events.Length != 0 && SendInput((uint)events.Length, events, Marshal.SizeOf<Input>()) == events.Length;
    }

    /// <summary>Lets go of the button that "down" pressed. Works without any right.</summary>
    public static bool Release()
    {
        if (!SafeDesktop()) return false;
        // A button released over NexShell would act there, unless another program still holds the drag.
        var thread = new ThreadState { Size = Marshal.SizeOf<ThreadState>() };
        if (GetCursorPos(out var point) && OwnWindow(WindowFromPoint(point))
            && !(GetGUIThreadInfo(0, ref thread) && thread.Capture != 0 && !OwnWindow(thread.Capture)))
            SetCursorPos(_pressed.X, _pressed.Y);
        Input[] events = [Mouse(GetSystemMetrics(23) != 0 ? 16u : 4u)];
        return SendInput(1, events, Marshal.SizeOf<Input>()) == 1;
    }

    // Exact pixels instead of relative movement: Windows would apply its own acceleration on top of the phone's.
    private static bool Move(int x, int y)
    {
        if (!GetCursorPos(out var at)) return false;
        int left = GetSystemMetrics(76), top = GetSystemMetrics(77), width = GetSystemMetrics(78), height = GetSystemMetrics(79);
        if (width <= 0 || height <= 0) return false;
        var target = new Point { X = Math.Clamp(at.X + x, left, left + width - 1), Y = Math.Clamp(at.Y + y, top, top + height - 1) };
        static int Scale(int value, int size) => (int)((value * 65536L + size - 1) / size);
        Input[] events = [Mouse(0x0001 | 0x4000 | 0x8000, Scale(target.X - left, width), Scale(target.Y - top, height))];
        if (SendInput(1, events, Marshal.SizeOf<Input>()) != 1) return false;
        // Screens of different heights leave gaps and rounding; a pixel off would add up over many steps.
        if (GetCursorPos(out var reached) && (Math.Abs(reached.X - target.X) is > 0 and <= 2 || Math.Abs(reached.Y - target.Y) is > 0 and <= 2))
            SetCursorPos(target.X, target.Y);
        return true;
    }

    private static Input[] Wheel(int horizontal, int vertical)
    {
        var events = new List<Input>(2);
        if (vertical != 0) events.Add(Mouse(0x0800, data: vertical));
        if (horizontal != 0) events.Add(Mouse(0x1000, data: horizontal));
        return [.. events];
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
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref ThreadState state);
    [StructLayout(LayoutKind.Sequential)] private struct ThreadState
    { public int Size, Flags; public nint Active, Focus, Capture, Menu, Moving, Caret; public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] events, int size);
}
