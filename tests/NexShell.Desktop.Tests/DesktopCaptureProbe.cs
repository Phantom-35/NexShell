using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

// Screenshots of the overlays as the desktop compositor shows them. The glass is a separate native
// composition window below the WPF window, so only a screen copy contains the real material.
internal static partial class DesktopPreviewProbe
{
    private const int CaptureMargin = 40;
    private static readonly string[] CaptureGroups = ["all", "start", "control", "island", "dock", "warm", "phone"];

    public static int RunCapture(Application app, string destination, string group)
    {
        if (!CaptureGroups.Contains(group))
        {
            Console.Error.WriteLine($"Unknown group '{group}'. Use {string.Join(" | ", CaptureGroups)}.");
            return 2;
        }
        // Match the application manifest, so bounds and screen pixels share one coordinate system.
        _ = SetProcessDpiAwarenessContext(-4);
        return Run(app, () => CaptureDesktop(app, Path.GetFullPath(destination), group));
    }

    private static async Task CaptureDesktop(Application app, string destination, string group)
    {
        var watch = Stopwatch.StartNew();
        Directory.CreateDirectory(destination);
        string profile = Path.Combine(Path.GetTempPath(), "NexShell-QA", Guid.NewGuid().ToString("N"));
        int saved = 0, skipped = 0;
        bool cursorRead = GetCursorPos(out var cursor);
        try { await CaptureViews(); }
        finally
        {
            if (cursorRead) SetCursorPos(cursor.X, cursor.Y);
            try { if (Directory.Exists(profile)) Directory.Delete(profile, recursive: true); }
            catch (IOException) { }
        }
        Console.WriteLine($"Captured {saved}, skipped {skipped}, {watch.Elapsed.TotalSeconds:F1} s, {destination}");
        if (saved == 0) throw new InvalidOperationException("No view was captured.");

        async Task CaptureViews()
        {
            Ui.Apply(app.Resources, UiLanguage.German);
            var display = NativeWindows.GetDisplays().First(item => item.Primary);
            using var shell = new ShellApps();
            var icons = new DockIcons(shell);
            var catalog = CaptureCatalog();
            foreach (var program in catalog) await icons.Get(program.Key, program.Executable);
            var entries = catalog.Take(7).Select((program, index) => new DockEntry(program.Key, program.Name, program.Executable,
                true, program.Key, index is 1 or 3
                    ? [new TrackedWindow(0, 0, program.Name, null, program.Executable, program.Name, index == 1, false)]
                    : [])).ToArray();
            string[] startPins = catalog.Skip(3).Take(8).Select(program => program.Key).ToArray();

            var scene = new CaptureWallpaper { Warm = group == "warm" };
            var behind = new Window
            {
                Title = "NexShell QA — synthetic wallpaper", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false, Topmost = true, WindowStartupLocation = WindowStartupLocation.Manual,
                Left = 0, Top = 0, Content = scene
            };
            var dock = new DockWindow(new OutputAudio());
            var island = new NotchWindow();
            using var gaming = new GamingWorkspace(island.Dispatcher, _ => { });
            using var privacy = new PrivacyWorkspace(island.Dispatcher, profile);
            using var widgets = new WidgetWorkspace(profile, _ => { }, (_, _) => { });
            using var productivity = new ProductivityWorkspace(profile, (_, _) => { });
            var baseSettings = new AppSettings
            {
                DockPreviews = false, DockAutoHide = false, StartPins = startPins,
                Privacy = new() { Indicators = true, Camera = true },
                // Paused: the probe must never read what is on the user's clipboard.
                Productivity = new() { Clipboard = true, ClipboardPaused = true, Reminders = false }
            };
            var settings = baseSettings;
            CaptureModes? modes = null;
            NotchPresentation presentation = new(false, false, null, null);
            try
            {
                behind.Show();
                behind.WindowState = WindowState.Maximized;
                // Park the pointer so that no tile shows an accidental hover state.
                SetCursorPos(2, GetSystemMetrics(1) / 2);
                dock.Owner = behind;
                island.Owner = behind;
                widgets.Update(settings.Widgets, open: true);
                productivity.Update(settings);
                privacy.Update(settings.Privacy);
                island.ModuleLayoutChanged += () => PresentIsland();

                foreach (var mode in new[] { AppearanceMode.Dark, AppearanceMode.Light })
                {
                    string theme = mode == AppearanceMode.Dark ? "dark" : "light";
                    settings = baseSettings with { Theme = mode };
                    new Theme(app.Resources).Apply(settings, mode == AppearanceMode.Dark, "#0078D4");
                    if (group is "all" or "dock" or "start" or "control") await DockViews(theme);
                    if (group is "all" or "island") await IslandViews(theme);
                    if (group is "phone") await PhoneViews(theme);
                    if (group is "all" or "warm") await WarmViews(theme);
                }
            }
            finally
            {
                if (!dock.IsClosing) dock.Close();
                island.Close();
                behind.Close();
            }

            async Task DockViews(string theme)
            {
                dock.Update(display, settings, entries, animate: false, fullscreen: false, icons, reloadIcons: false);
                await Task.Delay(250);
                var surface = (FrameworkElement)dock.FindName("Row");
                var panel = (Border)dock.FindName("InlinePanel");
                var items = (Panel)dock.FindName("Row");
                if (group is "all" or "dock") await Shot($"dock-{theme}", dock, surface);
                if (group is "all" or "dock") await StatusViews(theme, surface);
                if (group is "all" or "start") await StartViews(theme, surface, panel, items);
                if (group is "all" or "control") await ControlViews(theme, surface, panel, items);
                dock.DismissPanel();
            }

            // A busy dark photo is the hardest ground for glass. The pointer rests on both ends of a Dock that is
            // not at its original size, where the tiles that move aside once were cut off.
            async Task WarmViews(string theme)
            {
                scene.Warm = true;
                scene.InvalidateVisual();
                var row = (FrameworkElement)dock.FindName("Row");
                var line = (Panel)dock.FindName("Items");
                foreach (int scale in new[] { 105, 100, 130 })
                {
                    dock.Update(display, settings with { DockScale = scale }, entries, animate: true, fullscreen: false, icons, reloadIcons: false);
                    await Task.Delay(400);
                    if (scale == 105) await Shot($"warm-dock-{theme}", dock, row);
                    foreach (int index in new[] { 0, 2, line.Children.Count - 1 })
                    {
                        var tile = (FrameworkElement)line.Children[index];
                        var spot = tile.PointToScreen(new Point(tile.ActualWidth / 2, tile.ActualHeight / 2));
                        SetCursorPos((int)spot.X, (int)spot.Y);
                        await Task.Delay(450);
                        if (LayoutInformation.GetLayoutClip(line) is not null || line.Children.OfType<Button>().Any(child => LayoutInformation.GetLayoutClip(child) is not null)) throw new InvalidOperationException($"The Dock cuts its tiles at {scale} %.");
                        var bar = ScreenBounds((FrameworkElement)dock.FindName("Surface"));
                        foreach (FrameworkElement child in line.Children)
                            if (child is Button { Content: FrameworkElement picture } && child.IsVisible && ScreenBounds(picture) is var place &&
                                (place.Left < bar.Left || place.Right > bar.Right)) throw new InvalidOperationException($"A tile leaves the Dock at {scale} %.");
                        if (scale == 105) await Shot($"warm-hover{index}-{theme}", dock, row);
                    }
                    // A starting program stays large below the pointer. Everything sinks back when the pointer leaves, in any order of events.
                    var starting = (Button)line.Children[2];
                    var pose = ((TransformGroup)((Panel)starting.Content).Children[0].RenderTransform).Children.OfType<ScaleTransform>().Single();
                    var target = starting.PointToScreen(new Point(starting.ActualWidth / 2, starting.ActualHeight / 2));
                    SetCursorPos((int)target.X, (int)target.Y);
                    await Task.Delay(450);
                    foreach (var entry in entries) dock.BeginLaunch(entry.Key);
                    await Task.Delay(300);
                    if (pose.ScaleX < 1.2) throw new InvalidOperationException($"A starting program lost its size below the pointer at {scale} %.");
                    SetCursorPos(2, GetSystemMetrics(1) / 2);
                    await Task.Delay(700);
                    if (pose.ScaleX != 1) throw new InvalidOperationException($"A tile stayed large without the pointer at {scale} %.");
                    foreach (var entry in entries) dock.FinishLaunch(entry.Key);
                    await Task.Delay(200);
                }
                if (group == "warm")
                {
                    dock.Update(display, settings, entries, animate: false, fullscreen: false, icons, reloadIcons: false);
                    await StartViews(theme, row, (Border)dock.FindName("InlinePanel"), (Panel)dock.FindName("Row"));
                    await ControlViews(theme, row, (Border)dock.FindName("InlinePanel"), (Panel)dock.FindName("Row"));
                    dock.DismissPanel();
                }
                scene.Warm = group == "warm";
                scene.InvalidateVisual();
            }

            // The replacement Dock with every status item, at the sizes people really set.
            async Task StatusViews(string theme, FrameworkElement surface)
            {
                using var status = new SystemStatus(new OutputAudio());
                foreach (int scale in new[] { 100, 105, 130 })
                {
                    var full = settings with { ReplaceTaskbar = true, DockScale = scale, Customization = settings.Customization with
                        { Dock = settings.Customization.Dock with { ShowClock = true, ShowSystem = true, ShowTray = true } } };
                    dock.ReplacesTaskbar = true;
                    dock.SetSystem(status, [new("qa", "NexShell QA", ["Q:"], 1, 2)], new HashSet<nint>());
                    dock.SetMedia(new MediaItem(1, "qa", "Abendlicht", "NexShell QA", null, scale == 130 ? null : DrawCover(0),
                        scale == 105 ? Playback.Playing : Playback.Paused, MediaControls.Play | MediaControls.Pause, null));
                    dock.Update(display, full, entries, animate: false, fullscreen: false, icons, reloadIcons: false);
                    await Task.Delay(250);
                    await Shot($"dock-status-{scale}-{theme}", dock, surface);
                }
                dock.ReplacesTaskbar = false;
                dock.SetMedia(null);
                dock.SetSystem(null, [], new HashSet<nint>());
                dock.Update(display, settings, entries, animate: false, fullscreen: false, icons, reloadIcons: false);
                await Task.Delay(200);
            }

            async Task StartViews(string theme, FrameworkElement surface, Border panel, Panel items)
            {
                var launcher = new AppLibrary(_ => true, _ => false);
                launcher.SetSuggestions(catalog.Skip(12).Take(4).Select((program, index) => new LauncherSuggestion(program,
                    index % 2 == 0 ? LauncherReason.Time : LauncherReason.Habit)).ToArray(), personalized: true, canExclude: true);
                launcher.Update(catalog, entries, startPins, icons, "");
                if (!dock.PresentLibrary(launcher, overflow: false)) { Skip($"start-*-{theme}", "Start did not open"); return; }
                HoldOpen(dock);
                await Task.Delay(300);
                await Shot($"start-home-{theme}", dock, panel, surface);

                // Both ways of closing have to leave the grid as it was.
                var results = (ListBox)launcher.FindName("Results");
                int lines = results.Items.Count;
                if (Descendants<Button>(results).FirstOrDefault(button => AutomationProperties.GetName(button).StartsWith("Diagnose", StringComparison.Ordinal)) is { } folder)
                {
                    // One run with the movement and one without it.
                    FluidScroll.Animate = theme == "light";
                    Click(folder);
                    await Shot($"start-folder-{theme}", dock, panel, surface);
                    if (results.Items.Count != lines + 1) throw new InvalidOperationException("The folder did not open below its line.");
                    launcher.DismissFlyout();
                    await Task.Delay(300);
                    if (results.Items.Count != lines) throw new InvalidOperationException("Escape did not close the folder.");
                    FluidScroll.Animate = false;
                }
                else Skip($"start-folder-{theme}", "folder not found");

                launcher.Update(catalog, entries, startPins, icons, "", [catalog[^1].Key]);
                if (((Panel)launcher.FindName("Groups")).Children.OfType<ToggleButton>().LastOrDefault() is { } chip)
                {
                    chip.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    await Shot($"start-group-{theme}", dock, panel, surface);
                    ((ToggleButton)launcher.FindName("EveryApp")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                }
                launcher.Update(catalog, entries, startPins, icons, "");

                if (launcher.FindName("Query") is TextBox query)
                {
                    query.Text = "re";
                    await Shot($"start-search-{theme}", dock, panel, surface);
                    query.Clear();
                }
                else Skip($"start-search-{theme}", "search box not found");

                if (launcher.FindName("PowerButton") is Button power)
                {
                    Click(power);
                    await Shot($"start-power-{theme}", dock, panel, surface);
                    Click(Descendants<Button>(launcher).Single(button => AutomationProperties.GetName(button) == Ui.Text("Herunterfahren")));
                    await Shot($"start-ask-{theme}", dock, panel, surface);
                    launcher.DismissFlyout();
                    // With the menu bar the same actions stand in its first menu.
                    launcher.OffersPower = false;
                    await Shot($"start-bar-{theme}", dock, panel, surface);
                }
                else Skip($"start-power-{theme}", "power button not found");
                dock.DismissLibrary();
            }

            async Task ControlViews(string theme, FrameworkElement surface, Border panel, Panel items)
            {
                var quick = Descendants<Button>(items)
                    .FirstOrDefault(button => AutomationProperties.GetName(button) == Ui.Text("System-Schnellzugriffe"));
                if (quick is null) { Skip($"control-*-{theme}", "quick access button not found"); return; }
                dock.SetFocus(false);
                if (!await Open()) { Skip($"control-*-{theme}", "control center did not open"); return; }
                await Shot($"control-home-{theme}", dock, panel, surface);
                if (DetailButton(panel, "Bluetooth", true) is { } tile)
                {
                    var spot = tile.PointToScreen(new Point(tile.ActualWidth * .7, tile.ActualHeight / 2));
                    SetCursorPos((int)spot.X, (int)spot.Y);
                    await Task.Delay(350);
                    await Shot($"control-hover-{theme}", dock, panel, surface);
                    SetCursorPos(2, GetSystemMetrics(1) / 2);
                    await Task.Delay(100);
                }
                dock.SetFocus(true);
                dock.SetMedia(new MediaItem(1, "qa", "Abendlicht", "NexShell QA", null, DrawCover(0), Playback.Playing,
                    MediaControls.Play | MediaControls.Pause | MediaControls.Previous | MediaControls.Next, null));
                await Shot($"control-music-{theme}", dock, panel, surface);
                dock.SetMedia(null);

                foreach (var (file, label, radio) in new[]
                {
                    ("wifi", "WLAN", true), ("bluetooth", "Bluetooth", true),
                    ("energy", "Energie", false), ("accessibility", "Bedienhilfen", false),
                    ("display", "Anzeige", false), ("audio", "Audio-Ausgabe", false), ("more", "Weitere Systemaktionen", false)
                })
                {
                    string name = $"control-{file}-{theme}";
                    dock.DismissPanel();
                    if (!await Open() || DetailButton(panel, Ui.Text(label), radio) is not { } button)
                    {
                        Skip(name, $"no safe button for '{label}'");
                        continue;
                    }
                    Click(button);
                    // Monitor brightness answers slowly over DDC.
                    await Task.Delay(file == "display" ? 500 : 80);
                    await Shot(name, dock, panel, surface);
                }
                dock.DismissPanel();

                async Task<bool> Open()
                {
                    Click(quick);
                    HoldOpen(dock);
                    await Task.Delay(120);
                    return panel.IsVisible;
                }
            }

            Task IslandShot(string name) => Shot(name, island, (Border)island.FindName("Surface"));

            async Task PhoneViews(string theme)
            {
                presentation = new(false, false, null, null) { Expanded = true };
                PresentIsland();
                // Opening the view starts no server. That takes the button.
                using (var phone = new PhoneWorkspace(app.Dispatcher, profile, productivity, () => null))
                {
                    phone.Update(new(), island: true);
                    await Module($"island-phone-{theme}", () => island.ShowPhone(phone, productivity, () => { }));
                    // Windows has no rule for this test program, so NexShell asks first and opens nothing.
                    phone.StartPair();
                    await Until(() => !phone.Starting, "Phone Connect did not answer.", 10000);
                    if (phone.Running) phone.Stop();
                    else await Module($"island-phone-permit-{theme}", () => island.ShowPhone(phone, productivity, () => { }));
                    PhoneWorkspace.LoopbackName = "192.168.77.77";
                    try
                    {
                        phone.StartPair();
                        await Until(() => phone.Offer is not null, "No QR code.", 10000);
                        await Module($"island-phone-code-{theme}", () => island.ShowPhone(phone, productivity, () => { }));
                        var server = (NexShell.Phone.PhoneServer)typeof(PhoneWorkspace).GetField("_server", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(phone)!;
                        server.Pairing.RequestAccess(phone.Offer!.Token, "", "iPhone");
                        await Module($"island-phone-request-{theme}", () => island.ShowPhone(phone, productivity, () => { }));
                    }
                    finally { PhoneWorkspace.LoopbackName = null; }
                }
                if (group is "phone") island.Suspend();
            }

            async Task Module(string name, Action open)
            {
                try
                {
                    open();
                    PresentIsland();
                    await IslandShot(name);
                }
                catch (InvalidOperationException ex) { Skip(name, ex.Message); }
                finally
                {
                    island.DismissModule(restoreFocus: false);
                    PresentIsland();
                }
            }

            async Task IslandViews(string theme)
            {
                var surface = (Border)island.FindName("Surface");
                presentation = new(false, false, null, null);
                gaming.Update(new(), island: true);
                PresentIsland();
                await IslandShot($"island-compact-{theme}");
                presentation = presentation with { Expanded = true };
                PresentIsland();
                await IslandShot($"island-home-{theme}");
                modes = new CaptureModes(key => icons.Get(key, key));
                PresentIsland();
                await IslandShot($"island-modes-{theme}");
                island.ShowMode(modes.Profiles[0]);
                PresentIsland();
                await IslandShot($"island-setup-focus-{theme}");
                island.DismissModule(restoreFocus: false);
                island.ShowMode(modes.Profiles[1]);
                PresentIsland();
                await IslandShot($"island-setup-gaming-{theme}");
                island.DismissModule(restoreFocus: false);
                modes.Run(1);
                presentation = presentation with { Expanded = false };
                PresentIsland();
                await IslandShot($"island-compact-gaming-{theme}");
                presentation = presentation with { Expanded = true, Media = new MediaItem(2, "qa", "Abendlicht über dem Fjord", "NexShell QA", null, null,
                    Playback.Playing, MediaControls.Play | MediaControls.Pause | MediaControls.Previous | MediaControls.Next, null) };
                PresentIsland();
                await IslandShot($"island-run-gaming-{theme}");
                presentation = presentation with { Media = null };
                modes.Run(0);
                widgets.Start(FocusPhase.Focus, 1500);
                PresentIsland();
                await IslandShot($"island-run-focus-{theme}");
                widgets.Stop();
                modes = null;

                var timeline = new NexShell.Core.MediaTimeline(TimeSpan.Zero, TimeSpan.FromSeconds(214), TimeSpan.FromSeconds(83),
                    TimeSpan.Zero, TimeSpan.FromSeconds(214), DateTimeOffset.UtcNow, 1);
                presentation = presentation with
                {
                    Media = new MediaItem(1, "qa", "Abendlicht über dem Fjord", "NexShell QA", "Testaufnahmen", null, Playback.Playing,
                        MediaControls.Play | MediaControls.Pause | MediaControls.Previous | MediaControls.Next | MediaControls.Seek, timeline)
                };
                PresentIsland();
                await IslandShot($"island-media-{theme}");
                var plain = presentation.Media!;
                foreach (int motif in new[] { 0, 1 })
                {
                    presentation = presentation with { Expanded = true, Media = plain with { Cover = DrawCover(motif) } };
                    PresentIsland();
                    await Task.Delay(250);
                    await IslandShot($"island-media-cover{motif}-{theme}");
                    presentation = presentation with { Expanded = false };
                    PresentIsland();
                    await IslandShot($"island-compact-media{motif}-{theme}");
                }
                presentation = presentation with { Media = presentation.Media with { Status = Playback.Paused } };
                PresentIsland();
                await IslandShot($"island-compact-paused-{theme}");
                presentation = presentation with { Media = null, Notice = new(NotchNoticeKind.Volume, "Lautstärke", "40 %", 0, long.MaxValue) };
                PresentIsland();
                await IslandShot($"island-compact-volume-{theme}");
                presentation = presentation with { Notice = null };
                widgets.Start(FocusPhase.Focus, 1500);
                PresentIsland();
                await IslandShot($"island-compact-timer-{theme}");
                widgets.Stop();
                modes = new CaptureModes(key => icons.Get(key, key));
                await Morph($"island-morph-home-{theme}", open: true);
                await Morph($"island-morph-back-{theme}", open: false);
                presentation = presentation with { Media = plain with { Cover = DrawCover(0) } };
                PresentIsland();
                await Task.Delay(300);
                await Morph($"island-morph-media-{theme}", open: true);
                modes = null;
                presentation = presentation with { Media = null };
                PresentIsland();

                foreach (var view in Enum.GetValues<WidgetView>().Where(view => view != WidgetView.Overview && widgets.Options.Shows(view)))
                    await Module($"island-{view.ToString().ToLowerInvariant()}-{theme}",
                        () => island.ShowWidget(widgets, productivity, view, keyboard: false));
                foreach (var module in Enum.GetValues<ProductivityModule>())
                {
                    Seed();
                    await Module($"island-{module.ToString().ToLowerInvariant()}-{theme}",
                        () => island.ShowModule(productivity, module, create: false));
                    if (module is not (ProductivityModule.Tasks or ProductivityModule.Notes)) continue;
                    await Module($"island-{module.ToString().ToLowerInvariant()}-open-{theme}", () =>
                    {
                        island.ShowModule(productivity, module, create: false);
                        PresentIsland();
                        island.UpdateLayout();
                        Click(Descendants<IslandRow>(island).First().Surface);
                    });
                }
                gaming.Update(new() { Monitor = true }, island: true);
                for (int i = 0; gaming.Latest?.Cpu.Usage is null && i < 60; i++) await Task.Delay(50);
                await Module($"island-gaming-{theme}", () => island.ShowGaming(gaming));
                gaming.Update(new(), island: true);
                await Module($"island-privacy-{theme}", () => island.ShowPrivacy(privacy));
                await PhoneViews(theme);
                island.Suspend();

                // Moments of the running transition, stacked in one picture.
                async Task Morph(string name, bool open)
                {
                    var middle = surface.PointToScreen(new Point(surface.ActualWidth / 2, 0));
                    var frames = new List<BitmapSource>();
                    presentation = presentation with { Expanded = open };
                    PresentIsland(animate: true);
                    var clock = Stopwatch.StartNew();
                    // Copied on another thread: a blocked interface thread would distort the motion it records.
                    await Task.Run(async () =>
                    {
                        foreach (int moment in new[] { 20, 70, 120, 180, 250, 420 })
                        {
                            await Task.Delay(Math.Max(1, moment - (int)clock.ElapsedMilliseconds));
                            if (CopyScreen((int)middle.X - 262, 0, 524, 420) is not { } frame) continue;
                            frame.Freeze();
                            frames.Add(frame);
                        }
                    });
                    await Task.Delay(200);
                    var strip = new DrawingVisual();
                    using (var draw = strip.RenderOpen())
                        for (int i = 0; i < frames.Count; i++) draw.DrawImage(frames[i], new Rect(i % 3 * 530, i / 3 * 426, 524, 420));
                    var sheet = new RenderTargetBitmap(1584, 846, 96, 96, PixelFormats.Pbgra32);
                    sheet.Render(strip);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(sheet));
                    using var output = File.Create(Path.Combine(destination, name + ".png"));
                    encoder.Save(output);
                    saved++;
                    Console.WriteLine($"PASS {name}");
                }

            }

            void PresentIsland(bool animate = false) => island.Update(display, settings, animate, presentation, [], _ => "NexShell QA",
                null, null, null, null, gaming, privacy, widgets, productivity, modes);

            void Seed()
            {
                if (!productivity.Ready(ProductivityModule.Notes) || !productivity.Ready(ProductivityModule.Tasks) ||
                    productivity.Notes.Length > 0) return;
                var now = DateTimeOffset.Now;
                productivity.SaveNote(QuickNote.New(now) with { Title = "Einkauf", Text = "Kaffee, Hafermilch, Brot" });
                productivity.SaveNote(QuickNote.New(now) with { Title = "Ideen", Text = "Glas etwas klarer, Abstände prüfen." });
                productivity.AddFiles([Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\win.ini", Environment.SystemDirectory]);
                typeof(ProductivityWorkspace).GetMethod("ReplaceClipboard", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(productivity,
                    [new[] { "Musterstraße 12, 12345 Musterstadt", "https://example.com/bericht" }.Select(text => new ClipboardItem(Guid.NewGuid(), now, false, text, null)).ToArray()]);
                foreach (var title in new[] { "Entwurf ansehen", "Paket abholen", "Sicherung prüfen" })
                    productivity.SaveTask(new QuickTask(Guid.NewGuid(), title, "", now, title == "Paket abholen",
                        TaskPriority.Normal, null, null, null, false));
            }

            async Task Shot(string name, Window host, FrameworkElement element, FrameworkElement? context = null)
            {
                HoldOpen(host);
                await Task.Delay(250);
                element.UpdateLayout();
                if (!element.IsVisible || element.ActualWidth < 1) { Skip(name, "surface is not visible"); return; }
                RequireSoftText(name, element);
                var bounds = ScreenBounds(element);
                var solid = bounds;
                if (element is Border { Child: ContentControl { Content: DockUtilities utilities } })
                {
                    // The panel is see-through around its tiles.
                    var pieces = utilities.Pieces.Where(piece => piece.IsVisible).Select(ScreenBounds).ToArray();
                    (bounds, solid) = (pieces.Aggregate(Rect.Union), pieces[^1]);
                }
                var probe = new NativePoint((int)(solid.X + solid.Width / 2), (int)(solid.Y + solid.Height / 2));
                if (context is { IsVisible: true }) bounds.Union(ScreenBounds(context));
                bounds.Inflate(CaptureMargin, CaptureMargin);
                bounds.Intersect(new Rect(0, 0, GetSystemMetrics(0), GetSystemMetrics(1)));
                if (bounds.IsEmpty) { Skip(name, "surface is off the primary screen"); return; }
                // A fully clear pixel hit-tests through to the material layer, which is also ours.
                nint hit = WindowFromPoint(probe);
                _ = GetWindowThreadProcessId(hit, out uint owner);
                if (hit != new WindowInteropHelper(host).Handle &&
                    (owner != (uint)Environment.ProcessId || hit == new WindowInteropHelper(behind).Handle))
                {
                    Skip(name, owner == (uint)Environment.ProcessId ? "surface was not on screen yet"
                        : "surface is covered by another program or the screen is locked");
                    return;
                }
                var image = CopyScreen((int)bounds.X, (int)bounds.Y, (int)bounds.Width, (int)bounds.Height);
                if (image is null || IsBlack(image)) { Skip(name, "screen copy is black (locked or protected desktop)"); return; }
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using (var output = File.Create(Path.Combine(destination, name + ".png"))) encoder.Save(output);
                saved++;
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"PASS {name} {image.PixelWidth}x{image.PixelHeight}"));
            }
        }

        void Skip(string name, string reason)
        {
            skipped++;
            Console.WriteLine($"SKIP {name}: {reason}");
        }
    }

    // Overlays close as soon as another program gets the focus or the user clicks elsewhere, which
    // would leave views missing at random. There is no product API for this, hence the private timer.
    private static void HoldOpen(Window host) => (typeof(OverlayWindow)
        .GetField("_dismissWatch", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(host) as DispatcherTimer)?.Stop();

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    // Only buttons that navigate may be pressed: a radio tile's main button switches the adapter,
    // and "Windows-…" links open the Windows settings.
    private static Button? DetailButton(DependencyObject root, string label, bool radio)
    {
        var buttons = Descendants<Button>(root).Where(button => button.IsEnabled &&
            !AutomationProperties.GetName(button).Contains("Windows", StringComparison.Ordinal)).ToArray();
        var details = buttons.FirstOrDefault(button => AutomationProperties.GetName(button) == Ui.Format("{0} · Details", label)) ??
            buttons.FirstOrDefault(button => AutomationProperties.GetName(button) is var name &&
                name.Contains(label, StringComparison.Ordinal) && name.Contains("Details", StringComparison.Ordinal));
        if (details is not null) return details;
        // The main button of a WLAN or Bluetooth tile switches the adapter.
        if (radio) return null;
        return buttons.FirstOrDefault(button => AutomationProperties.GetName(button) == label) ??
            buttons.FirstOrDefault(button => AutomationProperties.GetName(button).Contains(label, StringComparison.Ordinal));
    }

    internal static InstalledApp[] CaptureCatalog()
    {
        string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        (string Name, string Path)[] programs =
        [
            ("Editor", Path.Combine(system, "notepad.exe")), ("Datei-Explorer", Path.Combine(windows, "explorer.exe")),
            ("Rechner", Path.Combine(system, "calc.exe")), ("Eingabeaufforderung", Path.Combine(system, "cmd.exe")),
            ("Task-Manager", Path.Combine(system, "Taskmgr.exe")), ("PowerShell", Path.Combine(system, @"WindowsPowerShell\v1.0\powershell.exe")),
            ("Systemsteuerung", Path.Combine(system, "control.exe")), ("Zeichentabelle", Path.Combine(system, "charmap.exe")),
            ("Registrierungs-Editor", Path.Combine(windows, "regedit.exe")), ("Paint", Path.Combine(system, "mspaint.exe")),
            ("Remotedesktop", Path.Combine(system, "mstsc.exe")), ("Ressourcenmonitor", Path.Combine(system, "resmon.exe")),
            ("Systeminformationen", Path.Combine(system, "msinfo32.exe")), ("Datenträgerbereinigung", Path.Combine(system, "cleanmgr.exe")),
            ("Bildschirmlupe", Path.Combine(system, "Magnify.exe")), ("Bildschirmtastatur", Path.Combine(system, "osk.exe")),
            ("Sprachausgabe", Path.Combine(system, "Narrator.exe")), ("Laufwerke optimieren", Path.Combine(system, "dfrgui.exe")),
            ("Systemkonfiguration", Path.Combine(system, "msconfig.exe")), ("DirectX-Diagnose", Path.Combine(system, "dxdiag.exe")),
            ("Ereignisanzeige", Path.Combine(system, "eventvwr.exe")), ("Leistungsüberwachung", Path.Combine(system, "perfmon.exe")),
            ("Verwaltungskonsole", Path.Combine(system, "mmc.exe")), ("ODBC-Datenquellen", Path.Combine(system, "odbcad32.exe")),
            ("Info zu Windows", Path.Combine(system, "winver.exe")), ("Snipping Tool", Path.Combine(system, "SnippingTool.exe")),
            ("Windows-Sicherung", Path.Combine(system, "sdclt.exe")), ("Anzeigeskalierung", Path.Combine(system, "DpiScaling.exe"))
        ];
        return programs.Where(program => File.Exists(program.Path))
            .Select((program, index) => new InstalledApp(program.Path, program.Name, program.Path)
            {
                // Two folders as Windows has them, and programs of every kind for the filter.
                Folder = index is >= 13 and < 19 ? StartCatalog.ToolsFolder : index is >= 19 and < 22 ? "Diagnose" : null,
                FolderName = index is >= 13 and < 19 ? StartCatalog.ToolsFolder : index is >= 19 and < 22 ? "Diagnose" : "",
                Target = index is >= 13 and < 19 ? program.Path : null, Game = index is 9 or 25
            }).ToArray();
    }

    private static Rect ScreenBounds(FrameworkElement element) => new(element.PointToScreen(new Point()),
        element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight)));

    private static BitmapSource? CopyScreen(int x, int y, int width, int height)
    {
        nint screen = GetDC(0);
        nint memory = CreateCompatibleDC(screen);
        nint bitmap = CreateCompatibleBitmap(screen, width, height);
        try
        {
            nint previous = SelectObject(memory, bitmap);
            // SRCCOPY | CAPTUREBLT includes the layered overlay windows.
            bool copied = BitBlt(memory, 0, 0, width, height, screen, x, y, 0x00CC0020 | 0x40000000);
            SelectObject(memory, previous);
            if (!copied) return null;
            var source = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            return new FormatConvertedBitmap(source, PixelFormats.Bgr24, null, 0);
        }
        finally
        {
            DeleteObject(bitmap);
            DeleteDC(memory);
            ReleaseDC(0, screen);
        }
    }

    // Two covers drawn in code: a warm one with a clear hue and a cool one with several.
    private static byte[] DrawCover(int motif)
    {
        var visual = new DrawingVisual();
        using (var draw = visual.RenderOpen())
        {
            string[] tones = motif == 0 ? ["#F6A03A", "#D6353F", "#5B1740", "#FFE3A8"] : ["#0B8C9E", "#134B8E", "#0A1E3C", "#F4C95D"];
            draw.DrawRectangle(new LinearGradientBrush(Tone(tones[0]), Tone(tones[1]), 60), null, new Rect(0, 0, 300, 300));
            draw.DrawEllipse(new SolidColorBrush(Tone(tones[3])), null, new Point(196, 112), 52, 52);
            for (int i = 0; i < 4; i++)
                draw.DrawEllipse(new SolidColorBrush(Tone(tones[2])) { Opacity = .45 + .18 * i }, null, new Point(60 + i * 70, 330 + i * 8), 150, 118);
        }
        var bitmap = new RenderTargetBitmap(300, 300, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = new MemoryStream();
        encoder.Save(output);
        return output.ToArray();

        static Color Tone(string value) => (Color)ColorConverter.ConvertFromString(value);
    }

    private static bool IsBlack(BitmapSource image)
    {
        int stride = image.PixelWidth * 3;
        var pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        return !pixels.Any(value => value > 8);
    }

    // A landscape drawn in code: large blue, orange, green, near-white and near-black areas plus small
    // text, so that blur, tint and contrast can be judged without any picture from the user.
    private sealed class CaptureWallpaper : FrameworkElement
    {
        public bool Warm { get; set; }

        protected override void OnRender(DrawingContext draw)
        {
            double w = ActualWidth, h = ActualHeight;
            if (Warm)
            {
                draw.DrawRectangle(Gradient("#2B2527", "#1A1617"), null, new Rect(0, 0, w, h));
                var random = new Random(7);
                string[] tones = ["#8A3E16", "#B4521B", "#3A3032", "#5B2C18", "#201B1D", "#C46A2C"];
                for (int i = 0; i < 260; i++)
                    draw.DrawEllipse(Fill(tones[random.Next(tones.Length)]), null, new Point(random.NextDouble() * w, random.NextDouble() * h),
                        20 + random.NextDouble() * 90, 10 + random.NextDouble() * 34);
                return;
            }
            draw.DrawRectangle(Gradient("#1451B8", "#8FD0F5"), null, new Rect(0, 0, w, h));
            draw.DrawEllipse(Fill("#FFC34D"), null, new Point(w * .70, h * .30), h * .15, h * .15);
            draw.DrawEllipse(Fill("#FBFCFE"), null, new Point(w * .30, h * .09), w * .13, h * .055);
            draw.DrawEllipse(Fill("#FBFCFE"), null, new Point(w * .38, h * .12), w * .09, h * .05);
            draw.DrawEllipse(Fill("#111A33"), null, new Point(w * .58, h * .02), w * .07, h * .09);
            Hill("#F08A3C", "#C2492B", .62, .38, .66, .46);
            Hill("#4FB45A", "#1F6B45", .58, .70, .52, .72);
            Hill("#1C6FD1", "#0C3C85", .82, .76, .86, .80);
            Hill("#F2A03D", "#D9542B", 1.02, .80, .74, .68, left: .55);
            Hill("#0E1612", "#050807", .76, .84, 1.02, 1.04, right: .46);
            TextBlockCard(draw, new Rect(w * .36, h * .66, w * .17, h * .22));
            TextBlockCard(draw, new Rect(w * .52, h * .07, w * .12, h * .14));

            void Hill(string top, string bottom, double start, double first, double second, double end,
                double left = 0, double right = 1)
            {
                var shape = new StreamGeometry();
                using (var path = shape.Open())
                {
                    double from = w * left, to = w * right;
                    path.BeginFigure(new Point(from, h), isFilled: true, isClosed: true);
                    path.LineTo(new Point(from, h * start), false, false);
                    path.BezierTo(new Point(from + (to - from) * .33, h * first),
                        new Point(from + (to - from) * .66, h * second), new Point(to, h * end), false, false);
                    path.LineTo(new Point(to, h), false, false);
                }
                draw.DrawGeometry(Gradient(top, bottom), null, shape);
            }
        }

        private void TextBlockCard(DrawingContext draw, Rect area)
        {
            draw.DrawRectangle(Fill("#FAFAF7"), null, area);
            string[] lines =
            [
                "Morgens liegt Nebel über dem Tal und die Sonne", "steigt langsam hinter den orangen Hügeln auf.",
                "Kleiner schwarzer Text zeigt, wie stark das Glas", "den Hintergrund weichzeichnet und abdunkelt.",
                "0123456789 · ABCDEFGHIJ · abcdefghij · äöüß"
            ];
            var typeface = new Typeface("Segoe UI");
            double density = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            draw.PushClip(new RectangleGeometry(area));
            for (double y = area.Y + 8, index = 0; y < area.Bottom - 16; y += 18, index++)
                draw.DrawText(new FormattedText(lines[(int)index % lines.Length], CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, typeface, 12, Brushes.Black, density), new Point(area.X + 10, y));
            draw.Pop();
        }

        private static SolidColorBrush Fill(string color) => new((Color)ColorConverter.ConvertFromString(color));
        private static LinearGradientBrush Gradient(string top, string bottom) => new(
            (Color)ColorConverter.ConvertFromString(top), (Color)ColorConverter.ConvertFromString(bottom), 90);
    }

    [DllImport("user32.dll")] private static extern bool SetProcessDpiAwarenessContext(nint context);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint context);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleBitmap(nint context, int width, int height);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint context, nint item);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(nint target, int x, int y, int width, int height,
        nint source, int sourceX, int sourceY, uint operation);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint context);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint item);
}

