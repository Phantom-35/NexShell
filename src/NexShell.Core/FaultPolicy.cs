namespace NexShell.Core;

public enum FaultAnswer { GoOn, Restart, Stop }

/// <summary>
/// One failed click must not take the Dock and the taskbar away. Errors that keep coming end the session,
/// and a new one takes over, unless this one had barely begun.
/// </summary>
public sealed class FaultPolicy(long started)
{
    public const int Allowed = 2;
    public const long Window = 60_000, Settled = 120_000;
    private readonly Queue<long> _faults = new();

    public FaultAnswer Next(long now, bool fatal = false)
    {
        while (_faults.TryPeek(out long first) && now - first > Window) _faults.Dequeue();
        _faults.Enqueue(now);
        if (!fatal && _faults.Count <= Allowed) return FaultAnswer.GoOn;
        // Without this limit a fault during the start would restart the program for ever.
        return now - started >= Settled ? FaultAnswer.Restart : FaultAnswer.Stop;
    }
}
