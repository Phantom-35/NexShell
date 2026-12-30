using System.Net;
using System.Text.Json;
using NexShell.Core;

(string Name, Action Run)[] tests =
[
    ("Defaults and settings normalization", NormalizeSettings),
    ("Live glass matches sorted brightness samples and band averages", LensContrast),
    ("Liquid Glass places every kind of wallpaper", LensWallpaper),
    ("Liquid Glass bends at the rim and keeps text readable", LensRim),
    ("A few failures never turn a function off for good", PatienceForgets),
    ("Glass shows what lies below once for everyone, a later choice stays", LiveGlassMigration),
    ("Only absolute local executable syntax is accepted", ValidatePaths),
    ("Settings round-trip and replacement", RoundTrip),
    ("Corruption recovers a previous valid copy", Recover),
    ("A locked settings file is never replaced", Locked),
    ("A damaged settings file is kept aside", Damaged),
    ("Invalid settings fall back to defaults", InvalidSettings),
    ("Newer settings stay intact", PreserveNewer),
    ("A newer backup stays intact", PreserveNewerBackup),
    ("Failed write keeps the last saved file", PreserveOnFailure),
    ("Preferred, default and disconnected monitor resolution", ResolveMonitor),
    ("100% placement honors work area", PlaceAtStandardDpi),
    ("150% placement on a monitor left of and above primary", PlaceAtMixedDpi),
    ("Large overlays are clamped to the available work area", FitSmallDisplay),
    ("Version 1 executable pins migrate alongside catalog settings", MigrateDockSettings),
    ("Start pins, Dock pins and additional displays are independent", IndependentDockSettings),
    ("Catalog and legacy pins merge with active and minimized windows", MergeDockGroups),
    ("Distinct AppUserModelIDs retain separate groups", KeepDistinctProfiles),
    ("Missing catalog apps retain their pin and order", PreserveMissingPin),
    ("Drag reorder respects both insertion positions", ReorderDock),
    ("Launcher search ranks exact, accent-insensitive, abbreviated and mistyped names", LauncherSearch),
    ("Launcher learns context transitions, time and changing patterns", LauncherRanking),
    ("Launcher respects opt-in, pins, exclusions, removals and retention", LauncherPrivacy),
    ("Fullscreen geometry distinguishes monitor coverage from maximization", DetectFullscreen),
    ("Notch presents idle, active and paused media correctly", NotchContent),
    ("Notch prioritizes concurrent notices and expires them", NotchNoticePriority),
    ("Rapid volume updates coalesce and stale events are ignored", NotchCoalescing),
    ("Notch returns to current content when media changes under an alert", NotchLatestContent),
    ("Expanded and hidden Notch honor interaction priority", NotchInteraction),
    ("Notch follows or manually changes real session identity", NotchSessionSelection),
    ("Media controls are gated by flags and the valid seek interval", MediaCapabilities),
    ("Media position respects update time, playback and timeline limits", MediaTime),
    ("Low battery states require discharging and actual charge data", BatteryThresholds),
    ("Version 2 Dock preferences survive Notch settings migration", NotchSettingsMigration),
    ("Version 3 settings preserve shared displays until individually overridden", CustomizationMigration),
    ("Position and gap follow the work area on a negative portrait monitor at 150%", AlignedDisplay),
    ("Appearance bounds and presets preserve private preferences", NormalizeAppearance),
    ("Profiles round-trip without pins, displays, shortcuts or startup settings", ProfileRoundTrip),
    ("Profile import rejects unknown, ambiguous, oversized and invalid data", InvalidProfiles),
    ("Responsive Dock capacity reserves space for overflow", DockOverflow),
    ("Invalid shortcut combinations are dropped, preserving duplicate chords for conflict reporting", ShortcutValidation),
    ("Schema 4 migrates without enabling clipboard capture or changing stored Hotkeys", ProductivityMigration),
    ("Shelf accepts bounded unique local references and never modifies originals", ShelfReferences),
    ("History deduplicates, keeps favorites under capacity and expires all entries", ClipboardRetention),
    ("Clipboard only accepts bounded text or validated DIB and supports content search", ClipboardFormats),
    ("Atomic data files round-trip revisions, reject future schema and clear only owned files", ProductivityFiles),
    ("Reminder batches are ordered and delivered occurrences do not replay", ReminderSchedule),
    ("Local reminder input rejects spring DST gap and resolves autumn overlap", ReminderDaylightSaving),
    ("File drag protects Notch state and resumes the current media and alerts", ProductivityNotch),
    ("Island hover immediately reverses and explicit views stay open", IslandInteraction),
    ("Island return retains deliberate navigation across shape changes", IslandReturnNavigation),
    ("Mode profiles have bounded local actions and do not enter design exports", ModeProfiles),
    ("Modes ask for setup, keep their choices bounded and return the volume they borrowed", ModeSetup),
    ("Games are recognised by their store folder, not by fullscreen", GameFolders),
    ("An active profile takes precedence while media stays explicitly reachable", IslandPriority),
    ("Automatic gaming tolerates short focus switches and honors dismissal", GamingAutoTransitions),
    ("The way into the Dock is closed, starts at the window and ends at the tile", SuctionShape),
    ("The slimmer Dock keeps own measures", SlimDockMigration),
    ("Dock distance magnification is smooth and packs without overlap", DockLens),
    ("Island density distinguishes compact, album and detail surfaces", IslandGlassProfiles),
    ("Dock preview migration preserves previous choices and new defaults", DockPreviewMigration),
    ("Taskbar integration keeps an independent Windows reveal edge", SafeTaskbarMode),
    ("Taskbar lab lease restores only owned windows and rolls back failures", TaskbarLeaseRecovery),
    ("Taskbar replacement stops retrying after repeated failures", TaskbarRetries),
    ("Desktop icons keep their places when the Dock reserves space", IconPlaces),
    ("Each Dock lists its own windows and loses none", DockPerDisplay),
    ("Dock thumbnails fit negative monitor coordinates and preserve source aspect", ThumbnailPlacement),
    ("Black Island material round-trips independently of the Dock and preserves advanced glass settings", IslandMaterial),
    ("Version 5 receives neutral defaults while custom data and profiles survive", RedesignMigration),
    ("Schema 6 keeps glass settings and local widget options stay outside profiles", WidgetMigration),
    ("Weather parses temperatures, forecast intervals and optional rain", WeatherForecast),
    ("Weather guards disabled operation and honours cancellation and network errors", WeatherNetworking),
    ("ICS merges recurrence overrides and exclusions with localized all-day dates", CalendarRecurrence),
    ("Paused media leaves the resting Island after a while and returns with playback", PausedMediaRests),
    ("One typed line becomes a timer, a dated task or a plain task", QuickEntries),
    ("The day lists late, timed and open entries and the resting glance picks one", DayPlan),
    ("A named timer keeps its label, survives a restart and starts no pause", NamedTimer),
    ("Calendar addresses need HTTPS and keep years of old events out", CalendarSubscriptions),
    ("ICS validates input, bounds recurring events and accepts cancellation", CalendarLimits),
    ("World clock applies DST, date rollover and quarter-hour offsets", WorldClocks),
    ("Focus actions and delayed completion use monotonic deadlines exactly once", FocusTiming),
    ("Focus restart restores remaining time and handles clock skew and phase changes", FocusRecovery),
    ("Focus completion and media share the Island without disrupting drag or hiding", WidgetNotch),
    ("Focus quiet mode hides routine notices while retaining urgent and pairing notices", QuietFocusNotices),
    ("Phone setup is ready by default and stays outside design profiles", PhoneTests.Options),
    ("Pairing approval, rejection, expiry, replay, permissions and revocation", PhoneTests.Pairing),
    ("Transfer names, no overwriting, staged data, stream bounds and cancellation", PhoneTests.Transfers),
    ("Phone share reads the own Tailscale identity and leaves other shares alone", PhoneTests.Tunnel),
    ("Phone share admits only the own account over HTTPS and still requires pairing", PhoneTests.Shared),
    ("Phone in the home network seals every message and refuses foreign keys, replays and changes", PhoneTests.Sealed),
    ("Phone trackpad adds up parts of a pixel and never leaves a button down", PhoneTests.Pointer),
    ("Phone trackpad channel is sealed, ordered, single-use and releases on every ending", PhoneTests.PadChannel),
    ("Windows under a bar at the upper edge come down and fit small displays", WindowsBelowBar),
    ("Phone Connect limits places per device and turns foreign networks away unread", PhoneTests.Places),
    ("Phone Windows commands have fixed actions and finite, bounded arguments", PhoneTests.Commands),
    ("Real Kestrel TLS handles paired upload, download, host/origin checks and disconnect", PhoneTests.Https),
    ("Gaming options normalize and only opt-in activates an application", GamingTests.Options),
    ("RAM and VRAM use physical capacity and keep unknown measurements distinct", GamingTests.Hardware),
    ("PresentMon rows isolate process, track swapchain, and reject malformed values", GamingTests.Rows),
    ("Frame averages and slowest percentile require sufficient samples", GamingTests.Frames),
    ("Bounded histories, benchmark summary, and warning hysteresis", GamingTests.Session),
    ("One error goes on, a series restarts, a broken start stops", StartTests.Faults),
    ("Start joins doubled programs, groups its folders and leaves documents out", StartTests.Catalog),
    ("Start filters rely on what Windows knows", StartTests.Groups),
    ("Kept program pictures survive restarts, limits and damage", StartTests.Icons),
    ("Window buttons cover only a known strip and fit every display", CaptionTests.Run),
    ("Gaming alerts preserve higher-priority requests and file drops", GamingTests.Priority),
    ("Existing settings migration suppresses first-launch onboarding", BetaSettings),
    ("Official update metadata validates tags, source, channel, and release ordering", BetaReleases),
    ("Privacy defaults, microphone shortcut and profile exclusion", PrivacyTests.Defaults),
    ("Stream confirmation expires and does not override active interaction", PrivacyTests.Confirmations),
    ("RTSS snapshots match the process, validate bounds and expire", PrivacyTests.Frames),
    ("Live chat constrains identifiers, normalizes Unicode and deduplicates messages", PrivacyTests.Chat),
    ("OBS v5 loopback authenticates and confirms record, scene and audio requests", PrivacyTests.Obs)
];

static void IndependentDockSettings() => WithStore((folder, store) =>
{
    File.WriteAllText(Path.Combine(folder, "settings.json"), """
        {"version":13,"pins":["app:Calculator","app:Notepad"],"dockMonitorId":"LEFT",
         "notchMonitorId":"RIGHT","notchAutomaticMedia":false,"notchBluetooth":false}
        """);
    var previous = store.Load().Value;
    Equal(true, previous.Pins.SequenceEqual(["app:Calculator", "app:Notepad"]));
    Equal(0, previous.StartPins.Length);
    Equal(false, previous.DockOnAllDisplays);
    Equal(true, previous.ReserveReplacementDockSpace);
    var changed = previous with
    {
        StartPins = ["app:Notepad", "app:New", "app:notepad", @"..\invalid.exe"],
        ExtraDockMonitors = ["RIGHT", "right", ""],
        ReserveReplacementDockSpace = false,
        NotchBluetooth = false,
        Phone = previous.Phone with { Trackpad = false }
    };
    Equal(true, previous.NotchBluetooth && previous.Phone.Enabled && previous.Phone.Trackpad && previous.Privacy.Indicators);
    store.Save(changed.Normalize());
    var saved = store.Load().Value;
    Equal(true, saved.Pins.SequenceEqual(previous.Pins));
    Equal(true, saved.StartPins.SequenceEqual(["app:Notepad", "app:New"]));
    Equal(true, saved.ExtraDockMonitors.SequenceEqual(["RIGHT"]));
    Equal("LEFT", saved.DockMonitorId!);
    Equal("RIGHT", saved.NotchMonitorId!);
    Equal(false, saved.NotchAutomaticMedia);
    Equal(false, saved.NotchBluetooth || saved.Phone.Trackpad);
    Equal(false, saved.ReserveReplacementDockSpace);
    var monitor = new PixelRect(-1920, 0, 1920, 1080);
    Equal(true, TaskbarIntegration.CanReserveBottom(monitor, monitor, 0));
    Equal(false, TaskbarIntegration.CanReserveBottom(monitor, monitor with { Height = 1030 }, 0));
});

static void IslandReturnNavigation()
{
    var transition = new IslandReturn();
    transition.Begin((110, 340), 1000, 195);
    Equal(true, IslandLayout.IsExpanded(false, false, false, true, transition.Active));
    Equal(false, transition.Observe((110, 340), 1196));
    Equal(false, transition.Observe((112, 341), 1197));
    Equal(true, transition.Observe((116, 341), 1198));
    Equal(true, !IslandLayout.IsExpanded(false, false, false, true, transition.Active));
    transition.Begin((20, 20), 1200, 0);
    Equal(false, transition.Observe((20, 20), 1200));
    Equal(true, transition.Observe((24, 20), 1201));
}

static void TaskbarRetries()
{
    Equal(true, TaskbarIntegration.MayRetry([1000], 1000));
    Equal(true, TaskbarIntegration.MayRetry([1000, 2000], 2000));
    Equal(false, TaskbarIntegration.MayRetry([1000, 2000, 3000], 3000));
    Equal(true, TaskbarIntegration.MayRetry([1000, 2000, 400_000], 400_000));
}

static void IconPlaces()
{
    PixelRect[] areas = [new(0, 38, 1920, 972), new(1920, 38, 1920, 1092)];
    Equal(true, TaskbarIntegration.IconsFit([(0, 43), (1800, 875)], areas, 104));
    Equal(false, TaskbarIntegration.IconsFit([(0, 43), (0, 960)], areas, 104));
    Equal(false, TaskbarIntegration.IconsFit([(0, 5)], areas, 104));
    (PixelRect, int, int)[] moved = [(new(0, 0, 1920, 1080), 0, 38), (new(1920, 0, 1920, 1200), 0, 0)];
    Equal((120, 43), TaskbarIntegration.IconPlace((120, 5), moved));
    Equal((2000, 5), TaskbarIntegration.IconPlace((2000, 5), moved));
    Equal(true, TaskbarIntegration.SpaceChanges(new(), new() { MenuBar = true }));
    var before = new AppSettings { ReplaceTaskbar = true, ShowDock = true };
    Equal(true, TaskbarIntegration.SpaceChanges(before, before with { DockOnAllDisplays = true }));
    Equal(true, TaskbarIntegration.SpaceChanges(before, before with { ExtraDockMonitors = ["b"] }));
    Equal(false, TaskbarIntegration.SpaceChanges(before, before with { Theme = AppearanceMode.Light }));
    Equal(false, TaskbarIntegration.SpaceChanges(before with { ReplaceTaskbar = false }, before with { ReplaceTaskbar = false, DockOnAllDisplays = true }));
}

