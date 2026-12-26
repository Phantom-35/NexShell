using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using NexShell.Core;

namespace NexShell.Phone;

// The trackpad keeps one connection open, so that movement never waits for the answer to the step before.
public sealed partial class PhoneServer
{
    private sealed record PadFrame(long S, string? K, string? A, double X, double Y);
    private const int PadMessage = 512, PadRate = 240;
    private CancellationTokenSource? _padLink;
    private int _padGreeting;

    private async Task PadChannel(HttpContext context, IPAddress address, string? cookie)
    {
        // Anyone nearby may knock in the home network; only a few may wait at the door at once.
        if (Interlocked.Increment(ref _padGreeting) > 4)
        {
            Interlocked.Decrement(ref _padGreeting);
            Fail(context, 429);
            return;
        }
        bool greeting = true;
        using var link = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        try
        {
            byte[]? key = null;
            if (_sealed) lock (_keyGate) key = _key;
            if (_sealed && key is null) { Fail(context, 403); return; }
            using var cipher = key is null ? null : new ChaCha20Poly1305(key);
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            // Every sealed frame is bound to this value. A recording of another connection does not open.
            var challenge = RandomNumberGenerator.GetBytes(PhoneSeal.Name);
            await socket.SendAsync(challenge, WebSocketMessageType.Binary, true, link.Token);
            link.CancelAfter(TimeSpan.FromSeconds(5));

            var buffer = new byte[PadMessage];
            string? session = cookie;
            long last = 0, window = 0;
            int count = 0;
            bool Can() => Volatile.Read(ref _closed) == 0 && !link.IsCancellationRequested && _inSubnet(address)
                && Pairing.Authorize(session, PhonePermission.Trackpad) is not null;

            while (true)
            {
                var received = await socket.ReceiveAsync(buffer.AsMemory(), link.Token);
                if (received.MessageType == WebSocketMessageType.Close) return;
                if (!received.EndOfMessage || received.MessageType != WebSocketMessageType.Binary) break;
                byte[] plain;
                if (cipher is null) plain = buffer[..received.Count];
                else if (PhoneSeal.Open(cipher, buffer.AsSpan(0, received.Count), PhoneSeal.ToComputer, challenge) is { } opened) plain = opened;
                else break;
                var frame = JsonSerializer.Deserialize<PadFrame>(plain, Web);
                // A frame counts once and only in the order in which it was sent.
                if (frame is null || frame.S <= last) break;
                last = frame.S;
                if (_sealed) session ??= frame.K;
                if (!Can()) break;
                long second = Environment.TickCount64 / 1000;
                if (second != window) (window, count) = (second, 0);
                if (++count > PadRate) break;
                if (greeting)
                {
                    greeting = false;
                    Interlocked.Decrement(ref _padGreeting);
                    link.CancelAfter(Timeout.InfiniteTimeSpan);
                    // Only a phone that proved its session replaces the connection before it.
                    var before = Interlocked.Exchange(ref _padLink, link);
                    if (before is not null) Cancel(before);
                    _pad.Release();
                }
                var command = new PhoneCommand(frame.A, frame.X, frame.Y);
                if (command.Action != "ping")
                {
                    if (!Valid(PhonePermission.Trackpad, command)) break;
                    await _pad.Apply(command, Can);
                }
                var answer = JsonSerializer.SerializeToUtf8Bytes(new { s = last }, Web);
                await socket.SendAsync(cipher is null ? answer : PhoneSeal.Close(cipher, answer, PhoneSeal.ToPhone, challenge),
                    WebSocketMessageType.Binary, true, link.Token);
            }
            await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation, null, link.Token);
        }
        catch (Exception ex) when (ex is WebSocketException or JsonException or IOException or OperationCanceledException) { }
        finally
        {
            if (greeting) Interlocked.Decrement(ref _padGreeting);
            // The button of a replaced connection was already released by its successor.
            else if (Interlocked.CompareExchange(ref _padLink, null, link) == link) _pad.Release();
        }
    }

    private void DropPad()
    {
        if (Interlocked.Exchange(ref _padLink, null) is { } link) Cancel(link);
        _pad.Release();
    }

    private static void Cancel(CancellationTokenSource link)
    {
        try { link.Cancel(); }
        catch (ObjectDisposedException) { }
    }
}
