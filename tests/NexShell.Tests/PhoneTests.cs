using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using NexShell.Core;
using NexShell.Phone;

internal static class PhoneTests
{
    internal static void Options()
    {
        Check(new AppSettings().Phone is { Enabled: true, Address: null, Certificate: null }, "Phone Connect is ready without any setup.");
        var safe = new PhoneOptions { Enabled = true, Address = "192.168.27.40", Host = "phone.example.test",
            Certificate = new string('A', 40), Port = 10, LimitMiB = 500, SessionMinutes = 0 };
        var settings = (new AppSettings { Phone = safe }).Normalize();
        Check(settings.Phone is { Enabled: true, Port: 1024, LimitMiB: 256, SessionMinutes: 5 }, "Settings bounds.");
        var bad = (safe with { Address = "8.8.8.8", Host = "https://phone.example.test", Certificate = "incorrect", Folder = @"\\host\share" }).Normalize();
        Check(bad is { Address: null, Host: null, Certificate: null, Folder: null }, "Invalid configuration rejected.");
        using var buffer = new MemoryStream();
        ProfileFiles.Export(buffer, AppearanceProfile.Capture("QA", settings));
        Check(!Encoding.UTF8.GetString(buffer.ToArray()).Contains("phone", StringComparison.OrdinalIgnoreCase), "No connection data in profiles.");
        Check(AppearanceProfile.Capture("QA", new()).Apply(settings).Phone == settings.Phone, "Applying a theme preserves phone settings.");
    }

    internal static void Pairing()
    {
        var clock = new TestClock();
        using var model = new PhonePairing(clock, TimeSpan.FromMinutes(8));
        string initial = model.Begin()!.Token;
        Check(model.RequestAccess("wrong", "Neutral device", "Safari") is null, "Incorrect key rejected.");
        clock.Advance(TimeSpan.FromMinutes(2));
        Check(model.RequestAccess(initial, "", "") is null, "Expired key rejected.");
        string second = model.Begin()!.Token;
        PairClaim obsolete = model.RequestAccess(second, "Neutral device", "iPhone")!;
        model.CancelPairing();
        Check(model.Claim(obsolete.Ticket).Status == "closed", "Declined ticket invalid.");
        initial = model.Begin()!.Token;
        var claim = model.RequestAccess(initial, "Test phone", "Android")!;
        Check(model.RequestAccess(initial, "replay", "") is null, "QR code single use.");
        Check(model.Claim(claim.Ticket).Status == "pending", "PC approval required.");
        Check(!model.Approve("wrong") && model.Approve(claim.Code), "Approval matches displayed request.");
        string session = model.Claim(claim.Ticket).Session!;
        Check(model.Claim(claim.Ticket).Status == "closed", "Ticket cannot be replayed.");
        Check(model.Authorize(session, PhonePermission.Upload) is null && model.Authorize(session) is not null, "Least privilege.");
        model.Grant(PhonePermission.Upload | PhonePermission.Media);
        Check(model.Authorize(session, PhonePermission.Upload) is not null, "Explicit permission.");
        model.Grant(PhonePermission.Media);
        Check(model.Authorize(session, PhonePermission.Upload) is null && model.Authorize(session, PhonePermission.Media) is not null, "Individual revocation.");
        clock.Advance(TimeSpan.FromMinutes(4));
        Check(model.Authorize(session) is not null, "Active session.");
        clock.Advance(TimeSpan.FromMinutes(4));
        Check(model.Authorize(session) is null, "Absolute session lifetime.");
        initial = model.Begin()!.Token;
        for (int i = 0; i < 7; i++) Check(model.RequestAccess("wrong", "x", "") is null, "Invalid token.");
        Check(model.RequestAccess(initial, "", "") is null, "Attempt budget exhausted.");
    }