static void DockPerDisplay()
{
    var left = new PixelRect(0, 0, 1920, 1080);
    var right = new PixelRect(1920, 0, 1920, 1200);
    var third = new PixelRect(3840, 0, 1280, 720);
    TrackedWindow Window(nint handle) => new(handle, 1, "QA", null, "C:\\QA.exe", "QA", false, false);
    var windows = new[] { Window(1), Window(2), Window(3), Window(4) };
    var places = new Dictionary<nint, PixelRect> { [1] = left, [2] = right, [3] = third };
    string Show(PixelRect display, bool main) =>
        string.Join(",", DockModel.OnDisplay(windows, places, display, [left, right], main).Select(window => window.Handle));
    Equal("1,3,4", Show(left, true)); // No window gets lost without its own Dock.
    Equal("2", Show(right, false));
}

static void ModeProfiles()
{
    const string id = "0123456789ABCDEFGHIJKL";
    var profile = new ModeProfile { Id = Guid.NewGuid(), Name = " QA\n ", Apps = ["app:Test", "app:Test", "cmd /c echo test"],
        SpotifyPlaylist = "https://open.spotify.com/playlist/" + id + "?si=test", ResumeSpotify = true };
    var normalized = new AppSettings { Modes = [profile] }.Normalize();
    var clean = normalized.Modes.Single(p => p.Id == profile.Id);
    Equal(true, normalized.Modes.Length == 3 && clean.Name == "QA" && clean.Apps.SequenceEqual(["app:Test"]));
    Equal(true, clean.SpotifyPlaylist == id && ModeProfile.ParsePlaylist("https://third-party.example/" + id) is null);
    Equal(true, ModeProfile.IsSpotifySource("Spotify.exe") && !ModeProfile.IsSpotifySource("Other.Spotify.exe"));
    var design = AppearanceProfile.Capture("Public test", normalized);
    Equal(true, !JsonSerializer.Serialize(design).Contains(id, StringComparison.Ordinal));
}

static void ModeSetup()
{
    const string id = "0123456789ABCDEFGHIJKL";
    Equal(true, new AppSettings().Normalize().Modes.All(p => !p.Configured));
    Equal(id, ModeProfile.ParsePlaylist($"https://open.spotify.com/intl-de/playlist/{id}?si=x"));
    Equal(id, ModeProfile.ParsePlaylist("spotify:playlist:" + id));
    Equal<string?>(null, ModeProfile.ParsePlaylist($"https://open.spotify.com.example/playlist/{id}"));
    Equal<string?>(null, ModeProfile.ParsePlaylist($"https://open.spotify.com/album/{id}"));
    var gaming = ModeProfile.Defaults()[1] with { SpotifyPlaylist = id, PlaylistName = " Rock\n", Volume = 140, StartWithGame = true };
    var focus = ModeProfile.Defaults()[0] with { PlaylistName = "ohne Link", StartWithGame = true };
    var modes = new AppSettings { Modes = [gaming, focus] }.Normalize().Modes;
    var play = modes.Single(p => p.Id == ModeProfile.GamingId);
    var work = modes.Single(p => p.Id == ModeProfile.FocusId);
    Equal(true, play is { Configured: true, PlaylistName: "Rock", Volume: 100, StartWithGame: true });
    Equal(true, work is { Configured: false, PlaylistName: null, StartWithGame: false });

    Equal(true, PlaylistPage.Accept("Rock", null, null, TimeSpan.Zero));
    Equal(true, PlaylistPage.Accept("Rock", "Pop", "Rock", TimeSpan.Zero));
    Equal(false, PlaylistPage.Accept("Pop", "Pop", "Rock", TimeSpan.FromSeconds(20)));
    Equal(false, PlaylistPage.Accept("Pop", "Pop", null, TimeSpan.FromSeconds(1)));
    Equal(true, PlaylistPage.Accept("Pop", "Pop", null, TimeSpan.FromSeconds(5)));

    var run = new ModeRun(play, 0);
    run.Set(ModeStepKind.App, "Discord", ModeActionResult.Running, "app:a");
    run.Set(ModeStepKind.App, "Steam", ModeActionResult.Running, "app:b");
    run.Set(ModeStepKind.App, "Discord", ModeActionResult.AlreadyOpen, "app:a");
    Equal(true, run.Steps.Count == 2 && run.Steps[0].Result == ModeActionResult.AlreadyOpen);

    var borrowed = new BorrowedVolume("speaker", 70, 40);
    Equal<int?>(70, borrowed.Restore(new("speaker", 40, false)));
    Equal<int?>(null, borrowed.Restore(new("speaker", 55, false)));
    Equal<int?>(null, borrowed.Restore(new("headset", 40, false)));
    Equal<int?>(null, borrowed.Restore(null));
}

static void GameFolders()
{
    Equal(true, GameLibrary.IsGame(@"D:\SteamLibrary\steamapps\common\Portal 2\portal2.exe"));
    Equal(true, GameLibrary.IsGame(@"C:\Riot Games\VALORANT\live\VALORANT.exe"));
    Equal(false, GameLibrary.IsGame(@"C:\Riot Games\Riot Client\RiotClientServices.exe"));
    Equal(false, GameLibrary.IsGame(@"C:\Program Files (x86)\Steam\steamapps\common\wallpaper_engine\wallpaper64.exe"));
    Equal(false, GameLibrary.IsGame(@"C:\Program Files\Google\Chrome\Application\chrome.exe"));
    Equal(true, GameLibrary.IsGame(@"C:\Spiele\mein.exe", ["MEIN.exe"]));
    Equal(false, GameLibrary.IsGame(null));
}

static void PausedMediaRests()
{
    var notch = new NotchState();
    var playing = ExampleTrack(1, title: "Test");
    var paused = playing with { Status = Playback.Paused };
    notch.SetMedia(new([playing], 1));
    Equal<long?>(null, notch.Present(0, true).MediaRests ? 1 : notch.NextExpiry);
    notch.SetMedia(new([paused], 1));
    Equal(paused, notch.Present(1000, true).Media);
    Equal<long?>(1000 + NotchState.PauseMilliseconds, notch.NextExpiry);
    var rest = notch.Present(1000 + NotchState.PauseMilliseconds, true);
    Equal<MediaItem?>(null, rest.Media);
    Equal(true, rest.MediaRests);
    Equal<long?>(null, notch.NextExpiry);
    notch.Expanded = true;
    Equal(paused, notch.Present(400_000, true).Media);
    notch.Expanded = false;
    notch.SetMedia(new([playing], 1));
    Equal(playing, notch.Present(500_000, true).Media);
    notch.SetMedia(new([paused], 1));
    Equal(paused, notch.Present(500_001, true).Media);
    notch.Notify(NotchNoticeKind.Focus, "Pizza", "", 500_010, 60_000);
    notch.Seen(501_000);
    Equal<NotchNotice?>(null, notch.Present(505_001, true).Notice);
}

static void QuickEntries()
{
    // A Saturday, 14:00.
    var local = new DateTime(2026, 12, 26, 14, 0, 0);
    var now = new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
    Timer("10 min Pizza", "Pizza", 600);
    Timer("Timer 5 Minuten", "", 300);
    Timer("Wäsche in 45 min", "Wäsche", 2700);
    Timer("1,5 h Lernen", "Lernen", 5400);
    Timer("90 sek Zähne putzen", "Zähne putzen", 90);
    Task("Brot kaufen", "Brot kaufen", null, null);
    Task("3 Eier kaufen", "3 Eier kaufen", null, null);
    Task("10 Minis kaufen", "10 Minis kaufen", null, null);
    Task("Karte für guten Morgen malen", "Karte für guten Morgen malen", null, null);
    Task("morgen", "morgen", null, null);
    Task("morgen 15 Uhr Zahnarzt", "Zahnarzt", new(2026, 12, 27), new(15, 0));
    Task("Zahnarzt morgen um 15:30", "Zahnarzt", new(2026, 12, 27), new(15, 30));
    Task("Müll rausbringen heute abend", "Müll rausbringen", new(2026, 12, 26), new(19, 0));
    Task("Anrufen um 13 Uhr", "Anrufen", new(2026, 12, 27), new(13, 0));
    Task("Anrufen um 18", "Anrufen", new(2026, 12, 26), new(18, 0));
    Task("Freitag Bericht abgeben", "Bericht abgeben", new(2027, 1, 1), null);
    Task("Samstag Einkaufen", "Einkaufen", new(2027, 1, 2), null);
    Task("Steuer 15.1.", "Steuer", new(2027, 1, 15), null);
    Task("Unfug 32.13.", "Unfug 32.13.", null, null);
    Task("Pack tomorrow at 7 am", "Pack", new(2026, 12, 27), new(7, 0));
    var longer = QuickEntry.Parse("5 Stunden Braten", now)!;
    Equal<int?>(null, longer.TimerSeconds);
    Equal(now.AddHours(5), longer.RemindAt!.Value);
    Equal(now.AddMinutes(10), QuickEntry.Parse("10 min Pizza", now)!.AsReminder(now, "Timer").RemindAt!.Value);
    Equal<QuickEntry?>(null, QuickEntry.Parse("   ", now));

    void Timer(string text, string title, int seconds)
    {
        var entry = QuickEntry.Parse(text, now)!;
        Equal(title, entry.Title);
        Equal<int?>(seconds, entry.TimerSeconds);
    }
    void Task(string text, string title, DateOnly? due, TimeOnly? time)
    {
        var entry = QuickEntry.Parse(text, now)!;
        Equal(title, entry.Title);
        Equal(due, entry.Due);
        Equal(time, entry.RemindAt is { } at ? TimeOnly.FromDateTime(at.LocalDateTime) : null);
        Equal<int?>(null, entry.TimerSeconds);
    }
}

static void DayPlan()
{
    var local = new DateTime(2026, 12, 26, 14, 0, 0);
    var now = new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
    var today = DateOnly.FromDateTime(local);
    AgendaEvent[] events = [new("Training", now.AddMinutes(50), now.AddMinutes(90), false, null), new("Ferien", now.AddDays(-2), now.AddDays(3), true, null),
        new("Vorbei", now.AddHours(-3), now.AddHours(-2), false, null), new("Später", now.AddDays(4), now.AddDays(4), false, null)];
    QuickTask[] tasks = [Make("Offen"), Make("Gestern") with { Due = today.AddDays(-1) }, Make("Fertig") with { Done = true, Due = today },
        Make("Anruf") with { Due = today, RemindAt = now.AddMinutes(20) }];
    Equal("Gestern,Anruf,Training,Ferien,Offen", string.Join(",", IslandDay.Plan(events, tasks, now, 9).Select(row => row.Title)));
    Equal(2, IslandDay.Plan(events, tasks, now, 2).Length);
    Equal(GlanceKind.Reminder, IslandDay.Glance(events, tasks, null, now)!.Kind);
    Equal("Training", IslandDay.Glance(events, [], null, now)!.Title);
    Equal(1, IslandDay.Glance([], [tasks[0], tasks[1]], null, now)!.Number);
    var weather = new WeatherReport(new("Ort", 1, 1), now, "Europe/Berlin", 6.6, 5, 1, null, 3, [], []);
    Equal(7, IslandDay.Glance([], [tasks[0]], weather, now)!.Number);
    Equal<IslandGlance?>(null, IslandDay.Glance([], [], weather, now.AddHours(3)));
    var known = new HashSet<(string, DateTimeOffset)>();
    Equal<AgendaEvent?>(null, IslandDay.Announce(events, now, TimeSpan.FromMinutes(10), known));
    Equal("Training", IslandDay.Announce(events, now.AddMinutes(41), TimeSpan.FromMinutes(10), known)?.Title);
    Equal<AgendaEvent?>(null, IslandDay.Announce(events, now.AddMinutes(42), TimeSpan.FromMinutes(10), known));

    QuickTask Make(string title) => new(Guid.NewGuid(), title, "", now, false, TaskPriority.Normal, null, null, null, false);
}

static void NamedTimer()
{
    var utc = DateTimeOffset.UtcNow;
    var timer = new FocusSession();
    timer.Start(FocusPhase.Timer, 600, 0, "Pizza");
    var next = new FocusSession();
    next.Restore(timer.Capture(1000, utc), 0, utc);
    Equal("Pizza", next.Label);
    Equal<FocusPhase?>(FocusPhase.Timer, next.Advance(700_000, new() { AutoAdvance = true }));
    Equal(false, next.Active);
    Equal(0, next.Cycles);
    next.Start(FocusPhase.Focus, 60, 0, "Pizza");
    Equal<string?>(null, next.Label);
}

static void CalendarSubscriptions()
{
    Equal("https://calendar.example.com/private/basic.ics", CalendarAddress.Read(" webcal://calendar.example.com/private/basic.ics ")?.AbsoluteUri);
    foreach (var bad in new[] { "http://calendar.example.com/a.ics", "file:///C:/a.ics", "https://user:pw@example.com/a.ics", "https://localhost/a.ics", "https://127.0.0.1/a.ics", "", "Kalender" })
        Equal<Uri?>(null, CalendarAddress.Read(bad));
    var now = new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);
    var text = new System.Text.StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//NexShell//Test//EN\r\n");
    for (int i = 0; i < 4000; i++) Event($"old{i}", now.AddDays(-20 - i % 2000), "");
    Event("birthday", new(1980, 3, 12, 9, 0, 0, TimeSpan.Zero), "RRULE:FREQ=YEARLY\r\n");
    Event("daily", new(2015, 1, 1, 9, 0, 0, TimeSpan.Zero), "RRULE:FREQ=DAILY\r\n");
    Event("weekly", new(2012, 1, 5, 9, 0, 0, TimeSpan.Zero), "RRULE:FREQ=WEEKLY\r\n");
    text.Append("END:VCALENDAR\r\n");
    var clock = System.Diagnostics.Stopwatch.StartNew();
    var agenda = WidgetCalendar.Parse(text.ToString(), now);
    Equal(true, clock.ElapsedMilliseconds < 8000);
    Equal(1, agenda.Events.Count(item => item.Title == "birthday"));
    Equal(true, agenda.Events.Count(item => item.Title == "daily") is 13 or 14);
    Equal(2, agenda.Events.Count(item => item.Title == "weekly"));
    Equal(0, agenda.Events.Count(item => item.Title.StartsWith("old")));

    void Event(string name, DateTimeOffset start, string rule) => text.Append($"BEGIN:VEVENT\r\nUID:{name}\r\nDTSTAMP:20260101T000000Z\r\nDTSTART:{start.UtcDateTime:yyyyMMdd'T'HHmmss'Z'}\r\nDTEND:{start.UtcDateTime.AddHours(1):yyyyMMdd'T'HHmmss'Z'}\r\n{rule}SUMMARY:{name}\r\nEND:VEVENT\r\n");
}

