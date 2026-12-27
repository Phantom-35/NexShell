namespace NexShell.Core;

public enum TaskbarMode { Coexist, WindowsAutoHide }

public static class TaskbarIntegration
{
    public static bool CanReserveBottom(PixelRect monitor, PixelRect work, int height) =>
        monitor.Width > 0 && work.Height > 0 && (height == 0 || height is >= 24 and <= 240 && height * 2 < work.Height) &&
        work.Y + work.Height == monitor.Y + monitor.Height;

    public static PixelRect ReserveBottom(PixelRect shellOffer, int requestedHeight) =>
        new(shellOffer.X, shellOffer.Y + shellOffer.Height - Math.Clamp(requestedHeight, 0, shellOffer.Height),
            shellOffer.Width, Math.Clamp(requestedHeight, 0, shellOffer.Height));

    /// <summary>Every icon keeps its place only if the Dock does not cover it. The last row may lack its empty line of text.</summary>
    public static bool IconsFit(IEnumerable<(int X, int Y)> points, IEnumerable<PixelRect> areas, int height)
    {
        var all = areas.ToArray();
        return points.All(point => all.Any(area => point.X >= area.X && point.X < area.X + area.Width &&
            point.Y >= area.Y && point.Y + height * 3 / 4 <= area.Y + area.Height));
    }

    /// <summary>A bar at the upper edge pushes the icons of its display down by its height, and lets them up again.</summary>
    public static (int X, int Y) IconPlace((int X, int Y) point, IEnumerable<(PixelRect Bounds, int Before, int Now)> displays)
    {
        foreach (var (bounds, before, now) in displays)
            if (point.X >= bounds.X && point.X < bounds.X + bounds.Width && point.Y >= bounds.Y && point.Y < bounds.Y + bounds.Height)
                return (point.X, point.Y + now - before);
        return point;
    }

    /// <summary>Settings that change how much space the Dock reserves, and where.</summary>
    public static bool SpaceChanges(AppSettings before, AppSettings after) =>
        before.MenuBar != after.MenuBar || (before.ReplaceTaskbar && before.ShowDock || after.ReplaceTaskbar && after.ShowDock) &&
        ((before.ReplaceTaskbar, before.ShowDock, before.DockOnAllDisplays, before.DockAutoHide, before.ReserveReplacementDockSpace, before.DockScale, before.DockMonitorId, before.MonitorId)
            != (after.ReplaceTaskbar, after.ShowDock, after.DockOnAllDisplays, after.DockAutoHide, after.ReserveReplacementDockSpace, after.DockScale, after.DockMonitorId, after.MonitorId)
            || !before.ExtraDockMonitors.SequenceEqual(after.ExtraDockMonitors));

    /// <summary>Three failures within five minutes end the attempts, so a broken shell never flickers forever.</summary>
    public static bool MayRetry(IEnumerable<long> failures, long now) => failures.Count(time => now - time < 300_000) < 3;

    // Keep an explicit Windows reveal strip even when the Dock itself can reveal
    // from the edge and its normal spacing is configured to zero.
    public static int DockGap(TaskbarMode mode, int preferredGap, bool dockUsesEdge, bool replacing = false) =>
        replacing ? dockUsesEdge ? 0 : 4 : mode == TaskbarMode.WindowsAutoHide ? Math.Max(12, preferredGap) : dockUsesEdge ? 0 : preferredGap;
}
