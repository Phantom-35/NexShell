namespace NexShell.Core;

public enum Playback { Unknown, Stopped, Paused, Playing }
[Flags]
public enum MediaControls { None = 0, Play = 1, Pause = 2, Previous = 4, Next = 8, Seek = 16 }
public enum MediaAction { Toggle, Previous, Next, Seek, Play, Pause }

public sealed record MediaTimeline(TimeSpan Start, TimeSpan End, TimeSpan Position, TimeSpan SeekMin,
    TimeSpan SeekMax, DateTimeOffset Updated, double Rate)
{
    public TimeSpan? Duration => End > Start ? End - Start : null;

    public TimeSpan Elapsed(DateTimeOffset now, bool playing)
    {
        double seconds = Position.TotalSeconds - Start.TotalSeconds;
        if (playing && double.IsFinite(Rate) && Updated != default && now > Updated)
            seconds += (now - Updated).TotalSeconds * Rate;
        return TimeSpan.FromSeconds(Math.Clamp(seconds, 0, Duration?.TotalSeconds ?? TimeSpan.MaxValue.TotalSeconds / 2));
    }

    public TimeSpan? SeekTarget(double elapsedSeconds)
    {
        if (!double.IsFinite(elapsedSeconds) || End <= Start || SeekMax <= SeekMin || SeekMax <= Start || SeekMin >= End)
            return null;
        double lower = Math.Max(0, (SeekMin - Start).TotalSeconds);
        double upper = Math.Min((End - Start).TotalSeconds, (SeekMax - Start).TotalSeconds);
        return Start + TimeSpan.FromSeconds(Math.Clamp(elapsedSeconds, lower, upper));
    }
}

public sealed record MediaItem(long Id, string SourceId, string? Title, string? Artist, string? Album,
    byte[]? Cover, Playback Status, MediaControls Controls, MediaTimeline? Timeline)
{
    public bool CanToggle => Controls.HasFlag(Status == Playback.Playing ? MediaControls.Pause : MediaControls.Play);
    public bool CanSeek => Controls.HasFlag(MediaControls.Seek) && Timeline?.SeekTarget(0) is not null;
}

public sealed record MediaSnapshot(MediaItem[] Items, long? Current);
public sealed record OutputVolume(string Endpoint, int Percent, bool Muted);
public sealed record BatteryStatus(int? Percent, bool? PluggedIn, bool Charging, TimeSpan? Remaining)
{
    public bool Low => PluggedIn == false && Percent is >= 0 and <= 20;
    public bool Critical => PluggedIn == false && Percent is >= 0 and <= 10;
}

public enum NotchNoticeKind { Clipboard = -1, Performance, Microphone, Bluetooth, Power, Shelf, Focus, Reminder, Phone, Volume, LowBattery, CriticalBattery }
public enum IslandActivity { Home, Media, Focus, Gaming }
public sealed record NotchNotice(NotchNoticeKind Kind, string Label, string Detail, long Occurred, long Expires);
public sealed record NotchPresentation(bool Expanded, bool Hidden, MediaItem? Media, NotchNotice? Notice, bool FileDrag = false, int ShelfCount = 0);

public sealed class NotchState
{
    private readonly Dictionary<NotchNoticeKind, NotchNotice> _notices = [];
    private MediaSnapshot _media = new([], null);
    private long? _chosen;
    private bool _quietFocus;

    public bool Expanded { get; set; }
    public bool Hidden { get; set; }
    public bool FileDrag { get; set; }
    public bool QuietFocus
    {
        get => _quietFocus;
        set
        {
            if (_quietFocus == value) return;
            _quietFocus = value;
            if (value)
                foreach (var kind in _notices.Keys.Where(RoutineInFocus).ToArray()) _notices.Remove(kind);
        }
    }
    public int ShelfCount { get; set; }
    public IReadOnlyList<MediaItem> Sessions => _media.Items;
    public long? NextExpiry => _notices.Count == 0 ? null : _notices.Values.Min(notice => notice.Expires);
    public MediaItem? Selected => _media.Items.FirstOrDefault(item => item.Id == _chosen)
        ?? _media.Items.FirstOrDefault(item => item.Id == _media.Current)
        ?? _media.Items.FirstOrDefault(item => item.Status == Playback.Playing)
        ?? _media.Items.FirstOrDefault();

    public void SetMedia(MediaSnapshot media)
    {
        _media = media;
        if (_chosen is long chosen && !media.Items.Any(item => item.Id == chosen))
            _chosen = null;
    }

    public void Select(long? id)
    {
        if (id is null || _media.Items.Any(item => item.Id == id))
            _chosen = id;
    }

    public void Notify(NotchNoticeKind kind, string label, string detail, long now, int durationMs)
    {
        if (Hidden || QuietFocus && RoutineInFocus(kind))
            return;
        if (_notices.TryGetValue(kind, out var previous) && previous.Occurred > now)
            return;
        if (kind == NotchNoticeKind.CriticalBattery)
            _notices.Remove(NotchNoticeKind.LowBattery);
        if (kind == NotchNoticeKind.LowBattery && _notices.TryGetValue(NotchNoticeKind.CriticalBattery, out var critical)
            && critical.Expires > now)
            return;
        _notices[kind] = new(kind, label, detail, now, now + durationMs);
    }

    public void Clear(NotchNoticeKind kind) => _notices.Remove(kind);
    public void ClearNotices() => _notices.Clear();

    public static IslandActivity Activity(ModeKind? profile, bool game, Playback? playback, bool requestedMedia) =>
        requestedMedia && playback is not null ? IslandActivity.Media : profile == ModeKind.Focus ? IslandActivity.Focus :
        game || profile == ModeKind.Gaming ? IslandActivity.Gaming : playback is Playback.Playing or Playback.Paused ? IslandActivity.Media : IslandActivity.Home;

    public NotchPresentation Present(long now, bool showMediaAutomatically)
    {
        foreach (var notice in _notices.Values.Where(notice => notice.Expires <= now).ToArray())
            _notices.Remove(notice.Kind);

        var noticeToShow = Hidden || FileDrag ? null : _notices.Values
            .Where(notice => !Expanded || notice.Kind is NotchNoticeKind.CriticalBattery or NotchNoticeKind.Reminder or NotchNoticeKind.Focus or NotchNoticeKind.Shelf or NotchNoticeKind.Phone)
            .OrderByDescending(notice => notice.Kind).ThenByDescending(notice => notice.Occurred).FirstOrDefault();

        var media = Hidden ? null : Selected;
        if (media is not null && !Expanded
            && (QuietFocus || !showMediaAutomatically || media.Status is Playback.Unknown or Playback.Stopped))
            media = null;
        return new((Expanded || FileDrag) && !Hidden, Hidden, media, noticeToShow, FileDrag && !Hidden, Hidden ? 0 : ShelfCount);
    }

    private static bool RoutineInFocus(NotchNoticeKind kind) => kind is NotchNoticeKind.Clipboard or NotchNoticeKind.Bluetooth
        or NotchNoticeKind.Power or NotchNoticeKind.Performance;
}
