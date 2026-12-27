using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Evaluation;

namespace NexShell.Core;

public sealed record AgendaEvent(string Title, DateTimeOffset Start, DateTimeOffset End, bool AllDay, string? Location);
public sealed record Agenda(AgendaEvent[] Events, bool Limited);

public static class WidgetCalendar
{
    public const int Limit = 4 * 1024 * 1024;

    public static Agenda Parse(string text, DateTimeOffset now, CancellationToken token = default)
    {
        if (text.Length > Limit || !text.TrimStart().StartsWith("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid local calendar.");
        token.ThrowIfCancellationRequested();
        var calendar = Calendar.Load(text) ?? throw new InvalidDataException("Invalid local calendar.");
        var local = now.ToLocalTime();
        var today = local.Date;
        var until = today.AddDays(14);
        // Years of past single events are normal in a real calendar and cannot occur in this window.
        foreach (var old in calendar.Events.Where(item => item.RecurrenceRule is null && item.RecurrenceDates.GetAllDates().Any() == false
            && item.RecurrenceIdentifier is null && item.Start is { } begin && (begin.Value.Date > until.AddDays(2) ||
                (item.EffectiveEndOrStart() ?? begin.Value).Date < today.AddDays(-8))).ToArray())
            calendar.Events.Remove(old);
        if (calendar.Events.Count > 2000) throw new InvalidDataException("Calendar contains too many events.");

        if (calendar.Events.Any(item => item.RecurrenceRule is { } rule
            && (rule.Frequency == FrequencyType.Secondly || rule.Count > 5000)))
            throw new InvalidDataException("Recurrence interval or count outside limits.");
        // The library walks through every repetition since the first one, and cannot be stopped between two results.
        // Someone else's calendar could otherwise keep a processor busy for hours.
        if (calendar.Events.Sum(item => Steps(item, until)) > MostSteps)
            throw new InvalidDataException("Calendar repeats too often.");

        var lower = new CalDateTime(today.AddDays(-7));
        var upper = new CalDateTime(until.AddDays(1));
        var options = new EvaluationOptions { MaxUnmatchedIncrementsLimit = 200 };
        var rows = new List<AgendaEvent>();
        var seen = new HashSet<(string?, DateTimeOffset, string, DateTimeOffset)>();
        bool limited = false;
        int examined = 0;

        // Calendar-level enumeration applies RECURRENCE-ID modifications together with EXDATEs.
        foreach (var item in calendar.GetOccurrences(lower, options).TakeWhileBefore(upper))
        {
            token.ThrowIfCancellationRequested();
            if (++examined > 2000)
            {
                limited = true;
                break;
            }
            if (item.Source is not CalendarEvent source || string.Equals(source.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase))
                continue;
            var periodStart = item.Period.StartTime;
            var start = Instant(periodStart);
            var end = item.Period.EffectiveEndTime is { } finish ? Instant(finish) : start;
            if (end < start || start.LocalDateTime >= until || (end == start ? end.LocalDateTime < today : end.LocalDateTime <= today))
                continue;
            string title = Label(source.Summary, 180) ?? "";
            if (seen.Add((source.Uid, start, title, end)))
                rows.Add(new(title, start, end, !periodStart.HasTime, Label(source.Location, 180)));
            if (rows.Count >= 250)
            {
                limited = true;
                break;
            }
        }
        return new(rows.OrderBy(e => e.Start).ToArray(), limited);
    }

    private const double MostSteps = 20_000_000;

    private static double Steps(CalendarEvent item, DateTime until)
    {
        if (item.RecurrenceRule is not { } rule || item.Start is not { } start) return 0;
        double days = Math.Max(0, (until - start.Value).TotalDays);
        bool eachDay = rule.ByDay.Count + rule.ByMonthDay.Count + rule.ByYearDay.Count + rule.ByWeekNo.Count > 0;
        double steps = rule.Frequency switch
        {
            FrequencyType.Secondly => days * 86400,
            FrequencyType.Minutely => days * 1440,
            FrequencyType.Hourly => days * 24,
            FrequencyType.Monthly when !eachDay => days / 30,
            FrequencyType.Yearly when !eachDay => days / 365,
            _ => days
        } / Math.Max(1, rule.Interval);
        // Several times a day multiply what each step has to produce.
        steps *= Math.Max(1, rule.ByHour.Count) * (double)Math.Max(1, rule.ByMinute.Count) * Math.Max(1, rule.BySecond.Count);
        return rule.Count is > 0 and var count ? Math.Min(steps, count) : steps;
    }

    private static DateTime? EffectiveEndOrStart(this CalendarEvent item) => item.End?.Value
        ?? (item.Duration is null ? null : DateTime.MaxValue);

    private static DateTimeOffset Instant(CalDateTime date) => date.IsFloating
        ? new DateTimeOffset(date.Value, TimeZoneInfo.Local.GetUtcOffset(date.Value)) : new DateTimeOffset(date.AsUtc);

    private static string? Label(string? value, int max) => string.IsNullOrWhiteSpace(value)
        ? null : new string(value.Where(c => !char.IsControl(c)).Take(max).ToArray());
}
