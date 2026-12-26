using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    /// <summary>Follows one tile of the quick settings while it grows into its page and back.</summary>
    public static int RunControls(Application app, string? folder) => Run(app, async () =>
    {
        if (folder is not null) Directory.CreateDirectory(folder);
        var display = NativeWindows.GetDisplays().First(item => item.Primary);
        var behind = new Window { Title = "NexShell QA — controls", Content = new CaptureWallpaper(), WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true };
        using var shell = new ShellApps();
        var icons = new DockIcons(shell);
        var dock = new DockWindow(new OutputAudio());
        try
        {
            behind.Show();
            behind.WindowState = WindowState.Maximized;
            dock.Owner = behind;
            dock.Update(display, new AppSettings { DockAutoHide = false, DockPreviews = false }, [], animate: true, fullscreen: false, icons, reloadIcons: false);
            await Task.Delay(300);
            var panel = (Border)dock.FindName("InlinePanel");
            var quick = Descendants<Button>((Panel)dock.FindName("Row")).Single(button => AutomationProperties.GetName(button) == Ui.Text("System-Schnellzugriffe"));
            Click(quick);
            HoldOpen(dock);
            await Task.Delay(400);
            var controls = (DockUtilities)((ContentControl)panel.Child).Content;
            int tiles = controls.Pieces.Count(piece => piece.IsVisible);
            if (tiles < 9) throw new InvalidOperationException($"The overview shows only {tiles} glass tiles.");
            var whole = ScreenBounds(panel);
            var detail = Descendants<Button>(panel).Single(button => AutomationProperties.GetName(button) == Ui.Format("{0} · Details", Ui.Text("Bluetooth")));
            var origin = controls.Pieces.Select(ScreenBounds).Single(bounds => bounds.Contains(detail.PointToScreen(new Point(4, 4))));

            var opening = await Follow("open", () => Click(detail));
            Require(Near(opening[0], origin), $"The page did not start at its tile: {opening[0]} instead of {origin}.");
            Require(opening[^1].Height > origin.Height * 2 && Math.Abs(opening[^1].Bottom - whole.Bottom) <= 3 && opening[^1].Width >= whole.Width - 4,
                "The page did not reach its full size above the Dock.");
            Require(opening.Zip(opening.Skip(1)).All(pair => pair.Second.Height >= pair.First.Height - 1), "The page shrank while it opened.");
            Require(controls.Pieces.Single() == controls.Sheet, "The page did not turn back into glass.");
            var closing = await Follow("close", () => Click(Descendants<Button>(panel).Single(button => AutomationProperties.GetName(button) == Ui.Text("Zurück"))));
            Require(!controls.Sheet.IsVisible && Near(closing[^1], origin), "The page did not return into its tile.");
            Require(controls.Pieces.Count(piece => piece.IsVisible) == tiles, "The overview did not return with all of its tiles.");
            Require(ScreenBounds(panel) == whole, "Opening a page moved the panel.");
            Console.WriteLine($"PASS a tile grows into its page and back; {tiles} glass tiles.");

            async Task<List<Rect>> Follow(string name, Action start)
            {
                var path = new List<Rect>();
                var frames = new List<double>();
                var shots = new List<(int At, BitmapSource Image)>();
                TimeSpan last = default;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                start();
                CompositionTarget.Rendering += Step;
                await Task.Delay(700);
                CompositionTarget.Rendering -= Step;
                frames.Sort();
                Console.WriteLine($"PASS {name}: {frames.Count} frames, median {frames[frames.Count / 2]:0} ms, 95 % {frames[(int)(frames.Count * .95)]:0} ms, longest {frames[^1]:0} ms.");
                if (folder is not null)
                    foreach (var (at, image) in shots)
                    {
                        var encoder = new PngBitmapEncoder();
                        encoder.Frames.Add(BitmapFrame.Create(image));
                        using var output = File.Create(Path.Combine(folder, $"{name}-{at:000}.png"));
                        encoder.Save(output);
                    }
                return path;

                void Step(object? sender, EventArgs e)
                {
                    var now = ((RenderingEventArgs)e).RenderingTime;
                    if (now == last) return;
                    if (last != default) frames.Add((now - last).TotalMilliseconds);
                    last = now;
                    if (controls.Sheet.IsVisible) path.Add(ScreenBounds(controls.Sheet));
                    if (folder is not null && clock.ElapsedMilliseconds < 420 && shots.Count * 45 <= clock.ElapsedMilliseconds &&
                        CopyScreen((int)whole.X - 12, (int)whole.Y, (int)whole.Width + 24, (int)whole.Height + 70) is { } image)
                        shots.Add(((int)clock.ElapsedMilliseconds, image));
                }
            }
        }
        finally { if (!dock.IsClosing) dock.Close(); behind.Close(); }

        static bool Near(Rect a, Rect b) => Math.Abs(a.X - b.X) < 12 && Math.Abs(a.Y - b.Y) < 12 && Math.Abs(a.Width - b.Width) < 24 && Math.Abs(a.Height - b.Height) < 24;
        static void Require(bool condition, string failure) { if (!condition) throw new InvalidOperationException(failure); }
    });
}
