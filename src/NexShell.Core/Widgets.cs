using System.Globalization;

namespace NexShell.Core;

public enum WidgetView { Overview, Weather, Calendar, WorldClock, Focus }
public enum ClockFormat { System, Twelve, TwentyFour }
public enum FocusPhase { Focus, ShortBreak, LongBreak, Timer }

public sealed record WeatherPlace(string Name, double Latitude, double Longitude)
{
    public bool Valid => !string.IsNullOrWhiteSpace(Name) && Name.Length <= 150 && !Name.Any(char.IsControl)
        && Latitude is >= -90 and <= 90 && Longitude is >= -180 and <= 180;
}

public sealed record WidgetOptions
{
    private static readonly WidgetView[] DefaultOrder = [WidgetView.Weather, WidgetView.Calendar, WidgetView.WorldClock, WidgetView.Focus];
    public bool Enabled { get; init; } = true;
    public bool Weather { get; init; } = true;
    public bool Calendar { get; init; } = true;
    public bool WorldClock { get; init; } = true;
    public bool Focus { get; init; } = true;
    public WeatherPlace? Location { get; init; }
    public string? CalendarPath { get; init; }
    /// <summary>The address itself is secret and lives encrypted beside the settings.</summary>
    public bool CalendarOnline { get; init; }
    public bool HasCalendar => CalendarOnline || CalendarPath is not null;
    public bool WeatherInvite { get; init; } = true;
    public bool CalendarInvite { get; init; } = true;
    public string[] Zones { get; init; } = ["Europe/Berlin", "America/New_York", "Asia/Tokyo"];
    public WidgetView[] Order { get; init; } = [.. DefaultOrder];
    public ClockFormat ClockFormat { get; init; }
    public int FocusMinutes { get; init; } = 25;
    public int ShortMinutes { get; init; } = 5;
    public int LongMinutes { get; init; } = 15;
    public bool AutoAdvance { get; init; }
    public bool QuietFocus { get; init; } = true;
    public bool HideDockDuringFocus { get; init; }

    public bool Shows(WidgetView view) => Enabled && view switch
    {
        WidgetView.Overview => Weather || Calendar || WorldClock || Focus,
        WidgetView.Weather => Weather, WidgetView.Calendar => Calendar,
        WidgetView.WorldClock => WorldClock, WidgetView.Focus => Focus, _ => false
    };

    public int Seconds(FocusPhase phase) => 60 * (phase switch
    {
        FocusPhase.ShortBreak => ShortMinutes, FocusPhase.LongBreak => LongMinutes, FocusPhase.Timer => 10, _ => FocusMinutes
    });

    public WidgetOptions Normalize() => this with
    {
        Location = Location?.Valid == true ? Location : null,
        CalendarPath = CalendarPath is { Length: > 4 and <= 1024 } path && !path.Any(char.IsControl)
            && path.EndsWith(".ics", StringComparison.OrdinalIgnoreCase) && Path.IsPathFullyQualified(path)
            && !path.StartsWith(@"\\", StringComparison.Ordinal) ? path : null,
        Zones = (Zones ?? []).Where(id => id is { Length: > 0 and <= 100 } && WidgetClock.FindZone(id) is not null)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToArray(),
        Order = (Order ?? []).Where(DefaultOrder.Contains).Concat(DefaultOrder).Distinct().ToArray(),
        FocusMinutes = Math.Clamp(FocusMinutes, 1, 180), ShortMinutes = Math.Clamp(ShortMinutes, 1, 60),
        LongMinutes = Math.Clamp(LongMinutes, 1, 120), ClockFormat = Enum.IsDefined(ClockFormat) ? ClockFormat : ClockFormat.System
    };
}

public readonly record struct ClockReading(DateTimeOffset Time, TimeSpan Difference, bool DifferentDay)
{
    public string Format(ClockFormat format, CultureInfo culture) => Time.ToString(format switch
    {
        ClockFormat.Twelve => "h:mm tt", ClockFormat.TwentyFour => "HH:mm", _ => "t"
    }, culture);
}

