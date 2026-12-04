namespace NexShell.Core;

public readonly record struct TaskbarIdentity(nint Window, uint ProcessId, long ProcessStart);
public readonly record struct TaskbarSurface(TaskbarIdentity Identity, bool Visible);

public interface ITaskbarVisibility
{
    TaskbarSurface[] Snapshot();
    bool? CurrentVisibility(TaskbarIdentity target);
    bool SetVisibility(TaskbarIdentity target, bool visible);
}

public sealed class TaskbarLease(ITaskbarVisibility windows)
{
    private readonly List<TaskbarIdentity> _restore = [];
    private IDisposable? _reservation;

    public bool TryAcquire(Func<IDisposable?> reserve, Action<TaskbarIdentity[]>? checkpoint = null,
        bool allowAlreadyHidden = false)
    {
        if (_reservation is not null || _restore.Count != 0) return false;
        var targets = windows.Snapshot();
        if (targets.Length == 0 || !allowAlreadyHidden && !targets.Any(target => target.Visible)) return false;
        bool complete = false;
        try
        {
            foreach (var target in targets.Where(target => target.Visible))
            {
                if (windows.CurrentVisibility(target.Identity) != true) return false;
                // Record before issuing the request. A timed-out request may still apply.
                _restore.Add(target.Identity);
                checkpoint?.Invoke(_restore.ToArray());
                if (!windows.SetVisibility(target.Identity, false) || windows.CurrentVisibility(target.Identity) != false)
                    return false;
            }
            _reservation = reserve();
            complete = _reservation is not null;
            return complete;
        }
        finally
        {
            if (!complete) _ = Restore();
        }
    }

    public bool StillOwned() => _reservation is not null && _restore.All(target => windows.CurrentVisibility(target) == false) &&
        windows.Snapshot().All(target => !target.Visible);

    public bool Restore()
    {
        var reservation = _reservation;
        _reservation = null;
        try { reservation?.Dispose(); }
        finally
        {
            _restore.RemoveAll(target => RestoreWindow(windows, target));
        }
        return _restore.Count == 0;
    }

    public static bool RestoreWindow(ITaskbarVisibility windows, TaskbarIdentity target) =>
        windows.CurrentVisibility(target) is not false ||
        windows.SetVisibility(target, true) && windows.CurrentVisibility(target) != false;
}
