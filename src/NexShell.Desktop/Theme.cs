using System.Windows;
using System.Windows.Media;
using NexShell.Core;

namespace NexShell.Desktop;

internal sealed class Theme(ResourceDictionary resources)
{
    private (bool Dark, bool HighContrast, AccentTone Accent, AccentSource Source, string AccentColor, string WindowsAccent, string? Canvas)? _current;
    public bool IsDark => _current is { Dark: true, HighContrast: false };

    public void Apply(AppSettings settings, bool systemDark, string systemAccent)
    {
        var choice = settings.Customization;
        string? customCanvas = settings.Theme == AppearanceMode.Custom ? choice.CustomCanvas : null;
        bool dark = customCanvas is not null ? Luminance(Parse(customCanvas)) < .32
            : settings.Theme == AppearanceMode.Dark || settings.Theme == AppearanceMode.System && systemDark;
        bool highContrast = SystemParameters.HighContrast;
        var motion = Animate(settings) ? "animate" : "static";
        if (!Equals(resources["InterfaceMotion"], motion)) resources["InterfaceMotion"] = motion;
        string accentColor = choice.AccentSource == AccentSource.Windows ? systemAccent : choice.CustomAccent;
        var state = (dark, highContrast, settings.Accent, choice.AccentSource, accentColor, systemAccent, customCanvas);
        if (_current == state && !highContrast)
            return;
        _current = state;

        var (lightAccent, darkAccent) = settings.Accent switch
        {
            AccentTone.Blue => ("#235AA4", "#A2C7FF"),
            AccentTone.Lilac => ("#61449C", "#D1BCFF"),
            AccentTone.Coral => ("#9D3A39", "#FFB2A6"),
            AccentTone.Amber => ("#7C4E0C", "#FFD190"),
            AccentTone.Jade => ("#13604C", "#80EDC6"),
            _ => ("#0A64E4", "#6EA8FF")
        };
        var canvas = Parse(customCanvas ?? (dark ? "#101115" : "#F1F2F6"));
        var surface = customCanvas is not null ? Mix(canvas, dark ? Colors.White : Colors.Black, 0.06)
            : Parse(dark ? "#1A1C22" : "#FFFFFF");
        var text = customCanvas is not null ? Readable(surface) : Parse(dark ? "#F2F3F7" : "#191C26");
        var accent = Parse(choice.AccentSource == AccentSource.Palette ? dark ? darkAccent : lightAccent : accentColor);
        accent = WithContrast(accent, surface, 4.5);
        var raised = customCanvas is not null ? Mix(surface, text, .10) : Parse(dark ? "#282B34" : "#E7EAF1");

        Set("Canvas", canvas, SystemColors.WindowColor);
        Set("Rail", customCanvas is not null ? Mix(canvas, text, .035) : Parse(dark ? "#15171D" : "#E7E9F0"), SystemColors.WindowColor);
        Set("Surface", surface, SystemColors.WindowColor);
        Set("Raised", raised, SystemColors.WindowColor);
        Set("Hover", customCanvas is not null ? Mix(raised, text, .11) : Parse(dark ? "#333844" : "#DEE2EB"), SystemColors.ControlColor);
        Set("ListHover", Mix(surface, text, .052), SystemColors.ControlColor);
        Set("ListSelected", Mix(surface, text, .105), SystemColors.HighlightColor);
        Set("ControlTile", raised, SystemColors.ControlColor);
        var windowsAccent = Parse(systemAccent);
        // One blue for everything that is on or chosen. Whoever picks the Windows accent gets that one instead.
        var signal = choice.AccentSource == AccentSource.Windows ? WithContrast(windowsAccent, Colors.White, 4.5) : Parse("#0A64E4");
        Set("ControlTileOn", signal, SystemColors.HighlightColor);
        // Sliders on dark glass stay white, blue would sink into it.
        Set("SliderFill", dark ? text : signal, SystemColors.HighlightColor);
        Set("ControlTileText", Colors.White, SystemColors.HighlightTextColor);
        // Menus mark the row under the pointer, with white text at 5.3 to 1 or better than 4.5.
        Set("MenuHighlight", signal, SystemColors.HighlightColor);
        Set("MenuHighlightText", Colors.White, SystemColors.HighlightTextColor);
        Set("MenuSurface", dark ? Mix(surface, text, .10) : Mix(surface, canvas, .35), SystemColors.WindowColor);
        Set("Outline", customCanvas is not null ? Mix(surface, text, .24) : Parse(dark ? "#3B3E49" : "#C5CAD6"), SystemColors.WindowTextColor);
        Set("Text", text, SystemColors.WindowTextColor);
        Set("Muted", customCanvas is not null ? WithContrast(Mix(text, surface, .24), surface, 4.5)
            : Parse(dark ? "#B4BAC9" : "#535B6C"), SystemColors.WindowTextColor);
        Set("DisabledText", Mix(text, surface, .31), SystemColors.GrayTextColor);
        Set("Accent", accent, SystemColors.HighlightColor);
        Set("AccentFill", choice.AccentSource == AccentSource.Palette && customCanvas is null
            ? Parse(dark ? "#343E51" : "#DFE5F0") : Mix(surface, accent, .14), SystemColors.ControlColor);
        Set("Overlay", customCanvas is not null ? surface : Parse(dark ? "#171920" : "#F7F9FD"), SystemColors.WindowColor);
        var hint = OverlayChrome.GlassBrush(dark ? Parse("#0E1521") : Parse("#F8FAFE"),
            (byte)Math.Round(AdaptiveGlass.Opacity(GlassDensity.Hint, 100, !dark) * 255));
        hint.Freeze();
        resources["GlassHint"] = highContrast ? Brush(SystemColors.WindowColor) : hint;
        Set("Warning", WithContrast(Parse(dark ? "#FFD190" : "#7C4E0C"), surface, 4.5), SystemColors.WindowTextColor);
        Set("Stage", Mix(canvas, dark ? Parse("#18263B") : Parse("#DCE9F9"), .44), SystemColors.WindowColor);
        Set("StageRail", Mix(surface, dark ? Parse("#283B56") : Parse("#CEDDF0"), .18), SystemColors.WindowColor);
        Set("StagePreview", Mix(canvas, dark ? Colors.Black : Parse("#D7E3F3"), .19), SystemColors.WindowColor);
        Set("StageGlow", Parse(dark ? "#243653" : "#D0DFF2"), SystemColors.WindowColor);
        // The settings window: a calm neutral page on the window material, one tone lighter for each group.
        var settingsCanvas = customCanvas is not null ? canvas : Parse(dark ? "#1A1B1F" : "#F3F4F6");
        var settingsPanel = customCanvas is not null ? surface : Parse(dark ? "#25272C" : "#FFFFFF");
        var settingsField = Mix(settingsPanel, text, dark ? .10 : .07);
        Set("SettingsCanvas", settingsCanvas, SystemColors.WindowColor);
        Set("SettingsRail", Mix(settingsCanvas, dark ? Colors.White : Colors.Black, dark ? .045 : .05), SystemColors.WindowColor);
        Set("SettingsPanel", settingsPanel, SystemColors.WindowColor);
        Set("SettingsLine", Mix(settingsPanel, text, dark ? .10 : .09), SystemColors.WindowTextColor);
        // Groups and fields separate by tone. Only Windows contrast themes need an outline.
        Set("SettingsEdge", Colors.Transparent, SystemColors.WindowTextColor);
        Set("SettingsField", settingsField, SystemColors.WindowColor);
        Set("SettingsTrack", Mix(settingsPanel, text, dark ? .22 : .18), SystemColors.WindowColor);
        Set("SettingsKnob", Colors.White, SystemColors.WindowTextColor);
        Set("SettingsKnobEdge", Color.FromArgb(48, 0, 0, 0), SystemColors.WindowTextColor);
        Set("SettingsTile", Color.FromArgb(dark ? (byte)30 : (byte)20, text.R, text.G, text.B), SystemColors.WindowColor);
        Set("SettingsRowHover", Color.FromArgb(dark ? (byte)14 : (byte)11, text.R, text.G, text.B), Colors.Transparent);
        Set("SettingsSelection", Color.FromArgb(dark ? (byte)30 : (byte)22, text.R, text.G, text.B), Colors.Transparent);
        Set("SettingsSegment", dark ? Mix(settingsField, text, .20) : settingsPanel, SystemColors.HighlightColor);
        Set("SettingsSegmentText", text, SystemColors.HighlightTextColor);
        // Switches, primary buttons and the selected page.
        Set("SettingsFill", signal, SystemColors.HighlightColor);
        Set("SettingsOnFill", Colors.White, SystemColors.HighlightTextColor);
        Set("SettingsSignal", WithContrast(signal, settingsPanel, 4.5), SystemColors.HighlightColor);
        Set("SettingsDanger", WithContrast(Parse(dark ? "#FF8A80" : "#B3261E"), settingsField, 4.5), SystemColors.WindowTextColor);
        // The miniature desktops share one drawn scene; it rests a little darker beside dark pages.
        Set("SettingsStageShade", Color.FromArgb(dark ? (byte)72 : (byte)0, 6, 12, 20), SystemColors.WindowColor);
        // A switch that is off: white knob on grey, on glass as well as on plain surfaces.
        Set("SwitchTrack", dark ? Color.FromArgb(62, 255, 255, 255) : Color.FromArgb(46, 0, 0, 0), SystemColors.WindowColor);
        resources["AtmosphereVisibility"] = highContrast ? Visibility.Collapsed : Visibility.Visible;

        void Set(string key, Color value, Color highContrastValue) => resources[key] = Brush(highContrast ? highContrastValue : value);
    }

