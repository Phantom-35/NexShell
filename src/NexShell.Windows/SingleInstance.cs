using System.Security.Principal;

namespace NexShell.Windows;

public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _activate;
    private readonly Mutex? _setupGuard;
    private RegisteredWaitHandle? _registration;

    public bool IsOwner { get; }

    public SingleInstance()
    {
        using var identity = WindowsIdentity.GetCurrent();
        string prefix = $@"Local\NexShell.{identity.User?.Value}";
        _activate = new EventWaitHandle(false, EventResetMode.AutoReset, prefix + ".Activate");
        try
        {
            _mutex = new Mutex(false, prefix + ".Instance");
            try { IsOwner = _mutex.WaitOne(0); }
            catch (AbandonedMutexException) { IsOwner = true; }
            if (IsOwner) _setupGuard = new Mutex(false, @"Local\NexShell.SetupGuard");
        }
        catch
        {
            _activate.Dispose();
            _mutex?.Dispose();
            throw;
        }
    }

    public void SignalOwner() => _activate.Set();

    public void Listen(Action activate)
    {
        _registration = ThreadPool.RegisterWaitForSingleObject(
            _activate, (_, _) => activate(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _registration?.Unregister(null);
        _activate.Dispose();
        if (IsOwner)
            _mutex.ReleaseMutex();
        _setupGuard?.Dispose();
        _mutex.Dispose();
    }
}
