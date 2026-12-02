namespace NexShell.Core;

public static class IslandLayout
{
    public static bool IsExpanded(bool hovered, bool pinned, bool moduleOpen, bool hoverEnabled) =>
        pinned || moduleOpen || hovered && hoverEnabled;

    public static (int Width, int BodyHeight) For(ProductivityModule? module, int mediaWidth) => module switch
    {
        ProductivityModule.Shelf => (Math.Max(584, mediaWidth), 390),
        ProductivityModule.Clipboard => (Math.Max(604, mediaWidth), 405),
        ProductivityModule.Notes => (Math.Max(664, mediaWidth), 473),
        ProductivityModule.Tasks => (Math.Max(684, mediaWidth), 502),
        _ => (mediaWidth, 0)
    };

    public static int WidgetWidth(WidgetView view, int mediaWidth) => Math.Max(mediaWidth, view switch
    {
        WidgetView.Weather => 538, WidgetView.Calendar => 520, WidgetView.WorldClock => 510, _ => 434
    });
}
