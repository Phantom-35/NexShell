using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    private sealed class CalendarServer : HttpMessageHandler
    {
        public string? Body;
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            return Task.FromResult(Body is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Body, Encoding.UTF8, "text/calendar") });
        }
    }

    /// <summary>The everyday way through the Island: glance, day list, quick entry, timer, calendar address and downloads.</summary>
    public static int RunDay(Application app, string? folder) => Run(app, async () =>
    {
        _ = SetProcessDpiAwarenessContext(-4);
        if (folder is not null) Directory.CreateDirectory(folder);
        Ui.Apply(app.Resources, UiLanguage.German);
        var display = NativeWindows.GetDisplays().First(item => item.Primary);
        var behind = new Window { Title = "NexShell QA — day", Content = new CaptureWallpaper(), WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true };
        var island = new NotchWindow();
        string profile = Path.Combine(Path.GetTempPath(), "NexShell-QA", Guid.NewGuid().ToString("N"));
        string loads = Path.Combine(profile, "loads");
        Directory.CreateDirectory(loads);
        var place = new WeatherPlace("Musterstadt", 50, 10);
        var now = DateTimeOffset.Now;
        var utc = DateTimeOffset.UtcNow;
        // The service reports whole hours, starting with the running one.
        var hour = new DateTimeOffset(utc.Year, utc.Month, utc.Day, utc.Hour, 0, 0, TimeSpan.Zero);
        new ProductivityStore<WeatherReport>(Path.Combine(profile, "weather-cache.json"), 192 * 1024, items => items).Write([new(place, utc, "Europe/Berlin", 7.4, 5, 12, 200, 3,
            [.. Enumerable.Range(0, 8).Select(i => new WeatherHour(hour.AddHours(i), 7 - i * .6, i < 4 ? 3 : 61, i * 8))],
            [.. Enumerable.Range(0, 4).Select(i => new WeatherDay(DateOnly.FromDateTime(DateTime.Today.AddDays(i)), 9 - i * 2, 3 - i, i == 0 ? 61 : 2, i == 0 ? 40 : 0))])]);
        var server = new CalendarServer();
        var options = new WidgetOptions();
        WidgetWorkspace? work = null;
        CaptureModes? modes = null;
        var finished = new List<FocusPhase>();
        using var gaming = new GamingWorkspace(island.Dispatcher, _ => { });
        using var privacy = new PrivacyWorkspace(island.Dispatcher, profile);
        using var widgets = work = new WidgetWorkspace(profile, next => { options = next; work!.Update(next, open: true); }, (_, _) => { }, server);
        using var productivity = new ProductivityWorkspace(profile, (_, _) => { });
        widgets.Finished += finished.Add;
        try
        {
            behind.Show();
            behind.WindowState = WindowState.Maximized;
            island.Owner = behind;
            SetCursorPos(2, GetSystemMetrics(1) / 2);
            var settings = new AppSettings { MenuBar = true, Productivity = new() { Clipboard = false, Reminders = false } };
            NotchPresentation view = new(false, false, null, null);
            void Present(NotchPresentation? next = null)
            {
                view = next ?? view;
                island.Update(MenuBarWorkspace.Island(settings, display)!, MenuBarWorkspace.Island(settings), false, view, [], _ => "NexShell QA",
                    null, null, null, null, gaming, privacy, widgets, productivity, modes);
            }
            widgets.Update(options, open: true);
            productivity.Update(settings);
            await Until(() => productivity.Ready(ProductivityModule.Tasks), "Tasks were not read.");
            island.ModuleLayoutChanged += () => Present();
            island.EntryAdded += entry =>
            {
                string? refused = null;
                if (entry.TimerSeconds is int seconds) widgets.Start(FocusPhase.Timer, seconds, entry.Title);
                else refused = productivity.AddTask(new(Guid.NewGuid(), entry.Title, "", now, false, TaskPriority.Normal, entry.Due, entry.RemindAt, null, false));
                Present();
                return refused;
            };
            island.TaskCompleted += id => { productivity.SaveTask(productivity.Tasks.Single(item => item.Id == id) with { Done = true }); Present(); };
            island.InviteDismissed += item => { widgets.Set(options with { WeatherInvite = item != WidgetView.Weather && options.WeatherInvite, CalendarInvite = item != WidgetView.Calendar && options.CalendarInvite }); Present(); };
            string? shown = null;
            island.DownloadRequested += path => shown = path;
            var entry = Descendants<TextBox>((FrameworkElement)island.FindName("Day")).Single();

            foreach (var mode in new[] { AppearanceMode.Dark, AppearanceMode.Light })
            {
                string theme = mode == AppearanceMode.Dark ? "dark" : "light";
                settings = settings with { Theme = mode };
                new Theme(app.Resources).Apply(settings, mode == AppearanceMode.Dark, "#0078D4");
                if (mode == AppearanceMode.Dark)
                {
                    Present();
                    Require(Part("Glance").Visibility != Visibility.Visible, "The empty Island shows a glance.");
                    Present(view with { Expanded = true });
                    await Save("day-first-dark");
                    // Each invitation leaves for good.
                    foreach (int _ in new[] { 1, 2 }) Click(Named("Nicht mehr anzeigen"));
                    Require(options is { WeatherInvite: false, CalendarInvite: false } && !Has("Nicht mehr anzeigen"), "A dismissed invitation came back.");

                    await Type("10 min Pizza");
                    Require(widgets is { TimerActive: true, TimerPhase: FocusPhase.Timer, TimerLabel: "Pizza" }, "The typed timer did not start.");
                    await Type("5 min Nudeln");
                    Require(widgets.TimerLabel == "Pizza" && productivity.Tasks.Single() is { Title: "Nudeln", RemindAt: not null }, "A second timer replaced the first or got lost.");
                    await Type("Brot kaufen");
                    await Type("morgen 15 Uhr Zahnarzt");
                    Require(productivity.Tasks.Length == 3, "A typed task is missing.");
                    await Save("day-timer-dark");
                    Click(Named("Nudeln erledigen"));
                    await Until(() => productivity.Tasks.Single(item => item.Title == "Nudeln").Done, "The tick did not complete the task.");
                    Require(!Has("Nudeln erledigen"), "A completed task stayed in the list.");
                    widgets.Stop();

                    widgets.Set(options with { Location = place });
                    await Until(() => widgets.Weather is not null, "The weather needs its own view to load.");
                    Require(!await widgets.Subscribe("http://calendar.example.com/a.ics") && !await widgets.Subscribe("https://calendar.example.com/a.ics") && !options.CalendarOnline, "A broken calendar address was accepted.");
                    server.Body = Calendar(now.AddMinutes(130));
                    Require(await widgets.Subscribe("webcal://calendar.example.com/secret.ics") && options.CalendarOnline, "The calendar was not connected.");
                    await Until(() => widgets.Agenda is { Events.Length: 1 }, "The calendar did not load by itself.");
                    var stored = File.ReadAllBytes(Path.Combine(profile, "calendar-address.dat"));
                    Require(!Encoding.UTF8.GetString(stored).Contains("secret") && !Encoding.UTF8.GetString(stored).Contains("example"), "The calendar address is readable on disk.");
                }
                Present(view with { Expanded = false });
                Require(Text("GlanceText") == "7°", $"The resting Island shows {Text("GlanceText")}.");
                await Save($"day-glance-weather-{theme}");
                Present(view with { Expanded = true });
                await Save($"day-home-{theme}");
                modes = new CaptureModes(_ => Task.FromResult<System.Windows.Media.ImageSource?>(null));
                Present();
                Require(((System.Windows.Controls.Panel)Part("ModeTiles")).Children.Count == 2, "The modes are missing on the first page.");
                await Save($"day-modes-{theme}");
                modes = null;
                Present();
                entry.Text = "Freitag 18 Uhr Kino";
                await Save($"day-typing-{theme}");
                entry.Clear();
                var song = new MediaItem(1, "qa", "Abendlicht über dem Fjord", "NexShell QA", null, null, Playback.Playing, MediaControls.Play | MediaControls.Pause | MediaControls.Previous | MediaControls.Next, null);
                Present(view with { Media = song });
                await Save($"day-media-{theme}");
                Present(view with { Media = song with { Status = Playback.Paused }, MediaRests = true });
                island.OfferDownload(Path.Combine(loads, "Rechnung.pdf"));
                Present();
                await Save($"day-download-{theme}");
                Click(Find<Button>(button => AutomationProperties.GetName(button).StartsWith("Rechnung.pdf")));
                Require(shown == Path.Combine(loads, "Rechnung.pdf") && !Has("Rechnung.pdf · Fertig geladen"), "The download row did nothing or stayed.");
                Present(view with { Media = null, MediaRests = false });
                server.Body = Calendar(DateTimeOffset.Now.AddMinutes(25));
                await widgets.Subscribe("https://calendar.example.com/secret.ics");
                await Until(() => widgets.Agenda?.Events.FirstOrDefault()?.Start < DateTimeOffset.Now.AddMinutes(30), "The calendar was not read again.");
                Present(view with { Expanded = false });
                Require(Text("GlanceText").EndsWith("Training"), "A near appointment does not reach the resting Island.");
                await Save($"day-glance-event-{theme}");
                settings = settings with { MenuBar = false };
                Present();
                await Save($"day-glance-clock-{theme}");
                Present(view with { Expanded = true });
                await Save($"day-clock-{theme}");
                foreach (var (page, name) in new[] { (WidgetView.Weather, "weather"), (WidgetView.Calendar, "agenda") })
                {
                    island.ShowWidget(widgets, productivity, page, keyboard: false);
                    Present();
                    await Save($"day-{name}-{theme}");
                    island.DismissModule(restoreFocus: false);
                }
                widgets.ForgetCalendar();
                island.ShowWidget(widgets, productivity, WidgetView.Calendar, keyboard: false);
                Present();
                await Save($"day-calendar-{theme}");
                island.DismissModule(restoreFocus: false);
                settings = settings with { MenuBar = true };
                server.Body = Calendar(DateTimeOffset.Now.AddMinutes(130));
                await widgets.Subscribe("https://calendar.example.com/secret.ics");
                await Until(() => widgets.Agenda is not null, "The calendar did not come back.");
            }

            // A named timer ends once, with its name.
            widgets.Start(FocusPhase.Timer, 1, "Tee");
            await Until(() => finished.Count > 0, "The timer did not end.");
            Require(finished is [FocusPhase.Timer] && !widgets.TimerActive, "The timer ended wrongly.");

            var names = new List<string>();
            using (DownloadWatch.Start(path => { lock (names) names.Add(Path.GetFileName(path)); }, loads))
            {
                File.WriteAllText(Path.Combine(loads, "Unbestätigt 1.crdownload"), "x");
                File.Move(Path.Combine(loads, "Unbestätigt 1.crdownload"), Path.Combine(loads, "Bild.png"));
                File.Move(Path.Combine(loads, "Bild.png"), Path.Combine(loads, "Foto.png"));
                await Task.Delay(400);
            }
            lock (names) Require(names is ["Bild.png"], "The download watch reported " + string.Join(", ", names));

            // A full list keeps what was typed and says so.
            Present(view with { Expanded = true });
            for (int i = productivity.Tasks.Length; i < QuickTask.Limit; i++)
                Require(productivity.AddTask(new(Guid.NewGuid(), "QA " + i, "", now, i % 2 == 0, TaskPriority.Normal, null, null, null, false)) is null, "A free place was refused.");
            entry.Text = "Eine zu viel";
            entry.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(entry)!, 0, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Require(entry.Text == "Eine zu viel" && productivity.Tasks.Length == QuickTask.Limit, "A refused task was lost.");
            entry.Clear();

            // After a restart without reminders the stored tasks are read before anything is written.
            var store = new ProductivityStore<QuickTask>(Path.Combine(profile, "tasks.json"), 4 * 1024 * 1024, items => items);
            for (int i = 0; i < 100 && store.Read().Items.Length < QuickTask.Limit; i++) await Task.Delay(50);
            using (var next = new ProductivityWorkspace(profile, (_, _) => { }))
            {
                next.Update(settings);
                Require(next.AddTask(new(Guid.NewGuid(), "Zu früh", "", now, false, TaskPriority.Normal, null, null, null, false)) is not null, "A task was taken before the stored ones were read.");
                await Until(() => next.Ready(ProductivityModule.Tasks), "The tasks were not read after a restart.");
                Require(next.Tasks.Length == QuickTask.Limit, "Tasks got lost over a restart.");
                next.ClearDoneTasks();
                Require(next.Tasks.Length > 0 && next.Tasks.All(item => !item.Done), "Clearing the completed tasks took open ones along or left some.");
            }
            Console.WriteLine("PASS day: glance, invitations, quick entry, timer, tasks, encrypted calendar address, downloads.");

            async Task Type(string text)
            {
                entry.Text = text;
                entry.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(entry)!, 0, Key.Enter) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
                await Task.Delay(120);
                Require(entry.Text.Length == 0, $"\"{text}\" was not accepted.");
            }
            FrameworkElement Part(string name) => (FrameworkElement)island.FindName(name);
            string Text(string name) => ((TextBlock)island.FindName(name)).Text;
            T Find<T>(Func<T, bool> match) where T : DependencyObject => Descendants<T>((FrameworkElement)island.FindName("Day")).First(match);
            Button Named(string name) => Find<Button>(button => AutomationProperties.GetName(button) == name);
            bool Has(string name) => Descendants<Button>((FrameworkElement)island.FindName("Day")).Any(button => AutomationProperties.GetName(button) == name);

            async Task Save(string name)
            {
                HoldOpen(island);
                await Task.Delay(300);
                RequireSoftText(name, (FrameworkElement)island.FindName("Surface"));
                if (folder is null) return;
                var area = display.Bounds!.Value;
                if (CopyScreen(area.X + area.Width / 2 - 300, area.Y, 600, 520) is not { } image) return;
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var output = File.Create(Path.Combine(folder, name + ".png"));
                encoder.Save(output);
            }
        }
        finally
        {
            island.Close();
            behind.Close();
            if (Directory.Exists(profile)) Directory.Delete(profile, true);
        }

        static string Calendar(DateTimeOffset start) => $"BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//NexShell//QA//DE\r\nBEGIN:VEVENT\r\nUID:qa\r\nDTSTAMP:20260101T000000Z\r\nDTSTART:{start.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}\r\nDTEND:{start.UtcDateTime.AddHours(1):yyyyMMdd'T'HHmmss'Z'}\r\nSUMMARY:Training\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n";

        static void Require(bool passed, string message) { if (!passed) throw new InvalidOperationException(message); }

        static async Task Until(Func<bool> done, string message)
        {
            for (int i = 0; !done(); i++, await Task.Delay(50)) if (i > 100) throw new InvalidOperationException(message);
        }
    });
}
