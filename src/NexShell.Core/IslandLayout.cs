namespace NexShell.Core;

public static class IslandLayout
{
    public static bool IsExpanded(bool hovered, bool pinned, bool moduleOpen, bool hoverEnabled, bool returning = false) =>
        pinned || moduleOpen || returning || hovered && hoverEnabled;

    /// <summary>Body size of a productivity view. A known entry count lets the list views follow their content.</summary>
    public static (int Width, int BodyHeight) For(ProductivityModule? module, int mediaWidth, bool editing = false, int entries = -1) => module switch
    {
        ProductivityModule.Shelf => (Math.Max(460, mediaWidth), 224),
        ProductivityModule.Clipboard => (Math.Max(462, mediaWidth), List(entries, 232, 128, 4, 120)),
        ProductivityModule.Notes => (Math.Max(editing ? 536 : 468, mediaWidth), editing ? 314 : List(entries, 249, 128, 4, 120)),
        ProductivityModule.Tasks => (Math.Max(editing ? 548 : 468, mediaWidth), editing ? 372 : List(entries, 336, 148, 3, 212)),
        _ => (mediaWidth, 0)
    };

    // Header, search and padding take about 120 px, each two-line row 44 to 46 px; two rows keep the detail column usable.
    private static int List(int entries, int unknown, int empty, int rows, int chrome) => entries switch
    {
        < 0 => unknown, 0 => empty, _ => chrome + 44 * Math.Clamp(entries, 2, rows)
    };

    public static int WidgetWidth(WidgetView view, int mediaWidth) => Math.Max(mediaWidth, view switch
    {
        WidgetView.Weather => 538, WidgetView.Calendar => 520, WidgetView.WorldClock => 454, _ => 434
    });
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