static void IslandPriority()
{
    Equal(true, NotchState.Activity(ModeKind.Focus, true, Playback.Playing, false) == IslandActivity.Focus);
    Equal(true, NotchState.Activity(null, true, Playback.Playing, false) == IslandActivity.Gaming);
    Equal(true, NotchState.Activity(ModeKind.Gaming, true, Playback.Paused, true) == IslandActivity.Media);
    Equal(IslandActivity.Media, NotchState.Activity(null, false, Playback.Paused, false));
    Equal(IslandActivity.Home, NotchState.Activity(null, false, Playback.Stopped, false));
    Equal(IslandActivity.Focus, NotchState.Activity(ModeKind.Focus, false, Playback.Paused, false));
}

static void GamingAutoTransitions()
{
    var gate = new GamingAutoGate();
    gate.Observe(42, 0);
    Equal<int?>(null, gate.Active);
    gate.Observe(42, 850);
    Equal<int?>(42, gate.Active);
    gate.Observe(null, 1000);
    gate.Observe(42, 3000);
    Equal<int?>(42, gate.Active);
    gate.Dismiss(42);
    gate.Observe(42, 4500);
    Equal<int?>(null, gate.Active);
    gate.Observe(12, 4600);
    gate.Observe(12, 5600);
    Equal<int?>(12, gate.Active);
    gate.Observe(null, 6000);
    gate.Observe(null, 9500);
    Equal<int?>(null, gate.Active);
}

int failures = 0;
foreach (var (name, run) in tests)
{
    try
    {
        run();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception ex)
    {
        failures++;
        Console.Error.WriteLine($"FAIL {name}: {ex.Message}");
    }
}
Console.WriteLine($"{tests.Length - failures}/{tests.Length} checks passed.");
return failures == 0 ? 0 : 1;

static void IslandGlassProfiles()
{
    foreach (bool light in new[] { false, true })
    {
        double compact = AdaptiveGlass.Opacity(GlassDensity.Compact, 85, light);
        double media = AdaptiveGlass.Opacity(GlassDensity.Media, 85, light);
        double expanded = AdaptiveGlass.Opacity(GlassDensity.Expanded, 85, light);
        Equal(true, compact < expanded && compact < media);
        double min = AdaptiveGlass.Opacity(GlassDensity.Compact, 0, light);
        Equal(true, min >= (light ? .60 : .55) && min < compact);
        Equal(true, AdaptiveGlass.Opacity(GlassDensity.Expanded, 999, light) <= .86);
        Equal(true, AdaptiveGlass.Opacity(GlassDensity.Launcher, 90, light) > AdaptiveGlass.Opacity(GlassDensity.Dock, 90, light));
        Equal(true, AdaptiveGlass.Opacity(GlassDensity.Controls, 100, light) < .78);
    }
}

static void DockPreviewMigration() => WithStore((folder, store) =>
{
    Equal(true, store.Load().Value.DockPreviews);
    string file = Path.Combine(folder, "settings.json");
    File.WriteAllText(file, """{"version":11}""");
    Equal(false, store.Load().Value.DockPreviews);
    File.WriteAllText(file, """{"version":11,"dockPreviews":true}""");
    Equal(true, store.Load().Value.DockPreviews);
    File.WriteAllText(file, """{"version":11,"dockPreviews":false}""");
    Equal(false, store.Load().Value.DockPreviews);
    store.Save(store.Load().Value);
    Equal(false, store.Load().Value.DockPreviews);
});

static void TaskbarLeaseRecovery()
{
    TaskbarIdentity visible = new(101, 42, 1000);
    TaskbarIdentity hidden = new(102, 42, 1000);
    var windows = new TaskbarFixture();
    windows.Windows[visible] = true;
    windows.Windows[hidden] = false;
    var lease = new TaskbarLease(windows);
    var reservation = new TaskbarReservation();
    Equal(true, lease.TryAcquire(() => reservation));
    Equal(true, lease.StillOwned());
    Equal(false, windows.Windows[visible]);
    var replacement = visible with { ProcessStart = 2000 };
    windows.Windows.Remove(visible);
    windows.Windows[replacement] = true;
    Equal(false, lease.StillOwned());
    Equal(true, lease.Restore());
    Equal(true, reservation.Removed);
    Equal(false, windows.Windows[hidden]);
    Equal(false, windows.Changes.Contains((replacement, true)));

    TaskbarIdentity[] checkpoint = [];
    Equal(true, lease.TryAcquire(() => new TaskbarReservation(), targets =>
    {
        Equal(true, windows.Windows[replacement]);
        checkpoint = targets;
    }));
    Equal(true, checkpoint.SequenceEqual([replacement]));
    Equal(true, TaskbarLease.RestoreWindow(windows, checkpoint[0]));
    Equal(true, windows.Windows[replacement]);
    Equal(true, lease.Restore());

    Equal(false, lease.TryAcquire(() => null));
    Equal(true, windows.Windows[replacement]);
    windows.FailHideAfterApplying = true;
    windows.DenyRestore = true;
    Equal(false, lease.TryAcquire(() => new TaskbarReservation()));
    Equal(false, windows.Windows[replacement]);
    Equal(false, lease.Restore());
    windows.DenyRestore = false;
    Equal(true, lease.Restore());
    Equal(true, windows.Windows[replacement]);
    Equal(true, lease.Restore());
    Equal(new PixelRect(-1920, 1006, 1920, 74), TaskbarIntegration.ReserveBottom(new(-1920, 0, 1920, 1080), 74));
    var secondary = new PixelRect(-1920, -180, 1920, 1080);
    Equal(true, TaskbarIntegration.CanReserveBottom(secondary, secondary, 74));
    Equal(false, TaskbarIntegration.CanReserveBottom(secondary, secondary with { Height = 1032 }, 74));
    Equal(false, TaskbarIntegration.CanReserveBottom(secondary, secondary, 500));
    Equal(4, TaskbarIntegration.DockGap(TaskbarMode.WindowsAutoHide, 30, false, replacing: true));
    Equal(0, TaskbarIntegration.DockGap(TaskbarMode.WindowsAutoHide, 30, true, replacing: true));
}

static void SafeTaskbarMode()
{
    Equal(TaskbarMode.Coexist, new AppSettings().TaskbarIntegration);
    Equal(false, new AppSettings().ReplaceTaskbar);
    Equal(true, new AppSettings { ReplaceTaskbar = true }.Normalize().ReplaceTaskbar);
    Equal(false, new AppSettings().EarlyStartup);
    Equal(TaskbarMode.Coexist, (new AppSettings { TaskbarIntegration = (TaskbarMode)10 }).Normalize().TaskbarIntegration);
    Equal(0, TaskbarIntegration.DockGap(TaskbarMode.Coexist, 8, true));
    Equal(8, TaskbarIntegration.DockGap(TaskbarMode.Coexist, 8, false));
    Equal(12, TaskbarIntegration.DockGap(TaskbarMode.WindowsAutoHide, 8, true));
    Equal(24, TaskbarIntegration.DockGap(TaskbarMode.WindowsAutoHide, 24, false));
}

static void ThumbnailPlacement()
{
    var area = new PixelRect(-900, -450, 900, 850);
    var left = DockPreviewPlacement.Fit(area, -890, 325, 1.5, 12);
    Equal(3, left.Count);
    Equal(new PixelRect(-900, 76, 843, 237), left.Bounds);
    var right = DockPreviewPlacement.Fit(area, -5, 325, 1.5, 2);
    Equal(-570, right.Bounds.X);
    Equal(0, DockPreviewPlacement.Fit(area, -200, -390, 1.5, 3).Count);
    Equal(0, DockPreviewPlacement.Fit(area, -200, 325, 1.5, 0).Count);
    Equal(new PixelRect(20, 33, 180, 90), DockPreviewPlacement.Letterbox(new(20, 20, 180, 116), 1440, 720));
    Equal(default, DockPreviewPlacement.Letterbox(new(0, 0, 100, 100), 0, 300));
}

static void LauncherSearch()
{
    Equal(true, LauncherModel.SearchScore("Éditeur", "editeur") > LauncherModel.SearchScore("Éditeur avancé", "editeur"));
    Equal(true, LauncherModel.SearchScore("Visual Studio Code", "vsc") > LauncherModel.SearchScore("Visual Studio Code", "visaul studio"));
    Equal(true, LauncherModel.SearchScore("Visual Studio Code", "visaul studio") > 0);
    Equal(true, LauncherModel.SearchScore("Windows Notepad", "notpad") > 0);
    Equal(-1, LauncherModel.SearchScore("Windows Notepad", "zzzzzz"));
    Equal(new PixelRect(-1920, 0, 1920, 34), OverlayPlacement.Calculate(new(-1920, 0, 1920, 34), 1920, 34, 96, OverlayEdge.Top, 0, OverlayAlignment.Stretch));
    Equal(false, new AppSettings().MenuBar);
}

static void LauncherRanking()
{
    InstalledApp[] apps = [new("app:editor", "Editor", null), new("app:term", "Terminal", null), new("app:music", "Music", null)];
    var now = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
    LauncherUse[] events = Enumerable.Range(1, 5).Select(day => new LauncherUse("app:term", now.AddDays(-day), "app:editor"))
        .Concat(Enumerable.Range(1, 5).Select(day => new LauncherUse("app:music", now.AddDays(-day).AddHours(9))))
        .ToArray();
    var morning = LauncherModel.Recommend(apps, [], events, now, TimeZoneInfo.Utc, null, true);
    var later = LauncherModel.Recommend(apps, [], events, now.AddHours(9), TimeZoneInfo.Utc, null, true);
    Equal("app:term", morning[0].App.Key);
    Equal("app:music", later[0].App.Key);
    var afterEditor = LauncherModel.Recommend(apps, [], events, now.AddHours(9), TimeZoneInfo.Utc, "app:editor", true);
    Equal("app:term", afterEditor[0].App.Key);
    Equal(LauncherReason.Sequence, afterEditor[0].Reason);
    LauncherUse[] newUses = [.. events, .. Enumerable.Range(1, 20).Select(hour =>
        new LauncherUse("app:editor", now.AddMinutes(-hour)))];
    Equal("app:editor", LauncherModel.Recommend(apps, [], newUses, now, TimeZoneInfo.Utc, null, true)[0].App.Key);
}

static void LauncherPrivacy()
{
    var now = DateTimeOffset.UtcNow;
    InstalledApp[] apps = [new("app:editor", "Editor", null), new("app:term", "Terminal", null)];
    LauncherUse[] events = [new("app:term", now.AddDays(-31)), new("app:term", now.AddSeconds(1)),
        new("app:removed", now.AddMinutes(-1)), new("app:editor", now.AddMinutes(-1)), new("app:editor", default, Excluded: true)];
    var normalized = LauncherModel.Normalize(events, now);
    Equal(2, normalized.Length);
    Equal(LauncherModel.Limit, LauncherModel.Normalize(Enumerable.Repeat(new LauncherUse("app:term", now),
        LauncherModel.Limit + 5).ToArray(), now).Length);
    var cold = LauncherModel.Recommend(apps, ["app:term", "app:removed"], events, now, TimeZoneInfo.Utc, null, false);
    Equal(1, cold.Length);
    Equal(LauncherReason.Pinned, cold[0].Reason);
    Equal(0, LauncherModel.Recommend(apps, ["app:editor"], events, now, TimeZoneInfo.Utc, null, true).Length);
    Equal(false, new AppSettings().Normalize().LauncherLearning);
    WithStore((folder, _) =>
    {
        var storage = new ProductivityStore<LauncherUse>(Path.Combine(folder, "launcher.dpapi"), 4096,
            items => LauncherModel.Normalize(items, now));
        storage.Write(normalized);
        Equal(2, storage.Read().Items.Length);
        storage.Delete();
        Equal(0, storage.Read().Items.Length);
    });
}

static void LensWallpaper()
{
    var first = new PixelRect(0, 0, 1920, 1080);
    var second = new PixelRect(1920, 0, 1920, 1200);
    var all = new PixelRect(0, 0, 3840, 1200);
    Equal((0d, 0d, 3840d, 1200d), WallpaperPlacement.Place(WallpaperFit.Span, 3840, 1200, first, all).Single());
    Equal((-1920d, 0d, 3840d, 1200d), WallpaperPlacement.Place(WallpaperFit.Span, 3840, 1200, second, all).Single());
    Equal((0d, -420d, 1920d, 1920d), WallpaperPlacement.Place(WallpaperFit.Fill, 100, 100, first, all).Single());
    Equal((420d, 0d, 1080d, 1080d), WallpaperPlacement.Place(WallpaperFit.Fit, 100, 100, first, all).Single());
    Equal((0d, 0d, 1920d, 1080d), WallpaperPlacement.Place(WallpaperFit.Stretch, 100, 100, first, all).Single());
    Equal((910d, 490d, 100d, 100d), WallpaperPlacement.Place(WallpaperFit.Center, 100, 100, first, all).Single());
    Equal(4, WallpaperPlacement.Place(WallpaperFit.Tile, 1000, 1000, first, all).Count());
    Equal(-920d, WallpaperPlacement.Place(WallpaperFit.Tile, 1000, 1000, second, all).First().X);
    Equal(0, WallpaperPlacement.Place(WallpaperFit.Fill, 0, 100, first, all).Count());
}

static void LensContrast()
{
    var random = new Random(368);
    foreach (int columns in new[] { 1, 7, 20, 275, 549 })
    {
        int band = columns * 3;
        var light = new byte[24 * band];
        for (int run = 0; run < 6; run++)
        {
            if (run == 1) Array.Fill(light, byte.MaxValue);
            if (run >= 2) random.NextBytes(light);
            if (run == 3) light.AsSpan(0, band).Clear();
            if (run == 4) light.AsSpan(band, band).Fill(byte.MaxValue);
            var sorted = light.Order().ToArray();
            int skip = light.Length / 20;
            var counts = new int[256];
            foreach (byte value in light) counts[value]++;
            Equal(((int)sorted[skip], (int)sorted[^(skip + 1)]), LensModel.Percentiles(counts, light.Length));
            var means = light.Chunk(band).Select(row => row.Average(value => (double)value)).ToArray();
            Equal((Math.Min(sorted[skip], means.Min()) / 255, Math.Max(sorted[^(skip + 1)], means.Max()) / 255),
                LensModel.Contrast(light, band));
        }
    }
}

