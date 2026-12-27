using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;
using Application = System.Windows.Application;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using PixelFormat = System.Drawing.Imaging.PixelFormat;

internal static partial class DesktopPreviewProbe
{
    private const string PageTitle = "NexShell QA page ";
    public static int RunArrival(Application app, string? pictures) => Run(app, () => CheckArrival(app, pictures));

    /// <summary>Windows with text and fine lines in one strong colour, so every frame shows where their picture is.</summary>
    public static int PageFixture()
    {
        var app = new Application();
        for (int i = 0; i < 3; i++)
        {
            var page = new StackPanel { Margin = new Thickness(26) };
            page.Children.Add(new TextBlock { Text = "Quarterly figures", FontSize = 34, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 14) });
            for (int row = 0; row < 24; row++)
                page.Children.Add(new TextBlock { Text = string.Concat(Enumerable.Repeat("The quick brown fox jumps over the lazy dog. ", 4)), FontSize = 15,
                    Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 7) });
            new Window { Title = PageTitle + (i + 1), Background = new SolidColorBrush(Color.FromRgb(208, 24, 144)), Content = page, ShowActivated = false, Topmost = true,
                Width = 1100, Height = 700, Left = 180 + i * 60, Top = 60 + i * 40 }.Show();
        }
        return app.Run();
    }

    /// <summary>
    /// Films windows on their way into the Dock at real speed. Edges must stay smooth, and the small picture must stand
    /// where the movement ended: no gap, no second picture, no change of size.
    /// </summary>
    private static async Task CheckArrival(Application app, string? pictures)
    {
        _ = SetProcessDpiAwarenessContext(-4);
        var display = NativeWindows.GetDisplays().First(item => item.Primary);
        var area = display.Bounds ?? display.WorkArea;
        var profile = Directory.CreateTempSubdirectory("nexshell-arrival-").FullName;
        var settings = new AppSettings { WelcomeDismissed = true, Theme = AppearanceMode.Dark, Pins = ["app:QA.1", "app:QA.2", "app:QA.3", "app:QA.4"], ReplaceTaskbar = false };
        _ = GetCursorPos(out var pointer);
        SetCursorPos(area.X + area.Width / 2, area.Y + 20);
        var behind = new Window { Title = "NexShell QA — plain", Background = new SolidColorBrush(Color.FromRgb(70, 88, 96)), WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true };
        var faults = new List<string>();
        var times = new List<double>();
        void Measured(double[] frames) { lock (times) times.AddRange(frames.Skip(1)); }
        WindowSuction.Measured += Measured;
        behind.Show();
        behind.WindowState = WindowState.Maximized;
        using var fixture = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--page-fixture") { UseShellExecute = false })!;
        try
        {
            using var dock = new DockWorkspace(profile, new OutputAudio(), () => { }, () => { }, () => { }, _ => { },
                (message, error) => throw new InvalidOperationException(message, error));
            dock.Update(settings, display, true, true, [display]);
            await Until(() => app.Windows.OfType<DockWindow>().Any(item => item.IsVisible) && WindowSuction.Duration > 0, "The Dock is missing.");
            var window = app.Windows.OfType<DockWindow>().First(item => item.IsVisible);
            nint[] pages = [];
            await Until(() => (pages = CaptionWindows.Candidates().Where(item => CaptionWindows.ProcessOf(item) == (uint)fixture.Id).ToArray()).Length == 3, "The test windows are missing.", 8000);
            await Task.Delay(700);
            var bar = (FrameworkElement)window.FindName("Surface");
            var whole = new Rectangle(area.X, area.Y, area.Width, area.Height);
            var low = new Rectangle(area.X + area.Width / 2 - 420, area.Y + area.Height - 130, 840, 130);

            // One window alone, so that its sides are easy to read.
            foreach (nint other in pages[1..]) SetWindowPos(other, 0, area.X, area.Y - 3000, 0, 0, 0x15);
            await Task.Delay(300);
            // Without the camera, which slows everything down.
            for (int round = 0; round < 3; round++)
                foreach (bool minimize in new[] { true, false })
                {
                    _ = minimize ? WindowSuction.Minimize(pages[0]) : WindowSuction.Restore(pages[0]);
                    await Task.Delay(100);
                    await Until(() => !WindowSuction.Busy(pages[0]), "The movement does not end.");
                    await Task.Delay(250);
                }
            double[] sorted;
            lock (times) sorted = times.Order().ToArray();
            Console.WriteLine($"{sorted.Length} frames, median {sorted[sorted.Length / 2]:F1} ms, 95 % {sorted[sorted.Length * 95 / 100]:F1} ms, worst {sorted[^1]:F1} ms");
            // Windows that the user minimized have a tile as well.
            int others = window.Landing()!.Tiles.Count;
            await Film("in", whole, 800, () => WindowSuction.Minimize(pages[0]), edges: true);
            await Film("out", whole, 800, () => WindowSuction.Restore(pages[0]), edges: true);
            await Film("land", low, 1100, () => WindowSuction.Minimize(pages[0]), lands: 1);
            foreach (nint other in pages[1..]) SetWindowPos(other, 0, area.X + 240, area.Y + 90, 0, 0, 0x15);
            await Task.Delay(200);
            // The pointer rests on the Dock, so its tiles are magnified while the window arrives.
            var end = bar.PointToScreen(new System.Windows.Point(bar.ActualWidth - 80, bar.ActualHeight / 2));
            SetCursorPos((int)end.X, (int)end.Y);
            await Task.Delay(300);
            await Film("land-hover", low, 1100, () => WindowSuction.Minimize(pages[1]), lands: 2);
            SetCursorPos(area.X + area.Width / 2, area.Y + 20);
            await Task.Delay(400);
            await Film("leave", low, 1100, () => WindowSuction.Restore(pages[0]), lands: 1);
            await Film("both", low, 1600, () => { WindowSuction.Minimize(pages[0]); WindowSuction.Minimize(pages[2]); }, lands: 3);
            await Film("back", low, 2000, () => { foreach (nint page in pages) WindowSuction.Restore(page); }, lands: 0);
            if (window.Landing()!.Tiles.Count is int left && left != others) faults.Add($"{left} tiles instead of {others} stay in the Dock.");
            if (faults.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, faults));
            Console.WriteLine("PASS windows arrive in the Dock without a jump.");
        }
        finally
        {
            WindowSuction.Measured -= Measured;
            if (!fixture.HasExited) fixture.Kill();
            behind.Close();
            SetCursorPos(pointer.X, pointer.Y);
            try { Directory.Delete(profile, true); } catch (IOException) { }
        }

        async Task Film(string name, Rectangle region, int length, Action action, bool edges = false, int lands = -1)
        {
            var frames = new List<(double Time, Bitmap Picture)>();
            var clock = Stopwatch.StartNew();
            var ready = new TaskCompletionSource();
            var film = Task.Run(() =>
            {
                while (clock.Elapsed.TotalMilliseconds < length)
                {
                    var picture = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppRgb);
                    using (var graphics = Graphics.FromImage(picture)) graphics.CopyFromScreen(region.X, region.Y, 0, 0, region.Size);
                    frames.Add((clock.Elapsed.TotalMilliseconds, picture));
                    if (frames.Count == 2) ready.TrySetResult();
                    _ = DwmFlushFilm();
                }
            });
            await ready.Task;
            action();
            await film;
            double step = 0;
            var log = new List<string>();
            var seen = new List<Rectangle[]>();
            for (int i = 0; i < frames.Count; i++)
            {
                var (rows, boxes) = Pink(frames[i].Picture);
                seen.Add(boxes);
                if (edges)
                {
                    double left = 0, right = 0;
                    // How far the side leaves the smooth line through its neighbours. The corners of the window do not count.
                    const int Near = 5, Corner = 14;
                    int first = Array.FindIndex(rows, row => row.Right > row.Left + 200), last = Math.Min(rows.Length - 130, Array.FindLastIndex(rows, row => row.Right > row.Left + 200));
                    for (int y = Math.Max(0, first) + Corner; y < last - Corner; y++)
                    {
                        double x = 0, z = 0;
                        for (int n = -Near; n <= Near; n++) (x, z) = (x + rows[y + n].Left, z + rows[y + n].Right);
                        left = Math.Max(left, Math.Abs(rows[y].Left - x / (2 * Near + 1)));
                        right = Math.Max(right, Math.Abs(rows[y].Right - z / (2 * Near + 1)));
                    }
                    log.Add($"{frames[i].Time:F0}:{Math.Max(left, right):0.00}");
                    // While Windows shows or hides the real window two of them are on screen.
                    step = Math.Max(step, Math.Max(left, right));
                }
                else log.Add($"{frames[i].Time:F0}:{string.Join('+', boxes.Select(box => $"{box.X},{box.Y} {box.Width}x{box.Height}"))}");
            }
            // 1.6 needed 150 slices, and with them Windows showed only every second picture. Steps in motion weigh less.
            if (edges && step > 3.6) faults.Add($"{name}: the sides leave a smooth line by {step:0.00} pixels.");
            if (lands >= 0)
            {
                var last = seen[^1];
                if (last.Length != lands) faults.Add($"{name}: {last.Length} pictures instead of {lands}.");
                int arrived = seen.FindIndex(Same);
                if (seen.Skip(arrived).Any(boxes => !Same(boxes))) faults.Add($"{name}: the picture moves, doubles or disappears after it has arrived.");
                int first = seen.FindIndex(boxes => boxes.Length > 0);
                if (lands > 0 && seen.Skip(first).Any(boxes => boxes.Length == 0)) faults.Add($"{name}: the Dock is empty for a moment.");

                bool Same(Rectangle[] boxes) => boxes.Length == last.Length && boxes.Zip(last).All(pair => Math.Abs(pair.First.X - pair.Second.X) <= 3 &&
                    Math.Abs(pair.First.Y - pair.Second.Y) <= 3 && Math.Abs(pair.First.Width - pair.Second.Width) <= 3 && Math.Abs(pair.First.Height - pair.Second.Height) <= 3);
            }
            Console.WriteLine($"{name}: {frames.Count} frames{(edges ? $", sides leave a smooth line by up to {step:0.00} px" : "")}\n  {string.Join(" | ", log)}");
            if (pictures is not null)
            {
                string folder = Path.Combine(pictures, name);
                Directory.CreateDirectory(folder);
                foreach (string old in Directory.GetFiles(folder, "*.png")) File.Delete(old);
                for (int i = 0; i < frames.Count; i++) frames[i].Picture.Save(Path.Combine(folder, $"{i:000}-{frames[i].Time:0000}.png"), ImageFormat.Png);
            }
            foreach (var frame in frames) frame.Picture.Dispose();
            await Task.Delay(150);
        }

        // First and last pixel of the page colour in every row, and the separate pictures side by side.
        static ((double Left, double Right)[] Rows, Rectangle[] Boxes) Pink(Bitmap picture)
        {
            int width = picture.Width, height = picture.Height;
            var data = picture.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            var all = new int[width * height];
            Marshal.Copy(data.Scan0, all, 0, all.Length);
            picture.UnlockBits(data);
            var rows = new (double, double)[height];
            var columns = new (int Top, int Bottom)[width];
            for (int y = 0; y < height; y++)
            {
                int left = 0, right = 0;
                for (int x = 0; x < width; x++)
                {
                    int value = all[y * width + x], red = value >> 16 & 255, green = value >> 8 & 255, blue = value & 255;
                    if (red - green < 70 || blue - green < 40) continue;
                    if (right == 0) left = x;
                    right = x + 1;
                    columns[x] = (columns[x].Bottom == 0 ? y : columns[x].Top, y + 1);
                }
                // A pixel that is only partly covered counts with its share, as the eye does it.
                double start = left, end = right;
                if (right > left + 40)
                {
                    int full = left, last = right - 1;
                    while (full < left + 14 && Cover(full) < .9) full++;
                    while (last > right - 15 && Cover(last) < .9) last--;
                    start = full - Enumerable.Range(1, 14).Sum(n => full - n >= 0 ? Cover(full - n) : 0);
                    end = last + 1 + Enumerable.Range(1, 14).Sum(n => last + n < width ? Cover(last + n) : 0);
                }
                rows[y] = (start, end);

                double Cover(int x)
                {
                    int value = all[y * width + x], share = (value >> 16 & 255) - (value >> 8 & 255);
                    return share < 0 ? 0 : Math.Min(1, share / 184d);
                }
            }
            var boxes = new List<Rectangle>();
            for (int x = 0; x < width; x++)
            {
                if (columns[x].Bottom == 0) continue;
                int from = x, top = height, bottom = 0;
                while (x < width && columns[x].Bottom > 0) { top = Math.Min(top, columns[x].Top); bottom = Math.Max(bottom, columns[x].Bottom); x++; }
                if (x - from > 4) boxes.Add(new(from, top, x - from, bottom - top));
            }
            return (rows, [.. boxes]);
        }
    }
}
