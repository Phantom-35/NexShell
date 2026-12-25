
using System.Globalization;
using System.Text.Json.Serialization;

namespace NexShell.Core;

public enum ProductivityModule { Shelf, Clipboard, Notes, Tasks }

public sealed record ProductivitySettings
{
    public bool Shelf { get; init; } = true;
    public bool ShelfDrop { get; init; } = true;
    public bool KeepShelf { get; init; } = true;
    public bool ShelfPreviews { get; init; } = true;
    public int ShelfLimit { get; init; } = 24;
    public bool Clipboard { get; init; } = true;
    public bool ClipboardPaused { get; init; }
    public bool ClipboardActivity { get; init; }
    public bool KeepClipboard { get; init; }
    public bool ClipboardText { get; init; } = true;
    public bool ClipboardImages { get; init; } = true;
    public int ClipboardLimit { get; init; } = 30;
    public int ClipboardHours { get; init; } = 24;
    public int ClipboardImageMiB { get; init; } = 2;
    public bool Notes { get; init; } = true;
    public bool Tasks { get; init; } = true;
    public bool Reminders { get; init; } = true;
    public int ReminderSeconds { get; init; } = 8;
    public int DefaultReminderMinutes { get; init; } = 0;

    public bool Enabled(ProductivityModule module) => module switch
    {
        ProductivityModule.Shelf => Shelf, ProductivityModule.Clipboard => Clipboard,
        ProductivityModule.Notes => Notes, ProductivityModule.Tasks => Tasks, _ => false
    };

    public ProductivitySettings Normalize() => this with
    {
        ShelfLimit = Math.Clamp(ShelfLimit, 4, ShelfModel.Maximum),
        ClipboardLimit = Math.Clamp(ClipboardLimit, 5, ClipboardHistory.Maximum),
        ClipboardHours = Math.Clamp(ClipboardHours, 1, 168),
        ClipboardImageMiB = Math.Clamp(ClipboardImageMiB, 1, 4),
        ReminderSeconds = Math.Clamp(ReminderSeconds, 4, 20),
        DefaultReminderMinutes = Math.Clamp(DefaultReminderMinutes, 0, 1440)
    };
}

public static class ShelfModel
{
    public const int Maximum = 64;

    // FileDrop contains absolute Windows paths. Device paths, remote paths and alternate streams are excluded.
    public static bool Valid(string? path)
    {
        if (path is not { Length: >= 4 and <= 1024 } || !char.IsAsciiLetter(path[0]) || path[1] != ':' || path[2] != '\\'
            || path.AsSpan(3).IndexOfAny(":<>|\"?*/".AsSpan()) >= 0 || path.Any(char.IsControl))
            return false;
        return path[3..].TrimEnd('\\').Split('\\').All(part => part.Length > 0
            && part[^1] is not ('.' or ' ') && !Reserved(part.Split('.')[0]));
    }

    private static bool Reserved(string name)
    {
        var upper = name.ToUpperInvariant();
        return upper is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$"
            || upper.Length == 4 && (upper.StartsWith("COM", StringComparison.Ordinal) || upper.StartsWith("LPT", StringComparison.Ordinal))
            && "123456789¹²³".Contains(upper[3]);
    }

    public static string[] Add(IEnumerable<string> existing, IEnumerable<string> dropped, int maximum) =>
        existing.Concat(dropped.Where(Valid).Select(path => path.TrimEnd('\\')))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(Math.Clamp(maximum, 0, Maximum)).ToArray();
}

public sealed record ClipboardItem(Guid Id, DateTimeOffset CopiedAt, bool Favorite, string? Text, byte[]? Pixels)
{
    [JsonIgnore]
    public int Size => Pixels?.Length ?? (Text?.Length ?? 0) * sizeof(char);
    [JsonIgnore]
    public bool Valid => Id != Guid.Empty && CopiedAt.Year is >= 2000 and <= 9998
        && (Text is { Length: > 0 and <= ClipboardHistory.MaxText } && Pixels is null && !Text.Contains('\0')
        || Text is null && ClipboardHistory.ValidDib(Pixels, 4 * 1024 * 1024));
}

public static class ClipboardHistory
{
    public const int Maximum = 60;
    public const int MaxText = 32_768;
    public const int TotalBytes = 12 * 1024 * 1024;

    // Canonical CF_DIB with a 40-byte BITMAPINFOHEADER and uncompressed 24- or 32-bit pixels.
    public static bool ValidDib(byte[]? bytes, int limit)
    {
        if (bytes is not { Length: >= 40 } || bytes.Length > limit)
            return false;
        var data = bytes.AsSpan();
        int width = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(data[4..]);
        int height = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(data[8..]);
        int bits = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(data[14..]);
        return DibLength(data[..40], limit) == bytes.Length && width > 0 && height != 0 && bits is 24 or 32;
    }