static void LensRim()
{
    var (depth, shift) = LensModel.Rim(60);
    Equal(true, LensModel.Bend(0, depth, shift) > LensModel.Bend(depth / 2, depth, shift));
    Equal(0d, LensModel.Bend(depth, depth, shift));
    for (double dark = 0; dark <= 1; dark += .1)
        for (double bright = dark; bright <= 1; bright += .1)
        {
            var night = LensModel.Range(dark, bright, false);
            Equal(true, bright * night.Gain + night.Lift <= .44);
            var day = LensModel.Range(dark, bright, true);
            Equal(true, dark * day.Gain + day.Lift >= .69);
            foreach (var tone in new[] { (0d, 0d, 0d), (1d, 1d, 1d), (.9, .1, .1), (.1, .9, .1), (.05, .05, .9), (.9, .8, .1), (.5, .5, .5) })
            {
                var shade = LensModel.Shade(dark, bright, tone, false);
                Equal(true, bright * (1 - shade.Cover) + shade.Cover * LensModel.Luminance((shade.Red, shade.Green, shade.Blue)) <= .44);
                shade = LensModel.Shade(dark, bright, tone, true);
                Equal(true, dark * (1 - shade.Cover) + shade.Cover * LensModel.Luminance((shade.Red, shade.Green, shade.Blue)) >= .68);
            }
        }
}

static void NormalizeSettings()
{
    var settings = new AppSettings
    {
        NotchScale = int.MinValue, DockScale = int.MaxValue, Theme = (AppearanceMode)999,
        Accent = (AccentTone)999, MonitorId = "  ",
        Pins = [@"C:\Apps\Tool.exe", @"c:\apps\tool.EXE", "relative.exe", .. Enumerable.Range(1, AppSettings.MaxPins + 5).Select(n => $@"D:\{n}.exe")]
    }.Normalize();
    Equal(AppSettings.MinScale, settings.NotchScale);
    Equal(AppSettings.MaxScale, settings.DockScale);
    Equal(AppearanceMode.Dark, settings.Theme);
    Equal(AccentTone.Neutral, settings.Accent);
    Equal<string?>(null, settings.MonitorId);
    Equal(AppSettings.MaxPins, settings.Pins.Length);
    Equal(@"C:\Apps\Tool.exe", settings.Pins[0]);
    Equal(@"D:\1.exe", settings.Pins[1]);
}

static void ValidatePaths()
{
    Equal(true, AppSettings.IsExecutablePath(@"C:\Program Files\Test.EXE"));
    foreach (string? path in new[] { null, "app.exe", @"\\host\share\app.exe", @"\\?\C:\app.exe",
        @"C:app.exe", @"C:\app.exe:alternate.exe", @"C:\app.bat", "C:\\bad\nname.exe" })
    {
        Equal(false, AppSettings.IsExecutablePath(path));
    }
}

static void RoundTrip() => WithStore((folder, store) =>
{
    var first = store.Load();
    Equal(SettingsLoadStatus.Ready, first.Status);
    Equal(100, first.Value.NotchScale);
    store.Save(first.Value with { Theme = AppearanceMode.Light, NotchScale = 135, ShowDock = false,
        MonitorId = "display 2", Pins = [@"C:\Tools\My App.exe"] });
    store.Save(store.Load().Value with { DockScale = 85, Accent = AccentTone.Coral });
    var latest = new SettingsStore(folder).Load();
    Equal(SettingsLoadStatus.Ready, latest.Status);
    Equal(AppearanceMode.Light, latest.Value.Theme);
    Equal(135, latest.Value.NotchScale);
    Equal(85, latest.Value.DockScale);
    Equal(false, latest.Value.ShowDock);
    Equal("display 2", latest.Value.MonitorId);
    Equal(AccentTone.Coral, latest.Value.Accent);
    Equal(@"C:\Tools\My App.exe", latest.Value.Pins.Single());
    Equal(true, File.Exists(Path.Combine(folder, "settings.json.bak")));
    Equal(0, Directory.GetFiles(folder, "*.tmp").Length);
});

static void Recover() => WithStore((folder, store) =>
{
    store.Save(new AppSettings { DockScale = 85 });
    store.Save(new AppSettings { DockScale = 130 });
    var path = Path.Combine(folder, "settings.json");
    File.WriteAllText(path, "{");
    var recovered = store.Load();
    Equal(SettingsLoadStatus.Recovered, recovered.Status);
    Equal(85, recovered.Value.DockScale);
    store.Save(recovered.Value with { DockScale = 90 });
    File.WriteAllText(path, "{");
    Equal(85, store.Load().Value.DockScale);
});

static void Locked() => WithStore((folder, store) =>
{
    store.Save(new AppSettings { DockScale = 85 });
    store.Save(new AppSettings { DockScale = 130 });
    var path = Path.Combine(folder, "settings.json");
    var before = File.ReadAllText(path);
    using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        Equal(85, store.Load().Value.DockScale);
    bool refused = false;
    try { store.Save(new AppSettings { DockScale = 90 }); } catch (InvalidOperationException) { refused = true; }
    Equal(true, refused);
    Equal(before, File.ReadAllText(path));
    // Held for a moment only: the start waits for it.
    var hold = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
    _ = Task.Delay(250).ContinueWith(_ => hold.Dispose());
    Equal(130, store.Load().Value.DockScale);
    store.Save(new AppSettings { DockScale = 90 });
    Equal(90, store.Load().Value.DockScale);
});

static void Damaged() => WithStore((folder, store) =>
{
    File.WriteAllText(Path.Combine(folder, "settings.json"), "{ my pins");
    store.Save(store.Load().Value);
    store.Save(new AppSettings { DockScale = 90 });
    Equal("{ my pins", File.ReadAllText(Path.Combine(folder, "settings.json.broken")));
});

static void InvalidSettings() => WithStore((folder, store) =>
{
    foreach (string contents in new[] { "{", "[]", "null", "{\"version\":\"1\"}", "{\"version\":-1}", "{\"notchScale\":null}" })
    {
        File.WriteAllText(Path.Combine(folder, "settings.json"), contents);
        var fallback = store.Load();
        Equal(SettingsLoadStatus.DefaultsAfterError, fallback.Status);
        Equal(100, fallback.Value.NotchScale);
    }
});

static void PreserveNewer() => WithStore((folder, store) =>
{
    var path = Path.Combine(folder, "settings.json");
    const string future = """{"version":99,"futureValue":true}""";
    File.WriteAllText(path, future);
    Equal(SettingsLoadStatus.TooNew, store.Load().Status);
    try
    {
        store.Save(new());
        throw new Exception("Save must refuse a future schema.");
    }
    catch (InvalidOperationException) { }
    Equal(future, File.ReadAllText(path));
});

static void PreserveNewerBackup() => WithStore((folder, store) =>
{
    store.Save(new AppSettings { NotchScale = 110 });
    var backup = Path.Combine(folder, "settings.json.bak");
    const string future = """{"version":99}""";
    File.WriteAllText(backup, future);
    var loaded = store.Load();
    Equal(SettingsLoadStatus.TooNew, loaded.Status);
    Equal(110, loaded.Value.NotchScale);
    try
    {
        store.Save(new());
        throw new Exception("Save must refuse a future backup schema.");
    }
    catch (InvalidOperationException) { }
    Equal(future, File.ReadAllText(backup));
});

static void PreserveOnFailure() => WithStore((folder, store) =>
{
    store.Save(new AppSettings { DockScale = 90 });
    using (File.Open(Path.Combine(folder, "settings.json"), FileMode.Open, FileAccess.Read, FileShare.None))
    {
        try
        {
            store.Save(new AppSettings { DockScale = 120 });
            throw new Exception("Replacement must fail while the file is exclusively open.");
        }
        catch (IOException) { }
    }
    Equal(90, store.Load().Value.DockScale);
    Equal(0, Directory.GetFiles(folder, "*.tmp").Length);
});

static void ResolveMonitor()
{
    var primary = new Display("one", "Primary", true, new(0, 0, 1920, 1040));
    var secondary = new Display("two", "Secondary", false, new(-1920, -300, 1920, 1080));
    Equal(primary, OverlayPlacement.Resolve([secondary, primary], null));
    Equal(secondary, OverlayPlacement.Resolve([primary, secondary], "two"));
    Equal(primary, OverlayPlacement.Resolve([primary], "two"));
    Equal(secondary, OverlayPlacement.Resolve([secondary], "missing"));
    Equal<Display?>(null, OverlayPlacement.Resolve([], null));
}

static void PlaceAtStandardDpi()
{
    var work = new PixelRect(48, 0, 1872, 1032);
    Equal(new PixelRect(762, 8, 444, 171), OverlayPlacement.Calculate(work, 444, 171, 96, OverlayEdge.Top));
    Equal(new PixelRect(914, 959, 139, 65), OverlayPlacement.Calculate(work, 139, 65, 96, OverlayEdge.Bottom));
}

static void PlaceAtMixedDpi()
{
    var work = new PixelRect(-1920, -450, 1920, 1130);
    Equal(new PixelRect(-1293, -438, 666, 256), OverlayPlacement.Calculate(work, 444, 171, 144, OverlayEdge.Top));
    Equal(new PixelRect(-1064, 570, 208, 98), OverlayPlacement.Calculate(work, 139, 65, 144, OverlayEdge.Bottom));
}

static void FitSmallDisplay()
{
    Equal(new PixelRect(13, 22, 34, 30), OverlayPlacement.Calculate(new(5, 22, 50, 38), 500, 300, 96, OverlayEdge.Bottom));
    Equal(new PixelRect(-5, -2, 1, 1), OverlayPlacement.Calculate(new(-5, -2, 1, 1), 500, 300, 96, OverlayEdge.Top));
}

static void MigrateDockSettings() => WithStore((folder, store) =>
{
    File.WriteAllText(Path.Combine(folder, "settings.json"), """
        {"version":1,"pins":["C:\\Tools\\Legacy.exe"],"showNotch":false}
        """);
    var previous = store.Load();
    Equal(SettingsLoadStatus.Ready, previous.Status);
    Equal(AppSettings.CurrentVersion, previous.Value.Version);
    Equal(false, previous.Value.ShowNotch);
    Equal(true, previous.Value.DockHideInFullscreen);
    store.Save(previous.Value with
    {
        Pins = [.. previous.Value.Pins, "app:Microsoft.Sample_123!App", "app:", "app:bad\nname"],
        DockAutoHide = true,
        DockPreviews = true
    });
    var updated = store.Load().Value;
    Equal(@"C:\Tools\Legacy.exe", updated.Pins[0]);
    Equal("app:Microsoft.Sample_123!App", updated.Pins[1]);
    Equal(2, updated.Pins.Length);
    Equal(true, updated.DockAutoHide);
    Equal(true, updated.DockPreviews);
});

static void MergeDockGroups()
{
    const string desktop = @"C:\Program Files\Editor\Editor.exe";
    const string explorer = @"C:\Windows\explorer.exe";
    const string packaged = "Microsoft.Sample_123!App";
    var entries = DockModel.Project([desktop, DockModel.CatalogKey(packaged)], [
        new("app:Editor", "Editor", desktop), new(DockModel.CatalogKey(packaged), "Sample", null)
    ], [
        new(1, 50, "Document", null, desktop.ToLowerInvariant(), "EDITOR", true, false),
        new(2, 51, "Draft", null, desktop, "Editor", false, true),
        new(3, 70, "Sample", packaged, @"C:\WindowsApps\Sample.exe", "Sample", false, false),
        new(4, 80, "Files", null, explorer, "explorer", false, false)
    ], explorer);
    Equal(3, entries.Length);
    Equal(explorer, entries[0].Key);
    Equal(1, entries[0].Windows.Length);
    Equal(desktop, entries[1].Pin);
    Equal("app:Editor", entries[1].Key);
    Equal(2, entries[1].Windows.Length);
    Equal(true, entries[1].Active);
    Equal(true, entries[1].Windows[1].Minimized);
    Equal(1, entries[2].Windows.Length);
}

static void KeepDistinctProfiles()
{
    const string executable = @"C:\Browser\Browser.exe";
    var windows = new TrackedWindow[]
    {
        new(1, 50, "Work", "Browser.Work", executable, "Browser", false, false),
        new(2, 50, "Personal", "Browser.Personal", executable, "Browser", true, false)
    };
    var entries = DockModel.Project([], [
        new("app:Browser.Work", "Work", executable), new("app:Browser.Personal", "Personal", executable)
    ], windows, @"C:\Windows\explorer.exe");
    Equal(3, entries.Length);
    Equal(1, entries.Single(entry => entry.Key == "app:Browser.Work").Windows.Length);
    Equal(true, entries.Single(entry => entry.Key == "app:Browser.Personal").Active);
}

static void PreserveMissingPin()
{
    var entries = DockModel.Project(["app:Removed.App", @"D:\Portable.exe"], [], [], @"C:\Windows\explorer.exe");
    Equal("app:Removed.App", entries[1].Pin);
    Equal(false, entries[1].CanLaunch);
    Equal(@"D:\Portable.exe", entries[2].Pin);
}

static void ReorderDock()
{
    string[] pins = ["app:A", "app:B", "app:C"];
    Equal("app:B,app:C,app:A", string.Join(',', DockModel.MovePin(pins, "app:A", "app:C", after: true)));
    Equal("app:C,app:A,app:B", string.Join(',', DockModel.MovePin(pins, "app:C", "app:A", after: false)));
    Equal(pins, DockModel.MovePin(pins, "app:Missing", "app:A", after: false));
    Equal(pins, DockModel.MovePin(pins, "app:A", "app:A", after: true));
}

static void DetectFullscreen()
{
    var monitor = new PixelRect(-1920, -180, 1920, 1080);
    Equal(true, DockModel.CoversMonitor(monitor, monitor, false, false, true));
    Equal(true, DockModel.CoversMonitor(new(-1919, -179, 1918, 1078), monitor, false, false, true));
    Equal(false, DockModel.CoversMonitor(monitor with { Height = 1032 }, monitor, false, false, true));
    Equal(false, DockModel.CoversMonitor(monitor, monitor, false, true, true));
    Equal(false, DockModel.CoversMonitor(monitor, monitor, true, false, true));
    Equal(false, DockModel.CoversMonitor(monitor, monitor, false, false, false));
}

static MediaItem ExampleTrack(long id, Playback playback = Playback.Playing, string? title = null) =>
    new(id, $"source-{id}", title, null, null, null, playback, MediaControls.None, null);

