using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    public static int RunWindowButtons(Application app, string? pictures) => Run(app, () => CheckWindowButtons(pictures));

    /// <summary>Shows the buttons on all open windows for a moment, to look at other programs by hand.</summary>
    public static int RunWindowButtonsLive(Application app) => Run(app, async () =>
    {
        using var buttons = new WindowButtons([]);
        await Task.Delay(TimeSpan.FromSeconds(12));
        Console.WriteLine($"Bar {buttons.Count(CaptionKind.Bar)}, corner {buttons.Count(CaptionKind.Corner)}, own {buttons.Count(CaptionKind.None)}, failed {buttons.Failed} {buttons.Fault}");
    });

    // Every state of the dots without a foreign window, light above dark, four times enlarged.
    private static async Task DrawDots(string pictures)
    {
        var sheet = new System.Windows.Controls.StackPanel { Background = System.Windows.Media.Brushes.Gray };
        foreach (bool dark in new[] { false, true })
        {
            var row = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal,
                Background = new System.Windows.Media.SolidColorBrush(dark ? System.Windows.Media.Color.FromRgb(38, 39, 42) : System.Windows.Media.Color.FromRgb(236, 238, 242)) };
            foreach (var (capsule, active, inside) in new[] { (false, true, false), (false, true, true), (false, false, false), (true, true, false), (true, true, true) })
            {
                var dots = new CaptionDots(capsule) { Width = capsule ? 138 : CaptionDots.BarWidth, Height = 32, Margin = new Thickness(8) };
                dots.Set(new CaptionLook(dark, active, 1, true, false), false);
                if (inside) dots.ShowSymbols();
                row.Children.Add(dots);
            }
            sheet.Children.Add(row);
        }
        var window = new Window { Content = sheet, SizeToContent = SizeToContent.WidthAndHeight, WindowStyle = WindowStyle.None, ShowActivated = false, ShowInTaskbar = false, Left = -20000 };
        window.Show();
        await Task.Delay(500);
        var picture = new System.Windows.Media.Imaging.RenderTargetBitmap((int)sheet.ActualWidth * 3, (int)sheet.ActualHeight * 3, 288, 288, System.Windows.Media.PixelFormats.Pbgra32);
        picture.Render(sheet);
        window.Close();
        Directory.CreateDirectory(pictures);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder { Frames = { System.Windows.Media.Imaging.BitmapFrame.Create(picture) } };
        using var file = File.Create(Path.Combine(pictures, "dots.png"));
        encoder.Save(file);
    }

    private static async Task CheckWindowButtons(string? pictures)
    {
        var display = NativeWindows.GetDisplays().First(item => item.Primary);
        var work = display.WorkArea;
        var area = display.Bounds ?? work;
        if (pictures is not null) await DrawDots(pictures);
        Window Fixture(string title, int left) => new()
        {
            Title = title, Left = left, Top = 220, Width = 620, Height = 360, Background = System.Windows.Media.Brushes.White, Topmost = true
        };
        var first = Fixture("NexShell QA window A", 160);
        var second = Fixture("NexShell QA window B", 420);
        second.Top = 300;
        first.Show(); second.Show();
        nint a = new WindowInteropHelper(first).Handle, b = new WindowInteropHelper(second).Handle;
        long styleBefore = GetWindowLongPtrW(a, -16), extendedBefore = GetWindowLongPtrW(a, -20);
        GetCursorPos(out var pointer);
        var buttons = new WindowButtons([]);
        try
        {
            await Until(() => buttons.Find(a) is not null && buttons.Find(b) is not null, "Both windows need buttons.");
            var shape = buttons.Find(a)!.Value;
            Require(shape.Shape.Kind == CaptionKind.Bar, "A normal title bar gets the whole bar.");
            foreach (var kind in new[] { CaptionKind.Bar, CaptionKind.Corner }) Console.WriteLine($"{kind}: {buttons.Count(kind)}");

            // The next window of a known program must not show the original buttons first.
            var third = Fixture("NexShell QA window C", 700);
            var opened = System.Diagnostics.Stopwatch.StartNew();
            third.Show();
            nint c = new WindowInteropHelper(third).Handle;
            while (buttons.Find(c) is null && opened.ElapsedMilliseconds < 2000) await Task.Delay(5);
            Console.WriteLine($"Buttons after {opened.ElapsedMilliseconds} ms");
            Require(opened.ElapsedMilliseconds < 250, "A new window waits too long for its buttons.");
            third.Close();

            // Every piece sits directly above its own window and below the next one.
            // Windows that come and go while the buttons ask others once ended the buttons for every program.
            for (int i = 0; i < 40; i++)
            {
                var passing = Fixture("NexShell QA passing", 700);
                passing.ShowActivated = i % 2 == 0;
                passing.Show();
                await Task.Delay(15 + i * 7 % 40);
                passing.Close();
            }
            Require(!buttons.Failed && buttons.Fault is null, "Passing windows stopped the buttons: " + buttons.Fault);
            second.Activate();
            await Task.Delay(200);
            Require(Above(b, buttons) && Above(a, buttons), "Buttons must keep the order of their windows.");
            Shot("windows", work.X + 140, 200, 940, 500);

            var menu = buttons.ShowMenu(b);
            Require(menu is { Width: > 100, Height: > 80 }, "The arrangement menu must open.");
            await Task.Delay(250);
            Shot("menu", work.X + 400, 290, 420, 260);
            await Task.Delay(600);

            first.Activate();
            first.Left += 137; first.Top += 41;
            await Until(() => Placed(a, buttons), "The buttons must follow the window.");

            // A real drag on the covered strip has to move the window below.
            var bounds = CaptionWindows.Place(a)!.Value.Bounds;
            int grabX = bounds.X + bounds.Width - 70, grabY = bounds.Y + 15;
            await Pointer(grabX, grabY); Button(2); await Task.Delay(60);
            for (int i = 1; i <= 12; i++) await Pointer(grabX + i * 8, grabY + i * 4);
            Button(4); await Task.Delay(250);
            var moved = CaptionWindows.Place(a)!.Value.Bounds;
            Require(moved.X - bounds.X is > 50 and < 120, $"Dragging the strip moved the window by {moved.X - bounds.X} px.");
            Require(Placed(a, buttons), "The buttons must follow a drag.");

            // Real click on green, then on yellow.
            await Click(a, buttons, 2);
            await Until(() => CaptionWindows.Fills(a), "Green must fill the display.");
            var full = CaptionWindows.Place(a)!.Value.Bounds;
            Require(full.Y + full.Height >= area.Y + area.Height, "Full screen must reach the lower edge.");
            using (var tracker = new WindowTracker())
            {
                first.Activate();
                tracker.Capture();
            }
            await Task.Delay(250);
            Shot("full", area.X, area.Y, area.Width, area.Height);
            await Click(a, buttons, 2);
            await Until(() => first.WindowState == WindowState.Normal && !CaptionWindows.Fills(a), "Green must lead back.");
            await Until(() => Placed(a, buttons), "The buttons must be back at the window.");
            var back = CaptionWindows.Place(a)!.Value.Bounds;
            Require(back == moved, "The previous size must return.");

            buttons.Press(a, CaptionButton.Zoom);
            await Until(() => first.WindowState == WindowState.Maximized, "Alt and green must fill the work area.");
            await Task.Delay(200);
            var filled = CaptionWindows.Place(a)!.Value.Bounds;
            Require(!CaptionWindows.Fills(a) && filled.Y + filled.Height <= Math.Max(work.Y + work.Height + 8, 0) , "Filling must leave the Dock its space.");
            buttons.Press(a, CaptionButton.Zoom);
            await Until(() => first.WindowState == WindowState.Normal, "Filling must lead back.");

            // A NexShell that just ended gives the space of the taskbar back a moment later.
            for (var known = NativeWindows.WorkArea(a); ; known = NativeWindows.WorkArea(a))
            {
                await Task.Delay(700);
                if (known == NativeWindows.WorkArea(a)) break;
            }
            await CaptionWindows.Arrange(a, WindowSpot.Right);
            await Task.Delay(250);
            var half = CaptionWindows.Place(a)!.Value.Bounds;
            var wanted = CaptionModel.Arrange(NativeWindows.WorkArea(a) ?? work, WindowSpot.Right);
            Require(Math.Abs(half.X - wanted.X) <= 1 && Math.Abs(half.Width - wanted.Width) <= 2 && Math.Abs(half.Height - wanted.Height) <= 2, "Half a display must fit exactly.");

            await Until(() => Placed(a, buttons), "The buttons must follow an arrangement.");
            await Click(a, buttons, 1);
            await Until(() => first.WindowState == WindowState.Minimized && buttons.Find(a) is null, "Yellow must minimize and take the buttons along.");
            first.WindowState = WindowState.Normal;
            await Until(() => buttons.Find(a) is not null, "The buttons must come back.");

            buttons.Exclude([System.Diagnostics.Process.GetCurrentProcess().ProcessName]);
            await Until(() => buttons.Find(a) is null && buttons.Find(b) is null, "An excluded program keeps its own buttons.");
            buttons.Exclude([]);
            await Until(() => buttons.Find(a) is not null, "An included program gets the buttons again.");

            bool closed = false;
            second.Closed += (_, _) => closed = true;
            await Click(b, buttons, 0);
            await Until(() => closed, "Red must close the window.");
            Require(!buttons.Failed, "The buttons must not have failed.");

            var own = buttons.Find(a)!.Value.Windows;
            buttons.Dispose();
            Require(own.All(window => !IsWindow(window)), "Nothing of the buttons may remain.");
            Require((GetWindowLongPtrW(a, -16) & ~0x01000000) == (styleBefore & ~0x01000000) && GetWindowLongPtrW(a, -20) == extendedBefore, "The window itself must be unchanged.");
            Console.WriteLine("Window buttons: OK");
        }
        catch when (buttons.Failed) { Console.Error.WriteLine(buttons.Fault); throw; }
        finally
        {
            Button(4);
            SetCursorPos(pointer.X, pointer.Y);
            buttons.Dispose();
            if (first.IsLoaded) first.Close();
            if (second.IsLoaded) second.Close();
        }

        void Shot(string name, int x, int y, int width, int height)
        {
            if (pictures is null) return;
            Directory.CreateDirectory(pictures);
            using var image = new Bitmap(width, height);
            using (var graphics = Graphics.FromImage(image)) graphics.CopyFromScreen(x, y, 0, 0, image.Size);
            image.Save(Path.Combine(pictures, name + ".png"), ImageFormat.Png);
        }
        static async Task Pointer(int x, int y) { SetCursorPos(x, y); await Task.Delay(16); }
        static void Button(uint flag) => mouse_event(flag, 0, 0, 0, 0);
        static async Task Click(nint window, WindowButtons buttons, int index)
        {
            var dots = buttons.Find(window)!.Value;
            double scale = CaptionWindows.Place(window)!.Value.Scale;
            await Pointer(dots.Dots.X + (int)((19 + 23 * index) * scale), dots.Dots.Y + dots.Dots.Height / 2);
            await Task.Delay(80);
            // The click belongs to the build under test, not to an installed NexShell above it.
            foreach (nint piece in dots.Windows) SetWindowPos(piece, 0, 0, 0, 0, 0, 0x13);
            await Task.Delay(30);
            Button(2); await Task.Delay(50); Button(4); await Task.Delay(50);
            await Pointer(dots.Dots.X + 300, dots.Dots.Y + 250);
        }
        static bool Placed(nint window, WindowButtons buttons) => buttons.Find(window) is { } found && CaptionWindows.Place(window) is { } place &&
            Math.Abs(found.Dots.X - place.Bounds.X) <= 1 && Math.Abs(found.Dots.Y - place.Bounds.Y) <= 1;
        static bool Foreign(nint window)
        {
            uint process = CaptionWindows.ProcessOf(window);
            if (process == Environment.ProcessId) return false;
            try { using var owner = System.Diagnostics.Process.GetProcessById((int)process); return owner.ProcessName == "NexShell"; }
            catch (ArgumentException) { return false; }
        }
        static bool Above(nint window, WindowButtons buttons)
        {
            var own = buttons.Find(window)!.Value.Windows;
            nint current = window;
            for (int i = 0; i < own.Length; i++)
            {
                // An installed NexShell may dress the same test windows. Its pieces do not count.
                do current = GetWindow(current, 3); while (current != 0 && Foreign(current));
                if (!own.Contains(current)) return false;
            }
            return true;
        }
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        static async Task Until(Func<bool> done, string message)
        {
            for (int i = 0; i < 80; i++) { if (done()) return; await Task.Delay(50); }
            throw new InvalidOperationException(message);
        }
    }

    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int x, int y, uint data, nuint extra);
    [DllImport("user32.dll")] private static extern long GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll")] private static extern bool IsWindow(nint window);
}
