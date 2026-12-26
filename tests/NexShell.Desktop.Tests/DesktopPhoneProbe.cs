using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Windows;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Phone;
using NexShell.Windows;

/// <summary>
/// Runs Phone Connect against the real Tailscale of this PC. The phone is simulated on the loopback side,
/// so no TLS handshake takes place and no certificate is requested. Names of the network are never printed.
/// </summary>
internal static partial class DesktopPreviewProbe
{
    internal static int RunPhone(Application app) => Run(app, () => PhoneCycle(app));

    private static async Task PhoneCycle(Application app)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var (identity, problem) = await PhoneTunnel.Read(limit.Token);
        if (identity is null) { Console.WriteLine($"SKIP Phone Connect: Tailscale reports {problem}."); return; }
        var profile = Path.Combine(Path.GetTempPath(), "NexShell-QA", Guid.NewGuid().ToString("N"));
        using var productivity = new ProductivityWorkspace(profile, (_, _) => { });
        using var phone = new PhoneWorkspace(app.Dispatcher, profile, productivity, () => null);
        phone.Update(new AppSettings().Phone, true);
        phone.StartPair(true);
        await Until(() => phone.Offer is not null || phone is { Starting: false, Running: false }, "Pairing did not start.");
        if (phone.Offer is not { } offer) throw new InvalidOperationException("Pairing failed: " + phone.Status);
        if (phone.PairUri?.StartsWith("https://" + identity.Host, StringComparison.Ordinal) != true)
            throw new InvalidOperationException("The QR code does not lead to this PC.");
        Console.WriteLine("PASS QR code without any setup.");

        var server = (PhoneServer)typeof(PhoneWorkspace).GetField("_server", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(phone)!;
        using var client = new HttpClient(new HttpClientHandler { UseProxy = false });
        async Task<string> Post(string path, string body)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{server.LocalPort}{path}")
            { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            message.Headers.Host = server.Origin.Authority;
            foreach (var (name, value) in new[] { ("Origin", server.Origin.GetLeftPart(UriPartial.Authority)), ("X-NexShell", "1"), ("X-Forwarded-Proto", "https"),
                ("X-Forwarded-For", "100.100.1.2"), ("Tailscale-User-Login", identity.User) }) message.Headers.Add(name, value);
            using var answer = await client.SendAsync(message);
            answer.EnsureSuccessStatusCode();
            return await answer.Content.ReadAsStringAsync();
        }
        using var pair = System.Text.Json.JsonDocument.Parse(await Post("/api/pair", $$"""{"token":"{{offer.Token}}","name":"QA"}"""));
        if (phone.Device is not null || phone.Pending is not { } request) throw new InvalidOperationException("The phone must wait for the PC.");
        phone.Approve(request.Code);
        await Post("/api/claim", $$"""{"token":"{{pair.RootElement.GetProperty("ticket").GetString()}}"}""");
        const PhonePermission expected = PhonePermission.Upload | PhonePermission.Download | PhonePermission.Media | PhonePermission.Trackpad;
        await Until(() => phone.Device?.Permissions == expected, "The confirmed device did not receive the rights from the settings.");
        Console.WriteLine("PASS the PC confirms first, then the phone has exactly the rights from the settings.");
        phone.Stop("QA");
        await Until(() => !phone.Running, "Phone Connect did not stop.");
        await Task.Delay(600);
        var (after, _) = await PhoneTunnel.Read(limit.Token);
        if (after?.Port != identity.Port) throw new InvalidOperationException("The share stayed behind.");
        Console.WriteLine("PASS the share is gone after stopping.");
    }
}
