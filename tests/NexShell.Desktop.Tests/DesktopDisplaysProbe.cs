using System.Windows;
using System.Windows.Interop;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    public static int RunDisplays(Application app) => Run(app, CheckDisplays);

    /// <summary>
    /// Windows moves windows on its own when a display sleeps, comes back or changes its size. A Dock on a display with
    /// another height then hung in the air by exactly this difference.
    /// </summary>
    private static async Task CheckDisplays()
    {
        foreach (var display in NativeWindows.GetDisplays())
        {
            var bar = new OverlayWindow
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, ShowActivated = false, ShowInTaskbar = false,
                ResizeMode = ResizeMode.NoResize, Background = System.Windows.Media.Brushes.SteelBlue
            };
            bar.Present(display, 320, 60, OverlayEdge.Bottom, 6);
            await Task.Delay(120);
            nint handle = new WindowInteropHelper(bar).Handle;
            GetWindowRect(handle, out var home);
            if (home.Bottom != display.WorkArea.Y + display.WorkArea.Height - (int)Math.Round(6 * bar.ScreenScale))
                throw new InvalidOperationException("The bar must stand at the lower edge.");
            foreach (var (x, y, width, height) in new[] { (0, -120, 0, 0), (-300, 0, 0, 0), (0, 0, -80, -20) })
            {
                SetWindowPos(handle, 0, home.Left + x, home.Top + y, home.Right - home.Left + width, home.Bottom - home.Top + height, 0x0014);
                await Until(() => GetWindowRect(handle, out var now) && now.Equals(home), "A moved bar must return to its place.");
            }
            bar.Close();
        }
        Console.WriteLine($"Displays: OK, {NativeWindows.GetDisplays().Count}");
    }
}
