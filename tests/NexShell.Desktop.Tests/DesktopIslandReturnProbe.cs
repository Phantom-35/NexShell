using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    public static int RunIslandReturn(Application app, bool opening = false) => Run(app, async () =>
    {
        var display = NativeWindows.GetDisplays().First(item => item.Primary);
        var settings = new AppSettings { NotchMedia = false, NotchVolume = false, NotchBattery = false, NotchBrightness = false, NotchBluetooth = false,
            Phone = new() { Enabled = false }, Gaming = new() { Monitor = false, Gaming = false }, Widgets = new() { Weather = false, CalendarInvite = false },
            Privacy = new() { Microphone = false, Indicators = false, Camera = false }, Productivity = new() { Clipboard = false } };
        var profile = Path.Combine(Path.GetTempPath(), "NexShell-QA", Guid.NewGuid().ToString("N"));
        using var productivity = new ProductivityWorkspace(profile, (_, _) => { });
        using var widgets = new WidgetWorkspace(profile, _ => { }, (_, _) => { });
        using var gaming = new GamingWorkspace(app.Dispatcher, _ => { });
        using var privacy = new PrivacyWorkspace(app.Dispatcher, profile);
        using var phone = new PhoneWorkspace(app.Dispatcher, profile, productivity, () => null);
        using var workspace = new NotchWorkspace(app.Dispatcher, () => { }, (_, _) => { },
            productivity, widgets, phone, gaming, privacy, new OutputAudio());
        var backdrop = new Window
        {
            ShowInTaskbar = false, WindowStyle = WindowStyle.None, Background = Brushes.MidnightBlue, Topmost = opening,
            Title = "NexShell QA — neutral pointer fixture"
        };
        if (!GetCursorPos(out var cursor)) throw new InvalidOperationException("Interactive desktop unavailable.");
        try
        {
            if (opening)
            {
                settings = MenuBarWorkspace.Island(settings with { MenuBar = true, NotchOpenOnHover = true });
                display = MenuBarWorkspace.Island(settings, display)!;
                LiquidLens.Enabled = LiveScene.Enabled = true;
                var area = display.Bounds ?? display.WorkArea;
                SetCursorPos(area.X + area.Width / 2, area.Y + area.Height / 2);
            }
            backdrop.Show();
            if (opening)
            {
                // A new window can inherit the last active monitor. Keep the entire strip on the test background.
                var screen = display.Bounds ?? display.WorkArea;
                var handle = new System.Windows.Interop.WindowInteropHelper(backdrop).Handle;
                if (!SetWindowPos(handle, 0, screen.X + 16, screen.Y + 16, 320, 240, 0x14))
                    throw new InvalidOperationException("Could not place the Island backdrop on the primary display.");
            }
            backdrop.WindowState = WindowState.Maximized;
            backdrop.Activate();
            productivity.Update(settings);
            workspace.Update(settings, display, null, true, null, []);
            var island = app.Windows.OfType<NotchWindow>().Single();
            var surface = (Border)island.FindName("Surface");
            if (opening)
            {
                await CheckOpening(island, surface);
                return;
            }
            var home = (FrameworkElement)island.FindName("Day");
            var time = (TextBlock)island.FindName("CompactTime");
            var title = (TextBlock)island.FindName("HeaderTitle");
            await Until(() => time.IsVisible && time.Text.Length > 0 && !title.IsVisible, "Compact Island did not switch to the left clock.");
            await CheckReturn(() => workspace.OpenProductivity(ProductivityModule.Notes, create: true, keyboard: true), "Notes");
            foreach (var name in new[] { "A", "B", "C", "D" })
                productivity.SaveTask(new(Guid.NewGuid(), name, "", DateTimeOffset.UtcNow, false, TaskPriority.Normal, null, null, null, false));
            await CheckReturn(() => workspace.OpenProductivity(ProductivityModule.Tasks, create: true, keyboard: true), "Tasks");
            foreach (var task in productivity.Tasks) productivity.RemoveTask(task.Id);
            workspace.Update(settings with { ReduceMotion = true }, display, null, false, null, []);
            await CheckReturn(() => workspace.OpenWidgets(WidgetView.Calendar, keyboard: true), "Calendar");
            Console.WriteLine("PASS tab return for Notes, Tasks and Calendar keeps the pointer inside, physical pointer re-entry, hover and outside click.");

            async Task CheckReturn(Action open, string link)
            {
                open();
                await Task.Delay(420);
                double height = surface.ActualHeight;
                var back = await Click();
                await Until(() => home.IsVisible && !island.HasModule, $"{link} did not return to the first page.");
                await Task.Delay(260); // the shape reaches its final size
                if (!GetCursorPos(out var still) || still.X != back.X || still.Y != back.Y ||
                    back.Y >= surface.PointToScreen(new Point(0, surface.ActualHeight)).Y)
                    throw new InvalidOperationException($"{link}: the tab left the pointer outside the surface ({height:F0} to {surface.ActualHeight:F0}, pointer {still.X},{still.Y} expected {back.X},{back.Y}, edge {surface.PointToScreen(new Point(0, surface.ActualHeight)).Y:F0}).");
                await Task.Delay(650);
                if (surface.ActualHeight < 90) throw new InvalidOperationException($"{link} collapsed with stationary pointer.");
                SetCursorPos(back.X + 1, back.Y);
                await Task.Delay(180);
                if (surface.ActualHeight < 90) throw new InvalidOperationException($"{link} collapsed after pointer jitter.");
                var inside = surface.PointToScreen(new Point(surface.ActualWidth / 2, 25));
                SetCursorPos((int)inside.X, (int)inside.Y);
                await Task.Delay(120);
                SetCursorPos((int)inside.X + 370, (int)inside.Y + 420);
                await Until(() => surface.ActualHeight < 62, $"{link}: Island did not collapse after real departure.");
                open();
                await Task.Delay(320);
                await Click();
                SetCursorPos((int)inside.X + 370, (int)inside.Y + 420);
                mouse_event(2, 0, 0, 0, 0);
                await Task.Delay(70);
                mouse_event(4, 0, 0, 0, 0);
                await Until(() => surface.ActualHeight < 62, $"{link}: exterior click did not close the Island.");
            }

            async Task<NativePoint> Click()
            {
                const string control = "The first tab";
                var element = (FrameworkElement)((Panel)island.FindName("Tabs")).Children[0];
                await Until(() => element.IsVisible && element.ActualWidth > 0 && element.ActualHeight > 0, $"{control} is unavailable.");
                await Task.Delay(260);
                var pt = element.PointToScreen(new Point(element.ActualWidth / 2, element.ActualHeight / 2));
                var position = new NativePoint((int)pt.X, (int)pt.Y);
                if (!NativeWindows.BelongsToWindow(WindowFromPoint(position), new System.Windows.Interop.WindowInteropHelper(island).Handle))
                    throw new InvalidOperationException($"{control} is covered or outside the visible Island.");
                SetCursorPos(position.X, position.Y);
                await Task.Delay(70);
                mouse_event(2, 0, 0, 0, 0);
                mouse_event(4, 0, 0, 0, 0);
                await Task.Delay(300);
                return position;
            }
        }
        finally
        {
            if (opening) LiveScene.Enabled = false;
            backdrop.Close();
            SetCursorPos(cursor.X, cursor.Y);
        }
    });

    private static async Task CheckOpening(NotchWindow island, Border surface)
    {
        await Task.Delay(1300);
        foreach (var name in new[] { "Rail", "Details" })
        {
            var panel = (FrameworkElement)island.FindName(name);
            if (panel.Visibility != Visibility.Collapsed || panel.IsKeyboardFocusWithin)
                throw new InvalidOperationException($"Prepared {name} must remain collapsed without focus.");
        }
        var layer = (Border)island.FindName("MotionBody");
        var point = surface.PointToScreen(new Point(surface.ActualWidth / 2, surface.ActualHeight / 2));
        int x = (int)point.X, y = (int)point.Y;
        const int stripHeight = 540;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (!LiveScene.OpeningPrepared) throw new InvalidOperationException("No live blur prepared before hover.");
            var clock = new System.Diagnostics.Stopwatch();
            var targets = new HashSet<double>();
            bool picture = false;
            void Measure(object? sender, SizeChangedEventArgs e)
            {
                if (surface.ActualHeight <= 55) return;
                if (targets.Count == 0) picture = layer.Background is ImageBrush;
                targets.Add((double)surface.GetAnimationBaseValue(FrameworkElement.HeightProperty));
            }
            surface.SizeChanged += Measure;
            List<(long Time, int Height)> film;
            try { film = await Task.Run(Record); }
            finally { surface.SizeChanged -= Measure; }

            List<(long Time, int Height)> Record()
            {
                // A vertical strip of our own solid backdrop gives the visible lower edge, independently of WPF.
                using var strip = new System.Drawing.Bitmap(4, stripHeight);
                using var graphics = System.Drawing.Graphics.FromImage(strip);
                var frames = new List<(long Time, int Height)>();
                clock.Start();
                SetCursorPos(x, y);
                while (clock.ElapsedMilliseconds < 1450)
                {
                    graphics.CopyFromScreen(x + 54, y, 0, 0, strip.Size);
                    int row = strip.Height - 1;
                    for (; row > 0; row -= 2)
                    {
                        var pixel = strip.GetPixel(1, row);
                        if (Math.Abs(pixel.R - 25) + Math.Abs(pixel.G - 25) + Math.Abs(pixel.B - 112) > 24) break;
                    }
                    frames.Add((clock.ElapsedMilliseconds, row));
                    _ = DwmFlushFilm();
                }
                return frames;
            }
            if (film.Count < 20 || film.Any(frame => frame.Height == stripHeight - 1))
                throw new InvalidOperationException("The capture strip missed the backdrop or was obstructed.");
            int final = film[^1].Height;
            var firstGrowth = film.FirstOrDefault(frame => frame.Height > film[0].Height + 4).Time;
            Console.WriteLine($"First visible growth beyond four pixels: {firstGrowth} ms.");
            var settled = film.LastOrDefault(frame => Math.Abs(frame.Height - final) > 4).Time;
            Console.WriteLine($"Open {attempt}: targets {string.Join(",", targets)}, first glass {picture}, height {final}, last deviation {settled} ms, frames {film.Count}");
            Console.WriteLine(string.Join(" ", film.Where(f => f.Time < 500).Select(f => $"{f.Time}/{f.Height}")));
            if (targets.Count != 1 || !picture || final < 65 || firstGrowth == 0 || settled > 500)
                throw new InvalidOperationException("The Island must open once with its glass ready.");
            SetCursorPos(x, y + 600);
            await Task.Delay(600);
        }
    }
}
