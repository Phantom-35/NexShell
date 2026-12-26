namespace NexShell.Core;

/// <summary>Accepts the private subscription address that Google, Outlook or iCloud hand out.</summary>
public static class CalendarAddress
{
    public const int Limit = 2048;

    public static Uri? Read(string? text)
    {
        text = text?.Trim().Trim('<', '>', '"') ?? "";
        if (text.Length is 0 or > Limit || text.Any(c => char.IsControl(c) || char.IsWhiteSpace(c))) return null;
        foreach (var scheme in new[] { "webcal://", "webcals://" })
            if (text.StartsWith(scheme, StringComparison.OrdinalIgnoreCase)) text = "https://" + text[scheme.Length..];
        return Uri.TryCreate(text, UriKind.Absolute, out var address) && address.Scheme == Uri.UriSchemeHttps
            && address.UserInfo.Length == 0 && address.HostNameType == UriHostNameType.Dns && address.Host.Contains('.') ? address : null;
    }
}
