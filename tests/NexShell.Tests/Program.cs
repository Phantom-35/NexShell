using NexShell.Core;

(string Name, Action Run)[] tests =
[
    ("Defaults and settings normalization", NormalizeSettings),
    ("Only absolute local executable syntax is accepted", ValidatePaths),
    ("Settings round-trip and replacement", RoundTrip),
    ("Corruption recovers a previous valid copy", Recover),
    ("Invalid settings fall back to defaults", InvalidSettings),
    ("Newer settings stay intact", PreserveNewer),
    ("A newer backup stays intact", PreserveNewerBackup),
    ("Failed write keeps the last saved file", PreserveOnFailure),
    ("Preferred, default and disconnected monitor resolution", ResolveMonitor),
    ("100% placement honors work area", PlaceAtStandardDpi),
    ("150% placement on a monitor left of and above primary", PlaceAtMixedDpi),
    ("Large overlays are clamped to the available work area", FitSmallDisplay),
    ("Version 1 executable pins migrate alongside catalog settings", MigrateDockSettings),
    ("Catalog and legacy pins merge with active and minimized windows", MergeDockGroups),
    ("Distinct AppUserModelIDs retain separate groups", KeepDistinctProfiles),
    ("Missing catalog apps retain their pin and order", PreserveMissingPin),
    ("Drag reorder respects both insertion positions", ReorderDock),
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
    ("File drag protects Notch state and resumes the current media and alerts", ProductivityNotch)
];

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
    Equal(AccentTone.Jade, settings.Accent);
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
    Equal(false, previous.NotchBluetooth);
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
    Equal("#151B22", visual.CustomCanvas);
    Equal("#04F5AB", visual.CustomAccent);
    Equal(50, visual.MotionPercent);
    Equal(130, visual.TextPercent);
    Equal(200, visual.Notch.CompactWidth);
    Equal(36, visual.Notch.EdgeGap);
    Equal(78, visual.Notch.Surface.Opacity);
    Equal(3, visual.Notch.Surface.BorderWidth);
    Equal<string?>(null, visual.Notch.Surface.Border);
    Equal(OverlayAlignment.Center, visual.Dock.Alignment);
    Equal(40, visual.Dock.IconSize);
    Equal(0, visual.Dock.RevealDelay);
    var preset = Customization.ApplyPreset(settings with { DockMonitorId = "external", StartInBackground = true }, ProfilePreset.Glass);
    Equal("external", preset.DockMonitorId);
    Equal(true, preset.StartInBackground);
    Equal(SurfaceMaterial.Tinted, preset.Customization.Dock.Surface.Material);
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
    Equal(new Shortcut(ShortcutAction.Search, ShortcutModifiers.Control, 'J'), settings.Shortcuts.Single());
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
