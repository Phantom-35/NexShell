using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    /// <summary>A second process that reserves the strip and then gets killed.</summary>
    public static int RunMenuBarOwner(Application app)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
        using var dock = MenuBarDock(out _);
        using var bar = new MenuBarWorkspace(dock, new OutputAudio(), () => { }, () => { }, (_, _) => { }, reserve: true) { Entries = () => [] };
        bar.Update(new AppSettings { MenuBar = true, ShowDock = false }, NativeWindows.GetDisplays(), animate: false);
        var limit = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        limit.Tick += (_, _) => app.Shutdown();
        limit.Start();
        return app.Run();
    }

    private static DockWorkspace MenuBarDock(out List<string> reports)
    {
        var said = reports = [];
        return new DockWorkspace(Path.Combine(Path.GetTempPath(), "NexShell-QA", Guid.NewGuid().ToString("N")), new OutputAudio(),
            () => { }, () => { }, () => { }, _ => { }, (text, _) => said.Add(text));
    }

    /// <summary>The bar never keeps a title bar out of reach, whatever place or size a window asks for.</summary>
    private static async Task TitleBars(string? folder)
    {
        static void Require(bool right, string wrong) { if (!right) throw new InvalidOperationException(wrong); }
        var display = NativeWindows.GetDisplays().First(item => item.Primary);
        var (bounds, work) = (display.Bounds!.Value, display.WorkArea);
        async Task Opens(string what, Window window, bool stays = false, Action<nint>? prepare = null)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            (window.Title, window.ShowInTaskbar, window.Topmost) = ("NexShell QA", false, true);
            try
            {
                window.Show();
                nint handle = new WindowInteropHelper(window).Handle;
                prepare?.Invoke(handle);
                var asked = CaptionWindows.Place(handle)!.Value.Bounds;
                await Task.Delay(900);
                var got = CaptionWindows.Place(handle)!.Value.Bounds;
                Require(stays ? got == asked : got.Y >= work.Y && got.Y + got.Height <= Math.Max(work.Y + work.Height, work.Y + asked.Height) && got.Height <= work.Height,
                    $"{what}: asked for {asked}, got {got}, free is {work}.");
            }
            finally { window.Close(); }
        }
        await Opens("Behind the bar", new Window { Width = 500, Height = 300 }, prepare: handle => CaptionWindows.Move(handle, new(bounds.X + 300, bounds.Y, 500, 300), false));
        await Opens("Taller than the display", new Window { Width = 500, Height = 300 }, prepare: handle => CaptionWindows.Move(handle, new(bounds.X + 300, bounds.Y - 60, 500, bounds.Height + 100), false));
        await Opens("Below the bar", new Window { Width = 500, Height = 300 }, stays: true, prepare: handle => CaptionWindows.Move(handle, new(bounds.X + 300, work.Y + 50, 500, 300), false));
        await Opens("Full screen", new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize }, stays: true, prepare: handle => CaptionWindows.Move(handle, bounds, false));

        var settings = new SettingsWindow(preview: true) { Height = 2000, DockSpace = 84, ShowActivated = false, Topmost = true };
        try
        {
            settings.Show();
            nint handle = new WindowInteropHelper(settings).Handle;
            var place = CaptionWindows.Place(handle)!.Value.Bounds;
            Require(place.Y >= work.Y && place.Y + place.Height <= work.Y + work.Height, $"The settings do not fit: {place} in {work}.");
            // A laptop with 1920 × 1080 at 150 %, and a very small one.
            foreach (var room in new PixelRect[] { new(work.X, work.Y, 1280, 692), new(work.X, work.Y, 1024, 560) })
            {
                settings.FitInto(room);
                await Task.Delay(500);
                place = CaptionWindows.Place(handle)!.Value.Bounds;
                Require(place.Y >= room.Y && place.Y + place.Height <= room.Y + room.Height && place.Width <= room.Width, $"The settings do not fit: {place} in {room}.");
                if (folder is not null) SaveScreen(settings, Path.Combine(folder, $"settings-{room.Height}.png"));
            }
        }
        finally { settings.Close(); }
        Console.WriteLine("PASS title bars stay below the bar: remembered place, oversized window, full screen untouched, settings on a small display.");
    }

    public static int RunMenuBar(Application app, string? folder) => Run(app, async () =>
    {
        _ = SetProcessDpiAwarenessContext(-4);
        if (folder is not null) Directory.CreateDirectory(folder);
        Ui.Apply(app.Resources, UiLanguage.German);
        var before = NativeWindows.GetDisplays();
        var primary = before.First(item => item.Primary);
        var behind = new Window { Title = "NexShell QA — menu bar", Content = new CaptureWallpaper(), WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true };
        var guest = new Window { Title = "NexShell QA", Width = 700, Height = 420, ShowInTaskbar = false, Background = System.Windows.Media.Brushes.White };
        var island = new NotchWindow();
        string profile = Path.Combine(Path.GetTempPath(), "NexShell-QA", Guid.NewGuid().ToString("N"));
        using var gaming = new GamingWorkspace(island.Dispatcher, _ => { });
        using var privacy = new PrivacyWorkspace(island.Dispatcher, profile);
        using var widgets = new WidgetWorkspace(profile, _ => { }, (_, _) => { });
        using var productivity = new ProductivityWorkspace(profile, (_, _) => { });
        var effects = new List<SessionAction>();
        var dock = MenuBarDock(out var reports);
        MenuBarWorkspace? bar = null;
        try
        {
            behind.Show();
            behind.WindowState = WindowState.Maximized;
            guest.Owner = island.Owner = behind;
            guest.Show();
            nint guestHandle = new WindowInteropHelper(guest).Handle;
            TrackedWindow Tracked(nint handle, string title, bool active) => new(handle, (uint)Environment.ProcessId, title, null, null, "Editor", active, false);
            PixelRect? covered = null;
            var entries = new[] { new DockEntry("app:QA", "Editor", null, true, null, [Tracked(guestHandle, "Notizen", true), Tracked(0, "Einkaufsliste", false)]) };
            bar = new MenuBarWorkspace(dock, new OutputAudio(), () => { }, () => { }, (text, _) => reports.Add(text), reserve: true)
            {
                Entries = () => entries, Fullscreen = () => covered, Created = window => window.Owner = behind, Available = _ => true, Account = "NexShell QA",
                Execute = action => { effects.Add(action); return true; },
                Recent = () => [new("Angebot.pdf", ""), new("Urlaub 2026", ""), new("Tabelle.xlsx", "")]
            };
            foreach (var mode in new[] { AppearanceMode.Dark, AppearanceMode.Light })
            {
                string theme = mode == AppearanceMode.Dark ? "dark" : "light";
                var settings = new AppSettings { MenuBar = true, ShowDock = true, Theme = mode, WindowButtons = true };
                new Theme(app.Resources).Apply(settings, mode == AppearanceMode.Dark, "#0078D4");
                dock.Update(settings with { ShowDock = false }, primary, true, false, before);
                bar.Update(settings, before, animate: false);
                await Task.Delay(900);
                var now = NativeWindows.GetDisplays();
                bar.Update(settings, now, animate: false);
                var shown = now.First(item => item.Primary);
                var song = new MediaItem(1, "qa", "Abendlicht", "NexShell QA", null, null, Playback.Playing,
                    MediaControls.Play | MediaControls.Pause | MediaControls.Previous | MediaControls.Next, null);
                void PresentIsland(bool open, MediaItem? media) => island.Update(MenuBarWorkspace.Island(settings, shown)!, MenuBarWorkspace.Island(settings), false,
                    new(open, false, media, null), [], _ => "NexShell QA", null, null, null, null, gaming, privacy, widgets, productivity, null);
                PresentIsland(false, null);
                await Task.Delay(300);
                foreach (var strip in bar.Bars)
                {
                    var display = now.Single(item => item.Id == strip.Display!.Id);
                    var bounds = display.Bounds!.Value;
                    int height = (int)Math.Round(MenuBarWindow.BarHeight * strip.ScreenScale);
                    Require(GetWindowRect(strip.Handle, out var place) && place.Left == bounds.X && place.Top == bounds.Y &&
                        place.Right - place.Left == bounds.Width && place.Bottom - place.Top == height, "The bar does not cover the upper edge of its display.");
                    Require(display.WorkArea.Y >= bounds.Y + height, $"Maximized windows would begin under the bar: {display.WorkArea.Y}.");
                }
                Require(bar.Bars.Count() == before.Count, "A display has no bar.");
                var main = bar.Bars.Single(strip => strip.Display!.Primary);
                nint islandHandle = new WindowInteropHelper(island).Handle;
                Require(InFront(islandHandle, main.Handle), "The Island is behind the bar.");
                int left = shown.Bounds!.Value.X, top = shown.Bounds!.Value.Y, width = shown.Bounds!.Value.Width;
                Save($"bar-{theme}", new(left, top, width, 90));

                foreach (int size in new[] { 80, 90, 105, 110, 125, 100 })
                {
                    settings = settings with { NotchScale = size };
                    PresentIsland(false, song);
                    await Task.Delay(250);
                    var surface = (FrameworkElement)island.FindName("Surface");
                    double over = surface.PointToScreen(new Point()).Y - top, end = surface.PointToScreen(new Point(0, surface.ActualHeight)).Y - top;
                    double room = Math.Round(MenuBarWindow.BarHeight * main.ScreenScale);
                    Require(Math.Abs(over) < .6 && end <= room + .5 && end > room - 2, $"At {size} % the Island goes from {over:0.0} to {end:0.0} in a bar of {room}.");
                    if (size == 105) Save($"island-music-105-{theme}", new(left + width / 2 - 330, top, 660, 90));
                }
                if (mode == AppearanceMode.Dark)
                    foreach (bool? step in new bool?[] { null, false, true })
                    {
                        // The first round only waits for programs and pictures to load.
                        bool moving = step == true;
                        // Music plays for hours, so its small wave must stay cheap.
                        island.Update(MenuBarWorkspace.Island(settings, shown)!, MenuBarWorkspace.Island(settings), moving,
                            new(false, false, song, null), [], _ => "NexShell QA", null, null, null, null, gaming, privacy, widgets, productivity, null);
                        await Task.Delay(700);
                        using var self = System.Diagnostics.Process.GetCurrentProcess();
                        double share = 100;
                        // Four seconds vary by a few percent with what else the computer does. A real cost shows up twice.
                        for (int round = 0; round < 2 && share >= 12; round++)
                        {
                            self.Refresh();
                            var spent = self.TotalProcessorTime;
                            await Task.Delay(4000);
                            self.Refresh();
                            share = Math.Min(share, (self.TotalProcessorTime - spent).TotalMilliseconds / 40);
                        }
                        if (step is not null) Console.WriteLine($"Music {(moving ? "with" : "without")} the wave: {share:0.0} % of one core");
                        Require(step is null || share < 12, "The Island costs too much while music plays.");

                    }
                // The measured values of a game: every sign stays whole, on one line and inside the Island.
                foreach (var chosen in new[] { new GamingOptions().Compact, GamingMetric.Cpu | GamingMetric.Ram | GamingMetric.Vram })
                {
                    gaming.Update(new() { Monitor = true, Compact = chosen }, island: true);
                    if (!gaming.Active) gaming.ToggleGaming();
                    for (int i = 0; gaming.Latest?.Cpu.Usage is null && i < 80; i++) await Task.Delay(50);
                    foreach (bool covers in new[] { false, true })
                    {
                        island.BarCovered = covers;
                        PresentIsland(false, null);
                        await Task.Delay(350);
                        island.PaintGaming(gaming);
                        await Task.Delay(50);
                        var shape = (FrameworkElement)island.FindName("Surface");
                        var cells = ((System.Windows.Controls.Panel)island.FindName("GamingValues")).Children.OfType<FrameworkElement>().Where(cell => cell.IsVisible).ToArray();
                        Require(cells.Length > 0, "The Island shows nothing while it measures.");
                        Require(((FrameworkElement)island.FindName("CompactTime")).IsVisible == covers, "The clock is doubled or missing.");
                        double edge = 0;
                        foreach (var cell in cells)
                        {
                            var spot = cell.TransformToAncestor(shape).TransformBounds(new Rect(cell.RenderSize));
                            Require(spot.Left >= edge && spot.Right <= shape.ActualWidth - 8 && cell.ActualHeight < 24 && cell.DesiredSize.Width <= cell.ActualWidth + cell.Margin.Left + 1,
                                $"A value of the game is cut or wrapped: {spot} in {shape.ActualWidth:0}.");
                            edge = spot.Right;
                        }
                        if (chosen == new GamingOptions().Compact) Save($"island-gaming{(covers ? "-covered" : "")}-{theme}", new(left + width / 2 - 330, top, 660, 90));
                    }
                }
                island.BarCovered = false;
                gaming.ToggleGaming();
                if (mode == AppearanceMode.Dark)
                {
                    // Of the own windows only the settings appear among the programs, and only while they are open.
                    using var tracker = new WindowTracker();
                    var own = new Window { Title = "NexShell", Width = 300, Height = 200, ShowActivated = false };
                    own.Show();
                    nint handle = new WindowInteropHelper(own).Handle;
                    Require(tracker.Capture().Windows.All(window => window.ProcessId != (uint)Environment.ProcessId), "An own window appears without being asked for.");
                    tracker.Own = handle;
                    Require(tracker.Capture().Windows.Count(window => window.ProcessId == (uint)Environment.ProcessId) == 1, "The settings are missing among the programs.");
                    own.Close();
                    Require(tracker.Capture().Windows.All(window => window.ProcessId != (uint)Environment.ProcessId), "The settings stay after closing.");
                }
                PresentIsland(false, song);
                Save($"island-music-{theme}", new(left + width / 2 - 330, top, 660, 90));
                PresentIsland(true, null);
                HoldOpen(island);
                await Task.Delay(300);
                Save($"island-open-{theme}", new(left + width / 2 - 330, top, 660, 520));
                PresentIsland(false, null);

                covered = shown.Bounds;
                bar.Update(settings, now, animate: false);
                Require(!main.IsVisible && NativeWindows.GetDisplays().SequenceEqual(now), "The bar stayed over a full-screen window or gave up its space.");
                bar.Peek(true);
                Require(main.IsVisible, "The bar did not come back at the edge.");
                covered = null;
                bar.Peek(false);
                await Task.Delay(200);
                Require(main.IsVisible && InFront(islandHandle, main.Handle), "The bar did not return behind the Island.");

                foreach (var (menu, name) in new[] { (BarMenu.Logo, "logo"), (BarMenu.App, "app"), (BarMenu.Window, "window"),
                    (BarMenu.Arrange, "arrange"), (BarMenu.Status, "status") })
                {
                    Press(main, menu);
                    await Task.Delay(250);
                    HoldOpen(bar.Panel!);
                    Require(bar.Panel!.IsOpen && GetWindowRect(bar.Panel.Handle, out var panel) && panel.Top > top + 30 && panel.Left >= left && panel.Right <= left + width,
                        $"The menu {name} is not under the bar.");
                    if (menu != BarMenu.Status)
                    {
                        var row = Descendants<Button>(bar.Panel!).Where(button => button.IsEnabled).ElementAt(1);
                        row.Focus();
                        FocusCue.Current.ShowForKeyboard(true);
                        await Task.Delay(60);
                        Require(!row.IsKeyboardFocused || Descendants<TextBlock>(row).All(text => text.Foreground is System.Windows.Media.SolidColorBrush { Color: var ink } && ink == System.Windows.Media.Colors.White), $"The lit row of {name} has no white text.");
                    }
                    _ = GetWindowRect(bar.Panel.Handle, out var sheet);
                    Save($"menu-{name}-{theme}", menu == BarMenu.Status ? new(left + width - 460, top, 460, 660) : new(left, top, 760, Math.Max(200, sheet.Bottom - top + 30)));
                }
                Click(Descendants<Button>(bar.Panel!).Single(button => AutomationProperties.GetName(button) == Ui.Text("Weitere Systemaktionen")));
                await Task.Delay(500);
                Save($"menu-more-{theme}", new(left + width - 460, top, 460, 660));
                Press(main, BarMenu.Status);
                Require(!bar.Panel!.IsOpen, "The second press did not close the menu.");
                Press(main, BarMenu.Logo);
                await Pick("Programm sofort beenden …");
                await Pick("Editor");
                await Task.Delay(250);
                Save($"menu-end-{theme}", Middle());
                await Pick("Abbrechen");
                Require(!bar.Panel.IsOpen, "Cancel did not close the question.");
                Press(main, BarMenu.Logo);
                await Pick("Zuletzt benutzt");
                await Task.Delay(250);
                Require(Descendants<Button>(bar.Panel).Any(button => button.IsVisible && AutomationProperties.GetName(button) == "Angebot.pdf") &&
                    Descendants<Button>(bar.Panel).Any(button => button.IsVisible && AutomationProperties.GetName(button) == "Zuletzt benutzt"), "The submenu does not stand beside its menu.");
                Save($"menu-recent-{theme}", new(left, top, 760, 420));
                await Pick("Herunterfahren …");
                Require(effects.Count == 0, "Shut down did not ask first.");
                Require(bar.Panel.Rows is { Question: true } asked && asked.ActualWidth is >= 312 and < 400 && asked.ActualHeight < 330,
                    $"The sheet kept the size of the menu before: {bar.Panel.Rows?.ActualWidth} x {bar.Panel.Rows?.ActualHeight}.");
                await Task.Delay(250);
                _ = GetWindowRect(bar.Panel.Handle, out var card);
                Require(Math.Abs((card.Left + card.Right) / 2 - (left + width / 2)) <= 2, "The question does not stand in the middle.");
                Save($"menu-ask-{theme}", Middle());
                await Pick("Herunterfahren");
                await Task.Delay(150);
                Require(effects.SequenceEqual([SessionAction.ShutDown]) && !bar.Panel.IsOpen, "Shut down did not run exactly once.");
                effects.Clear();

                // Letters and arrows work like in any menu, and a held key never answers a question.
                Press(main, BarMenu.Logo);
                // On a row with a submenu the arrow goes inside and back, on any other row to the next menu.
                Letter("z");
                Send(Key.Right);
                Send(Key.Left);
                Require(bar.Panel!.Rows!.Children.OfType<Button>().Any(button => button.IsKeyboardFocused && AutomationProperties.GetName(button) == "Zuletzt benutzt"),
                    "The arrows did not enter and leave the submenu.");
                Letter("s");
                Send(Key.Right);
                Require(bar.Panel.Rows is { } next && next.Children.OfType<Button>().All(button => AutomationProperties.GetName(button) != "Zuletzt benutzt"),
                    "The right arrow did not open the next menu.");
                Send(Key.Left);
                Require(bar.Panel.Rows!.Children.OfType<Button>().Any(button => AutomationProperties.GetName(button) == "Zuletzt benutzt"), "The left arrow did not come back.");
                await Pick("Herunterfahren …");
                Send(Key.Right);
                Require(bar.Panel.IsOpen && bar.Panel.Rows is { Question: true } && effects.Count == 0, "An arrow left the question.");
                Press(main, BarMenu.Logo);

                Int32Rect Middle()
                {
                    _ = GetWindowRect(bar.Panel!.Handle, out var sheet);
                    return new(sheet.Left - 60, sheet.Top - 40, sheet.Right - sheet.Left + 120, sheet.Bottom - sheet.Top + 80);
                }

                void Letter(string text)
                {
                    var typed = new TextCompositionEventArgs(Keyboard.PrimaryDevice, new TextComposition(InputManager.Current, bar.Panel!, text))
                        { RoutedEvent = UIElement.PreviewTextInputEvent };
                    bar.Panel!.RaiseEvent(typed);
                    Require(typed.Handled, $"The menu ignored the letter {text}.");
                }

                void Send(Key key) => bar.Panel!.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(bar.Panel)!, 0, key)
                    { RoutedEvent = Keyboard.PreviewKeyDownEvent });

                Press(main, BarMenu.Arrange);
                await Pick("Linke Hälfte");
                await Task.Delay(300);
                _ = GetWindowRect(guestHandle, out var half);
                Require(half.Top >= shown.WorkArea.Y - 1 && Math.Abs(half.Right - half.Left - width / 2) < 40, $"The window was not arranged under the bar: {half.Top}, {half.Right - half.Left}.");
            }
            await TitleBars(folder);
            dock.Update(new AppSettings { MenuBar = true }, primary, true, false, before);
            await Task.Delay(300);
            var capsule = app.Windows.OfType<DockWindow>().Select(window => (Border)window.FindName("StatusSurface")).ToArray();
            Require(capsule.Length > 0 && capsule.All(item => item.IsVisible), "The Dock lost its capsule without the bar.");
            dock.UseMenuBar(true);
            await Task.Delay(200);
            Require(capsule.All(item => !item.IsVisible), "The capsule stayed beside the Dock although the bar shows the same.");
            Require(reports.Count == 0, "A step reported a problem: " + string.Join(" ", reports));
            bar.Dispose();
            bar = null;
            await Task.Delay(700);
            Require(NativeWindows.GetDisplays().Select(item => item.WorkArea).SequenceEqual(before.Select(item => item.WorkArea)), "Closing the bar did not return its space.");
            Console.WriteLine($"PASS menu bar on {before.Count} displays: strip, reserved space, Island in front, menus, shut down once, arrangement, no second capsule, space returned.");

            using var owner = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--desktop-menubar-owner") { UseShellExecute = false })!;
            try
            {
                await Until(() => NativeWindows.GetDisplays().First(item => item.Primary).WorkArea.Y > primary.WorkArea.Y, 8000, "The second process did not reserve its strip.");
            }
            finally { owner.Kill(); }
            await Until(() => NativeWindows.GetDisplays().First(item => item.Primary).WorkArea == primary.WorkArea, 8000, "Windows kept the strip of a killed process.");
            Console.WriteLine("PASS Windows returns the strip after a crash.");

            async Task Pick(string text, bool partial = false)
            {
                await Task.Delay(60);
                HoldOpen(bar!.Panel!);
                Click(Descendants<Button>(bar.Panel!).Single(button => AutomationProperties.GetName(button) is var name && (partial ? name.Contains(text) : name == text)));
                await Task.Delay(120);
            }
        }
        finally
        {
            bar?.Dispose();
            dock.Dispose();
            island.Close();
            guest.Close();
            behind.Close();
            if (Directory.Exists(profile)) Directory.Delete(profile, true);
        }

        void Save(string name, Int32Rect area)
        {
            if (folder is null || CopyScreen(area.X, area.Y, area.Width, area.Height) is not { } image) return;
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var output = File.Create(Path.Combine(folder, name + ".png"));
            encoder.Save(output);
        }

        static void Require(bool passed, string message)
        {
            if (!passed) throw new InvalidOperationException(message);
        }

        static void Press(MenuBarWindow bar, BarMenu menu) => Click((Button)bar.FindName(menu + "Button"));

        static async Task Until(Func<bool> done, int limit, string message)
        {
            for (var clock = Stopwatch.StartNew(); !done(); await Task.Delay(100))
                if (clock.ElapsedMilliseconds > limit) throw new InvalidOperationException(message);
        }

        static bool InFront(nint first, nint second)
        {
            for (nint next = first; next != 0; next = NextWindow(next, 2)) if (next == second) return true;
            return false;
        }
    });

    [DllImport("user32.dll", EntryPoint = "GetWindow")] private static extern nint NextWindow(nint window, uint command);
}
