using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NexShell.Core;

internal static class PrivacyTests
{
    internal static void Defaults()
    {
        var settings = (new AppSettings { Privacy = new() { ObsPort = 99999 } }).Normalize();
        Check(settings.Privacy is { Microphone: true, Camera: true, Obs: false, Twitch: false, YouTube: false, ObsPort: 65535 }, "Useful parts on, accounts stay opt-in, bounds.");
        var shortcut = settings.Shortcuts.Single(x => x.Action == ShortcutAction.Microphone);
        Check(shortcut.Key == 'M' && shortcut.Modifiers == (ShortcutModifiers.Control | ShortcutModifiers.Alt | ShortcutModifiers.Shift), "Default key.");
        using var buffer = new MemoryStream();
        ProfileFiles.Export(buffer, AppearanceProfile.Capture("Privacy test", settings with { Privacy = new() { Camera = true, Obs = true } }));
        Check(!Encoding.UTF8.GetString(buffer.ToArray()).Contains("obsPort", StringComparison.OrdinalIgnoreCase), "No OBS configuration in appearance profiles.");
    }

    internal static void Confirmations()
    {
        var state = new ObsConfirmation();
        Check(!state.Request(ObsAction.StartStream, 0) && !state.Request(ObsAction.StartStream, 50), "Double click never authorizes a stream.");
        Check(state.Confirm(8051) is null, "Confirmation expires.");
        Check(!state.Request(ObsAction.StartStream, 8052) && state.Confirm(8053) == ObsAction.StartStream, "Separate confirmation authorizes once.");
        Check(state.Confirm(8054) is null, "The authorization cannot be reused.");
        Check(!state.Request(ObsAction.StopRecord, 8055), "Recording stop requests confirmation.");
        state.Cancel();
        Check(state.Confirm(8056) is null, "Navigation and cancellation reset the request.");
        Check(state.Request(ObsAction.PauseRecord, 8057), "Pause requires a deliberate click.");
        var notch = new NotchState();
        notch.Notify(NotchNoticeKind.Microphone, "Mic", "Muted", 1, 2000);
        notch.Notify(NotchNoticeKind.Phone, "Phone", "Pairing", 1, 1500);
        Check(notch.Present(100, true).Notice?.Kind == NotchNoticeKind.Phone, "Pairing takes priority.");
        notch.Expanded = true;
        Check(notch.Present(1600, true).Notice is null, "A privacy shortcut does not override an expanded module.");
        notch.FileDrag = true;
        Check(notch.Present(1700, true).Notice is null, "A privacy shortcut does not override a file drop.");
    }

    internal static void Frames()
    {
        Check(FpsProviderSelection.Select(FpsProvider.Automatic, true, true) == FpsProvider.PresentMon, "Prefer current PresentMon data.");
        Check(FpsProviderSelection.Select(FpsProvider.Automatic, false, true) == FpsProvider.Rtss, "Concurrent provider loss uses RTSS.");
        Check(FpsProviderSelection.Select(FpsProvider.Automatic, false, false) is null, "Unknown if neither provider is current.");
        Check(FpsProviderSelection.Select(FpsProvider.PresentMon, false, true) is null
            && FpsProviderSelection.Select(FpsProvider.Rtss, true, false) is null, "Explicit choice never mixes sources.");
        var fields = new Dictionary<long, uint> { [0] = 0x52545353, [4] = 0x20014, [8] = 500, [12] = 64, [16] = 2,
            [64] = 36, [564] = 37, [832] = 1000, [836] = 2000, [840] = 120, [844] = 8300 };
        uint Read(long p) => fields.GetValueOrDefault(p);
        Check(RtssData.Read(Read, 1064, 37, 2350) is { Fps: 120, FrameMilliseconds: 8.3 }, "Correct process and units.");
        Check(RtssData.Read(Read, 1063, 37, 2350) is null && RtssData.Read(Read, 1064, 999, 2350) is null, "Bounded map and strictly matched PID.");
        Check(RtssData.Read(Read, 1064, 37, 6001) is null, "Stale snapshots are unavailable.");
        fields[832] = unchecked(uint.MaxValue - 499);
        fields[836] = 500;
        fields[844] = 0;
        Check(RtssData.Read(Read, 1064, 37, 750) is { Fps: 120, FrameMilliseconds: null }, "Tick rollover and missing frametime.");
        fields[4] = 0x30000;
        Check(RtssData.Read(Read, 1064, 37, 750) is null, "Unknown major version.");
    }

    internal static void Chat()
    {
        Check(LiveChat.ValidTarget(ChatProvider.Twitch, "channel_321") && LiveChat.ValidTarget(ChatProvider.YouTube, "1234567890-"), "Official identifiers.");
        Check(!LiveChat.ValidTarget(ChatProvider.Twitch, "https://example.invalid") && !LiveChat.ValidTarget(ChatProvider.YouTube, "id/params?a"), "No arbitrary URLs.");
        Check(LiveChat.TryLine("Reader\u202e", new string('a', 397) + "🙂ZZZZ", out var line)
            && line.Author == "Reader" && line.Message.EndsWith("🙂Z") && line.Message.Length == 400, "Bounded Unicode and inert text.");
        Check(LiveChat.TryLine("Reader", "<script>https://example.invalid</script>", out line) && line.Message.StartsWith("<script>"), "Text is not interpreted as markup.");
        var ids = new ChatMessageIds();
        Check(ids.Add("first") && !ids.Add("first"), "Duplicate removed.");
        for (int i = 0; i < 250; i++) ids.Add(i.ToString());
        Check(ids.Add("first"), "Deduplication window bounded.");
    }

