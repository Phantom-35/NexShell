using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;
using Application = System.Windows.Application;

internal static partial class DesktopPreviewProbe
{
    public static int RunSuction(Application app, string? pictures) => Run(app, () => CheckSuction(app, pictures));

    // A window of another process flows into the Dock, rests there as a picture and flows back to its old place.
    private static async Task CheckSuction(Application app, string? pictures)
    {
        var display = NativeWindows.GetDisplays().First(item => item.Primary);
        var area = display.Bounds ?? display.WorkArea;
        var profile = Directory.CreateTempSubdirectory("nexshell-suction-").FullName;
        var settings = new AppSettings { WelcomeDismissed = true, Pins = ["app:QA.1", "app:QA.2"], ReplaceTaskbar = false };
        _ = GetCursorPos(out var pointer);
        SetCursorPos(area.X + area.Width / 2, area.Y + 200);
        using var fixture = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--preview-fixture") { UseShellExecute = false })!;
        using var buttons = new WindowButtons([]);
        var frames = new List<double>();
        void Measured(double[] times) { lock (frames) frames.AddRange(times.Skip(1)); }
        WindowSuction.Measured += Measured;
        try
        {
            using var dock = new DockWorkspace(profile, new OutputAudio(), () => { }, () => { }, () => { }, _ => { },
                (message, error) => throw new InvalidOperationException(message, error));
            dock.Update(settings, display, true, true, [display]);
            await Until(() => app.Windows.OfType<DockWindow>().Any(item => item.IsVisible), "The Dock is missing.");
            var window = app.Windows.OfType<DockWindow>().First(item => item.IsVisible);
            nint target = 0;
            await Until(() => (target = CaptionWindows.Candidates().FirstOrDefault(item => CaptionWindows.ProcessOf(item) == (uint)fixture.Id)) != 0, "The test window is missing.");
            int width = Math.Min(1200, area.Width * 2 / 3), height = Math.Min(720, area.Height * 3 / 5);
            SetWindowPos(target, 0, area.X + area.Width / 10, area.Y + area.Height / 10, width, height, 0x10);
            await Until(() => buttons.Find(target) is not null, "The test window needs buttons.");
            await Task.Delay(400);
            var before = CaptionWindows.Place(target)!.Value.Bounds;
            await Until(() => WindowSuction.Duration > 0, "The movement must be on.");

            // The Dock itself must keep moving while a window travels.
            double pause = 0;
            var beat = Stopwatch.StartNew();
            var pulse = new System.Windows.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(5), System.Windows.Threading.DispatcherPriority.Send, (_, _) =>
            {
                if (WindowSuction.Busy(target)) pause = Math.Max(pause, beat.Elapsed.TotalMilliseconds);
                beat.Restart();
            }, app.Dispatcher);

            for (int round = 0; round < 5; round++)
            {
                bool shots = pictures is not null && round == 4;
                // Slow for the pictures only.
                if (shots) WindowSuction.Duration = 4000;
                bool reel = pictures is not null && round == 2;
                var free = Sample(before.X + 8, before.Y - 30);
                if (reel) { Reel("reel-in"); await Task.Delay(60); }
                buttons.Press(target, CaptionButton.Minimize);
                if (round == 0)
                {
                    await Task.Delay(120);
                    if (WindowSuction.Busy(target) && Distance(free, Sample(before.X + 8, before.Y - 30)) > 12) throw new InvalidOperationException("The way into the Dock must stay clear.");
                }
                if (shots) await Film("in");
                await Until(() => CaptionWindows.IsMinimized(target) && !WindowSuction.Busy(target), "The window must arrive in the Dock.");
                Button? tile = null;
                await Until(() => (tile = Tile(window, target)) is not null, "The minimized window needs a tile.");
                await Task.Delay(260);
                var place = window.Landing()!.Tiles[target];
                // Both test windows are one plain colour, so the tile must show it.
                var seen = Sample(place.X + place.Width / 2, place.Y + place.Height / 2);
                if (Distance(seen, Color.OrangeRed) > 40 && Distance(seen, Color.DeepSkyBlue) > 40)
                    throw new InvalidOperationException($"The tile must show the window, not {seen}.");
                if (shots) Shot("tile", area.X, area.Y + area.Height - 260, area.Width, 260);
                if (shots) WindowSuction.Duration = 4000;
                if (reel) { await Task.Delay(700); Reel("reel-out"); await Task.Delay(60); }
                tile!.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                if (shots) await Film("out");
                await Until(() => !CaptionWindows.IsMinimized(target) && !WindowSuction.Busy(target), "The window must return.");
                await Until(() => CaptionWindows.Place(target)?.Bounds == before, "The window must return to its old place.");
                await Until(() => Tile(window, target) is null, "The tile must leave with its window.");
                await Until(() => buttons.Find(target) is not null, "The buttons must return.");
                await Task.Delay(150);
            }
            pulse.Stop();
            if (pictures is null)
            {
                int trips = 0;
                void Count(nint handle) { if (handle == target) Interlocked.Increment(ref trips); }
                WindowSuction.Started += Count;
                try
                {
                    WindowSuction.Minimize(target);
                    await Until(() => WindowSuction.Flying(target) && CaptionWindows.IsMinimized(target), "Missing departure.");
                    await Task.Delay(80);
                    WindowSuction.Restore(target);
                    await Until(() => !WindowSuction.Busy(target) && !CaptionWindows.IsMinimized(target), "Reversal failed.");
                    if (trips != 1 || CaptionWindows.Place(target)?.Bounds != before)
                        throw new InvalidOperationException("Reversing should reuse the flight and restore the original bounds.");
                    WindowSuction.Minimize(target);
                    await Until(() => !WindowSuction.Busy(target) && CaptionWindows.IsMinimized(target), "Missing landing.");
                    WindowSuction.Restore(target);
                    await Until(() => WindowSuction.Flying(target), "Missing return flight.");
                    await Task.Delay(80);
                    WindowSuction.Minimize(target);
                    await Until(() => !WindowSuction.Busy(target) && CaptionWindows.IsMinimized(target) && Tile(window, target) is not null, "Reversed landing failed.");
                    if (trips != 3) throw new InvalidOperationException("Reversing on the way out should reuse the flight.");
                    WindowSuction.Restore(target);
                    await Until(() => !WindowSuction.Busy(target) && !CaptionWindows.IsMinimized(target), "Final restore failed.");
                }
                finally { WindowSuction.Started -= Count; }
            }
            if (pictures is not null)
            {
                var items = (Panel)window.FindName("Items");
                foreach (double share in new[] { .12, .5, .97 })
                {
                    var spot = items.PointToScreen(new System.Windows.Point(items.ActualWidth * share, items.ActualHeight / 2));
                    SetCursorPos((int)spot.X - 6, (int)spot.Y); await Task.Delay(30); SetCursorPos((int)spot.X, (int)spot.Y);
                    await Task.Delay(700);
                    Shot($"hover-{share * 100:F0}", area.X + area.Width / 4, area.Y + area.Height - 300, area.Width / 2, 220);
                }
                SetCursorPos(area.X + area.Width / 2, area.Y + 200);
                await Task.Delay(400);
            }
            if (pictures is null && pause > 200) throw new InvalidOperationException($"The Dock stood still for {pause:F0} ms.");
            Console.WriteLine($"Longest pause of the Dock: {pause:F0} ms");
            double[] sorted;
            lock (frames) sorted = frames.Order().ToArray();
            Console.WriteLine($"Suction: OK, {sorted.Length} frames, median {sorted[sorted.Length / 2]:F1} ms, 95 % {sorted[sorted.Length * 95 / 100]:F1} ms, worst {sorted[^1]:F1} ms");
            Console.WriteLine($"Dock: {window.Landing()!.Next.Width} px tiles");

            // Closing NexShell in the middle of a movement must never leave a window behind.
            buttons.Press(target, CaptionButton.Minimize);
            await Until(() => CaptionWindows.IsMinimized(target), "The window must minimize.");
            dock.Dispose();
            await Until(() => !WindowSuction.Busy(target), "The movement must end with the Dock.");
            if (WindowSuction.Restore(target)) throw new InvalidOperationException("Without a Dock Windows brings the window back.");
        }
        finally
        {
            WindowSuction.Measured -= Measured;
            SetCursorPos(pointer.X, pointer.Y);
            if (!fixture.HasExited) fixture.Kill();
            try { Directory.Delete(profile, true); } catch (IOException) { }
        }

