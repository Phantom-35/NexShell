using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Animation;
using NexShell.Core;

namespace NexShell.Desktop;

internal sealed class OverlayChrome : IDisposable
{
    private (SurfaceStyle Style, bool HighContrast, Color Base, Color Accent, Color Border, GlassDensity? Density, bool Blur)? _previous;

    private RadialGradientBrush? _reflection;
    private LiveBackdrop? _backdrop;
    private bool _blur;
    public double TransitionMs { get; set; }

    public void TrackBackdrop(Border surface, Window owner) =>
        _backdrop = new LiveBackdrop(surface, owner, active =>
        {
            _blur = active;
            if (_previous is { Density: { } density } current && owner is not OverlayWindow { IsClosing: true })
                Apply(surface, current.Style, density);
        });

    public void PrepareBackdrop() => _backdrop?.Prepare();
    public void PresentBackdrop() => _backdrop?.Present();

    public void Light(Border surface, Point pointer)
    {
        if (_reflection is not { } reflection || surface.ActualWidth <= 0 || surface.ActualHeight <= 0)
            return;
        var center = new Point(Math.Clamp(pointer.X / surface.ActualWidth, 0, 1),
            Math.Clamp(pointer.Y / surface.ActualHeight, 0, 1));
        reflection.GradientOrigin = reflection.Center = center;
    }

    public void ResetLight()
    {
        if (_reflection is { } reflection)
            reflection.GradientOrigin = reflection.Center = new Point(.28, 0);
    }

    public void Dispose()
    {
        _previous = null;
        _backdrop?.Dispose();
        _blur = false;
        _reflection = null;
    }

    public static int Margin(SurfaceStyle style) => SystemParameters.HighContrast ? 0 : style.Shadow;

    public void Apply(Border surface, SurfaceStyle style, GlassDensity density = GlassDensity.Dock)
    {
        Color global = Global("Overlay");
        Color accent = Global("Accent");
        Color defaultBorder = Global("Outline");
        bool highContrast = SystemParameters.HighContrast;
        GlassDensity? glass = highContrast || style.Material != SurfaceMaterial.Glass ? null : density;
        var state = (style, highContrast, global, accent, defaultBorder, glass, Blur: _blur && glass.HasValue);
        var previousGlass = glass.HasValue && _previous?.Density is not null ? surface.Background as LinearGradientBrush : null;
        bool update = _previous != state;
        _previous = state;
        _backdrop?.Request(glass.HasValue, style.Radius);
        if (!update || _previous != state)
            return;
        bool renderGlass = glass.HasValue;
        _reflection = null;
        var baseColor = !highContrast && style.Background is { } background ? Theme.Parse(background) : global;

        bool lightGlass = Theme.Readable(baseColor) == Colors.Black;
        if (renderGlass)
        {
            Color neutral = lightGlass ? Color.FromRgb(248, 250, 254) : Color.FromRgb(8, 11, 17);
            baseColor = style.Background is null ? neutral : Theme.Mix(neutral, baseColor, .18);
        }
        byte alpha = highContrast ? (byte)255 : glass is { } variant
            ? (byte)Math.Round((state.Blur
                ? AdaptiveGlass.BackdropTint(variant, style.Opacity, lightGlass)
                : AdaptiveGlass.Opacity(variant, style.Opacity, lightGlass)) * 255)
            : (byte)Math.Round(style.Opacity * 2.55);
        surface.CornerRadius = new CornerRadius(style.Radius);
        surface.BorderThickness = new Thickness(highContrast ? Math.Max(1, style.BorderWidth) : style.BorderWidth);
        surface.BorderBrush = Theme.Brush(!highContrast && style.Border is { } border ? Theme.Parse(border) : defaultBorder);
        if (renderGlass && style.Border is null)
        {
            _reflection = new RadialGradientBrush
            {
                RadiusX = .68,
                RadiusY = .92,
                GradientStops =
                [
                    new(Color.FromArgb(219, 255, 255, 255), 0),
                    new(Color.FromArgb(126, 234, 244, 255), .35),
                    new(Color.FromArgb(60, 222, 235, 255), 1)
                ]
            };
            ResetLight();
            surface.BorderBrush = _reflection;
        }
        if (renderGlass)
        {
            var brush = GlassBrush(baseColor, alpha);
            if (TransitionMs > 0 && previousGlass?.GradientStops.Count == brush.GradientStops.Count && previousGlass.GradientStops[0].Color.A == alpha)
            {
                for (int i = 0; i < brush.GradientStops.Count; i++)
                {
                    var stop = brush.GradientStops[i];
                    stop.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(previousGlass.GradientStops[i].Color, stop.Color,
                        TimeSpan.FromMilliseconds(TransitionMs)) { FillBehavior = FillBehavior.Stop });
                }
            }
            else brush.Freeze();
            surface.Background = brush;
        }
        else if (!highContrast && style.Material == SurfaceMaterial.Tinted)
        {
            var top = Theme.Mix(baseColor, Theme.Mix(baseColor, accent, .22), .45);
            var brush = new LinearGradientBrush(Alpha(top, alpha), Alpha(baseColor, alpha), 90);
            brush.Freeze();
            surface.Background = brush;
        }
        else
            surface.Background = Theme.Brush(Alpha(baseColor, alpha));

