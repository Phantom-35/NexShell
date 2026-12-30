using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Animation;
using NexShell.Core;

namespace NexShell.Desktop;

internal sealed class OverlayChrome : IDisposable
{
    private (SurfaceStyle Style, bool HighContrast, Color Base, Color Accent, Color Border, GlassDensity? Density, bool Blur, bool Pieces, bool Clear)? _previous;

    private LinearGradientBrush? _reflection;
    private LiveBackdrop? _backdrop;
    private bool _blur;
    private bool _clear;
    public double TransitionMs { get; set; }

    /// <summary>Own material recipe of one surface. Without it the shared glass applies unchanged. Set before tracking.</summary>
    public GlassBody? Body { get; init; }

    /// <summary>The surface changes its width while the pointer moves. Set before tracking.</summary>
    public bool Moves { get; init; }

    /// <summary>Glass shapes inside the surface. The surface itself then stays invisible and hands its material
    /// to them through the resources PieceFill, PieceEdge and PieceSolid, a closed body for shapes in motion.</summary>
    public Func<IEnumerable<Border>>? Pieces { get; set; }

    public void TrackBackdrop(Border surface, Window owner, Action<LiquidLens.Scene>? prepare = null) =>
        _backdrop = new LiveBackdrop(surface, owner, active =>
        {
            _blur = active;
            _clear = active && _backdrop?.IsClear == true;
            if (_previous is { Density: { } density } current && owner is not OverlayWindow { IsClosing: true })
                Apply(surface, current.Style, density);
        }, Body, Moves) { PrepareOpening = prepare };

    /// <inheritdoc cref="LiveBackdrop.Below"/>
    public LiquidLens.Scene? Below(PixelRect room) => _backdrop?.Below(room);

    public void PrepareBackdrop() => _backdrop?.Prepare();
    public void HideForMove() => _backdrop?.HideLayer();

    public void PresentBackdrop(bool refresh = false) => _backdrop?.Present(refresh);

    /// <summary>Keeps the glass invisible while a new panel is put together. <see cref="Fade"/> brings it up.</summary>
    public void Hold(UIElement surface, UIElement? shade = null, bool all = false)
    {
        _backdrop?.Fade(0, 0, 0);
        // Not quite zero: WPF would skip the letters and draw them only when the movement already runs.
        if (all) Veil(.01, surface, shade);
    }

    private static void Veil(double opacity, params UIElement?[] parts)
    {
        foreach (var part in parts)
        {
            if (part is null) continue;
            part.BeginAnimation(UIElement.OpacityProperty, null);
            part.Opacity = opacity;
        }
    }

    /// <summary>Shows or hides the surface with its glass and shadow. The way out is quicker than the way in.</summary>
    public void Fade(FrameworkElement surface, bool show, double milliseconds, Action? done = null, UIElement? shade = null, int pictures = 2)
    {
        int turn = ++_fade;
        // A prepared wallpaper needs no incoming capture frame. Start the text a
        // frame earlier and let the high-contrast wallpaper catch up with it.
        bool wallpaperMenu = show && shade is not null && pictures == 4 && _clear && !LiveScene.Enabled;
        if (wallpaperMenu) pictures--;
        if (show)
        {
            // The first picture of a large panel takes longer than its glass. Both start together once it is drawn.
            Hold(surface, shade, all: milliseconds > 0);
            if (milliseconds <= 0) Veil(1, surface, shade);
            int frames = 0;
            CompositionTarget.Rendering += Wait;
            void Wait(object? sender, EventArgs e)
            {
                // Without a fade letters on bare wallpaper would show for a moment. Glass that is a little early does not.
                if (turn == _fade && ++frames < (milliseconds > 0 ? pictures : 1)) return;
                CompositionTarget.Rendering -= Wait;
                if (turn == _fade) Run(milliseconds);
            }
            return;
        }
        Run(milliseconds);

        void Run(double milliseconds)
        {
            // The first WPF frame of a short menu arrives sooner than the full launcher.
            double lead = show && milliseconds > 0 ? Math.Min(35, milliseconds * (wallpaperMenu ? .45 : .3)) : 0;
            _backdrop?.Fade(show ? 0 : 1, show ? 1 : 0, milliseconds, lead);
            Veil(1, surface, shade);
            if (milliseconds <= 0)
            {
                done?.Invoke();
                return;
            }
            var fade = Motion.Curve(show ? 0 : 1, show ? 1 : 0, milliseconds);
            if (!show) fade.FillBehavior = FillBehavior.HoldEnd;
            shade?.BeginAnimation(UIElement.OpacityProperty, fade);
            if (done is not null) fade.Completed += (_, _) => done();
            surface.BeginAnimation(UIElement.OpacityProperty, fade);
        }
    }
    private int _fade;

