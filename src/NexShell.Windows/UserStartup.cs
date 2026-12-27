using Microsoft.Win32;

namespace NexShell.Windows;

public static class UserStartup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Entry = "NexShell";

    /// <summary>Marks the start through the task directly after signing in.</summary>
    public const string Early = "--logon";

    private static string Program
    {
        get
        {
            string path = Environment.ProcessPath ?? throw new InvalidOperationException("The NexShell app host is unavailable.");
            return Path.GetFileName(path).Equals("NexShell.exe", StringComparison.OrdinalIgnoreCase) ? path
                : throw new InvalidOperationException("Use NexShell.exe to configure startup.");
        }
    }

    private static string Command
    {
        get
        {
            string path = Program;
            string command = $"\"{path}\" --background";
            if (command.Length > 260)
                throw new InvalidOperationException("The installation path is too long for Windows startup.");
            return command;
        }
    }

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(Entry) is string value && StringComparer.OrdinalIgnoreCase.Equals(value, Command) && !Blocked;
    }

    /// <summary>The user turned the entry off in Task Manager or in the Windows settings. NexShell only reads this choice.</summary>
    public static bool Blocked
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");
            return key?.GetValue(Entry) is byte[] { Length: > 0 } state && (state[0] & 1) != 0;
        }
    }

    /// <returns>False when Windows refused the wanted early start.</returns>
    public static bool SetEnabled(bool enabled, bool early)
    {
        if (enabled)
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            key.SetValue(Entry, Command, RegistryValueKind.String);
        }
        else
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (key?.GetValue(Entry) is string value && StringComparer.OrdinalIgnoreCase.Equals(value, Command))
                key.DeleteValue(Entry, throwOnMissingValue: false);
        }
        return Align(early);
    }

    /// <summary>
    /// Brings the early start in line with the entry and the setting. Whoever turns the entry off in Windows also turns off the early start.
    /// </summary>
    /// <returns>False when Windows refused the wanted early start.</returns>
    public static bool Align(bool early)
    {
        string program = Program;
        bool own = StringComparer.OrdinalIgnoreCase.Equals(LogonTask.Program(), program);
        if (early && IsEnabled()) return own || LogonTask.Create(program, "--background " + Early);
        if (own) LogonTask.Remove();
        return true;
    }

    /// <summary>The early start can come before the desktop. Bars and symbols need the taskbar of Windows to exist.</summary>
    public static void WaitForDesktop(TimeSpan limit)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while ((GetShellWindow() == 0 || FindWindowW("Shell_TrayWnd", null) == 0) && clock.Elapsed < limit) Thread.Sleep(20);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern nint GetShellWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern nint FindWindowW(string type, string? title);
}
