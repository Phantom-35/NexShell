using System.IO;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal sealed class PrivacyWorkspace(Dispatcher dispatcher, string profile) : IDisposable
{
    public ChatWorkspace Chat { get; } = new(dispatcher);
    private SystemAudio? _input;
    private ObsClient? _obs;
    private CancellationTokenSource? _connection;
    private readonly string _passwordPath = Path.Combine(profile, "obs-auth.dat");
    private bool _visible;
    private bool _disposed;
    public PrivacyOptions Options { get; private set; } = new();
    public MicrophoneState Mic { get; private set; }
    public bool Connected { get; private set; }
    public bool Opening => _connection is not null && !Connected;
    public JsonElement Record { get; private set; }
    public JsonElement Stream { get; private set; }
    public JsonElement Replay { get; private set; }
    public JsonElement Stats { get; private set; }
    public string? Scene { get; private set; }
    public string[] Scenes { get; private set; } = [];
    public string[] Inputs { get; private set; } = [];
    public string? SelectedInput { get; private set; }
    public bool? InputIsMuted { get; private set; }
    public string? Error { get; private set; }
    public bool Recording => ObsClient.Flag(Record, "outputActive");
    public bool Streaming => ObsClient.Flag(Stream, "outputActive");
    public bool Paused => ObsClient.Flag(Record, "outputPaused");
    public bool Replaying => ObsClient.Flag(Replay, "outputActive");
    public bool Enabled => Options.Microphone || Options.Indicators || Options.Camera || Options.Obs || Options.Twitch || Options.YouTube;
    public bool StatusVisible => Recording || Streaming || Options.Microphone && Options.Indicators && Mic == MicrophoneState.Muted;
    public event Action? Changed;
    public event Action? CameraStop;
    public event Action? MicInvoked;
    public void StopPreview() => CameraStop?.Invoke();

    private void Queue(Action action)
    {
        if (!dispatcher.HasShutdownStarted) _ = dispatcher.BeginInvoke(() => { if (!_disposed) action(); });
    }

    public void Update(PrivacyOptions settings)
    {
        if (settings == Options) return;
        var last = Options;
        Options = settings;
        if (!settings.Twitch && last.Twitch) Chat.Forget(ChatProvider.Twitch);
        if (!settings.YouTube && last.YouTube) Chat.Forget(ChatProvider.YouTube);
        if (!settings.Camera && last.Camera) CameraStop?.Invoke();
        if (!settings.Obs || last.ObsPort != settings.ObsPort) Disconnect();
        if (!settings.Microphone)
        {
            _input?.Dispose();
            _input = null;
            Mic = MicrophoneState.Unknown;
        }
        else if (_input is null)
        {
            try
            {
                _input = new(() => Queue(BindMic), () => Queue(RefreshMic), capture: true);
                BindMic();
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidCastException) { Mic = MicrophoneState.Unknown; }
        }
        Changed?.Invoke();
    }

    private void BindMic() { _input?.Rebind(); RefreshMic(); }
    private void RefreshMic()
    {
        var state = _input?.CaptureState() ?? MicrophoneState.Unknown;
        if (state == Mic) return;
        Mic = state;
        Changed?.Invoke();
    }

    public void ToggleMic()
    {
        if (!Options.Microphone) return;
        BindMic();
        if (Mic is MicrophoneState.Muted or MicrophoneState.Unmuted) _input?.SetMuted(Mic != MicrophoneState.Muted);
        RefreshMic();
        MicInvoked?.Invoke();
    }

    public void PanelVisible(bool visible) => _visible = visible;

    public void SavePassword(string password)
    {
        Disconnect();
        try
        {
            if (password.Length == 0) File.Delete(_passwordPath);
            else if (password.Length <= 512)
            {
                Directory.CreateDirectory(profile);
                var clear = Encoding.UTF8.GetBytes(password);
                try
                {
                    var protectedBytes = UserDataProtection.Protect(clear);
                    var staged = _passwordPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        using (var file = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        { file.Write(protectedBytes); file.Flush(flushToDisk: true); }
                        File.Move(staged, _passwordPath, overwrite: true);
                    }
                    finally { File.Delete(staged); }
                }
                finally { CryptographicOperations.ZeroMemory(clear); }
            }
            Error = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        { Error = "OBS-Zugangsdaten konnten nicht gespeichert werden"; }
        Changed?.Invoke();
    }

    private string? Password()
    {
        if (!File.Exists(_passwordPath)) return null;
        using var file = new FileStream(_passwordPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (file.Length is < 1 or > 8192) return null;
        var protectedBytes = new byte[(int)file.Length];
        file.ReadExactly(protectedBytes);
        var bytes = UserDataProtection.Unprotect(protectedBytes);
        try { return bytes.Length <= 2048 ? Encoding.UTF8.GetString(bytes) : null; }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    public async Task Connect()
    {
        if (!Options.Obs || _connection is not null) return;
        var owner = new CancellationTokenSource();
        var token = owner.Token;
        _connection = owner;
        Error = null;
        Changed?.Invoke();
        using var client = new ObsClient();
        try
        {
            if (Password() is not { Length: > 0 } password)
            {
                Error = "OBS-Passwort in den Einstellungen speichern";
                return;
            }
            using (var timeout = Deadline(token))
                await client.Connect(Options.ObsPort, password, timeout.Token);
            if (token.IsCancellationRequested) return;
            _obs = client;
            Connected = true;
            Changed?.Invoke();
            int refresh = 0;
            while (!token.IsCancellationRequested)
            {
                using var timeout = Deadline(token);
                var record = await client.Record(timeout.Token);
                var stream = await client.Stream(timeout.Token);
                var replay = await Optional(client.Replay, timeout.Token);
                var stats = _visible ? await Optional(client.Stats, timeout.Token) : default;
                JsonElement scenes = default, inputs = default;
                if (_visible && refresh++ % 3 == 0)
                {
                    scenes = await Optional(client.Scenes, timeout.Token);
                    inputs = await Optional(client.Inputs, timeout.Token);
                }
                string? selected = SelectedInput;
                var input = _visible && selected is not null
                    ? await Optional(t => client.InputMute(selected, t), timeout.Token) : default;
                if (_connection != owner) return;
                (Record, Stream, Replay, Stats) = (record, stream, replay, stats);
                if (scenes.ValueKind == JsonValueKind.Object)
                {
                    Scene = ObsClient.Text(scenes, "currentProgramSceneName");
                    Scenes = ObsClient.Names(scenes, "scenes", "sceneName");
                }
                if (inputs.ValueKind == JsonValueKind.Object)
                    Inputs = ObsClient.Names(inputs, "inputs", "inputName");
                if (SelectedInput == selected)
                    InputIsMuted = input.ValueKind == JsonValueKind.Object
                        && input.TryGetProperty("inputMuted", out var mute) && mute.ValueKind is JsonValueKind.True or JsonValueKind.False
                        ? mute.GetBoolean() : null;
                Changed?.Invoke();
                await Task.Delay(TimeSpan.FromSeconds(_visible ? 2 : 3), token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (Known(ex))
        { if (_connection == owner) Error = "OBS nicht erreichbar oder Anmeldung fehlgeschlagen"; }
        finally
        {
            if (_connection == owner) ClearConnection();
            owner.Dispose();
        }
    }

    public void SelectInput(string? name)
    {
        if (SelectedInput == name || name is not null && !Inputs.Contains(name, StringComparer.Ordinal)) return;
        SelectedInput = name;
        InputIsMuted = null;
        Changed?.Invoke();
    }

    public Task Run(ObsAction action) => Command((client, token) => client.Run(action, token));

    public Task SetScene(string scene) => Scenes.Contains(scene, StringComparer.Ordinal)
        ? Command((client, token) => client.SetScene(scene, token)) : Task.CompletedTask;

    public Task SetInputMute() => SelectedInput is { } input && InputIsMuted is bool muted
        && Inputs.Contains(input, StringComparer.Ordinal)
        ? Command((client, token) => client.SetMute(input, !muted, token)) : Task.CompletedTask;

    private bool _commanding;

    private async Task Command(Func<ObsClient, CancellationToken, Task<JsonElement>> action)
    {
        var client = _obs;
        var owner = _connection;
        // OBS refuses the second half of a double click, and the refusal would stay on display.
        if (_commanding || !_visible || client is null || owner is null) return;
        _commanding = true;
        try
        {
            using var timeout = Deadline(owner.Token);
            await action(client, timeout.Token);
            if (_connection == owner) Error = null;
        }
        catch (ObsRejectedException) { if (_connection == owner) Error = "OBS hat die Aktion abgelehnt"; }
        catch (OperationCanceledException) when (_connection != owner) { }
        catch (Exception ex) when (Known(ex))
        {
            if (_connection == owner)
            {
                Error = "OBS-Verbindung wurde getrennt";
                Disconnect();
            }
        }
        finally { _commanding = false; }
        Changed?.Invoke();
    }

    private static async Task<JsonElement> Optional(Func<CancellationToken, Task<JsonElement>> query, CancellationToken token)
    {
        try { return await query(token); }
        catch (ObsRejectedException) { return default; }
    }

    private static CancellationTokenSource Deadline(CancellationToken token)
    {
        var result = CancellationTokenSource.CreateLinkedTokenSource(token);
        result.CancelAfter(TimeSpan.FromSeconds(4));
        return result;
    }

    private static bool Known(Exception ex) => ex is IOException or JsonException or WebSocketException or UnauthorizedAccessException
        or CryptographicException or OperationCanceledException or InvalidOperationException or ObsRejectedException;

    public void Disconnect()
    {
        _connection?.Cancel();
        _obs?.Dispose();
        ClearConnection();
    }

    private void ClearConnection()
    {
        _connection = null;
        _obs = null;
        Connected = false;
        Record = Stream = Replay = Stats = default;
        Scene = SelectedInput = null;
        Scenes = Inputs = [];
        InputIsMuted = null;
        Changed?.Invoke();
    }

    public void Dispose()
    {
        _disposed = true;
        CameraStop?.Invoke();
        Chat.Dispose();
        Disconnect();
        _input?.Dispose();
        _input = null;
    }
}
