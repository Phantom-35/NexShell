namespace NexShell.Core;

public enum TaskbarMode { Coexist, WindowsAutoHide }

public static class TaskbarIntegration
{
    // Keep an explicit Windows reveal strip even when the Dock itself can reveal
    // from the edge and its normal spacing is configured to zero.
    public static int DockGap(TaskbarMode mode, int preferredGap, bool dockUsesEdge) =>
        mode == TaskbarMode.WindowsAutoHide ? Math.Max(12, preferredGap) : dockUsesEdge ? 0 : preferredGap;
}
