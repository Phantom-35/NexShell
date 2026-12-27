using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using NexShell.Windows;

namespace NexShell.Desktop;

// The window rests on the documented DWM system backdrop. The native frame reaches under the client area,
// so title bar and sidebar are one sheet of real material while caption buttons, snapping and resizing stay
// with Windows. Contrast themes and disabled transparency effects use an opaque tone instead.
public partial class SettingsWindow
{
    private const int CaptionColor = 35, SystemBackdrop = 38;
    private const int NoBackdrop = 1, Acrylic = 3;
    private const int DefaultColor = -1;

    private static readonly global::Windows.UI.ViewManagement.UISettings WindowEffects = new();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        FitDisplay();
        ApplyMaterial();
    }

    // Transparency effects may have been switched in the Windows settings meanwhile.
    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        ApplyMaterial();
    }

    // Tests turn the material off to look at the opaque fallback without changing Windows settings.
    internal bool AllowMaterial { get; set; } = true;

    private void ApplyMaterial()
    {
        nint handle = new WindowInteropHelper(this).Handle;
        if (handle == 0 || HwndSource.FromHwnd(handle)?.CompositionTarget is not { } target) return;
        NativeWindows.SetCaptionTheme(handle, _darkCaption);
        bool glass = AllowMaterial && !SystemParameters.HighContrast && WindowEffects.AdvancedEffectsEnabled &&
            Extend(handle, -1) && Set(handle, SystemBackdrop, Acrylic);
        if (glass)
        {
            Set(handle, CaptionColor, DefaultColor);
            target.BackgroundColor = Colors.Transparent;
            Background = Brushes.Transparent;
            // A veil keeps labels readable over any wallpaper. It fades in below the title bar, which Windows paints.
            var tone = ((SolidColorBrush)FindResource("SettingsRail")).Color;
            var veil = new LinearGradientBrush(Color.FromArgb(0, tone.R, tone.G, tone.B), Color.FromArgb(150, tone.R, tone.G, tone.B), 90)
            {
                MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 0), EndPoint = new Point(0, 90)
            };
            veil.Freeze();
            SettingsRoot.Background = veil;
            return;
        }
        SettingsRoot.Background = null;
        Extend(handle, 0);
        Set(handle, SystemBackdrop, NoBackdrop);
        SetResourceReference(BackgroundProperty, "SettingsRail");
        var rail = ((SolidColorBrush)FindResource("SettingsRail")).Color;
        target.BackgroundColor = rail;
        Set(handle, CaptionColor, SystemParameters.HighContrast ? DefaultColor : rail.R | rail.G << 8 | rail.B << 16);
    }

    private static bool Extend(nint window, int margin)
    {
        var margins = new FrameMargins(margin, margin, margin, margin);
        return DwmExtendFrameIntoClientArea(window, ref margins) >= 0;
    }

    private static bool Set(nint window, int attribute, int value) =>
        DwmSetWindowAttribute(window, attribute, ref value, sizeof(int)) >= 0;

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct FrameMargins(int Left, int Right, int Top, int Bottom);

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmExtendFrameIntoClientArea(nint window, ref FrameMargins margins);
}
