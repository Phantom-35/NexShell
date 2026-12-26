using System.Diagnostics;

namespace NexShell.Windows;

public sealed record RecentFile(string Name, string Path);

/// <summary>The files Windows itself lists as recently used. Read when asked, never stored or logged.</summary>
public static class RecentFiles
{
    public static RecentFile[] Read(int count)
    {
        try
        {
            return new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.Recent)).EnumerateFiles("*.lnk")
                .Where(file => !file.Name.StartsWith("ms-", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(file => file.LastWriteTimeUtc).Take(count)
                .Select(file => new RecentFile(System.IO.Path.GetFileNameWithoutExtension(file.Name), file.FullName)).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException) { return []; }
    }

    public static bool Open(RecentFile file)
    {
        try
        {
            using var started = Process.Start(new ProcessStartInfo(file.Path) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException) { return false; }
    }
}

public static class RunningPrograms
{
    /// <summary>Ends a program without asking it. Unsaved work in it is lost, so the caller has to ask first.</summary>
    public static bool End(uint process)
    {
        if (process is 0 || process == (uint)Environment.ProcessId) return false;
        try
        {
            using var program = Process.GetProcessById((int)process);
            // These host the desktop and every packaged app.
            if (program.ProcessName.ToLowerInvariant() is "explorer" or "applicationframehost" or "dwm") return false;
            program.Kill();
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
    }
}
