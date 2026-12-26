using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    public static int RunIslandReturn(Application app) => Run(app, async () =>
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
            ShowInTaskbar = false, WindowStyle = WindowStyle.None, Background = Brushes.MidnightBlue,
            Title = "NexShell QA — neutral pointer fixture"
        };
        if (!GetCursorPos(out var cursor)) throw new InvalidOperationException("Interactive desktop unavailable.");
        try
        {
            backdrop.Show();
            backdrop.WindowState = WindowState.Maximized;
            backdrop.Activate();
            productivity.Update(settings);
            workspace.Update(settings, display, null, true, null, []);
            var island = app.Windows.OfType<NotchWindow>().Single();
            var surface = (Border)island.FindName("Surface");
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
            backdrop.Close();
            SetCursorPos(cursor.X, cursor.Y);
        }
    });
}
