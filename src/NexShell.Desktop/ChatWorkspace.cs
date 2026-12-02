using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Channels;
using System.Windows.Threading;
using NexShell.Core;

namespace NexShell.Desktop;

internal sealed class ChatWorkspace(Dispatcher dispatcher) : IDisposable
{
    private readonly Dictionary<ChatProvider, (string Target, string Credential)> _access = [];
    private CancellationTokenSource? _run;
    private Channel<ChatLine>? _messages;
    public string State { get; private set; } = "Chat getrennt";
    public bool Active => _run is not null;
    public event Action? Changed;

    public void Configure(ChatProvider provider, string target, string credential)
    {
        Stop();
        _access.Remove(provider);
        if (credential.Length > 0 && LiveChat.ValidTarget(provider, target))
            _access[provider] = (target, credential);
        else if (credential.Length > 0) State = "Kanalname oder Video-ID ist ungültig";
        Changed?.Invoke();
    }

    public async Task Start(ChatProvider provider)
    {
        Stop();
        if (!_access.TryGetValue(provider, out var access))
        {
            State = "Autorisierung und Ziel in den Einstellungen eingeben";
            Changed?.Invoke();
            return;
        }

        var owner = new CancellationTokenSource();
        _run = owner;
        var channel = Channel.CreateBounded<ChatLine>(new BoundedChannelOptions(96)
        { SingleReader = true, SingleWriter = true, FullMode = BoundedChannelFullMode.DropOldest });
        _messages = channel;
        State = "Chat verbindet";
        Changed?.Invoke();
        try
        {
            await LiveChat.Read(provider, access.Target, access.Credential,
                () => _ = dispatcher.BeginInvoke(() =>
                {
                    if (_run == owner) { State = "Chat verbunden"; Changed?.Invoke(); }
                }), line => channel.Writer.TryWrite(line), owner.Token);
            if (_run == owner) State = "Chat getrennt";
        }
        catch (OperationCanceledException) when (owner.IsCancellationRequested) { }
        catch (ChatAuthorizationException)
        {
            if (_run == owner)
            {
                _access.Remove(provider);
                State = "Chat-Zugriff abgelaufen oder nicht erlaubt";
            }
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException or WebSocketException or JsonException or OperationCanceledException or ArgumentException)
        { if (_run == owner) State = "Chat nicht erreichbar oder deaktiviert"; }
        finally
        {
            if (_run == owner)
            {
                _run = null;
                _messages = null;
                Changed?.Invoke();
            }
            owner.Dispose();
        }
    }

    public ChatLine[] Drain()
    {
        if (_messages is not { } messages) return [];
        var batch = new List<ChatLine>(24);
        while (batch.Count < 24 && messages.Reader.TryRead(out var line)) batch.Add(line);
        return batch.ToArray();
    }

    public void Forget(ChatProvider provider)
    {
        _access.Remove(provider);
        Stop();
    }

    public void Stop()
    {
        _run?.Cancel();
        _run = null;
        _messages = null;
        State = "Chat getrennt";
        Changed?.Invoke();
    }

    public void Dispose()
    {
        Stop();
        _access.Clear();
    }
}
