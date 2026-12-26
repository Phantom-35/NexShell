using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using NexShell.Core;

namespace NexShell.Windows;

public sealed record FrameView(FrameStatistics? Statistics, double[] Recent);
public sealed class FrameCapture : IDisposable
{
    public const string AccessDenied = "Windows verweigert den ETW-Zugriff";
    private const string ExpectedSha256 = "B2A706BC6AD475749E3B7E3409263AA1E6906D45BDCF993F6DBC0F660188F1AF";
    private readonly object _gate = new();
    private sealed class Chain
    {
        public readonly SampleRing<(double Seconds, double Milliseconds)> History = new(2048);
        public long Received;
        public double Last;
    }

    private readonly Dictionary<string, Chain> _chains = new(StringComparer.Ordinal);
    private string? _selected;
    private PerformanceSession? _session;
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _run;
    private int _disposed;
    private volatile string? _error;
    public string? Error { get => _error; private set => _error = value; }

    public FrameCapture(string path, int pid)
    {
        _run = Task.Run(() => Capture(path, pid, _stop.Token));
    }

    /// <summary>Over without an error, because the tool measures for one hour at most.</summary>
    public bool Finished => _run.IsCompleted && Error is null;

    private async Task Capture(string path, int pid, CancellationToken token)
    {
        var session = "NexShell-" + Guid.NewGuid().ToString("N");
        using var tool = new Process();
        string? stagedPath = null;
        string? staging = null;
        try
        {
            if (!AppSettings.IsExecutablePath(path) || !LocalFile(path)) { Error = "PresentMon-Datei ungültig"; return; }
            if (new FileInfo(path).Length != 980320)
            { Error = "PresentMon-Datei entspricht nicht der geprüften Version 2.6.0"; return; }
            staging = Directory.CreateTempSubdirectory("NexShell-PresentMon-").FullName;
            stagedPath = Path.Combine(staging, "PresentMon-2.6.0-x64.exe");
            // File.Copy keeps Windows zone information. Verify and hold the exact staged image used by the launcher.
            File.Copy(path, stagedPath, overwrite: false);
            using var verified = new FileStream(stagedPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (verified.Length != 980320 || Convert.ToHexString(await SHA256.HashDataAsync(verified, token).ConfigureAwait(false)) != ExpectedSha256)
            { Error = "PresentMon-Datei entspricht nicht der geprüften Version 2.6.0"; return; }
            token.ThrowIfCancellationRequested();
            tool.StartInfo = Launcher(stagedPath, "--process_id", pid.ToString(CultureInfo.InvariantCulture), "--session_name", session,
                "--output_stdout", "--no_console_stats", "--v1_metrics", "--no_track_input", "--no_track_gpu", "--no_track_display",
                "--timed", "3600", "--terminate_after_timed", "--terminate_on_proc_exit");
            if (!tool.Start()) { Error = "PresentMon konnte nicht gestartet werden"; return; }

            var errors = tool.StandardError.ReadToEndAsync(token);
            var parser = new PresentRows(pid);
            while (await tool.StandardOutput.ReadLineAsync(token).ConfigureAwait(false) is { } row)
                if (parser.Read(row, out var frame)) Add(frame);
            await tool.WaitForExitAsync(token).ConfigureAwait(false);
            string diagnostics = await errors.ConfigureAwait(false);
            if (tool.ExitCode != 0 && !token.IsCancellationRequested)
                Error = diagnostics.Contains("access denied", StringComparison.OrdinalIgnoreCase)
                    ? AccessDenied : "PresentMon hat die Messung beendet";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        { Error = "PresentMon konnte nicht gestartet werden"; }
        finally
        {
            try
            {
                if (stagedPath is not null && tool.Id > 0 && !tool.HasExited)
                {
                    using var stopTool = Process.Start(Launcher(stagedPath, "--session_name", session, "--terminate_existing_session"));
                    using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    if (stopTool is not null) await stopTool.WaitForExitAsync(limit.Token).ConfigureAwait(false);
                    await tool.WaitForExitAsync(limit.Token).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or OperationCanceledException or System.ComponentModel.Win32Exception)
            {
                try { if (!tool.HasExited) { tool.Kill(); _ = tool.WaitForExit(500); } }
                catch (Exception kill) when (kill is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            }
            finally
            {
                try
                {
                    if (stagedPath is not null) File.Delete(stagedPath);
                    if (staging is not null) Directory.Delete(staging);
                }
                catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    private static bool LocalFile(string path)
    {
        for (string? item = path; item is not null; item = Path.GetDirectoryName(item))
            if ((File.GetAttributes(item) & (FileAttributes.ReparsePoint | FileAttributes.Device)) != 0) return false;
        return new DriveInfo(Path.GetPathRoot(path)!).DriveType == DriveType.Fixed;
    }

    private static ProcessStartInfo Launcher(string path, params string[] args)
    {
        var start = new ProcessStartInfo(path) { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Environment.SystemDirectory };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        return start;
    }

    private void Add(FrameRecord frame)
    {
        lock (_gate)
        {
            long now = Environment.TickCount64;
            if (!_chains.TryGetValue(frame.Chain, out var chain))
            {
                if (_chains.Count == 6)
                {
                    var stale = _chains.FirstOrDefault(item => now - item.Value.Received > 2000 &&
                        (_session is null || item.Key != _selected)).Key;
                    if (stale is null) return;
                    _chains.Remove(stale);
                }
                _chains.Add(frame.Chain, chain = new());
            }
            if (chain.History.Count != 0 && frame.Seconds <= chain.Last) return;
            chain.Last = frame.Seconds;
            chain.Received = now;
            chain.History.Add((frame.Seconds, frame.Milliseconds));
            if (_selected == frame.Chain) _session?.Frame(frame.Milliseconds);
        }
    }

    public FrameView Read()
    {
        lock (_gate)
        {
            long now = Environment.TickCount64;
            if (_selected is null || _session is null)
                _selected = _chains.Where(item => now - item.Value.Received <= 2000).OrderByDescending(
                    item => item.Value.History.Count).FirstOrDefault().Key;
            if (_selected is null || !_chains.TryGetValue(_selected, out var chain) || now - chain.Received > 2000)
                return new(null, []);
            var recent = chain.History.Read().Where(row => chain.Last - row.Seconds <= 2).Select(row => row.Milliseconds).ToArray();
            return new(FrameStatistics.Calculate(recent), recent.TakeLast(120).ToArray());
        }
    }

    public void Observe(PerformanceSession? session)
    {
        lock (_gate) _session = session;
    }

    public Task End()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _stop.Cancel();
            _ = _run.ContinueWith(_ => _stop.Dispose(), TaskScheduler.Default);
        }
        return _run;
    }

    public void Dispose() => End();
}
