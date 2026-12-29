using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;
using Application = System.Windows.Application;

internal static partial class DesktopPreviewProbe
{
    public static int RunSmooth(Application app, string? pictures, bool repeat = false) => Run(app, () => CheckSmooth(app, pictures, repeat));

    /// <summary>
    /// Films every surface while it opens. Between the picture before and the picture after nothing else may appear:
    /// no content of the last menu, no empty sheet, no Dock at a wrong place.
    /// </summary>
    private static async Task CheckSmooth(Application app, string? pictures, bool repeat)
    {
        _ = SetProcessDpiAwarenessContext(-4);
        Ui.Apply(app.Resources, UiLanguage.German);
        var displays = NativeWindows.GetDisplays();
        var primary = displays.First(item => item.Primary);
        var area = primary.Bounds ?? primary.WorkArea;
        var settings = new AppSettings { MenuBar = true, ShowDock = true, Theme = AppearanceMode.Dark, WelcomeDismissed = true, ReplaceTaskbar = false, Pins = ["app:QA.1", "app:QA.2", "app:QA.3"] };
        new Theme(app.Resources).Apply(settings, true, "#0078D4");
        _ = GetCursorPos(out var pointer);
        SetCursorPos(area.X + area.Width / 2, area.Y + area.Height / 2);
        var behind = new Window { Title = "NexShell QA — smooth", Content = new CaptureWallpaper(), WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true };
        var faults = new List<string>();
        using var dock = MenuBarDock(out _);
        MenuBarWorkspace? bar = null;
        try
        {
            behind.Show();
            behind.WindowState = WindowState.Maximized;
            dock.Update(settings, primary, true, true, displays);
            bar = new MenuBarWorkspace(dock, new OutputAudio(), () => { }, () => { }, (_, _) => { }, reserve: false) { Entries = () => [], Created = window => window.Owner = behind,
                Recent = () => [new("Angebot.pdf", ""), new("Tabelle.xlsx", "")] };
            bar.Update(settings, displays, animate: true);
            await Until(() => app.Windows.OfType<DockWindow>().Any(item => item.IsVisible) && bar.Bars.Any(), "Dock or bar missing.");
            var window = app.Windows.OfType<DockWindow>().First(item => item.IsVisible);
            window.Owner = behind;
            await Task.Delay(1500);
            var strip = bar.Bars.First(item => item.Display?.Primary == true);
            var top = new Rectangle(area.X, area.Y, 760, 560);
            var corner = new Rectangle(area.X + area.Width - 460, area.Y, 460, 700);
            var low = new Rectangle(area.X + area.Width / 2 - 520, area.Y + area.Height - 780, 1040, 780);

            async Task Quiet(string phase)
            {
                using var process = Process.GetCurrentProcess();
                var cpu = process.TotalProcessorTime;
                long allocated = GC.GetAllocatedBytesForCurrentThread();
                var elapsed = Stopwatch.StartNew();
                await Task.Delay(5000);
                Console.WriteLine($"{phase} {elapsed.ElapsedMilliseconds} ms, CPU {(process.TotalProcessorTime - cpu).TotalMilliseconds:F0} ms, UI {GC.GetAllocatedBytesForCurrentThread() - allocated} bytes.");
            }
            if (repeat) await Quiet("Startup");
            for (int round = 0; round < (repeat ? 7 : 2); round++)
            {
                if (repeat)
                {
                    await Film($"start{round}", low, () => dock.ShowLibrary(), dockBelow: true);
                    await Film($"start-close{round}", low, window.DismissPanel, dockBelow: true);
                    continue;
                }
                await Film($"logo{round}", top, () => bar.Show(strip, BarMenu.Logo));
                await Film($"logo-close{round}", top, () => bar.Panel!.Dismiss());
                await Film($"app-after-logo{round}", top, () => bar.Show(strip, BarMenu.App));
                await Film($"switch-to-logo{round}", top, () => bar.Show(strip, BarMenu.Logo));
                bar.Panel!.Dismiss();
                await Task.Delay(150);
                await Film($"status-after-logo{round}", corner, () => bar.Show(strip, BarMenu.Status));
                await Film($"status-close{round}", corner, () => bar.Panel!.Dismiss());
                await Film($"dock-menu{round}", low, () => Call(window, "ShowDockMenu", Tile()), dockBelow: true);
                await Film($"dock-menu-close{round}", low, () => Call(window, "CloseInline", true), dockBelow: true);
                await Film($"start{round}", low, () => dock.ShowLibrary(), dockBelow: true);
                await Film($"start-close{round}", low, () => Call(window, "CloseInline", true), dockBelow: true);
            }
            if (repeat) await Quiet("Idle");
            // After full screen nothing has changed inside Dock and bar. They must be visible again all the same.
            await Returns("Dock", window, new Rectangle(low.X, low.Bottom - 70, low.Width, 70), () => dock.Update(settings, primary, true, true, displays));
            await Returns("bar", strip, new Rectangle(area.X, area.Y, area.Width, 34), () => bar.Update(settings, displays, animate: true));
            if (faults.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, faults));
            Console.WriteLine("PASS every surface opens and closes without a foreign picture in between.");
        }
        finally
        {
            bar?.Dispose();
            behind.Close();
            SetCursorPos(pointer.X, pointer.Y);
        }

