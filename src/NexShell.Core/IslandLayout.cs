namespace NexShell.Core;

public static class IslandLayout
{
    public static bool IsExpanded(bool hovered, bool pinned, bool moduleOpen, bool hoverEnabled, bool returning = false) =>
        pinned || moduleOpen || returning || hovered && hoverEnabled;

    public static (int Width, int BodyHeight) For(ProductivityModule? module, int mediaWidth, bool editing = false) => module switch
    {
        ProductivityModule.Shelf => (Math.Max(460, mediaWidth), 224),
        ProductivityModule.Clipboard => (Math.Max(462, mediaWidth), 206),
        ProductivityModule.Notes => (Math.Max(editing ? 536 : 468, mediaWidth), editing ? 314 : 249),
        ProductivityModule.Tasks => (Math.Max(editing ? 548 : 468, mediaWidth), editing ? 355 : 249),
        _ => (mediaWidth, 0)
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

    public bool Observe((int X, int Y)? pointer, long now)
    {
        if (!Active || now < _settled || pointer is null || pointer == _origin) return false;
        Reset();
        return true;
    }

    public void Reset() => Active = false;
}
