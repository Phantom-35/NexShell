namespace NexShell.Core;

public sealed record InstalledApp(string Key, string Name, string? Executable)
{
    /// <summary>What Windows starts: a file, an address or a shell object. Null for packaged programs.</summary>
    public string? Target { get; init; }
    public string? Arguments { get; init; }
    /// <summary>First-level Start menu folder, null when unknown and empty at the top.</summary>
    public string? Folder { get; init; }
    public string? FolderName { get; init; }
    /// <summary>Windows knows the package as a game.</summary>
    public bool Game { get; init; }
    /// <summary>Changes whenever the picture of the program may have changed.</summary>
    public string Stamp { get; init; } = "";
    /// <summary>Further app identities of the same program.</summary>
    public string[] Aliases { get; init; } = [];

    /// <summary>Nothing about the program changed. The record alone compares the aliases by reference.</summary>
    public bool Same(InstalledApp other) => Aliases.SequenceEqual(other.Aliases) && this with { Aliases = other.Aliases } == other;

    public bool Answers(string key) => StringComparer.OrdinalIgnoreCase.Equals(Key, key) || Aliases.Contains(key, StringComparer.OrdinalIgnoreCase);
}
public sealed record TrackedWindow(nint Handle, uint ProcessId, string Title, string? AppId,
    string? Executable, string Name, bool Active, bool Minimized);
public sealed record DockEntry(string Key, string Name, string? Executable, bool CanLaunch, string? Pin,
    TrackedWindow[] Windows)
{
    public bool Active => Windows.Any(window => window.Active);
}

public static class DockModel
{
    private static readonly StringComparer Keys = StringComparer.OrdinalIgnoreCase;
    public const string CatalogPrefix = "app:";

    public static bool IsCatalogKey(string? key) => key is { Length: > 4 and <= 1024 }
        && key.StartsWith(CatalogPrefix, StringComparison.Ordinal) && !key.Any(char.IsControl);

    public static string CatalogKey(string appId) => CatalogPrefix + appId;

    public static bool IsPin(string? key) => IsCatalogKey(key) || AppSettings.IsExecutablePath(key);

    public static DockEntry[] Project(IReadOnlyList<string> pins, IReadOnlyList<InstalledApp> catalog,
        IReadOnlyList<TrackedWindow> windows, string explorer)
    {
        var byKey = catalog.ToDictionary(app => app.Key, Keys);
        foreach (var app in catalog)
            foreach (string alias in app.Aliases) byKey.TryAdd(alias, app);
        // Several entries may share a file. The one that starts it plainly stands for it.
        var byPath = catalog.Where(app => app.Executable is not null).GroupBy(app => app.Executable!, Keys)
            .Select(group => (group.Key, Apps: group.Count() == 1 ? group.ToArray() : group.Where(app => string.IsNullOrEmpty(app.Arguments)).ToArray()))
            .Where(group => group.Apps.Length == 1).ToDictionary(group => group.Key, group => group.Apps[0], Keys);
        InstalledApp? Resolve(string? key, string? executable)
        {
            if (key is not null && byKey.TryGetValue(key, out var exact))
                return exact;
            return executable is not null && byPath.TryGetValue(executable, out var match) ? match : null;
        }
        string GroupKey(TrackedWindow window)
        {
            if (Keys.Equals(window.Executable, explorer))
                return explorer;
            string? explicitKey = window.AppId is null ? null : CatalogKey(window.AppId);
            return Resolve(explicitKey, explicitKey is null ? window.Executable : null)?.Key
                ?? explicitKey ?? window.Executable ?? "window:" + window.ProcessId;
        }

        var groups = windows.GroupBy(GroupKey, Keys).ToDictionary(group => group.Key, group => group.ToArray(), Keys);
        var result = new List<DockEntry>();
        var seen = new HashSet<string>(Keys);
        Add(explorer, "Datei-Explorer", explorer, true, null);
        foreach (string pin in pins)
        {
            // The File Explorer always stands in the Dock already.
            if (Keys.Equals(pin, StartCatalog.ExplorerKey)) continue;
            var installed = Resolve(pin, IsCatalogKey(pin) || Keys.Equals(pin, explorer) ? null : pin);
            Add(installed?.Key ?? pin, installed?.Name ?? Label(pin), installed?.Executable ?? (IsCatalogKey(pin) ? null : pin),
                installed is not null || !IsCatalogKey(pin), pin);
        }
        foreach (var (key, group) in groups.OrderBy(pair => pair.Value[0].Name, StringComparer.CurrentCultureIgnoreCase)
                     .ThenBy(pair => pair.Key, Keys))
        {
            byKey.TryGetValue(key, out var installed);
            var representative = group[0];
            bool knownPath = AppSettings.IsExecutablePath(representative.Executable);
            Add(key, installed?.Name ?? representative.Name, installed?.Executable ?? representative.Executable,
                installed is not null || knownPath && !IsCatalogKey(key), null);
        }
        return result.ToArray();

        void Add(string groupKey, string name, string? executable, bool launchable, string? pin)
        {
            if (seen.Add(groupKey))
                result.Add(new(groupKey, name, executable, launchable, pin, groups.GetValueOrDefault(groupKey) ?? []));
        }
    }

    /// <summary>Windows on displays without their own Dock stay reachable through the main one.</summary>
    public static TrackedWindow[] OnDisplay(IEnumerable<TrackedWindow> windows, IReadOnlyDictionary<nint, PixelRect> places,
        PixelRect display, IReadOnlyCollection<PixelRect> docks, bool main) =>
        windows.Where(window => !places.TryGetValue(window.Handle, out var place) ? main
            : place == display || main && !docks.Contains(place)).ToArray();

    public static string Label(string key)
    {
        if (IsCatalogKey(key))
            return key[CatalogPrefix.Length..];
        int start = key.LastIndexOf('\\') + 1;
        return key.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? key[start..^4] : key[start..];
    }

    public static string[] MovePin(string[] pins, string source, string target, bool after)
    {
        if (Keys.Equals(source, target) || !pins.Contains(source, Keys) || !pins.Contains(target, Keys))
            return pins;
        var moved = pins.Where(pin => !Keys.Equals(pin, source)).ToList();
        moved.Insert(moved.FindIndex(pin => Keys.Equals(pin, target)) + (after ? 1 : 0), source);
        return moved.ToArray();
    }

    public static bool CoversMonitor(PixelRect window, PixelRect monitor, bool minimized,
        bool hasMaximizedFrame, bool appWindow)
    {
        const int tolerance = 2;
        return appWindow && !minimized && !hasMaximizedFrame && monitor.Width > 0 && monitor.Height > 0
            && window.X <= monitor.X + tolerance && window.Y <= monitor.Y + tolerance
            && (long)window.X + window.Width >= (long)monitor.X + monitor.Width - tolerance
            && (long)window.Y + window.Height >= (long)monitor.Y + monitor.Height - tolerance;
    }
}
