using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NexShell.Desktop;

/// <summary>
/// Text drawn from its own outlines. WPF sharpens glyphs and smooths them sideways only, which leaves steps on every curve.
/// Outlines are smoothed evenly in both directions. Layout, trimming and accessibility stay those of the TextBlock.
/// </summary>
public sealed class SoftText : TextBlock
{
    private static readonly TextEffectCollection Hidden = Hide();
    private readonly DrawingVisual? _ink = new();
    private bool _due;

    static SoftText()
    {
        foreach (var property in new[] { TextProperty, ForegroundProperty, FontFamilyProperty, FontSizeProperty, FontWeightProperty, FontStyleProperty,
            TextAlignmentProperty, TextTrimmingProperty, TextWrappingProperty, LineHeightProperty, PaddingProperty })
            property.OverrideMetadata(typeof(SoftText), new FrameworkPropertyMetadata((text, _) => ((SoftText)text).Request()));
    }

    public SoftText()
    {
        TextEffects = Hidden;
        // Unnamed text styles are written for TextBlock and would not reach a derived type on their own.
        SetResourceReference(StyleProperty, typeof(TextBlock));
        AddVisualChild(_ink);
        Request();
    }

    protected override int VisualChildrenCount => base.VisualChildrenCount + 1;
    protected override Visual GetVisualChild(int index) => index < base.VisualChildrenCount ? base.GetVisualChild(index) : _ink!;

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        Request();
    }

    // The base class seals its render method. The end of the same layout pass is the first moment its new glyphs exist.
    private void Request()
    {
        if (_ink is null || _due) return;
        _due = true;
        LayoutUpdated += Draw;
    }

    private void Draw(object? sender, EventArgs e)
    {
        if (!IsMeasureValid || !IsArrangeValid) return;
        var glyphs = VisualTreeHelper.GetDrawing(this);
        if (glyphs is null && !string.IsNullOrEmpty(Text)) return;
        LayoutUpdated -= Draw;
        _due = false;
        var outline = new GeometryGroup { FillRule = FillRule.Nonzero };
        Collect(glyphs, outline, Matrix.Identity);
        using var ink = _ink!.RenderOpen();
        if (outline.Children.Count > 0) ink.DrawGeometry(Foreground, null, outline);
    }

    private static void Collect(Drawing? drawing, GeometryGroup outline, Matrix place)
    {
        if (drawing is DrawingGroup group)
        {
            if (group.Transform is { } own) place = Matrix.Multiply(own.Value, place);
            foreach (var part in group.Children) Collect(part, outline, place);
        }
        else if (drawing is GlyphRunDrawing { GlyphRun: { } run })
        {
            var shape = run.BuildGeometry();
            if (!place.IsIdentity)
            {
                shape = shape.CloneCurrentValue();
                shape.Transform = new MatrixTransform(Matrix.Multiply(shape.Transform.Value, place));
            }
            outline.Children.Add(shape);
        }
    }

    private static TextEffectCollection Hide()
    {
        var effects = new TextEffectCollection { new TextEffect(null, Brushes.Transparent, null, 0, int.MaxValue) };
        effects.Freeze();
        return effects;
    }
}