        async Task Returns(string name, Window surface, Rectangle region, Action again)
        {
            await Task.Delay(300);
            int[] before = Picture();
            surface.Hide();
            await Task.Delay(150);
            int gone = Different(before, Picture());
            again();
            await Task.Delay(400);
            int missing = Different(before, Picture());
            Console.WriteLine($"{name} after hiding: {gone} pixels gone, {missing} still missing");
            if (gone < 500 || missing > gone / 10) faults.Add($"The {name} does not come back after hiding.");

            int[] Picture()
            {
                using var picture = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppRgb);
                using (var graphics = Graphics.FromImage(picture)) graphics.CopyFromScreen(region.X, region.Y, 0, 0, region.Size);
                return Read(picture);
            }
        }

        Button Tile() => Descendants<Button>((DependencyObject)app.Windows.OfType<DockWindow>().First(item => item.IsVisible).FindName("Items")).First();
        static void Call(object target, string method, params object[] arguments) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(target, arguments);

        async Task Film(string name, Rectangle region, Action action, bool dockBelow = false)
        {
            const int Length = 620;
            var frames = new List<(double Time, Bitmap Picture)>();
            var clock = Stopwatch.StartNew();
            var ready = new TaskCompletionSource();
            var film = Task.Run(() =>
            {
                double acted = double.MaxValue;
                while (clock.Elapsed.TotalMilliseconds < Length)
                {
                    var picture = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppRgb);
                    using (var graphics = Graphics.FromImage(picture)) graphics.CopyFromScreen(region.X, region.Y, 0, 0, region.Size);
                    frames.Add((clock.Elapsed.TotalMilliseconds, picture));
                    if (frames.Count == 2) { acted = clock.Elapsed.TotalMilliseconds; ready.TrySetResult(); }
                    _ = DwmFlushFilm();
                }
            });
            await ready.Task;
            double start = clock.Elapsed.TotalMilliseconds;
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            action();
            bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
            double busy = clock.Elapsed.TotalMilliseconds - start;
            if (repeat) Console.WriteLine($"{name} UI {bytes} bytes.");
            await film;
            var pixels = frames.Select(frame => Read(frame.Picture)).ToArray();
            var (first, last) = (pixels[0], pixels[^1]);
            int changed = Different(first, last);
            var strays = pixels.Select(frame => Strays(first, last, frame)).ToArray();
            int worst = Array.IndexOf(strays, strays.Max());
            int begin = Array.FindIndex(pixels, frame => Different(first, frame) > 40), settled = Array.FindLastIndex(pixels, frame => Different(last, frame) > 200) + 1;
            Console.WriteLine($"{name,-20} code {busy,4:F0} ms, first change {(begin < 0 ? 0 : frames[begin].Time - start),4:F0}, settled {(settled >= frames.Count ? 0 : frames[settled].Time - start),4:F0}, {frames.Count} frames, foreign {strays[worst]} of {changed} at {frames[worst].Time - start:F0} ms");
            // Blurred glass may pass colours of neither picture while it fades. The Dock itself must stand still, and a menu has no fade.
            bool panel = name.StartsWith("start", StringComparison.Ordinal) || name.StartsWith("status", StringComparison.Ordinal);
            if (dockBelow)
            {
                int row = region.Width / 2, from = (region.Height / 2 - 56) * row;
                int moved = pixels.Max(frame => Strays(first.AsSpan(from), last.AsSpan(from), frame.AsSpan(from)));
                if (moved > 250) faults.Add($"{name}: the Dock moved, {moved} pixels.");
            }
            if (frames.Count < 12) faults.Add($"{name}: only {frames.Count} frames, the screen was not readable.");
            if (strays[worst] > Math.Max(480, changed / (panel ? 7 : 25))) faults.Add($"{name}: {strays[worst]} foreign pixels at {frames[worst].Time - start:F0} ms.");
            if (pictures is not null)
            {
                Directory.CreateDirectory(pictures);
                int from = Math.Max(0, begin - 1), count = Math.Min(8, frames.Count - from), width = region.Width / 2, height = region.Height / 2;
                using var sheet = new Bitmap(width * 4, height * 2);
                using (var graphics = Graphics.FromImage(sheet))
                    for (int i = 0; i < count; i++)
                    {
                        graphics.DrawImage(frames[from + i].Picture, i % 4 * width, i / 4 * height, width - 4, height - 4);
                        graphics.DrawString($"{frames[from + i].Time - start:F0} ms  {strays[from + i]}", System.Drawing.SystemFonts.DefaultFont, System.Drawing.Brushes.Yellow, i % 4 * width + 200, i / 4 * height + 40);
                    }
                sheet.Save(Path.Combine(pictures, name + ".png"), ImageFormat.Png);
            }
            foreach (var frame in frames) frame.Picture.Dispose();
            await Task.Delay(120);
        }

        // Every second pixel in both directions is enough.
        static int[] Read(Bitmap picture)
        {
            var data = picture.LockBits(new Rectangle(0, 0, picture.Width, picture.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            var all = new int[picture.Width * picture.Height];
            Marshal.Copy(data.Scan0, all, 0, all.Length);
            picture.UnlockBits(data);
            var few = new int[picture.Width / 2 * (picture.Height / 2)];
            for (int y = 0, at = 0; y < picture.Height / 2; y++)
                for (int x = 0; x < picture.Width / 2; x++) few[at++] = all[y * 2 * picture.Width + x * 2];
            return few;
        }
        static int Different(int[] a, int[] b)
        {
            int count = 0;
            for (int i = 0; i < a.Length; i++) if (Outside(a[i], a[i], b[i])) count++;
            return count;
        }
        // A fade stays between its two ends. Everything outside belongs to neither picture.
        static int Strays(ReadOnlySpan<int> first, ReadOnlySpan<int> last, ReadOnlySpan<int> frame)
        {
            int count = 0;
            for (int i = 0; i < frame.Length; i++) if (Outside(first[i], last[i], frame[i])) count++;
            return count;
        }
        static bool Outside(int a, int b, int value)
        {
            const int Tolerance = 26;
            for (int shift = 0; shift < 24; shift += 8)
            {
                int one = a >> shift & 255, two = b >> shift & 255, seen = value >> shift & 255;
                if (seen < Math.Min(one, two) - Tolerance || seen > Math.Max(one, two) + Tolerance) return true;
            }
            return false;
        }
    }

    [DllImport("dwmapi.dll", EntryPoint = "DwmFlush")] private static extern int DwmFlushFilm();
}
