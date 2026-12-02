using System.Globalization;
using System.IO;

namespace NexShell.Desktop;

internal sealed class SessionLog(string folder)
{
    private readonly string _file = Path.Combine(folder, "nexshell.log");
    private readonly Lock _sync = new();

    public void Write(string entry, Exception? error = null)
    {
        lock (_sync)
        {
            try
            {
                Directory.CreateDirectory(folder);
                if (new FileInfo(_file) is { Exists: true, Length: > 128 * 1024 })
                    File.Move(_file, _file + ".old", overwrite: true);
                string details = error is null ? "" : $" [{error.GetType().Name} 0x{error.HResult:X8}]";
                if (error is not null && entry is "Unerwarteter Anwendungsfehler." or "Start fehlgeschlagen." or "Windows-Mediensitzungen sind derzeit nicht verfügbar." or "Windows-Apps konnten nicht geladen werden. Aktualisieren versucht es erneut.")
                {
                    var methodNames = new System.Diagnostics.StackTrace(error, fNeedFileInfo: false).GetFrames()
                        .Take(8).Select(frame => frame.GetMethod()?.DeclaringType?.Name + "." + frame.GetMethod()?.Name);
                    details += " " + string.Join(" > ", methodNames);
                }
                File.AppendAllText(_file, DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture)
                    + " " + entry + details + Environment.NewLine);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Trace.WriteLine(entry);
            }
        }
    }
}
