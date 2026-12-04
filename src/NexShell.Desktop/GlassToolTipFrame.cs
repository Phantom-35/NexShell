using System.Windows;
using System.Windows.Controls;
using NexShell.Core;

namespace NexShell.Desktop;

public sealed class GlassToolTipFrame : Border
{
    private OverlayChrome? _chrome;

    public GlassToolTipFrame()
    {
        Loaded += (_, _) =>
        {
            if (TemplatedParent is not ToolTip { PlacementTarget: FrameworkElement anchor } ||
                Window.GetWindow(anchor) is not OverlayWindow owner) return;
            _chrome = new OverlayChrome();
            _chrome.TrackBackdrop(this, owner);
            _chrome.Apply(this, new SurfaceStyle
                { Material = SurfaceMaterial.Glass, Opacity = 100, Radius = 7, BorderWidth = 1 }, GlassDensity.Hint);
            _chrome.PresentBackdrop();
        };
        Unloaded += (_, _) =>
        {
            _chrome?.Dispose();
            _chrome = null;
        };
    }
}
