using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NexShell.Desktop;

/// <summary>
/// Text drawn from its own outlines. WPF sharpens glyphs and smooths them sideways only, which leaves steps on every curve.
/// Outlines are smoothed evenly in both directions. Layout, trimming and accessibility stay those of the TextBlock.
/// </summary>
public class SoftText : TextBlock
{
    /// <summary>Replaces DisplayMemberPath, which would build plain text of its own.</summary>
    public static readonly DependencyProperty MemberProperty = DependencyProperty.RegisterAttached("Member", typeof(string), typeof(SoftText),
        new PropertyMetadata(null, (list, change) =>
        {
            if (list is not ItemsControl items || change.NewValue is not string path) return;
            var text = new FrameworkElementFactory(typeof(SoftText));
            text.SetBinding(TextProperty, new System.Windows.Data.Binding(path));
            var template = new DataTemplate { VisualTree = text };
            template.Seal();
            items.ItemTemplate = template;
            TextSearch.SetTextPath(items, path);
        }));

    public static string? GetMember(DependencyObject list) => (string?)list.GetValue(MemberProperty);
    public static void SetMember(DependencyObject list, string? value) => list.SetValue(MemberProperty, value);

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
        // The dots of a trimmed line ignore the effect and stay visible. Drawing them again would double them.
        else if (drawing is GlyphRunDrawing { GlyphRun: { } run, ForegroundBrush: SolidColorBrush { Color.A: 0 } })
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
