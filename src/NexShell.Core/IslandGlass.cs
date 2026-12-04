namespace NexShell.Core;

public enum IslandGlassDensity { Compact, Expanded, Media }

public static class IslandGlass
{
    // At the darkest point of a light surface and the brightest point of a dark
    // surface, the material still has to support legible foreground controls.
    public static double Opacity(IslandGlassDensity density, int preference, bool light)
    {
        double baseline = density switch
        {
            IslandGlassDensity.Compact => light ? .63 : .58,
            IslandGlassDensity.Expanded => .79,
            _ => .71
        };
        return Math.Clamp(baseline + (Math.Clamp(preference, 35, 100) - 85) / 280d,
            light ? .60 : .55, .88);
    }
}
