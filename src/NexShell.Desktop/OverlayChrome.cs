using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Animation;
using NexShell.Core;

namespace NexShell.Desktop;

internal sealed class OverlayChrome : IDisposable
{
    private (SurfaceStyle Style, bool HighContrast, Color Base, Color Accent, Color Border, IslandGlassDensity? Island)? _previous;

    private readonly record struct TextureKey(PixelRect Screen, PixelRect Area, int Dpi, int Revision);
    private readonly Dictionary<TextureKey, ImageBrush> _textures = [];
    private TextureKey? _sample;
    private int _textureRevision = -1;
    private CancellationTokenSource? _sampling;
    private RadialGradientBrush? _reflection;
    private bool _renderGlass;
    public double TransitionMs { get; set; }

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

    public void PlaceGlass(Border surface, PixelRect screen, PixelRect area, int effectiveDpi)
    {
        if (!_renderGlass || _previous is not { Island: null } current)
            return;
        var key = new TextureKey(screen, area, effectiveDpi, GlassTexture.Revision);
        if (_sample == key) return;
        if (_textureRevision != key.Revision)
        {
            _textureRevision = key.Revision;
            _textures.Clear();
        }
        _sample = key;
        _sampling?.Cancel();
        if (_textures.TryGetValue(key, out var cached))
        {
            PresentTexture(surface, cached);
            return;
        }
        var request = new CancellationTokenSource();
        _sampling = request;
        Color tint = current.Style.Background is { } color ? Theme.Parse(color) : current.Base;
        _ = ApplyTexture(surface, key, (int)Math.Round(current.Style.Radius * effectiveDpi / 96d), current.Style, tint, request);
    }

    private async Task ApplyTexture(Border surface, TextureKey key, int radius, SurfaceStyle style,
        Color tint, CancellationTokenSource request)
    {
        try
        {
            var bitmap = await GlassTexture.Build(tint, key.Screen, key.Area, radius, style.Opacity, request.Token);
            if (request.IsCancellationRequested || _sample != key) return;
            var brush = new ImageBrush(bitmap) { Stretch = Stretch.Fill };
            brush.Freeze();
            if (_textures.Count == 3) _textures.Remove(_textures.Keys.First());
            _textures[key] = brush;
            PresentTexture(surface, brush);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            if (_sample == key) _sample = null;
        }
        finally
        {
            if (_sampling == request) _sampling = null;
            request.Dispose();
        }
    }

    private ImageBrush? _shown;

    private void PresentTexture(Border surface, ImageBrush brush)
    {
        var old = _shown;
        _shown = brush;
        if (TransitionMs <= 0 || old is null || old == brush)
        {
            surface.Background = brush;
            return;
        }

        var bounds = new RectangleGeometry(new Rect(0, 0, 1, 1));
        var incoming = new DrawingGroup();
        incoming.Children.Add(new GeometryDrawing(brush, null, bounds));
        var outgoing = new DrawingGroup();
        outgoing.Children.Add(new GeometryDrawing(old, null, bounds));
        var stack = new DrawingGroup();
        stack.Children.Add(outgoing);
        stack.Children.Add(incoming);
        var blend = new DrawingBrush(stack);
        surface.Background = blend;
        var fade = Motion.Curve(0, 1, TransitionMs);
        fade.Completed += (_, _) => { if (ReferenceEquals(surface.Background, blend)) surface.Background = brush; };
        incoming.BeginAnimation(DrawingGroup.OpacityProperty, fade, HandoffBehavior.SnapshotAndReplace);
    }

    public void Dispose()
    {
        _sampling?.Cancel();
        _sample = null;
        _textures.Clear();
        _shown = null;
    }

    public static int Margin(SurfaceStyle style) => SystemParameters.HighContrast ? 0 : style.Shadow;

