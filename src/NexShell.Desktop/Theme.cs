using System.Windows;
using System.Windows.Media;
using NexShell.Core;

namespace NexShell.Desktop;

internal sealed class Theme(ResourceDictionary resources)
{
    private (bool Dark, bool HighContrast, AccentTone Accent)? _current;
    public bool IsDark => _current is { Dark: true, HighContrast: false };

    public void Apply(AppSettings settings, bool systemDark)
    {
        bool dark = settings.Theme == AppearanceMode.Dark || settings.Theme == AppearanceMode.System && systemDark;
        bool highContrast = SystemParameters.HighContrast;
        var state = (dark, highContrast, settings.Accent);
        if (_current == state && !highContrast)
            return;
        _current = state;

        var (lightAccent, darkAccent) = settings.Accent switch
        {
            AccentTone.Blue => ("#235AA4", "#A2C7FF"),
            AccentTone.Lilac => ("#61449C", "#D1BCFF"),
            AccentTone.Coral => ("#9D3A39", "#FFB2A6"),
            AccentTone.Amber => ("#7C4E0C", "#FFD190"),
            _ => ("#13604C", "#80EDC6")
        };
        Brush("Canvas", dark ? "#111616" : "#F2F5F3", SystemColors.WindowColor);
        Brush("Rail", dark ? "#151D1C" : "#E7EEEA", SystemColors.WindowColor);
        Brush("Surface", dark ? "#1A2322" : "#FFFFFF", SystemColors.WindowColor);
        Brush("Raised", dark ? "#222D2C" : "#EAF0ED", SystemColors.WindowColor);
        Brush("Hover", dark ? "#2E3D3A" : "#DAE9E1", SystemColors.ControlColor);
        Brush("Outline", dark ? "#364542" : "#BCCBC3", SystemColors.WindowTextColor);
        Brush("Text", dark ? "#EFF5F2" : "#17241F", SystemColors.WindowTextColor);
        Brush("Muted", dark ? "#B0C2BC" : "#4D6259", SystemColors.WindowTextColor);
        Brush("Accent", dark ? darkAccent : lightAccent, SystemColors.WindowTextColor);
        Brush("AccentFill", dark ? "#263F37" : "#DEEEE6", SystemColors.ControlColor);
        Brush("Overlay", dark ? "#172120" : "#F9FDFB", SystemColors.WindowColor);
        Brush("Warning", dark ? "#FFD190" : "#7C4E0C", SystemColors.WindowTextColor);

        void Brush(string key, string value, Color highContrastValue)
        {
            var brush = new SolidColorBrush(highContrast ? highContrastValue : (Color)ColorConverter.ConvertFromString(value));
            brush.Freeze();
            resources[key] = brush;
        }
    }

    public static bool Animate(AppSettings settings) =>
        !settings.ReduceMotion && !SystemParameters.HighContrast && SystemParameters.ClientAreaAnimation;
}
