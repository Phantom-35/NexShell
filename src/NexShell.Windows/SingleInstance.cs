using System.Security.Principal;

namespace NexShell.Windows;

public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _activate;
    private readonly Mutex? _setupGuard;
    private readonly EventWaitHandle _exit;
    // The uninstaller sets this one itself. It has to work when a virus scanner has already taken NexShell.exe away.
    private readonly EventWaitHandle? _setupExit;
    private RegisteredWaitHandle? _registration, _exitRegistration, _setupRegistration;

    public bool IsOwner { get; }

    public SingleInstance()
    {
        string prefix = Prefix();
        _activate = new EventWaitHandle(false, EventResetMode.AutoReset, prefix + ".Activate");
        _exit = new EventWaitHandle(false, EventResetMode.AutoReset, prefix + ".Exit");
        try
        {
            _mutex = new Mutex(false, prefix + ".Instance");
            try { IsOwner = _mutex.WaitOne(0); }
            catch (AbandonedMutexException) { IsOwner = true; }
            if (IsOwner)
            {
                _setupExit = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\NexShell.SetupExit");
                _setupGuard = new Mutex(false, @"Local\NexShell.SetupGuard");
            }
        }
        catch
        {
            _activate.Dispose();
            _exit.Dispose();
            _setupExit?.Dispose();
            _mutex?.Dispose();
            throw;
        }
    }

    public void SignalOwner() => _activate.Set();

    private static string Prefix()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return $@"Local\NexShell.{identity.User?.Value}";
    }

    /// <summary>Setup and uninstaller ask the running NexShell to close. It saves and gives the taskbar back as always.</summary>
    public static void AskToExit()
    {
        if (!EventWaitHandle.TryOpenExisting(Prefix() + ".Exit", out var exit)) return;
        using (exit) exit.Set();
    }

    public void ListenForExit(Action close)
    {
        _exitRegistration = ThreadPool.RegisterWaitForSingleObject(_exit, (_, _) => close(), null, Timeout.Infinite, executeOnlyOnce: true);
        if (_setupExit is not null)
            _setupRegistration = ThreadPool.RegisterWaitForSingleObject(_setupExit, (_, _) => close(), null, Timeout.Infinite, executeOnlyOnce: true);
    }

    public void Listen(Action activate)
    {
        _registration = ThreadPool.RegisterWaitForSingleObject(
            _activate, (_, _) => activate(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _registration?.Unregister(null);
        _exitRegistration?.Unregister(null);
        _setupRegistration?.Unregister(null);
        _activate.Dispose();
        _exit.Dispose();
        _setupExit?.Dispose();
        if (IsOwner)
            _mutex.ReleaseMutex();
        _setupGuard?.Dispose();
        _mutex.Dispose();
    }
}
