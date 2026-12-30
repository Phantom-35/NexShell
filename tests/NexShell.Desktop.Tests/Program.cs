using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
#if NEXSHELL_TASKBAR_LAB
        if (args is ["--taskbar-lab"]) return TaskbarLab.Start();
        if (args.Length > 0 && args[0].StartsWith("--taskbar-lab-", StringComparison.Ordinal)) return TaskbarLab.Run(args);
#endif
        // The real guard only trusts a parent with the same executable.
        if (args is ["--restore-taskbar"] or ["--taskbar-guard", ..]) return TaskbarGuard.Run(args);
        if (args is ["--who-gets-clicks", .. { Length: 5 } spot])
        {
            int[] n = [.. spot.Select(int.Parse)];
            return DesktopPreviewProbe.WhoGetsClicks(n[0], n[1], n[2], n[3], n[4]);
        }
        if (args is ["--glass-move-fixture"]) return DesktopPreviewProbe.GlassMoveFixture();
        if (args is ["--preview-fixture"]) return DesktopPreviewProbe.Fixture();
        if (args is ["--page-fixture"]) return DesktopPreviewProbe.PageFixture();
        if (args is ["--launch-fixture"]) return DesktopPreviewProbe.Fixture(delay: true);
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/NexShell;component/Styles.xaml")
        });
        new Theme(application.Resources).Apply(new(), systemDark: true, "#CFD9EC");
        Ui.Apply(application.Resources, UiLanguage.English);
        Assert(Ui.Text("Arbeitsprofile") == "Activity profiles", "Mode profile resources must load in English.");
        Ui.Apply(application.Resources, UiLanguage.System);
        if (args is ["--desktop-simplification"]) return DesktopPreviewProbe.RunSimplification(application);
        if (args is ["--desktop-start", var startProfile]) return DesktopPreviewProbe.RunStart(application, startProfile);
        if (args is ["--desktop-preview"]) return DesktopPreviewProbe.Run(application);
        if (args is ["--desktop-launch"]) return DesktopPreviewProbe.RunLaunch(application);
        if (args is ["--desktop-glass" or "--desktop-glass-native" or "--desktop-glass-live"])
        {
            LiquidLens.Enabled = args[0] != "--desktop-glass-native";
            LiveScene.Enabled = args[0] == "--desktop-glass-live";
            try { return DesktopPreviewProbe.RunGlass(application); }
            finally { LiveScene.Reset(); }
        }
        if (args is ["--desktop-glass-move"]) return DesktopPreviewProbe.RunGlassMove(application);
        if (args is ["--desktop-glass-placement"]) return DesktopPreviewProbe.RunGlassPlacement(application);
        if (args is ["--desktop-glass-soak"]) return DesktopPreviewProbe.RunGlassSoak(application);
        if (args is ["--desktop-displacement"]) return DesktopPreviewProbe.RunDisplacement(application);
        if (args is ["--desktop-mode", var playlistId]) return DesktopPreviewProbe.RunMode(application, playlistId);
        if (args is ["--desktop-taskbar", ..]) return DesktopPreviewProbe.RunTaskbar(application, args.ElementAtOrDefault(1));
        if (args is ["--desktop-taskbar-owner"]) return DesktopPreviewProbe.RunTaskbarOwner(application);
        if (args is ["--desktop-controls-live", ..])
        {
            LiquidLens.Enabled = true;
            LiveScene.Enabled = true;
            try { return DesktopPreviewProbe.RunControls(application, args.ElementAtOrDefault(1)); }
            finally { LiveScene.Reset(); }
        }
        if (args is ["--desktop-controls", ..]) return DesktopPreviewProbe.RunControls(application, args.Length > 1 ? args[1] : null);
        if (args is ["--desktop-day", ..]) return DesktopPreviewProbe.RunDay(application, args.ElementAtOrDefault(1));
        if (args is ["--desktop-menubar", ..]) return DesktopPreviewProbe.RunMenuBar(application, args.ElementAtOrDefault(1));
        if (args is ["--desktop-menubar-owner"]) return DesktopPreviewProbe.RunMenuBarOwner(application);
        if (args is ["--desktop-displays"]) return DesktopPreviewProbe.RunDisplays(application);
        if (args is ["--desktop-dock-hover"]) return DesktopPreviewProbe.RunDockHover(application);
        if (args is ["--desktop-tidy"]) return DesktopPreviewProbe.RunTidy(application);
        if (args is ["--desktop-layout", ..]) return DesktopPreviewProbe.RunLayout(application, args.ElementAtOrDefault(1));
        if (args is ["--desktop-search", ..]) return DesktopPreviewProbe.RunSearch(application, args.ElementAtOrDefault(1));
        if (args is ["--desktop-smooth-live" or "--desktop-start-repeat", ..])
        {
            LiquidLens.Enabled = true;
            LiveScene.Enabled = true;
            try { return DesktopPreviewProbe.RunSmooth(application, args.ElementAtOrDefault(1), args[0] == "--desktop-start-repeat"); }
            finally { LiveScene.Reset(); }
        }
        if (args is ["--desktop-smooth", ..]) return DesktopPreviewProbe.RunSmooth(application, args.ElementAtOrDefault(1));
        if (args is ["--symbols", var symbolSheet]) { StatusSymbolSheet.Save(symbolSheet); return 0; }
        if (args is ["--desktop-phone-home", .. var target]) return DesktopPreviewProbe.RunPhoneHome(application, target.FirstOrDefault());
        if (args is ["--desktop-phone"]) return DesktopPreviewProbe.RunPhone(application);
        if (args is ["--desktop-window-buttons-dock"]) return DesktopPreviewProbe.RunWindowButtonsDock(application);
        if (args is ["--desktop-window-buttons-live"]) return DesktopPreviewProbe.RunWindowButtonsLive(application);
        if (args is ["--desktop-suction", ..]) return DesktopPreviewProbe.RunSuction(application, args.ElementAtOrDefault(1));
        if (args is ["--desktop-arrival", ..]) return DesktopPreviewProbe.RunArrival(application, args.ElementAtOrDefault(1));
        if (args is ["--desktop-dock-label", ..]) return DesktopPreviewProbe.RunDockLabel(application, args.ElementAtOrDefault(1));
        if (args is ["--desktop-window-buttons", ..]) return DesktopPreviewProbe.RunWindowButtons(application, args.ElementAtOrDefault(1));
        if (args is ["--desktop-focus"]) return DesktopPreviewProbe.RunFocus(application);
        if (args is ["--desktop-island-open"]) return DesktopPreviewProbe.RunIslandReturn(application, opening: true);
        if (args is ["--desktop-island-return"]) return DesktopPreviewProbe.RunIslandReturn(application);
        if (args is ["--desktop-island-pages"]) return DesktopPreviewProbe.RunIslandPages(application);
        if (args is ["--desktop-capture", var captureDirectory, ..]) return DesktopPreviewProbe.RunCapture(application, captureDirectory, args.ElementAtOrDefault(2) ?? "all");
        if (args is ["--desktop-updates", var folder, var file])
        {
            VerifySettings(application, folder, System.IO.File.ReadAllText(file));
            return 0;
        }
        if (args is ["--desktop-settings", var destination])
        {
            VerifySettings(application, destination);
            return 0;
        }
        // A mistyped check must not pass as the basic one.
        if (args.Length > 0)
        {
            Console.Error.WriteLine("Unknown check or missing folder: " + string.Join(' ', args));
            return 2;
        }
        VerifyTiles();
        StatusSymbolSheet.Check();
        LayoutAudit.CheckItself();
        VerifySwitch(application);
        VerifyLauncher(application);
        VerifySettings(application);
        return 0;
    }

    private static void VerifySettings(Application application, string? screenshots = null, string? releaseBody = null)
    {
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/NexShell;component/Atmosphere.xaml")
        });
        Ui.Apply(application.Resources, UiLanguage.German);
        new Theme(application.Resources).Apply(new() { Theme = AppearanceMode.Dark }, systemDark: true, "#2B7DE0");
        var window = new SettingsWindow(preview: true);
        try
        {
            var display = new Display("qa-primary", "NexShell QA 1", true, new PixelRect(0, 0, 1920, 1040));
            Display[] displays = [display, new("qa-secondary", "NexShell QA 2", false, new PixelRect(1920, 0, 1600, 860))];
            var settings = new AppSettings { WelcomeDismissed = true, Pins = ["app:QA.1"] };
            InstalledApp[] catalog = [new("app:QA.1", "QA Work", null), new("app:QA.2", "Terminal", null), new("app:QA.3", "Manual", null) { Target = @"C:\QA\manual.pdf" },
                new("app:Microsoft.Windows.Explorer", "Explorer", null)];
            void Load() => window.Update(settings, displays, display, display, settings.Theme == AppearanceMode.Dark, catalog);
            window.Changed += value => { settings = value; Load(); };
            Load();
            var navigation = (ListBox)window.FindName("Navigation");
            Assert(navigation.Items.Count == 9, "Nine top-level settings destinations are required.");
            foreach (var (index, name) in new[] { (0, "OverviewPage"), (1, "NotchPage"), (2, "DockPage"),
                (3, "DisplayPage"), (4, "ThemePage"), (5, "ModesPage"), (6, "ProductivityPage"), (7, "PrivacyPage"), (8, "GeneralPage") })
            {
                navigation.SelectedIndex = index;
                Assert(((FrameworkElement)window.FindName(name)).Visibility == Visibility.Visible, $"{name} is unreachable.");
            }
            var search = (TextBox)window.FindName("SettingsSearch");
            var results = (Panel)window.FindName("SearchResults");
            Route("FPS source", "FPS-Datenquelle", 5, "ModesGaming");
            Route("recovery", "Windows-Taskleiste wiederherstellen", 2, "DockTaskbar");
            Route("clipboard history", "Zwischenablageverlauf aktivieren", 7, "PrivacyClipboard");
            Route("Nach Updates", "Nach Updates suchen", 8, "GeneralUpdates");
            if (releaseBody is not null)
            {
                System.IO.Directory.CreateDirectory(screenshots!);
                var panel = (StackPanel)((ContentControl)window.FindName("ReleaseHost")).Content;
                panel.Children.Clear();
                var sample = new ReleaseInfo("0.36.16", new Version(0, 36, 16), false, 0, releaseBody)
                {
                    Published = DateTimeOffset.Now,
                    Package = new("preview.exe", 69260142, "", new Uri("https://example.invalid")),
                    Signature = new Uri("https://example.invalid")
                };
                window.BuildRelease(panel, (_, _) => Task.FromResult<ReleaseInfo?>(sample));
                window.Show();
                Pump(250);
                var trigger = Controls(panel).OfType<Button>().Single(b => NameOf(b) == "Nach Updates suchen");
                trigger.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump(250);
                Assert(Controls(panel).OfType<SoftText>().Any(t => t.IsVisible && t.Text.Contains(sample.Tag)), "Missing update");
                Capture("updates-dark", true);
                new Theme(application.Resources).Apply(new() { Theme = AppearanceMode.Light }, systemDark: false, "#2B7DE0");
                window.Width = window.MinWidth;
                Capture("updates-light", true);
                return;
            }
            Route("App für Start auswählen", "App für Start auswählen", 2, "DockApps");
            var startPins = (ContentControl)window.FindName("StartPinsHost");
            bool started = false;
            window.OpenProgram += _ => started = true;
            var startSearch = Controls(startPins).OfType<TextBox>().Single();
            Choose(startSearch, "QA Work");
            Choose(startSearch, "Terminal");
            Assert(settings.StartPins.SequenceEqual(new[] { "app:QA.1", "app:QA.2" }) && settings.Pins.SequenceEqual(new[] { "app:QA.1" }),
                "The Start editor adds one program after another and leaves the Dock alone.");
            Choose(startSearch, "Terminal");
            var dockSearch = Controls((ContentControl)window.FindName("DockPickerHost")).OfType<TextBox>().Single();
            Choose(dockSearch, "Terminal");
            Assert(settings.StartPins.SequenceEqual(new[] { "app:QA.1" }) && settings.Pins.SequenceEqual(new[] { "app:QA.1", "app:QA.2" }), "The same click takes a program out again.");
            Choose(dockSearch, "Terminal");
            Assert(settings.Pins.Length == 1 && !started, "Choosing never starts a program.");
            foreach (var (box, count) in new[] { (startSearch, 3), (dockSearch, 2) })
            {
                box.Text = "";
                Assert(((ListBox)((Panel)((Panel)box.Parent).Parent).Children[1]).Items.Count == count, "Only Start offers the File Explorer, no picker offers documents.");
            }
            Controls(startPins).OfType<ListBox>().Single(list => NameOf(list) == "An Start angeheftete Apps").SelectedIndex = 0;
            Controls(startPins).OfType<Button>().Single(button => NameOf(button) == "Von Start lösen").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert(settings.StartPins.Length == 0 && settings.Pins.Length == 1, "Removing a Start pin cannot remove its Dock pin.");

            // Return in the search field takes the first match, the same way a click on its row does.
            void Choose(TextBox field, string text)
            {
                field.Text = text;
                using var source = new HwndSource(new HwndSourceParameters("NexShell QA keys") { Width = 1, Height = 1, WindowStyle = 0 });
                field.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            }

            if (screenshots is not null)
            {
                System.IO.Directory.CreateDirectory(screenshots);
                window.Show();
                window.UpdateLayout();
                // Everything the settings search can reach, for comparison between two builds.
                var targets = typeof(SettingsWindow).GetMethod("SearchTargets", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
                var pages = (FrameworkElement[])typeof(SettingsWindow).GetMethod("SettingsPages", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(window, null)!;
                System.IO.File.WriteAllLines(System.IO.Path.Combine(screenshots, "search-targets.txt"), pages.Skip(1).SelectMany(page =>
                    ((System.Collections.IEnumerable)targets.Invoke(window, [page, ""])!).Cast<object>().Select(target =>
                        $"{page.Name}\t{target.GetType().GetProperty("Label")!.GetValue(target)}\t{target.GetType().GetProperty("Context")!.GetValue(target)}\t{((FrameworkElement)target.GetType().GetProperty("Element")!.GetValue(target)!).GetType().Name}")));
                string[] names = ["overview", "island", "dock", "displays", "design", "modes", "modules", "privacy", "system"];
                CaptureAll("dark", Enumerable.Range(0, names.Length));
                foreach (var expander in pages.SelectMany(page => Controls(page).OfType<Expander>())) expander.IsExpanded = true;
                CaptureAll("dark-expanded", Enumerable.Range(1, names.Length - 1));
                foreach (var expander in pages.SelectMany(page => Controls(page).OfType<Expander>())) expander.IsExpanded = false;
                // The picker with real pictures and a longer list.
                using (var shell = new ShellApps())
                {
                    var icons = new DockIcons(shell);
                    var few = (catalog, settings);
                    window.AppIcon = icons.Small;
                    catalog = DesktopPreviewProbe.CaptureCatalog();
                    foreach (var mode in new[] { AppearanceMode.Dark, AppearanceMode.Light })
                    {
                        Repaint(settings with { Theme = mode, Pins = [.. catalog.Take(3).Select(app => app.Key)] });
                        Route("Apps zum Dock hinzufügen", "Apps zum Dock hinzufügen", 2, "DockApps");
                        Pump(1200);
                        Capture("picker-" + mode.ToString().ToLowerInvariant());
                    }
                    foreach (var expander in pages.SelectMany(page => Controls(page).OfType<Expander>())) expander.IsExpanded = false;
                    catalog = few.catalog;
                    Repaint(few.settings);
                }
                Route("FPS source", "FPS-Datenquelle", 5, "ModesGaming");
                Capture("search-target-dark");
                search.Text = "dock";
                Capture("search-results-dark");
                search.Text = "";
                Repaint(settings with { Theme = AppearanceMode.Light });
                CaptureAll("light", Enumerable.Range(0, names.Length));
                window.Width = window.MinWidth;
                window.Height = window.MinHeight;
                Repaint(settings with { Customization = settings.Customization with { TextPercent = 130, Language = UiLanguage.English } });
                CaptureAll("compact-130-english", Enumerable.Range(0, names.Length));
                window.ClearValue(FrameworkElement.WidthProperty);
                window.Width = 1120;
                window.Height = 800;
                Repaint(new AppSettings { WelcomeDismissed = true, Pins = settings.Pins, Theme = AppearanceMode.Dark });
                CaptureScreen("screen-dark", 0);
                Repaint(settings with { Theme = AppearanceMode.Light });
                CaptureScreen("screen-light", 2);
                window.AllowMaterial = false;
                CaptureScreen("screen-light-opaque", 2);
                Repaint(settings with { Theme = AppearanceMode.Dark });
                CaptureScreen("screen-dark-opaque", 4);
                window.AllowMaterial = true;

                void Repaint(AppSettings value)
                {
                    settings = value;
                    new Theme(application.Resources).Apply(settings, systemDark: settings.Theme == AppearanceMode.Dark, "#2B7DE0");
                    Ui.Apply(application.Resources, settings.Customization.Language == UiLanguage.English ? UiLanguage.English : UiLanguage.German);
                    Load();
                }

                // One picture per page and per tab, with the whole page length visible.
                void CaptureAll(string variant, IEnumerable<int> indices)
                {
                    foreach (int index in indices)
                    {
                        navigation.SelectedIndex = index;
                        var tabs = ((DependencyObject?)((ContentControl)window.FindName("SettingsPageHeader")).Content) is { } header
                            ? Controls(header).OfType<ListBox>().SingleOrDefault() : null;
                        for (int tab = 0; tab < (tabs?.Items.Count ?? 1); tab++)
                        {
                            if (tabs is not null) tabs.SelectedIndex = tab;
                            Capture($"{variant}-{index}-{names[index]}" + (tabs is null ? "" : $"-{tab}"), full: variant != "compact-130-english");
                        }
                        if (tabs is not null) tabs.SelectedIndex = 0;
                    }
                }

                // The sidebar material exists only in the desktop compositor, so this copies the screen.
                void CaptureScreen(string name, int page)
                {
                    using var screen = new Mutex(false, "NexShell.QA.Screen");
                    try { if (!screen.WaitOne(TimeSpan.FromSeconds(60))) { Console.Error.WriteLine($"Skipped {name}: the screen is in use."); return; } }
                    catch (AbandonedMutexException) { }
                    try
                    {
                        var behind = DesktopPreviewProbe.SettingsBackdrop(window);
                        try
                        {
                            navigation.SelectedIndex = page;
                            window.Topmost = true;
                            window.Activate();
                            Pump(700);
                            DesktopPreviewProbe.SaveScreen(window, System.IO.Path.Combine(screenshots, $"{name}.png"));
                        }
                        finally { window.Topmost = false; behind.Close(); }
                    }
                    finally { screen.ReleaseMutex(); }
                }
            }

            void Route(string query, string label, int index, string subsection)
            {
                search.Text = query;
                var button = results.Children.OfType<Button>().FirstOrDefault(control => NameOf(control) == label);
                Assert(button is not null, $"Search for {query} did not find {label}.");
                button!.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert(navigation.SelectedIndex == index && search.Text.Length == 0 &&
                    ((FrameworkElement)window.FindName(subsection)).Visibility == Visibility.Visible, $"Search for {query} did not open {subsection}.");
            }

            static void Pump(int milliseconds)
            {
                var frame = new DispatcherFrame();
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
                timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
                timer.Start();
                Dispatcher.PushFrame(frame);
            }

            void Capture(string name, bool full = false)
            {
                Pump(20);
                window.UpdateLayout();
                double height = window.Height;
                if (full)
                {
                    var scroll = (ScrollViewer)window.FindName("PageScroll");
                    window.Height = Math.Max(height, window.ActualHeight + scroll.ScrollableHeight);
                    window.UpdateLayout();
                }
                Pump(240);
                var content = (FrameworkElement)window.Content;
                DesktopPreviewProbe.RequireSoftText(name, content);
                var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                // The render target cannot see the window material; its opaque fallback stands in for it.
                var ground = new DrawingVisual();
                using (var drawing = ground.RenderOpen())
                    drawing.DrawRectangle((Brush)application.FindResource("SettingsRail"), null, new Rect(content.RenderSize));
                bitmap.Render(ground);
                bitmap.Render(content);
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using var output = System.IO.File.Create(System.IO.Path.Combine(screenshots!, $"{name}.png"));
                encoder.Save(output);
                window.Height = height;
            }

            static string NameOf(DependencyObject element) => System.Windows.Automation.AutomationProperties.GetName(element);
            static IEnumerable<DependencyObject> Controls(DependencyObject parent) =>
                LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>().SelectMany(child => Controls(child).Prepend(child));

            var decoder = System.Windows.Media.Imaging.BitmapDecoder.Create(Brand.IconUri,
                System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            Assert(decoder.Frames.Select(frame => frame.PixelWidth).Order().SequenceEqual(new[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 }),
                "The embedded Windows icon must contain all nine sizes.");
            using var icon = Brand.TrayIcon();
            Assert(icon.Width == 20 && window.Icon is not null, "Tray and window should both load the brand resource.");
            Console.WriteLine("PASS nine native settings destinations, bilingual subsection routing, recovery, separate Start pins and Windows icon sizes.");
        }
        finally { window.Close(); }
    }

    // Every program stands on the same tile, whatever shape its own icon has.
    private static void VerifyTiles()
    {
        BitmapSource Icon(Action<DrawingContext> paint)
        {
            var visual = new DrawingVisual();
            using (var draw = visual.RenderOpen()) paint(draw);
            var image = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
            image.Render(visual);
            return image;
        }
        var square = Icon(draw => draw.DrawRoundedRectangle(Brushes.OrangeRed, null, new Rect(8, 8, 240, 240), 40, 40));
        var disc = Icon(draw => draw.DrawEllipse(Brushes.SeaGreen, null, new Point(128, 128), 120, 120));
        var white = Icon(draw => draw.DrawEllipse(null, new Pen(Brushes.White, 30), new Point(128, 128), 90, 90));
        var folder = Icon(draw => draw.DrawRectangle(Brushes.Gold, null, new Rect(10, 40, 236, 170)));
        Assert(AppTile.Look(square) is { Full: true } && AppTile.Look(disc) is { Full: false, Round: true } &&
            AppTile.Look(white) is { Full: false, Bright: true } && AppTile.Look(folder) is { Full: false, Bright: false }, "An icon shape was not recognized.");
        foreach (var icon in new[] { square, disc, white, folder })
        {
            var tile = AppTile.Create(icon);
            var pixels = new byte[AppTile.Size * AppTile.Size * 4];
            tile.CopyPixels(pixels, AppTile.Size * 4, 0);
            byte Alpha(int x, int y) => pixels[(y * AppTile.Size + x) * 4 + 3];
            int edge = AppTile.Size / 20 + 4, middle = AppTile.Size / 2;
            Assert(Alpha(edge, middle) == 255 && Alpha(middle, edge) == 255 && Alpha(AppTile.Size - edge, middle) == 255 && Alpha(edge, edge) < 128 && Alpha(1, 1) == 0,
                "A tile has not the common outline.");
        }
        var empty = Icon(_ => { });
        Assert(ReferenceEquals(AppTile.Create(empty), empty), "An empty icon must stay as it is.");
        Console.WriteLine("PASS every icon shape gets the same tile.");
    }

    private static void VerifySwitch(Application application)
    {
        application.Resources["InterfaceMotion"] = "static";
        var control = new ReportedSwitch
        {
            Style = (Style)application.FindResource("ReportedSwitch"),
            IsThreeState = true,
            IsChecked = null
        };
        control.Measure(new Size(190, 48));
        control.Arrange(new Rect(0, 0, 190, 48));
        var thumb = (FrameworkElement)control.Template.FindName("Thumb", control);
        var offset = (TranslateTransform)thumb.RenderTransform;
        Assert(!offset.IsFrozen && offset.X == 9, "The materialized template must own a mutable unknown-state thumb.");
        control.IsChecked = false;
        Assert(offset.X == 0, "Off must use the left position.");

        int requests = 0;
        control.Requested += (_, _) => requests++;
        var automation = (IToggleProvider)new CheckBoxAutomationPeer(control);
        automation.Toggle();
        Assert(requests == 1 && control.IsChecked == false && offset.X == 0,
            "The accessible action requests a change and waits for the system state.");

        control.IsChecked = true;
        Assert(offset.X == 18, "Confirmed on moves the thumb to the right.");
        application.Resources["InterfaceMotion"] = "animate";
        control.IsChecked = false;
        Assert(!offset.IsFrozen && offset.HasAnimatedProperties, "Motion must run on the instance transform.");
        Console.WriteLine("PASS WPF switch template and Windows-confirmed interaction.");
    }

    private static void VerifyLauncher(Application application)
    {
        var effects = new List<SessionAction>();
        var launcher = new AppLibrary(action => action != SessionAction.Hibernate, action => { effects.Add(action); return true; });
        launcher.Measure(new Size(450, 480));
        launcher.Arrange(new Rect(0, 0, 450, 480));
        using (var shell = new ShellApps())
        {
            var icons = new DockIcons(shell);
            InstalledApp[] catalog = [];
            var window = new TrackedWindow(17, 1, "OrbitProbe", null, null, "OrbitProbe", true, false);
            var app = new DockEntry("window:17", "OrbitProbe", null, false, null, [window]);
            var results = (ListBox)launcher.FindName("Results");
            launcher.Update(catalog, [app], [], icons, "");
            var query = (TextBox)launcher.FindName("Query");
            query.Text = "OrbitProbe";
            Assert(results.SelectedItem?.ToString() == "OrbitProbe", "A running app outside the catalog is searchable.");
            launcher.Update(catalog, [], [], icons, "");
            Assert(results.SelectedItem is null && results.Items.Count == 1, "Closing the window removes the hit, leaving the header.");
            query.Clear();
        }
        var power = (Button)launcher.FindName("PowerButton");
        power.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var menu = (StackPanel)launcher.FindName("SessionContent");
        var choices = menu.Children.OfType<Button>().ToArray();
        Assert(choices.Length == 5, "The flyout shows only available power actions.");
        Assert(((ListBox)launcher.FindName("Results")).Visibility == Visibility.Visible,
            "The application list must stay visible under the flyout.");
        Assert(effects.Count == 0 && launcher.DismissFlyout() && !launcher.DismissFlyout(),
            "Dismissing the flyout should consume just one dismiss and execute no action.");
        power.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        choices = menu.Children.OfType<Button>().ToArray();
        choices[2].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        // Everything that closes programs asks first.
        choices = ((StackPanel)menu.Children[0]).Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().Single().Children.OfType<Button>().ToArray();
        Assert(effects.Count == 0 && choices.Length == 2, "Shutting down must ask before anything happens.");
        choices[1].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var framePump = new DispatcherFrame();
        _ = Task.Delay(350).ContinueWith(_ => application.Dispatcher.BeginInvoke(() => framePump.Continue = false));
        Dispatcher.PushFrame(framePump);
        Assert(effects.SequenceEqual([SessionAction.ShutDown]) && menu.Children.Count == 0,
            "Confirming the shutdown forwards one action directly and closes the flyout.");

        var text = new Button { Style = (Style)application.FindResource("TextAction"), Content = "Network description" };
        text.Measure(new Size(180, 36));
        text.Arrange(new Rect(0, 0, 180, 36));
        var label = text.Template.FindName("Label", text);
        Assert(label is ContentPresenter and not ActionGlyph, "A text row must not inherit icon magnification.");

        var frame = new Border();
        using var chrome = new OverlayChrome();
        chrome.Apply(frame, new SurfaceStyle { Material = SurfaceMaterial.Glass, Opacity = 90 }, GlassDensity.Launcher);
        Assert(frame.Background is LinearGradientBrush brush && brush.GradientStops.Any(stop => stop.Color.A < 255),
            "Launcher material must resolve to a translucent analytic brush.");
        var theme = new Theme(application.Resources);
        foreach (bool dark in new[] { true, false })
        {
            theme.Apply(new AppSettings { Theme = AppearanceMode.System }, dark, "#238CD9");
            chrome.Apply(frame, new SurfaceStyle { Material = SurfaceMaterial.Glass, Opacity = 78 }, GlassDensity.Dock);
            var textColor = ((SolidColorBrush)frame.Resources["Text"]).Color;
            var muted = ((SolidColorBrush)frame.Resources["Muted"]).Color;
            var fill = ((SolidColorBrush)application.Resources["ControlTileOn"]).Color;
            var on = ((SolidColorBrush)application.Resources["ControlTileText"]).Color;
            Assert((textColor.R > 127) == dark && (muted.R > 127) == dark, "Secondary glass text must preserve theme polarity.");
            Assert(fill == Theme.Parse("#0A64E4") && Theme.Contrast(fill, on) >= 4.5, "Active controls use the readable NexShell blue.");
            theme.Apply(new AppSettings { Theme = AppearanceMode.System, Customization = new() { AccentSource = AccentSource.Windows } }, dark, "#238CD9");
            fill = ((SolidColorBrush)application.Resources["ControlTileOn"]).Color;
            on = ((SolidColorBrush)application.Resources["ControlTileText"]).Color;
            Assert(fill != Theme.Parse("#0A64E4") && fill.B > fill.R && Theme.Contrast(fill, on) >= 4.5, "The chosen Windows accent replaces the blue and stays readable.");
        }
        Console.WriteLine("PASS direct power flyout, capability filtering, stable text actions, theme and Windows accent.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
