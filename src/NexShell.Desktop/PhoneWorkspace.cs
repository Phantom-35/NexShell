using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Windows.Threading;
using Microsoft.Win32;
using NexShell.Core;
using NexShell.Phone;
using NexShell.Windows;

namespace NexShell.Desktop;

internal sealed class PhoneWorkspace : IPhoneControls, IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly string _profile;
    private readonly string _staging;
    private readonly ProductivityWorkspace _productivity;
    private readonly Func<NotchWorkspace?> _notch;
    private readonly DispatcherTimer _pulse = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(450) };
    private CancellationTokenSource? _startup;
    private CancellationTokenSource? _commands;
    private PhoneServer? _server;
    private PhoneLan? _network;
    private PhoneTunnel? _tunnel;
    private Task _stopping = Task.CompletedTask;
    private long _sinceNetworkCheck;
    private bool _readingNetwork;
    private int _lanAllowed;
    private bool _watching;
    private bool _ended;
    private (nint Handle, uint Process)? _slides;
    private bool _prepared;
    private bool _home;
    // Tests stay on this PC, so that Windows never asks for its firewall.
    internal static string? LoopbackName;
    // Tests receive pointer commands here, so that the real mouse stays where it is.
    internal static Func<PhoneCommand, bool>? TestPointer;

    public PhoneOptions Options { get; private set; } = new();
    public bool Enabled { get; private set; }
    public bool Starting => _startup is not null;
    public bool Running => _server is not null;
    public string? Status { get; private set; }
    /// <summary>One step that solves what the status describes.</summary>
    public (string Label, Action Run, Action? Retry)? Help { get; private set; }
    /// <summary>For the road: the phone reaches the PC from anywhere through the user's Tailscale account.</summary>
    public bool CanTravel => PhoneTunnel.Installed && !Own(Options);
    /// <summary>The phone has to be in the same network as this PC.</summary>
    public bool AtHome => _home;
    public PairOffer? Offer => _server?.Pairing.Offer;
    public PhoneRequest? Pending => _server?.Pairing.Pending;
    public PhoneDevice? Device => _server?.Pairing.Device;
    public bool InputArmed => Device is { } device && (device.Permissions & (PhonePermission.Media | PhonePermission.Trackpad | PhonePermission.Slides)) != 0;
    public PhoneTransfer[] Items => _server?.Transfers.Items ?? [];
    public string? PairUri => Offer is not null && _server is { } server ? server.PairLink : null;
    public bool Pairing => Starting || Offer is not null || Pending is not null || _server is not null && Device is null && Status == "Bestätigung gesendet";
    public event Action? Changed;
    public event Action? RequestArrived;

    public PhoneWorkspace(Dispatcher dispatcher, string profile, ProductivityWorkspace productivity, Func<NotchWorkspace?> notch)
    {
        _dispatcher = dispatcher;
        _profile = profile;
        _staging = Path.Combine(profile, "phone-staging");
        _productivity = productivity;
        _notch = notch;
        _pulse.Tick += (_, _) => Pulse();
    }

    public void Update(PhoneOptions settings, bool island)
    {
        bool enabled = island && settings.Enabled;
        if (Options == settings && enabled == Enabled) return;
        Options = settings;
        Enabled = enabled;
        if (_server is not null || Starting) Stop("Verbindung durch Einstellungen beendet");
        Changed?.Invoke();
    }

    private static bool Own(PhoneOptions options) => options is { Address: not null, Host: not null, Certificate: not null };

    public void StartPair() => StartPair(false);

    public async void StartPair(bool travel)
    {
        if (_ended || !Enabled || Starting || Device is not null) return;
        if (!_stopping.IsCompleted)
        {
            // The connection before is still closing. The request waits for it instead of getting lost.
            await Task.WhenAny(_stopping, Task.Delay(8000));
            if (_ended || !Enabled || Starting || !_stopping.IsCompleted || Device is not null) return;
        }
        if (_server is not null)
        {
            _server.BeginPairing();
            Status = null;
            Changed?.Invoke();
            return;
        }
        var config = Options;
        bool own = Own(config);
        using var start = new CancellationTokenSource(TimeSpan.FromSeconds(own ? 10 : 20));
        _startup = start;
        Status = null;
        Help = null;
        Changed?.Invoke();
        PhoneServer? candidate = null;
        X509Certificate2? certificate = null;
        try
        {
            if (!PhoneInput.SafeDesktop()) { Feedback("Nur am entsperrten lokalen Windows-Desktop verfügbar."); return; }
            if (!own)
            {
                if (travel) await Share(config, start);
                else await OpenHome(config, start);
                return;
            }
            var (address, host, fingerprint) = (config.Address!, config.Host!, config.Certificate!);
            var network = await Task.Run(() => PhoneNetworks.Eligible().FirstOrDefault(n => n.Address.ToString() == address), start.Token);
            if (network is null) { Feedback("Kein passendes privates Windows-Netzwerk."); return; }
            if (IPAddress.TryParse(host, out var hostIp) && !hostIp.Equals(network.Address))
            { Feedback("HTTPS-Adresse stimmt nicht mit der Schnittstelle überein."); return; }
            if (!IPAddress.TryParse(host, out _))
            {
                var addresses = await Dns.GetHostAddressesAsync(host, start.Token);
                if (addresses.Length != 1 || !addresses[0].Equals(network.Address))
                { Feedback("Der HTTPS-Name muss lokal auf genau diese IPv4-Adresse zeigen."); return; }
            }
            certificate = await Task.Run(() => Certificate(fingerprint), start.Token);
            if (certificate is null) { Feedback("Passendes Zertifikat mit privatem Schlüssel fehlt."); return; }
            await Prepare(start.Token);
            Watch();
            _network = network;
            Interlocked.Exchange(ref _lanAllowed, 1);
            candidate = new(network.Address, config.Port, host, certificate, config, _staging,
                remote => Volatile.Read(ref _lanAllowed) != 0 && network.Includes(remote), this);
            certificate = null; // Ownership passes to the server after construction.
            await candidate.Start(start.Token);
            start.Token.ThrowIfCancellationRequested();
            Run(candidate);
            candidate = null;
        }
        catch (OperationCanceledException) { if (!start.IsCancellationRequested || ReferenceEquals(_startup, start)) Feedback("Kopplung abgebrochen oder Zeitlimit erreicht."); }
        catch (Exception ex) when (ex is IOException or ArgumentException or InvalidOperationException or CryptographicException or System.ComponentModel.Win32Exception
            or UnauthorizedAccessException or System.Net.Sockets.SocketException or System.Runtime.InteropServices.ExternalException)
        { Feedback(own ? "HTTPS konnte nicht gestartet werden. Prüfe Zertifikat, Port und Netzwerk." : "Die Verbindung konnte nicht gestartet werden. Versuche es noch einmal."); }
        finally
        {
            try
            {
                if (candidate is not null) await candidate.DisposeAsync();
            }
            finally
            {
                certificate?.Dispose();
                if (ReferenceEquals(_startup, start)) _startup = null;
                if (_server is null) Unwatch();
                Changed?.Invoke();
            }
        }
    }

    private async Task Prepare(CancellationToken token)
    {
        if (!_prepared)
        {
            await Task.Run(() =>
            {
                Directory.CreateDirectory(_profile);
                PhoneTransfers.CleanInterrupted(_staging);
            }, token);
            _prepared = true;
        }
        token.ThrowIfCancellationRequested();
    }

    private void Run(PhoneServer server)
    {
        _server = server;
        _commands = new();
        _sinceNetworkCheck = Environment.TickCount64;
        server.BeginPairing();
        _pulse.Start();
    }

    private async Task OpenHome(PhoneOptions config, CancellationTokenSource start)
    {
        bool test = LoopbackName is not null;
        var network = test ? new PhoneLan(Guid.Empty, "", IPAddress.Loopback, 30) : await Task.Run(PhoneNetworks.Home, start.Token);
        if (network is null) { Feedback("Der PC ist gerade in keinem WLAN oder Heimnetz."); return; }
        if (!test && Environment.ProcessPath is { } program && await Task.Run(() => PhoneFirewall.Allows(program), start.Token) == false)
        {
            Help = ("Zugriff erlauben", () => AllowHome(program), null);
            Feedback("Einmalig nötig: Windows muss Geräte aus deinem WLAN zu NexShell lassen.");
            return;
        }
        await Prepare(start.Token);
        _home = true;
        Watch();
        Interlocked.Exchange(ref _lanAllowed, 1);
        PhoneServer? server = PhoneServer.Local(network.Address, LoopbackName ?? network.Address.ToString(), config, _staging,
            remote => Volatile.Read(ref _lanAllowed) != 0 && (test ? IPAddress.IsLoopback(remote) : network.Includes(remote)), this);
        try
        {
            await server.Start(start.Token);
            start.Token.ThrowIfCancellationRequested();
            _network = test ? null : network;
            Run(server);
            server = null;
        }
        finally
        {
            if (server is not null)
            {
                _home = false;
                await server.DisposeAsync();
            }
        }
    }

    private async void AllowHome(string program)
    {
        if (_ended || !Enabled || Starting || Running) return;
        Help = null;
        Feedback("Bestätige die Windows-Abfrage.");
        bool allowed, open = false;
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            allowed = await Task.Run(() => PhoneFirewall.Allow(program, limit.Token));
            open = allowed && await Task.Run(() => PhoneFirewall.Allows(program)) != false;
        }
        catch (OperationCanceledException) { allowed = false; }
        if (_ended || !Enabled || Starting || Running) return;
        if (open) { StartPair(); return; }
        if (allowed) { Feedback("Die Windows-Firewall sperrt gerade alle eingehenden Verbindungen."); return; }
        Help = ("Zugriff erlauben", () => AllowHome(program), null);
        Feedback("Ohne diese Erlaubnis kommt das Handy nicht zum PC durch.");
    }

    // Nothing to configure: the PC and the phone already know each other through the same Tailscale account.
    private async Task Share(PhoneOptions config, CancellationTokenSource start)
    {
        var (identity, problem) = await Task.Run(() => PhoneTunnel.Read(start.Token), start.Token);
        if (identity is null)
        {
            Help = problem switch
            {
                TunnelProblem.Missing => ("Tailscale laden", () => Browse("https://tailscale.com/download"), () => StartPair(true)),
                TunnelProblem.NoHttps => ("HTTPS einschalten", () => Browse("https://login.tailscale.com/admin/dns"), () => StartPair(true)),
                _ => null
            };
            Feedback(problem switch
            {
                TunnelProblem.Missing => "Einmalig nötig: Tailscale auf PC und Handy, mit demselben Konto.",
                TunnelProblem.SignedOut => "Tailscale ist aus. Schalte es am PC ein und versuche es noch einmal.",
                TunnelProblem.NoHttps => "Nur einmal nötig: Klicke auf der Tailscale-Seite ganz unten auf „Enable HTTPS“. Danach hier noch einmal versuchen.",
                TunnelProblem.PortsTaken => "Tailscale gibt auf diesem PC schon andere Dienste frei.",
                _ => "Tailscale antwortet gerade nicht. Versuche es noch einmal."
            });
            return;
        }
        await Prepare(start.Token);
        Watch();
        Interlocked.Exchange(ref _lanAllowed, 1);
        PhoneServer? server = PhoneServer.Shared(identity.Host, identity.Port, identity.User, config, _staging, () => Volatile.Read(ref _lanAllowed) != 0, this);
        PhoneTunnel? tunnel = null;
        try
        {
            await server.Start(start.Token);
            int port = server.LocalPort;
            tunnel = await Task.Run(() => PhoneTunnel.Open(identity, port, start.Token), start.Token);
            if (tunnel is null) { Feedback("Tailscale antwortet gerade nicht. Versuche es noch einmal."); return; }
            start.Token.ThrowIfCancellationRequested();
            _tunnel = tunnel;
            Run(server);
            (server, tunnel) = (null, null);
        }
        finally
        {
            tunnel?.Dispose();
            if (server is not null) await server.DisposeAsync();
        }
    }

    private void Browse(string address)
    {
        try { using var page = Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { Feedback("Die Seite konnte nicht geöffnet werden."); }
    }

    private static X509Certificate2? Certificate(string fingerprint)
    {
        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.OpenExistingOnly | OpenFlags.ReadOnly);
        var found = store.Certificates.Find(X509FindType.FindByThumbprint, fingerprint, validOnly: false);
        X509Certificate2? selected = null;
        foreach (var cert in found)
        {
            if (selected is null && cert.HasPrivateKey) selected = cert;
            else cert.Dispose();
        }
        return selected;
    }

    private string? _seenRequest;
    private async void Pulse()
    {
        if (_server is not { } server) return;
        if (server.SessionEnded)
        {
            Stop("Sitzung beendet");
            return;
        }
        server.Transfers.Prune();
        GrantChosen(server);
        // The sender is the user's own device, confirmed on this PC. Files need no second question.
        if (Trusted && !_saving && server.Transfers.Items.FirstOrDefault(item => item is
                { Direction: TransferDirection.Incoming, State: TransferState.Review }) is { } arrived)
        {
            _saving = true;
            try { await SaveFile(arrived.Id); }
            finally { _saving = false; }
            if (!ReferenceEquals(_server, server)) return;
        }
        var pending = Pending?.Code;
        if (pending is not null && pending != _seenRequest) RequestArrived?.Invoke();
        _seenRequest = pending;
        Changed?.Invoke();
        if (Environment.TickCount64 - _sinceNetworkCheck < 2000 || _readingNetwork) return;
        var previous = _network;
        var tunnel = _tunnel;
        if (previous is null && tunnel is null && !_home) return;
        _readingNetwork = true;
        _sinceNetworkCheck = Environment.TickCount64;
        try
        {
            var valid = previous is null ? tunnel?.Alive ?? true : await Task.Run(() => (_home ? PhoneNetworks.Home() is { } home ? [home] : [] : PhoneNetworks.Eligible()).Any(n => n.Adapter == previous.Adapter
                && n.Address.Equals(previous.Address) && n.Prefix == previous.Prefix));
            if (ReferenceEquals(_server, server) && (!valid || !PhoneInput.SafeDesktop())) Stop("Netzwerk oder Windows-Sitzung gewechselt");
            else if (ReferenceEquals(_server, server) && Status == "Bestätigung gesendet" && Device is not null) { Status = null; Changed?.Invoke(); }
            else if (ReferenceEquals(_server, server) && Device is null && Offer is null && Pending is null)
            {
                if (_idleSince == 0) _idleSince = Environment.TickCount64;
                if (Environment.TickCount64 >= _claimUntil && Environment.TickCount64 - _idleSince >= 3000)
                    Stop("Kopplung abgelaufen");
            }
            else _idleSince = 0;
        }
        finally { _readingNetwork = false; }
    }

    // Both ways lead only to the phone that was confirmed on this PC.
    private bool Trusted => _home || _tunnel is not null;
    private bool _saving;
    private bool _granted;

    // Confirming the device grants what the settings allow. Slides need a running show and stay a separate step.
    // So does the trackpad in the home network: the page travels openly there, and someone who redirects the network
    // while the code is scanned would otherwise get the pointer with the same click.
    internal PhonePermission Later => PhonePermission.Slides | (_home ? PhonePermission.Trackpad : PhonePermission.None);

    private void GrantChosen(PhoneServer server)
    {
        if (Device is null) { _granted = false; return; }
        if (_granted) return;
        _granted = true;
        server.Grant(Options.Available & ~Later);
    }

    private long _idleSince;
    private long _claimUntil;
    public void Approve(string code)
    {
        if (_server?.Pairing.Approve(code) == true) { _claimUntil = Environment.TickCount64 + 60_000; Feedback("Bestätigung gesendet"); }
    }
    public void Reject() => Stop("Kopplung abgelehnt");

    public void ChangeGrant(PhonePermission permission, bool grant)
    {
        if (_server is not { } server || Device is not { } device || !Options.Available.HasFlag(permission)) return;
        if (grant && (permission is PhonePermission.Trackpad or PhonePermission.Slides) && !PhoneInput.SafeDesktop())
        { Feedback("Nur am entsperrten lokalen Windows-Desktop verfügbar."); return; }
        if (permission == PhonePermission.Slides)
        {
            _slides = grant ? PhoneInput.ActiveSlideShow() : null;
            if (grant && _slides is null) { Feedback("Zuerst eine PowerPoint-Bildschirmpräsentation im Vordergrund öffnen."); return; }
        }
        server.Grant(grant ? device.Permissions | permission : device.Permissions & ~permission);
        Feedback(null);
    }

    public void OfferFile(string path)
    {
        if (Device?.Permissions.HasFlag(PhonePermission.Download) != true) return;
        Feedback(_server?.Transfers.Offer(path) == true ? "Datei für das Telefon angeboten" : "Datei kann nicht angeboten werden.");
    }

    public void CancelTransfer(Guid id) { _server?.Transfers.Cancel(id); Changed?.Invoke(); }

    public async void Save(Guid id) => await SaveFile(id);

    private async Task SaveFile(Guid id)
    {
        if (_server is not { } server || Device?.Permissions.HasFlag(PhonePermission.Upload) != true) return;
        // The second half of a double click finds the file already on its way and must not stop it.
        if (server.Transfers.Items.FirstOrDefault(item => item.Id == id) is not { State: TransferState.Review }) return;
        string folder = Options.Folder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrEmpty(folder)) { Feedback("Bitte einen lokalen Empfangsordner wählen."); return; }
        var path = await server.Transfers.Accept(id, folder);
        if (path is null)
        {
            // Without this the same file would fail again on every pulse.
            if (Trusted) server.Transfers.Cancel(id);
            Feedback("Datei konnte nicht gespeichert werden.");
            return;
        }
        if (_productivity.Enabled(ProductivityModule.Shelf)) _productivity.AddFiles([path]);
        _lastFolder = folder;
        Feedback("Datei gespeichert");
    }

    private string? _lastFolder;
    public bool HasSaved => _lastFolder is not null;
    public void OpenFolder()
    {
        if (_lastFolder is not { } folder) return;
        try { using var file = Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { Feedback("Empfangsordner kann nicht geöffnet werden."); }
    }

    public void Stop(string? message = null)
    {
        _startup?.Cancel();
        _commands?.Cancel();
        _commands?.Dispose();
        _commands = null;
        Interlocked.Exchange(ref _lanAllowed, 0);
        Unwatch();
        _pulse.Stop();
        _slides = null;
        _seenRequest = null;
        _idleSince = _claimUntil = 0;
        var server = _server;
        _server = null;
        _network = null;
        _granted = false;
        _home = false;
        _tunnel?.Dispose();
        _tunnel = null;
        if (server is not null)
        {
            server.Disconnect();
            _stopping = server.DisposeAsync().AsTask();
        }
        Status = message;
        Changed?.Invoke();
    }

    public void Clear()
    {
        Stop("Verbindungsdaten gelöscht");
        _lastFolder = null;
        PhoneTransfers.CleanInterrupted(_staging);
    }

    private void Feedback(string? message) { Status = message; Changed?.Invoke(); }

    private void Watch()
    {
        if (_watching) return;
        _watching = true;
        // Tailscale keeps its addresses when the cable or WLAN changes.
        NetworkChange.NetworkAddressChanged += AddressChanged;
        NetworkChange.NetworkAvailabilityChanged += AvailabilityChanged;
        SystemEvents.SessionSwitch += SessionChanged;
        SystemEvents.PowerModeChanged += PowerChanged;
    }

    private void Unwatch()
    {
        if (!_watching) return;
        _watching = false;
        NetworkChange.NetworkAddressChanged -= AddressChanged;
        NetworkChange.NetworkAvailabilityChanged -= AvailabilityChanged;
        SystemEvents.SessionSwitch -= SessionChanged;
        SystemEvents.PowerModeChanged -= PowerChanged;
    }

    private void AddressChanged(object? sender, EventArgs e) 
    {
        if (Volatile.Read(ref _network) is null) return;
        // Virtual adapters come and go. At home only the used network counts, and the next pulse checks it.
        if (_home) Volatile.Write(ref _sinceNetworkCheck, 0);
        else Invalidate();
    }
    private void AvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e) { if (Volatile.Read(ref _network) is not null) Invalidate(); }
    private void SessionChanged(object sender, SessionSwitchEventArgs e) => Invalidate();
    private void PowerChanged(object sender, PowerModeChangedEventArgs e) { if (e.Mode is PowerModes.Suspend or PowerModes.Resume) Invalidate(); }

    private void Invalidate()
    {
        Interlocked.Exchange(ref _lanAllowed, 0);
        if (!_dispatcher.HasShutdownStarted) _dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
        { if (_server is not null || Starting) Stop("Netzwerk oder Windows-Sitzung gewechselt"); });
    }

    private async Task<T> OnDesktop<T>(Func<Task<T>> run, T fallback)
    {
        if (Volatile.Read(ref _lanAllowed) == 0 || _commands is not { } commands) return fallback;
        try { return await (await _dispatcher.InvokeAsync(run, DispatcherPriority.Input, commands.Token).Task.ConfigureAwait(false)).ConfigureAwait(false); }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { return fallback; }
    }

    public Task<PhoneMedia?> Media(Func<bool> allowed) => OnDesktop(() => Task.FromResult(
        allowed() && PhoneInput.SafeDesktop() ? _notch()?.PhoneMedia() : null), (PhoneMedia?)null);

    public Task<byte[]?> Cover(Func<bool> allowed) => OnDesktop(() => Task.FromResult(
        allowed() && PhoneInput.SafeDesktop() ? _notch()?.Selection.Item?.Cover : null), (byte[]?)null);

    // The pointer does not wait for the interface thread. An animation there would make it stutter.
    public Task<bool> Send(PhoneCommand command, PhonePermission permission, Func<bool> allowed) => permission == PhonePermission.Trackpad
        ? Task.FromResult(Volatile.Read(ref _lanAllowed) != 0 && allowed()
            && (TestPointer?.Invoke(command) ?? PhoneInput.Pointer(command.Action, command.X, command.Y)))
        : OnDesktop(() =>
    {
        if (!allowed() || !PhoneInput.SafeDesktop()) return Task.FromResult(false);
        return permission switch
        {
            PhonePermission.Media => _notch()?.UsePhoneMedia(command) ?? Task.FromResult(false),
            PhonePermission.Slides when _slides is { } target => Task.FromResult(PhoneInput.Slides(target, command.Action)),
            _ => Task.FromResult(false)
        };
    }, false);

    public bool Release() => TestPointer?.Invoke(new("up")) ?? PhoneInput.Release();

    public void Dispose()
    {
        _ended = true;
        Stop();
        try { _stopping.Wait(TimeSpan.FromSeconds(5)); }
        catch (AggregateException ex) when (ex.InnerExceptions.All(error => error is IOException or InvalidOperationException or OperationCanceledException)) { }
    }
}
