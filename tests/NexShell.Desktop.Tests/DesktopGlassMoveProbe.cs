using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    public static int GlassMoveFixture()
    {
        var fixture = new Window
        {
            Title = "NexShell QA - moving glass", Background = Brushes.Red, WindowStyle = WindowStyle.None,
            Topmost = true, ResizeMode = ResizeMode.NoResize, Width = 600, Height = 350
        };
        fixture.Loaded += async (_, _) => { await Task.Delay(30000); if (fixture.IsLoaded) fixture.Close(); };
        return new Application().Run(fixture);
    }

    // Move a sharp colour boundary underneath the same lens twice. The strip spans
    // both glass and uncovered content in one screen copy. No pictures are stored.
    public static int RunGlassMove(Application app) => Run(app, async () =>
    {
        var display = NativeWindows.GetDisplays().First(d => d.Primary);
        var area = display.WorkArea;
        var blue = new Window
        {
            Background = Brushes.Blue, WindowStyle = WindowStyle.None, ShowInTaskbar = false, Topmost = true,
            ResizeMode = ResizeMode.NoResize, ShowActivated = false, Width = 620, Height = 300
        };
        using var tracker = new WindowTracker();
        Process? red = null;
        var surface = new Border();
        var glass = new OverlayWindow
        {
            Content = surface, AllowsTransparency = true, Background = Brushes.Transparent, WindowStyle = WindowStyle.None,
            ShowInTaskbar = false, Topmost = true, ShowActivated = false, ResizeMode = ResizeMode.NoResize
        };
        using var chrome = new OverlayChrome();
        LiquidLens.Enabled = LiveScene.Enabled = true;
        try
        {
            blue.Show();
            red = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--glass-move-fixture")
                { UseShellExecute = false, CreateNoWindow = true }) ?? throw new InvalidOperationException("Fixture unavailable.");
            await Until(() => { red.Refresh(); return red.MainWindowHandle != 0; }, "Moving window missing.");
            var handle = red.MainWindowHandle;
            int notifications = 0;
            bool notify = false;
            tracker.GeometryChanged += window =>
            {
                if (window != handle || !notify) return;
                notifications++;
                LiquidLens.QueuePosition(window);
            };
            int x = area.X + area.Width / 2, y = area.Y + 120;
            SetWindowPos(new WindowInteropHelper(blue).Handle, 0, x - 330, y - 100, 660, 350, 0x14);
            SetWindowPos(handle, 0, x, y - 100, 600, 350, 0x10);
            chrome.TrackBackdrop(surface, glass);
            chrome.Apply(surface, new SurfaceStyle { Material = SurfaceMaterial.Glass, Radius = 22 });
            glass.Present(display, 420, 72, OverlayEdge.Top, 100);
            await Task.Delay(1300);
            var center = surface.PointToScreen(new Point(surface.ActualWidth / 2, surface.ActualHeight / 2));
            x = (int)center.X;
            y = (int)center.Y;
            foreach (bool events in new[] { false, true })
            {
                notify = events;
                var differences = new List<int>();
                var positions = new HashSet<int>();
                using var strip = new System.Drawing.Bitmap(360, (int)(surface.ActualHeight * VisualTreeHelper.GetDpi(surface).DpiScaleY / 2) + 32);
                using var dc = System.Drawing.Graphics.FromImage(strip);
                var clock = Stopwatch.StartNew();
                while (clock.ElapsedMilliseconds < 2500)
                {
                    int offset = (int)(120 * Math.Sin(clock.Elapsed.TotalSeconds * Math.PI * 2));
                    if (red.HasExited) throw new InvalidOperationException("Fixture exited.");
                    SetWindowPos(handle, 0, x + offset, y - 100, 0, 0, 0x15);
                    await Task.Delay(12);
                    dc.CopyFromScreen(x - 180, y, 0, 0, strip.Size);
                    int actual = Boundary(strip.Height - 1), seen = Boundary(0);
                    if (actual < 0 || seen < 0) continue;
                    positions.Add(actual);
                    differences.Add(Math.Abs(seen - actual));
                }
                if (positions.Count < 20) throw new InvalidOperationException("Moving colour boundary not visible.");
                if (events && notifications < 20) throw new InvalidOperationException("Missing foreground move events.");
                differences.Sort();
                Console.WriteLine($"Events {events} ({notifications}): {differences.Count} pictures, median {differences[differences.Count / 2]} px, p95 {differences[(int)(differences.Count * .95)]} px.");
                int Boundary(int row)
                {
                    for (int i = 0; i < strip.Width; i++)
                    {
                        var c = strip.GetPixel(i, row);
                        if (c.R > c.B) return i;
                    }
                    return -1;
                }
            }
        }
        finally
        {
            glass.Close();
            if (red is not null)
            {
                if (!red.HasExited) red.CloseMainWindow();
                red.Dispose();
            }
            blue.Close();
            LiveScene.Reset();
        }
    });
}
