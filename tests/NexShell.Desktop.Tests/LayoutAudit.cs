using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using NexShell.Desktop;

/// <summary>Finds text that lies on top of something else, runs out of its surface or loses letters.</summary>
internal static class LayoutAudit
{
    public static List<string> Check(FrameworkElement root)
    {
        var faults = new List<string>();
        var ink = new List<(FrameworkElement Part, Rect Area)>();
        Collect(root, Rect.Empty);
        for (int i = 0; i < ink.Count; i++)
            for (int j = i + 1; j < ink.Count; j++)
            {
                if (ink[i].Part is not TextBlock && ink[j].Part is not TextBlock) continue;
                var shared = Rect.Intersect(ink[i].Area, ink[j].Area);
                if (shared.IsEmpty || shared.Width < 2 || shared.Height < 3) continue;
                // A symbol or picture may lie behind text on purpose, but then it holds all of it.
                if (ink[i].Part is not TextBlock && ink[i].Area.Contains(ink[j].Area) || ink[j].Part is not TextBlock && ink[j].Area.Contains(ink[i].Area)) continue;
                faults.Add($"{Name(ink[i].Part)} overlaps {Name(ink[j].Part)} by {shared.Width:0}×{shared.Height:0}");
            }
        return faults;

        void Collect(DependencyObject node, Rect clip)
        {
            if (node is UIElement { IsVisible: false } or UIElement { Opacity: < .05 }) return;
            if (node is FrameworkElement part && part.ActualWidth > 0 && part.ActualHeight > 0)
            {
                var place = part.TransformToAncestor(root);
                if (part.ClipToBounds || part is ScrollContentPresenter || part == root)
                {
                    var bounds = place.TransformBounds(new Rect(part.RenderSize));
                    clip = clip.IsEmpty ? bounds : Rect.Intersect(clip, bounds);
                    if (clip.IsEmpty) return;
                }
                bool text = part is TextBlock { Text.Length: > 0 };
                if (text || part is System.Windows.Shapes.Path or Image or IslandBars or IslandRing || part is Border { ActualHeight: <= 8, ActualWidth: > 12, Background: not null })
                {
                    double width = part.ActualWidth, left = 0;
                    if (part is TextBlock block)
                    {
                        width = Math.Min(width, Math.Max(0, block.DesiredSize.Width - block.Margin.Left - block.Margin.Right));
                        if (block.TextAlignment == TextAlignment.Right) left = part.ActualWidth - width;
                        else if (block.TextAlignment == TextAlignment.Center) left = (part.ActualWidth - width) / 2;
                    }
                    var area = place.TransformBounds(new Rect(left, 0, width, part.ActualHeight));
                    var seen = Rect.Intersect(area, clip);
                    if (seen.IsEmpty) return;
                    bool scrolls = Above<ScrollViewer>(part) is { ComputedVerticalScrollBarVisibility: Visibility.Visible };
                    if (text && (area.Width - seen.Width > 1.5 || !scrolls && area.Height - seen.Height > 2.5))
                        faults.Add($"{Name(part)} is cut by {area.Width - seen.Width:0}×{area.Height - seen.Height:0}");
                    if (text && ((TextBlock)part).TextTrimming == TextTrimming.None && LayoutInformation(part) is { } slot && width > slot + 1.5)
                        faults.Add($"{Name(part)} is {width - slot:0} wider than its place");
                    ink.Add((part, seen));
                }
                if (part is TextBlock) return;
            }
            for (int index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++) Collect(VisualTreeHelper.GetChild(node, index), clip);
        }
    }

    private static double? LayoutInformation(FrameworkElement part) =>
        System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(part) is { IsEmpty: false } slot && slot.Width > 0
            ? slot.Width - part.Margin.Left - part.Margin.Right : null;

    private static T? Above<T>(DependencyObject part) where T : DependencyObject
    {
        for (var node = VisualTreeHelper.GetParent(part); node is not null; node = VisualTreeHelper.GetParent(node))
            if (node is T found) return found;
        return null;
    }

    private static string Name(FrameworkElement part) => part is TextBlock text ? $"“{text.Text}”" : part.Name.Length > 0 ? part.Name : part.GetType().Name;
}
