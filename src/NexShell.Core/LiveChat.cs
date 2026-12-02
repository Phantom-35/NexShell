using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace NexShell.Core;

public enum ChatProvider { Twitch, YouTube }
public sealed record ChatLine(string Author, string Message);

public static class LiveChat
{
    private static readonly Uri TwitchValidate = new("https://id.twitch.tv/oauth2/validate");
    private static readonly Uri TwitchSubscriptions = new("https://api.twitch.tv/helix/eventsub/subscriptions");
    private static readonly Uri TwitchSocket = new("wss://eventsub.wss.twitch.tv/ws");
    private const int MessageLimit = 1024 * 1024;

    public static bool ValidTarget(ChatProvider provider, string target) =>
        provider switch
        {
            ChatProvider.Twitch => target.Length is >= 1 and <= 25 && target.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'),
            ChatProvider.YouTube => target.Length == 11 && target.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-'),
            _ => false
        };

    public static bool TryLine(string? author, string? content, out ChatLine line)
    {
        line = new(Clean(author, 60), Clean(content, 400));
        return line.Author.Length > 0 && line.Message.Length > 0;
    }

    private static string Clean(string? input, int limit)
    {
        if (input is null) return "";
        var text = new StringBuilder(limit);
        foreach (Rune rune in input.EnumerateRunes())
        {
            if (text.Length + rune.Utf16SequenceLength > limit) break;
            if (rune.Value is '\n' or '\r' or '\t') text.Append(' ');
            else if (!Rune.IsControl(rune) && rune.Value is not (>= 0x202a and <= 0x202e or >= 0x2066 and <= 0x2069))
                text.Append(rune.ToString());
        }
        return text.ToString().Trim();
    }

    public static async Task Read(ChatProvider provider, string target, string accessToken, Action connected, Action<ChatLine> add, CancellationToken token)
    {
        if (!ValidTarget(provider, target) || accessToken.Length is < 8 or > 2048 || accessToken.Any(c => c <= 32 || c >= 127))
            throw new InvalidDataException("Chat configuration invalid.");
        using var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
        { Timeout = TimeSpan.FromSeconds(10) };
        if (provider == ChatProvider.Twitch) await Twitch(http, target, accessToken, connected, add, token).ConfigureAwait(false);
        else await YouTube(http, target, accessToken, connected, add, token).ConfigureAwait(false);
    }

    private static JsonElement Child(JsonElement item, string key) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(key, out var value) ? value : default;

    private static IEnumerable<JsonElement> Items(JsonElement item, string key)
    {
        var list = Child(item, key);
        return list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().Take(200) : [];
    }

    private static async Task Twitch(HttpClient http, string channel, string credential, Action connected, Action<ChatLine> add, CancellationToken token)
    {
        var identity = await Get(http, TwitchValidate, credential, null, null, token).ConfigureAwait(false);
        string? client = ObsClient.Text(identity, "client_id"), user = ObsClient.Text(identity, "user_id");
        if (client is not { Length: > 0 and <= 100 } || user is not { Length: > 0 and <= 50 }
            || !Items(identity, "scopes").Any(v => v.ValueKind == JsonValueKind.String && v.GetString() == "user:read:chat"))
            throw new InvalidDataException("Missing Twitch chat authorization.");
        var lookup = await Get(http, new Uri("https://api.twitch.tv/helix/users?login=" + Uri.EscapeDataString(channel)), credential, client, null, token).ConfigureAwait(false);
        string? broadcaster = ObsClient.Text(Items(lookup, "data").FirstOrDefault(), "id");
        if (broadcaster is not { Length: > 0 and <= 50 }) throw new InvalidDataException("Twitch channel unavailable.");

        using var socket = new ClientWebSocket();
        using (var setup = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            setup.CancelAfter(TimeSpan.FromSeconds(15));
            await socket.ConnectAsync(TwitchSocket, setup.Token).ConfigureAwait(false);
        }
        var greeting = await Receive(socket, token).ConfigureAwait(false);
        if (ObsClient.Text(Child(greeting, "metadata"), "message_type") != "session_welcome"
            || ObsClient.Text(Child(Child(greeting, "payload"), "session"), "id") is not { Length: > 0 and <= 256 } session)
            throw new InvalidDataException("Missing Twitch session.");
        var body = new { type = "channel.chat.message", version = "1",
            condition = new { broadcaster_user_id = broadcaster, user_id = user }, transport = new { method = "websocket", session_id = session } };
        _ = await Get(http, TwitchSubscriptions, credential, client, body, token).ConfigureAwait(false);
        connected();
        long started = Environment.TickCount64;
        long lifetime = (long)Math.Clamp(ObsClient.Number(identity, "expires_in") ?? 600, 1, 3590) * 1000;
        var seen = new ChatMessageIds();
        while (Environment.TickCount64 - started < lifetime)
        {
            var item = await Receive(socket, token).ConfigureAwait(false);
            if (Environment.TickCount64 - started >= lifetime) break;
            var metadata = Child(item, "metadata");
            var type = ObsClient.Text(metadata, "message_type");
            if (type == "revocation") throw new ChatAuthorizationException();
            if (type == "session_reconnect") return;
            if (type != "notification" || ObsClient.Text(metadata, "subscription_type") != "channel.chat.message") continue;
            var evt = Child(Child(item, "payload"), "event");
            if (ObsClient.Text(evt, "broadcaster_user_id") == broadcaster
                && seen.Add(ObsClient.Text(metadata, "message_id"))
                && TryLine(ObsClient.Text(evt, "chatter_user_name"), ObsClient.Text(Child(evt, "message"), "text"), out var line))
                add(line);
        }
        throw new ChatAuthorizationException();
    }