static void NotchContent()
{
    var notch = new NotchState();
    Equal<MediaItem?>(null, notch.Present(0, true).Media);
    var playing = ExampleTrack(1, title: "Test");
    notch.SetMedia(new([playing], playing.Id));
    Equal(playing, notch.Present(1, true).Media);
    Equal<MediaItem?>(null, notch.Present(2, false).Media);

    var paused = playing with { Status = Playback.Paused };
    notch.SetMedia(new([paused], paused.Id));
    Equal(paused, notch.Present(3, true).Media);
    notch.Expanded = true;
    Equal(paused, notch.Present(4, false).Media);
    notch.SetMedia(new([], null));
    Equal<MediaItem?>(null, notch.Present(5, true).Media);
}

static void NotchNoticePriority()
{
    var notch = new NotchState();
    notch.Notify(NotchNoticeKind.Bluetooth, "BT", "", 0, 900);
    notch.Notify(NotchNoticeKind.Power, "Netz", "", 5, 800);
    notch.Notify(NotchNoticeKind.Volume, "Audio", "30 %", 10, 500);
    notch.Notify(NotchNoticeKind.LowBattery, "Akku", "20 %", 20, 200);
    notch.Notify(NotchNoticeKind.CriticalBattery, "Akku", "9 %", 30, 240);
    Equal(NotchNoticeKind.CriticalBattery, notch.Present(35, true).Notice?.Kind);
    Equal(NotchNoticeKind.Volume, notch.Present(271, true).Notice?.Kind);
    Equal(NotchNoticeKind.Power, notch.Present(510, true).Notice?.Kind);
    Equal(NotchNoticeKind.Bluetooth, notch.Present(805, true).Notice?.Kind);
    Equal<NotchNotice?>(null, notch.Present(900, true).Notice);
    Equal(false, new ProductivitySettings().ClipboardActivity);
    notch.Notify(NotchNoticeKind.Clipboard, "Text copied", "", 901, 1700);
    Equal(NotchNoticeKind.Clipboard, notch.Present(902, true).Notice?.Kind);
    notch.Expanded = true;
    Equal<NotchNotice?>(null, notch.Present(903, true).Notice);
    notch.Expanded = false;
    notch.Notify(NotchNoticeKind.Performance, "Performance", "", 904, 1000);
    Equal(NotchNoticeKind.Performance, notch.Present(905, true).Notice?.Kind);
}

static void NotchCoalescing()
{
    var notch = new NotchState();
    notch.Notify(NotchNoticeKind.Volume, "Audio", "3 %", 10, 300);
    notch.Notify(NotchNoticeKind.Volume, "Audio", "9 %", 250, 300);
    notch.Notify(NotchNoticeKind.Volume, "Audio", "6 %", 180, 300);
    Equal("9 %", notch.Present(379, true).Notice?.Detail);
    Equal(550L, notch.NextExpiry);
    Equal<NotchNotice?>(null, notch.Present(550, true).Notice);
    Equal<long?>(null, notch.NextExpiry);
}

static void NotchLatestContent()
{
    var notch = new NotchState();
    var old = ExampleTrack(1);
    var next = ExampleTrack(2, title: "Aktueller Titel");
    notch.SetMedia(new([old], old.Id));
    notch.Notify(NotchNoticeKind.Volume, "Audio", "Stumm", 0, 200);
    notch.SetMedia(new([next], next.Id));
    Equal(NotchNoticeKind.Volume, notch.Present(50, true).Notice?.Kind);
    Equal(next, notch.Present(200, true).Media);
    notch.Notify(NotchNoticeKind.Volume, "Audio", "16 %", 230, 200);
    notch.SetMedia(new([], null));
    Equal<MediaItem?>(null, notch.Present(430, true).Media);
}

static void NotchInteraction()
{
    var notch = new NotchState { Expanded = true };
    var paused = ExampleTrack(1, Playback.Paused);
    notch.SetMedia(new([paused], paused.Id));
    notch.Notify(NotchNoticeKind.Volume, "Audio", "15 %", 0, 300);
    var ordinary = notch.Present(1, true);
    Equal(true, ordinary.Expanded);
    Equal<NotchNotice?>(null, ordinary.Notice);
    Equal(paused, ordinary.Media);
    notch.Notify(NotchNoticeKind.CriticalBattery, "Akku", "8 %", 2, 300);
    Equal(NotchNoticeKind.CriticalBattery, notch.Present(3, true).Notice?.Kind);
    notch.Hidden = true;
    var hidden = notch.Present(4, true);
    Equal(true, hidden.Hidden);
    Equal(false, hidden.Expanded);
    Equal<MediaItem?>(null, hidden.Media);
    Equal<NotchNotice?>(null, hidden.Notice);
    notch.Notify(NotchNoticeKind.Volume, "Audio", "20 %", 20, 1000);
    notch.Hidden = false;
    Equal<NotchNotice?>(null, notch.Present(303, true).Notice);
}

static void NotchSessionSelection()
{
    var notch = new NotchState();
    var first = ExampleTrack(1);
    var second = ExampleTrack(2);
    var third = ExampleTrack(3, Playback.Paused);
    notch.SetMedia(new([first, second, third], second.Id));
    Equal(second, notch.Selected);
    notch.Select(third.Id);
    Equal(third, notch.Selected);
    notch.Select(999);
    Equal(third, notch.Selected);
    notch.SetMedia(new([first, second], second.Id));
    Equal(second, notch.Selected);
    notch.SetMedia(new([third, first], null));
    Equal(first, notch.Selected);
    notch.Select(null);
    Equal(first, notch.Selected);
}

static void MediaCapabilities()
{
    var empty = ExampleTrack(1, Playback.Paused);
    Equal<string?>(null, empty.Title);
    Equal(false, empty.CanToggle);
    Equal(false, empty.CanSeek);
    var timeline = new MediaTimeline(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(100),
        TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(85), DateTimeOffset.UnixEpoch, 1);
    var allowed = empty with { Timeline = timeline, Controls = MediaControls.Play | MediaControls.Seek };
    Equal(true, allowed.CanToggle);
    Equal(true, allowed.CanSeek);
    Equal(false, (allowed with { Status = Playback.Playing }).CanToggle);
    Equal(TimeSpan.FromSeconds(20), timeline.SeekTarget(0));
    Equal(TimeSpan.FromSeconds(85), timeline.SeekTarget(200));
    Equal<TimeSpan?>(null, timeline.SeekTarget(double.NaN));
    Equal(false, (allowed with { Timeline = timeline with { SeekMax = timeline.SeekMin } }).CanSeek);
}

static void MediaTime()
{
    var epoch = DateTimeOffset.UnixEpoch;
    var timeline = new MediaTimeline(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(60),
        TimeSpan.FromSeconds(25), TimeSpan.Zero, TimeSpan.Zero, epoch, 1.5);
    Equal(TimeSpan.FromSeconds(50), timeline.Duration);
    Equal(TimeSpan.FromSeconds(15), timeline.Elapsed(epoch.AddSeconds(6), false));
    Equal(TimeSpan.FromSeconds(24), timeline.Elapsed(epoch.AddSeconds(6), true));
    Equal(TimeSpan.FromSeconds(50), timeline.Elapsed(epoch.AddSeconds(100), true));
    Equal(TimeSpan.FromSeconds(15), timeline.Elapsed(epoch.AddSeconds(-1), true));
}

static void BatteryThresholds()
{
    Equal(false, new BatteryStatus(null, false, false, null).Low);
    Equal(false, new BatteryStatus(8, true, true, null).Critical);
    Equal(false, new BatteryStatus(12, null, false, null).Low);
    Equal(true, new BatteryStatus(20, false, false, null).Low);
    Equal(true, new BatteryStatus(10, false, false, null).Critical);
}

static void NotchSettingsMigration() => WithStore((folder, store) =>
{
    File.WriteAllText(Path.Combine(folder, "settings.json"), """
        {"version":2,"pins":["app:Existing.App"],"dockAutoHide":true,"notchScale":125,"monitorId":"display-2"}
        """);
    var previous = store.Load().Value;
    Equal(true, previous.NotchMedia);
    Equal(true, previous.NotchBluetooth);
    Equal(true, previous.DockAutoHide);
    Equal("app:Existing.App", previous.Pins.Single());
    store.Save(previous with { NotchNoticeSeconds = 95, NotchVolume = false, NotchOpenOnHover = true });
    var next = store.Load().Value;
    Equal(AppSettings.CurrentVersion, next.Version);
    Equal(8, next.NotchNoticeSeconds);
    Equal(false, next.NotchVolume);
    Equal(true, next.NotchOpenOnHover);
    Equal(125, next.NotchScale);
    Equal("display-2", next.MonitorId);
    Equal("app:Existing.App", next.Pins.Single());
});

static void CustomizationMigration() => WithStore((folder, store) =>
{
    File.WriteAllText(Path.Combine(folder, "settings.json"), """
        {"version":3,"monitorId":"right","notchOpenOnHover":true,"notchBluetooth":true,"dockPreviews":true}
        """);
    Display[] displays = [new("primary", "Primary", true, new(0, 0, 1920, 1040)), new("right", "Right", false, new(1920, 0, 1920, 1000))];
    var before = store.Load().Value;
    Equal("right", OverlayPlacement.ResolveTarget(displays, before.NotchMonitorId, before.MonitorId)?.Id);
    Equal("right", OverlayPlacement.ResolveTarget(displays, before.DockMonitorId, before.MonitorId)?.Id);
    store.Save(before with { NotchMonitorId = OverlayPlacement.PrimaryMonitor, DockMonitorId = "disconnected" });
    var current = store.Load().Value;
    Equal(AppSettings.CurrentVersion, current.Version);
    Equal(true, current.NotchOpenOnHover && current.NotchBluetooth && current.DockPreviews);
    Equal("primary", OverlayPlacement.ResolveTarget(displays, current.NotchMonitorId, current.MonitorId)?.Id);
    Equal("primary", OverlayPlacement.ResolveTarget(displays, current.DockMonitorId, current.MonitorId)?.Id);
    Equal("disconnected", OverlayPlacement.ResolveTarget([.. displays, new("disconnected", "Reconnected", false, new(-1200, -300, 1200, 1920))], current.DockMonitorId, current.MonitorId)?.Id);
});

static void AlignedDisplay()
{
    PixelRect workspace = new(-1200, -250, 1200, 1800);
    Equal(new PixelRect(-1188, 1430, 450, 90), OverlayPlacement.Calculate(workspace, 300, 60, 144, OverlayEdge.Bottom, 20, OverlayAlignment.Left));
    Equal(new PixelRect(-462, 1430, 450, 90), OverlayPlacement.Calculate(workspace, 300, 60, 144, OverlayEdge.Bottom, 20, OverlayAlignment.Right));
    Equal(new PixelRect(-825, -250, 450, 90), OverlayPlacement.Calculate(workspace, 300, 60, 144, OverlayEdge.Top, 0));
}

static void NormalizeAppearance()
{
    var settings = new AppSettings
    {
        Customization = new()
        {
            Language = (UiLanguage)11, CustomCanvas = "transparent", CustomAccent = "#04f5AB", MotionPercent = 0, TextPercent = 800,
            Notch = new() { CompactWidth = -1, EdgeGap = 900, Surface = new() { Opacity = 0, BorderWidth = 6, Border = "invalid" } },
            Dock = new() { Alignment = (OverlayAlignment)80, IconSize = 400, RevealDelay = -1 }
        }
    }.Normalize();
    var visual = settings.Customization;
    Equal(UiLanguage.System, visual.Language);
    Equal("#17191F", visual.CustomCanvas);
    Equal("#04F5AB", visual.CustomAccent);
    Equal(50, visual.MotionPercent);
    Equal(130, visual.TextPercent);
    Equal(200, visual.Notch.CompactWidth);
    Equal(36, visual.Notch.EdgeGap);
    Equal(78, visual.Notch.Surface.Opacity);
    Equal(3, visual.Notch.Surface.BorderWidth);
    Equal<string?>(null, visual.Notch.Surface.Border);
    Equal(OverlayAlignment.Center, visual.Dock.Alignment);
    Equal(64, visual.Dock.IconSize);
    Equal(0, visual.Dock.RevealDelay);
    var preset = Customization.ApplyPreset(settings with { DockMonitorId = "external", StartInBackground = true }, ProfilePreset.Glass);
    Equal("external", preset.DockMonitorId);
    Equal(true, preset.StartInBackground);
    Equal(SurfaceMaterial.Glass, preset.Customization.Dock.Surface.Material);
    Equal(130, preset.Customization.TextPercent);
}

static void ProfileRoundTrip()
{
    var local = new AppSettings { Pins = [@"C:\Local\Program.exe"], MonitorId = "personal-display", StartInBackground = true,
        Customization = new() { Language = UiLanguage.German } };
    var profile = AppearanceProfile.Capture(" Test ", Customization.ApplyPreset(local, ProfilePreset.Compact));
    using var file = new MemoryStream();
    ProfileFiles.Export(file, profile);
    string serialized = System.Text.Encoding.UTF8.GetString(file.ToArray());
    Equal(false, new[] { "personal-display", "Program.exe", "startInBackground", "shortcuts", "pins" }.Any(serialized.Contains));
    file.Position = 0;
    var restored = ProfileFiles.Import(file);
    Equal(profile, restored);
    var applied = restored.Apply(local);
    Equal(UiLanguage.German, applied.Customization.Language);
    Equal("personal-display", applied.MonitorId);
    Equal(true, applied.StartInBackground);
    Equal(@"C:\Local\Program.exe", applied.Pins.Single());
    Equal(85, applied.DockScale);
}

static void InvalidProfiles()
{
    string[] invalid =
    [
        "{}", "{", """{"version":2,"profile":{"name":"Old"}}""",
        """{"version":1,"profile":{"name":"Unsafe","command":"calc.exe"}}""",
        """{"version":1,"profile":{"name":"Unsafe","visuals":{"dock":{"surface":{"command":"calc.exe"}}}}}""",
        """{"version":1,"profile":{"name":"Invalid","dockScale":500}}""",
        """{"version":1,"profile":{"name":"Invalid","accent":4}}""",
        """{"version":1,"version":1,"profile":{"name":"Duplicate"}}""",
        """{"version":1,"profile":{"name":"Invalid","visuals":{"notch":null}}}""",
        new string(' ', 16385)
    ];
    foreach (string value in invalid)
    {
        using var file = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(value));
        try { ProfileFiles.Import(file); }
        catch (Exception ex) when (ex is InvalidDataException or System.Text.Json.JsonException) { continue; }
        throw new Exception("Invalid profile was accepted.");
    }
}

