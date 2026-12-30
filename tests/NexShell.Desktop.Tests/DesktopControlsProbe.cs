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
            var devices = new DockDevices([], 0, _ => { });
            var rows = (StackPanel)devices.Content;
            Require(rows.Children.Count == 2, "Missing empty device state.");
            devices.Update([new RemovableDevice("qa", "QA", ["X:"], 0, 0)]);
            Require(rows.Children.Count == 2, "Empty state stayed below the newly connected device.");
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
            Require(controls.Pieces.Single() == controls.Sheet, "The overview does not stand on one glass panel.");
            var whole = ScreenBounds(panel);
            var detail = Descendants<Button>(panel).Single(button => AutomationProperties.GetName(button) == Ui.Format("{0} · Details", Ui.Text("Bluetooth")));
            var home = ScreenBounds(controls.Sheet);
            Require(Descendants<Button>(controls.Sheet).Where(button => button.IsVisible).Select(ScreenBounds).All(home.Contains), "A control stands outside the panel.");

            var opening = await Follow("open", () => Click(detail));
            Require(Near(opening[0], home), $"The page did not start from the panel: {opening[0]} instead of {home}.");
            Require(Math.Abs(opening[^1].Bottom - whole.Bottom) <= 3 && opening[^1].Width >= whole.Width - 4,
                "The page did not reach its full size above the Dock.");
            Require(opening.All(bounds => Math.Abs(bounds.Bottom - home.Bottom) <= 1), "The panel left its place above the Dock.");
            Require(controls.Pieces.Single() == controls.Sheet, "The page did not turn back into glass.");
            var closing = await Follow("close", () => Click(Descendants<Button>(panel).Single(button => AutomationProperties.GetName(button) == Ui.Text("Zurück"))));
            Require(Near(closing[^1], home), "The panel did not return to its size.");
            Require(controls.Pieces.Single() == controls.Sheet && Descendants<Button>(panel).Any(button => button.IsVisible && AutomationProperties.GetName(button) == Ui.Format("{0} · Details", Ui.Text("Bluetooth"))), "The overview did not return as glass.");
            Require(ScreenBounds(panel) == whole, "Opening a page moved the panel.");
            Console.WriteLine("PASS one glass panel turns from the overview into a page and back.");

            // Windows can return the paired list well after the transition has started.
            controls.ReadPairedDevices = async token =>
            {
                await Task.Delay(210, token);
                return Enumerable.Range(1, 16).Select(i => new BluetoothDeviceStatus($"qa-{i}", $"QA {i}", false)).ToArray();
            };
            var again = Descendants<Button>(panel).Single(button => AutomationProperties.GetName(button) == Ui.Format("{0} · Details", Ui.Text("Bluetooth")));
            var delayed = await Follow("delayed", () => Click(again));
            Require(delayed[^1].Height > home.Height && delayed.Min(rect => rect.Height) >= home.Height - 1,
                "The panel shrank to its loading row before growing to the device list.");

            Require(delayed.All(rect => Math.Abs(rect.Bottom - home.Bottom) <= 1), "The delayed page left its anchor.");
            Console.WriteLine("PASS delayed device list grows from the overview without shrinking first.");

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
                Console.WriteLine($"{name} heights: {string.Join(" ", path.Select(rect => Math.Round(rect.Height)))}");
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
