using System.Text.Json;
using System.Text.Json.Serialization;

namespace NexShell.Core;

public sealed record AppearanceProfile
{
    public string Name { get; init; } = "";
    public AppearanceMode Theme { get; init; }
    public AccentTone Accent { get; init; }
    public Customization Visuals { get; init; } = new();
    public int NotchScale { get; init; } = 100;
    public int DockScale { get; init; } = 100;
    public bool ReduceMotion { get; init; }
    public bool NotchOpenOnHover { get; init; }
    public bool NotchAutoCollapse { get; init; } = true;
    public bool NotchHideFullscreen { get; init; } = true;
    public int NotchNoticeSeconds { get; init; } = 3;
    public bool DockAutoHide { get; init; }
    public bool DockHideInFullscreen { get; init; } = true;

    public static AppearanceProfile Capture(string name, AppSettings settings) => new()
    {
        Name = name.Trim(), Theme = settings.Theme, Accent = settings.Accent, Visuals = settings.Customization with { Language = UiLanguage.System },
        NotchScale = settings.NotchScale, DockScale = settings.DockScale, ReduceMotion = settings.ReduceMotion,
        NotchOpenOnHover = settings.NotchOpenOnHover, NotchAutoCollapse = settings.NotchAutoCollapse,
        NotchHideFullscreen = settings.NotchHideFullscreen, NotchNoticeSeconds = settings.NotchNoticeSeconds,
        DockAutoHide = settings.DockAutoHide, DockHideInFullscreen = settings.DockHideInFullscreen
    };

    public bool IsValid() => Name is { Length: >= 1 and <= 48 } && Name == Name.Trim()
        && !Name.Any(char.IsControl) && Enum.IsDefined(Theme) && Enum.IsDefined(Accent)
        && NotchScale is >= AppSettings.MinScale and <= AppSettings.MaxScale
        && DockScale is >= AppSettings.MinScale and <= AppSettings.MaxScale
        && NotchNoticeSeconds is >= 1 and <= 8 && Visuals is not null
        && Visuals.Language == UiLanguage.System && Visuals == Visuals.Normalize();

    public AppSettings Apply(AppSettings settings)
    {
        if (!IsValid())
            throw new InvalidDataException("Invalid NexShell profile.");
        return settings with
        {
            Theme = Theme, Accent = Accent, Customization = Visuals with { Language = settings.Customization.Language },
            NotchScale = NotchScale, DockScale = DockScale, ReduceMotion = ReduceMotion,
            NotchOpenOnHover = NotchOpenOnHover, NotchAutoCollapse = NotchAutoCollapse,
            NotchHideFullscreen = NotchHideFullscreen, NotchNoticeSeconds = NotchNoticeSeconds,
            DockAutoHide = DockAutoHide, DockHideInFullscreen = DockHideInFullscreen
        };
    }
}

public static class ProfileFiles
{
    private sealed record Document(int Version, AppearanceProfile? Profile);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false, MaxDepth = 12,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    public static AppearanceProfile Import(Stream source)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[4096];
        int length;
        while ((length = source.Read(chunk, 0, chunk.Length)) > 0)
        {
            if (buffer.Length + length > 16 * 1024)
                throw new InvalidDataException("NexShell profiles are limited to 16 KiB.");
            buffer.Write(chunk, 0, length);
        }

        buffer.Position = 0;
        var parsed = JsonSerializer.Deserialize<Document>(buffer, Options);
        if (parsed is not { Version: 1, Profile: { } profile } || !profile.IsValid())
            throw new InvalidDataException("Invalid NexShell profile.");
        return profile;
    }

    public static void Export(Stream target, AppearanceProfile profile)
    {
        if (!profile.IsValid())
            throw new InvalidDataException("Invalid NexShell profile.");
        JsonSerializer.Serialize(target, new Document(1, profile), Options);
    }
}
