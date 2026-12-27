using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    private const string FirstTitle = "NexShell QA preview orange";
    private const string SecondTitle = "NexShell QA preview blue";

    public static int Run(Application app) => Run(app, () => Check(app));
    public static int RunGlass(Application app) => Run(app, () => CheckGlass(app));

    private static int Run(Application app, Func<Task> check)
    {
        // Parallel worktrees share one screen; overlapping probes would cover each other.
        using var screen = new Mutex(false, "NexShell.QA.Screen");
        try
        {
            if (!screen.WaitOne(TimeSpan.FromSeconds(100)))
            {
                Console.Error.WriteLine("Another probe still owns the screen.");
                return 3;
            }
        }
        catch (AbandonedMutexException) { }
        try { return RunAlone(app, check); }
        finally { screen.ReleaseMutex(); }
    }

    private static int RunAlone(Application app, Func<Task> check)
    {
        int result = 1;
        app.Dispatcher.InvokeAsync(async () =>
        {
            try { await check(); result = 0; }
            catch (Exception ex) { Console.Error.WriteLine(ex.Message); }
            finally { app.Shutdown(); }
        });
        app.Run();
        return result;
    }

    private static async Task CheckGlass(Application app)
    {
        var display = NativeWindows.GetDisplays().First(d => d.Primary);
        using var shell = new ShellApps();
        var icons = new DockIcons(shell);
        var behind = new Window
        {
            Title = "NexShell QA — neutral material colors",
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            Topmost = true
        };
        var dock = new DockWindow(new OutputAudio());
        var island = new NotchWindow();
        string profile = Path.Combine(Path.GetTempPath(), "NexShell-QA", Guid.NewGuid().ToString("N"));
        using var gaming = new GamingWorkspace(island.Dispatcher, _ => { });
        using var privacy = new PrivacyWorkspace(island.Dispatcher, profile);
        using var widgets = new WidgetWorkspace(profile, _ => { }, (_, _) => { });
        using var productivity = new ProductivityWorkspace(profile, (_, _) => { });
        var launcher = new AppLibrary(action => action is SessionAction.Sleep or SessionAction.ShutDown or SessionAction.Restart, _ => false);
        var settings = new AppSettings();
        try
        {
            // A tile below the pointer lights up and would be measured instead of the glass.
            _ = SetCursorPos(display.WorkArea.X + 4, display.WorkArea.Y + display.WorkArea.Height / 2);
            behind.Background = Brushes.MidnightBlue;
            behind.Show();
            behind.WindowState = WindowState.Maximized;
            dock.Owner = behind;
            island.Owner = behind;
            dock.OpenLibrary += overflow => dock.PresentLibrary(launcher, overflow);
            dock.Update(display, settings, [], animate: false, fullscreen: false, icons, reloadIcons: false);
            await Task.Delay(180);
            var surface = (Border)dock.FindName("Surface");
            var panel = (Border)dock.FindName("InlinePanel");
            var buttons = (Panel)dock.FindName("Items");
            var start = buttons.Children.OfType<Button>().Single(button => AutomationProperties.GetName(button) == "NexShell Start");
            var quick = Descendants<Button>((Panel)dock.FindName("Row")).Single(button => AutomationProperties.GetName(button) ==
                Ui.Text("System-Schnellzugriffe"));
            await CheckColors("Dock", dock, surface, .50, .94);
            start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            RequireBackdrop("First launcher layout", dock, panel);
            await Until(() => launcher.IsVisible && launcher.IsKeyboardFocusWithin, "The launcher did not open with search focus.");
            await CheckColors("Launcher", dock, panel, .91, .68);
            var power = (Button)launcher.FindName("PowerButton");
            var flyout = (Border)launcher.FindName("SessionView");
            power.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            launcher.UpdateLayout();
            if (!flyout.IsVisible || !((ListBox)launcher.FindName("Results")).IsVisible ||
                flyout.PointToScreen(new Point()).Y <= power.PointToScreen(new Point(0, power.ActualHeight)).Y)
                throw new InvalidOperationException("The power flyout must open below its button with the app list visible.");
            Console.WriteLine("PASS power flyout is anchored below its button and keeps Start visible.");
            if (!launcher.DismissFlyout() || !launcher.IsVisible) throw new InvalidOperationException("Dismissing the flyout closed Start.");
            dock.DismissLibrary();
            quick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            RequireBackdrop("First Control Center layout", dock, panel);
            await Until(() => panel.Child is ContentControl { Content: DockUtilities } && panel.IsVisible,
                "The control center did not open.");
            var controls = (DockUtilities)((ContentControl)panel.Child).Content;
            await CheckColors("Control Center", dock, controls.Pieces.Last(piece => piece.IsVisible), .50, .12);
            var bluetooth = Descendants<Button>(panel).Single(button => AutomationProperties.GetName(button) ==
                Ui.Format("{0} · Details", Ui.Text("Bluetooth")));
            bluetooth.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Until(() => Descendants<ReportedSwitch>(panel).Any(), "The Bluetooth detail did not open.");
            await CheckColors("Bluetooth detail", dock, controls.Pieces.Single(), .97, .60);
            var back = Descendants<Button>(panel).Single(button => AutomationProperties.GetName(button) == Ui.Text("Zurück"));
            back.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var showAudio = Descendants<Button>(panel).First(button => AutomationProperties.GetName(button) == Ui.Text("Audio-Ausgabe"));
            showAudio.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            foreach (var mode in new[] { AppearanceMode.Dark, AppearanceMode.Light, AppearanceMode.System })
            {
                using var signals = new DesktopSignals();
                var options = settings with { Theme = mode };
                new Theme(app.Resources).Apply(options, signals.IsDark, signals.AccentColor);
                dock.Update(display, options, [], animate: false, fullscreen: false, icons, reloadIcons: false);
                if (Descendants<Slider>(controls.Sheet).SingleOrDefault(level => level.IsEnabled) is not { IsSnapToTickEnabled: false } slider ||
                    slider.Foreground is not SolidColorBrush fill ||
                    Descendants<TextBlock>(panel).SingleOrDefault(item => item.Text == Ui.Text("Ausgabegeräte"))?.Foreground is not SolidColorBrush ink)
                    throw new InvalidOperationException("The real audio view did not resolve its heading and precise slider.");
                var darkTheme = mode == AppearanceMode.Dark || mode == AppearanceMode.System && signals.IsDark;
                if ((ink.Color.R > 127) != darkTheme || (fill.Color.R > 127) != darkTheme)
                    throw new InvalidOperationException($"Audio contrast has wrong polarity: {mode}.");
                if (((SolidColorBrush)app.Resources["ControlTileOn"]).Color != Theme.Parse("#0A64E4"))
                    throw new InvalidOperationException("The blue of active controls did not survive the theme change.");
                Console.WriteLine($"PASS audio typography, slider and Windows accent in {mode}.");
            }
            new Theme(app.Resources).Apply(settings, systemDark: true, "#CFD9EC");
            dock.Close();

            var islandFrame = (Border)island.FindName("Surface");
            PresentIsland(false, settings);
            RequireBackdrop("First compact Island layout", island, islandFrame);
            await CheckColors("Compact Island", island, islandFrame, .50, .82);
            PresentIsland(true, settings);
            await CheckColors("Expanded Island", island, islandFrame, .97, .68);
            LogResources("island-warm");
            for (int cycle = 0; cycle < 12; cycle++)
            {
                PresentIsland(false, settings, animate: true);
                await Task.Delay(180);
                PresentIsland(true, settings, animate: true);
                await Task.Delay(220);
            }
            await Task.Delay(700);
            LogResources("12-expanded-cycles");
            var look = settings.Customization;
            PresentIsland(false, settings with { Customization = look with { Notch = look.Notch with { BlackMaterial = true } } });
            await Task.Delay(150);
            if (islandFrame.Background is not SolidColorBrush { Color: var black } || black != Colors.Black ||
                CountNativeBackdrops() != (0, 0))
                throw new InvalidOperationException("iPhone Black must be opaque and release the native glass layer.");
            Console.WriteLine("PASS black Island remains opaque and releases native glass.");
            PresentIsland(false, settings);
            await CheckColors("Compact Island after switching back to Glass", island, islandFrame, .50, .82);

            widgets.Update(new(), open: true);
            widgets.Start(FocusPhase.Focus, 120);
            PresentIsland(false, settings);
            var focusBadge = (TextBlock)island.FindName("FocusBadge");
            var focusMoment = (FrameworkElement)island.FindName("FocusMoment");
            if (!focusBadge.IsVisible) throw new InvalidOperationException("The compact Island lost its focus countdown.");
            PresentIsland(true, settings);
            if (focusBadge.IsVisible || !focusMoment.IsVisible || !AutomationProperties.GetName(focusMoment).Contains(':'))
                throw new InvalidOperationException("The first page does not show the running timer.");
            widgets.Stop();
            PresentIsland(true, settings);
            if (focusMoment.IsVisible)
                throw new InvalidOperationException("The focus countdown survived a stopped session.");
            Console.WriteLine("PASS one focus countdown per Island state and correct cleanup.");
        }
        finally { if (!dock.IsClosing) dock.Close(); island.Close(); behind.Close(); }

        void PresentIsland(bool expanded, AppSettings options, bool animate = false) =>
            island.Update(display, options, animate, new NotchPresentation(expanded, false, null, null),
                [], _ => "", null, null, null, null, gaming, privacy, widgets, productivity, null);

        static void RequireBackdrop(string name, Window host, FrameworkElement element)
        {
            var middle = element.PointToScreen(new Point(element.ActualWidth / 2, element.ActualHeight / 2));
            if (FindMaterial(new WindowInteropHelper(host).Handle, new((int)middle.X, (int)middle.Y)) == 0)
                throw new InvalidOperationException($"{name}: no native material window in the first layout pass.");
            Console.WriteLine($"PASS {name} has a native material window.");
        }

        async Task CheckColors(string name, Window host, FrameworkElement element, double x, double y)
        {
            await Task.Delay(135);
            var handle = new WindowInteropHelper(host).Handle;
            nint background = new WindowInteropHelper(behind).Handle;
            var point = element.PointToScreen(new Point(element.ActualWidth * x, element.ActualHeight * y));
            var probe = new NativePoint((int)point.X, (int)point.Y);
            // Bar and status capsule each have a layer as large as the window.
            var layers = new List<nint>();
            for (nint found = FindMaterial(handle, probe); found != 0; found = FindMaterial(found, probe)) layers.Add(found);
            nint material = layers.LastOrDefault();
            if (material == 0) throw new InvalidOperationException($"{name}: no native live material layer.");
            if (!SetWindowPos(background, material, 0, 0, 0, 0, 0x0013))
                throw new InvalidOperationException("The neutral panel could not be placed behind the composition layer.");
            uint dark = (await Sample(Brushes.MidnightBlue))[0];
            uint light = (await Sample(Brushes.WhiteSmoke))[0];
            uint cool = (await Sample(Brushes.DeepSkyBlue))[0];
            if (!Above(handle, material))
                throw new InvalidOperationException($"{name}: the glass lies in front of its content.");
            if (Channel(light, 0) - Channel(dark, 0) < 40 ||
                Channel(cool, 8) - Channel(dark, 8) < 36 ||
                Channel(cool, 16) <= Channel(cool, 0))
                throw new InvalidOperationException($"{name}: no adequate background response ({dark:x6}/{light:x6}/{cool:x6}).");
            var stripes = new DrawingGroup();
            using (var draw = stripes.Open())
            {
                draw.DrawRectangle(Brushes.Black, null, new Rect(0, 0, 4, 4));
                draw.DrawRectangle(Brushes.White, null, new Rect(0, 0, 2, 4));
            }
            var pattern = new DrawingBrush(stripes) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 4, 4),
                ViewportUnits = BrushMappingMode.Absolute };
            uint[] softened = await Sample(pattern);
            int nativeSpread = softened.Max(pixel => Channel(pixel, 8)) - softened.Min(pixel => Channel(pixel, 8));
            foreach (nint layer in layers) _ = ShowWindow(layer, 0);
            uint[] sharp = await Sample(pattern);
            for (int i = 0; i < layers.Count; i++) _ = SetWindowPos(layers[i], i == 0 ? handle : layers[i - 1], 0, 0, 0, 0, 0x0053);
            int alphaSpread = sharp.Max(pixel => Channel(pixel, 8)) - sharp.Min(pixel => Channel(pixel, 8));
            if (alphaSpread < 35 || nativeSpread > Math.Max(12, alphaSpread / 3))
                throw new InvalidOperationException($"{name}: stripe contrast {nativeSpread} with HostBackdrop versus {alphaSpread} with Alpha.");
            Console.WriteLine($"PASS {name}: live colors change; stripe contrast {alphaSpread} → {nativeSpread}.");

            async Task<uint[]> Sample(Brush color)
            {
                var before = Read();
                behind.Background = color;
                await Task.Delay(310);
                // On a busy PC the old picture still stands. Two equal readings of it would pass for the new color.
                for (var wait = System.Diagnostics.Stopwatch.StartNew(); wait.ElapsedMilliseconds < 1500 && Read().SequenceEqual(before);) await Task.Delay(30);
                if (WindowFromPoint(probe) != handle) throw new InvalidOperationException($"{name} sample is covered.");
                // The compositor blends a new color over a varying number of frames.
                var last = Read();
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    await Task.Delay(90);
                    var next = Read();
                    if (next.SequenceEqual(last)) break;
                    last = next;
                }
                return last;
            }

            uint[] Read()
            {
                nint dc = GetDC(0);
                try { return Enumerable.Range(probe.X - 5, 12).Select(px => GetPixel(dc, px, probe.Y)).ToArray(); }
                finally { ReleaseDC(0, dc); }
            }
        }

        static bool Above(nint upper, nint lower)
        {
            for (nint window = GetWindow(upper, 2); window != 0; window = GetWindow(window, 2))
                if (window == lower) return true;
            return false;
        }

        static int Channel(uint pixel, int shift) => (int)(pixel >> shift & 255);
    }

    private static void LogResources(string label)
    {
        using var self = Process.GetCurrentProcess();
        const double mib = 1024 * 1024;
        Console.WriteLine($"{label}: WS={self.WorkingSet64 / mib:F1} MiB; private={self.PrivateMemorySize64 / mib:F1} MiB; " +
            $"managed allocated={GC.GetTotalMemory(false) / mib:F1} MiB; GDI={GetGuiResources(self.Handle, 0)}; USER={GetGuiResources(self.Handle, 1)}.");
    }

    private static nint FindMaterial(nint foreground, NativePoint probe)
    {
        var title = new StringBuilder(64);
        for (nint window = GetWindow(foreground, 2); window != 0; window = GetWindow(window, 2))
        {
            if (GetWindowThreadProcessId(window, out uint pid) == 0 || pid != (uint)Environment.ProcessId ||
                !IsWindowVisible(window) || !GetWindowRect(window, out var rect) ||
                probe.X < rect.Left || probe.X >= rect.Right || probe.Y < rect.Top || probe.Y >= rect.Bottom) continue;
            if (GetWindowTextW(window, title, title.Capacity) > 0 && title.ToString() == "NexShell Live Material") return window;
        }
        return 0;
    }

    private static async Task Check(Application app)
    {
        if (!GetCursorPos(out var cursor)) throw new InvalidOperationException("Interactive desktop unavailable.");
        using var fixture = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--preview-fixture")
            { UseShellExecute = false }) ?? throw new InvalidOperationException("Fixture process unavailable.");
        using var tracker = new WindowTracker();
        using var shell = new ShellApps();
        var dock = new DockWindow(new OutputAudio());
        try
        {
            TrackedWindow[] windows = [];
            await Until(() =>
            {
                windows = tracker.Capture().Windows.Where(w => w.ProcessId == fixture.Id &&
                    w.Title is FirstTitle or SecondTitle).ToArray();
                return windows.Length == 2;
            }, "Windows did not report both neutral fixture windows.");
            // An installed NexShell usually keeps its own Dock on the primary display.
            var display = NativeWindows.GetDisplays().OrderBy(d => d.Primary).First();
            string path = fixture.MainModule!.FileName;
            const string key = "NexShell QA";
            var entry = new DockEntry(path, key, path, true, path, windows);
            var settings = new AppSettings { DockAutoHide = false };
            var icons = new DockIcons(shell);
            TrackedWindow? activated = null;
            dock.WindowAction += (window, minimize) =>
            {
                if (!minimize && WindowTracker.Activate(window)) activated = window;
            };
            dock.Update(display, settings, [entry], animate: true, fullscreen: false, icons, reloadIcons: false);
            await Task.Delay(260);
            var items = (StackPanel)dock.FindName("Items");
            var tile = items.Children.OfType<Button>().Single(button => AutomationProperties.GetName(button).StartsWith(key, StringComparison.Ordinal));
            var center = tile.PointToScreen(new Point(tile.ActualWidth / 2, tile.ActualHeight / 2));
            SetCursorPos((int)center.X, (int)center.Y);
            await Task.Delay(320);
            if (((FrameworkElement)dock.FindName("HoverLabel")).IsVisible ||
                app.Windows.Cast<Window>().Any(w => w.Title == Ui.Text("Dock-Fenstervorschau") && w.IsVisible))
                throw new InvalidOperationException("Preview dwell must not display an intervening title or open early.");
            Window? preview = null;
            await Until(() =>
            {
                preview = app.Windows.Cast<Window>().FirstOrDefault(w => w.Title == Ui.Text("Dock-Fenstervorschau") && w.IsVisible);
                return preview is not null;
            }, "Physical hover over the real Dock icon did not open a preview.");
            var host = preview!;
            var handle = new WindowInteropHelper(host).Handle;
            var liveTiles = Descendants<Button>(host).Where(button => AutomationProperties.GetItemStatus(button) ==
                Ui.Text("Live-Vorschau")).ToArray();
            if (liveTiles.Length != 2 || host.ShowInTaskbar || NativeWindows.ForegroundWindow == handle)
                throw new InvalidOperationException("Expected two live previews in a passive host.");
            await Task.Delay(180);
            var rim = ((FrameworkElement)host.Content).PointToScreen(new Point(14, 14));
            if (FindMaterial(handle, new((int)rim.X, (int)rim.Y)) == 0)
                throw new InvalidOperationException("The real thumbnail panel has no native glass layer.");
            foreach (var button in liveTiles)
            {
                var middle = button.PointToScreen(new Point(button.ActualWidth / 2, button.ActualHeight / 2));
                var sample = new NativePoint((int)middle.X, (int)middle.Y);
                if (WindowFromPoint(sample) != handle) throw new InvalidOperationException("Neutral preview is covered.");
                nint dc = GetDC(0);
                uint value;
                try { value = GetPixel(dc, sample.X, sample.Y); }
                finally { ReleaseDC(0, dc); }
                uint expected = AutomationProperties.GetName(button) == FirstTitle ? 0x0045ffu : 0xffbf00u;
                if (value != expected) throw new InvalidOperationException($"Actual preview pixel {value:x6} did not match {expected:x6}.");
            }
            var target = liveTiles[0].PointToScreen(new Point(liveTiles[0].ActualWidth / 2, liveTiles[0].ActualHeight / 2));
            SetCursorPos((int)target.X, (int)target.Y);
            await Task.Delay(380);
            if (!host.IsVisible) throw new InvalidOperationException("Preview closed while moving from the dock onto the neutral image.");

            if (WindowFromPoint(new NativePoint((int)target.X, (int)target.Y)) != handle)
                throw new InvalidOperationException("Neutral preview click blocked.");
            mouse_event(0x0002, 0, 0, 0, 0);
            mouse_event(0x0004, 0, 0, 0, 0);
            await Until(() => activated is not null && NativeWindows.ForegroundWindow == activated.Handle && !host.IsVisible,
                "The preview did not activate its neutral source and close.");
            var returned = tile.PointToScreen(new Point(tile.ActualWidth / 2, tile.ActualHeight / 2));
            await Task.Delay(150);
            SetCursorPos((int)returned.X, (int)returned.Y);
            GetWindowThreadProcessId(WindowFromPoint(new NativePoint((int)returned.X, (int)returned.Y)), out uint covering);
            if (covering != Environment.ProcessId)
                throw new InvalidOperationException($"Another program covers the test Dock: {Process.GetProcessById((int)covering).ProcessName}.");
            await Until(() => app.Windows.Cast<Window>().Any(w => w.Title == Ui.Text("Dock-Fenstervorschau") && w.IsVisible),
                "Returning to the dock did not reopen the preview.");

            dock.Update(display, settings with { DockPreviews = false }, [entry], true, false, icons, false);
            if (app.Windows.Cast<Window>().Any(w => w.Title == Ui.Text("Dock-Fenstervorschau") && w.IsVisible))
                throw new InvalidOperationException("Disabling previews did not close the host.");
            Console.WriteLine("PASS real Dock hover with magnification, two external native thumbnails, pointer transit, window activation and disposal.");
        }
        finally
        {
            dock.Close();
            foreach (var source in tracker.Capture().Windows.Where(window => window.ProcessId == fixture.Id &&
                         window.Title is FirstTitle or SecondTitle))
                _ = WindowTracker.RequestClose(source);
            SetCursorPos(cursor.X, cursor.Y);
            if (!fixture.WaitForExit(3000)) fixture.Kill();
        }
    }

    private static async Task Until(Func<bool> ready, string failure, int limit = 3000)
    {
        for (int attempt = 0; attempt < limit / 75; attempt++)
        {
            if (ready()) return;
            await Task.Delay(75);
        }
        throw new InvalidOperationException(failure);
    }

    /// <summary>Every visible text is drawn from its outlines. Only a line with links keeps the text of WPF.</summary>
    internal static void RequireSoftText(string surface, DependencyObject root)
    {
        var plain = Descendants<TextBlock>(root).Where(text => text is not SoftText && text.IsVisible && text.Text.Length > 0 &&
            !text.Inlines.OfType<System.Windows.Documents.Hyperlink>().Any()).Select(text => text.Text).Distinct().ToArray();
        if (plain.Length > 0) throw new InvalidOperationException($"{surface} shows text with hard steps: {string.Join(" | ", plain.Take(12))}");
        if (root is FrameworkElement element)
        {
            var faults = LayoutAudit.Check(element);
            // The open power menu and its question are a solid sheet that covers the apps behind it on purpose.
            if (faults.Count > 0 && !surface.StartsWith("start-power", StringComparison.Ordinal) && !surface.StartsWith("start-ask", StringComparison.Ordinal))
                throw new InvalidOperationException($"{surface} shows overlapping or cut text: {string.Join(" | ", faults.Take(8))}");
        }
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject obj) where T : DependencyObject
    {
        if (obj is T match) yield return match;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
            foreach (var item in Descendants<T>(VisualTreeHelper.GetChild(obj, i))) yield return item;
    }

    public static int Fixture(bool delay = false)
    {
        var app = new Application();
        if (delay) Thread.Sleep(1250);
        new Window { Title = FirstTitle, Background = Brushes.OrangeRed, Width = 390, Height = 250, Left = 120, Top = 170,
            ShowActivated = false }.Show();
        new Window { Title = SecondTitle, Background = Brushes.DeepSkyBlue, Width = 390, Height = 250, Left = 445, Top = 230,
            ShowActivated = false }.Show();
        return app.Run();
    }

    [StructLayout(LayoutKind.Sequential)] private readonly record struct NativePoint(int X, int Y);
    [StructLayout(LayoutKind.Sequential)] private readonly record struct NativeRect(int Left, int Top, int Right, int Bottom);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint window, uint command);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out NativeRect rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(nint window, StringBuilder text, int length);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint x, uint y, uint data, nuint extra);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(NativePoint point);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint context);
    [DllImport("user32.dll")] private static extern uint GetGuiResources(nint process, uint metric);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(nint context, int x, int y);
}