    internal static void Obs() => RunObs().GetAwaiter().GetResult();

    private static async Task RunObs()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(server => server.Listen(IPAddress.Loopback, 0));
        await using var app = builder.Build();
        app.UseWebSockets();
        app.Run(async context =>
        {
            if (!context.WebSockets.IsWebSocketRequest) { context.Response.StatusCode = 400; return; }
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            var token = context.RequestAborted;
            await Send(socket, new { op = 0, d = new { rpcVersion = 1, authentication = new { salt = "test-salt", challenge = "test-challenge" } } }, token);
            var identify = await Read(socket, token);
            if (ObsClient.Text(identify.GetProperty("d"), "authentication") != ObsClient.Authenticate("demo-fixture", "test-salt", "test-challenge"))
            { await socket.CloseAsync(WebSocketCloseStatus.PolicyViolation, "test failure", token); return; }
            await Send(socket, new { op = 2, d = new { negotiatedRpcVersion = 1 } }, token);
            bool recording = false, muted = false;
            string activeScene = "Neutral";
            while (!token.IsCancellationRequested)
            {
                JsonElement request;
                try { request = await Read(socket, token); }
                catch (Exception ex) when (ex is IOException or WebSocketException or OperationCanceledException) { return; }
                var data = request.GetProperty("d");
                string? type = ObsClient.Text(data, "requestType");
                object values = new object();
                bool result = true;
                switch (type)
                {
                    case "GetRecordStatus": values = new { outputActive = recording, outputPaused = false }; break;
                    case "StartRecord": recording = true; break;
                    case "StopRecord": recording = false; break;
                    case "GetStreamStatus": values = new { outputActive = false }; break;
                    case "GetSceneList": values = new { currentProgramSceneName = activeScene, scenes = new[] { new { sceneName = "Neutral" } } }; break;
                    case "SetCurrentProgramScene": activeScene = data.GetProperty("requestData").GetProperty("sceneName").GetString()!; break;
                    case "GetInputMute": values = new { inputMuted = muted }; break;
                    case "SetInputMute": muted = data.GetProperty("requestData").GetProperty("inputMuted").GetBoolean(); break;
                    default: result = false; break;
                }
                await Send(socket, new { op = 7, d = new { requestType = type, requestId = ObsClient.Text(data, "requestId"),
                    requestStatus = new { result, code = result ? 100 : 600 }, responseData = values } }, token);
            }
        });
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var cancel = deadline.Token;
        await app.StartAsync(cancel);
        int port = new Uri(app.Urls.Single()).Port;
        using (var wrong = new ObsClient())
        {
            try { await wrong.Connect(port, "bad-fixture", cancel); throw new Exception("Wrong authentication accepted."); }
            catch (InvalidDataException) { }
        }
        using (var client = new ObsClient())
        {
            await client.Connect(port, "demo-fixture", cancel);
            Check(!ObsClient.Flag(await client.Record(cancel), "outputActive"), "Connection never starts recording.");
            await client.Run(ObsAction.StartRecord, cancel);
            Check(ObsClient.Flag(await client.Record(cancel), "outputActive"), "Record state.");
            await client.Run(ObsAction.StopRecord, cancel);
            Check(!ObsClient.Flag(await client.Record(cancel), "outputActive"), "Recording ended.");
            Check(!ObsClient.Flag(await client.Stream(cancel), "outputActive"), "Streaming remains inactive.");
            await client.SetScene("Fixture", cancel);
            Check(ObsClient.Text(await client.Scenes(cancel), "currentProgramSceneName") == "Fixture", "Allowlisted scene change.");
            await client.SetMute("Fixture audio", true, cancel);
            Check(ObsClient.Flag(await client.InputMute("Fixture audio", cancel), "inputMuted"), "Real WebSocket audio request.");
            try { await client.Replay(cancel); throw new Exception("Protocol refusal not surfaced."); }
            catch (ObsRejectedException) { }
        }
        await app.StopAsync(cancel);
    }

    private static async Task<JsonElement> Read(WebSocket socket, CancellationToken token)
    {
        var bytes = new byte[16384];
        var message = await socket.ReceiveAsync(bytes.AsMemory(), token);
        if (!message.EndOfMessage || message.MessageType != WebSocketMessageType.Text) throw new InvalidDataException();
        return JsonSerializer.Deserialize<JsonElement>(bytes.AsSpan(0, message.Count));
    }

    private static Task Send(WebSocket socket, object value, CancellationToken token) =>
        socket.SendAsync(new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(value)), WebSocketMessageType.Text, true, token);

    private static void Check(bool success, string scenario)
    { if (!success) throw new InvalidOperationException(scenario); }
}
