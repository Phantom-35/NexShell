namespace NexShell.Core;

/// <summary>
/// Waits a little longer after every failure in a row and forgets them after a quiet minute. A few unlucky moments
/// in a long day, such as a window that closes at the wrong time, therefore never turn a function off for good.
/// </summary>
public sealed class Patience
{
    private int _failures;
    private long _last, _until;

    public bool Ready(long now) => now >= _until;

    /// <returns>How many milliseconds to wait before the next try.</returns>
    public int Failed(long now)
    {
        if (now - _last > 60_000) _failures = 0;
        _last = now;
        int wait = 500 << Math.Min(_failures++, 6);
        _until = now + wait;
        return wait;
    }

    public void Forget() => (_failures, _last, _until) = (0, 0, 0);
}
