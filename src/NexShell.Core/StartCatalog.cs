namespace NexShell.Core;

/// <summary>One shortcut of the Windows Start menu. Folder is the name on disk of its first-level folder, empty at the top.</summary>
public sealed record StartLink(string Folder, string FolderName, string Name, string? AppId, string? Target, string? Arguments, string Stamp = "");

public sealed record StartFolder(string Id, string Name, InstalledApp[] Apps);

/// <summary>Either one program or one folder of the grid.</summary>
public sealed record StartItem(InstalledApp? App, StartFolder? Folder)
{
    public string Name => App?.Name ?? Folder!.Name;
}

/// <summary>
/// Turns the flat list Windows reports into what its own Start menu shows: every program once, shortcuts that share a
/// folder together, documents and uninstallers left out of the grid.
/// </summary>
public static class StartCatalog
{
    private static readonly StringComparer Keys = StringComparer.OrdinalIgnoreCase;
    public const string ExplorerKey = DockModel.CatalogPrefix + "Microsoft.Windows.Explorer";
    public const string ToolsFolder = "Windows Tools";
    private const string AdministrativeTools = DockModel.CatalogPrefix + "Microsoft.Windows.AdministrativeTools";
    private const string Autostart = "Startup";

    // Windows 11 shows all of these behind its single entry "Windows Tools".
    private static readonly HashSet<string> ToolFolders = new(["Administrative Tools", "Accessories", "System Tools", "Maintenance", "Windows PowerShell"], Keys);
    private static readonly HashSet<string> ProgramTypes = new([".exe", ".com", ".bat", ".cmd", ".ps1", ".vbs", ".msc", ".cpl", ".scr", ".jar",
        ".lnk", ".appref-ms", ".application", ".py", ".pyw"], Keys);
    private static readonly string[] Removers = ["uninstall", "deinstall", "unins0", "msiexec /x"];

    /// <summary>Finds the shortcut behind each entry, which tells its folder and when its picture may have changed.</summary>
    public static InstalledApp[] Place(IEnumerable<InstalledApp> apps, IReadOnlyList<StartLink> links)
    {
        // A shortcut at the top wins over the same one in a folder, and any place wins over the autostart folder.
        var ordered = links.OrderBy(link => Keys.Equals(link.Folder, Autostart) ? 2 : link.Folder.Length == 0 ? 0 : 1).ToArray();
        var byId = Index(ordered.Where(link => link.AppId is not null), link => link.AppId!);
        var byTarget = Index(ordered.Where(link => link.Target is not null), link => Command(link.Target, link.Arguments));
        var byName = Index(ordered, link => link.Name);
        return apps.Select(app =>
        {
            // A packaged program has no shortcut. One with the same name belongs to something else.
            if (app.Target is null) return app;
            var link = byId.GetValueOrDefault(app.Key[DockModel.CatalogPrefix.Length..]) ?? byTarget.GetValueOrDefault(Command(app.Target, app.Arguments))
                ?? byName.GetValueOrDefault(app.Name);
            if (link is null) return app;
            bool tools = ToolFolders.Contains(link.Folder);
            return app with
            {
                Folder = tools ? ToolsFolder : link.Folder, FolderName = tools ? ToolsFolder : link.FolderName, Stamp = app.Stamp + "|" + link.Stamp
            };
        }).ToArray();

        static Dictionary<string, StartLink> Index(IEnumerable<StartLink> links, Func<StartLink, string> key) =>
            links.GroupBy(key, Keys).ToDictionary(group => group.Key, group => group.First(), Keys);
    }

    /// <summary>
    /// Joins entries that start the same command under the same name. An installer that changed its app identity leaves such a pair.
    /// Another name or other arguments make another program, as with web apps of one browser.
    /// </summary>
    public static InstalledApp[] Merge(IEnumerable<InstalledApp> apps)
    {
        var result = new List<InstalledApp>();
        foreach (var group in apps.GroupBy(app => app.Target is null || app.Target.StartsWith("::", StringComparison.Ordinal)
                     ? app.Key : app.Name + "\n" + Command(app.Target, app.Arguments), Keys))
        {
            var same = group.OrderBy(app => app.Folder is null or "" ? 0 : 1).ThenBy(app => app.Key, Keys).ToArray();
            result.Add(same.Length == 1 ? same[0] : same[0] with { Aliases = same.Skip(1).Select(app => app.Key).ToArray() });
        }
        return result.ToArray();
    }

    /// <summary>Documents, web links, folders and uninstallers. They stay out of the grid and are found by searching.</summary>
    public static bool IsExtra(InstalledApp app)
    {
        if (app.Key == AdministrativeTools || Keys.Equals(app.Folder, Autostart)) return true;
        if (app.Target is not { } target || target.StartsWith("::", StringComparison.Ordinal)) return false;
        if (Scheme(target) is { } scheme) return scheme is "http" or "https" or "file" or "mailto";
        if (!ProgramTypes.Contains(Path.GetExtension(target))) return true;
        string program = Path.GetFileName(target), arguments = app.Arguments ?? "";
        if (arguments.Length > 0 && (Keys.Equals(program, "explorer.exe") || Keys.Equals(program, "hh.exe"))) return true;
        // „Geek Uninstaller“ is a program of its own, as long as its file does not say otherwise.
        string name = app.Name.EndsWith(" Uninstaller", StringComparison.OrdinalIgnoreCase) ? "" : app.Name;
        string text = string.Join('\n', name, program, Keys.Equals(program, "msiexec.exe") ? "msiexec " + arguments.TrimStart() : arguments);
        return Removers.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>What a list of programs offers: no extras and no second entry for the File Explorer, which NexShell adds itself.</summary>
    public static InstalledApp[] Programs(IEnumerable<InstalledApp> apps) =>
        apps.Where(app => !Keys.Equals(app.Key, ExplorerKey) && !IsExtra(app)).ToArray();

    /// <summary>The grid from A to Z. A folder with a single program is no folder.</summary>
    public static StartItem[] Arrange(IEnumerable<InstalledApp> apps, IReadOnlyCollection<string> hidden)
    {
        var shown = Programs(apps).Where(app => !hidden.Any(app.Answers)).ToArray();
        var items = new List<StartItem>();
        foreach (var group in shown.GroupBy(app => app.Folder ?? "", Keys))
        {
            var members = group.OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
            if (group.Key.Length == 0 || members.Length == 1) items.AddRange(members.Select(app => new StartItem(app, null)));
            else items.Add(new(null, new(group.Key, members[0].FolderName ?? group.Key, members)));
        }
        return items.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    public static string[] NormalizeHidden(string[]? keys) => (keys ?? []).Where(DockModel.IsPin).Distinct(Keys).Take(512).ToArray();

    /// <summary>The part before the colon of an address like steam://, null for a path.</summary>
    internal static string? Scheme(string target)
    {
        int colon = target.IndexOf(':');
        return colon > 1 && target.AsSpan(0, colon).IndexOfAny('\\', '/', ' ') < 0 ? target[..colon].ToLowerInvariant() : null;
    }

    private static string Command(string? target, string? arguments) => target + "\n" + arguments?.Trim();
}
