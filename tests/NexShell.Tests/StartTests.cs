using NexShell.Core;

internal static class StartTests
{
    private static InstalledApp App(string id, string name, string? target = null, string? arguments = null) =>
        new("app:" + id, name, AppSettings.IsExecutablePath(target) ? target : null) { Target = target, Arguments = arguments };

    internal static void Faults()
    {
        static void Is(FaultAnswer expected, FaultAnswer actual) { if (expected != actual) throw new InvalidOperationException($"Expected {expected}, got {actual}."); }
        var policy = new FaultPolicy(0);
        Is(FaultAnswer.GoOn, policy.Next(1_000));
        Is(FaultAnswer.GoOn, policy.Next(2_000));
        Is(FaultAnswer.Stop, policy.Next(3_000));
        policy = new FaultPolicy(0);
        // Single errors far apart never add up.
        for (long time = 200_000; time < 2_000_000; time += 40_000) Is(FaultAnswer.GoOn, policy.Next(time));
        Is(FaultAnswer.GoOn, policy.Next(3_000_000));
        Is(FaultAnswer.GoOn, policy.Next(3_000_010));
        Is(FaultAnswer.Restart, policy.Next(3_000_020));
        Is(FaultAnswer.Restart, new FaultPolicy(0).Next(FaultPolicy.Settled, fatal: true));
        Is(FaultAnswer.Stop, new FaultPolicy(0).Next(FaultPolicy.Settled - 1, fatal: true));
    }

    internal static void Catalog()
    {
        InstalledApp[] apps =
        [
            App("bash", "Git Bash", @"C:\Git\git-bash.exe", "--cd-to-home"), App("gui", "Git GUI", @"C:\Git\cmd\git-gui.exe"),
            App("https://example.org/faq", "Git FAQs", "https://example.org/faq"), App("notes", "Git Release Notes", @"C:\Git\ReleaseNotes.html"),
            App("old.studio", "Studio", @"C:\Studio\Studio.exe"), App("new.studio", "Studio", @"C:\Studio\studio.exe"),
            App("web.1", "Mail", @"C:\Browser\proxy.exe", "--app-id=1"), App("web.2", "Mail", @"C:\Browser\proxy.exe", "--app-id=2"),
            App("Mail_1!App", "Mail"), App("lonely", "Viewer", @"C:\Viewer\viewer.exe"), App("gone", "Viewer entfernen", @"C:\Windows\System32\msiexec.exe", "/X {0}"),
            App("events", "Ereignisanzeige", @"C:\Windows\system32\eventvwr.msc", "/s"), App("map", "Zeichentabelle", @"C:\Windows\system32\charmap.exe"),
            App("steam://rungameid/1", "Game", "steam://rungameid/1"), App("Microsoft.Windows.Explorer", "Explorer", "::{1}"),
            App("tray", "Tray", @"C:\Tray\tray.exe", "--tray")
        ];
        StartLink[] links =
        [
            new("Git", "Git", "Git Bash", null, @"c:\git\GIT-BASH.exe", "--cd-to-home"), new("Git", "Git", "Git GUI", null, null, null, "7"),
            new("Git", "Git", "Git FAQs", null, "https://example.org/faq", null), new("Git", "Git", "Git Release Notes", null, @"C:\Git\ReleaseNotes.html", null),
            new("Studio", "Studio", "Studio", "new.studio", null, null), new("", "", "Studio", "old.studio", null, null),
            new("Web", "Web apps", "Mail", "web.1", null, null), new("Web", "Web apps", "Mail", "web.2", null, null),
            new("Viewer", "Viewer", "Viewer", null, @"C:\Viewer\viewer.exe", ""), new("Viewer", "Viewer", "Remove", null, @"C:\Windows\System32\msiexec.exe", "/X {0}"),
            new("Administrative Tools", "Verwaltung", "Event Viewer", null, @"C:\Windows\system32\eventvwr.msc", "/s"),
            new("Accessories", "Zubehör", "Character Map", null, @"C:\Windows\system32\charmap.exe", ""),
            new("Startup", "Autostart", "Tray", null, @"C:\Tray\tray.exe", "--tray")
        ];
        var catalog = StartCatalog.Merge(StartCatalog.Place(apps, links));
        Check(catalog.Length == 15 && catalog.Single(app => app.Name == "Studio") is { Key: "app:old.studio", Aliases: ["app:new.studio"] }, "One program with two identities is one entry, the one at the top");
        Check(catalog.Count(app => app.Name == "Mail") == 3, "Web apps and the packaged program of the same name stay three programs");
        Check(catalog.Single(app => app.Key == "app:gui").Stamp == "|7" && catalog.Single(app => app.Key == "app:Mail_1!App").Folder is null, "The stamp follows the shortcut, a package has none");

        var grid = StartCatalog.Arrange(catalog, []);
        Check(grid.Select(item => item.Name).SequenceEqual(["Game", "Git", "Mail", "Studio", "Viewer", "Web apps", "Windows Tools"]), string.Join(", ", grid.Select(item => item.Name)));
        Check(grid[1].Folder!.Apps.Select(app => app.Name).SequenceEqual(["Git Bash", "Git GUI"]), "Web links and documents leave the folder");
        Check(grid[4] is { Folder: null, App.Key: "app:lonely" }, "A folder with a single program is no folder");
        Check(grid[6].Folder!.Apps.Length == 2, "The Windows folders form one");
        Check(StartCatalog.Arrange(catalog, ["app:gui", "app:new.studio"]).Select(item => item.Name).SequenceEqual(["Game", "Git Bash", "Mail", "Viewer", "Web apps", "Windows Tools"]),
            "Hiding works through every identity and dissolves a folder");

        foreach (var (target, arguments, extra) in new (string?, string?, bool)[]
        {
            (null, null, false), (@"C:\A\a.exe", null, false), (@"C:\A\Uninstall.exe", null, true), (@"C:\A\unins000.exe", null, true), (@"C:\A\a.exe", "--uninstall", true),
            (@"C:\A\manual.pdf", null, true), (@"C:\A\help.chm", null, true), (@"C:\A\page.url", null, true), (@"C:\A\Samples", null, true),
            (@"C:\Windows\explorer.exe", @"C:\A", true), (@"C:\Windows\explorer.exe", "", false), ("http://example.org", null, true), ("::{2}", null, false), (@"C:\Windows\hh.exe", @"C:\A\a.chm", true)
        })
            Check(StartCatalog.IsExtra(App("x", "Tool", target, arguments)) == extra, $"{target} {arguments}");
        foreach (var (name, target, extra) in new[]
        {
            ("Geek Uninstaller", @"C:\Geek\geek.exe", false), ("Studio Uninstaller", @"C:\Studio\uninstall.exe", true),
            ("Studio Uninstaller", @"C:\Studio\unins000.exe", true), ("Studio Uninstaller", @"C:\Studio\uninst.exe", true), ("Uninstaller", @"C:\Studio\remove.exe", true), ("Uninstall Studio", @"C:\Studio\remove.exe", true)
        })
            Check(StartCatalog.IsExtra(App("x", name, target)) == extra, $"{name} {target}");
        Check(App("x", "Tool", @"C:\A\a.exe") with { Aliases = ["b"] } is var first && first.Same(first with { Aliases = ["b"] }) &&
            !first.Same(first with { Aliases = ["c"] }) && !first.Same(first with { Stamp = "2" }), "An unchanged program is recognised");

        // The Dock shows a window of either identity on the same tile and starts the plain command of a shared file.
        var window = new TrackedWindow(1, 1, "Studio", "new.studio", @"C:\Studio\Studio.exe", "Studio", true, false);
        Check(DockModel.Project(["app:new.studio", StartCatalog.ExplorerKey], catalog, [window], @"C:\Windows\explorer.exe") is [_, { Key: "app:old.studio", Windows.Length: 1 }], "Aliases share one tile");
        Check(DockModel.Project([@"C:\S\s.exe"], [App("a", "Suite", @"C:\S\s.exe"), App("b", "Suite Proxy", @"C:\S\s.exe", "-p")], [], "explorer")[1].Key == "app:a", "The plain entry stands for its file");
    }

