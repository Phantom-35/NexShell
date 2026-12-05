using System.Diagnostics;
using System.Windows.Threading;

namespace NexShell.Desktop;

internal sealed class TaskbarSession(Action changed) : IDisposable
{
    private Process? _guard;
    private EventWaitHandle? _ready, _keep, _stop;
    private bool _restoring;
    private (bool Ready, bool Confirmed)? _shown;
    private readonly DispatcherTimer _pulse = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
    private string? _notice;

    public bool Running => _guard is { HasExited: false } && !_restoring && _stop?.WaitOne(0) != true;
    public bool CanStart => _guard is null && !_restoring;
    public bool Ready => Running && _ready?.WaitOne(0) == true;
    public bool Confirmed => Ready && _keep?.WaitOne(0) == true;
    public string Status => Confirmed ? "NexShell ersetzt die Taskleiste für diese Sitzung."
        : Ready ? "Dock prüfen. Ohne Bestätigung kehrt die Taskleiste nach 25 Sekunden zurück."
        : Running ? "Taskleisten-Test wird vorbereitet …" : _notice ?? "Windows-Taskleiste ist verfügbar.";

    public void Start(nint dock, int height)
    {
        if (!CanStart || dock == 0) return;
        try
        {
            string token = Guid.NewGuid().ToString("N");
            _ready = NewSignal("ready");
            _keep = NewSignal("keep");
            _stop = NewSignal("stop");
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var argument in new[] { "--taskbar-guard", Environment.ProcessId.ToString(), token, dock.ToString(), height.ToString() })
                start.ArgumentList.Add(argument);
            _guard = Process.Start(start) ?? throw new InvalidOperationException();
            _pulse.Tick += Check;
            _pulse.Start();
            changed();

            EventWaitHandle NewSignal(string purpose) => new(false, EventResetMode.ManualReset, TaskbarGuard.Signal(token, purpose));
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or UnauthorizedAccessException)
        {
            Dispose();
            _notice = "Taskleisten-Test konnte nicht gestartet werden.";
            changed();
        }
    }

    public void Keep()
    {
        if (Ready) _keep?.Set();
        changed();
    }

    public void Restore()
    {
        _stop?.Set();
        if (CanStart) { _notice = null; RecoverGuard(); }
    }

    private void Check(object? sender, EventArgs e)
    {
        if (_guard is { HasExited: true } guard)
        {
            int result = guard.ExitCode;
            Dispose();
            _notice = result switch
            {
                0 => null,
                5 => "Windows hat den unteren Bildschirmrand für die Übernahme nicht freigegeben.",
                _ => "Taskleisten-Test beendet. Windows muss die Dock-Fläche ohne zusätzlichen Abstand freigeben."
            };
            if (result != 0) RecoverGuard();
        }
        var state = (Ready, Confirmed);
        if (_shown == state) return;
        _shown = state;
        changed();
    }

    private void RecoverGuard()
    {
        _restoring = true;
        var dispatcher = _pulse.Dispatcher;
        _ = Task.Run(TaskbarGuard.RestoreManually).ContinueWith(result => dispatcher.InvokeAsync(() =>
        {
            _restoring = false;
            if (!result.IsCompletedSuccessfully || !result.Result)
                _notice = "Taskleisten-Rückbau konnte nicht bestätigt werden.";
            changed();
        }));
    }

    public void Dispose()
    {
        _pulse.Stop();
        _pulse.Tick -= Check;
        _stop?.Set();
        _guard?.Dispose(); _guard = null;
        _ready?.Dispose(); _ready = null;
        _stop?.Dispose(); _stop = null;
        _keep?.Dispose(); _keep = null;
        _shown = null;
    }

    public void Shutdown()
    {
        _stop?.Set();
        _ = _guard?.WaitForExit(3500);
        Dispose();
    }
}