static void DockOverflow()
{
    Equal(0, DockCapacity.Fit(1920, 0, 45, 150));
    Equal(12, DockCapacity.Fit(1920, 12, 45, 150));
    Equal(19, DockCapacity.Fit(1920, 32, 45, 150));
    Equal(4, DockCapacity.Fit(300, 32, 40, 100));
    Equal(1, DockCapacity.Fit(130, 32, 52, 90));
}

static void ShortcutValidation()
{
    var settings = new AppSettings
    {
        Shortcuts =
        [
            new(ShortcutAction.Settings, ShortcutModifiers.Control, 'J'),
            new(ShortcutAction.Settings, ShortcutModifiers.Control, 'L'),
            new(ShortcutAction.Search, ShortcutModifiers.Control, 'J'),
            new(ShortcutAction.Notch, ShortcutModifiers.Shift, 'N'),
            new(ShortcutAction.Dock, (ShortcutModifiers)99, 'D'),
            new(ShortcutAction.Next, ShortcutModifiers.Alt, 0x7B)
        ]
    }.Normalize();
    Equal(2, settings.Shortcuts.Length);
    Equal(true, settings.Shortcuts.All(binding => binding.Key == 'J'));
}

static void ProductivityMigration() => WithStore((folder, store) =>
{
    File.WriteAllText(Path.Combine(folder, "settings.json"), """
        {"version":4,"showDock":false,"dockMonitorId":"dock","shortcuts":[{"action":"Search","modifiers":"Control","key":74}]}
        """);
    var settings = store.Load().Value;
    Equal(AppSettings.CurrentVersion, settings.Version);
    Equal("dock", settings.DockMonitorId);
    Equal(false, settings.ShowDock);
    Equal(false, settings.Productivity.Clipboard);
    Equal(false, settings.Productivity.KeepClipboard);
    Equal(true, settings.Productivity.Shelf && settings.Productivity.Notes && settings.Productivity.Tasks);
    Equal(new Shortcut(ShortcutAction.Search, ShortcutModifiers.Control, 'J'), settings.Shortcuts.Single(item => item.Action == ShortcutAction.Search));
    store.Save(settings with { Productivity = settings.Productivity with { Clipboard = true, ClipboardHours = 999 } });
    Equal(168, store.Load().Value.Productivity.ClipboardHours);
    var applied = AppearanceProfile.Capture("Sample", new()).Apply(store.Load().Value);
    Equal(true, applied.Productivity.Clipboard);
});

static void ShelfReferences() => WithStore((folder, _) =>
{
    var file = Path.Combine(folder, "demo.txt");
    File.WriteAllText(file, "QA fixture");
    string modelPath = OperatingSystem.IsWindows() ? file : @"C:\Shelf\demo.txt";
    string[] more = [@"C:\Shelf\second.txt", @"C:\Shelf\Folder\", @"c:\shelf\SECOND.TXT", @"\\host\share\demo.txt",
        @"C:\Shelf\..\secret", @"C:\Shelf\clip.txt:stream", @"C:\Shelf\NUL.txt", @"C:\Shelf\trailing.\file.txt"];
    var added = ShelfModel.Add([modelPath], more, ShelfModel.Maximum);
    Equal(3, added.Length);
    Equal(@"C:\Shelf\Folder", added.Last());
    Equal(2, ShelfModel.Add([modelPath], more, 2).Length);
    var store = new ProductivityStore<string>(Path.Combine(folder, "shelf.json"), 16384, items => ShelfModel.Add([], items, 64));
    store.Write(added);
    File.Move(file, file + ".moved");
    Equal(modelPath, store.Read().Items[0]);
    File.WriteAllText(Path.Combine(folder, "shelf.json"), "{ broken");
    Equal(DataLoadStatus.Unavailable, store.Read().Status);
    Equal(true, store.SetAside());
    Equal(DataLoadStatus.Ready, store.Read().Status);
    Equal("{ broken", File.ReadAllText(Path.Combine(folder, "shelf.json.unreadable")));
    store.Write(added);
    store.Delete();
    Equal("QA fixture", File.ReadAllText(file + ".moved"));
});

static void ClipboardRetention()
{
    var now = new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);
    var options = new ProductivitySettings { ClipboardLimit = 5, ClipboardHours = 2 };
    var first = new ClipboardItem(Guid.NewGuid(), now.AddMinutes(-60), true, "sample", null);
    var repeated = new ClipboardItem(Guid.NewGuid(), now.AddMinutes(-15), false, "sample", null);
    var duplicates = ClipboardHistory.Add([first], repeated, options, now);
    Equal(first.Id, duplicates.Single().Id);
    Equal(true, duplicates.Single().Favorite);
    Equal(repeated.CopiedAt, duplicates.Single().CopiedAt);
    var other = Enumerable.Range(1, 10).Select(n => repeated with { Id = Guid.NewGuid(), CopiedAt = now.AddMinutes(-n), Text = "entry " + n });
    var pruned = ClipboardHistory.Prune(duplicates.Concat(other), options, now);
    Equal(5, pruned.Length);
    Equal(true, pruned.Any(item => item.Id == first.Id));
    Equal(0, ClipboardHistory.Prune(pruned, options, now.AddHours(3)).Length);
    Equal(1, ClipboardHistory.Merge([repeated], [first], options, now).Length);
}

static void ClipboardFormats()
{
    var now = new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);
    var text = new ClipboardItem(Guid.NewGuid(), now, false, "First line\nhttps://example.test", null);
    Equal(true, ClipboardHistory.Match(text.Text, "EXAMPLE"));
    Equal(false, ClipboardHistory.Match(text.Text, "unknown"));
    Equal(false, (text with { Text = new string('a', ClipboardHistory.MaxText + 1) }).Valid);
    Equal(0, ClipboardHistory.Add([], text, new() { ClipboardText = false }, now).Length);
    var dib = new byte[48];
    dib[0] = 40; dib[4] = 2; dib[8] = 1; dib[12] = 1; dib[14] = 24;
    Equal(true, ClipboardHistory.ValidDib(dib, 48));
    Equal(false, ClipboardHistory.ValidDib(dib, 47));
    var image = new ClipboardItem(Guid.NewGuid(), now, false, null, dib);
    Equal(1, ClipboardHistory.Add([], image, new(), now).Length);
    dib[16] = 1;
    Equal(false, image.Valid);
    dib[16] = 0;
    dib[7] = 127;
    Equal(0, ClipboardHistory.DibLength(dib, int.MaxValue));
}

static void ProductivityFiles() => WithStore((folder, _) =>
{
    var path = Path.Combine(folder, "notes.json");
    var store = new ProductivityStore<QuickNote>(path, 65536, items => items.Where(item => item?.Valid == true).ToArray());
    Equal(DataLoadStatus.Ready, store.Read().Status);
    var note = QuickNote.New(DateTimeOffset.UnixEpoch) with { Title = "QA", Text = "First draft" };
    store.Write([note]);
    var revised = note with { Text = "New version\nTwo lines", Updated = note.Updated.AddMinutes(1), Favorite = true };
    store.Write([revised]);
    Equal(revised, store.Read().Items.Single());
    var older = new ProductivityStore<QuickNote>(path, 5, items => items);
    try { older.Write([note]); throw new Exception("Oversized write must fail."); }
    catch (IOException) { }
    Equal(revised, store.Read().Items.Single());
    File.WriteAllText(path, """{"Version":2,"Items":[]}""");
    Equal(DataLoadStatus.Unavailable, store.Read().Status);
    File.WriteAllText(path, "{");
    Equal(DataLoadStatus.Unavailable, store.Read().Status);
    var owned = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
    var unrelated = path + ".unrelated.tmp";
    File.WriteAllText(owned, "staging");
    File.WriteAllText(unrelated, "keep");
    store.Delete();
    Equal(false, File.Exists(path) || File.Exists(owned));
    Equal(true, File.Exists(unrelated));
});

static void ReminderSchedule() => WithStore((folder, _) =>
{
    var now = new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);
    var first = new QuickTask(Guid.NewGuid(), "First", "QA", now.AddHours(-2), false, TaskPriority.Normal,
        DateOnly.FromDateTime(now.DateTime), now.AddMinutes(-40), null, false);
    var second = first with { Id = Guid.NewGuid(), Title = "Second", RemindAt = now };
    var future = first with { Id = Guid.NewGuid(), Title = "Future", RemindAt = now.AddMinutes(5) };
    var disabled = first with { Id = Guid.NewGuid(), Done = true };
    var batch = QuickTask.Pending([second, future, first, disabled], now);
    Equal(first, batch.First());
    Equal(second, batch.Last());
    var delivered = first with { NotifiedFor = first.RemindAt };
    var file = new ProductivityStore<QuickTask>(Path.Combine(folder, "tasks.json"), 16384, items => items.Where(item => item.Valid).ToArray());
    file.Write([delivered, future, disabled]);
    var restored = file.Read().Items;
    Equal(0, QuickTask.Pending(restored, now.AddMinutes(-50)).Length);
    Equal(0, QuickTask.Pending(restored, now).Length);
    Equal(future.RemindAt, QuickTask.Next(restored));
    Equal(future, QuickTask.Pending(restored, now.AddMinutes(7)).Single());
    var postponed = delivered.Reschedule(now.AddMinutes(10));
    Equal<DateTimeOffset?>(null, postponed.NotifiedFor);
    Equal(postponed, QuickTask.Pending([postponed], now.AddMinutes(10)).Single());
    Equal(0, QuickTask.Pending([postponed with { Dismissed = true }], now.AddMinutes(10)).Length);
});

static void ReminderDaylightSaving()
{
    var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
    Equal<DateTimeOffset?>(null, QuickTask.ToInstant(new(2026, 3, 29, 2, 30, 0), zone));
    Equal(new DateTimeOffset(2026, 10, 25, 2, 30, 0, TimeSpan.FromHours(2)), QuickTask.ToInstant(new(2026, 10, 25, 2, 30, 0), zone));
}

static void ProductivityNotch()
{
    var state = new NotchState { FileDrag = true, ShelfCount = 3 };
    state.Notify(NotchNoticeKind.Reminder, "Tasks", "2", 100, 8000);
    var drag = state.Present(100, true);
    Equal(true, drag.Expanded && drag.FileDrag);
    Equal<NotchNotice?>(null, drag.Notice);
    state.FileDrag = false;
    Equal(NotchNoticeKind.Reminder, state.Present(120, true).Notice?.Kind);
    state.Expanded = true;
    state.Notify(NotchNoticeKind.Volume, "Volume", "42", 125, 200);
    Equal(NotchNoticeKind.Reminder, state.Present(130, true).Notice?.Kind);
    Equal(3, state.Present(9000, true).ShelfCount);
    state.Hidden = true;
    Equal(0, state.Present(9050, true).ShelfCount);
}

static void IslandInteraction()
{
    Equal(false, IslandLayout.IsExpanded(false, false, false, true));
    Equal(true, IslandLayout.IsExpanded(true, false, false, true));
    Equal(false, IslandLayout.IsExpanded(false, false, false, true));
    Equal(true, IslandLayout.IsExpanded(true, false, false, true));
    Equal(true, IslandLayout.IsExpanded(false, false, true, true));
    Equal(true, IslandLayout.IsExpanded(false, true, false, false));
    Equal(false, IslandLayout.IsExpanded(true, false, false, false));
    Equal(500, IslandLayout.Width(444));
    Equal(true, IslandLayout.Width(560) > IslandLayout.Width(422));
}

static void DockLens()
{
    const double pitch = 48, strength = .46;
    double growth = DockMagnification.Growth(pitch, strength);
    Equal(true, growth is > 20 and < 28);
    Equal(0d, DockMagnification.Growth(pitch, 0));
    foreach (int tiles in new[] { 1, 3, 12 })
    {
        double width = tiles * pitch;
        for (double pointer = -30; pointer <= width + 30; pointer += 1.7)
        {
            // Both ends stand still wherever the pointer is.
            Near(-growth, DockMagnification.Offset(0, pointer, width, pitch, strength));
            Near(growth, DockMagnification.Offset(width, pointer, width, pitch, strength));
            for (int i = 0; i < tiles; i++)
            {
                double from = i * pitch, to = from + pitch, scale = DockMagnification.Scale(from, to, pointer, width, pitch, strength);
                double room = pitch + DockMagnification.Offset(to, pointer, width, pitch, strength) - DockMagnification.Offset(from, pointer, width, pitch, strength);
                // Pictures never overlap and never shrink.
                Equal(true, scale >= 1 && scale <= 1 + strength && pitch * scale <= room + 1e-9);
            }
            // The point below the pointer rests, except close to an end, where it stays on its own tile.
            if (pointer < 0 || pointer > width) continue;
            double shift = Math.Abs(DockMagnification.Offset(pointer, pointer, width, pitch, strength));
            if (pointer > 2.45 * pitch && pointer < width - 2.45 * pitch) Near(0, shift);
            else Equal(true, shift <= growth + 1e-9);
        }
    }
    static void Near(double wanted, double actual) { if (Math.Abs(wanted - actual) > 1e-9) throw new InvalidOperationException($"{actual} instead of {wanted}"); }
}

static void SuctionShape()
{
    PixelRect window = new(200, 100, 1000, 600), dock = new(900, 1000, 48, 29);
    var model = new SuctionModel();
    Span<SuctionStrip> room = stackalloc SuctionStrip[100];
    foreach (double phase in new[] { 0, .5 })
    for (int step = 0; step <= 40; step++)
    {
        var (_, travel) = model.Pose(window, dock, step / 40d);
        var strips = room[..model.Slice(room, phase)];
        Equal(0d, strips[0].SourceTop);
        Equal(1d, strips[^1].SourceBottom);
        for (int i = 1; i < strips.Length; i++)
        {
            Equal(strips[i - 1].SourceBottom, strips[i].SourceTop);
            Equal(strips[i - 1].Area.Y + strips[i - 1].Area.Height, strips[i].Area.Y);
            Equal(true, strips[i].SourceBottom >= strips[i].SourceTop && strips[i].Area.Width >= 1);
            // The bend stays small enough that the steps at the sides do not show.
            Equal(true, Math.Abs(strips[i].Area.X - strips[i - 1].Area.X) <= Math.Max(1, travel / 99) * 1.6 + 1);
        }
    }
    model.Pose(window, dock, 0);
    Equal(1, model.Slice(room));
    Equal(new PixelRect(200, 100, 1000, 600), room[0].Area);
    // At its end the picture is exactly as large as the tile, however many slices there could be.
    model.Pose(window, dock, 1);
    Equal(1, model.Slice(room));
    Equal(dock, room[0].Area);
    // An own piece keeps its place inside the window.
    model.Pose(window, dock, 0);
    int count = model.Slice(room[..5], 0, false, .8, 0, 1, .05);
    Equal(1000, room[0].Area.X);
    Equal(200, room[0].Area.Width);
    Equal(130, room[count - 1].Area.Y + room[count - 1].Area.Height);
}