public static class WidgetClock
{
    public static TimeZoneInfo? FindZone(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException) { return null; }
    }

    public static ClockReading Read(DateTimeOffset now, TimeZoneInfo local, TimeZoneInfo zone)
    {
        var reference = TimeZoneInfo.ConvertTime(now, local);
        var target = TimeZoneInfo.ConvertTime(now, zone);
        return new(target, target.Offset - reference.Offset, target.Date != reference.Date);
    }
}

public sealed record FocusSnapshot(FocusPhase Phase, int TotalSeconds, int RemainingSeconds, DateTimeOffset? EndsAtUtc, int Cycles, string? Label = null);

public sealed class FocusSession
{
    private long? _deadline;
    public FocusPhase Phase { get; private set; }
    public int TotalSeconds { get; private set; }
    public int RemainingSeconds { get; private set; }
    public int Cycles { get; private set; }
    public string? Label { get; private set; }
    public bool Running => _deadline.HasValue;
    public bool Active => Running || RemainingSeconds > 0;

    public void Start(FocusPhase phase, int seconds, long now, string? label = null)
    {
        Phase = phase;
        Label = phase == FocusPhase.Timer && !string.IsNullOrWhiteSpace(label) ? label : null;
        TotalSeconds = RemainingSeconds = Math.Clamp(seconds, 1, 10800);
        _deadline = now + TotalSeconds * 1000L;
    }

    public void Pause(long now)
    {
        if (Running) RemainingSeconds = Remaining(now);
        _deadline = null;
    }

    public void Resume(long now)
    {
        if (!Running && RemainingSeconds > 0) _deadline = now + RemainingSeconds * 1000L;
    }

    public void Stop()
    {
        _deadline = null;
        TotalSeconds = RemainingSeconds = 0;
    }

    public int Remaining(long now) => _deadline is long deadline ? (int)Math.Clamp((deadline - now + 999) / 1000, 0, TotalSeconds) : RemainingSeconds;

    public FocusPhase? Advance(long now, WidgetOptions options)
    {
        if (_deadline is null || Remaining(now) != 0) return null;
        var completed = Phase;
        if (completed == FocusPhase.Focus) Cycles = Cycles == int.MaxValue ? 4 : Cycles + 1;
        Stop();
        if (options.AutoAdvance && completed != FocusPhase.Timer)
        {
            var next = completed == FocusPhase.Focus ? (Cycles % 4 == 0 ? FocusPhase.LongBreak : FocusPhase.ShortBreak) : FocusPhase.Focus;
            Start(next, options.Seconds(next), now);
        }
        return completed;
    }

    public FocusSnapshot Capture(long now, DateTimeOffset utc) =>
        new(Phase, TotalSeconds, Remaining(now), _deadline is long deadline ? utc.AddMilliseconds(deadline - now) : null, Cycles, Label);

    public void Restore(FocusSnapshot saved, long now, DateTimeOffset utc)
    {
        if (!Enum.IsDefined(saved.Phase) || saved.TotalSeconds is < 0 or > 10800 || saved.RemainingSeconds < 0
            || saved.RemainingSeconds > saved.TotalSeconds || saved.Cycles < 0
            || saved.EndsAtUtc.HasValue && saved.TotalSeconds == 0)
            return;
        Phase = saved.Phase;
        TotalSeconds = saved.TotalSeconds;
        RemainingSeconds = saved.RemainingSeconds;
        Cycles = saved.Cycles;
        Label = saved.Label is { Length: > 0 and <= QuickEntry.Limit } name && !name.Any(char.IsControl) ? name : null;
        _deadline = saved.EndsAtUtc is { } end
            ? now + (long)Math.Clamp((end - utc).TotalMilliseconds, 0, RemainingSeconds * 1000L) : null;
    }
}
