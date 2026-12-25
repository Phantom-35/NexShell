using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NexShell.Desktop;

/// <summary>
/// Optional recipe for a glass surface that should read as one solid object. Surfaces without a body
/// keep the shared material unchanged.
/// </summary>
internal sealed record GlassBody
{
    public required Color Dark { get; init; }
    public required Color Light { get; init; }
    public required double DarkTint { get; init; }
    public required double LightTint { get; init; }
    /// <summary>Range into which the compositor maps black and white behind the glass.</summary>
    public required (double Gain, double Lift) DarkRange { get; init; }
    public required (double Gain, double Lift) LightRange { get; init; }
    public required (float Inset, float Glow, float Saturation)[] Rim { get; init; }

    /// <summary>
    /// A deep, even body. Less of the scene's contrast passes than in the Dock, so a colourful wallpaper
    /// tints the Island without breaking it into patches.
    /// </summary>
    public static readonly GlassBody Island = new()
    {
        Dark = Color.FromRgb(9, 11, 16), Light = Color.FromRgb(250, 251, 253),
        DarkTint = .46, LightTint = .34,
        DarkRange = (.42, .03), LightRange = (.34, .66),
        Rim = [(0, .06f, 1.25f), (1.5f, .025f, 1.2f), (3.5f, 0, 1.15f)]
    };

    /// <summary>A flat shape ends in a true half circle, a tall one keeps the full radius.</summary>
    public static double Fit(FrameworkElement surface, double radius) =>
        surface.ActualHeight > 0 ? Math.Min(radius, surface.ActualHeight / 2) : radius;

    public (double Gain, double Lift) Range(bool light) => light ? LightRange : DarkRange;

    public double Tint(int preference, bool light) =>
        Math.Clamp((light ? LightTint : DarkTint) + (Math.Clamp(preference, 78, 100) - 88) / 90d, .30, .60);

    public double Worst(bool light) => light ? LightRange.Lift : DarkRange.Gain + DarkRange.Lift;

    public LinearGradientBrush Fill(Color tint, byte alpha, bool light) => new()
    {
        StartPoint = new Point(0, 0), EndPoint = new Point(0, 1),
        GradientStops =
        [
            new(With(Theme.Mix(tint, Colors.White, light ? .6 : .085), alpha), 0),
            new(With(Theme.Mix(tint, Colors.White, light ? .3 : .03), alpha), .3),
            new(With(tint, alpha), .7),
            new(With(Theme.Mix(tint, Colors.Black, light ? .02 : .3), alpha), 1)
        ]
    };

    /// <summary>What the glass looks like on a calm background. Carries the shape while it moves.</summary>
    public LinearGradientBrush Solid(bool light) =>
        Fill(Theme.Mix(light ? Light : Dark, light ? Colors.Black : Colors.White, light ? .07 : .06), 255, light);

    /// <summary>Light from above: a bright upper edge that runs out along the sides.</summary>
    public LinearGradientBrush Edge(bool light) => new()
    {
        GradientStops = light
            ? [new(Color.FromArgb(255, 255, 255, 255), 0), new(Color.FromArgb(170, 255, 255, 255), .35),
               new(Color.FromArgb(20, 20, 28, 44), .75), new(Color.FromArgb(44, 20, 28, 44), 1)]
            : [new(Color.FromArgb(118, 255, 255, 255), 0), new(Color.FromArgb(46, 255, 255, 255), .28),
               new(Color.FromArgb(20, 255, 255, 255), .7), new(Color.FromArgb(38, 255, 255, 255), 1)]
    };

    private static Color With(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);
}

/// <summary>Colours that exist only inside the Island, resolved from the surface's own contrast.</summary>
internal static class IslandPalette
{
    // The brightest dark and the darkest light the album glow may reach; text is checked against these.
    public const double GlowDark = .085, GlowLight = .47;

    public static bool IsLight(FrameworkElement surface) => ((SolidColorBrush)surface.FindResource("Text")).Color.R < 128;

    public static void Apply(Border surface, Color? cover)
    {
        var values = surface.Resources;
        var text = ((SolidColorBrush)surface.FindResource("Text")).Color;
        var state = (SystemParameters.HighContrast, text, cover);
        // System colours of a contrast theme can change while the theme stays on.
        if (!SystemParameters.HighContrast && Equals(values["IslandState"], state)) return;
        values["IslandState"] = state;
        if (SystemParameters.HighContrast)
        {
            values["IslandTileFill"] = values["IslandDisc"] = SystemColors.WindowBrush;
            values["IslandTrack"] = SystemColors.GrayTextBrush;
            values["IslandTileEdge"] = values["IslandTone"] = SystemColors.WindowTextBrush;
            values["IslandInk"] = SystemColors.WindowBrush;
            return;
        }
        bool light = IsLight(surface);
        values["IslandTileFill"] = light ? Fade(White(190), White(140)) : Fade(White(30), White(17));
        values["IslandTileEdge"] = light ? Fade(White(255), Color.FromArgb(26, 20, 28, 44)) : Fade(White(40), White(10));
        values["IslandDisc"] = Theme.Brush(light ? Color.FromArgb(20, 20, 28, 44) : White(30));
        values["IslandTrack"] = Theme.Brush(light ? Color.FromArgb(34, 20, 28, 44) : White(46));
        values["IslandInk"] = Theme.Brush(light ? Colors.White : Color.FromRgb(12, 14, 19));
        byte reference = light ? (byte)190 : (byte)82;
        values["IslandTone"] = Theme.Brush(cover is { } color
            ? Theme.WithContrast(light ? color : Bright(color), Color.FromRgb(reference, reference, reference), 3, text) : text);
    }

    // Raised to full strength first, a dark cover colour stays a colour instead of fading toward white.
    private static Color Bright(Color color)
    {
        double scale = 255d / Math.Max(1d, Math.Max(color.R, Math.Max(color.G, color.B)));
        return Color.FromRgb((byte)(color.R * scale), (byte)(color.G * scale), (byte)(color.B * scale));
    }

    private static Color White(byte alpha) => Color.FromArgb(alpha, 255, 255, 255);

    private static LinearGradientBrush Fade(Color top, Color bottom)
    {
        var brush = new LinearGradientBrush(top, bottom, 90);
        brush.Freeze();
        return brush;
    }
}