    internal static void Groups()
    {
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        Check(AppGroups.Of(App("a", "Irgendein Spiel", @"D:\Steam\steamapps\common\Spiel\spiel.exe")) == AppGroup.Games, "Game folder");
        Check(AppGroups.Of(App("a", "Irgendein Spiel", "steam://rungameid/1")) == AppGroup.Games && AppGroups.Of(App("a", "X") with { Game = true }) == AppGroup.Games, "Address and package");
        Check(AppGroups.Of(App("a", "Werkzeug", Path.Combine(windows, "System32", "werkzeug.exe"))) == AppGroup.Tools, "Part of Windows");
        Check(AppGroups.Of(App("a", "Prompt", Path.Combine(windows, "System32", "cmd.exe"), "/k vars.bat")) == AppGroup.Programs, "A shell with its own script belongs to its program");
        Check(AppGroups.Of(App("a", "Mainsteam", @"C:\A\a.exe")) == AppGroup.Programs, "Whole words only");
    }

    internal static void Icons()
    {
        string folder = Path.Combine(Path.GetTempPath(), "nexshell-icons-" + Guid.NewGuid().ToString("N")), file = Path.Combine(folder, "icons.cache");
        try
        {
            var cache = new IconCache(file, maxEntries: 3);
            Check(cache.Read("a", "1") is null, "A missing file is an empty cache");
            foreach (string key in new[] { "a", "b", "c" }) cache.Write(key, "1", [1, 2, (byte)key[0]]);
            cache.Save();
            cache = new(file, maxEntries: 3);
            Check(cache.Has("A", "1") && !cache.Has("a", "2") && cache.Read("a", "2") is null, "A changed source is drawn again");
            Check(cache.Read("b", "1") is [1, 2, (byte)'b'] && cache.Read("c", null) is [_, _, (byte)'c'], "Pictures survive a restart");
            cache.Write("d", "1", [9]);
            cache.Save();
            Check(cache.Read("b", "1") is not null && cache.Read("d", "1") is [9] && new IconCache(file) is var next && !next.Has("a", "1") && next.Has("c", "1"), "The unused picture goes first");
            using (var damaged = File.OpenWrite(file)) damaged.SetLength(damaged.Length - 1);
            Check(new IconCache(file) is var rest && (rest.Has("b", "1") || rest.Has("c", "1") || rest.Has("d", "1")), "A cut file keeps its complete part");
            File.WriteAllText(file, "not a cache");
            cache = new(file);
            Check(!cache.Has("b", "1"), "A foreign file is ignored");
            cache.Write("e", "1", [5]);
            cache.Save();
            Check(new IconCache(file).Read("e", "1") is [5], "and replaced");
            cache.Clear();
            Check(!File.Exists(file), "Clearing removes the file");
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
        var settings = new AppSettings { HiddenApps = ["app:a", "APP:a", "app:A", "", null!, @"C:\A\a.exe"] }.Normalize();
        Check(settings.HiddenApps.SequenceEqual(["app:a", @"C:\A\a.exe"]), "Hidden programs normalize");
    }

    private static void Check(bool success, string scenario) { if (!success) throw new InvalidOperationException(scenario); }
}
