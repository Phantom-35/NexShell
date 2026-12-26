using System.IO;
using System.Runtime.InteropServices;

namespace NexShell.Desktop;

/// <summary>Reports when a browser gives a finished download its final name. No file is opened or read.</summary>
internal sealed class DownloadWatch : IDisposable
{
    private static readonly string[] Partial = [".crdownload", ".part", ".partial", ".opdownload", ".download"];
    private readonly FileSystemWatcher _watcher;
    private readonly Action<string> _finished;

    private DownloadWatch(string folder, Action<string> finished)
    {
        _finished = finished;
        _watcher = new FileSystemWatcher(folder) { NotifyFilter = NotifyFilters.FileName, IncludeSubdirectories = false };
        _watcher.Renamed += Renamed;
        _watcher.Error += (_, e) => { if (e.GetException() is not InternalBufferOverflowException) Resume(); };
        _watcher.EnableRaisingEvents = true;
    }

    // Windows ends the watch when the folder or its drive goes away. It begins anew once they are back.
    private async void Resume()
    {
        while (!_disposed)
        {
            await Task.Delay(30_000).ConfigureAwait(false);
            try
            {
                if (_disposed) return;
                _watcher.EnableRaisingEvents = false;
                _watcher.EnableRaisingEvents = true;
                return;
            }
            catch (ObjectDisposedException) { return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
    }

    private volatile bool _disposed;

    public static DownloadWatch? Start(Action<string> finished, string? folder = null)
    {
        try
        {
            folder ??= Folder();
            return folder is not null && Directory.Exists(folder) ? new(folder, finished) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    internal static bool Finishes(string? before, string? after) => before is not null && after is { Length: > 0 }
        && Partial.Contains(Path.GetExtension(before), StringComparer.OrdinalIgnoreCase)
        && !Partial.Contains(Path.GetExtension(after), StringComparer.OrdinalIgnoreCase);

    private void Renamed(object sender, RenamedEventArgs e)
    {
        if (Finishes(e.OldName, e.Name)) _finished(e.FullPath);
    }

    private static string? Folder()
    {
        var downloads = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        int result = SHGetKnownFolderPath(in downloads, 0, 0, out nint text);
        try { return result == 0 && Marshal.PtrToStringUni(text) is { Length: > 3 } path && path[1] == ':' ? path : null; }
        finally { Marshal.FreeCoTaskMem(text); }
    }

    public void Dispose()
    {
        _disposed = true;
        _watcher.Dispose();
    }

    [DllImport("shell32.dll")] private static extern int SHGetKnownFolderPath(in Guid folder, uint flags, nint token, out nint path);
}
