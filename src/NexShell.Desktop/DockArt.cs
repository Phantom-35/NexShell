using System.Windows;
using System.Windows.Media;
using NexShell.Core;

namespace NexShell.Desktop;

/// <summary>Own drawings for the two Dock tiles that are not programs. Vectors stay sharp while they grow.</summary>
internal sealed class DockArt(bool trash) : FrameworkElement
{
    private bool _full;
    public bool Full { get => _full; set { if (_full != value) { _full = value; InvalidateVisual(); } } }

    protected override void OnRender(DrawingContext context)
    {
        double size = Math.Min(RenderSize.Width, RenderSize.Height);
        if (size < 8) return;
        context.PushTransform(new ScaleTransform(size / 40, size / 40));
        if (trash) Bin(context); else Start(context);
        context.Pop();
    }

    private static void Start(DrawingContext context)
    {
        var tile = new Rect(2, 2, 36, 36);
        context.DrawRoundedRectangle(Fade("#FF4A4D55", "#FF25272C"), null, tile, 8.6, 8.6);
        context.DrawRoundedRectangle(null, new Pen(Fade("#70FFFFFF", "#14FFFFFF"), .8), new Rect(2.4, 2.4, 35.2, 35.2), 8.2, 8.2);
        Brush[] inks = [Solid("#FFF4F5F7"), Solid("#FFF4F5F7"), Solid("#FFF4F5F7"), Solid("#FF7DB4FF")];
        for (int i = 0; i < 4; i++)
            context.DrawRoundedRectangle(inks[i], null, new Rect(10.6 + i % 2 * 10.4, 10.6 + i / 2 * 10.4, 8.4, 8.4), 2.5, 2.5);
    }

    // A translucent bin. Paper looks out of it when something is inside.
    private void Bin(DrawingContext context)
    {
        if (_full)
        {
            Sheet(context, "M11.5,9 L17.5,3.2 L23.4,8.2 L21,15 L12,15 Z", "#FFFFFFFF", "#FFD9DDE4");
            Sheet(context, "M18.5,9 L25.6,4.2 L30,10 L27,15 L19,15 Z", "#FFF1F3F6", "#FFC9CED7");
        }
        var body = Geometry.Parse("M7.6,10.5 L10.6,34.6 C10.9,36.9 12.2,38 14.4,38 L25.6,38 C27.8,38 29.1,36.9 29.4,34.6 L32.4,10.5 Z");
        context.DrawGeometry(Fade("#D9F3F5F8", "#D9B4BAC5"), new Pen(Solid("#FF8C939F"), .7), body);
        var rib = new Pen(Solid("#668A919D"), 1.1) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        foreach (double x in new[] { -6.6, -2.2, 2.2, 6.6 })
            context.DrawLine(rib, new(20 + x * 1.22, 15.4), new(20 + x * .98, 34));
        context.DrawEllipse(Fade("#FF9AA1AD", "#FFE9ECF0"), new Pen(Solid("#FF858C98"), .7), new(20, 10.4), 13, 2.9);
        if (_full) Sheet(context, "M12,10.6 L14.5,6.4 L24,7.4 L28,10.8 C24,12.6 16,12.6 12,10.6 Z", "#FFFFFFFF", "#FFE2E5EA");
        else context.DrawEllipse(Solid("#80686F7B"), null, new(20, 10.7), 10.8, 1.8);
    }

    private static void Sheet(DrawingContext context, string shape, string top, string bottom) =>
        context.DrawGeometry(Fade(top, bottom), new Pen(Solid("#FFB3B9C4"), .5), Geometry.Parse(shape));

    private static Brush Solid(string value) => Theme.Brush((Color)ColorConverter.ConvertFromString(value));
    private static Brush Fade(string top, string bottom)
    {
        var brush = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(top), (Color)ColorConverter.ConvertFromString(bottom), 90);
        brush.Freeze();
        return brush;
    }
}
