using System.Globalization;
using System.Text.RegularExpressions;

namespace NexShell.Core;

public enum DayRowKind { Event, Task }
public sealed record DayRow(DayRowKind Kind, string Title, DateTimeOffset? When, DateOnly? Day, bool Late, Guid? Task);

public enum GlanceKind { Event, Reminder, Tasks, Weather }
/// <summary>The one thing the resting Island shows. Texts stay with the surface, which knows the language.</summary>
public sealed record IslandGlance(GlanceKind Kind, string? Title, DateTimeOffset? When, int Number, int Code);

/// <summary>Chooses what matters now from appointments, tasks and weather.</summary>
public static class IslandDay
{
    public static readonly TimeSpan Ahead = TimeSpan.FromMinutes(60);

    public static DayRow[] Plan(IEnumerable<AgendaEvent> events, IEnumerable<QuickTask> tasks, DateTimeOffset now, int max)
    {
        now = now.ToLocalTime();
        var today = DateOnly.FromDateTime(now.DateTime);
        var rows = events.Where(item => item.End > now && DateOnly.FromDateTime(item.Start.LocalDateTime) <= today.AddDays(1))
            .Select(item => (Row: new DayRow(DayRowKind.Event, item.Title, item.AllDay ? null : item.Start,
                Later(DateOnly.FromDateTime(item.Start.LocalDateTime), today), false, null), Rank: item.AllDay ? 1 : 0))
            .Concat(tasks.Where(item => !item.Done).Select(item =>
            {
                var when = item.RemindAt?.ToLocalTime();
                var day = item.Due ?? (when is { } time ? DateOnly.FromDateTime(time.DateTime) : null);
                bool late = day < today || when is { } due && due < now && day == today;
                // A reminder on another day than the due date is not the time of the task.
                bool timed = when is { } at && DateOnly.FromDateTime(at.DateTime) == day;
                return (Row: new DayRow(DayRowKind.Task, item.Title, timed ? when : null, day, late, item.Id), Rank: 2 + (int)TaskPriority.High - (int)item.Priority);
            }));
        return rows.OrderBy(entry => entry.Row.Late ? 0 : entry.Row.Day is null ? 2 : 1)
            .ThenBy(entry => entry.Row.Day ?? DateOnly.MaxValue)
            .ThenBy(entry => entry.Row.When ?? DateTimeOffset.MaxValue)
            .ThenBy(entry => entry.Rank).Select(entry => entry.Row).Take(max).ToArray();
    }

    public static IslandGlance? Glance(IEnumerable<AgendaEvent> events, IEnumerable<QuickTask> tasks, WeatherReport? weather, DateTimeOffset now)
    {
        now = now.ToLocalTime();
        var open = tasks.Where(item => !item.Done).ToArray();
        var next = events.Where(item => !item.AllDay && item.Start > now.AddMinutes(-10) && item.Start <= now + Ahead && item.End > now)
            .Select(item => new IslandGlance(GlanceKind.Event, item.Title, item.Start, 0, 0))
            .Concat(open.Where(item => item.RemindAt > now && item.RemindAt <= now + Ahead)
                .Select(item => new IslandGlance(GlanceKind.Reminder, item.Title, item.RemindAt, 0, 0)))
            .OrderBy(item => item.When).FirstOrDefault();
        if (next is not null) return next;
        var today = DateOnly.FromDateTime(now.DateTime);
        int due = open.Count(item => item.Due <= today);
        if (due > 0) return new(GlanceKind.Tasks, null, null, due, 0);
        return weather is not null && now - weather.Fetched is { TotalHours: < 2, TotalMinutes: > -5 }
            ? new(GlanceKind.Weather, null, null, (int)Math.Round(weather.Celsius), weather.Code) : null;
    }

    /// <summary>The next appointment that begins within the lead time and has not been announced.</summary>
    public static AgendaEvent? Announce(IEnumerable<AgendaEvent> events, DateTimeOffset now, TimeSpan lead, ISet<(string, DateTimeOffset)> known) =>
        events.FirstOrDefault(item => !item.AllDay && item.Start > now && item.Start <= now + lead && known.Add((item.Title, item.Start)));

    private static DateOnly Later(DateOnly day, DateOnly today) => day < today ? today : day;
}

/// <summary>One typed line becomes a timer or a task: "10 min Pizza", "morgen 15 Uhr Zahnarzt", "Brot kaufen".</summary>
public sealed partial record QuickEntry(string Title, int? TimerSeconds, DateOnly? Due, DateTimeOffset? RemindAt)
{
    public const int Limit = 160;
    public const int LongestTimer = 10800;