/// <summary>Neutral mode data for layout checks. It starts nothing.</summary>
internal sealed class CaptureModes(Func<string, Task<ImageSource?>> icon) : IModes
{
    private static readonly string Notepad = Path.Combine(Environment.SystemDirectory, "notepad.exe");
    private static readonly string Paint = Path.Combine(Environment.SystemDirectory, "charmap.exe");
    public ModeRun? Current { get; private set; }
    public InstalledApp[] Catalog { get; } = [new(Notepad, "Discord", Notepad), new(Paint, "Steam", Paint)];
    public IReadOnlyList<string> PinnedApps => [Notepad, Paint];
    public IReadOnlyList<ModeProfile> Profiles { get; } =
    [
        ModeProfile.Defaults()[0],
        ModeProfile.Defaults()[1] with { Ready = true, Apps = [Notepad], SpotifyPlaylist = "0123456789ABCDEFGHIJKL", PlaylistName = "Rock",
            Volume = 40, HideDock = true }
    ];
    public string Describe(ModeProfile profile) => profile.Kind == ModeKind.Gaming ? "Discord · „Rock“ · Ton 40 %" : "25 Min.";
    public Task Activate(Guid id) => Task.CompletedTask;
    public void Stop() => Current = null;
    public void Save(ModeProfile profile) { }
    public void OpenSettings(Guid id) { }
    public Task<ImageSource?> Icon(string key) => icon(key);

    public void Run(int index)
    {
        Current = new(Profiles[index], NativeWindows.ElapsedMilliseconds - 754_000);
        if (index == 1)
        {
            Current.Set(ModeStepKind.App, "Discord", ModeActionResult.Requested, "d");
            Current.Set(ModeStepKind.Music, "Rock", ModeActionResult.Done);
        }
        else Current.Set(ModeStepKind.Windows, Ui.Format("{0} Fenster weggeräumt", 5), ModeActionResult.Done);
        Current.Set(ModeStepKind.Dock, Ui.Text("Dock ausgeblendet"), ModeActionResult.Done);
        Current.Set(ModeStepKind.Volume, Ui.Format("Lautstärke {0} %", 40), index == 1 ? ModeActionResult.Done : ModeActionResult.Failed);
    }
}
