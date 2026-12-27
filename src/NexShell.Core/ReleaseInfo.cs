using System.Text.Json;
using System.Text.RegularExpressions;

namespace NexShell.Core;

public sealed record UpdatePackage(string Name, long Bytes, string Sha256, Uri Address)
{
    public const long MaxBytes = 256L * 1024 * 1024;
}

public sealed record ReleaseInfo(string Tag, Version Version, bool Preview, int PreviewNumber, string Notes)
{
    public Uri Page => new("https://github.com/Phantom-35/NexShell/releases/tag/" + Uri.EscapeDataString(Tag));
    public DateTimeOffset? Published { get; init; }
    public UpdatePackage? Package { get; init; }
    public Uri? Signature { get; init; }

    public static ReleaseInfo? Select(ReadOnlyMemory<byte> json, Version installed, bool includePreviews)
    {
        if (json.Length is 0 or > 524288) throw new InvalidDataException("Release metadata size is outside the expected range.");
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 24 });
        var root = document.RootElement;
        var items = root.ValueKind switch
        {
            JsonValueKind.Array => root.EnumerateArray().Take(20).ToArray(),
            JsonValueKind.Object => new[] { root },
            _ => throw new InvalidDataException("Release metadata must be an object or array.")
        };
        return items.Select(Parse).OfType<ReleaseInfo>()
            .Where(item => (includePreviews || !item.Preview) &&
                // The installed version itself is never an update. The installation would refuse it.
                item.Version > installed)
            .OrderByDescending(item => item.Version)
            .ThenBy(item => item.Preview)
            .ThenByDescending(item => item.PreviewNumber)
            .FirstOrDefault();
    }

    private static ReleaseInfo? Parse(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False
            || !item.TryGetProperty("prerelease", out var preview) || preview.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
            || !item.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String
            || tag.GetString() is not { Length: > 0 and <= 48 } name)
            return null;
        var match = TagPattern.Match(name);
        if (!match.Success || !Version.TryParse(match.Groups[1].Value, out var version)
            || match.Groups[2].Success != preview.GetBoolean())
            return null;
        int.TryParse(match.Groups[3].Value, out int number);
        var notes = item.TryGetProperty("body", out var body) && body.ValueKind == JsonValueKind.String ? body.GetString() ?? "" : "";
        notes = new string(notes.Take(880).Where(c => !char.IsControl(c) || c is '\n' or '\t')
            .Where(c => c is not (>= '\u202a' and <= '\u202e' or >= '\u2066' and <= '\u2069')).ToArray());
        DateTimeOffset? published = item.TryGetProperty("published_at", out var date) && date.ValueKind == JsonValueKind.String
            && date.TryGetDateTimeOffset(out var value) ? value : null;
        return new(name, version, preview.GetBoolean(), number, notes)
        {
            Published = published,
            Package = ParsePackage(item, name, version),
            Signature = ParseSignature(item, name, version)
        };
    }

    private static Uri? ParseSignature(JsonElement release, string tag, Version version)
    {
        if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array ||
            assets.GetArrayLength() > 100) return null;
        string name = $"NexShell-Setup-{version.ToString(3)}-x64.exe.sig";
        var uri = new Uri($"https://github.com/Phantom-35/NexShell/releases/download/{Uri.EscapeDataString(tag)}/{name}");
        return assets.EnumerateArray().Count(asset =>
            AssetValue(asset, "name") == name && AssetValue(asset, "state") == "uploaded" &&
            AssetValue(asset, "browser_download_url") == uri.AbsoluteUri &&
            asset.TryGetProperty("size", out var length) && length.ValueKind == JsonValueKind.Number &&
            length.TryGetInt32(out int bytes) && bytes == UpdateAuthenticity.SignatureBytes) == 1 ? uri : null;
    }

    private static string? AssetValue(JsonElement element, string key) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out var property) &&
        property.ValueKind == JsonValueKind.String ? property.GetString() : null;

    private static UpdatePackage? ParsePackage(JsonElement release, string tag, Version version)
    {
        if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array ||
            assets.GetArrayLength() > 100) return null;

        string expected = $"NexShell-Setup-{version.ToString(3)}-x64.exe";
        var matches = assets.EnumerateArray().Where(asset => Value(asset, "name") == expected).ToArray();
        if (matches.Length != 1) return null;
        var selected = matches[0];
        string? digest = Value(selected, "digest");
        var address = new Uri($"https://github.com/Phantom-35/NexShell/releases/download/{Uri.EscapeDataString(tag)}/{expected}");
        if (Value(selected, "state") != "uploaded" || Value(selected, "browser_download_url") != address.AbsoluteUri ||
            digest is not { Length: 71 } || !digest.StartsWith("sha256:", StringComparison.Ordinal) ||
            !digest.Skip(7).All(Uri.IsHexDigit) || !selected.TryGetProperty("size", out var size) ||
            size.ValueKind != JsonValueKind.Number || !size.TryGetInt64(out long bytes) || bytes is < 1 or > UpdatePackage.MaxBytes)
            return null;
        return new(expected, bytes, digest[7..], address);

        static string? Value(JsonElement element, string key) =>
            element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out var property) &&
            property.ValueKind == JsonValueKind.String ? property.GetString() : null;
    }

    private static readonly Regex TagPattern = new(@"\Av?((?:0|[1-9][0-9]{0,5})\.(?:0|[1-9][0-9]{0,5})\.(?:0|[1-9][0-9]{0,5}))(?:-(beta|rc)(?:\.([1-9][0-9]{0,5}))?)?\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
}
