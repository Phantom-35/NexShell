namespace NexShell.Core;

public enum ModeKind { Focus, Gaming }
public enum ModeActionResult { Requested, AlreadyOpen, Unavailable, Failed }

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
    public string[] Apps { get; init; } = [];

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
                Apps = (p.Apps ?? []).Where(DockModel.IsPin).Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToArray()
            }).Where(p => p.Name.Length != 0 || p.Id == FocusId || p.Id == GamingId).ToArray();
        return Defaults().Select(p => profiles.FirstOrDefault(value => value.Id == p.Id) ?? p)
            .Concat(profiles.Where(p => p.Id != FocusId && p.Id != GamingId)).Take(12).ToArray();
    }

    public static string? ParsePlaylist(string? value)
    {
        value = value?.Trim();
        const string prefix = "https://open.spotify.com/playlist/";
        if (value?.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true)
            value = value[prefix.Length..].Split('?', '#')[0];
        return value is { Length: 22 } && value.All(char.IsAsciiLetterOrDigit) ? value : null;
    }

    public static bool IsSpotifySource(string source) =>
        source.Equals("Spotify.exe", StringComparison.OrdinalIgnoreCase) ||
        source.Equals("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", StringComparison.OrdinalIgnoreCase);
}

public sealed class ModeRun(ModeProfile profile, long started)
{
    private readonly List<(string Label, ModeActionResult Result)> _actions = [];
    public ModeProfile Profile { get; } = profile;
    public long Started { get; } = started;
    public IReadOnlyList<(string Label, ModeActionResult Result)> Actions => _actions;
    public bool Preparing { get; set; } = true;
    public ulong? OwnedTimer { get; set; }
    public void Add(string label, ModeActionResult result) => _actions.Add((label, result));
}
