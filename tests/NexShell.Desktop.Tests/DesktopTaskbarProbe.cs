using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

/// <summary>
/// Hides the real Windows taskbar for about half a minute and always gives it back.
/// Started by hand. Never ejects a device.
/// </summary>
internal static partial class DesktopPreviewProbe
{
    internal static int RunTaskbar(Application app, string? pictures) => Run(app, () => CheckTaskbar(app, pictures));

    // Takes over and then waits to be killed by the probe.
    internal static int RunTaskbarOwner(Application app)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
        using var stage = new TaskbarStage(app);
        stage.Settings = stage.Settings with { ReplaceTaskbar = true };
        stage.Update();
        var limit = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        limit.Tick += (_, _) => app.Shutdown();
        limit.Start();
        return app.Run();
    }

    private sealed class TaskbarStage : IDisposable
    {
        private readonly DirectoryInfo _profile = Directory.CreateTempSubdirectory("nexshell-taskbar-");
        private readonly DispatcherTimer _displays = new() { Interval = TimeSpan.FromMilliseconds(250) };
        private IReadOnlyList<Display> _known = NativeWindows.GetDisplays();
        public AppSettings Settings = new() { WelcomeDismissed = true, DockOnAllDisplays = true, DockHideInFullscreen = false, DockPreviews = false };
        public DockWorkspace Dock { get; }
        public TaskbarSession Session { get; }
        public int UserRestores;
        public Application App { get; }

        public TaskbarStage(Application app)
        {
            App = app;
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/NexShell;component/Atmosphere.xaml") });
            Dock = new DockWorkspace(_profile.FullName, new OutputAudio(), () => { }, () => { }, () => { }, _ => { },
                (text, error) => Console.WriteLine($"  report: {text} {error?.Message}"));
            TaskbarSession? session = null;
            Session = session = new TaskbarSession(() => Dock.UpdateReplacement(session?.Ready == true), () =>
            {
                UserRestores++;
                Settings = Settings with { ReplaceTaskbar = false };
                Update();
            });
            _displays.Tick += (_, _) =>
            {
                var now = NativeWindows.GetDisplays();
                if (now.SequenceEqual(_known)) return;
                _known = now;
                Update();
            };
            _displays.Start();
        }

        public IReadOnlyList<Display> Displays => _known;
        public void Update()
        {
            Dock.Update(Settings, _known.First(display => display.Primary), false, true, _known);
            Session.Want(Settings.ReplaceTaskbar);
        }

        public void Dispose()
        {
            _displays.Stop();
            Session.Dispose();
            Dock.Dispose();
            _profile.Delete(true);
        }
    }

    private static async Task CheckTaskbar(Application app, string? pictures)
    {
        var bars = Taskbars();
        bool? autoHide = WindowsTaskbar.AutoHide;
        var before = NativeWindows.GetDisplays();
        int[] others = Guards().Select(process => process.Id).ToArray();
        Must(bars.Length > 0 && bars.All(IsWindowVisible) && autoHide is not null, "The probe needs a normal visible taskbar.");
        try
        {
            using (var stage = new TaskbarStage(app))
            {
                var devices = await Task.Run(RemovableDevices.Read);
                Console.WriteLine($"  Removable devices reported: {devices.Length}");
                stage.Settings = stage.Settings with { ReplaceTaskbar = true };
                var watch = Stopwatch.StartNew();
                stage.Update();
                await Until(() => stage.Session.Ready && Hidden(), "The Dock did not take over.");
                Console.WriteLine($"  PASS takeover on {bars.Length} taskbars after {watch.ElapsedMilliseconds} ms");

                await Until(() => Reserved(out _), "The Dock space was not reserved on every display.");
                Reserved(out int normal);
                foreach (var dock in Docks(app))
                {
                    var monitor = NativeWindows.MonitorBounds(dock.OverlayHandle);
                    int gap = 0;
                    var settle = Stopwatch.StartNew();
                    // The Dock moves down right after Windows has given the space free.
                    do
                    {
                        GetWindowRect(dock.OverlayHandle, out var area);
                        gap = monitor.Y + monitor.Height - area.Bottom;
                        if (gap is >= 0 and <= 12) break;
                        await Task.Delay(30);
                    } while (settle.ElapsedMilliseconds < 1000);
                    Console.WriteLine($"  Dock at the edge after {settle.ElapsedMilliseconds} ms");
                    Must(gap is >= 0 and <= 12, $"The Dock is {gap} px away from the screen edge.");
                }
                Console.WriteLine($"  PASS docks sit at the edge, {normal} px reserved");
                Picture("replaced");
                foreach (var theme in new[] { AppearanceMode.Dark, AppearanceMode.Light })
                {
                    if (pictures is null) break;
                    var layout = new DockLayout { ShowClock = true, ShowSeconds = theme == AppearanceMode.Light, ShowTaskView = true, ShowDesktop = true };
                    stage.Settings = stage.Settings with { Theme = theme, Customization = stage.Settings.Customization with { Dock = layout } };
                    new Theme(app.Resources).Apply(stage.Settings, theme == AppearanceMode.Dark, "#CFD9EC");
                    stage.Update();
                    var dock = Docks(app).First(window => NativeWindows.MonitorBounds(window.OverlayHandle).X != 0 || Docks(app).Length == 1);
                    System.Windows.Controls.Button Named(string name) => Descendants<System.Windows.Controls.Button>((System.Windows.Controls.Panel)dock.FindName("Row"))
                       .Single(button => System.Windows.Automation.AutomationProperties.GetName(button) == Ui.Text(name));
                    if (devices.Length > 0)
                    {
                        Named("Geräte auswerfen").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                        await Task.Delay(700);
                        Picture("devices-" + theme);
                        dock.DismissPanel();
                    }
                    Named("NexShell Start").RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0,
                        System.Windows.Input.MouseButton.Right) { RoutedEvent = UIElement.PreviewMouseRightButtonUpEvent });
                    await Task.Delay(700);
                    Picture("menu-" + theme);
                    dock.DismissPanel();
                }
                stage.Settings = stage.Settings with { Customization = new() };
                stage.Update();

                foreach (var bar in bars) ShowWindowAsync(bar, 8);
                await Until(() => !Hidden(), "The simulated reveal did not reach Windows.");
                await Until(Hidden, "A revealed taskbar stayed on screen.");
                Console.WriteLine("  PASS a taskbar shown by Windows leaves again");

                stage.Settings = stage.Settings with { DockScale = 125 };
                stage.Update();
                await Until(() => Reserved(out int large) && large > normal, "A larger Dock did not reserve more space.");
                stage.Settings = stage.Settings with { DockScale = 100, DockAutoHide = true };
                stage.Update();
                await Until(() => NativeWindows.GetDisplays().All(display => display.WorkArea.Height == Area(display).Height ||
                    display.WorkArea.Y + display.WorkArea.Height == Area(display).Y + Area(display).Height), "Auto-hide still reserves space.");
                stage.Settings = stage.Settings with { DockAutoHide = false };
                stage.Update();
                await Until(() => Reserved(out _), "The reservation did not return.");
                Console.WriteLine("  PASS size and auto-hide change without a new takeover");

                Must(await ShellActions.OpenTray(), "Windows did not focus the hidden icons.");
                await Until(() => FindWindowW("TopLevelWindowForOverflowXamlIsland", null) is var tray && tray != 0 && IsWindowVisible(tray),
                    "The hidden icons did not open.");
                await Task.Delay(400);
                Must(Hidden(), "Opening the hidden icons brought the taskbar back.");
                Picture("tray");
                Escape();
                Console.WriteLine("  PASS hidden icons open without the taskbar");

                await Task.Delay(500);
                Must(ShellActions.OpenNotifications(), "The notification shortcut was refused.");
                await Task.Delay(1200);
                Picture("notifications");
                Escape();
                await Task.Delay(500);
                Must(Hidden(), "The notification center brought the taskbar back.");

                var guard = Guards().Single(process => !others.Contains(process.Id));
                guard.Kill();
                await Until(() => !stage.Session.Ready, "The lost guard was not noticed.");
                await Until(() => stage.Session.Ready && Hidden() && Guards().Count(process => !others.Contains(process.Id)) == 1, "The guard did not recover.");
                Console.WriteLine("  PASS a killed guard is replaced");

                using (var restore = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--restore-taskbar") { UseShellExecute = false })!)
                    await Until(() => restore.HasExited, "The emergency way back did not finish.");
                await Until(() => stage.UserRestores == 1 && Normal(), "The emergency way back left a trace.");
                await Task.Delay(1500);
                Must(Normal() && !stage.Session.Ready, "The Dock took over again after the emergency way back.");
                Console.WriteLine("  PASS emergency way back, setting is off");
            }

            using (var owner = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--desktop-taskbar-owner") { UseShellExecute = false })!)
            {
                await Until(Hidden, "The second process did not take over.");
                await Task.Delay(1500);
                owner.Kill();
                await Until(Normal, "A crash of NexShell left the taskbar hidden.");
                Console.WriteLine("  PASS a crash of the app gives everything back");
            }

            // App and guard die together and the record is unreadable, as after a power cut.
            string journal = TaskbarGuard.Journal, aside = journal + ".broken";
            bool hadAside = File.Exists(aside);
            foreach (var (name, damage) in new (string, Func<byte[], byte[]>)[]
                { ("zeros", good => new byte[good.Length]), ("half", good => good[..(good.Length / 2)]), ("empty", _ => []) })
            {
                using (var owner = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--desktop-taskbar-owner") { UseShellExecute = false })!)
                {
                    await Until(Hidden, "The replacement did not start after a damaged record.");
                    await Task.Delay(1500);
                    foreach (var guard in Guards().Where(process => process.Id != owner.Id && !others.Contains(process.Id))) { guard.Kill(); guard.WaitForExit(); }
                    owner.Kill();
                    owner.WaitForExit();
                }
                Must(Hidden() && File.Exists(journal), "The probe did not leave a hidden taskbar behind.");
                File.WriteAllBytes(journal, damage(File.ReadAllBytes(journal)));
                Must(await Task.Run(TaskbarGuard.RestoreManually), "A damaged record kept the taskbar.");
                await Until(Normal, "A damaged record left the taskbar hidden.");
                Must(!File.Exists(journal) && File.Exists(aside), "The damaged record was not put aside.");
                // Now without a way back in between: the next start has to cope alone.
                File.WriteAllBytes(journal, new byte[40]);
                Console.WriteLine($"  PASS damaged record ({name})");
            }
            using (var owner = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--desktop-taskbar-owner") { UseShellExecute = false })!)
            {
                await Until(Hidden, "A damaged record blocked the replacement.");
                await Task.Delay(1500);
                owner.Kill();
                await Until(() => Normal() && !File.Exists(journal), "The taskbar did not return.");
            }
            if (!hadAside) File.Delete(aside);
        }
        finally
        {
            bool restored = await Task.Run(TaskbarGuard.RestoreManually);
            for (int wait = 0; wait < 30 && !Normal(); wait++) await Task.Delay(100); // Windows recalculates the work area.
            Console.WriteLine($"  Final state restored: {restored && Normal()}");
        }
        Must(Normal(), "The taskbar state differs from before.");
        Console.WriteLine("PASS: permanent taskbar replacement.");

        bool Hidden() => !Taskbars().Any(IsWindowVisible);
        bool Normal() => Taskbars().All(IsWindowVisible) && WindowsTaskbar.AutoHide == autoHide &&
            NativeWindows.GetDisplays().Select(display => display.WorkArea).SequenceEqual(before.Select(display => display.WorkArea));
        static bool Reserved(out int height)
        {
            var heights = NativeWindows.GetDisplays().Select(display => Area(display).Y + Area(display).Height - display.WorkArea.Y - display.WorkArea.Height).ToArray();
            height = heights.Max();
            return heights.All(value => value >= 40);
        }
        void Picture(string name)
        {
            if (pictures is null) return;
            Directory.CreateDirectory(pictures);
            foreach (var display in NativeWindows.GetDisplays())
            {
                var area = Area(display);
                using var bitmap = new System.Drawing.Bitmap(area.Width, area.Height);
                using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
                    graphics.CopyFromScreen(area.X, area.Y, 0, 0, bitmap.Size);
                bitmap.Save(Path.Combine(pictures, $"{name}-{(display.Primary ? 1 : 2)}.png"));
            }
        }
    }

    private static PixelRect Area(Display display) => display.Bounds ?? display.WorkArea;
    private static DockWindow[] Docks(Application app) => app.Windows.OfType<DockWindow>().Where(window => window.IsVisible).ToArray();
    private static void Must(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    // Children of this probe only. Another NexShell may be running.
    private static Process[] Guards() => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Environment.ProcessPath!))
        .Where(process => process.Id != Environment.ProcessId && process.MainModule?.FileName == Environment.ProcessPath).ToArray();

    private static nint[] Taskbars()
    {
        var result = new List<nint>();
        foreach (string type in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
            for (nint window = FindWindowExW(0, 0, type, null); window != 0; window = FindWindowExW(0, window, type, null)) result.Add(window);
        return result.ToArray();
    }

    private static void Escape()
    {
        keybd_event(0x1B, 0, 0, 0);
        keybd_event(0x1B, 0, 2, 0);
    }

    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint window, int command);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindowW(string type, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindowExW(nint parent, nint after, string type, string? title);
}