    public static QuickEntry? Parse(string? text, DateTimeOffset now)
    {
        text = Spaces().Replace(text ?? "", " ").Trim();
        if (text.Length is 0 or > Limit) return null;
        now = now.ToLocalTime();

        if (Lead().Match(text) is { Success: true } lead && Seconds(lead) is int first) return Span(lead.Groups["rest"].Value.Trim(), first, now);
        if (Trail().Match(text) is { Success: true } trail && Seconds(trail) is int last) return Span(trail.Groups["rest"].Value.Trim(), last, now);

        string rest = text;
        DateOnly? day = null;
        TimeOnly? time = null;
        var today = DateOnly.FromDateTime(now.DateTime);
        // Dates and times count at the beginning or the end only. Inside the sentence they are part of the title.
        for (bool found = true; found;)
        {
            found = false;
            if (day is null && (Edge(DayStart(), DayEnd(), ref rest) is { } dayMatch) && Day(dayMatch, today, out var date, out var part))
            { day = date; time ??= part; found = true; }
            else if (time is null && Edge(TimeStart(), TimeEnd(), ref rest) is { } timeMatch && Clock(timeMatch) is { } clock)
            { time = clock; found = true; }
        }
        if (rest.Length == 0 || day is null && time is null) return new(text, null, null, null);
        if (time is { } at)
        {
            var target = day ?? today;
            var when = Local(target, at);
            if (day is null && when <= now) when = Local(target = today.AddDays(1), at);
            else if (when <= now && target == today && Weekly().IsMatch(text) && !Relative().IsMatch(text)) when = Local(target = today.AddDays(7), at);
            return new(rest, null, target, when > now ? when : null);
        }
        if (day == today && Weekly().IsMatch(text) && !Relative().IsMatch(text)) day = today.AddDays(7);
        return new(rest, null, day, null);
    }

    private static DateTimeOffset Local(DateOnly day, TimeOnly time)
    {
        var value = day.ToDateTime(time);
        return new(value, TimeZoneInfo.Local.GetUtcOffset(value));
    }

    // A named span beyond the longest timer still arrives, as a reminder.
    private static QuickEntry Span(string title, int seconds, DateTimeOffset now) => seconds <= LongestTimer ? new(title, seconds, null, null)
        : new(title.Length > 0 ? title : "Timer", null, DateOnly.FromDateTime(now.AddSeconds(seconds).ToLocalTime().DateTime), now.AddSeconds(seconds).ToLocalTime());

    public QuickEntry AsReminder(DateTimeOffset now, string fallback) => TimerSeconds is not int seconds ? this
        : new(Title.Length > 0 ? Title : fallback, null, DateOnly.FromDateTime(now.AddSeconds(seconds).ToLocalTime().DateTime), now.AddSeconds(seconds));

    private static int? Seconds(Match match)
    {
        if (!double.TryParse(match.Groups["n"].Value.Replace(',', '.'), CultureInfo.InvariantCulture, out double amount)) return null;
        char unit = char.ToLowerInvariant(match.Groups["u"].Value[0]);
        double seconds = amount * (unit == 'm' ? 60 : unit == 'h' || match.Groups["u"].Value.StartsWith("st", StringComparison.OrdinalIgnoreCase) ? 3600 : 1);
        return seconds is >= 1 and <= 86400 ? (int)Math.Round(seconds) : null;
    }

    private static Match? Edge(Regex start, Regex end, ref string rest)
    {
        var match = start.Match(rest);
        if (match.Success) { rest = rest[match.Length..].Trim(' ', ',', ':', '-'); return match; }
        match = end.Match(rest);
        if (!match.Success) return null;
        rest = rest[..match.Index].Trim(' ', ',', ':', '-');
        return match;
    }

    private static readonly string[] Week = ["sonntag", "montag", "dienstag", "mittwoch", "donnerstag", "freitag", "samstag"];
    private static readonly string[] WeekEnglish = ["sunday", "monday", "tuesday", "wednesday", "thursday", "friday", "saturday"];

