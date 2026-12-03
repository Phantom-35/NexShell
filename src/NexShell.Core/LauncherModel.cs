using System.Globalization;
using System.Text;

namespace NexShell.Core;

public sealed record LauncherUse(string Key, DateTimeOffset When, string? Previous = null, bool Excluded = false);
public sealed record LauncherSuggestion(InstalledApp App, LauncherReason Reason);
public enum LauncherReason { Pinned, Habit, Time, Sequence }

public static class LauncherModel
{
    private static readonly StringComparer Keys = StringComparer.OrdinalIgnoreCase;
    public const int Limit = 768;

    public static LauncherUse[] Normalize(LauncherUse[] source, DateTimeOffset now)
    {
        var excluded = source.Where(item => item is { Excluded: true } && DockModel.IsPin(item.Key))
            .Select(item => new LauncherUse(item.Key, default, Excluded: true))
            .DistinctBy(item => item.Key, Keys).Take(256).ToArray();
        var blocked = excluded.Select(item => item.Key).ToHashSet(Keys);
        return [.. excluded, .. source.Where(item => item is { Excluded: false } && DockModel.IsPin(item.Key)
                && !blocked.Contains(item.Key) && item.When >= now.AddDays(-30) && item.When <= now)
            .OrderByDescending(item => item.When).Take(Limit)
            .Select(item => DockModel.IsPin(item.Previous) && !blocked.Contains(item.Previous!) ? item : item with { Previous = null })];
    }

    public static LauncherSuggestion[] Recommend(IEnumerable<InstalledApp> catalog, IEnumerable<string> pins,
        LauncherUse[] history, DateTimeOffset now, TimeZoneInfo zone, string? context, bool learning)
    {
        var apps = catalog.DistinctBy(app => app.Key, Keys).ToDictionary(app => app.Key, Keys);
        var available = Normalize(history, now);
        var excluded = available.Where(item => item.Excluded).Select(item => item.Key).ToHashSet(Keys);
        var pinList = pins.Distinct(Keys).Where(key => apps.ContainsKey(key) && !excluded.Contains(key)).ToArray();
        if (!learning) return pinList.Take(4).Select(key => new LauncherSuggestion(apps[key], LauncherReason.Pinned)).ToArray();

        var local = TimeZoneInfo.ConvertTime(now, zone);
        var ranked = available.Where(item => !item.Excluded && apps.ContainsKey(item.Key) && !Keys.Equals(item.Key, context))
            .GroupBy(item => item.Key, Keys)
            .Select(group =>
            {
                double habit = 0, time = 0, sequence = 0;
                foreach (var item in group)
                {
                    double weight = Math.Pow(.5, (now - item.When).TotalDays / 7);
                    var observed = TimeZoneInfo.ConvertTime(item.When, zone);
                    int distance = Math.Abs(local.Hour - observed.Hour);
                    habit += weight;
                    if (Math.Min(distance, 24 - distance) <= 2)
                        time += weight * (local.DayOfWeek == observed.DayOfWeek ? 1.4 : 1);
                    if (context is not null && Keys.Equals(context, item.Previous))
                        sequence += weight;
                }
                habit = Math.Log(1 + habit);
                time = 1.6 * Math.Log(1 + time);
                sequence = 2.8 * Math.Log(1 + sequence);
                return (group.Key, Score: habit + time + sequence + (pinList.Contains(group.Key, Keys) ? .35 : 0),
                    Reason: sequence > Math.Max(habit, time) ? LauncherReason.Sequence : time > habit ? LauncherReason.Time : LauncherReason.Habit);
            })
            .OrderByDescending(item => item.Score).ThenBy(item => item.Key, Keys)
            .Select(item => new LauncherSuggestion(apps[item.Key], item.Reason));
        return ranked.Concat(pinList.Select(key => new LauncherSuggestion(apps[key], LauncherReason.Pinned)))
            .DistinctBy(item => item.App.Key, Keys).Take(4).ToArray();
    }

    public static string AlphabetGroup(string name, CultureInfo culture)
    {
        string first = StringInfo.GetNextTextElement(name.TrimStart());
        return first.Length > 0 && Rune.TryGetRuneAt(first, 0, out var initial) && Rune.IsLetter(initial)
            ? culture.TextInfo.ToUpper(first) : "#";
    }

    public static int SearchScore(string name, string query, string? executable = null)
    {
        var words = Words(name);
        var terms = Words(query);
        if (terms.Length == 0) return 0;
        string label = string.Join(' ', words), search = string.Join(' ', terms);
        if (label == search) return 120;
        if (label.StartsWith(search, StringComparison.Ordinal)) return 96;
        string alias = executable is null ? "" : string.Concat(Words(DockModel.Label(executable)));
        if (terms.Length == 1 && (Abbreviation(words) == search || string.Concat(words) == search || alias == search)) return 90;
        if (terms.All(term => words.Any(word => word.StartsWith(term, StringComparison.Ordinal)))) return 80;
        if (terms.All(term => words.Any(word => word.Contains(term, StringComparison.Ordinal)))) return 60;
        if (terms.All(term => words.Any(word => word.StartsWith(term, StringComparison.Ordinal) ||
                                               term.Length >= 4 && Near(word, term)))) return 35;
        return -1;
    }

    private static string Abbreviation(string[] words) => string.Concat(words.Select(word => word[0]));

    private static string[] Words(string value)
    {
        var text = new StringBuilder();
        foreach (Rune rune in value.EnumerateRunes())
        {
            foreach (Rune part in rune.ToString().Normalize(NormalizationForm.FormD).EnumerateRunes())
            {
                if (Rune.IsLetterOrDigit(part)) text.Append(Rune.ToLowerInvariant(part));
                else if (Rune.GetUnicodeCategory(part) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark))
                    text.Append(' ');
            }
        }
        return text.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    private static bool Near(string left, string right)
    {
        if (Math.Abs(left.Length - right.Length) > 1) return false;
        if (left.Length > right.Length) (left, right) = (right, left);
        int i = 0;
        while (i < left.Length && left[i] == right[i]) i++;
        if (i == left.Length) return true;
        if (left.Length < right.Length) return left.AsSpan(i).SequenceEqual(right.AsSpan(i + 1));
        return left.AsSpan(i + 1).SequenceEqual(right.AsSpan(i + 1)) ||
            i + 1 < left.Length && left[i] == right[i + 1] && left[i + 1] == right[i]
            && left.AsSpan(i + 2).SequenceEqual(right.AsSpan(i + 2));
    }
}
