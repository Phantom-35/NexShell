using System.Security.Cryptography;
using NexShell.Core;

namespace NexShell.Phone;

public sealed record PhoneRequest(string Name, string Browser, string Code);
public sealed record PhoneDevice(string Name, string Browser, DateTimeOffset Connected, PhonePermission Permissions);
public sealed record PairOffer(string Token, DateTimeOffset Expires);
public sealed record PairClaim(string Ticket, string Code);
public sealed record ClaimResult(string Status, string? Session = null);

public sealed class PhonePairing(TimeProvider clock, TimeSpan sessionLength) : IDisposable
{
    private sealed record Request(PhoneRequest View, string Ticket, long Started, bool Approved);
    private sealed record Session(PhoneDevice View, string Key, long Started, long Seen);
    private readonly object _gate = new();
    private PairOffer? _offer;
    private long _offered;
    private Request? _request;
    private Session? _session;
    private int _attempts;
    private bool _disposed;

    public PairOffer? Offer { get { lock (_gate) { Expire(); return _offer; } } }
    public PhoneRequest? Pending { get { lock (_gate) { Expire(); return _request is { Approved: false } request ? request.View : null; } } }
    public PhoneDevice? Device { get { lock (_gate) { Expire(); return _session?.View; } } }

    public PairOffer? Begin()
    {
        lock (_gate)
        {
            Expire();
            if (_session is not null || _disposed) return null;
            _request = null;
            _attempts = 0;
            _offered = clock.GetTimestamp();
            return _offer = new(Token(), clock.GetUtcNow().AddMinutes(2));
        }
    }

    public PairClaim? RequestAccess(string? token, string? name, string? agent)
    {
        lock (_gate)
        {
            Expire();
            if (_offer is not { } offer || _request is not null || _session is not null) return null;
            if (++_attempts > 6) { _offer = null; return null; }
            if (!Matches(offer.Token, token)) return null;
            var browser = agent?.Contains("Android", StringComparison.OrdinalIgnoreCase) == true ? "Android"
                : agent?.Contains("iPhone", StringComparison.OrdinalIgnoreCase) == true ? "iPhone"
                : agent?.Contains("iPad", StringComparison.OrdinalIgnoreCase) == true ? "iPad" : "Browser";
            string label = string.IsNullOrWhiteSpace(name) ? browser : new string(name.Trim()
                .Where(c => !char.IsControl(c) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).Take(40).ToArray());
            if (string.IsNullOrWhiteSpace(label)) label = browser;
            string code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
            _offer = null;
            string ticket = Token();
            _request = new(new(label, browser, code), ticket, clock.GetTimestamp(), false);
            return new(ticket, code);
        }
    }

    public bool Approve(string code)
    {
        lock (_gate)
        {
            Expire();
            if (_request is not { Approved: false } request || request.View.Code != code) return false;
            _request = request with { Approved = true };
            return true;
        }
    }

    public ClaimResult Claim(string? ticket)
    {
        lock (_gate)
        {
            Expire();
            if (_request is not { } request || !Matches(request.Ticket, ticket)) return new("closed");
            if (!request.Approved) return new("pending");
            long now = clock.GetTimestamp();
            _session = new(new(request.View.Name, request.View.Browser, clock.GetUtcNow(), PhonePermission.None), Token(), now, now);
            _request = null;
            return new("connected", _session.Key);
        }
    }

    public PhoneDevice? Authorize(string? session, PhonePermission needed = PhonePermission.None, bool touch = true)
    {
        lock (_gate)
        {
            Expire();
            if (_session is not { } current || !Matches(current.Key, session) || (current.View.Permissions & needed) != needed)
                return null;
            if (touch) _session = current with { Seen = clock.GetTimestamp() };
            return current.View;
        }
    }

    public void Grant(PhonePermission permissions)
    {
        lock (_gate)
        {
            Expire();
            if (_session is { } current) _session = current with { View = current.View with { Permissions = permissions } };
        }
    }

    public void CancelPairing()
    {
        lock (_gate) { _request = null; _offer = null; }
    }

    public void Revoke()
    {
        lock (_gate) { _session = null; _request = null; _offer = null; }
    }

    private void Expire()
    {
        if (_offer is not null && clock.GetElapsedTime(_offered) >= TimeSpan.FromMinutes(2)) _offer = null;
        if (_request is { } request && clock.GetElapsedTime(request.Started) >= TimeSpan.FromMinutes(1)) _request = null;
        if (_session is { } s && (clock.GetElapsedTime(s.Started) >= sessionLength
            || clock.GetElapsedTime(s.Seen) >= TimeSpan.FromMinutes(5))) _session = null;
    }

    internal static string Token() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static bool Matches(string expected, string? candidate) => candidate is { Length: 43 }
        && CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(expected), System.Text.Encoding.UTF8.GetBytes(candidate));

    public void Dispose()
    {
        lock (_gate) { _disposed = true; Revoke(); }
    }
}
