using Microsoft.Win32;

namespace NexShell.Windows;

public static class UserStartup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Entry = "NexShell";

    private static string Command
    {
        get
        {
            string path = Environment.ProcessPath ?? throw new InvalidOperationException("The NexShell app host is unavailable.");
            if (!Path.GetFileName(path).Equals("NexShell.exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Use NexShell.exe to configure startup.");
            string command = $"\"{path}\" --background";
            if (command.Length > 260)
                throw new InvalidOperationException("The installation path is too long for Windows startup.");
            return command;
        }
    }

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(Entry) is string value && StringComparer.OrdinalIgnoreCase.Equals(value, Command);
    }

    public static void SetEnabled(bool enabled)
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
    }
}