static void SlimDockMigration() => WithStore((folder, store) =>
{
    File.WriteAllText(Path.Combine(folder, "settings.json"), """
        {"version":14,"customization":{"dock":{"iconSize":32,"itemSpacing":6,"padding":9,"edgeGap":20,"indicator":"Bar","indicatorSize":2}}}
        """);
    var dock = store.Load().Value.Customization.Dock;
    Equal(40, dock.IconSize);
    Equal(4, dock.ItemSpacing);
    Equal(7, dock.Padding);
    Equal(20, dock.EdgeGap);
    Equal(DockIndicator.Dot, dock.Indicator);
    File.WriteAllText(Path.Combine(folder, "settings.json"), """
        {"version":14,"customization":{"dock":{"iconSize":26,"itemSpacing":10,"padding":14,"indicator":"Bar","indicatorSize":4}}}
        """);
    dock = store.Load().Value.Customization.Dock;
    Equal(26, dock.IconSize);
    Equal(10, dock.ItemSpacing);
    Equal(14, dock.Padding);
    Equal(DockIndicator.Bar, dock.Indicator);
});

static void IslandMaterial() => WithStore((folder, store) =>
{
    File.WriteAllText(Path.Combine(folder, "settings.json"), """
        {"version":11,"customization":{"notch":{"surface":{"material":"Glass","background":"#182838","radius":27}}}}
        """);
    var previous = store.Load().Value;
    Equal(false, previous.Customization.Notch.BlackMaterial);
    var notch = previous.Customization.Notch with { BlackMaterial = true };
    var next = previous with { Customization = previous.Customization with { Notch = notch } };
    store.Save(next);
    var loaded = store.Load().Value;
    var effective = loaded.Customization.Notch.EffectiveSurface;
    Equal("#000000", effective.Background);
    Equal(100, effective.Opacity);
    Equal(0, effective.BorderWidth);
    Equal(27, effective.Radius);
    Equal(SurfaceMaterial.Glass, loaded.Customization.Dock.Surface.Material);
    Equal("#182838", (loaded.Customization.Notch with { BlackMaterial = false }).EffectiveSurface.Background);
    Equal(false, File.ReadAllText(Path.Combine(folder, "settings.json")).Contains("effectiveSurface", StringComparison.OrdinalIgnoreCase));
});

static void PatienceForgets()
{
    var trouble = new Patience();
    Equal(true, trouble.Ready(0));
    long now = 100_000;
    Equal(500, trouble.Failed(now));
    Equal(false, trouble.Ready(now + 499));
    Equal(true, trouble.Ready(now + 500));
    for (int i = 0; i < 20; i++) trouble.Failed(now += 10);
    Equal(true, trouble.Ready(now + 32_000));
    Equal(500, trouble.Failed(now + 61_000));
}

static void LiveGlassMigration() => WithStore((folder, store) =>
{
    string file = Path.Combine(folder, "settings.json");
    File.WriteAllText(file, """{"version":17,"customization":{"liquidGlass":true,"liveGlass":false}}""");
    Equal(true, store.Load().Value.Customization.LiveGlass);
    File.WriteAllText(file, """{"version":18,"customization":{"liquidGlass":true,"liveGlass":false}}""");
    Equal(false, store.Load().Value.Customization.LiveGlass);
    Equal(true, new AppSettings().Customization.LiveGlass);
});

static void RedesignMigration() => WithStore((folder, store) =>
{
    File.WriteAllText(Path.Combine(folder, "settings.json"), """
        {"version":5,"accent":"Jade","notchOpenOnHover":false,"pins":["app:demo"],
         "customization":{"notch":{"hoverDelay":260,"surface":{"radius":23}},"dock":{"hoverZoom":13,"surface":{"background":"#0E3342"}}},
         "productivity":{"keepShelf":true}}
        """);
    var s = store.Load().Value;
    Equal(AppSettings.CurrentVersion, s.Version);
    Equal(true, s.NotchOpenOnHover && s.Productivity.KeepShelf);
    Equal(0, s.Customization.Notch.HoverDelay);
    Equal(46, s.Customization.Dock.HoverZoom);
    Equal(AccentTone.Neutral, s.Accent);
    // The search gets Alt+Space once, unless the user already gave that key away.
    var find = new Shortcut(ShortcutAction.Find, ShortcutModifiers.Alt, ' ');
    Equal(true, find.Valid && s.Shortcuts.Contains(find));
    File.WriteAllText(Path.Combine(folder, "settings.json"), """{"version":16,"shortcuts":[{"action":"Notch","modifiers":"Alt","key":32}]}""");
    Equal(ShortcutAction.Notch, store.Load().Value.Shortcuts.Single().Action);
    File.WriteAllText(Path.Combine(folder, "settings.json"), """{"version":17,"shortcuts":[]}""");
    Equal(0, store.Load().Value.Shortcuts.Length);
    // Ctrl+Alt is AltGr: the untouched old microphone key moves away from µ, an own choice stays.
    File.WriteAllText(Path.Combine(folder, "settings.json"), """{"version":15,"shortcuts":[{"action":"Microphone","modifiers":"Control, Alt","key":77}]}""");
    Equal(ShortcutModifiers.Control | ShortcutModifiers.Alt | ShortcutModifiers.Shift, store.Load().Value.Shortcuts.Single(item => item.Action == ShortcutAction.Microphone).Modifiers);
    File.WriteAllText(Path.Combine(folder, "settings.json"), """{"version":15,"shortcuts":[{"action":"Microphone","modifiers":"Control, Alt","key":75}]}""");
    Equal(ShortcutModifiers.Control | ShortcutModifiers.Alt, store.Load().Value.Shortcuts.Single(item => item.Action == ShortcutAction.Microphone).Modifiers);
    Equal("#0E3342", s.Customization.Dock.Surface.Background);
    Equal(SurfaceMaterial.Glass, s.Customization.Notch.Surface.Material);
    Equal("app:demo", s.Pins.Single());
    var old = AppearanceProfile.Capture("Solid", new AppSettings { Accent = AccentTone.Jade,
        Customization = new() { Dock = new() { Surface = new() { Material = SurfaceMaterial.Tinted } } } });
    Equal(true, old.IsValid());
    Equal(AccentTone.Jade, old.Apply(s).Accent);
});


static void WidgetMigration() => WithStore((folder, store) =>
{
    File.WriteAllText(Path.Combine(folder, "settings.json"), """
        {"version":6,"notchOpenOnHover":false,"pins":["app:demo"],"customization":{"notch":{"surface":{"radius":27}}}}
        """);
    var legacy = store.Load().Value;
    Equal(false, legacy.NotchOpenOnHover);
    Equal(27, legacy.Customization.Notch.Surface.Radius);
    Equal(true, legacy.Widgets is { Weather: true, Location: null });
    Equal(false, legacy.Privacy.Microphone || legacy.Privacy.Camera || legacy.Productivity.Clipboard);
    Equal("app:demo", legacy.Pins.Single());
    var options = new WidgetOptions { Weather = true, Location = new("Synthetic place", 20, 10),
        CalendarPath = @"C:\Test\calendar.ics", Zones = ["bad-zone", "Asia/Kathmandu", "Asia/Kathmandu", "Europe/Berlin"],
        FocusMinutes = -1, Order = [WidgetView.Focus, WidgetView.Overview, WidgetView.Focus] };
    store.Save(legacy with { Widgets = options });
    var restored = store.Load().Value;
    Equal(true, restored.Widgets.Weather);
    Equal(options.Location, restored.Widgets.Location);
    Equal(options.CalendarPath, restored.Widgets.CalendarPath);
    Equal(2, restored.Widgets.Zones.Length);
    Equal(1, restored.Widgets.FocusMinutes);
    Equal(WidgetView.Focus, restored.Widgets.Order[0]);
    Equal(false, (restored.Widgets with { Enabled = false }).Shows(WidgetView.Focus));
    var profile = Path.Combine(folder, "widget-profile.json");
    using (var stream = File.Create(profile)) ProfileFiles.Export(stream, AppearanceProfile.Capture("Profile", restored));
    var contents = File.ReadAllText(profile);
    Equal(false, contents.Contains("calendar.ics", StringComparison.OrdinalIgnoreCase));
    Equal(false, contents.Contains("Synthetic place", StringComparison.OrdinalIgnoreCase));
    Equal(options.Location, AppearanceProfile.Capture("Profile", legacy).Apply(restored).Widgets.Location);
});

static void WeatherForecast()
{
    var location = new WeatherPlace("Neutral", 52.52, 13.40);
    var when = DateTimeOffset.FromUnixTimeSeconds(1764580800);
    using var json = JsonDocument.Parse("""
        {"timezone":"Europe/Berlin","current":{"temperature_2m":5.5,"apparent_temperature":2.5,"weather_code":61,
        "wind_speed_10m":14.3,"wind_direction_10m":120},
        "hourly":{"time":[1764580800,1764584400],"temperature_2m":[5.5,6],"weather_code":[61,3],"precipitation_probability":[45,null]},
        "daily":{"time":[1764543600],"temperature_2m_max":[7],"temperature_2m_min":[1],"weather_code":[61],"precipitation_probability_max":[75]}}
        """);
    var forecast = WidgetWeather.Parse(json.RootElement, location, when);
    Equal(5.5, forecast.Celsius);
    Equal(2.5, forecast.Feels);
    Equal(120, forecast.Direction);
    Equal(45, forecast.Hours[0].Rain);
    Equal<int?>(null, forecast.Hours[1].Rain);
    Equal(new DateOnly(2025,12,1), forecast.Days.Single().Date);
    Equal(false, forecast.Stale(when.AddMinutes(44)));
    Equal(true, forecast.Stale(when.AddMinutes(45)));
    Equal(false, forecast.Matches(location with { Longitude = 15 }, when));
    Equal(false, forecast.Matches(location, when.AddDays(3)));
    using var invalid = JsonDocument.Parse("""{"timezone":"not-a-real-timezone"}""");
    Expect<InvalidDataException>(() => WidgetWeather.Parse(invalid.RootElement, location, when));
}

static void WeatherNetworking()
{
    using var handler = new WeatherFixture();
    using var http = new HttpClient(handler);
    var service = new WidgetWeather(http);
    var loc = new WeatherPlace("Somewhere", 10, 10);
    Equal(0, service.Search(false, "Neutral place", "de", default).GetAwaiter().GetResult().Length);
    Equal<WeatherReport?>(null, service.Forecast(false, loc, DateTimeOffset.UtcNow, default).GetAwaiter().GetResult());
    Equal(0, handler.Requests);
    Equal("Synthetic City", service.Search(true, "Neutral place", "en", default).GetAwaiter().GetResult().Single().Name);
    Equal("geocoding-api.open-meteo.com", handler.Address!.Host);
    Equal(true, handler.Address.Query.Contains("Neutral%20place", StringComparison.Ordinal));
    handler.Status = HttpStatusCode.ServiceUnavailable;
    Expect<HttpRequestException>(() => service.Forecast(true, loc, DateTimeOffset.UtcNow, default).GetAwaiter().GetResult());
    handler.Status = HttpStatusCode.OK;
    handler.Body = new string('x', 193 * 1024);
    Expect<InvalidDataException>(() => service.Search(true, "Neutral place", "en", default).GetAwaiter().GetResult());
    handler.Block = true;
    var shortTimeout = new WidgetWeather(http, TimeSpan.FromMilliseconds(50));
    Expect<OperationCanceledException>(() => shortTimeout.Search(true, "Neutral place", "en", default).GetAwaiter().GetResult());
    using var cancel = new CancellationTokenSource(50);
    Expect<OperationCanceledException>(() => service.Search(true, "Neutral place", "en", cancel.Token).GetAwaiter().GetResult());
}

static void CalendarRecurrence()
{
    const string fixture = """
        BEGIN:VCALENDAR
        VERSION:2.0
        PRODID:-//NexShell//Synthetic test//EN
        BEGIN:VEVENT
        UID:weekly-fixture
        DTSTAMP:20261001T120000Z
        DTSTART;TZID=Europe/Berlin:20261022T110000
        DTEND;TZID=Europe/Berlin:20261022T120000
        RRULE:FREQ=DAILY;COUNT=4
        EXDATE;TZID=Europe/Berlin:20261024T110000
        SUMMARY:Neutral recurrence
        END:VEVENT
        BEGIN:VEVENT
        UID:weekly-fixture
        DTSTAMP:20261001T120000Z
        RECURRENCE-ID;TZID=Europe/Berlin:20261023T110000
        DTSTART;TZID=Europe/Berlin:20261023T130000
        DTEND;TZID=Europe/Berlin:20261023T140000
        SUMMARY:Moved appointment
        END:VEVENT
        BEGIN:VEVENT
        UID:day-fixture
        DTSTAMP:20261001T120000Z
        DTSTART;VALUE=DATE:20261026
        DTEND;VALUE=DATE:20261027
        SUMMARY:All-day fixture
        END:VEVENT
        END:VCALENDAR
        """;
    var result = WidgetCalendar.Parse(fixture, new DateTimeOffset(2026,10,22,12,0,0,TimeSpan.Zero));
    Equal(4, result.Events.Length);
    Equal(9, result.Events[0].Start.UtcDateTime.Hour);
    Equal("Moved appointment", result.Events[1].Title);
    Equal(11, result.Events[1].Start.UtcDateTime.Hour);
    Equal(10, result.Events[2].Start.UtcDateTime.Hour);
    Equal(true, result.Events[3].AllDay);
    Equal(new DateTime(2026,10,26), result.Events[3].Start.LocalDateTime.Date);
    Equal(false, result.Limited);
}

static void WindowsBelowBar()
{
    PixelRect bounds = new(0, 0, 1920, 1080), work = new(0, 42, 1920, 1038);
    PixelRect? Move(PixelRect frame, bool sizable = true, PixelRect? free = null) =>
        OverlayPlacement.BelowTop(new(frame.X - 7, frame.Y, frame.Width + 14, frame.Height + 7), frame, bounds, free ?? work, sizable);
    Equal<PixelRect?>(new(93, 42, 814, 607), Move(new(100, 0, 800, 600)));
    Equal<PixelRect?>(new(93, 42, 1694, 1045), Move(new(100, -60, 1680, 1200)));
    Equal<PixelRect?>(new(93, 42, 1694, 1207), Move(new(100, -60, 1680, 1200), sizable: false));
    Equal<PixelRect?>(null, Move(new(100, 42, 800, 600)));
    Equal<PixelRect?>(null, Move(bounds));
    Equal<PixelRect?>(null, Move(new(100, 0, 800, 600), free: bounds));
    Equal(new PixelRect(80, 50, 1120, 600), OverlayPlacement.Fit(1120, 800, new(0, 50, 1280, 600)));
    Equal(new PixelRect(10, 50, 700, 600), OverlayPlacement.Fit(1120, 800, new(10, 50, 700, 600)));
}

