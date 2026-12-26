using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    /// <summary>Goes through every tab and every page with the real pointer, on the real workspace, and closes by the arrow.</summary>
    public static int RunIslandPages(Application app) => Run(app, async () =>
    {
        _ = SetProcessDpiAwarenessContext(-4);
        Ui.Apply(app.Resources, UiLanguage.German);
        var display = NativeWindows.GetDisplays().First(item => item.Primary);
        var settings = new AppSettings { NotchMedia = false, NotchVolume = false, NotchBattery = false, NotchBrightness = false, NotchBluetooth = false,
            Gaming = new() { Monitor = true }, Widgets = new() { Weather = true }, Privacy = new() { Microphone = false, Camera = true },
            Productivity = new() { Clipboard = true, ClipboardPaused = true, Reminders = false } };
        string profile = Path.Combine(Path.GetTempPath(), "NexShell-QA", Guid.NewGuid().ToString("N"));
        using var productivity = new ProductivityWorkspace(profile, (_, _) => { });
        using var widgets = new WidgetWorkspace(profile, _ => { }, (_, _) => { });
        using var gaming = new GamingWorkspace(app.Dispatcher, _ => { });
        using var privacy = new PrivacyWorkspace(app.Dispatcher, profile);
        using var phone = new PhoneWorkspace(app.Dispatcher, profile, productivity, () => null);
        using var workspace = new NotchWorkspace(app.Dispatcher, () => { }, (_, _) => { }, productivity, widgets, phone, gaming, privacy, new OutputAudio());
        var backdrop = new Window { ShowInTaskbar = false, WindowStyle = WindowStyle.None, Background = Brushes.MidnightBlue, Title = "NexShell QA — neutral pointer fixture" };
        if (!GetCursorPos(out var cursor)) throw new InvalidOperationException("Interactive desktop unavailable.");
        try
        {
            backdrop.Show();
            backdrop.WindowState = WindowState.Maximized;
            backdrop.Activate();
            productivity.Update(settings);
            widgets.Update(settings.Widgets, open: true);
            gaming.Update(settings.Gaming, island: true);
            privacy.Update(settings.Privacy);
            workspace.Update(settings, display, null, true, null, []);
            // Notes are read when their page opens.
            productivity.Open(ProductivityModule.Notes);
            await Until(() => productivity.Ready(ProductivityModule.Notes) && productivity.Ready(ProductivityModule.Tasks), "The local data did not load.");
            var island = app.Windows.OfType<NotchWindow>().Single();
            var surface = (Border)island.FindName("Surface");
            var tabs = (Panel)island.FindName("Tabs");
            var titles = (Panel)island.FindName("PageTitles");
            await Until(() => surface.IsVisible && surface.ActualHeight > 20, "The Island did not appear.");
            var top = surface.PointToScreen(new Point(surface.ActualWidth / 2, 20));
            SetCursorPos((int)top.X, (int)top.Y);
            await Until(() => tabs.IsVisible, "Hovering did not open the Island.");
            await Task.Delay(500);

            var seen = new List<string>();
            foreach (var tab in tabs.Children.OfType<Button>().Where(button => button.IsVisible).ToArray())
            {
                await Click(tab);
                string name = AutomationProperties.GetName(tab);
                Require(AutomationProperties.GetItemStatus(tab) == Ui.Text("aktiv"), $"{name} is not marked after a click.");
                int count = titles.IsVisible ? titles.Children.OfType<Button>().Count() : 0;
                for (int i = 0; i < Math.Max(1, count); i++)
                {
                    if (count > 0) await Click(titles.Children.OfType<Button>().ElementAt(i));
                    Require(Math.Abs(surface.ActualWidth - IslandLayout.Width(settings.Customization.Notch.ExpandedWidth)) < 1.5,
                        $"{name}, page {i + 1} is {surface.ActualWidth:F0} wide.");
                    string page = count > 0 ? AutomationProperties.GetName(titles.Children.OfType<Button>().ElementAt(i)) : name;
                    if (count > 0) Require(AutomationProperties.GetItemStatus(titles.Children.OfType<Button>().ElementAt(i)) == Ui.Text("aktiv"), $"{page} is not marked after a click.");
                    if (LayoutAudit.Check(surface) is [var fault, ..]) throw new InvalidOperationException($"{page}: {fault}");
                    seen.Add(page);
                }
            }
            Require(seen.Count >= 11, "Pages are missing: " + string.Join(", ", seen));

            // A written note survives leaving by a tab, an empty one does not pile up.
            workspace.OpenProductivity(ProductivityModule.Notes, create: true, keyboard: false);
            await Task.Delay(500);
            var body = Descendants<TextBox>(island).Last(box => box.IsVisible);
            await Click(body);
            Require(body.IsKeyboardFocusWithin, "A click into the note did not bring the keyboard.");
            body.Text = "Milch";
            await Click((Button)tabs.Children[0]);
            Require(productivity.Notes is [{ Text: "Milch" }], $"The note was lost ({productivity.Notes.Length}).");
            workspace.OpenProductivity(ProductivityModule.Notes, create: true, keyboard: false);
            await Task.Delay(400);
            await Click((Button)tabs.Children[0]);
            Require(productivity.Notes.Length == 1, "An empty note stayed in the list.");

            // The arrow closes for good, also under a resting pointer and from inside a page.
            foreach (bool page in new[] { false, true })
            {
                if (page) { workspace.OpenProductivity(ProductivityModule.Tasks, keyboard: false); await Task.Delay(500); }
                await Click((Button)island.FindName("CloseIsland"));
                await Until(() => surface.ActualHeight < 62, $"The arrow did not close the Island (page {page}).");
                await Task.Delay(500);
                Require(surface.ActualHeight < 62, "The closed Island opened by itself.");
                SetCursorPos((int)top.X + 420, (int)top.Y + 500);
                await Task.Delay(150);
                SetCursorPos((int)top.X, (int)top.Y);
                await Until(() => tabs.IsVisible, "Hovering did not open the Island again.");
                await Task.Delay(500);
                SetCursorPos((int)top.X + 420, (int)top.Y + 500);
                await Until(() => surface.ActualHeight < 62, "The Island stayed pinned after the arrow.");
                SetCursorPos((int)top.X, (int)top.Y);
                await Until(() => tabs.IsVisible, "The Island is stuck closed.");
                await Task.Delay(400);
            }
            Console.WriteLine("PASS island pages by real pointer: " + string.Join(", ", seen));

            async Task Click(FrameworkElement element)
            {
                await Until(() => element.IsVisible && element.ActualWidth > 0, "A control is not on screen.");
                var middle = element.PointToScreen(new Point(element.ActualWidth / 2, element.ActualHeight / 2));
                var point = new NativePoint((int)middle.X, (int)middle.Y);
                Require(NativeWindows.BelongsToWindow(WindowFromPoint(point), new WindowInteropHelper(island).Handle), $"{AutomationProperties.GetName(element)} is covered.");
                SetCursorPos(point.X, point.Y);
                await Task.Delay(40);
                mouse_event(2, 0, 0, 0, 0);
                mouse_event(4, 0, 0, 0, 0);
                await Task.Delay(480);
            }
        }
        finally
        {
            backdrop.Close();
            SetCursorPos(cursor.X, cursor.Y);
        }

        static void Require(bool passed, string message) { if (!passed) throw new InvalidOperationException(message); }
        static async Task Until(Func<bool> done, string message)
        {
            for (int i = 0; !done(); i++, await Task.Delay(40)) if (i > 60) throw new InvalidOperationException(message);
        }
    });
}
