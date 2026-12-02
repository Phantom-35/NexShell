using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using NexShell.Core;

namespace NexShell.Desktop;

internal sealed class OverlayChrome : IDisposable
{
    private (SurfaceStyle Style, bool HighContrast, Color Base, Color Accent, Color Border)? _previous;

    private (PixelRect Screen, PixelRect Area, int Dpi, int Revision)? _sample;
    private CancellationTokenSource? _sampling;
    private RadialGradientBrush? _reflection;
    private bool _renderGlass;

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

    public void PlaceGlass(Border surface, PixelRect screen, PixelRect area, int dpi)
    {
        if (!_renderGlass || _previous is not { } current)
            return;
        var key = (screen, area, dpi, GlassTexture.Revision);
        if (_sample == key)
            return;
        _sample = key;
        _sampling?.Cancel();
        var request = new CancellationTokenSource();
        _sampling = request;
        Color tint = current.Style.Background is { } color ? Theme.Parse(color) : current.Base;
        _ = ApplyTexture(surface, screen, area, (int)Math.Round(current.Style.Radius * dpi / 96d), current.Style, tint, request);
    }

    private async Task ApplyTexture(Border surface, PixelRect screen, PixelRect area, int radius, SurfaceStyle style,
        Color tint, CancellationTokenSource request)
    {
        try
        {
            var bitmap = await GlassTexture.Build(tint, screen, area, radius, style.Opacity, request.Token);
            if (!request.IsCancellationRequested)
                surface.Background = new ImageBrush(bitmap) { Stretch = Stretch.Fill };
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        finally
        {
            if (_sampling == request) _sampling = null;
            request.Dispose();
        }
    }

    public void Dispose()
    {
        _sampling?.Cancel();
        _sample = null;
    }

    public static int Margin(SurfaceStyle style) => SystemParameters.HighContrast ? 0 : style.Shadow;

    public void Apply(Border surface, SurfaceStyle style)
    {
        Color global = Global("Overlay");
        Color accent = Global("Accent");
        Color defaultBorder = Global("Outline");
        bool highContrast = SystemParameters.HighContrast;
        var state = (style, highContrast, global, accent, defaultBorder);
        if (_previous == state)
            return;
        _previous = state;
        Dispose();
        _renderGlass = !highContrast && style.Material == SurfaceMaterial.Glass;
        _reflection = null;
        var baseColor = !highContrast && style.Background is { } background ? Theme.Parse(background) : global;
        byte alpha = highContrast ? (byte)255 : (byte)Math.Round(style.Opacity * 2.55);
        surface.CornerRadius = new CornerRadius(style.Radius);
        surface.BorderThickness = new Thickness(highContrast ? Math.Max(1, style.BorderWidth) : style.BorderWidth);
        surface.BorderBrush = Theme.Brush(!highContrast && style.Border is { } border ? Theme.Parse(border) : defaultBorder);
        if (_renderGlass && style.Border is null)
        {
            _reflection = new RadialGradientBrush(Color.FromArgb(190, 245, 249, 255), Color.FromArgb(36, 180, 193, 214))
            {
                RadiusX = .74, RadiusY = .85
            };
            ResetLight();
            surface.BorderBrush = _reflection;
        }
        if (!highContrast && style.Material == SurfaceMaterial.Tinted)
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
        string[] localKeys = ["Text", "Muted", "Accent", "AccentFill", "Raised", "Hover", "Outline", "Warning"];
        if (highContrast || style.Background is null && style.Opacity == 100)
        {
            foreach (var key in localKeys)
                surface.Resources.Remove(key);
            return;
        }

        Color foreground = Theme.Readable(baseColor);
        Color worst = Theme.Mix(baseColor, foreground, 1 - alpha / 255d);
        Color raised = Theme.Mix(baseColor, foreground, .11);
        Apply("Text", foreground);
        Apply("Muted", Theme.WithContrast(Theme.Mix(foreground, baseColor, .18), worst, 4.5));
        Apply("Accent", Theme.WithContrast(accent, worst, 4.5));
        Apply("AccentFill", Theme.Mix(baseColor, foreground, .12));
        Apply("Raised", raised);
        Apply("Hover", Theme.Mix(raised, foreground, .10));
        Apply("Outline", Theme.Mix(baseColor, foreground, .27));
        Apply("Warning", Theme.WithContrast(Theme.Parse("#FFD190"), worst, 4.5));

        void Apply(string key, Color color) => surface.Resources[key] = Theme.Brush(color);
    }

    private static Color Global(string key) => ((SolidColorBrush)Application.Current.FindResource(key)).Color;

    private static Color Alpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);
}
