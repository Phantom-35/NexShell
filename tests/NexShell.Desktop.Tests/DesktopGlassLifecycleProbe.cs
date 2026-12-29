using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    public static int RunGlassPlacement(Application app) => Run(app, async () =>
    {
        var displays = NativeWindows.GetDisplays();
        var primary = displays.First(display => display.Primary);
        var area = primary.WorkArea;
        var frame = new Border();
        var window = new OverlayWindow
        {
            Title = "NexShell QA — glass placement", Content = frame, AllowsTransparency = true,
            Background = Brushes.Transparent, WindowStyle = WindowStyle.None, ShowInTaskbar = false,
            Topmost = true, ShowActivated = false, ResizeMode = ResizeMode.NoResize
        };
        using var chrome = new OverlayChrome();
        try
        {
            chrome.TrackBackdrop(frame, window);
            chrome.Apply(frame, new SurfaceStyle { Material = SurfaceMaterial.Glass, Radius = 22 });
            window.Present(primary, 300, 64, OverlayEdge.Top, 100);
            var handle = new WindowInteropHelper(window).Handle;
            nint material = 0;
            await Until(() => (material = FindMaterial(handle, Center())) != 0, "Primary glass layer missing.");
            await Match($"Primary ({VisualTreeHelper.GetDpi(frame).PixelsPerInchX:F0} DPI)");
            // Moving a window without relayout still moves the compositor layer.
            if (!SetWindowPos(handle, 0, area.X + 70, area.Y + 160, 0, 0, 0x0215))
                throw new InvalidOperationException("The placement fixture could not be moved.");
            await Match("Same-monitor move without resize");

            if (displays.FirstOrDefault(display => !display.Primary) is { } secondary)
            {
                window.Present(secondary, 300, 64, OverlayEdge.Top, 100);
                await Match($"Secondary ({VisualTreeHelper.GetDpi(frame).PixelsPerInchX:F0} DPI)");
                var point = Center();
                if (point.X < secondary.WorkArea.X || point.X >= secondary.WorkArea.X + secondary.WorkArea.Width ||
                    point.Y < secondary.WorkArea.Y || point.Y >= secondary.WorkArea.Y + secondary.WorkArea.Height)
                    throw new InvalidOperationException("The fixture did not move onto the second monitor.");
                window.Present(primary, 300, 64, OverlayEdge.Top, 100);
                await Match("Primary after monitor round trip");
            }
            else Console.WriteLine("SKIP secondary monitor: no second active display.");
            window.Hide();
            await Until(() => !IsWindowVisible(material), "Backdrop stayed visible after the foreground was hidden.");
            window.Present(primary, 300, 64, OverlayEdge.Top, 100);
            await Match("After hiding and showing");
            window.Close();
            if (CountNativeBackdrops() != (0, 0)) throw new InvalidOperationException("Backdrop survived the owning window.");

            NativePoint Center()
            {
                Point point = frame.PointToScreen(new Point(frame.ActualWidth / 2, frame.ActualHeight / 2));
                return new((int)point.X, (int)point.Y);
            }

            async Task Match(string stage)
            {
                await Until(Aligned, $"Backdrop was not aligned: {stage}.");
                Console.WriteLine($"PASS {stage}.");
            }

            bool Aligned() => FindMaterial(handle, Center()) == material && GetWindowRect(handle, out var owner) &&
                GetWindowRect(material, out var layer) && layer.Left == owner.Left + 1 && layer.Top == owner.Top + 1 &&
                layer.Right == owner.Right - 1 && layer.Bottom == owner.Bottom - 1;
        }
        finally { if (!window.IsClosing) window.Close(); }
    });

    public static int RunGlassSoak(Application app) => Run(app, async () =>
    {
        var display = NativeWindows.GetDisplays().First(item => item.Primary);
        var behind = new Window
        {
            Title = "NexShell QA — glass soak", Background = Brushes.SteelBlue, WindowStyle = WindowStyle.None, ShowInTaskbar = false
        };
        behind.Show();
        behind.WindowState = WindowState.Maximized;
        var dock = new DockWindow(new OutputAudio()) { Owner = behind };
        var island = new NotchWindow { Owner = behind };
        using var shell = new ShellApps();
        var icons = new DockIcons(shell);
        string profile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "NexShell-QA", Guid.NewGuid().ToString("N"));
        using var gaming = new GamingWorkspace(island.Dispatcher, _ => { });
        using var privacy = new PrivacyWorkspace(island.Dispatcher, profile);
        using var widgets = new WidgetWorkspace(profile, _ => { }, (_, _) => { });
        using var productivity = new ProductivityWorkspace(profile, (_, _) => { });
        var launcher = new AppLibrary(_ => false, _ => false);
        var settings = new AppSettings();
        var frames = new List<double>();
        TimeSpan? previousFrame = null;
        nint launcherLayer = 0;
        try
        {
            dock.OpenLibrary += overflow => dock.PresentLibrary(launcher, overflow);
            dock.Update(display, settings, [], animate: true, fullscreen: false, icons, reloadIcons: false);
            PresentIsland(false);
            var items = (Panel)dock.FindName("Items");
            var panel = (Border)dock.FindName("InlinePanel");
            nint dockHandle = new WindowInteropHelper(dock).Handle;
            var status = (Border)dock.FindName("StatusSurface");
            // A visible status capsule owns a separate glass layer next to the Dock.
            int expected = status.IsVisible ? 4 : 3;
            Console.WriteLine($"Expected {expected} open layers, status visible: {status.IsVisible}.");
            var start = items.Children.OfType<Button>().Single(button => AutomationProperties.GetName(button) == "NexShell Start");
            await Cycle();
            LogResources("warm");
            for (int batch = 1; batch <= 3; batch++)
            {
                for (int i = 0; i < 30; i++) await Cycle();
                LogResources($"after {batch * 30} cycles");
            }
            Console.WriteLine($"WPF frame callbacks during Island transitions: n={frames.Count}, p50={Percentile(.50):F1} ms, p95={Percentile(.95):F1} ms.");
            await Task.Delay(TimeSpan.FromSeconds(30));
            LogResources("after 30 s idle");
            dock.Suspend();
            await Until(() => CountNativeBackdrops() == (1, 1), "Suspending the Dock retained native material windows.");
            dock.Close();
            island.Close();
            if (CountNativeBackdrops() != (0, 0)) throw new InvalidOperationException("Overlay close did not release all native material windows.");
            Console.WriteLine("PASS 90 animated cycles with bounded native HWND lifetime.");

            async Task Cycle()
            {
                await MeasureTransition(true);
                start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Until(() => launcher.IsVisible, "Launcher failed to open.");
                await Until(() => CountNativeBackdrops() == (expected, expected),
                    $"Expected {expected} live layers for Dock, optional status, Launcher and Island.");
                if (status.IsVisible)
                {
                    var center = status.PointToScreen(new Point(status.ActualWidth / 2, status.ActualHeight / 2));
                    if (FindMaterial(dockHandle, new((int)center.X, (int)center.Y)) == 0)
                        throw new InvalidOperationException("The status capsule lost its glass.");
                }
                var middle = panel.PointToScreen(new Point(panel.ActualWidth / 2, panel.ActualHeight / 2));
                nint current = FindMaterial(dockHandle, new((int)middle.X, (int)middle.Y));
                if (current == 0 || launcherLayer != 0 && current != launcherLayer)
                    throw new InvalidOperationException("Launcher did not reuse its native material window.");
                launcherLayer = current;
                dock.DismissLibrary();
                await MeasureTransition(false);
                await Until(() => CountNativeBackdrops() == (expected, expected - 1) && !IsWindowVisible(launcherLayer),
                    "Launcher did not retain exactly one hidden backdrop after closing.");
            }
        }
        finally
        {
            if (!dock.IsClosing) dock.Close();
            if (!island.IsClosing) island.Close();
            behind.Close();
        }

        void PresentIsland(bool expanded) => island.Update(display, settings, true, new NotchPresentation(expanded, false, null, null),
            [], _ => "", null, null, null, null, gaming, privacy, widgets, productivity, null);

        async Task MeasureTransition(bool expanded)
        {
            previousFrame = null;
            CompositionTarget.Rendering += Record;
            try
            {
                PresentIsland(expanded);
                await Task.Delay(210);
            }
            finally { CompositionTarget.Rendering -= Record; }
        }

        void Record(object? sender, EventArgs e)
        {
            var current = ((RenderingEventArgs)e).RenderingTime;
            if (previousFrame is { } previous && current > previous)
                frames.Add((current - previous).TotalMilliseconds);
            previousFrame = current;
        }

        double Percentile(double fraction)
        {
            if (frames.Count == 0) throw new InvalidOperationException("WPF did not report animation frames.");
            frames.Sort();
            return frames[(int)Math.Ceiling(fraction * frames.Count) - 1];
        }
    });

    private static (int Created, int Visible) CountNativeBackdrops()
    {
        int created = 0, visible = 0;
        var title = new StringBuilder(64);
        _ = EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out uint pid);
            if (pid != (uint)Environment.ProcessId || GetWindowTextW(window, title, title.Capacity) == 0 ||
                title.ToString() != "NexShell Live Material") return true;
            created++;
            if (IsWindowVisible(window)) visible++;
            return true;
        }, 0);
        return (created, visible);
    }

    private delegate bool WindowVisitor(nint window, nint parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowVisitor visitor, nint parameter);
}