    internal static void Transfers() => WithFolder(async folder =>
    {
        var staging = Path.Combine(folder, "input");
        using var transfers = new PhoneTransfers(staging, 1024);
        foreach (var name in new[] {"..", "../outside.txt", "a\\b", "C:\\file", "AUX.txt", "COM¹.txt", "nul.ogg", "folder. ", "bad:stream", " name"})
            Check(!PhoneTransfers.SafeName(name), "Unsafe file name rejected.");
        var bytes = "Neutral QA payload"u8.ToArray();
        Check(await transfers.Receive(new MemoryStream(bytes), "size.txt", 1025, () => true, default) is null, "Oversize rejected.");
        Check(await transfers.Receive(new MemoryStream(bytes), "access.txt", bytes.Length, () => false, default) is null, "Revoked upload rejected.");
        var valid = await transfers.Receive(new MemoryStream(bytes), "demo.txt", bytes.Length, () => true, default);
        Check(valid is { State: TransferState.Review }, "Upload must be staged for local approval.");
        File.WriteAllText(Path.Combine(folder, "demo.txt"), "preserve");
        var saved = await transfers.Accept(valid!.Id, folder);
        Check(saved == Path.Combine(folder, "demo (1).txt"), "Original name must not be overwritten.");
        Check(File.ReadAllText(Path.Combine(folder, "demo.txt")) == "preserve", "Existing file preserved.");
        Check(File.ReadAllBytes(saved!).SequenceEqual(bytes), "Accepted file content matches.");
        if (OperatingSystem.IsWindows()) Check(File.ReadAllText(saved + ":Zone.Identifier").Contains("ZoneId=3"), "Mark of the Web retained.");
        Check(transfers.Offer(saved!), "Explicit local share.");
        var offered = transfers.Items.Single(t => t.Direction == TransferDirection.Outgoing);
        string permit = transfers.PrepareDownload(offered.Id)!;
        Check(!await transfers.Send(permit, new MemoryStream(), _ => { }, () => false, default), "Permission required to download.");
        using var output = new MemoryStream();
        Check(await transfers.Send(permit, output, _ => { }, () => true, default), "Offered stream copied.");
        Check(!await transfers.Send(permit, output, _ => { }, () => true, default), "Download permit single use.");
        Check(output.ToArray().SequenceEqual(bytes), "Download bytes match.");
        using var cancel = new CancellationTokenSource(50);
        Check(await transfers.Receive(new WaitingStream(), "cancel.txt", 2, () => true, cancel.Token) is null, "Active upload cancelled.");
        Check(!Directory.EnumerateFiles(staging, "*.part").Any(), "Staging files cleaned.");
        Check(await transfers.Receive(new MemoryStream([1]), "short.txt", 10, () => true, default) is null, "Truncated content rejected.");
        var second = await transfers.Receive(new MemoryStream([1]), "reject.txt", 1, () => true, default);
        transfers.Cancel(second!.Id);
        Check(!Directory.EnumerateFiles(staging, "*.part").Any(), "Reject cleans staged content.");
        using var concurrent = new CancellationTokenSource();
        var firstStream = transfers.Receive(new WaitingStream(), "one.txt", 512, () => true, concurrent.Token);
        var secondStream = transfers.Receive(new WaitingStream(), "two.txt", 512, () => true, concurrent.Token);
        Check(await transfers.Receive(new MemoryStream([1]), "three.txt", 1, () => true, default) is null, "Only two concurrent streams.");
        concurrent.Cancel();
        await Task.WhenAll(firstStream, secondStream);
        Check(!Directory.EnumerateFiles(staging, "*.part").Any(), "Concurrent cancellation releases staging.");
        var interrupted = Path.Combine(staging, Guid.NewGuid().ToString("N") + ".part");
        File.WriteAllText(interrupted, "interrupted");
        File.WriteAllText(Path.Combine(staging, "unrelated.part"), "preserve");
        PhoneTransfers.CleanInterrupted(staging);
        Check(!File.Exists(interrupted) && File.Exists(Path.Combine(staging, "unrelated.part")), "Cleanup is restricted to owned names.");
    });