        Button? Tile(DockWindow window, nint target) => window.Landing()?.Tiles.ContainsKey(target) == true
            ? ((Panel)window.FindName("Items")).Children.OfType<Button>().FirstOrDefault(button => AutomationProperties.GetName(button) is FirstTitle or SecondTitle) : null;
        void Reel(string name)
        {
            // Real speed: the lower middle of the display, frame by frame.
            Directory.CreateDirectory(pictures!);
            var region = new Rectangle(area.X + area.Width / 2 - 480, area.Y + area.Height - 420, 960, 420);
            var clock = Stopwatch.StartNew();
            _ = Task.Run(() =>
            {
                var reel = new List<(double, Bitmap)>();
                while (clock.ElapsedMilliseconds < 900)
                {
                    var image = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppRgb);
                    using (var graphics = Graphics.FromImage(image)) graphics.CopyFromScreen(region.X, region.Y, 0, 0, image.Size);
                    reel.Add((clock.Elapsed.TotalMilliseconds, image));
                    _ = DwmFlushFilm();
                }
                using var sheet = new Bitmap(region.Width / 2 * 6, region.Height / 2 * (reel.Count / 6 + 1));
                using (var graphics = Graphics.FromImage(sheet))
                    for (int i = 0; i < reel.Count; i++)
                    {
                        graphics.DrawImage(reel[i].Item2, i % 6 * region.Width / 2, i / 6 * region.Height / 2, region.Width / 2 - 2, region.Height / 2 - 2);
                        graphics.DrawString($"{reel[i].Item1:F0}", System.Drawing.SystemFonts.DefaultFont, System.Drawing.Brushes.Red, i % 6 * region.Width / 2 + 4, i / 6 * region.Height / 2 + 4);
                        reel[i].Item2.Dispose();
                    }
                sheet.Save(Path.Combine(pictures!, name + ".png"), ImageFormat.Png);
            });
        }
        async Task Film(string name)
        {
            for (int i = 0; i < 9; i++)
            {
                Shot($"{name}-{i}", area.X, area.Y, area.Width, area.Height);
                await Task.Delay(250);
            }
        }
        void Shot(string name, int x, int y, int width, int height)
        {
            Directory.CreateDirectory(pictures!);
            using var image = new Bitmap(width, height);
            using (var graphics = Graphics.FromImage(image)) graphics.CopyFromScreen(x, y, 0, 0, image.Size);
            image.Save(Path.Combine(pictures!, name + ".png"), ImageFormat.Png);
        }
        static Color Sample(int x, int y)
        {
            using var image = new Bitmap(1, 1);
            using (var graphics = Graphics.FromImage(image)) graphics.CopyFromScreen(x, y, 0, 0, image.Size);
            return image.GetPixel(0, 0);
        }
        static int Distance(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
        static async Task Until(Func<bool> done, string message)
        {
            for (int i = 0; i < 300; i++) { if (done()) return; await Task.Delay(50); }
            throw new InvalidOperationException(message);
        }
    }
}
