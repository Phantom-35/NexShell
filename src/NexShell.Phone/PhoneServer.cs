using System.Buffers.Text;
using System.Net;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NexShell.Core;

namespace NexShell.Phone;

public sealed record PhoneMedia(string Title, string? Artist, string? Album, string Source, string Status,
    double Position, double Duration, bool Play, bool Pause, bool Next, bool Previous, bool Seek, bool HasCover);
public sealed record PhoneCommand(string? Action, double X = 0, double Y = 0);
public interface IPhoneControls
{
    Task<PhoneMedia?> Media(Func<bool> allowed);
    Task<byte[]?> Cover(Func<bool> allowed);
    Task<bool> Send(PhoneCommand command, PhonePermission permission, Func<bool> allowed);
    /// <summary>Lets go of a mouse button that the phone held down. Needs no right and must always be tried.</summary>
    bool Release();
}

public sealed partial class PhoneServer : IAsyncDisposable
{
    public const string Cookie = "__Host-nexshell-phone";
    private readonly WebApplication _app;
    private readonly Func<IPAddress, bool> _inSubnet;
    private readonly IPhoneControls _controls;
    private readonly X509Certificate2? _certificate;
    // The only account whose devices may enter through the Tailscale share.
    private readonly string? _account;
    private readonly bool _sealed;
    private readonly Lock _keyGate = new();
    private readonly HashSet<ulong> _names = [];
    private byte[]? _key;
    private int _port;
    private readonly long _limit;
    private readonly string _host;
    private readonly RequestBudget _traffic = new(70, 180);
    private readonly RequestBudget _pairTraffic = new(12, 30);
    private readonly RequestBudget _actions = new(42, 70);
    private readonly PlacesByAddress _doors = new(12);
    private readonly PhonePermission _available;
    private readonly PhonePad _pad;
    private Timer? _watch;
    private int _connected;
    private int _closed;
    public Uri Origin { get; private set; }
    public PhonePairing Pairing { get; }
    public PhoneTransfers Transfers { get; }
    public bool SessionEnded => Volatile.Read(ref _connected) != 0 && Pairing.Device is null;

    /// <summary>
    /// Listens on this PC only, on a free port that Windows picks. Tailscale ends TLS in front of it and names the account.
    /// </summary>
    public static PhoneServer Shared(string host, int port, string account, PhoneOptions options, string staging, Func<bool> open, IPhoneControls controls) =>
        new(IPAddress.Loopback, 0, host, port, null, account, options, staging, address => open() && TailnetAddress(address), controls);

    /// <summary>
    /// Listens in the user's own network without any certificate. The QR code carries a one-time key,
    /// and every request and answer is sealed with it. Only the empty page itself travels openly.
    /// </summary>
    public static PhoneServer Local(IPAddress address, string host, PhoneOptions options, string staging, Func<IPAddress, bool> inSubnet, IPhoneControls controls) =>
        IPAddress.IsLoopback(address) || PhoneOptions.PrivateIPv4(address)
            ? new(address, 0, host, 1, null, null, options, staging, inSubnet, controls, true)
            : throw new ArgumentException("Only a selected local address is allowed.");

    public PhoneServer(IPAddress address, int port, string host, X509Certificate2 certificate, PhoneOptions options,
        string staging, Func<IPAddress, bool> inSubnet, IPhoneControls controls)
        : this(address, port, host, port, Checked(address, host, certificate), null, options, staging, inSubnet, controls) { }

    private static X509Certificate2 Checked(IPAddress address, string host, X509Certificate2 certificate)
    {
        if (!(IPAddress.IsLoopback(address) || PhoneOptions.PrivateIPv4(address)))
            throw new ArgumentException("Only a selected local address is allowed.");
        if (!certificate.HasPrivateKey || !certificate.MatchesHostname(host, allowWildcards: false, allowCommonName: false)
            || DateTime.Now < certificate.NotBefore || DateTime.Now >= certificate.NotAfter) throw new ArgumentException("TLS identity is not valid.");
        var eku = certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().FirstOrDefault();
        if (eku is not null && !eku.EnhancedKeyUsages.Cast<System.Security.Cryptography.Oid>().Any(x => x.Value == "1.3.6.1.5.5.7.3.1"))
            throw new ArgumentException("TLS certificate lacks server authentication.");
        return certificate;
    }

