namespace NexShell.Core;

public static class IslandLayout
{
    public static bool IsExpanded(bool hovered, bool pinned, bool moduleOpen, bool hoverEnabled, bool returning = false) =>
        pinned || moduleOpen || returning || hovered && hoverEnabled;

    /// <summary>Every page of the open Island has this one width. Changing pages then only moves its lower edge.</summary>
    public static int Width(int chosen) => chosen + 56;
}

/// <summary>Distinguishes pointer departure from content shrinking under a navigation click.</summary>
public sealed class IslandReturn
{
    private (int X, int Y)? _origin;
    private long _settled;
    public bool Active { get; private set; }

    public void Begin((int X, int Y)? pointer, long now, int transitionMilliseconds)
    {
        _origin = pointer;
        _settled = now + transitionMilliseconds;
        Active = true;
    }

    public bool Observe((int X, int Y)? pointer, long now, int tolerance = 3)
    {
        if (!Active || now < _settled || pointer is not { } current) return false;
        if (_origin is { } origin && Math.Max(Math.Abs((long)origin.X - current.X),
            Math.Abs((long)origin.Y - current.Y)) <= tolerance) return false;
        Reset();
        return true;
    }

    public void Reset() => Active = false;
}
