using System.Windows;
using System.Windows.Controls;
using NexShell.Core;

namespace NexShell.Desktop;

public sealed class GlassToolTipFrame : Border
{
    private static readonly List<(ToolTip Tip, Window Owner)> Open = [];
    private OverlayChrome? _chrome;

    /// <summary>A hint must not float where the surface below it has just closed.</summary>
    internal static void Close(Window owner)
    {
        foreach (var (tip, _) in Open.Where(entry => ReferenceEquals(entry.Owner, owner)).ToArray()) tip.IsOpen = false;
    }

    public GlassToolTipFrame()
    {
        Loaded += (_, _) =>
        {
            if (TemplatedParent is not ToolTip { PlacementTarget: FrameworkElement anchor } tip ||
                Window.GetWindow(anchor) is not OverlayWindow owner) return;
            Open.Add((tip, owner));
            _chrome = new OverlayChrome();
            _chrome.TrackBackdrop(this, owner);
            _chrome.Apply(this, new SurfaceStyle
                { Material = SurfaceMaterial.Glass, Opacity = 100, Radius = 7, BorderWidth = 1 }, GlassDensity.Hint);
            _chrome.PresentBackdrop();
        };
        Unloaded += (_, _) =>
        {
            Open.RemoveAll(entry => ReferenceEquals(entry.Tip, TemplatedParent));
            _chrome?.Dispose();
            _chrome = null;
        };
    }
}
