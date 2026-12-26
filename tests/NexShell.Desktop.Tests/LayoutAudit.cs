using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using NexShell.Desktop;

/// <summary>Finds text that lies on top of something else, runs out of its surface or loses letters.</summary>
internal static class LayoutAudit
{
    public static List<string> Check(FrameworkElement root, bool moving = false)
    {
        var faults = new List<string>();
        var ink = new List<(FrameworkElement Part, Rect Area)>();
        Collect(root, Rect.Empty, 1);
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

        void Collect(DependencyObject node, Rect clip, double seen)
        {
            if (node is UIElement { IsVisible: false }) return;
            // While surfaces change over, the old words may still fade. Up to a third they no longer read as text.
            if (node is UIElement faded) seen *= faded.Opacity;
            if (seen < (moving ? .34 : .05)) return;
            if (node is FrameworkElement part && part.ActualWidth > 0 && part.ActualHeight > 0)
            {
                var place = part.TransformToAncestor(root);
                if (part.ClipToBounds || part is ScrollContentPresenter || part == root)
                {
                    var bounds = place.TransformBounds(new Rect(part.RenderSize));
                    clip = clip.IsEmpty ? bounds : Rect.Intersect(clip, bounds);
                    if (clip.IsEmpty) return;
                }
                if (part.Clip is { } cut)
                {
                    var bounds = place.TransformBounds(cut.Bounds);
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
                    var shown = Rect.Intersect(area, clip);
                    if (shown.IsEmpty) return;
                    bool scrolls = Above<ScrollViewer>(part) is { ComputedVerticalScrollBarVisibility: Visibility.Visible };
                    if (text && !moving && (area.Width - shown.Width > 1.5 || !scrolls && area.Height - shown.Height > 2.5))
                        faults.Add($"{Name(part)} is cut by {area.Width - shown.Width:0}×{area.Height - shown.Height:0}");
                    if (text && ((TextBlock)part).TextTrimming == TextTrimming.None && LayoutInformation(part) is { } slot && width > slot + 1.5)
                        faults.Add($"{Name(part)} is {width - slot:0} wider than its place");
                    ink.Add((part, shown));
                }
                if (part is TextBlock) return;
            }
            for (int index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++) Collect(VisualTreeHelper.GetChild(node, index), clip, seen);
        }
    }

    /// <summary>The check has to find what it is for: two words on one spot and a word beyond its surface.</summary>
    public static void CheckItself()
    {
        var clean = new StackPanel { Orientation = Orientation.Horizontal, ClipToBounds = true, Children = { new SoftText { Text = "Lautstärke" }, new SoftText { Text = "42 %" } } };
        var stacked = new Grid { Children = { new SoftText { Text = "Systemlautstärke" }, new SoftText { Text = "42 %" } } };
        var narrow = new Border { Width = 30, ClipToBounds = true, Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { new SoftText { Text = "Systemlautstärke" } } } };
        var page = new StackPanel { Children = { clean, stacked, narrow } };
        var window = new Window { Content = page, Width = 400, Height = 200, Left = -3000, Top = -3000, ShowInTaskbar = false, ShowActivated = false };
        window.Show();
        try
        {
            window.UpdateLayout();
            if (Check(clean).Count != 0 || Check(stacked).Count == 0 || Check(narrow).Count == 0)
                throw new InvalidOperationException("The layout check misses overlapping or cut text.");
        }
        finally { window.Close(); }
        Console.WriteLine("PASS the layout check finds overlapping and cut text.");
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
