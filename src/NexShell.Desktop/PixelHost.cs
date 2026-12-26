using System.Windows;
using NexShell.Core;
using System.Windows.Controls;
using System.Windows.Media;

namespace NexShell.Desktop;

/// <summary>
/// Shows its child at an exact scale on whole device pixels. A Viewbox derives the factor from the rounded
/// window size, so at 105 % every line and letter ended up between two pixels.
/// </summary>
public sealed class PixelHost : Decorator
{
    public static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(nameof(Scale), typeof(double),
        typeof(PixelHost), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double Scale { get => (double)GetValue(ScaleProperty); set => SetValue(ScaleProperty, value); }
    public bool Bottom { get; set; }

    /// <summary>Where the child stands in a wider window.</summary>
    public OverlayAlignment Side { get; set; } = OverlayAlignment.Center;

    protected override Size MeasureOverride(Size constraint)
    {
        Child?.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return new Size();
    }

    protected override Size ArrangeOverride(Size final)
    {
        if (Child is not FrameworkElement child) return final;
        var size = child.DesiredSize;
        double pixel = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice.M11 ?? 1;
        double fit = Scale;
        // One pixel of difference is rounding. Anything beyond means that the content does not fit.
        if (size.Width * fit > final.Width + 1 / pixel) fit = final.Width / size.Width;
        double free = final.Width - size.Width * fit;
        double x = Math.Round((Side switch { OverlayAlignment.Left => 0, OverlayAlignment.Right => free, _ => free / 2 }) * pixel) / pixel;
        double y = Bottom ? Math.Round((final.Height - size.Height * fit) * pixel) / pixel : 0;
        child.Arrange(new Rect(size));
        child.RenderTransform = new MatrixTransform(fit, 0, 0, fit, x, y);
        return final;
    }
}
