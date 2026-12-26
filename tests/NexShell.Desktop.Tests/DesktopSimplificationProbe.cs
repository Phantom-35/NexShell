using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    internal static int RunSimplification(Application app) => Run(app, () => CheckSimplification(app));

    private static async Task CheckSimplification(Application app)
    {
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/NexShell;component/Atmosphere.xaml")
        });
        FluidScroll.Register();
        FluidScroll.Animate = true;
        var displays = NativeWindows.GetDisplays();
        var primary = displays.First(display => display.Primary);
        var target = displays.FirstOrDefault(display => !display.Primary) ?? primary;
        var settings = new AppSettings
        {
            WelcomeDismissed = true, DockOnAllDisplays = true, DockMonitorId = target.Id, DockHideInFullscreen = false,
            DockPreviews = false, Pins = ["app:QA.1", "app:QA.2"], StartPins = ["app:QA.3"]
        };
        var fixtureProfile = Directory.CreateTempSubdirectory("nexshell-simplification-");
        try
        {
            var audio = new OutputAudio();
            using var dock = new DockWorkspace(fixtureProfile.FullName, audio, () => { }, () => { }, () => { }, updated =>
            {
                settings = updated;
            }, (message, error) => { if (error is not null) throw new InvalidOperationException(message, error); });
            void Update() => dock.Update(settings, target, true, true, displays);
            Update();
            await Until(() => dock.Catalog.Length > 0, "Windows App catalog was unavailable.");
            var windows = app.Windows.OfType<DockWindow>().Where(window => window.IsVisible).ToArray();
            if (windows.Length != displays.Count) throw new InvalidOperationException("One real Dock per selected monitor is required.");
            var onTarget = windows.Single(window => NativeWindows.MonitorBounds(window.OverlayHandle) == (target.Bounds ?? target.WorkArea));
            var items = (StackPanel)onTarget.FindName("Items");
            Button Action(string caption) => Descendants<Button>((Panel)onTarget.FindName("Row"))
                .Single(button => AutomationProperties.GetName(button) == caption);
            var controlCenter = Action(Ui.Text("System-Schnellzugriffe"));
            var start = Action("NexShell Start");
            var tile = Action("QA.1");
            var artwork = (FrameworkElement)((Grid)tile.Content).Children[0];
            var magnification = artwork.RenderTransform;
            for (int cycle = 0; cycle < 12; cycle++)
            {
                settings = settings with { Pins = Enumerable.Range(1, cycle % 2 == 0 ? 32 : 2)
                    .Select(index => "app:QA." + index).ToArray() };
                Update();
            }
            settings = settings with { Pins = ["app:QA.2", "app:QA.1", "app:QA.4"] };
            Update();
            if (!ReferenceEquals(controlCenter, Action(Ui.Text("System-Schnellzugriffe"))) ||
                !ReferenceEquals(tile, Action("QA.1")) || !ReferenceEquals(magnification, artwork.RenderTransform) ||
                !ReferenceEquals(start, Action("NexShell Start")) || controlCenter.ActualWidth <= 0 ||
                Array.IndexOf(items.Children.OfType<Button>().ToArray(), Action("QA.2")) >= Array.IndexOf(items.Children.OfType<Button>().ToArray(), tile))
                throw new InvalidOperationException("Pin updates must preserve control identities, magnification transforms and the new ordering.");
            foreach (var window in windows)
                if (!((Panel)window.FindName("Items")).Children.OfType<Button>().Any(button =>
                    AutomationProperties.GetName(button) == "QA.4"))
                    throw new InvalidOperationException("A pin did not propagate to another monitor.");
            start.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var panel = (ContentControl)onTarget.FindName("InlineContent");
            if (panel.Content is not AppLibrary library) throw new InvalidOperationException("Start did not open on its originating Dock.");
            var catalog = Enumerable.Range(0, 1000).Select(index => new InstalledApp("app:QA." + index, $"Test app {index:D4}", null)).ToArray();
            var entries = DockModel.Project(settings.Pins, catalog, [], LocalProgram.Explorer);
            using var shell = new ShellApps();
            library.Update(catalog, entries, settings.StartPins, new DockIcons(shell), "");
            await Task.Delay(140);
            library.UpdateLayout();
            var pinGrid = (ItemsControl)library.FindName("PinnedApps");
            var list = (ListBox)library.FindName("Results");
            var viewer = Descendants<ScrollViewer>(list).First();
            if (pinGrid.Items.Count != 1 || !viewer.IsAncestorOf(pinGrid) || !pinGrid.IsVisible ||
                list.ItemContainerGenerator.ContainerFromIndex(list.Items.Count - 1) is not null)
                throw new InvalidOperationException($"Start surface: pins={pinGrid.Items.Count}, ancestor={viewer.IsAncestorOf(pinGrid)}, visible={pinGrid.IsVisible}, tail={list.ItemContainerGenerator.ContainerFromIndex(list.Items.Count - 1) is not null}, count={list.Items.Count}, offset={viewer.VerticalOffset}, extent={viewer.ExtentHeight}, viewport={viewer.ViewportHeight}.");
            for (int step = 0; step < 12; step++)
                viewer.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, -120)
                    { RoutedEvent = UIElement.PreviewMouseWheelEvent });
            await Task.Delay(230);
            if (viewer.VerticalOffset < 200 || !((TextBox)library.FindName("Query")).IsVisible ||
                !((Button)library.FindName("PowerButton")).IsVisible)
                throw new InvalidOperationException("The catalog must scroll with fixed search and footer.");
            FluidScroll.Animate = false;
            double offset = viewer.VerticalOffset;
            viewer.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, 60)
                { RoutedEvent = UIElement.PreviewMouseWheelEvent });
            await library.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
            if (viewer.VerticalOffset >= offset) throw new InvalidOperationException("A fractional wheel delta must scroll without animation.");
            viewer.ScrollToTop();
            list.UpdateLayout();
            await Task.Delay(125);
            if (!pinGrid.IsVisible || !viewer.IsAncestorOf(pinGrid))
                throw new InvalidOperationException("The recycled catalog header must return with its interactive pins.");
            library.FocusSearch(overflow: false);
            await Task.Delay(120);
            var source = PresentationSource.FromVisual(library);
            void Press(System.Windows.Input.Key key)
            {
                var focused = (UIElement)System.Windows.Input.Keyboard.FocusedElement;
                focused.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, source, 0, key)
                    { RoutedEvent = UIElement.PreviewKeyDownEvent });
            }
            string Focused() => System.Windows.Input.Keyboard.FocusedElement is DependencyObject item ? AutomationProperties.GetName(item) : "";
            Press(System.Windows.Input.Key.Down);
            string firstApp = Focused();
            Press(System.Windows.Input.Key.Down);
            string firstOfAll = Focused();
            Press(System.Windows.Input.Key.Right);
            string second = Focused();
            Press(System.Windows.Input.Key.Down);
            string below = Focused();
            if (firstApp.Length == 0 || firstOfAll != Ui.Text("Datei-Explorer") || second != "Test app 0000" || below != "Test app 0007")
                throw new InvalidOperationException($"Arrow keys left the app grid: {firstApp} → {firstOfAll} → {second} → {below}.");
            for (int step = 0; step < 12; step++) Press(System.Windows.Input.Key.Down);
            if (Focused() != "Test app 0079") throw new InvalidOperationException($"Arrow keys stopped at the visible edge: {Focused()}.");
            Console.WriteLine("PASS arrow keys move through pins and the app grid beyond the visible lines.");

            var other = windows.FirstOrDefault(window => window != onTarget) ?? onTarget;
            var panelAction = Descendants<Button>((Panel)other.FindName("Row")).Single(button =>
                AutomationProperties.GetName(button) == Ui.Text("System-Schnellzugriffe"));
            panelAction.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var controlPanel = (ContentControl)other.FindName("InlineContent");
            // The other panel fades out before it lets go of its content.
            await Task.Delay(350);
            if (controlPanel.Content is not DockUtilities || (other != onTarget && panel.Content is not null) ||
                windows.Any(window => !window.IsVisible))
                throw new InvalidOperationException("Control Center must be reachable and dismiss only the other panel.");
            other.DismissPanel();
            var settingsWindow = new SettingsWindow(preview: true);
            try
            {
                settingsWindow.WindowStartupLocation = WindowStartupLocation.Manual;
                settingsWindow.Left = (target.Bounds ?? target.WorkArea).X + 80;
                settingsWindow.Top = (target.Bounds ?? target.WorkArea).Y + 45;
                settingsWindow.Update(settings, displays, primary, target, true, catalog);
                settingsWindow.Show();
                await Task.Delay(160);
                settingsWindow.UpdateLayout();
                var contents = (FrameworkElement)settingsWindow.Content;
                var bitmap = new RenderTargetBitmap((int)contents.ActualWidth, (int)contents.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(contents);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(bitmap));
                var output = Path.Combine(Path.GetTempPath(), "NexShell-0.15.0-QA-" + Guid.NewGuid().ToString("N") + ".png");
                using var file = File.Create(output);
                png.Save(file);
                Console.WriteLine("Settings screenshot: " + output);
            }
            finally { settingsWindow.Close(); }
            var island = new NotchWindow();
            using var gaming = new GamingWorkspace(island.Dispatcher, _ => { });
            using var privacy = new PrivacyWorkspace(island.Dispatcher, fixtureProfile.FullName);
            using var widgets = new WidgetWorkspace(fixtureProfile.FullName, _ => { }, (_, _) => { });
            using var productivity = new ProductivityWorkspace(fixtureProfile.FullName, (_, _) => { });
            try
            {
                var timeline = new NexShell.Core.MediaTimeline(TimeSpan.Zero, TimeSpan.FromMinutes(3), TimeSpan.FromSeconds(31),
                    TimeSpan.Zero, TimeSpan.FromMinutes(3), DateTimeOffset.UtcNow, 1);
                var paused = new MediaItem(1, "NexShell QA", "Neutral track", "NexShell QA", null, null,
                    Playback.Paused, MediaControls.Play | MediaControls.Seek, timeline);
                void Present(bool expanded, MediaItem? media) =>
                    island.Update(primary, settings, false, new NotchPresentation(expanded, false, media, null),
                        media is null ? [] : [media], _ => "NexShell QA", null, null, null, null, gaming, privacy, widgets, productivity, null);
                Present(false, paused);
                if (island.FindName("HeaderTitle") is not TextBlock { IsVisible: true, Text: "Neutral track" } ||
                    island.FindName("CompactTime") is not TextBlock { IsVisible: true })
                    throw new InvalidOperationException("Compact pause must retain both title and clock.");
                Present(true, paused);
                var seek = (Slider)island.FindName("Timeline");
                if (island.FindName("MediaPanel") is not FrameworkElement { IsVisible: true } || Math.Abs(seek.Value - 31) > .01)
                    throw new InvalidOperationException("Expanded pause must keep media and the paused position.");
                await Task.Delay(500);
                if (Math.Abs(seek.Value - 31) > .01) throw new InvalidOperationException("Paused media advanced.");
                Present(false, null);
                if (((TextBlock)island.FindName("HeaderTitle")).IsVisible) throw new InvalidOperationException("A closed media source left a stale title.");
                Console.WriteLine("PASS WPF paused media keeps compact clock/title, expanded controls, stopped timeline and clears on session loss (neutral fixture).");
            }
            finally { island.Close(); }
            Console.WriteLine($"PASS {windows.Length} physical Dock placements, shared pins, 13 pin/overflow updates, retained Control Center and lens, cross-monitor panels, virtualized 1000-app launcher.");
        }
        finally
        {
            // The test owns this unique empty/profile-only directory.
            if (fixtureProfile.EnumerateFileSystemInfos().All(item => item is FileInfo && (item.Attributes & FileAttributes.ReparsePoint) == 0))
            {
                foreach (var file in fixtureProfile.EnumerateFiles()) file.Delete();
                fixtureProfile.Delete();
            }
        }
    }
}