    private PhoneServer(IPAddress address, int listen, string host, int port, X509Certificate2? certificate, string? account, PhoneOptions options,
        string staging, Func<IPAddress, bool> inSubnet, IPhoneControls controls, bool seal = false)
    {
        _sealed = seal;
        _account = account;
        _host = host;
        _port = port;
        Origin = new UriBuilder(seal ? Uri.UriSchemeHttp : Uri.UriSchemeHttps, host, port).Uri;
        _certificate = certificate;
        _inSubnet = inSubnet;
        _controls = controls;
        _pad = new((command, allowed) => controls.Send(command, PhonePermission.Trackpad, allowed), controls.Release, TimeProvider.System);
        _available = options.Available;
        _limit = options.LimitMiB * 1024L * 1024L;
        Pairing = new(TimeProvider.System, TimeSpan.FromMinutes(options.SessionMinutes));
        Transfers = new(staging, _limit);
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [], ApplicationName = typeof(PhoneServer).Assembly.GetName().Name!,
            EnvironmentName = "Production", ContentRootPath = AppContext.BaseDirectory
        });
        builder.Configuration.Sources.Clear();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(server =>
        {
            server.AddServerHeader = false;
            server.Limits.MaxConcurrentConnections = 32;
            server.Limits.MaxConcurrentUpgradedConnections = 8;
            server.Limits.MaxRequestBodySize = seal ? _limit + _limit / 1024 + 8192 : _limit;
            server.Limits.MaxRequestHeadersTotalSize = 8192;
            server.Limits.MaxRequestHeaderCount = 40;
            server.Limits.MaxRequestLineSize = 1536;
            server.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(8);
            server.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(25);
            server.Listen(address, listen, listener =>
            {
                listener.Protocols = HttpProtocols.Http1;
                // Before anything is read: only the own network may knock, and one device cannot take every place.
                // Behind the Tailscale share every visitor arrives from this PC, so its account is checked later instead.
                if (account is null) listener.Use(next => async connection =>
                {
                    if (connection.RemoteEndPoint is not IPEndPoint { Address: var visitor } || !_inSubnet(visitor) || !_doors.Enter(visitor))
                    {
                        connection.Abort();
                        return;
                    }
                    try { await next(connection); }
                    finally { _doors.Leave(visitor); }
                });
                if (certificate is not null) listener.UseHttps(https =>
                {
                    https.ServerCertificate = certificate;
                    https.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13;
                    https.HandshakeTimeout = TimeSpan.FromSeconds(8);
                });
            });
        });
        _app = builder.Build();
        // A phone that vanishes without closing is noticed within seconds.
        _app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(4), KeepAliveTimeout = TimeSpan.FromSeconds(8) });
        _app.Run(Handle);
    }

    public async Task Start(CancellationToken token)
    {
        await _app.StartAsync(token);
        _watch = new(_ => _pad.Watch(), null, 250, 250);
        if (!_sealed) return;
        _port = LocalPort;
        Origin = new UriBuilder(Uri.UriSchemeHttp, _host, _port).Uri;
    }

    public int LocalPort => new Uri(((IApplicationBuilder)_app).ServerFeatures.Get<IServerAddressesFeature>()!.Addresses.Single()).Port;

    public static bool TailnetAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return address.GetAddressBytes() is [100, >= 64 and <= 127, _, _] or [0xfd, 0x7a, 0x11, 0x5c, 0xa1, 0xe0, ..];
    }

    // Tailscale removes these headers from what a device sends and writes its own. The phone's address replaces
    // the loopback address of the share. A public Funnel request carries no account and stays outside.
    private IPAddress? Visitor(HttpContext context)
    {
        var remote = context.Connection.RemoteIpAddress;
        if (_sealed) return remote;
        if (_account is null) return context.Request.IsHttps ? remote : null;
        var headers = context.Request.Headers;
        return remote is not null && IPAddress.IsLoopback(remote) && !headers.ContainsKey("Tailscale-Funnel-Request")
            && headers["Tailscale-User-Login"] is { Count: 1 } login && string.Equals(login[0], _account, StringComparison.OrdinalIgnoreCase)
            && headers["X-Forwarded-Proto"] is { Count: 1 } scheme && scheme[0] == "https"
            && headers["X-Forwarded-For"] is { Count: 1 } from && IPAddress.TryParse(from[0], out var phone) ? phone : null;
    }

    public void Grant(PhonePermission permissions)
    {
        var before = Pairing.Device?.Permissions ?? PhonePermission.None;
        var after = permissions & _available;
        Pairing.Grant(after);
        var removed = before & ~after;
        if (removed.HasFlag(PhonePermission.Trackpad)) DropPad();
        if (removed.HasFlag(PhonePermission.Upload)) Transfers.Revoke(TransferDirection.Incoming);
        if (removed.HasFlag(PhonePermission.Download)) Transfers.Revoke(TransferDirection.Outgoing);
    }

    public void Disconnect()
    {
        Pairing.Revoke();
        DropPad();
        Transfers.Revoke();
    }

    public PairOffer? BeginPairing()
    {
        if (Volatile.Read(ref _closed) != 0 || Volatile.Read(ref _connected) != 0) return null;
        lock (_keyGate)
        {
            var offer = Pairing.Begin();
            if (offer is not null && _sealed)
            {
                _key = RandomNumberGenerator.GetBytes(32);
                _names.Clear();
            }
            return offer;
        }
    }

    /// <summary>What the QR code shows. The part behind # never travels through the network.</summary>
    public string? PairLink
    {
        get
        {
            lock (_keyGate)
                return Pairing.Offer is not { } offer ? null : !_sealed ? Origin.AbsoluteUri + "#pair=" + offer.Token
                    : _key is { } key ? Origin.AbsoluteUri + "#wlan=" + Base64Url.EncodeToString(key) + "." + offer.Token : null;
        }
    }

    public static bool HostAllowed(HostString actual, string host, int port) =>
        string.Equals(actual.Host, host, StringComparison.OrdinalIgnoreCase) && (actual.Port ?? 443) == port;

    private Task Handle(HttpContext request) => Guard(request, () => Dispatch(request));

    private static async Task Guard(HttpContext request, Func<Task> run)
    {
        try { await run(); }
        catch (OperationCanceledException) { request.Abort(); }
        catch (Microsoft.AspNetCore.Http.BadHttpRequestException ex) { Fail(request, ex.StatusCode); }
        catch (JsonException) { Fail(request, 400); }
        catch (IOException) { Fail(request, 409); }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or NotSupportedException)
        { Fail(request, 400); }
    }

    private async Task Dispatch(HttpContext context)
    {
        var request = context.Request;
        var response = context.Response;
        response.Headers.CacheControl = "no-store";
        response.Headers["Referrer-Policy"] = "same-origin";
        response.Headers["X-Content-Type-Options"] = "nosniff";
        response.Headers["X-Frame-Options"] = "DENY";
        response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), display-capture=()";
        // Older Safari does not count a WebSocket as 'self', so the address is named.
        response.Headers.ContentSecurityPolicy = "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self' blob:; connect-src 'self' " + (Origin.Scheme == Uri.UriSchemeHttps ? "wss://" : "ws://") + Origin.Authority + "; frame-ancestors 'none'; base-uri 'none'; form-action 'self'";

        if (Volatile.Read(ref _closed) != 0 || Visitor(context) is not { } address || !_inSubnet(address)
            || !HostAllowed(request.Host, _host, _port))
        { Fail(context, 403); return; }
        if (!_traffic.Take(address)) { Fail(context, 429); return; }

        string path = request.Path.Value ?? "";
        bool get = HttpMethods.IsGet(request.Method), post = HttpMethods.IsPost(request.Method);
        var origin = request.Headers.Origin;
        if (origin.Count > 1 || (origin.Count == 1 && !string.Equals(origin[0], Origin.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
            || request.Headers["Sec-Fetch-Site"].ToString() is "cross-site" or "same-site")
        { Fail(context, 403); return; }

        if (get && path is "/" or "/app.css" or "/app.js" or "/seal.js" or "/pad.js")
        {
            var (resource, type) = path switch
            {
                "/app.js" => ("app.js", "text/javascript; charset=utf-8"),
                "/seal.js" => ("seal.js", "text/javascript; charset=utf-8"),
                "/pad.js" => ("pad.js", "text/javascript; charset=utf-8"),
                "/app.css" => ("app.css", "text/css; charset=utf-8"),
                _ => ("index.html", "text/html; charset=utf-8")
            };
            await using var asset = typeof(PhoneServer).Assembly.GetManifestResourceStream("NexShell.Phone.Web." + resource)!;
            response.ContentType = type;
            response.ContentLength = asset.Length;
            await asset.CopyToAsync(response.Body, context.RequestAborted);
            return;
        }

        if (path == "/pad")
        {
            // A browser names the page that opens a WebSocket and cannot be made to hide it.
            var cookie = _sealed ? null : request.Cookies[Cookie];
            if (!get || origin.Count != 1 || !context.WebSockets.IsWebSocketRequest
                || !_sealed && Pairing.Authorize(cookie, PhonePermission.Trackpad, touch: false) is null) { Fail(context, 403); return; }
            if (!_actions.Take(address)) { Fail(context, 429); return; }
            await PadChannel(context, address, cookie);
            return;
        }
        if (!_sealed) { await Api(context, address, request.Cookies[Cookie]); return; }
        if (!post || path != "/sealed" || origin.Count != 1 || request.Headers["X-NexShell"] != "1") { Fail(context, 403); return; }
        await Unseal(context, address);
    }

    private sealed record SealedCall(string Method, string Path, string? Session, string? Type, string? Name, long Size);
    private sealed record SealedAnswer(int Status, string? Type);
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    // The opened request runs through the same checks as one that arrived over HTTPS.
    private async Task Unseal(HttpContext context, IPAddress address)
    {
        byte[]? key;
        lock (_keyGate) key = _key;
        if (key is null) { Fail(context, 403); return; }
        var (request, response) = (context.Request, context.Response);
        using var body = new PhoneSeal.Reader(request.Body, key, PhoneSeal.ToComputer);
        SealedCall? call;
        try
        {
            var (name, head) = await body.Begin(context.RequestAborted);
            // A recorded message must not work a second time.
            lock (_keyGate) if (!ReferenceEquals(key, _key) || _names.Count >= 500_000 || !_names.Add(name)) { Fail(context, 403); return; }
            call = JsonSerializer.Deserialize<SealedCall>(head, Web);
        }
        catch (Exception ex) when (ex is CryptographicException or IOException) { Fail(context, 403); return; }
        if (call is not { Method: "GET" or "POST", Path: { Length: > 1 and <= 200 }, Size: >= 0 } || call.Path[0] != '/') { Fail(context, 400); return; }

        body.Expect(call.Size);
        request.Method = call.Method;
        request.Path = new PathString(call.Path);
        request.ContentType = call.Type;
        request.ContentLength = call.Size;
        request.Headers["X-File-Name"] = call.Name;
        request.Body = body;

        var wire = context.Features.Get<IHttpResponseBodyFeature>()!;
        byte[] answer = [];
        response.OnStarting(() =>
        {
            answer = JsonSerializer.SerializeToUtf8Bytes(new SealedAnswer(response.StatusCode, response.ContentType), Web);
            response.StatusCode = 200;
            response.ContentLength = null;
            response.ContentType = "application/octet-stream";
            response.Headers.Remove("Content-Disposition");
            return Task.CompletedTask;
        });
        using var output = new PhoneSeal.Writer(key, PhoneSeal.ToPhone, body.MessageName, async () =>
        {
            await wire.StartAsync(context.RequestAborted);
            return (wire.Stream, answer);
        });
        response.Body = output;
        await Guard(context, () => Api(context, address, call.Session));
        if (context.RequestAborted.IsCancellationRequested) return;
        await output.Finish(context.RequestAborted);
    }

    private async Task Api(HttpContext context, IPAddress address, string? session)
    {
        var (request, response) = (context.Request, context.Response);
        string path = request.Path.Value ?? "";
        bool get = HttpMethods.IsGet(request.Method), post = HttpMethods.IsPost(request.Method);
        bool attachment = get && path.StartsWith("/download/", StringComparison.Ordinal);
        // Same-origin cookie scope, an exact Origin on writes, and the custom header protect every API request.
        if ((!get && !post) || (post && request.Headers.Origin.Count != 1) || (!attachment && request.Headers["X-NexShell"] != "1"))
        { Fail(context, 403); return; }

        if (post && path is "/api/pair" or "/api/claim")
        {
            if (!_pairTraffic.Take(address)) { Fail(context, 429); return; }
            var value = await Read<PairBody>(context);
            if (value is null) { Fail(context, 400); return; }
            if (path == "/api/pair")
            {
                var claim = Pairing.RequestAccess(value.Token, value.Name, request.Headers.UserAgent.ToString());
                if (claim is null) Fail(context, 403);
                else await response.WriteAsJsonAsync(claim, context.RequestAborted);
            }
            else
            {
                var claim = Pairing.Claim(value.Token);
                if (claim.Session is { } credentials)
                {
                    Interlocked.Exchange(ref _connected, 1);
                    if (!_sealed) response.Cookies.Append(Cookie, credentials, new CookieOptions
                    {
                        Secure = true, HttpOnly = true, SameSite = SameSiteMode.Strict, Path = "/", IsEssential = true
                    });
                }
                await response.WriteAsJsonAsync(new { claim.Status, Session = _sealed ? claim.Session : null }, context.RequestAborted);
            }
            return;
        }

        if (Pairing.Authorize(session) is not { } device) { Fail(context, 401); return; }
        bool Can(PhonePermission permission) => Volatile.Read(ref _closed) == 0 && _inSubnet(address)
            && Pairing.Authorize(session, permission, touch: false) is not null;

        if (get && path == "/api/state")
        {
            var visible = Transfers.Items.Where(t => t.Direction == TransferDirection.Incoming ? Can(PhonePermission.Upload) : Can(PhonePermission.Download));
            await response.WriteAsJsonAsync(new { device, transfers = visible }, context.RequestAborted);
        }
        else if (post && path == "/api/disconnect")
        {
            Disconnect();
            if (!_sealed) response.Cookies.Delete(Cookie, new CookieOptions { Secure = true, HttpOnly = true, SameSite = SameSiteMode.Strict, Path = "/" });
            response.StatusCode = 204;
        }
        else if (post && path == "/api/upload" && Can(PhonePermission.Upload))
        {
            var header = request.Headers["X-File-Name"];
            if (header.Count != 1 || header[0] is not { Length: > 0 and <= 1440 } text || request.ContentType != "application/octet-stream"
                || request.ContentLength is not long size || size < 0 || size > _limit)
            { Fail(context, 400); return; }
            var file = await Transfers.Receive(request.Body, Uri.UnescapeDataString(text), size, () => Can(PhonePermission.Upload), context.RequestAborted);
            if (file is null) Fail(context, 409);
            else await response.WriteAsJsonAsync(file, context.RequestAborted);
        }
        else if (post && path == "/api/download" && Can(PhonePermission.Download))
        {
            var selection = await Read<TransferBody>(context);
            if (selection is null || Transfers.PrepareDownload(selection.Id) is not { } key) Fail(context, 404);
            else await response.WriteAsJsonAsync(new { href = "/download/" + key }, context.RequestAborted);
        }
        else if (attachment && Can(PhonePermission.Download))
        {
            var sent = await Transfers.Send(path[10..], response.Body, file =>
            {
                response.ContentType = "application/octet-stream";
                response.ContentLength = file.Size;
                response.Headers.ContentDisposition = "attachment; filename=\"NexShell download\"; filename*=UTF-8''" + Uri.EscapeDataString(file.Name);
            }, () => Can(PhonePermission.Download), context.RequestAborted);
            if (!sent) Fail(context, 404);
        }
        else if (post && path == "/api/cancel")
        {
            var selection = await Read<TransferBody>(context);
            var file = selection is null ? null : Transfers.Items.FirstOrDefault(t => t.Id == selection.Id);
            if (file is null || !Can(file.Direction == TransferDirection.Incoming ? PhonePermission.Upload : PhonePermission.Download))
                Fail(context, 404);
            else { Transfers.Cancel(file.Id); response.StatusCode = 204; }
        }
        else if (get && path == "/api/media" && Can(PhonePermission.Media))
        {
            var media = await _controls.Media(() => Can(PhonePermission.Media));
            if (!Can(PhonePermission.Media)) Fail(context, 403);
            else await response.WriteAsJsonAsync(media, context.RequestAborted);
        }
        else if (get && path == "/api/cover" && Can(PhonePermission.Media))
        {
            var cover = await _controls.Cover(() => Can(PhonePermission.Media));
            if (!Can(PhonePermission.Media) || cover is null || cover.Length > 2 * 1024 * 1024) { Fail(context, 404); return; }
            if (cover.AsSpan().StartsWith(new byte[]{137,80,78,71,13,10,26,10})) response.ContentType = "image/png";
            else if (cover.AsSpan().StartsWith(new byte[]{255,216,255})) response.ContentType = "image/jpeg";
            else { Fail(context, 404); return; }
            await response.Body.WriteAsync(cover, context.RequestAborted);
        }
        else if (post && path is "/api/media" or "/api/trackpad" or "/api/slides")
        {
            var permission = path == "/api/media" ? PhonePermission.Media : path == "/api/trackpad" ? PhonePermission.Trackpad : PhonePermission.Slides;
            if (!Can(permission)) { Fail(context, 403); return; }
            if (!_actions.Take(address)) { Fail(context, 429); return; }
            var action = await Read<PhoneCommand>(context);
            if (action is null || !Valid(permission, action)) { Fail(context, 400); return; }
            var done = permission == PhonePermission.Trackpad ? _pad.Apply(action, () => Can(permission))
                : _controls.Send(action, permission, () => Can(permission));
            if (await done) response.StatusCode = 204;
            else Fail(context, 409);
        }
        else Fail(context, 403);
    }

    public static bool Valid(PhonePermission permission, PhoneCommand input)
    {
        if (!double.IsFinite(input.X) || !double.IsFinite(input.Y)) return false;
        return permission switch
        {
            PhonePermission.Media => input.Action is "play" or "pause" or "next" or "previous"
                || input.Action == "seek" && input.X is >= 0 and <= 86400,
            PhonePermission.Trackpad => input.Action is "left" or "right" or "double" or "down" or "up" or "hold"
                    or "taskview" or "nextdesk" or "prevdesk"
                || input.Action == "move" && Math.Abs(input.X) <= 1000 && Math.Abs(input.Y) <= 1000
                || input.Action == "scroll" && Math.Abs(input.X) <= 20 && Math.Abs(input.Y) <= 20,
            PhonePermission.Slides => input.Action is "next" or "previous" or "end",
            _ => false
        };
    }

    private static async Task<T?> Read<T>(HttpContext ctx) where T : class
    {
        if (ctx.Request.ContentLength is not (>= 2 and <= 2048) || !ctx.Request.HasJsonContentType()) return null;
        if (ctx.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size) size.MaxRequestBodySize = 2048;
        return await ctx.Request.ReadFromJsonAsync<T>(ctx.RequestAborted);
    }

    private static void Fail(HttpContext ctx, int code)
    {
        if (ctx.Response.HasStarted) { ctx.Abort(); return; }
        ctx.Response.ContentLength = 0;
        ctx.Response.StatusCode = code;
    }

    private sealed record PairBody(string? Token, string? Name);
    private sealed record TransferBody(Guid Id);

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0) return;
        if (_watch is { } watch) await watch.DisposeAsync().ConfigureAwait(false);
        Disconnect();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        try { await _app.StopAsync(timeout.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) { }
        finally
        {
            try { await _app.DisposeAsync().ConfigureAwait(false); }
            finally
            {
                Pairing.Dispose();
                Transfers.Dispose();
                _certificate?.Dispose();
            }
        }
    }

    private sealed class RequestBudget(int perClient, int total)
    {
        private readonly Dictionary<IPAddress, int> _clients = [];
        private long _window;
        private int _requests;
        public bool Take(IPAddress ip)
        {
            lock (_clients)
            {
                long seconds = Environment.TickCount64 / 1000;
                if (seconds != _window) { _window = seconds; _clients.Clear(); _requests = 0; }
                if (_requests >= total) return false;
                int count = _clients.GetValueOrDefault(ip);
                if (count >= perClient) return false;
                _clients[ip] = count + 1;
                _requests++;
                return true;
            }
        }
    }
}