static void CalendarLimits()
{
    Expect<InvalidDataException>(() => WidgetCalendar.Parse("invalid content", DateTimeOffset.Now));
    Expect<InvalidDataException>(() => WidgetCalendar.Parse(new string('x', WidgetCalendar.Limit + 1), DateTimeOffset.Now));
    const string many = """
        BEGIN:VCALENDAR
        VERSION:2.0
        PRODID:-//NexShell//Synthetic test//EN
        BEGIN:VEVENT
        UID:limit-fixture
        DTSTAMP:20260310T091000Z
        DTSTART:20260310T094000
        DURATION:PT1M
        RRULE:FREQ=MINUTELY;COUNT=1500
        SUMMARY:Bounded fixture
        END:VEVENT
        END:VCALENDAR
        """;
    var now = new DateTimeOffset(2026,3,10,12,0,0,TimeSpan.Zero);
    var result = WidgetCalendar.Parse(many, now);
    Equal(250, result.Events.Length);
    Equal(true, result.Limited);
    using var cancel = new CancellationTokenSource();
    cancel.Cancel();
    Expect<OperationCanceledException>(() => WidgetCalendar.Parse(many, now, cancel.Token));

    // A foreign calendar must not keep a processor busy: these would take seconds each, and thousands of them fit into one file.
    foreach (var rule in new[] { "FREQ=MINUTELY", "FREQ=YEARLY;BYDAY=MO,TU,WE,TH,FR,SA,SU;BYHOUR=" + string.Join(',', Enumerable.Range(0, 24)) +
        ";BYMINUTE=" + string.Join(',', Enumerable.Range(0, 60)) })
        Expect<InvalidDataException>(() => WidgetCalendar.Parse(many.Replace("FREQ=MINUTELY;COUNT=1500", rule).Replace("DTSTART:2026", "DTSTART:1970"), now));
    // Ordinary old series stay readable.
    foreach (var rule in new[] { "FREQ=DAILY", "FREQ=WEEKLY;BYDAY=TU", "FREQ=HOURLY" })
        Equal(true, WidgetCalendar.Parse(many.Replace("FREQ=MINUTELY;COUNT=1500", rule).Replace("DTSTART:2026", "DTSTART:1990"), now).Events.Length > 0);
}

static void WorldClocks()
{
    var spring = new DateTimeOffset(2026,3,15,23,30,0,TimeSpan.Zero);
    var winter = new DateTimeOffset(2026,1,1,0,5,0,TimeSpan.Zero);
    var berlin = WidgetClock.FindZone("Europe/Berlin")!;
    var ny = WidgetClock.FindZone("America/New_York")!;
    var ktm = WidgetClock.FindZone("Asia/Kathmandu")!;
    Equal(TimeSpan.FromHours(-5), WidgetClock.Read(spring, berlin, ny).Difference);
    Equal(TimeSpan.FromHours(-6), WidgetClock.Read(winter, berlin, ny).Difference);
    Equal(true, WidgetClock.Read(spring, berlin, ny).DifferentDay);
    Equal(TimeSpan.FromMinutes(345), WidgetClock.Read(winter, TimeZoneInfo.Utc, ktm).Difference);
    Equal("05:50", WidgetClock.Read(winter, TimeZoneInfo.Utc, ktm).Format(ClockFormat.TwentyFour, System.Globalization.CultureInfo.InvariantCulture));
}

static void FocusTiming()
{
    var timer = new FocusSession();
    timer.Start(FocusPhase.Focus, 120, 1000);
    Equal(90, timer.Remaining(31000));
    timer.Pause(31000);
    Equal(false, timer.Running);
    Equal(90, timer.Remaining(100000));
    timer.Resume(100000);
    Equal<FocusPhase?>(null, timer.Advance(189999, new()));
    Equal<FocusPhase?>(FocusPhase.Focus, timer.Advance(190500, new()));
    Equal<FocusPhase?>(null, timer.Advance(195000, new()));
    Equal(false, timer.Active);
    timer.Start(FocusPhase.LongBreak, 10, 250000);
    timer.Stop();
    Equal(false, timer.Active);
}

static void FocusRecovery()
{
    var t = new FocusSession();
    var utc = DateTimeOffset.Parse("2026-03-29T00:45:00Z");
    t.Start(FocusPhase.ShortBreak, 180, 0);
    var state = t.Capture(20000, utc);
    var next = new FocusSession();
    next.Restore(state, 300, utc.AddMinutes(-60));
    Equal(160, next.Remaining(300));
    next.Restore(state, 700, utc.AddMinutes(60));
    Equal<FocusPhase?>(FocusPhase.ShortBreak, next.Advance(700, new() { AutoAdvance = true }));
    Equal(1500, next.Remaining(700));
    Equal<FocusPhase?>(null, next.Advance(700, new() { AutoAdvance = true }));
    next.Restore(new(FocusPhase.Focus, 10, 10, null, 3), 800, utc);
    next.Resume(800);
    Equal<FocusPhase?>(FocusPhase.Focus, next.Advance(10801, new() { AutoAdvance = true }));
    Equal(FocusPhase.LongBreak, next.Phase);
    Equal(900, next.Remaining(10801));
}

static void QuietFocusNotices()
{
    var state = new NotchState { QuietFocus = true };
    state.Notify(NotchNoticeKind.Bluetooth, "Bluetooth", "", 0, 1000);
    state.Notify(NotchNoticeKind.Clipboard, "Clipboard", "", 0, 1000);
    Equal<NotchNotice?>(null, state.Present(100, true).Notice);
    state.Notify(NotchNoticeKind.Phone, "Pairing", "", 100, 1000);
    state.Notify(NotchNoticeKind.CriticalBattery, "Battery", "", 100, 300);
    Equal(NotchNoticeKind.CriticalBattery, state.Present(200, true).Notice?.Kind);
    Equal(NotchNoticeKind.Phone, state.Present(400, true).Notice?.Kind);
    state.Clear(NotchNoticeKind.Phone);
    state.QuietFocus = false;
    Equal<NotchNotice?>(null, state.Present(450, true).Notice);
    state.Notify(NotchNoticeKind.Bluetooth, "Bluetooth", "", 500, 300);
    Equal(NotchNoticeKind.Bluetooth, state.Present(501, true).Notice?.Kind);
    state.QuietFocus = true;
    var media = ExampleTrack(6);
    state.SetMedia(new([media], media.Id));
    Equal<MediaItem?>(null, state.Present(510, true).Media);
    state.Expanded = true;
    Equal(media, state.Present(510, true).Media);
}

static void WidgetNotch()
{
    var notch = new NotchState { Expanded = true };
    var media = ExampleTrack(6, title: "Synthetic media");
    notch.SetMedia(new([media], media.Id));
    notch.Notify(NotchNoticeKind.Focus, "Timer complete", "Focus", 0, 8000);
    notch.Notify(NotchNoticeKind.Volume, "Volume", "40 %", 10, 1000);
    Equal(NotchNoticeKind.Focus, notch.Present(15, true).Notice?.Kind);
    Equal(media, notch.Present(15, true).Media);
    notch.FileDrag = true;
    Equal<NotchNotice?>(null, notch.Present(16, true).Notice);
    notch.FileDrag = false;
    Equal(NotchNoticeKind.Focus, notch.Present(17, true).Notice?.Kind);
    notch.Hidden = true;
    Equal<NotchNotice?>(null, notch.Present(18, true).Notice);
    notch.Hidden = false;
    Equal<NotchNotice?>(null, notch.Present(8001, true).Notice);
    Equal(media, notch.Present(8001, true).Media);
    Equal(true, IslandLayout.IsExpanded(false, false, true, true));
}

static void Expect<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new Exception($"Expected {typeof(T).Name}.");
}

static void WithStore(Action<string, SettingsStore> test)
{
    const string prefix = "nexshell-tests-";
    var directory = Directory.CreateTempSubdirectory(prefix);
    try { test(directory.FullName, new SettingsStore(directory.FullName)); }
    finally
    {
        if (directory.Name.StartsWith(prefix, StringComparison.Ordinal)
            && Path.TrimEndingDirectorySeparator(directory.Parent!.FullName) == Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())))
            directory.Delete(recursive: true);
    }
}

static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new Exception($"Expected {expected}, got {actual}.");
}

static void BetaSettings() => WithStore((folder, store) =>
{
    Equal(false, store.Load().Value.WelcomeDismissed);
    File.WriteAllText(Path.Combine(folder, "settings.json"), """
        {"version":10,"theme":"Light","showDock":false,"pins":["C:\\Windows\\notepad.exe"],"privacy":{"camera":false},"gaming":{"fpsSource":"Rtss"}}
        """);
    var previous = store.Load().Value;
    Equal(true, previous.WelcomeDismissed);
    Equal(false, previous.ShowDock);
    Equal(AppearanceMode.Light, previous.Theme);
    Equal(FpsProvider.Rtss, previous.Gaming.FpsSource);
    store.Save(previous);
    Equal(true, store.Load().Value.WelcomeDismissed);
});

static void BetaReleases()
{
    var json = System.Text.Encoding.UTF8.GetBytes("""
        [
          {"tag_name":"v9.0.0","draft":true,"prerelease":false},
          {"tag_name":"v8.00.0","draft":false,"prerelease":false},
          {"tag_name":"//example.invalid/","draft":false,"prerelease":false},
          {"tag_name":"v0.11.0-beta.2","draft":false,"prerelease":true},
          {"tag_name":"v0.11.0-beta.3","draft":false,"prerelease":true},
          {"tag_name":"v0.10.0","draft":false,"prerelease":false,"html_url":"https://example.invalid","body":"plain text"},
          {"tag_name":"v0.9.0","draft":false,"prerelease":false}
        ]
        """);
    var current = new Version(0, 10, 0);
    Equal<ReleaseInfo?>(null, ReleaseInfo.Select(json, current, includePreviews: false));
    var stable = ReleaseInfo.Select(json, new Version(0, 9, 9), includePreviews: false);
    Equal("v0.10.0", stable?.Tag);
    Equal("https://github.com/Phantom-35/NexShell/releases/tag/v0.10.0", stable?.Page.AbsoluteUri);
    Equal("plain text", stable?.Notes);
    var complete = new string('a', 879) + "🚀\nLetzter Abschnitt";
    var jsonNotes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
        { tag_name = "0.36.15", draft = false, prerelease = false, body = complete + "\u202E" });
    Equal(complete, ReleaseInfo.Select(jsonNotes, new Version(0, 36, 14), false)?.Notes);
    var latest = System.Text.Encoding.UTF8.GetBytes("""
        {"tag_name":"0.10.1","draft":false,"prerelease":false,"body":"Latest stable"}
        """);
    Equal("0.10.1", ReleaseInfo.Select(latest, current, includePreviews: false)?.Tag);
    Equal<ReleaseInfo?>(null, ReleaseInfo.Select(latest, new Version(0, 10, 1), includePreviews: false));
    Equal<ReleaseInfo?>(null, ReleaseInfo.Select(latest, new Version(0, 10, 1), includePreviews: true));
    var packageJson = $$"""
        {"tag_name":"0.10.5-beta.1","draft":false,"prerelease":true,"published_at":"2026-12-03T11:00:00Z",
         "assets":[{"name":"NexShell-Setup-0.10.5-x64.exe","state":"uploaded","size":12345,"digest":"sha256:{{new string('a', 64)}}",
          "browser_download_url":"https://github.com/Phantom-35/NexShell/releases/download/0.10.5-beta.1/NexShell-Setup-0.10.5-x64.exe"}]}
        """;
    ReleaseInfo? SelectPackage(string text, bool include = true) => ReleaseInfo.Select(
        System.Text.Encoding.UTF8.GetBytes(text), new Version(0, 10, 4), includePreviews: include);
    Equal(12345L, SelectPackage(packageJson)?.Package?.Bytes);
    Equal(3, SelectPackage(packageJson)?.Published?.Day);
    Equal<ReleaseInfo?>(null, SelectPackage(packageJson, false));
    Equal<UpdatePackage?>(null, SelectPackage(packageJson.Replace("12345", "300000000"))?.Package);
    Equal<UpdatePackage?>(null, SelectPackage(packageJson.Replace("github.com", "example.invalid"))?.Package);
    Equal<UpdatePackage?>(null, SelectPackage(packageJson.Replace("sha256:", "sha512:"))?.Package);
    Equal("v0.11.0-beta.3", ReleaseInfo.Select(json, current, includePreviews: true)?.Tag);
    Equal<ReleaseInfo?>(null, ReleaseInfo.Select(json, current, includePreviews: false));
}

sealed class TaskbarFixture : ITaskbarVisibility
{
    public Dictionary<TaskbarIdentity, bool> Windows { get; } = [];
    public List<(TaskbarIdentity, bool)> Changes { get; } = [];
    public bool FailHideAfterApplying { get; set; }
    public bool DenyRestore { get; set; }

    public TaskbarSurface[] Snapshot() => Windows.Select(pair => new TaskbarSurface(pair.Key, pair.Value)).ToArray();
    public bool? CurrentVisibility(TaskbarIdentity target) => Windows.TryGetValue(target, out bool visible) ? visible : null;

    public bool SetVisibility(TaskbarIdentity target, bool visible)
    {
        Changes.Add((target, visible));
        if (visible && DenyRestore) return false;
        Windows[target] = visible;
        return visible || !FailHideAfterApplying;
    }
}

sealed class TaskbarReservation : IDisposable
{
    public bool Removed { get; private set; }
    public void Dispose() => Removed = true;
}

sealed class WeatherFixture : HttpMessageHandler
{
    public int Requests { get; private set; }
    public Uri? Address { get; private set; }
    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
    public string Body { get; set; } = """{"results":[{"name":"Synthetic City","latitude":12,"longitude":34}]}""";
    public bool Block { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests++;
        Address = request.RequestUri;
        if (Block) await Task.Delay(TimeSpan.FromMinutes(1), cancellationToken);
        return new(Status) { Content = new StringContent(Body) };
    }
}
