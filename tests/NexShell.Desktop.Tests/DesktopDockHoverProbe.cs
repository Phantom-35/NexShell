using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;
using Application = System.Windows.Application;

internal static partial class DesktopPreviewProbe
{
    public static int RunDockHover(Application app) => Run(app, () => CheckDockHover(app));

    /// <summary>
    /// Moves the real pointer along the Dock and reads both ends of the bar in every frame. Then it asks Windows who
    /// would receive a click in the empty part of the Dock and Island windows: always the program below.
    /// </summary>
    private static async Task CheckDockHover(Application app)
    {
        _ = SetProcessDpiAwarenessContext(-4);
        var displays = NativeWindows.GetDisplays();
        var primary = displays.First(item => item.Primary);
        var area = primary.Bounds ?? primary.WorkArea;
        var settings = new AppSettings { MenuBar = true, ShowDock = true, Theme = AppearanceMode.Dark, WelcomeDismissed = true, ReplaceTaskbar = false,
            Pins = [.. Enumerable.Range(1, 9).Select(i => $"app:QA.{i}")] };
        new Theme(app.Resources).Apply(settings, true, "#0078D4");
        _ = GetCursorPos(out var pointer);
        SetCursorPos(area.X + area.Width / 2, area.Y + area.Height / 2);
        using var dock = MenuBarDock(out _);
        try
        {
            dock.Update(settings, primary, true, true, displays);
            await Until(() => app.Windows.OfType<DockWindow>().Any(item => item.IsVisible), "Dock missing.");
            var window = app.Windows.OfType<DockWindow>().First(item => item.IsVisible);
            await Task.Delay(1200);
            var surface = (Border)window.FindName("Surface");
            var row = (StackPanel)window.FindName("Items");
            (double Left, double Right) rest = Ends();
            double middle = surface.PointToScreen(new Point(0, surface.ActualHeight / 2)).Y;

            var seen = new List<(double Left, double Right)>();
            bool record = false;
            EventHandler frame = (_, _) => { if (record) seen.Add(Ends()); };
            CompositionTarget.Rendering += frame;
            try
            {
                SetCursorPos((int)(rest.Left + rest.Right) / 2, (int)middle);
                await Task.Delay(500);
                record = true;
                // Two slow and four quick passes over the whole bar.
                foreach (double seconds in new[] { 1.6, 1.6, .5, .5, .3, .3 })
                {
                    var clock = Stopwatch.StartNew();
                    while (clock.Elapsed.TotalSeconds < seconds)
                    {
                        double part = (1 - Math.Cos(clock.Elapsed.TotalSeconds / seconds * Math.PI * 2)) / 2;
                        SetCursorPos((int)(rest.Left + 4 + (rest.Right - rest.Left - 8) * part), (int)middle);
                        await Task.Delay(5);
                    }
                }
                record = false;
            }
            finally { CompositionTarget.Rendering -= frame; }
            double left = seen.Max(item => item.Left) - seen.Min(item => item.Left), right = seen.Max(item => item.Right) - seen.Min(item => item.Right);
            Console.WriteLine($"{seen.Count} frames, left end moved {left:0.0} px, right end {right:0.0} px, bar grew {rest.Left - seen[0].Left:0} px on each side");
            var faults = new List<string>();
            if (seen.Count < 100) faults.Add("Too few frames.");
            if (left > .6 || right > .6) faults.Add("The ends of the Dock move while the pointer is on it.");
            if (rest.Left - seen[0].Left < 10) faults.Add("The Dock did not grow.");

            // The grown ends belong to the first and the last tile.
            var tiles = row.Children.OfType<Button>().ToArray();
            foreach (var (tile, x) in new[] { (tiles[0], seen[0].Left + 5), (tiles[^1], seen[0].Right - 5) })
            {
                SetCursorPos((int)x, (int)middle);
                await Task.Delay(350);
                if (!tile.IsMouseOver) faults.Add("The end of the grown Dock does not answer.");
            }

            SetCursorPos(area.X + area.Width / 2, area.Y + area.Height / 3);
            await Task.Delay(700);
            var after = Ends();
            if (Math.Abs(after.Left - rest.Left) > .6 || Math.Abs(after.Right - rest.Right) > .6) faults.Add("The Dock does not return to its size.");

            // Nothing invisible of NexShell may lie over other programs.
            _ = GetWindowRect(new WindowInteropHelper(window).Handle, out var room);
            // Windows answers differently inside the own process, so another one has to ask.
            using var other = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, ["--who-gets-clicks", $"{Environment.ProcessId}",
                $"{room.Left}", $"{room.Top}", $"{room.Right}", $"{(int)middle - 80}"]) { UseShellExecute = false, RedirectStandardOutput = true })!;
            string[] answer = (await other.StandardOutput.ReadToEndAsync()).Split(' ');
            int asked = int.Parse(answer[0]), blocked = int.Parse(answer[1]);
            Console.WriteLine($"{asked} points above the Dock, {blocked} blocked");
            // Without its glass the Dock would let clicks through as well.
            if (FindMaterial(new WindowInteropHelper(window).Handle, new((int)(rest.Left + rest.Right) / 2, (int)middle)) == 0) faults.Add("The glass of the Dock is missing.");
            if (asked < 100 || blocked > 0) faults.Add("An invisible part of NexShell catches clicks.");
            if (faults.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, faults));
            Console.WriteLine("PASS the Dock stands still below the pointer and lets clicks through.");

            (double Left, double Right) Ends()
            {
                var start = surface.PointToScreen(new Point());
                return (start.X, surface.PointToScreen(new Point(surface.ActualWidth, 0)).X);
            }
        }
        finally { SetCursorPos(pointer.X, pointer.Y); }
    }

    /// <summary>Runs in a process of its own and counts the points of an area where the given process would get the click.</summary>
    public static int WhoGetsClicks(int process, int left, int top, int right, int bottom)
    {
        _ = SetProcessDpiAwarenessContext(-4);
        int asked = 0, blocked = 0;
        for (int y = top + 4; y < bottom; y += 24)
            for (int x = left + 4; x < right; x += 24, asked++)
                if (CaptionWindows.ProcessOf(WindowFromPoint(new(x, y))) == process) blocked++;
        Console.Write($"{asked} {blocked}");
        return 0;
    }
}
