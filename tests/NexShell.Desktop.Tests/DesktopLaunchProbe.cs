using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    public static int RunLaunch(Application app) => Run(app, async () =>
    {
        const string key = "NexShell QA launch";
        var executable = Environment.ProcessPath!;
        var dock = new DockWindow(new OutputAudio());
        var display = NativeWindows.GetDisplays().First(item => item.Primary);
        var settings = new AppSettings { DockAutoHide = false };
        using var shell = new ShellApps();
        using var tracking = new WindowTracker();
        var icons = new DockIcons(shell);
        var entry = new DockEntry(executable, key, executable, true, executable, []);
        Process? fixture = null;
        bool launchFixture = true;
        dock.LaunchProgram += requested =>
        {
            dock.BeginLaunch(requested);
            if (launchFixture)
                fixture = Process.Start(new ProcessStartInfo(executable, "--launch-fixture") { UseShellExecute = false });
        };
        try
        {
            Update(entry, animate: true);
            var items = (StackPanel)dock.FindName("Items");
            var tile = items.Children.OfType<Button>().Single(button => AutomationProperties.GetName(button) == key);
            var artwork = (FrameworkElement)((Grid)tile.Content).Children[0];
            var translation = ((TransformGroup)artwork.RenderTransform).Children.OfType<TranslateTransform>().Single();
            tile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (fixture is null || !dock.IsLaunching(executable))
                throw new InvalidOperationException("The tile did not enter the launch state.");
            await Until(() => translation.Y < -4, "The launching icon did not move above its resting slot.");
            if (!dock.IsLaunching(executable)) throw new InvalidOperationException("The animation ended before an observed window.");
            TrackedWindow[] windows = [];
            await Until(() =>
            {
                windows = tracking.Capture().Windows.Where(window => window.ProcessId == fixture.Id &&
                    window.Title is FirstTitle or SecondTitle).ToArray();
                return windows.Length != 0;
            }, "Windows did not report the delayed fixture.");
            Update(entry with { Windows = windows }, animate: true);
            await Until(() => !dock.IsLaunching(executable) && translation.Y == 0, "A confirmed window did not stop the launch animation.");

            Update(entry, animate: false);
            launchFixture = false;
            tile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (!dock.IsLaunching(executable) || translation.Y != 0 || AutomationProperties.GetItemStatus(tile).Length == 0)
                throw new InvalidOperationException("Reduced motion needs a still launch indicator.");
            dock.FinishLaunch(executable);
            if (dock.IsLaunching(executable) || AutomationProperties.GetItemStatus(tile).Length > 0)
                throw new InvalidOperationException("Failure cleanup did not clear the pending state.");
            Console.WriteLine("PASS delayed real Windows fixture, observed-window handoff, launch failure cleanup and reduced motion.");
        }
        finally
        {
            dock.Close();
            if (fixture is not null)
            {
                foreach (var window in tracking.Capture().Windows.Where(window => window.ProcessId == fixture.Id &&
                             window.Title is FirstTitle or SecondTitle))
                    _ = WindowTracker.RequestClose(window);
                if (!fixture.WaitForExit(3000)) fixture.Kill();
                fixture.Dispose();
            }
        }
        void Update(DockEntry item, bool animate) => dock.Update(display, settings, [item], animate, false, icons, false);
    });
}