    public static int DibLength(ReadOnlySpan<byte> header, int limit)
    {
        if (header.Length < 40 || Int32(header) != 40 || Int32(header[16..]) != 0 || Int32(header[32..]) != 0
            || System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(header[12..]) != 1)
            return 0;
        int width = Int32(header[4..]), height = Int32(header[8..]);
        int bpp = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(header[14..]);
        if (width is < 1 or > 2048 || height is < -2048 or 0 or > 2048 || bpp is not (24 or 32))
            return 0;
        int length = 40 + ((width * bpp + 31) / 32 * 4) * Math.Abs(height);
        return length <= limit ? length : 0;
    }

    private static int Int32(ReadOnlySpan<byte> bytes) => System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes);

    public static ClipboardItem[] Prune(IEnumerable<ClipboardItem> history, ProductivitySettings options, DateTimeOffset now)
    {
        int bytes = 0;
        var kept = new List<ClipboardItem>();
        foreach (var item in history.Where(item => item.CopiedAt >= now.AddHours(-options.ClipboardHours)
                && item.Size <= (item.Pixels is null ? MaxText * 2 : options.ClipboardImageMiB * 1024 * 1024))
            .OrderByDescending(item => item.Favorite).ThenByDescending(item => item.CopiedAt))
        {
            if (kept.Count >= options.ClipboardLimit || bytes + item.Size > TotalBytes)
                continue;
            kept.Add(item);
            bytes += item.Size;
        }
        return kept.OrderByDescending(item => item.CopiedAt).ToArray();
    }

    public static ClipboardItem[] Add(ClipboardItem[] history, ClipboardItem value, ProductivitySettings options, DateTimeOffset now)
    {
        if (!value.Valid || value.Text is not null && !options.ClipboardText || value.Pixels is not null && !options.ClipboardImages)
            return history;
        var same = history.FirstOrDefault(item => item.Text == value.Text && (value.Pixels is null
            ? item.Pixels is null : item.Pixels is not null && item.Pixels.AsSpan().SequenceEqual(value.Pixels)));
        return Prune([.. history.Where(item => item != same), same is null ? value : value with { Id = same.Id, Favorite = same.Favorite }], options, now);
    }

    public static ClipboardItem[] Merge(ClipboardItem[] live, ClipboardItem[] saved, ProductivitySettings options, DateTimeOffset now)
    {
        var merged = Prune(saved, options, now);
        foreach (var item in live.OrderBy(item => item.CopiedAt))
        {
            var same = merged.FirstOrDefault(prior => prior.Text == item.Text && (item.Pixels is null
                ? prior.Pixels is null : prior.Pixels is not null && prior.Pixels.AsSpan().SequenceEqual(item.Pixels)));
            if (same is null)
                merged = [.. merged, item];
            else if (item.CopiedAt >= same.CopiedAt)
                merged = [.. merged.Where(prior => prior != same), item with { Favorite = same.Favorite || item.Favorite }];
        }
        return Prune(merged, options, now);
    }

    public static bool Match(string? text, string query) => query.Length == 0 || text is not null &&
        CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}

public sealed record QuickNote(Guid Id, string Title, string Text, DateTimeOffset Created, DateTimeOffset Updated, bool Favorite)
{
    public const int Limit = 100;
    public const int TextLimit = 12_000;
    [JsonIgnore]
    public bool Valid => Id != Guid.Empty && Title is { Length: <= 120 } && Text is { Length: <= TextLimit };
    public static QuickNote New(DateTimeOffset now) => new(Guid.NewGuid(), "", "", now, now, false);
}

public enum TaskPriority { Normal, High }

public sealed record QuickTask(Guid Id, string Title, string Details, DateTimeOffset Created, bool Done,
    TaskPriority Priority, DateOnly? Due, DateTimeOffset? RemindAt, DateTimeOffset? NotifiedFor, bool Dismissed)
{
    public const int Limit = 150;
    [JsonIgnore]
    public bool Valid => Id != Guid.Empty && Title is { Length: > 0 and <= 160 } && !string.IsNullOrWhiteSpace(Title)
        && Details is { Length: <= 2000 } && Enum.IsDefined(Priority);

    public QuickTask Reschedule(DateTimeOffset? when) => this with
    {
        RemindAt = when, NotifiedFor = when == RemindAt ? NotifiedFor : null,
        Dismissed = when == RemindAt && Dismissed
    };

    public static QuickTask[] Pending(IEnumerable<QuickTask> tasks, DateTimeOffset now) => tasks
        .Where(task => !task.Done && !task.Dismissed && task.RemindAt <= now && task.RemindAt != task.NotifiedFor)
        .OrderBy(task => task.RemindAt).ToArray();

    public static DateTimeOffset? Next(IEnumerable<QuickTask> tasks) => tasks
        .Where(task => !task.Done && !task.Dismissed && task.RemindAt != task.NotifiedFor)
        .Select(task => task.RemindAt).Min();

    public static DateTimeOffset? ToInstant(DateTime local, TimeZoneInfo zone)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local))
            return null;
        var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset);
    }
}
