namespace NexShell.Core;

public static class IslandLayout
{
    public static bool IsExpanded(bool hovered, bool pinned, bool moduleOpen, bool hoverEnabled) =>
        pinned || moduleOpen || hovered && hoverEnabled;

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
