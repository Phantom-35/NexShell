using System.Windows;
using System.Windows.Media;

namespace NexShell.Desktop;

/// <summary>A folder of Start: the outline of every program tile, with the first programs inside in small.</summary>
internal sealed class FolderFace : FrameworkElement
{
    public const int Places = 4;
    private const double Side = 52, Inset = Side * .05;
    private static readonly Geometry Plate = AppTile.Outline(new Rect(Inset, Inset, Side - 2 * Inset, Side - 2 * Inset));

    public static readonly DependencyProperty FillProperty = Register(nameof(Fill));
    public static readonly DependencyProperty OpenFillProperty = Register(nameof(OpenFill));
    public static readonly DependencyProperty RimProperty = Register(nameof(Rim));
    private ImageSource?[]? _icons;
    private bool _open;

    public FolderFace()
    {
        (Width, Height, IsHitTestVisible) = (Side, Side, false);
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        SetResourceReference(FillProperty, "ControlTile");
        SetResourceReference(OpenFillProperty, "ListSelected");
        SetResourceReference(RimProperty, "Outline");
    }

    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Brush? OpenFill { get => (Brush?)GetValue(OpenFillProperty); set => SetValue(OpenFillProperty, value); }
    public Brush? Rim { get => (Brush?)GetValue(RimProperty); set => SetValue(RimProperty, value); }

    /// <summary>Null when the cell shows a program and no folder.</summary>
    public ImageSource?[]? Icons { get => _icons; set { _icons = value; InvalidateVisual(); } }
    public bool Open { get => _open; set { if (_open == value) return; _open = value; InvalidateVisual(); } }

    protected override void OnRender(DrawingContext drawing)
    {
        if (_icons is not { } icons) return;
        var rim = new Pen(Rim, 1);
        rim.Freeze();
        drawing.DrawGeometry(Fill, rim, Plate);
        if (_open) drawing.DrawGeometry(OpenFill, null, Plate);
        const double size = 19, step = 20, start = (Side - size - step) / 2;
        for (int i = 0; i < Math.Min(icons.Length, Places); i++)
            if (icons[i] is { } icon) drawing.DrawImage(icon, new Rect(start + i % 2 * step, start + i / 2 * step, size, size));
    }

    private static DependencyProperty Register(string name) => DependencyProperty.Register(name, typeof(Brush), typeof(FolderFace),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
}