    private static bool Day(Match match, DateOnly today, out DateOnly day, out TimeOnly? part)
    {
        day = today;
        part = match.Groups["part"].Value.ToLowerInvariant() switch
        {
            "früh" or "morning" => new TimeOnly(8, 0), "vormittag" => new TimeOnly(10, 0), "mittag" => new TimeOnly(12, 0),
            "nachmittag" or "afternoon" => new TimeOnly(15, 0), "abend" or "evening" => new TimeOnly(19, 0), _ => null
        };
        string word = match.Groups["day"].Value.ToLowerInvariant();
        if (word.Length > 0)
        {
            int index = Array.IndexOf(Week, word) is >= 0 and var german ? german : Array.IndexOf(WeekEnglish, word);
            day = word switch
            {
                "heute" or "today" => today, "morgen" or "tomorrow" => today.AddDays(1), "übermorgen" => today.AddDays(2),
                _ => today.AddDays((index - (int)today.DayOfWeek + 7) % 7)
            };
            return true;
        }
        if (!int.TryParse(match.Groups["d"].Value, out int d) || !int.TryParse(match.Groups["m"].Value, out int m)) return false;
        bool named = int.TryParse(match.Groups["y"].Value, out int y);
        if (!named) y = today.Year; else if (y < 100) y += 2000;
        if (m is < 1 or > 12 || y is < 2000 or > 2100 || d < 1 || d > DateTime.DaysInMonth(y, m)) return false;
        day = new DateOnly(y, m, d);
        if (!named && day < today && d <= DateTime.DaysInMonth(y + 1, m)) day = new DateOnly(y + 1, m, d);
        return true;
    }

    private static TimeOnly? Clock(Match match)
    {
        if (!int.TryParse(match.Groups["h"].Value, out int hour)) return null;
        int minute = match.Groups["min"].Success ? int.Parse(match.Groups["min"].Value, CultureInfo.InvariantCulture) : 0;
        string half = match.Groups["half"].Value.ToLowerInvariant();
        if (half.Length > 0)
        {
            if (hour is < 1 or > 12) return null;
            hour = hour % 12 + (half == "pm" ? 12 : 0);
        }
        return hour is >= 0 and <= 23 && minute is >= 0 and <= 59 ? new TimeOnly(hour, minute) : null;
    }

    private const RegexOptions Way = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const string Amount = @"(?<n>\d{1,4}(?:[.,]\d)?)\s*(?<u>sekunden|sekunde|sek|sec|seconds|minuten|minute|minutes|min|stunden|stunde|std|hours|hour|h)\.?";
    private const string DayWord = @"(?:(?:am|diesen|nächsten|kommenden|on)\s+)?(?:(?<day>heute|morgen|übermorgen|today|tomorrow|montag|dienstag|mittwoch|donnerstag|freitag|samstag|sonntag|monday|tuesday|wednesday|thursday|friday|saturday|sunday)(?:\s+(?<part>früh|vormittag|mittag|nachmittag|abend|morning|afternoon|evening))?|(?<d>\d{1,2})\.\s?(?<m>\d{1,2})\.(?<y>\d{4}|\d{2})?)";
    private const string TimeWord = @"(?:(?:um|gegen)\s+)?(?:(?<h>\d{1,2})(?::(?<min>\d{2}))?\s*uhr(?:\s*(?<min>\d{2}))?|(?<h>\d{1,2}):(?<min>\d{2})(?:\s*(?<half>am|pm))?|(?<h>\d{1,2})\s*(?<half>am|pm))|(?:um|at)\s+(?<h>\d{1,2})(?::(?<min>\d{2}))?\s*(?<half>am|pm)?";

    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
    [GeneratedRegex(@"^(?:timer\s+)?(?:in\s+|für\s+|for\s+)?" + Amount + @"(?=\s|$)(?<rest>.*)$", Way)] private static partial Regex Lead();
    [GeneratedRegex(@"^(?<rest>.+?)\s+(?:in|timer)\s+" + Amount + "$", Way)] private static partial Regex Trail();
    [GeneratedRegex("^" + DayWord + @"(?=[\s,:]|$)", Way)] private static partial Regex DayStart();
    [GeneratedRegex(@"(?<=\s)" + DayWord + "$", Way)] private static partial Regex DayEnd();
    [GeneratedRegex("^(?:" + TimeWord + @")(?=[\s,:]|$)", Way)] private static partial Regex TimeStart();
    [GeneratedRegex(@"(?<=\s)(?:" + TimeWord + ")$", Way)] private static partial Regex TimeEnd();
    [GeneratedRegex(@"\b(?:montag|dienstag|mittwoch|donnerstag|freitag|samstag|sonntag|monday|tuesday|wednesday|thursday|friday|saturday|sunday)\b", Way)] private static partial Regex Weekly();
    [GeneratedRegex(@"\b(?:heute|morgen|übermorgen|today|tomorrow)\b", Way)] private static partial Regex Relative();
}