    // The glass is already visible. Cancel a pending fade and present the new rows in the same layout pass.
    public void SwitchMenu(UIElement surface, UIElement shade)
    {
        ++_fade;
        _backdrop?.Fade(1, 1, 0);
        Veil(1, surface, shade);
    }

    public void Light(Border surface, Point pointer)
    {
        if (_reflection is not { } reflection || surface.ActualWidth <= 0 || surface.ActualHeight <= 0)
            return;
        // The highlight leans toward the pointer and always lights two opposite edges.
        double x = Math.Clamp(pointer.X / surface.ActualWidth, 0, 1);
        Aim(reflection, Body is null ? .25 * x : .35 + .3 * x);
    }

    public void ResetLight()
    {
        if (_reflection is { } reflection)
            Aim(reflection, Body is null ? 0 : .46);
    }

    private static void Aim(LinearGradientBrush reflection, double x)
    {
        reflection.StartPoint = new Point(x, 0);
        reflection.EndPoint = new Point(1 - x, 1);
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
        var state = (style, highContrast, global, accent, defaultBorder, glass, Blur: _blur && glass.HasValue, Pieces: Pieces is not null, Clear: _clear && glass.HasValue);
        var previousGlass = glass.HasValue && _previous?.Density is not null ? surface.Background as LinearGradientBrush : null;
        bool update = _previous != state;
        _previous = state;
        bool lightGlass = Theme.Readable(!highContrast && style.Background is { } own ? Theme.Parse(own) : global) == Colors.Black;
        if (_backdrop is not null) _backdrop.Density = density;
        _backdrop?.Request(glass.HasValue, style.Radius, lightGlass, Pieces);
        if (!update || _previous != state)
            return;
        bool renderGlass = glass.HasValue;
        _reflection = null;
        var baseColor = !highContrast && style.Background is { } background ? Theme.Parse(background) : global;

        if (renderGlass)
        {
            Color neutral = lightGlass ? Color.FromRgb(250, 251, 253) : Color.FromRgb(24, 26, 31);
            if (Body is { } body) neutral = lightGlass ? body.Light : body.Dark;
            baseColor = style.Background is null ? neutral : Theme.Mix(neutral, baseColor, .18);
        }
        byte alpha = highContrast ? (byte)255 : glass is { } variant
            ? (byte)Math.Round((state.Clear ? LensModel.Tint(style.Opacity, lightGlass, Body is not null) : state.Blur
                ? Body?.Tint(style.Opacity, lightGlass) ?? AdaptiveGlass.BackdropTint(variant, style.Opacity, lightGlass)
                : AdaptiveGlass.Opacity(variant, style.Opacity, lightGlass)) * 255)
            : (byte)Math.Round(style.Opacity * 2.55);
        surface.CornerRadius = new CornerRadius(Body is null ? style.Radius : GlassBody.Fit(surface, style.Radius));
        surface.BorderThickness = new Thickness(highContrast ? Math.Max(1, style.BorderWidth) : style.BorderWidth);
        surface.BorderBrush = Theme.Brush(!highContrast && style.Border is { } border ? Theme.Parse(border) : defaultBorder);
        if (renderGlass && style.Border is null)
        {
            // Light catches two opposite corners and fades along the sides. An even line would look like a drawn frame.
            byte strong = lightGlass ? (byte)255 : (byte)185;
            byte quiet = lightGlass ? (byte)80 : (byte)34;
            _reflection = new LinearGradientBrush
            {
                GradientStops =
                [
                    new(Color.FromArgb(strong, 255, 255, 255), 0),
                    new(Color.FromArgb((byte)((strong + quiet) / 2), 255, 255, 255), .2),
                    new(Color.FromArgb(quiet, 255, 255, 255), .5),
                    new(Color.FromArgb((byte)((strong + quiet) / 3), 255, 255, 255), .82),
                    new(Color.FromArgb((byte)(strong * .75), 255, 255, 255), 1)
                ]
            };
            if (Body is not null) _reflection = Body.Edge(lightGlass);
            ResetLight();
            surface.BorderBrush = _reflection;
        }
        if (renderGlass)
        {
            var brush = Body?.Fill(baseColor, alpha, lightGlass) ?? GlassBrush(baseColor, alpha);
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

        surface.Resources.Remove("PieceFill");
        surface.Resources.Remove("PieceEdge");
        surface.Resources.Remove("PieceSolid");
        if (Pieces is not null)
        {
            surface.Resources["PieceFill"] = surface.Background;
            surface.Resources["PieceEdge"] = surface.BorderBrush;
            surface.Resources["PieceSolid"] = renderGlass
                ? GlassBrush(lightGlass ? Color.FromRgb(232, 235, 239) : Color.FromRgb(52, 55, 61), 255) : surface.Background;
            surface.Background = null;
            surface.BorderBrush = Brushes.Transparent;
        }

        // Local colors follow the card's contrast when it differs from the application palette.
        string[] localKeys = ["Text", "Muted", "DisabledText", "Accent", "AccentFill", "Raised", "Hover", "Outline", "Warning", "ListHover", "ListSelected", "ControlTile"];
        if (highContrast || !renderGlass && style.Background is null && style.Opacity == 100)
        {
            foreach (var key in localKeys)
                surface.Resources.Remove(key);
            return;
        }

        Color foreground = Theme.Readable(baseColor);
        double brightest = Body?.Worst(lightGlass) ?? AdaptiveGlass.WorstBackdrop(lightGlass);
        byte shade = (byte)Math.Round(brightest * 255);
        Color worst = Theme.Mix(baseColor, state.Blur ? Color.FromRgb(shade, shade, shade) : foreground, 1 - alpha / 255d);
        Color raised = Theme.Mix(baseColor, foreground, .11);
        Apply("Text", foreground);
        Apply("Muted", Theme.WithContrast(Theme.Mix(foreground, baseColor, .18), worst, 4.5, foreground));
        Apply("DisabledText", Theme.WithContrast(Theme.Mix(foreground, baseColor, .34), worst, 3, foreground));
        Apply("Accent", Theme.WithContrast(accent, worst, 4.5, foreground));
        Apply("AccentFill", renderGlass ? Alpha(accent, 57) : Theme.Mix(baseColor, foreground, .12));
        // Light glass gains depth from brighter layers; black veils would turn it gray.
        Color Layer(byte onDark, byte onLight) => lightGlass ? Alpha(Colors.White, onLight) : Alpha(Colors.White, onDark);
        Apply("Raised", renderGlass ? Layer(30, 140) : raised);
        Apply("Hover", renderGlass ? Layer(52, 190) : Theme.Mix(raised, foreground, .10));
        Apply("Outline", renderGlass ? Alpha(foreground, lightGlass ? (byte)34 : (byte)46) : Theme.Mix(baseColor, foreground, .27));
        Apply("ListHover", renderGlass ? Layer(26, 105) : Theme.Mix(baseColor, foreground, .075));
        Apply("ListSelected", renderGlass ? Layer(42, 170) : Theme.Mix(baseColor, foreground, .14));
        Apply("ControlTile", renderGlass ? Layer(22, 92) : raised);
        Apply("Warning", Theme.WithContrast(Theme.Parse("#FFD190"), worst, 4.5, foreground));

        void Apply(string key, Color color) => surface.Resources[key] = Theme.Brush(color);
    }

    // A soft sheen from above. The rim light comes from the border and the lens below.
    internal static LinearGradientBrush GlassBrush(Color tint, byte alpha) => new()
    {
        StartPoint = new Point(0, 0),
        EndPoint = new Point(0, 1),
        GradientStops =
        [
            new(Alpha(Theme.Mix(tint, Colors.White, .16), alpha), 0),
            new(Alpha(Theme.Mix(tint, Colors.White, .05), alpha), .22),
            new(Alpha(tint, alpha), .6),
            new(Alpha(Theme.Mix(tint, Colors.White, .04), alpha), 1)
        ]
    };

    private static Color Global(string key) => ((SolidColorBrush)Application.Current.FindResource(key)).Color;

    private static Color Alpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);
}
