using System.Diagnostics;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>Keeps the separate guard process running while the Dock replaces the Windows taskbar.</summary>
internal sealed class TaskbarSession(Action changed, Action userRestored) : IDisposable
{
    private readonly DispatcherTimer _pulse = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly List<long> _failures = [];
    private Process? _guard;
    private EventWaitHandle? _ready, _stop;
    private bool _wanted, _recovering, _shownReady, _gaveUp;

    public bool Wanted => _wanted && !_gaveUp;
    public bool Ready => _wanted && _guard is { HasExited: false } && _ready?.WaitOne(0) == true;
    public string Status => _gaveUp ? "Windows gibt die Taskleiste gerade nicht frei. Schalte den Ersatz aus und wieder ein."
        : Ready ? "Aktiv. Beim Beenden von NexShell kommt die Windows-Taskleiste zurück."
        : _wanted ? "Dock übernimmt …" : "Aus. Windows zeigt seine eigene Taskleiste.";

    public void Want(bool replace)
    {
        if (_wanted == replace) return;
        _wanted = replace;
        _gaveUp = false;
        _failures.Clear();
        if (replace) Start();
        else _stop?.Set(); // The pulse notices the end of the guard.
        changed();
    }

    private void Start()
    {
        if (_guard is not null || _recovering) return;
        try
        {
            string token = Guid.NewGuid().ToString("N");
            _ready = NewSignal("ready");
            _stop = NewSignal("stop");
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var argument in new[] { "--taskbar-guard", Environment.ProcessId.ToString(), token }) start.ArgumentList.Add(argument);
            _guard = Process.Start(start) ?? throw new InvalidOperationException();
            _pulse.Tick -= Check;
            _pulse.Tick += Check;
            _pulse.Start();

            EventWaitHandle NewSignal(string purpose) => new(false, EventResetMode.ManualReset, TaskbarGuard.Signal(token, purpose));
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or System.IO.IOException or UnauthorizedAccessException)
        {
            Release();
            _gaveUp = true;
        }
    }

    private void Check(object? sender, EventArgs e)
    {
        if (_guard is { HasExited: true } guard)
        {
            int result = guard.ExitCode;
            Release();
            if (result == TaskbarGuard.UserRestored)
            {
                _wanted = false;
                changed();
                userRestored();
                return;
            }
            if (result != 0) Recover();
            else if (_wanted) Start();
        }
        if (_shownReady == Ready) return;
        _shownReady = Ready;
        changed();
    }

    // The guard failed or was ended from outside. Give the taskbar back first, then try again a few times.
    private void Recover()
    {
        long now = NativeWindows.ElapsedMilliseconds;
        _failures.Add(now);
        _gaveUp = !TaskbarIntegration.MayRetry(_failures, now);
        _recovering = true;
        var dispatcher = _pulse.Dispatcher;
        _ = Task.Run(TaskbarGuard.RestoreManually).ContinueWith(_ => dispatcher.InvokeAsync(() =>
        {
            _recovering = false;
            if (_wanted && !_gaveUp) Start();
            changed();
        }));
    }

    private void Release()
    {
        _pulse.Stop();
        _guard?.Dispose(); _guard = null;
        _ready?.Dispose(); _ready = null;
        _stop?.Dispose(); _stop = null;
    }

    public void Dispose()
    {
        _wanted = false;
        _stop?.Set();
        _ = _guard?.WaitForExit(3500);
        Release();
    }
}