    public static bool Animate(AppSettings settings) => settings.Customization.Animations &&
        !settings.ReduceMotion && !SystemParameters.HighContrast && SystemParameters.ClientAreaAnimation;

    public static double Motion(AppSettings settings, double milliseconds) => milliseconds * 100 / settings.Customization.MotionPercent;

    internal static Color Parse(string value) => (Color)ColorConverter.ConvertFromString(value);

    internal static SolidColorBrush Brush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    internal static Color Mix(Color a, Color b, double fraction) => Color.FromRgb(
        (byte)Math.Round(a.R + (b.R - a.R) * fraction),
        (byte)Math.Round(a.G + (b.G - a.G) * fraction),
        (byte)Math.Round(a.B + (b.B - a.B) * fraction));

    internal static Color Readable(Color surface) => Contrast(Colors.White, surface) >= Contrast(Colors.Black, surface)
        ? Colors.White : Colors.Black;

    internal static Color WithContrast(Color foreground, Color surface, double minimum, Color? toward = null)
    {
        var text = toward ?? Readable(surface);
        var candidate = foreground;
        for (int step = 1; step <= 20 && Contrast(candidate, surface) < minimum; step++)
            candidate = Mix(foreground, text, step / 20d);
        return candidate;
    }

    internal static double Contrast(Color a, Color b)
    {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05);
    }

    private static double Luminance(Color color) => .2126 * Channel(color.R) + .7152 * Channel(color.G) + .0722 * Channel(color.B);

    private static double Channel(byte component)
    {
        double value = component / 255d;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