    internal static void Commands()
    {
        Check(PhoneServer.Valid(PhonePermission.Trackpad, new("move", 120, -120)), "Bounded move accepted.");
        Check(!PhoneServer.Valid(PhonePermission.Trackpad, new("move", 121, 0)), "Large delta rejected.");
        Check(!PhoneServer.Valid(PhonePermission.Trackpad, new("scroll", 0, double.NaN)), "NaN rejected.");
        Check(!PhoneServer.Valid(PhonePermission.Trackpad, new("keyboard")), "No keyboard endpoint.");
        Check(PhoneServer.Valid(PhonePermission.Slides, new("next")) && !PhoneServer.Valid(PhonePermission.Slides, new("start")), "Presentation allowlist.");
        Check(!PhoneServer.Valid(PhonePermission.Media, new("seek", -1)), "Invalid seek rejected.");
        Check(PhoneServer.HostAllowed(new HostString("PHONE.EXAMPLE.TEST", 56831), "phone.example.test", 56831), "Exact TLS host and port.");
        Check(!PhoneServer.HostAllowed(new HostString("other.example.test", 56831), "phone.example.test", 56831), "Different host rejected.");
    }

    internal static void Tunnel()
    {
        string Status(string state, string domains, string user = "7") => $$$"""
            {"BackendState":"{{{state}}}","CertDomains":{{{domains}}},"Self":{"DNSName":"pc.example.ts.net.","UserID":7},"User":{"{{{user}}}":{"LoginName":"qa@example.test"} } }
            """;
        Check(PhoneShare.Parse(Status("Running", "[\"pc.example.ts.net\"]")) == ("pc.example.ts.net", "qa@example.test", TunnelProblem.None), "Own host and account.");
        Check(PhoneShare.Parse(Status("Stopped", "null")).Problem == TunnelProblem.SignedOut, "Stopped network.");
        Check(PhoneShare.Parse(Status("Running", "null")).Problem == TunnelProblem.NoHttps, "HTTPS is off.");
        Check(PhoneShare.Parse(Status("Running", "[\"other.example.ts.net\"]")).Problem == TunnelProblem.NoHttps, "Foreign certificate name.");
        Check(PhoneShare.Parse(Status("Running", "[\"pc.example.ts.net\"]", "8")).Problem == TunnelProblem.SignedOut, "Unknown account.");
        Check(PhoneShare.Parse("nonsense").Problem == TunnelProblem.Failed, "Unreadable answer.");
        Check(PhoneShare.UsedPorts("""{"TCP":{"443":{}},"Foreground":{"a":{"TCP":{"8443":{}}}}}""").SetEquals([443, 8443]), "Existing shares stay untouched.");
        Check(PhoneShare.UsedPorts("{}").Count == 0 && PhoneShare.UsedPorts("nonsense").Contains(443), "An unreadable configuration blocks every port.");
        Check(PhoneServer.TailnetAddress(IPAddress.Parse("100.64.0.1")) && PhoneServer.TailnetAddress(IPAddress.Parse("fd7a:115c:a1e0::1"))
            && !PhoneServer.TailnetAddress(IPAddress.Parse("100.63.0.1")) && !PhoneServer.TailnetAddress(IPAddress.Loopback), "Tailnet addresses only.");
    }

    internal static void Shared() => WithFolder(async folder =>
    {
        bool open = true;
        await using var server = PhoneServer.Shared("pc.example.ts.net", 443, "qa@example.test", new PhoneOptions { LimitMiB = 8 },
            Path.Combine(folder, "staging"), () => open, new TestControls());
        await server.Start(default);
        using var client = new HttpClient(new HttpClientHandler { UseProxy = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(5) };
        async Task<HttpResponseMessage> Ask(string path, Action<HttpRequestMessage>? change = null, string? body = null)
        {
            using var message = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, $"http://127.0.0.1:{server.LocalPort}{path}");
            message.Headers.Host = "pc.example.ts.net";
            message.Headers.Add("Tailscale-User-Login", "qa@example.test");
            message.Headers.Add("X-Forwarded-Proto", "https");
            message.Headers.Add("X-Forwarded-For", "100.100.1.2");
            message.Headers.Add("X-NexShell", "1");
            if (body is not null)
            {
                message.Headers.Add("Origin", "https://pc.example.ts.net");
                message.Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
            }
            change?.Invoke(message);
            return await client.SendAsync(message);
        }
        async Task Refused(string reason, Action<HttpRequestMessage> change)
        {
            using var answer = await Ask("/", change);
            Check(answer.StatusCode == HttpStatusCode.Forbidden, reason);
        }
        void Swap(HttpRequestMessage message, string name, string? value) { message.Headers.Remove(name); if (value is not null) message.Headers.Add(name, value); }
        using (var page = await Ask("/")) Check(page.StatusCode == HttpStatusCode.OK, "The user's own device sees the page.");
        await Refused("Another account.", m => Swap(m, "Tailscale-User-Login", "other@example.test"));
        await Refused("No account.", m => Swap(m, "Tailscale-User-Login", null));
        await Refused("Two accounts.", m => m.Headers.Add("Tailscale-User-Login", "other@example.test"));
        await Refused("Unencrypted entry.", m => Swap(m, "X-Forwarded-Proto", null));
        await Refused("Address outside the network.", m => Swap(m, "X-Forwarded-For", "192.168.1.4"));
        await Refused("Public Funnel.", m => m.Headers.Add("Tailscale-Funnel-Request", "?1"));
        await Refused("Foreign host name.", m => m.Headers.Host = "other.example.ts.net");
        using (var state = await Ask("/api/state")) Check(state.StatusCode == HttpStatusCode.Unauthorized, "The account alone opens no session.");
        var offer = server.BeginPairing()!;
        using var pair = await Ask("/api/pair", body: $$"""{"token":"{{offer.Token}}","name":""}""");
        Check(pair.StatusCode == HttpStatusCode.OK && server.Pairing.Pending is not null && server.Pairing.Device is null, "Pairing still waits for the PC.");
        open = false;
        await Refused("A closed share.", _ => { });
    });

