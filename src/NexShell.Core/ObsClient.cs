using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NexShell.Core;

public sealed class ObsClient : IDisposable
{
    private readonly ClientWebSocket _socket = new();
    private readonly SemaphoreSlim _serial = new(1, 1);

    public static string Authenticate(string password, string salt, string challenge)
    {
        static string Hash(string value) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
        return Hash(Hash(password + salt) + challenge);
    }

    public async Task Connect(int port, string password, CancellationToken token)
    {
        _socket.Options.Proxy = null;
        _socket.Options.CollectHttpResponseDetails = true;
        await _socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/"), token).ConfigureAwait(false);
        if (_socket.HttpStatusCode != HttpStatusCode.SwitchingProtocols)
            throw new InvalidDataException("OBS upgrade required.");
        var greeting = await Receive(token).ConfigureAwait(false);
        if (Number(greeting, "op") != 0 || !greeting.TryGetProperty("d", out var hello)
            || Number(hello, "rpcVersion") < 1)
            throw new InvalidDataException("OBS protocol version unavailable.");
        if (!hello.TryGetProperty("authentication", out var auth)
            || Text(auth, "salt") is not { Length: > 0 and <= 256 } salt
            || Text(auth, "challenge") is not { Length: > 0 and <= 256 } challenge)
            throw new InvalidDataException("OBS authentication must be enabled.");
        await Send(new { op = 1, d = new { rpcVersion = 1, authentication = Authenticate(password, salt, challenge), eventSubscriptions = 0 } }, token).ConfigureAwait(false);
        var identified = await Receive(token).ConfigureAwait(false);
        if (Number(identified, "op") != 2 || !identified.TryGetProperty("d", out var ready)
            || Number(ready, "negotiatedRpcVersion") != 1)
            throw new InvalidDataException("OBS authentication failed.");
    }

    private static string RequestName(ObsAction action) => action switch
    {
        ObsAction.StartRecord => "StartRecord", ObsAction.StopRecord => "StopRecord",
        ObsAction.PauseRecord => "PauseRecord", ObsAction.ResumeRecord => "ResumeRecord",
        ObsAction.StartStream => "StartStream", ObsAction.StopStream => "StopStream",
        ObsAction.StartReplay => "StartReplayBuffer", ObsAction.StopReplay => "StopReplayBuffer",
        ObsAction.SaveReplay => "SaveReplayBuffer", _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    public Task<JsonElement> Run(ObsAction action, CancellationToken token) => Request(RequestName(action), null, token);
    public Task<JsonElement> Record(CancellationToken token) => Request("GetRecordStatus", null, token);
    public Task<JsonElement> Stream(CancellationToken token) => Request("GetStreamStatus", null, token);
    public Task<JsonElement> Replay(CancellationToken token) => Request("GetReplayBufferStatus", null, token);
    public Task<JsonElement> Stats(CancellationToken token) => Request("GetStats", null, token);
    public Task<JsonElement> Scenes(CancellationToken token) => Request("GetSceneList", null, token);
    public Task<JsonElement> Inputs(CancellationToken token) => Request("GetInputList", null, token);
    public Task<JsonElement> InputMute(string name, CancellationToken token) => Request("GetInputMute", new { inputName = ValidName(name) }, token);
    public Task<JsonElement> SetMute(string name, bool mute, CancellationToken token) =>
        Request("SetInputMute", new { inputName = ValidName(name), inputMuted = mute }, token);
    public Task<JsonElement> SetScene(string name, CancellationToken token) =>
        Request("SetCurrentProgramScene", new { sceneName = ValidName(name) }, token);

    private static string ValidName(string name) => name is { Length: > 0 and <= 256 } ? name : throw new ArgumentException("Invalid OBS name.");

    private async Task<JsonElement> Request(string name, object? arguments, CancellationToken token)
    {
        await _serial.WaitAsync(token).ConfigureAwait(false);
        try
        {
            string id = Guid.NewGuid().ToString("N");
            await Send(new { op = 6, d = new { requestType = name, requestId = id, requestData = arguments ?? new object() } }, token).ConfigureAwait(false);
            var message = await Receive(token).ConfigureAwait(false);
            if (Number(message, "op") != 7 || !message.TryGetProperty("d", out var data)
                || Text(data, "requestId") != id || Text(data, "requestType") != name
                || !data.TryGetProperty("requestStatus", out var status))
                throw new InvalidDataException("Unexpected OBS reply.");
            if (!Flag(status, "result")) throw new ObsRejectedException();
            return data.TryGetProperty("responseData", out var result) && result.ValueKind == JsonValueKind.Object ? result : default;
        }
        finally { _serial.Release(); }
    }

    private Task Send(object message, CancellationToken token) =>
        _socket.SendAsync(new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(message)), WebSocketMessageType.Text, true, token);

    private async Task<JsonElement> Receive(CancellationToken token)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        while (true)
        {
            var part = await _socket.ReceiveAsync(chunk.AsMemory(), token).ConfigureAwait(false);
            if (part.MessageType != WebSocketMessageType.Text || buffer.Length + part.Count > 256 * 1024)
                throw new InvalidDataException("Invalid OBS message.");
            buffer.Write(chunk, 0, part.Count);
            if (!part.EndOfMessage) continue;
            return JsonSerializer.Deserialize<JsonElement>(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), new JsonSerializerOptions { MaxDepth = 32 });
        }
    }

    public static string? Text(JsonElement json, string key) => json.ValueKind == JsonValueKind.Object
        && json.TryGetProperty(key, out var item) && item.ValueKind == JsonValueKind.String ? item.GetString() : null;

    public static double? Number(JsonElement json, string key) => json.ValueKind == JsonValueKind.Object
        && json.TryGetProperty(key, out var item) && item.ValueKind == JsonValueKind.Number && item.TryGetDouble(out var value)
        && double.IsFinite(value) && value >= 0 ? value : null;

    public static bool Flag(JsonElement json, string key) => json.ValueKind == JsonValueKind.Object
        && json.TryGetProperty(key, out var item) && item.ValueKind == JsonValueKind.True;

    public static string[] Names(JsonElement json, string collection, string key) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(collection, out var values) && values.ValueKind == JsonValueKind.Array
        ? values.EnumerateArray().Take(128).Select(x => Text(x, key)).OfType<string>()
            .Where(x => x.Length is > 0 and <= 256).Distinct(StringComparer.Ordinal).ToArray() : [];

    public void Dispose() => _socket.Dispose();
}

public sealed class ObsRejectedException : Exception;
