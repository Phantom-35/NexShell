using System.Net;

namespace NexShell.Core;

[Flags]
public enum PhonePermission { None = 0, Upload = 1, Download = 2, Media = 4, Trackpad = 8, Slides = 16 }

public sealed record PhoneOptions
{
    public bool Enabled { get; init; } = true;
    public bool Files { get; init; } = true;
    public bool Media { get; init; } = true;
    public bool Trackpad { get; init; } = true;
    public bool Slides { get; init; } = true;
    public string? Address { get; init; }
    public string? Host { get; init; }
    public string? Certificate { get; init; }
    public string? Folder { get; init; }
    public int Port { get; init; } = 56831;
    public int LimitMiB { get; init; } = 128;
    public int SessionMinutes { get; init; } = 30;

    public PhonePermission Available => (Files ? PhonePermission.Upload | PhonePermission.Download : PhonePermission.None)
        | (Media ? PhonePermission.Media : PhonePermission.None) | (Trackpad ? PhonePermission.Trackpad : PhonePermission.None)
        | (Slides ? PhonePermission.Slides : PhonePermission.None);

    public static bool PrivateIPv4(IPAddress address) => address.GetAddressBytes() is [var first, var second, _, _]
        && (first == 10 || first == 172 && second is >= 16 and <= 31 || first == 192 && second == 168);

    public PhoneOptions Normalize()
    {
        string? hostname = Host?.Trim().ToLowerInvariant();
        bool validHost = hostname is { Length: > 0 and <= 253 }
            && (Uri.CheckHostName(hostname) == UriHostNameType.Dns && hostname.Contains('.') && hostname.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.')
            || IPAddress.TryParse(hostname, out var hostAddress) && PrivateIPv4(hostAddress));
        return this with
        {
            Address = IPAddress.TryParse(Address, out var ip) && PrivateIPv4(ip) ? ip.ToString() : null,
            Host = validHost ? hostname : null,
            Certificate = Certificate?.Trim().ToUpperInvariant() is { Length: 40 } thumb && thumb.All(Uri.IsHexDigit) ? thumb : null,
            Folder = Folder is { Length: >= 3 and <= 1024 } folder && char.IsAsciiLetter(folder[0]) && folder[1..3] == @":\"
                && folder.AsSpan(3).IndexOfAny(":<>|\"?*".AsSpan()) < 0 && !folder.Any(char.IsControl) ? folder : null,
            Port = Math.Clamp(Port, 1024, 65535),
            LimitMiB = Math.Clamp(LimitMiB, 8, 256),
            SessionMinutes = Math.Clamp(SessionMinutes, 5, 60)
        };
    }
}