    internal static void Sealed() => WithFolder(async folder =>
    {
        bool open = true;
        await using var server = PhoneServer.Local(IPAddress.Loopback, "192.168.77.77", new PhoneOptions { LimitMiB = 8 },
            Path.Combine(folder, "staging"), address => open && IPAddress.IsLoopback(address), new TestControls());
        await server.Start(default);
        using var client = new HttpClient(new HttpClientHandler { UseProxy = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(5) };
        string origin = $"http://192.168.77.77:{server.LocalPort}";
        async Task<HttpResponseMessage> Wire(string path, byte[]? body, Action<HttpRequestMessage>? change = null)
        {
            using var message = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, $"http://127.0.0.1:{server.LocalPort}{path}");
            message.Headers.Host = origin[7..];
            message.Headers.Add("X-NexShell", "1");
            if (body is not null) { message.Headers.Add("Origin", origin); message.Content = new ByteArrayContent(body); }
            change?.Invoke(message);
            return await client.SendAsync(message);
        }
        async Task<(byte[] Name, byte[] Data)> Close(byte[] key, string method, string path, string? session, byte[] body, string? type, string? name, long? size = null)
        {
            using var memory = new MemoryStream();
            using var writer = new PhoneSeal.Writer(key, PhoneSeal.ToComputer, null, () => Task.FromResult(((Stream)memory,
                JsonSerializer.SerializeToUtf8Bytes(new { method, path, session, type, name, size = size ?? body.Length }))));
            await writer.WriteAsync(body);
            await writer.Finish(default);
            var data = memory.ToArray();
            return (data[..8], data);
        }
        async Task<(int Status, byte[] Body)> Open(byte[] key, byte[] request, HttpResponseMessage answer)
        {
            Check(answer.StatusCode == HttpStatusCode.OK, "The outside shows no result.");
            using var reader = new PhoneSeal.Reader(await answer.Content.ReadAsStreamAsync(), key, PhoneSeal.ToPhone, request);
            var (_, head) = await reader.Begin(default);
            reader.Expect(long.MaxValue);
            using var body = new MemoryStream();
            await reader.CopyToAsync(body);
            using var json = JsonDocument.Parse(head);
            return (json.RootElement.GetProperty("status").GetInt32(), body.ToArray());
        }
        string? session = null;
        byte[] key = [];
        async Task<(int Status, byte[] Body)> Call(string method, string path, object? json = null, byte[]? raw = null, string? name = null)
        {
            var (id, data) = await Close(key, method, path, session, raw ?? (json is null ? [] : JsonSerializer.SerializeToUtf8Bytes(json)),
                raw is not null ? "application/octet-stream" : json is null ? null : "application/json", name);
            using var answer = await Wire("/sealed", data);
            return await Open(key, id, answer);
        }

        Check(server.Origin.AbsoluteUri == origin + "/", "The address carries the port Windows picked.");
        using (var early = await Wire("/sealed", new byte[60])) Check(early.StatusCode == HttpStatusCode.Forbidden, "Nothing opens before a QR code exists.");
        server.BeginPairing();
        var link = server.PairLink!.Split("#wlan=")[1].Split('.');
        key = System.Buffers.Text.Base64Url.DecodeFromChars(link[0]);
        Check(key.Length == 32 && link[1] == server.Pairing.Offer!.Token, "The QR code carries key and offer.");
        foreach (var path in new[] { "/", "/app.js", "/seal.js", "/app.css" })
            using (var page = await Wire(path, null)) Check(page.StatusCode == HttpStatusCode.OK, "The page loads without a certificate.");
        using (var state = await Wire("/api/state", null)) Check(state.StatusCode == HttpStatusCode.Forbidden, "No open way to the interface.");
        using (var pair = await Wire("/api/pair", Encoding.UTF8.GetBytes($$"""{"token":"{{link[1]}}"}""")))
            Check(pair.StatusCode == HttpStatusCode.Forbidden && server.Pairing.Pending is null, "Pairing never travels openly.");
        var (_, foreign) = await Close(RandomNumberGenerator.GetBytes(32), "POST", "/api/pair", null, JsonSerializer.SerializeToUtf8Bytes(new { token = link[1] }), "application/json", null);
        using (var answer = await Wire("/sealed", foreign)) Check(answer.StatusCode == HttpStatusCode.Forbidden, "Foreign key.");

        var claim = await Call("POST", "/api/pair", new { token = link[1], name = "QA" });
        using var claimed = JsonDocument.Parse(claim.Body);
        string ticket = claimed.RootElement.GetProperty("ticket").GetString()!;
        Check(claim.Status == 200 && server.Pairing.Pending is not null && server.Pairing.Device is null, "Pairing still waits for the PC.");
        Check((await Call("GET", "/api/state")).Status == 401, "The key alone opens no session.");
        Check(server.Pairing.Approve(claimed.RootElement.GetProperty("code").GetString()!), "Desktop confirms code.");
        using (var opened = JsonDocument.Parse((await Call("POST", "/api/claim", new { token = ticket })).Body)) session = opened.RootElement.GetProperty("session").GetString();
        Check((await Call("GET", "/api/state")).Status == 200 && (await Call("POST", "/api/media", new { action = "play" })).Status == 403, "A session starts without rights.");
        server.Grant(PhonePermission.Upload | PhonePermission.Download | PhonePermission.Media);

        var (id, play) = await Close(key, "POST", "/api/media", session, JsonSerializer.SerializeToUtf8Bytes(new { action = "play" }), "application/json", null);
        using (var answer = await Wire("/sealed", play)) Check((await Open(key, id, answer)).Status == 204, "Allowed command.");
        using (var answer = await Wire("/sealed", play)) Check(answer.StatusCode == HttpStatusCode.Forbidden, "A recorded message works once.");
        foreach (int at in new[] { 0, 9, 11, 20, play.Length - 1 })
        {
            var (_, changed) = await Close(key, "POST", "/api/media", session, JsonSerializer.SerializeToUtf8Bytes(new { action = "next" }), "application/json", null);
            changed[at == play.Length - 1 ? ^1 : at] ^= 1;
            using var answer = await Wire("/sealed", changed);
            Check(answer.StatusCode == HttpStatusCode.Forbidden || at == play.Length - 1 && !Encoding.UTF8.GetString(await answer.Content.ReadAsByteArrayAsync()).Contains("204"), "A changed message is refused.");
        }
        var (other, wrong) = await Close(key, "GET", "/api/state", session, [], null, null);
        using (var answer = await Wire("/sealed", wrong))
        {
            other[0] ^= 1;
            try { await Open(key, other, answer); throw new InvalidOperationException("An answer must belong to its request."); }
            catch (CryptographicException) { }
        }
        using (var answer = await Wire("/sealed", (await Close(key, "GET", "/api/state", session, [], null, null)).Data, m => { m.Headers.Remove("Origin"); m.Headers.Add("Origin", "http://other.test"); }))
            Check(answer.StatusCode == HttpStatusCode.Forbidden, "Foreign origin.");

        var bytes = RandomNumberGenerator.GetBytes(3 * PhoneSeal.Frame + 17);
        var incoming = await Call("POST", "/api/upload", raw: bytes, name: "wlan%20test.bin");
        using var file = JsonDocument.Parse(incoming.Body);
        var saved = await server.Transfers.Accept(file.RootElement.GetProperty("id").GetGuid(), folder);
        Check(saved is not null && File.ReadAllBytes(saved).SequenceEqual(bytes), "A sealed upload arrives unchanged.");
        var (cutName, cut) = await Close(key, "POST", "/api/upload", session, bytes, "application/octet-stream", "cut.bin");
        using (var answer = await Wire("/sealed", cut[..^70000])) Check((await Open(key, cutName, answer)).Status == 409, "A shortened upload is refused.");
        Check(server.Transfers.Offer(saved!), "Offer.");
        var item = server.Transfers.Items.Single(t => t.Direction == TransferDirection.Outgoing).Id;
        using var href = JsonDocument.Parse((await Call("POST", "/api/download", new { id = item })).Body);
        var received = await Call("GET", href.RootElement.GetProperty("href").GetString()!);
        Check(received.Status == 200 && received.Body.SequenceEqual(bytes), "A sealed download arrives unchanged.");
        Check(server.BeginPairing() is null, "No second phone during a session.");
        Check((await Call("POST", "/api/disconnect", new { })).Status == 204 && (await Call("GET", "/api/state")).Status == 401 && server.SessionEnded, "Disconnect works.");
        open = false;
        using (var closed = await Wire("/", null)) Check(closed.StatusCode == HttpStatusCode.Forbidden, "Outside the network.");
        try { PhoneServer.Local(IPAddress.Parse("8.8.8.8"), "8.8.8.8", new(), folder, _ => true, new TestControls()); throw new InvalidOperationException("Public address accepted."); }
        catch (ArgumentException) { }
    });

