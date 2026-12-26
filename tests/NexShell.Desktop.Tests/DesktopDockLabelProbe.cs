using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;
using Application = System.Windows.Application;
using Point = System.Windows.Point;

internal static partial class DesktopPreviewProbe
{
    public static int RunDockLabel(Application app, string? pictures) => Run(app, () => CheckDockLabel(app, pictures));

    /// <summary>
    /// The name stands above the middle of every tile at the same distance and changes at once from tile to tile. A
    /// minimized window shows the same preview as a running program, with a click to bring it back or close it.
    /// </summary>
    private static async Task CheckDockLabel(Application app, string? pictures)
    {
        _ = SetProcessDpiAwarenessContext(-4);
        Ui.Apply(app.Resources, UiLanguage.German);
        var display = NativeWindows.GetDisplays().First(item => item.Primary);
        var area = display.Bounds ?? display.WorkArea;
        _ = GetCursorPos(out var pointer);
        var wallpaper = new CaptureWallpaper();
        var behind = new Window { Title = "NexShell QA — names", Content = wallpaper, Background = System.Windows.Media.Brushes.White, WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true };
        using var fixture = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--page-fixture") { UseShellExecute = false })!;
        using var tracker = new WindowTracker();
        using var shell = new ShellApps();
        var dock = new DockWindow(new OutputAudio());
        var faults = new List<string>();
        try
        {
            SetCursorPos(area.X + area.Width / 2, area.Y + 40);
            TrackedWindow[] pages = [];
            TrackedWindow[] Pages() => tracker.Capture().Windows.Where(window => window.ProcessId == fixture.Id && window.Title.StartsWith(PageTitle, StringComparison.Ordinal)).OrderBy(window => window.Title).ToArray();
            await Until(() => (pages = Pages()).Length == 3, "The test windows are missing.", 8000);
            await Task.Delay(500);
            foreach (var page in pages[..2]) WindowTracker.Minimize(page);
            await Until(() => (pages = Pages()).Count(page => page.Minimized) == 2, "The test windows do not minimize.");
            behind.Show();
            behind.WindowState = WindowState.Maximized;
            string program = fixture.MainModule!.FileName;
            DockEntry[] Entries(TrackedWindow[] windows) =>
            [
                new("app:QA.1", "PowerPoint", program, true, "app:QA.1", []), new("app:QA.2", "Uhr", program, true, "app:QA.2", []),
                new("app:QA.3", "Ägyptische Übungsblätter und Jahresplanung", program, true, "app:QA.3", []),
                new(program, "NexShell QA", program, true, program, windows)
            ];
            var settings = new AppSettings { Theme = AppearanceMode.Dark, WelcomeDismissed = true, DockAutoHide = false };
            var icons = new DockIcons(shell);
            TrackedWindow? back = null;
            dock.WindowAction += (window, minimize) => { if (!minimize) { back = window; WindowTracker.Activate(window); } };
            var label = (FrameworkElement)dock.FindName("HoverLabel");
            foreach (bool dark in new[] { true, false })
            {
                settings = settings with { Theme = dark ? AppearanceMode.Dark : AppearanceMode.Light };
                new Theme(app.Resources).Apply(settings, dark, "#0078D4");
                foreach (bool plain in new[] { false, true })
                {
                    behind.Content = plain ? null : wallpaper;
                    dock.Update(display, settings, Entries(pages), true, false, icons, false);
                    if (dock.Owner is null) dock.Owner = behind;
                    await Task.Delay(600);
                    var items = (StackPanel)dock.FindName("Items");
                    var tiles = items.Children.OfType<Button>().Where(button => AutomationProperties.GetName(button) is { } name && !name.StartsWith("NexShell QA", StringComparison.Ordinal)).ToArray();
                    double? gap = null;
                    int shot = 0;
                    foreach (var tile in tiles)
                    {
                        // From tile to tile the name must not fade again.
                        bool standing = label.IsVisible, faded = false;
                        EventHandler watch = (_, _) => faded |= !label.IsVisible || label.Opacity < .99;
                        CompositionTarget.Rendering += watch;
                        var middle = Middle(tile);
                        SetCursorPos((int)middle.X, (int)middle.Y);
                        await Task.Delay(standing ? 240 : 450);
                        CompositionTarget.Rendering -= watch;
                        if (!label.IsVisible) { faults.Add($"No name for {AutomationProperties.GetName(tile)}."); continue; }
                        if (standing && faded) faults.Add("The name fades between two tiles.");
                        var picture = Descendants<System.Windows.Controls.Image>(tile).FirstOrDefault() ?? (FrameworkElement)tile.Content;
                        if (!Descendants<SoftText>(label).Single().FontFamily.Source.Contains("Inter", StringComparison.Ordinal)) faults.Add("The name is not in the typeface of NexShell.");
                        double wanted = picture.PointToScreen(new Point(picture.ActualWidth / 2, 0)).X;
                        var tip = label.PointToScreen(new Point(label.ActualWidth / 2, label.ActualHeight));
                        double top = picture.PointToScreen(new Point(0, (picture.ActualHeight - 40) / 2)).Y - tip.Y;
                        Console.WriteLine($"{AutomationProperties.GetName(tile)}: {tip.X - wanted:0.0} px beside the middle, {top:0.0} px above the picture");
                        if (Math.Abs(tip.X - wanted) > 1.1) faults.Add($"The name of {AutomationProperties.GetName(tile)} is not centred.");
                        gap ??= top;
                        if (Math.Abs(top - gap.Value) > 1.1) faults.Add($"The name of {AutomationProperties.GetName(tile)} has another distance.");
                        Shot($"name-{(dark ? "dark" : "light")}-{(plain ? "plain" : "photo")}-{shot++}");
                    }
                    SetCursorPos(area.X + area.Width / 2, area.Y + 40);
                    await Task.Delay(500);
                    if (label.IsVisible) faults.Add("The name stays.");
                }
            }

            behind.Content = wallpaper;
            foreach (bool close in new[] { false, true })
            {
                pages = Pages();
                dock.Update(display, settings, Entries(pages), true, false, icons, false);
                await Task.Delay(400);
                var rest = ((StackPanel)dock.FindName("Items")).Children.OfType<Button>().First(button => AutomationProperties.GetName(button).StartsWith(PageTitle, StringComparison.Ordinal));
                string title = AutomationProperties.GetName(rest);
                var middle = Middle(rest);
                SetCursorPos((int)middle.X, (int)middle.Y);
                Window? preview = null;
                await Until(() => (preview = app.Windows.Cast<Window>().FirstOrDefault(window => window.Title == Ui.Text("Dock-Fenstervorschau") && window.IsVisible)) is not null,
                    "A minimized window needs a preview.");
                await Task.Delay(250);
                Shot(close ? "preview-close" : "preview-open");
                var host = new WindowInteropHelper(preview!).Handle;
                var picture = Descendants<Button>(preview!).Single(button => AutomationProperties.GetItemStatus(button) == Ui.Text("Live-Vorschau"));
                var spot = picture.PointToScreen(new Point(picture.ActualWidth * .5, picture.ActualHeight * .5));
                nint dc = GetDC(0);
                uint value = GetPixel(dc, (int)spot.X, (int)spot.Y);
                _ = ReleaseDC(0, dc);
                if (Channel(value, 0) - Channel(value, 8) < 60) throw new InvalidOperationException($"The preview shows {value:x6} instead of the window.");
                var target = close ? Descendants<Button>(preview!).Single(button => AutomationProperties.GetName(button).Contains(Ui.Format("{0} schließen", title), StringComparison.Ordinal)) : picture;
                spot = target.PointToScreen(new Point(target.ActualWidth / 2, target.ActualHeight / 2));
                // By hand the way to the preview takes a moment.
                SetCursorPos((int)spot.X, (int)(spot.Y + middle.Y) / 2);
                await Task.Delay(60);
                SetCursorPos((int)spot.X, (int)spot.Y);
                await Task.Delay(120);
                if (WindowFromPoint(new((int)spot.X, (int)spot.Y)) != host) throw new InvalidOperationException("The preview does not get the click.");
                mouse_event(0x0002, 0, 0, 0, 0);
                mouse_event(0x0004, 0, 0, 0, 0);
                if (close) await Until(() => Pages().All(page => page.Title != title), "The minimized window was not closed.");
                else await Until(() => back?.Title == title && Pages().Any(page => page.Title == title && !page.Minimized), "The minimized window did not come back.");
                SetCursorPos(area.X + area.Width / 2, area.Y + 40);
                await Task.Delay(300);
            }
            if (faults.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, faults.Distinct()));
            Console.WriteLine("PASS names stand above their tiles, and minimized windows have a preview that brings them back and closes them.");
        }
        finally
        {
            dock.Close();
            behind.Close();
            if (!fixture.HasExited) fixture.Kill();
            SetCursorPos(pointer.X, pointer.Y);
        }

        static int Channel(uint pixel, int shift) => (int)(pixel >> shift & 255);
        static Point Middle(FrameworkElement tile) => tile.PointToScreen(new Point(tile.ActualWidth / 2, tile.ActualHeight / 2));
        void Shot(string name)
        {
            if (pictures is null) return;
            Directory.CreateDirectory(pictures);
            using var image = new Bitmap(900, 330);
            using (var graphics = Graphics.FromImage(image)) graphics.CopyFromScreen(area.X + area.Width / 2 - 450, area.Y + area.Height - 330, 0, 0, image.Size);
            image.Save(Path.Combine(pictures, name + ".png"), ImageFormat.Png);
        }
    }
}