        surface.Effect = highContrast || style.Shadow == 0 ? null : new DropShadowEffect
        {
            Color = Colors.Black, BlurRadius = style.Shadow, ShadowDepth = 0, Opacity = 0.30,
            RenderingBias = RenderingBias.Performance
        };

        // Local colors follow the card's contrast when it differs from the application palette.
        string[] localKeys = ["Text", "Muted", "DisabledText", "Accent", "AccentFill", "Raised", "Hover", "Outline", "Warning", "ListHover", "ListSelected", "ControlTile"];
        if (highContrast || !renderGlass && style.Background is null && style.Opacity == 100)
        {
            foreach (var key in localKeys)
                surface.Resources.Remove(key);
            return;
        }

        Color foreground = Theme.Readable(baseColor);
        Color worst = Theme.Mix(baseColor, foreground, 1 - alpha / 255d);
        Color raised = Theme.Mix(baseColor, foreground, .11);
        Apply("Text", foreground);
        Apply("Muted", Theme.WithContrast(Theme.Mix(foreground, baseColor, .18), worst, 4.5, foreground));
        Apply("DisabledText", Theme.WithContrast(Theme.Mix(foreground, baseColor, .34), worst, 3, foreground));
        Apply("Accent", Theme.WithContrast(accent, worst, 4.5, foreground));
        Apply("AccentFill", renderGlass ? Alpha(accent, 57) : Theme.Mix(baseColor, foreground, .12));
        Apply("Raised", renderGlass ? Alpha(foreground, 27) : raised);
        Apply("Hover", renderGlass ? Alpha(foreground, 48) : Theme.Mix(raised, foreground, .10));
        Apply("Outline", renderGlass ? Alpha(foreground, 51) : Theme.Mix(baseColor, foreground, .27));
        Apply("ListHover", renderGlass ? Alpha(foreground, 24) : Theme.Mix(baseColor, foreground, .075));
        Apply("ListSelected", renderGlass ? Alpha(foreground, 37) : Theme.Mix(baseColor, foreground, .14));
        Apply("ControlTile", renderGlass ? Alpha(foreground, 18) : raised);
        Apply("Warning", Theme.WithContrast(Theme.Parse("#FFD190"), worst, 4.5, foreground));

        void Apply(string key, Color color) => surface.Resources[key] = Theme.Brush(color);
    }

    // Narrow edge highlights and a quiet center preserve the background through
    // large surfaces without a dark opaque rectangle. All layers are analytic.
    internal static LinearGradientBrush GlassBrush(Color tint, byte alpha) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(0, 1),
        GradientStops =
        [
            new(Alpha(Theme.Mix(tint, Colors.White, .38), alpha), 0),
            new(Alpha(Theme.Mix(tint, Colors.White, .14), alpha), .018),
            new(Alpha(Theme.Mix(tint, Colors.White, .025), alpha), .094),
            new(Alpha(tint, alpha), .42),
            new(Alpha(Theme.Mix(tint, Colors.Black, .16), alpha), .947),
            new(Alpha(Theme.Mix(tint, Colors.White, .14), alpha), 1)
        ]
    };

    private static Color Global(string key) => ((SolidColorBrush)Application.Current.FindResource(key)).Color;

    private static Color Alpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);
}
