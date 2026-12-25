namespace NexShell.Core;

public enum ModeKind { Focus, Gaming }
public enum ModeActionResult { Requested, AlreadyOpen, Unavailable, Failed, Running, Done }
public enum ModeStepKind { App, Music, Volume, Windows, Dock, Timer, Quiet }
public readonly record struct ModeStep(ModeStepKind Kind, string Label, ModeActionResult Result, string? AppKey = null);

public sealed record ModeProfile
{
    public static readonly Guid FocusId = Guid.Parse("da13426b-dcf6-495b-a55b-14a51e3f2420");
    public static readonly Guid GamingId = Guid.Parse("a055cb71-1598-4418-9dfe-dde2b2dc8207");
    public Guid Id { get; init; }
    public string Name { get; init; } = "";
    public ModeKind Kind { get; init; }
    public bool Quiet { get; init; } = true;
    public bool Timer { get; init; }
    public Guid? TaskId { get; init; }
    public bool ResumeSpotify { get; init; }
    public string? SpotifyPlaylist { get; init; }
    /// <summary>Display name of the chosen playlist. The id above stays the only value used for playback.</summary>
    public string? PlaylistName { get; init; }
    public string[] Apps { get; init; } = [];
    public int? Volume { get; init; }
    public bool HideDock { get; init; }
    public bool TidyWindows { get; init; }
    public bool CloseApps { get; init; }
    public bool StartWithGame { get; init; }
    public bool Ready { get; init; }

    /// <summary>A profile that was never set up would change next to nothing, so the Island asks first.</summary>
    public bool Configured => Ready || Apps.Length > 0 || SpotifyPlaylist is not null || ResumeSpotify ||
        Volume is not null || HideDock || TidyWindows || TaskId is not null;

    public static ModeProfile[] Defaults() =>
    [
        new() { Id = FocusId, Kind = ModeKind.Focus, Timer = true },
        new() { Id = GamingId, Kind = ModeKind.Gaming }
    ];

    public static ModeProfile[] NormalizeAll(ModeProfile[]? values)
    {
        var profiles = (values ?? []).Where(p => p is not null && p.Id != Guid.Empty && Enum.IsDefined(p.Kind))
            .DistinctBy(p => p.Id).Take(12).Select(p => p with
            {
                Kind = p.Id == FocusId ? ModeKind.Focus : p.Id == GamingId ? ModeKind.Gaming : p.Kind,
                Name = new string((p.Name ?? "").Where(c => !char.IsControl(c)).Take(48).ToArray()).Trim(),
                SpotifyPlaylist = ParsePlaylist(p.SpotifyPlaylist),
                PlaylistName = ParsePlaylist(p.SpotifyPlaylist) is null ? null : CleanName(p.PlaylistName),
                Volume = p.Volume is int level ? Math.Clamp(level, 0, 100) : null,
                StartWithGame = p.StartWithGame && (p.Id == GamingId || p.Id != FocusId && p.Kind == ModeKind.Gaming),
                Apps = (p.Apps ?? []).Where(DockModel.IsPin).Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToArray()
            }).Where(p => p.Name.Length != 0 || p.Id == FocusId || p.Id == GamingId).ToArray();
        return Defaults().Select(p => profiles.FirstOrDefault(value => value.Id == p.Id) ?? p)
            .Concat(profiles.Where(p => p.Id != FocusId && p.Id != GamingId)).Take(12).ToArray();
    }

    private static string? CleanName(string? value)
    {
        value = new string((value ?? "").Where(c => !char.IsControl(c)).Take(80).ToArray()).Trim();
        return value.Length == 0 ? null : value;
    }

    public static string? ParsePlaylist(string? value)
    {
        value = value?.Trim();
        if (value is null) return null;
        if (Uri.TryCreate(value, UriKind.Absolute, out var link))
        {
            if (link.Scheme == "spotify" && value.StartsWith("spotify:playlist:", StringComparison.OrdinalIgnoreCase))
                value = value["spotify:playlist:".Length..].Split('?', ':')[0];
            else if (link.Scheme == Uri.UriSchemeHttps && link.Host.EndsWith(".spotify.com", StringComparison.OrdinalIgnoreCase))
            {
                // Shared links may carry a language segment such as /intl-de/.
                var parts = link.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
                int at = Array.FindIndex(parts, part => part.Equals("playlist", StringComparison.OrdinalIgnoreCase));
                if (at is < 0 or > 1 || at + 1 >= parts.Length) return null;
                value = parts[at + 1];
            }
        }
        return value is { Length: 22 } && value.All(char.IsAsciiLetterOrDigit) ? value : null;
    }

    public static bool IsSpotifySource(string source) =>
        source.Equals("Spotify.exe", StringComparison.OrdinalIgnoreCase) ||
        source.Equals("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", StringComparison.OrdinalIgnoreCase);
}

public sealed class ModeRun(ModeProfile profile, long started)
{
    private readonly List<ModeStep> _steps = [];
    public ModeProfile Profile { get; } = profile;
    public long Started { get; } = started;
    public IReadOnlyList<ModeStep> Steps => _steps;
    public bool Preparing { get; set; } = true;
    public ulong? OwnedTimer { get; set; }

    /// <summary>Adds a step or replaces the previous state of the same step.</summary>
    public void Set(ModeStepKind kind, string label, ModeActionResult result, string? key = null)
    {
        var step = new ModeStep(kind, label, result, key);
        int at = _steps.FindIndex(item => item.Kind == kind && item.AppKey == key);
        if (at < 0) _steps.Add(step); else _steps[at] = step;
    }

    public ModeActionResult? Result(ModeStepKind kind)
    {
        foreach (var step in _steps) if (step.Kind == kind) return step.Result;
        return null;
    }
}

/// <summary>Remembers a value that a mode replaced and gives it back only while nobody else changed it.</summary>
public readonly record struct BorrowedVolume(string Endpoint, int Before, int Set)
{
    public int? Restore(OutputVolume? now) =>
        now is { } current && current.Endpoint == Endpoint && Math.Abs(current.Percent - Set) <= 1 && Before != Set ? Before : null;
}

/// <summary>Decides whether the page Spotify shows is the playlist that was just opened, so no other playlist is started.</summary>
public static class PlaylistPage
{
    public static bool Accept(string shown, string? before, string? known, TimeSpan waited)
    {
        if (known is not null && shown.Equals(known, StringComparison.CurrentCultureIgnoreCase)) return true;
        if (before is null || !shown.Equals(before, StringComparison.CurrentCultureIgnoreCase)) return true;
        // The same page is still open. Without a known name it may simply be the requested one.
        return known is null && waited > TimeSpan.FromSeconds(4);
    }
}
