namespace NexShell.Core;

public enum TaskbarMode { Coexist, WindowsAutoHide }
public enum TaskbarResponse { Observe, RehideOnce, Restore }

public static class TaskbarIntegration
{
    public static bool CanReserveBottom(PixelRect monitor, PixelRect work, int height) =>
        monitor.Width > 0 && work.Height > 0 && (height == 0 || height is >= 24 and <= 240 && height * 2 < work.Height) &&
        work.Y + work.Height == monitor.Y + monitor.Height;

    public static PixelRect ReserveBottom(PixelRect shellOffer, int requestedHeight) =>
        new(shellOffer.X, shellOffer.Y + shellOffer.Height - Math.Clamp(requestedHeight, 0, shellOffer.Height),
            shellOffer.Width, Math.Clamp(requestedHeight, 0, shellOffer.Height));

    public static TaskbarResponse ReviewMismatch(long milliseconds, bool reservationGood, bool canRehide) =>
        milliseconds < 550 ? TaskbarResponse.Observe :
        reservationGood && canRehide ? TaskbarResponse.RehideOnce :
        milliseconds < 1250 ? TaskbarResponse.Observe : TaskbarResponse.Restore;

    // Keep an explicit Windows reveal strip even when the Dock itself can reveal
    // from the edge and its normal spacing is configured to zero.
    public static int DockGap(TaskbarMode mode, int preferredGap, bool dockUsesEdge, bool replacing = false) =>
        replacing ? 4 : mode == TaskbarMode.WindowsAutoHide ? Math.Max(12, preferredGap) : dockUsesEdge ? 0 : preferredGap;
}
