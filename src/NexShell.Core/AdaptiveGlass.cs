namespace NexShell.Core;

public enum GlassDensity { Compact, Expanded, Media, Dock, Launcher, Controls, Preview, Hint, SettingsRail, Search }

public static class AdaptiveGlass
{
    // The compositor maps black and white behind the glass into this range.
    // Color stays visible while the luminance leaves room for legible text.
    public static (double Gain, double Lift) Luminance(bool light) => light ? (.27, .69) : (.31, .13);

    public static double BackdropTint(GlassDensity density, int preference, bool light)
    {
        double baseline = density switch
        {
            GlassDensity.Compact or GlassDensity.Dock => light ? .22 : .16,
            GlassDensity.Launcher or GlassDensity.Controls or GlassDensity.Search => light ? .30 : .24,
            _ => light ? .32 : .26
        };
        return Math.Clamp(baseline + (Math.Clamp(preference, 78, 100) - 88) / 90d, .08, .50);
    }

    // The extreme shade text can meet: brightest on dark glass, darkest on light glass.
    public static double WorstBackdrop(bool light)
    {
        var (gain, lift) = Luminance(light);
        return light ? lift : gain + lift;
    }

    // At the darkest point of a light surface and the brightest point of a dark
    // surface, the material still has to support legible foreground controls.
    public static double Opacity(GlassDensity density, int preference, bool light)
    {
        double baseline = density switch
        {
            GlassDensity.Compact or GlassDensity.Dock => light ? .66 : .60,
            GlassDensity.Media => light ? .72 : .70,
            GlassDensity.Controls => light ? .70 : .64,
            GlassDensity.Launcher or GlassDensity.Search => light ? .73 : .67,
            GlassDensity.Expanded => light ? .73 : .69,
            GlassDensity.Preview => .80,
            GlassDensity.SettingsRail => .64,
            _ => .73
        };
        return Math.Clamp(baseline + (Math.Clamp(preference, 78, 100) - 88) / 180d,
            light ? .60 : .57, .86);
    }
}
