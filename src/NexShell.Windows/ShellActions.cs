using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace NexShell.Windows;

/// <summary>Opens Windows surfaces that normally belong to the taskbar, through the public Windows shortcuts.</summary>
public static class ShellActions
{
    private const ushort Win = 0x5B, Enter = 0x0D, Escape = 0x1B;

    public static bool OpenNotifications() => Press(Win, 'N');
    public static bool OpenTaskView() => Press(Win, 0x09);
    public static bool ShowDesktop() => Press(Win, 'D');
    public static bool NextDesktop() => Press(Win, 0x11, 0x27);
    public static bool PreviousDesktop() => Press(Win, 0x11, 0x25);

    /// <summary>
    /// True while a panel of Windows such as the notification center holds the keyboard. It only closes when another
    /// window takes over, and a click on a passive surface never does that.
    /// </summary>
    public static bool FlyoutInFront
    {
        get
        {
            var type = new StringBuilder(64);
            return GetClassNameW(GetForegroundWindow(), type, type.Capacity) != 0 && type.ToString() is ("Windows.UI.Core.CoreWindow" or "ControlCenterWindow");
        }
    }

    /// <summary>Closes such a panel with the key Windows itself uses for it.</summary>
    public static bool CloseFlyout() => FlyoutInFront && Press(Escape);

    /// <summary>Win+B focuses the overflow button even while the taskbar is hidden. Enter opens the icons.</summary>
    public static async Task<bool> OpenTray()
    {
        // A second Enter from a double click would close the icons again or start the first one.
        if (Interlocked.Exchange(ref _tray, 1) == 1) return true;
        try { return await ShowTray(); }
        finally { Interlocked.Exchange(ref _tray, 0); }
    }

    private static int _tray;

    private static bool TaskbarInFront()
    {
        var type = new StringBuilder(64);
        return GetClassNameW(GetForegroundWindow(), type, type.Capacity) != 0 && type.ToString() is "Shell_TrayWnd";
    }

    private static async Task<bool> ShowTray()
    {
        for (int attempt = 0; attempt < 60; attempt++)
        {
            // Explorer sometimes drops the first shortcut while another window is still closing.
            if (attempt % 30 == 0) Press(Win, 'B');
            await Task.Delay(25);
            if (!TaskbarInFront()) continue;
            await Task.Delay(60);
            if (!TaskbarInFront()) continue;
            return Press(Enter);
        }
        return false;
    }

    public static bool OpenTaskManager()
    {
        try
        {
            using var launch = Process.Start(new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "taskmgr.exe")) { UseShellExecute = true });
            return true;
        }
        catch (Win32Exception) { return false; }
    }

    private static bool Press(params ushort[] keys)
    {
        // A held modifier would turn the shortcut into another one.
        if (new[] { 0x10, 0x11, 0x12 }.Any(key => (GetAsyncKeyState(key) & 0x8000) != 0)) return false;
        var events = keys.Select(key => Stroke(key, 0)).Concat(keys.Reverse().Select(key => Stroke(key, 2))).ToArray();
        return SendInput((uint)events.Length, events, Marshal.SizeOf<Input>()) == events.Length;
    }

    private static Input Stroke(ushort key, uint flags) =>
        new() { Type = 1, Key = key, Flags = flags | (key is Win or 0x25 or 0x27 ? 1u : 0) };

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort Key;
        [FieldOffset(12)] public uint Flags;
    }
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] events, int size);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(nint window, StringBuilder name, int size);
}