    public void Apply(Border surface, SurfaceStyle style, IslandGlassDensity? island = null)
    {
        Color global = Global("Overlay");
        Color accent = Global("Accent");
        Color defaultBorder = Global("Outline");
        bool highContrast = SystemParameters.HighContrast;
        if (highContrast || style.Material != SurfaceMaterial.Glass) island = null;
        var state = (style, highContrast, global, accent, defaultBorder, island);
        if (_previous == state)
            return;
        var previousGlass = island.HasValue && _previous?.Island is not null ? surface.Background as LinearGradientBrush : null;
        _previous = state;
        Dispose();
        _renderGlass = !highContrast && style.Material == SurfaceMaterial.Glass;
        _reflection = null;
        var baseColor = !highContrast && style.Background is { } background ? Theme.Parse(background) : global;
        bool islandGlass = _renderGlass && island.HasValue;
        bool lightGlass = Theme.Readable(baseColor) == Colors.Black;
        if (islandGlass)
        {
            Color neutral = lightGlass ? Color.FromRgb(248, 250, 254) : Color.FromRgb(8, 11, 17);
            baseColor = style.Background is null ? neutral : Theme.Mix(neutral, baseColor, .27);
        }
        byte alpha = highContrast ? (byte)255 : _renderGlass
            ? (byte)Math.Round((islandGlass
                ? IslandGlass.Opacity(island!.Value, style.Opacity, lightGlass)
                : GlassOptics.SurfaceAlpha(style.Opacity, 0, 48)) * 255)
            : (byte)Math.Round(style.Opacity * 2.55);
        surface.CornerRadius = new CornerRadius(style.Radius);
        surface.BorderThickness = new Thickness(highContrast ? Math.Max(1, style.BorderWidth) : style.BorderWidth);
        surface.BorderBrush = Theme.Brush(!highContrast && style.Border is { } border ? Theme.Parse(border) : defaultBorder);
        if (_renderGlass && style.Border is null)
        {
            _reflection = new RadialGradientBrush(Color.FromArgb(islandGlass ? (byte)214 : (byte)226, 244, 249, 255),
                islandGlass ? Color.FromArgb(65, 224, 232, 247) : Color.FromArgb(54, 153, 182, 223))
            {
                RadiusX = .74, RadiusY = .85
            };
            ResetLight();
            surface.BorderBrush = _reflection;
        }
        if (islandGlass)
        {
            // These are optical layers on the actual translucent border. Using the
            // wallpaper as a second backdrop would ghost across overlapping windows.
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(.12, 1)
            };
            brush.GradientStops.Add(new GradientStop(Alpha(Theme.Mix(baseColor, Colors.White, .23), (byte)Math.Min(235, alpha + 38)), 0));
            brush.GradientStops.Add(new GradientStop(Alpha(Theme.Mix(baseColor, Colors.White, .045), alpha), .16));
            brush.GradientStops.Add(new GradientStop(Alpha(baseColor, alpha), .53));
            brush.GradientStops.Add(new GradientStop(Alpha(Theme.Mix(baseColor, Colors.Black, .06), (byte)Math.Min(238, alpha + 21)), .93));
            brush.GradientStops.Add(new GradientStop(Alpha(Theme.Mix(baseColor, Colors.White, .18), (byte)Math.Min(240, alpha + 26)), 1));
            if (TransitionMs > 0 && previousGlass?.GradientStops.Count == brush.GradientStops.Count)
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
        string[] localKeys = ["Text", "Muted", "Accent", "AccentFill", "Raised", "Hover", "Outline", "Warning", "ListHover", "ListSelected"];
        if (highContrast || !islandGlass && style.Background is null && style.Opacity == 100)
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
        Apply("ListHover", Theme.Mix(baseColor, foreground, .075));
        Apply("ListSelected", Theme.Mix(baseColor, foreground, .14));
        Apply("Warning", Theme.WithContrast(Theme.Parse("#FFD190"), worst, 4.5));

        void Apply(string key, Color color) => surface.Resources[key] = Theme.Brush(color);
    }

    private static Color Global(string key) => ((SolidColorBrush)Application.Current.FindResource(key)).Color;

    private static Color Alpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);
}