    internal static void Https() => WithFolder(async folder =>
    {
        using var caKey = RSA.Create(2048);
        var caRequest = new CertificateRequest("CN=NexShell temporary test authority", caKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        caRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        caRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        caRequest.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(caRequest.PublicKey, false));
        var now = DateTimeOffset.UtcNow;
        using var ca = caRequest.CreateSelfSigned(now.AddMinutes(-2), now.AddMinutes(12));
        using var rsa = RSA.Create(2048);
        var certificateRequest = new CertificateRequest("CN=NexShell QA loopback", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        certificateRequest.CertificateExtensions.Add(names.Build());
        certificateRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        certificateRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
        certificateRequest.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new("1.3.6.1.5.5.7.3.1") }, false));
        using var signed = certificateRequest.Create(ca, now.AddMinutes(-1), now.AddMinutes(10), RandomNumberGenerator.GetBytes(16));
        using var temporaryIdentity = signed.CopyWithPrivateKey(rsa);
        // Schannel needs a transient on-disk key handle. The PFX stays in memory and no certificate store is modified.
        byte[] pfx = temporaryIdentity.Export(X509ContentType.Pkcs12);
        using var identity = X509CertificateLoader.LoadPkcs12(pfx, (string?)null, X509KeyStorageFlags.UserKeySet);
        CryptographicOperations.ZeroMemory(pfx);
        using var trust = X509CertificateLoader.LoadCertificate(ca.Export(X509ContentType.Cert));
        var portProbe = new TcpListener(IPAddress.Loopback, 0);
        portProbe.Start();
        int port = ((IPEndPoint)portProbe.LocalEndpoint).Port;
        portProbe.Stop();
        var controls = new TestControls();
        await using var server = new PhoneServer(IPAddress.Loopback, port, "127.0.0.1", new X509Certificate2(identity),
            new PhoneOptions { Media = true, Trackpad = true, LimitMiB = 8 }, Path.Combine(folder, "staging"), IPAddress.IsLoopback, controls);
        await server.Start(default);
        Measure("HTTPS listener, no client");
        using var blocked = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = server.Origin, Timeout = TimeSpan.FromSeconds(4) };
        try { await blocked.GetAsync("/"); throw new InvalidOperationException("Untrusted certificate was accepted."); }
        catch (HttpRequestException) { }
        var cookieStorage = new CookieContainer();
        using var handler = new SocketsHttpHandler { CookieContainer = cookieStorage, UseProxy = false };
        handler.SslOptions.CertificateChainPolicy = new() { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = X509RevocationMode.NoCheck };
        handler.SslOptions.CertificateChainPolicy.CustomTrustStore.Add(trust);
        using var client = new HttpClient(handler) { BaseAddress = server.Origin, Timeout = TimeSpan.FromSeconds(5) };
        string origin = server.Origin.GetLeftPart(UriPartial.Authority);
        async Task<HttpResponseMessage> Call(string path, object? json = null, string? exactOrigin = null, bool custom = true,
            byte[]? body = null, string filename = "wire.txt", string? host = null)
        {
            using var request = new HttpRequestMessage(json is null && body is null ? HttpMethod.Get : HttpMethod.Post, path);
            if (custom) request.Headers.Add("X-NexShell", "1");
            if (host is not null) request.Headers.Host = host;
            if (json is not null || body is not null) request.Headers.Add("Origin", exactOrigin ?? origin);
            if (json is not null) request.Content = new StringContent(JsonSerializer.Serialize(json), Encoding.UTF8, "application/json");
            if (body is not null)
            {
                request.Content = new ByteArrayContent(body);
                request.Content.Headers.ContentType = new("application/octet-stream");
                request.Headers.Add("X-File-Name", Uri.EscapeDataString(filename));
            }
            try { return await client.SendAsync(request); }
            catch (HttpRequestException ex) { throw new InvalidOperationException($"{path.Split('/').ElementAtOrDefault(1)} handshake: {ex.InnerException?.Message ?? ex.Message}", ex); }
        }
        async Task<JsonElement> Content(HttpResponseMessage response)
        { using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); return json.RootElement.Clone(); }

        using (var page = await Call("/"))
        {
            Check(page.IsSuccessStatusCode && page.Headers.Contains("Content-Security-Policy"), "Trusted HTTPS serves local page.");
            Check((await page.Content.ReadAsStringAsync()).Contains("/app.js"), "Embedded web app.");
        }
        Check((await Call("/", host: "127.0.0.1:1")).StatusCode == HttpStatusCode.Forbidden, "Invalid Host rejected by live middleware.");
        Check((await Call("/api/state")).StatusCode == HttpStatusCode.Unauthorized, "No session, no state.");
        string code = server.BeginPairing()!.Token;
        Check((await Call("/api/pair", new { token = code }, "https://other.invalid")).StatusCode == HttpStatusCode.Forbidden, "Wrong origin.");
        Check((await Call("/api/pair", new { token = code }, custom: false)).StatusCode == HttpStatusCode.Forbidden, "Missing custom header.");
        var claim = await Content(await Call("/api/pair", new { token = code, name = "Synthetic browser" }));
        string ticket = claim.GetProperty("ticket").GetString()!;
        Check((await Content(await Call("/api/claim", new { token = ticket }))).GetProperty("status").GetString() == "pending", "Needs PC approval.");
        Check(server.Pairing.Approve(claim.GetProperty("code").GetString()!), "Desktop confirms code.");
        using (var issued = await Call("/api/claim", new { token = ticket }))
        {
            string cookie = issued.Headers.GetValues("Set-Cookie").Single().ToLowerInvariant();
            Check(cookie.Contains("secure") && cookie.Contains("httponly") && cookie.Contains("samesite=strict") && !cookie.Contains("domain="), "Hardened cookie.");
        }
        Measure("authenticated browser test session");
        Check((await Call("/api/upload", body: [7])).StatusCode == HttpStatusCode.Forbidden, "Upload requires a grant.");
        Check((await Call("/api/media")).StatusCode == HttpStatusCode.Forbidden, "Media metadata requires its own permission.");
        server.Grant(PhonePermission.Upload | PhonePermission.Download | PhonePermission.Media);
        Check((await Call("/api/upload", body: [7], filename: "../escape.txt")).StatusCode == HttpStatusCode.Conflict, "Filename traversal rejected.");
        var bytes = "Wire test only"u8.ToArray();
        var incoming = await Content(await Call("/api/upload", body: bytes));
        var saved = await server.Transfers.Accept(incoming.GetProperty("id").GetGuid(), folder);
        Check(saved is not null && File.ReadAllBytes(saved).SequenceEqual(bytes), "Actual HTTPS upload then local accept.");
        Check(server.Transfers.Offer(saved!), "File Shelf would offer a selected regular file.");
        Guid nonce = server.Transfers.Items.Single(t => t.Direction == TransferDirection.Outgoing).Id;
        string url = (await Content(await Call("/api/download", new { id = nonce }))).GetProperty("href").GetString()!;
        using (var download = await Call(url, custom: false))
        {
            Check(download.IsSuccessStatusCode && download.Content.Headers.ContentDisposition?.DispositionType == "attachment", "Browser attachment response.");
            Check((await download.Content.ReadAsByteArrayAsync()).SequenceEqual(bytes), "Actual HTTPS download.");
        }
        Check((await Call(url, custom: false)).StatusCode == HttpStatusCode.NotFound, "Download cannot be replayed.");
        Check((await Call("/api/trackpad", new { action = "move", x = 1 })).StatusCode == HttpStatusCode.Forbidden, "No implicit trackpad permission.");
        Check((await Call("/api/media", new { action = "play" })).StatusCode == HttpStatusCode.NoContent && controls.Commands == 1, "Allowed media command dispatched.");
        server.Grant(PhonePermission.Trackpad);
        Check((await Call("/api/trackpad", new { action = "move", x = 100000 })).StatusCode == HttpStatusCode.BadRequest, "Trackpad bounds.");
        Check((await Call("/api/media", new { action = "play" })).StatusCode == HttpStatusCode.Forbidden, "Media grant revoked individually.");
        Check((await Call("/api/disconnect", new { })).StatusCode == HttpStatusCode.NoContent, "Disconnect works.");
        Check(server.SessionEnded && (await Call("/api/state")).StatusCode == HttpStatusCode.Unauthorized, "Old cookie stopped.");
        Measure("after transfer and controls, before listener disposal");
        await server.DisposeAsync();
        client.DefaultRequestHeaders.ConnectionClose = true;
        try { await Call("/"); throw new InvalidOperationException("Listener remains after disposal."); }
        catch (InvalidOperationException ex) when (ex.InnerException is HttpRequestException) { }
        Measure("after listener disposal");
    });

    private static void WithFolder(Func<string, Task> test)
    {
        var folder = Directory.CreateTempSubdirectory("nexshell-phone-tests-");
        try { test(folder.FullName).GetAwaiter().GetResult(); }
        finally { if (folder.Parent?.FullName == Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()))) folder.Delete(recursive: true); }
    }

    private static void Measure(string stage)
    {
        if (Environment.GetEnvironmentVariable("NEXSHELL_PHONE_TEST_METRICS") != "1") return;
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        Console.WriteLine(FormattableString.Invariant($"PHONE METRIC {stage}: {process.WorkingSet64 / 1048576d:F1} MiB WS, {process.PrivateMemorySize64 / 1048576d:F1} MiB private, {GC.GetGCMemoryInfo().HeapSizeBytes / 1048576d:F1} MiB heap at last GC, {process.TotalProcessorTime.TotalMilliseconds:F0} ms CPU"));
    }

    private static void Check(bool success, string scenario) { if (!success) throw new InvalidOperationException(scenario); }

    private sealed class TestClock : TimeProvider
    {
        private long _time;
        public override long GetTimestamp() => _time;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(_time);
        public void Advance(TimeSpan span) => _time += span.Ticks;
    }

    private sealed class TestControls : IPhoneControls
    {
        public int Commands { get; private set; }
        public Task<PhoneMedia?> Media(Func<bool> allowed) => Task.FromResult<PhoneMedia?>(null);
        public Task<byte[]?> Cover(Func<bool> allowed) => Task.FromResult<byte[]?>(null);
        public Task<bool> Send(PhoneCommand cmd, PhonePermission permission, Func<bool> allowed)
        { if (!allowed()) return Task.FromResult(false); Commands++; return Task.FromResult(true); }
    }

    private sealed class WaitingStream : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        { await Task.Delay(TimeSpan.FromMinutes(1), token); return 0; }
    }
}
