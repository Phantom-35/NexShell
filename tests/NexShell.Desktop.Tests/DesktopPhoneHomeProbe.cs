using System.Diagnostics;
using System.IO;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

/// <summary>
/// Pairs a real browser with Phone Connect the way a phone does it in the home network. Edge resolves the private address
/// to this PC, so the page is an ordinary HTTP page without browser encryption and Windows never asks for its firewall.
/// </summary>
internal static partial class DesktopPreviewProbe
{
    internal static int RunPhoneHome(Application app, string? pictures) => Run(app, () => PhoneHomeCycle(app, pictures));

    private static async Task PhoneHomeCycle(Application app, string? pictures)
    {
        FirewallRules();
        const string name = "192.168.77.77";
        var profile = Path.Combine(Path.GetTempPath(), "NexShell-QA", Guid.NewGuid().ToString("N"));
        var inbox = Directory.CreateDirectory(Path.Combine(profile, "inbox")).FullName;
        var saves = Directory.CreateDirectory(Path.Combine(profile, "phone")).FullName;
        if (pictures is not null) Directory.CreateDirectory(pictures);
        PhoneWorkspace.LoopbackName = name;
        var pointer = new List<(long At, string Action, double X, double Y)>();
        PhoneWorkspace.TestPointer = command =>
        {
            lock (pointer) pointer.Add((Stopwatch.GetTimestamp(), command.Action!, command.X, command.Y));
            return true;
        };
        WlanDelay? wlan = null;
        Process? edge = null;
        try
        {
            using var productivity = new ProductivityWorkspace(profile, (_, _) => { });
            using var phone = new PhoneWorkspace(app.Dispatcher, profile, productivity, () => null);
            phone.Update(new AppSettings().Phone with { Folder = inbox }, true);
            phone.StartPair();
            await Until(() => phone.Offer is not null || phone is { Starting: false, Running: false }, "Pairing did not start.");
            if (phone.PairUri is not { } link || !link.StartsWith("http://" + name, StringComparison.Ordinal)) throw new InvalidOperationException("Pairing failed: " + phone.Status);

            wlan = new WlanDelay(new Uri(link).Port);
            string program = new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles }
                .Select(folder => Path.Combine(Environment.GetFolderPath(folder), "Microsoft", "Edge", "Application", "msedge.exe")).First(File.Exists);
            var start = new ProcessStartInfo(program) { UseShellExecute = false };
            foreach (var argument in new[] { "--headless=new", "--remote-debugging-port=0", "--no-first-run", "--no-proxy-server", "--lang=de", "--window-size=390,844",
                "--user-data-dir=" + Path.Combine(profile, "edge"), $"--host-resolver-rules=MAP {name}:{wlan.Target} 127.0.0.1:{wlan.Port}", "about:blank" }) start.ArgumentList.Add(argument);
            edge = Process.Start(start)!;
            string portFile = Path.Combine(profile, "edge", "DevToolsActivePort");
            await Until(() => { try { return File.Exists(portFile) && File.ReadAllLines(portFile).Length > 1; } catch (IOException) { return false; } }, "Edge did not start.", 15000);
            using var http = new System.Net.Http.HttpClient();
            using var tabs = JsonDocument.Parse(await http.GetStringAsync($"http://127.0.0.1:{File.ReadAllLines(portFile)[0]}/json"));
            using var socket = new ClientWebSocket();
            await socket.ConnectAsync(new Uri(tabs.RootElement.EnumerateArray().First(t => t.GetProperty("type").GetString() == "page").GetProperty("webSocketDebuggerUrl").GetString()!), default);
            int number = 0;
            async Task<JsonElement> Tell(string method, object parameters)
            {
                int id = ++number;
                await socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { id, method, @params = parameters }), WebSocketMessageType.Text, true, default);
                while (true)
                {
                    using var text = new MemoryStream();
                    var part = new byte[65536];
                    WebSocketReceiveResult result;
                    do { result = await socket.ReceiveAsync(part, default); text.Write(part, 0, result.Count); } while (!result.EndOfMessage);
                    using var json = JsonDocument.Parse(text.ToArray());
                    if (json.RootElement.TryGetProperty("id", out var answer) && answer.GetInt32() == id) return json.RootElement.GetProperty("result").Clone();
                }
            }
            async Task<string> Page(string code)
            {
                var result = await Tell("Runtime.evaluate", new { expression = $"(async()=>String(await({code})))()", awaitPromise = true });
                if (result.TryGetProperty("exceptionDetails", out var error)) throw new InvalidOperationException("Page: " + error);
                return result.GetProperty("result").GetProperty("value").GetString()!;
            }
            async Task Wait(string code, string failure)
            {
                for (int i = 0; i < 100; i++) { if (await Page(code) == "true") return; await Task.Delay(100); }
                throw new InvalidOperationException(failure + " · " + await Page("document.body.innerText"));
            }
            // What the PC shows at this step.
            async Task Panel(string title)
            {
                if (pictures is null) return;
                Ui.Apply(app.Resources, UiLanguage.German);
                new Theme(app.Resources).Apply(new AppSettings { Theme = AppearanceMode.Dark }, true, "#0078D4");
                using var panel = new PhonePanel(phone, productivity, () => { }, () => { });
                var window = new System.Windows.Window { Content = panel, Width = 520, Height = 560, WindowStyle = System.Windows.WindowStyle.None, Topmost = true,
                    ShowActivated = false, ShowInTaskbar = false, Background = System.Windows.Media.Brushes.Black, Foreground = System.Windows.Media.Brushes.White };
                try
                {
                    window.Show();
                    await Task.Delay(500);
                    SaveScreen(window, Path.Combine(pictures, title + ".png"));
                }
                finally { window.Content = null; window.Close(); }
            }
            async Task Picture(string title)
            {
                if (pictures is null) return;
                var shot = await Tell("Page.captureScreenshot", new { format = "png" });
                await File.WriteAllBytesAsync(Path.Combine(pictures, title + ".png"), shot.GetProperty("data").GetBytesFromBase64());
            }
            await Tell("Emulation.setDeviceMetricsOverride", new { width = 390, height = 844, deviceScaleFactor = 2, mobile = true });
            await Tell("Browser.setDownloadBehavior", new { behavior = "allow", downloadPath = saves });
            await Tell("Page.navigate", new { url = link });
            await Wait("document.readyState==='complete' && location.protocol==='http:' && !document.getElementById('code').hidden", "The page did not ask for access.");
            if (await Page("window.isSecureContext") != "false") throw new InvalidOperationException("The check must run without browser encryption, as on a phone.");
            if (await Page("location.href.includes('#')") != "false") throw new InvalidOperationException("The key stays visible in the address.");
            await Until(() => phone.Pending is not null, "The PC did not see the request.");
            if ((await Page("document.getElementById('code').textContent")).Replace(" ", "") != phone.Pending!.Code) throw new InvalidOperationException("Different codes.");
            await Picture("handy-code");
            await Panel("pc-code");
            phone.Approve(phone.Pending!.Code);
            await Until(() => phone.Device is not null, "The confirmed phone did not connect.");
            await Wait("!document.getElementById('session').hidden && allowed('files')", "The phone did not open its session.");
            await Picture("handy-dateien");
            Console.WriteLine("PASS a browser without HTTPS pairs in the home network after the PC confirms.");

            const int size = 20 * 1024 * 1024 + 123;
            var clock = Stopwatch.StartNew();
            await Page($$"""(()=>{const b=new Uint8Array({{size}});for(let i=0;i<b.length;i++)b[i]=i*31+(i>>>8);const d=new DataTransfer();d.items.add(new File([b],"Foto ä.bin"));const u=document.getElementById("upload");u.files=d.files;u.onchange();return 1})()""");
            await Until(() => Directory.GetFiles(inbox, "Foto*").Length == 1 && phone.Items.All(i => i.State is not (TransferStateActive or TransferStateReview or TransferStateSaving)), "The upload did not arrive.", 30000);
            clock.Stop();
            var sent = await File.ReadAllBytesAsync(Directory.GetFiles(inbox, "Foto*")[0]);
            if (Path.GetFileName(Directory.GetFiles(inbox)[0]) != "Foto ä.bin" || sent.Length != size || sent.Where((value, i) => value != (byte)(i * 31 + (i >> 8))).Any())
                throw new InvalidOperationException("The upload was changed.");
            Console.WriteLine($"PASS 20 MiB from the phone saved unchanged without a second question ({clock.Elapsed.TotalSeconds:F1} s).");

            var offered = Path.Combine(profile, "vom PC.bin");
            var content = RandomNumberGenerator.GetBytes(5 * 1024 * 1024 + 7);
            await File.WriteAllBytesAsync(offered, content);
            phone.OfferFile(offered);
            await Wait("[...document.querySelectorAll('#transfers button')].some(b=>b.textContent===t('choose'))", "The offer did not appear.");
            await Page("[...document.querySelectorAll('#transfers button')].find(b=>b.textContent===t('choose')).click()");
            await Wait("!!document.querySelector('.download[href^=\"blob:\"]')", "The download was not prepared.");
            await Task.Delay(2000);
            await Picture("handy-download");
            await Page("document.querySelector('.download').click()");
            await Until(() => File.Exists(Path.Combine(saves, "vom PC.bin")) && new FileInfo(Path.Combine(saves, "vom PC.bin")).Length == content.Length, "The phone did not save the file.", 10000);
            if (!File.ReadAllBytes(Path.Combine(saves, "vom PC.bin")).SequenceEqual(content)) throw new InvalidOperationException("The download was changed.");
            Console.WriteLine("PASS a file from the PC reaches the phone unchanged.");

            if (phone.Device!.Permissions.HasFlag(PhonePermission.Trackpad) || await Page("allowed('trackpad')") != "false")
                throw new InvalidOperationException("The home network gave the pointer away with the first confirmation.");
            await Panel("pc-trackpad");
            phone.ChangeGrant(PhonePermission.Trackpad, true);
            await Wait("allowed('trackpad') && [...document.querySelectorAll('#sections button')].some(b=>b.textContent===t('trackpad'))", "The phone did not learn of the trackpad.");
            Console.WriteLine("PASS the trackpad needs its own confirmation on the PC in the home network.");
            await Trackpad(Tell, Page, Wait, Picture, pointer, wlan);

            await Page("location.reload()");
            await Task.Delay(500);
            await Wait("document.readyState==='complete' && !document.getElementById('session').hidden", "Reloading ended the session.");
            Console.WriteLine("PASS the session survives a reload of the page.");
            await Page("document.getElementById('disconnect').click()");
            await Until(() => !phone.Running, "Disconnecting on the phone did not end the session.");
            await Wait("!document.getElementById('pairing').hidden && !sessionStorage.getItem('nexshell')", "The key stayed on the phone.");
            Console.WriteLine("PASS disconnecting ends the service and forgets the key.");
            if (PhoneNetworks.Home() is null) Console.WriteLine("NOTE no home network on this PC.");
            Console.WriteLine($"NOTE firewall lets this test program in: {PhoneFirewall.Allows(Environment.ProcessPath!)}");
        }
        finally
        {
            PhoneWorkspace.LoopbackName = null;
            PhoneWorkspace.TestPointer = null;
            wlan?.Dispose();
            if (edge is not null) { try { edge.Kill(true); edge.WaitForExit(3000); } catch (InvalidOperationException) { } edge.Dispose(); }
        }
    }

    private const NexShell.Phone.TransferState TransferStateActive = NexShell.Phone.TransferState.Active,
        TransferStateReview = NexShell.Phone.TransferState.Review, TransferStateSaving = NexShell.Phone.TransferState.Saving;

    private static void FirewallRules()
    {
        const string app = @"C:\Users\QA Person\NexShell.exe";
        FirewallRule Rule(FirewallAction action, int profiles = 7, string? program = app, bool enabled = true, int protocol = 6, string? ports = "*", bool incoming = true) =>
            new(program, incoming, enabled, protocol, profiles, action, ports);
        void Expect(bool allowed, string reason, params FirewallRule[] rules)
        { if (PhoneFirewall.Decide(rules, app, 4) != allowed) throw new InvalidOperationException(reason); }
        Expect(false, "No rule.");
        Expect(true, "Own rule.", Rule(FirewallAction.Allow));
        Expect(false, "Blocking wins.", Rule(FirewallAction.Allow), Rule(FirewallAction.Block));
        Expect(false, "Other network type.", Rule(FirewallAction.Allow, 2));
        Expect(false, "Other program.", Rule(FirewallAction.Allow, program: @"C:\other.exe"));
        Expect(false, "Disabled, UDP, single port, outgoing.", Rule(FirewallAction.Allow, enabled: false), Rule(FirewallAction.Allow, protocol: 17),
            Rule(FirewallAction.Allow, ports: "80"), Rule(FirewallAction.Allow, incoming: false));
        if (PhoneFirewall.Command(app)?.Contains($"program=\"{app}\" protocol=TCP remoteip=localsubnet") != true
            || PhoneFirewall.Command("C:\\a\" & calc \".exe") is not null || PhoneFirewall.Command("NexShell.exe") is not null) throw new InvalidOperationException("Firewall command.");
        Console.WriteLine("PASS firewall rules are read like Windows reads them.");
    }
}