    private static async Task<JsonElement> Receive(ClientWebSocket socket, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        while (true)
        {
            var next = await socket.ReceiveAsync(chunk.AsMemory(), timeout.Token).ConfigureAwait(false);
            if (next.MessageType != WebSocketMessageType.Text || buffer.Length + next.Count > MessageLimit)
                throw new InvalidDataException("Invalid chat message.");
            buffer.Write(chunk, 0, next.Count);
            if (next.EndOfMessage)
                return JsonSerializer.Deserialize<JsonElement>(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), new JsonSerializerOptions { MaxDepth = 32 });
        }
    }

    private static async Task YouTube(HttpClient http, string video, string credential, Action connected, Action<ChatLine> add, CancellationToken token)
    {
        const string api = "https://www.googleapis.com/youtube/v3/";
        var details = await Get(http, new Uri(api + "videos?part=liveStreamingDetails&id=" + Uri.EscapeDataString(video)), credential, null, null, token).ConfigureAwait(false);
        var chat = ObsClient.Text(Child(Items(details, "items").FirstOrDefault(), "liveStreamingDetails"), "activeLiveChatId");
        if (chat is not { Length: > 0 and <= 512 }) throw new InvalidDataException("YouTube live chat unavailable.");
        string endpoint = api + "liveChat/messages?part=snippet,authorDetails&maxResults=200&liveChatId=" + Uri.EscapeDataString(chat);
        string? page = null;
        var seen = new ChatMessageIds();
        for (int request = 0; request < 300; request++)
        {
            var uri = new Uri(page is null ? endpoint : endpoint + "&pageToken=" + Uri.EscapeDataString(page));
            var body = await Get(http, uri, credential, null, null, token).ConfigureAwait(false);
            if (request == 0) connected();
            foreach (var item in Items(body, "items"))
            {
                var snippet = Child(item, "snippet");
                if (ObsClient.Text(snippet, "type") == "textMessageEvent" && seen.Add(ObsClient.Text(item, "id"))
                    && TryLine(ObsClient.Text(Child(item, "authorDetails"), "displayName"), ObsClient.Text(snippet, "displayMessage"), out var line))
                    add(line);
            }
            if (ObsClient.Text(body, "offlineAt") is not null) return;
            page = ObsClient.Text(body, "nextPageToken");
            if (page is not { Length: > 0 and <= 1024 }) return;
            var delay = ObsClient.Number(body, "pollingIntervalMillis") ?? 12000;
            if (delay > 300_000) return;
            await Task.Delay(TimeSpan.FromMilliseconds(Math.Max(10000, delay)), token).ConfigureAwait(false);
        }
    }

    private static async Task<JsonElement> Get(HttpClient http, Uri endpoint, string credential, string? client, object? body, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        using var request = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credential);
        if (client is not null) request.Headers.Add("Client-Id", client);
        if (body is not null) request.Content = JsonContent.Create(body);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) throw new ChatAuthorizationException();
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > MessageLimit) throw new InvalidDataException("Chat response too large.");
        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int n;
        while ((n = await stream.ReadAsync(chunk, timeout.Token).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + n > MessageLimit) throw new InvalidDataException("Chat response too large.");
            buffer.Write(chunk, 0, n);
        }
        return JsonSerializer.Deserialize<JsonElement>(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), new JsonSerializerOptions { MaxDepth = 32 });
    }
}

public sealed class ChatAuthorizationException : Exception;

public sealed class ChatMessageIds
{
    private readonly Queue<string> _order = new();
    private readonly HashSet<string> _ids = new(StringComparer.Ordinal);

    public bool Add(string? key)
    {
        if (key is not { Length: > 0 and <= 256 } || !_ids.Add(key)) return false;
        _order.Enqueue(key);
        if (_order.Count > 250) _ids.Remove(_order.Dequeue());
        return true;
    }
}
