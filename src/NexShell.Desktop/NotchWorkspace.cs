using System.Runtime.InteropServices;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Phone;
using NexShell.Windows;

namespace NexShell.Desktop;

// One dispatcher owns presentation and each enabled adapter's lifetime.
internal sealed class NotchWorkspace : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly Action _openSettings;
    private readonly Action<string, Exception?> _report;
    private readonly ProductivityWorkspace _productivity;
    private readonly WidgetWorkspace _widgets;
    private readonly PhoneWorkspace _phone;
    private readonly GamingWorkspace _gaming;
    private readonly PrivacyWorkspace _privacy;
    private readonly OutputAudio _outputAudio;
    private bool _privacyBadge;
    private bool _phoneActive;
    private bool _phonePairing;
    private bool _timerActive;
    private bool _focusRunning;
    private readonly DispatcherTimer _expiry = new(DispatcherPriority.Background);
    private readonly DispatcherTimer _volumeWrite = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(55) };
    private readonly NotchState _state = new();
    private AppSettings _settings = new();
    private Display? _display;
    private Display? _dockDisplay;
    private PixelRect? _fullscreen;
    private InstalledApp[] _catalog = [];
    internal ModeWorkspace? Modes { get; set; }
    private NotchWindow? _window;
    private MediaSessions? _media;
    private OutputAudio.Lease? _audio;
    private SystemPower? _power;
    private ConnectedBluetooth? _bluetooth;
    private DownloadWatch? _downloads;
    private CancellationTokenSource? _brightnessLifetime;
    private BrightnessStatus? _brightness;
    private BluetoothSnapshot? _devices;
    private BatteryStatus? _battery;
    private OutputVolume? _volume;
    private (string Endpoint, int Percent)? _pendingVolume;
    private int _audioWork;
    private bool _animate;
    private bool _disposed;
    private bool _brightnessBusy;

    public event Action<MediaItem?, int>? ControlsChanged;
    private bool _hovered;
    private bool _pinned;
    public (MediaItem? Item, int Count) Selection => (_state.Selected, _state.Sessions.Count);

    public NotchWorkspace(Dispatcher dispatcher, Action openSettings, Action<string, Exception?> report, ProductivityWorkspace productivity,
        WidgetWorkspace widgets, PhoneWorkspace phone, GamingWorkspace gaming, PrivacyWorkspace privacy, OutputAudio outputAudio)
    {
        _dispatcher = dispatcher;
        _openSettings = openSettings;
        _report = report;
        _productivity = productivity;
        _widgets = widgets;
        _phone = phone;
        _gaming = gaming;
        _privacy = privacy;
        _outputAudio = outputAudio;
        _privacy.Changed += PrivacyChanged;
        _privacy.MicInvoked += MicInvoked;
        _gaming.Changed += GamingValues;
        _gaming.Warning += GamingWarning;
        _phone.Changed += PhoneChanged;
        _phone.RequestArrived += PhoneRequest;
        _widgets.TimerChanged += OnTimerChanged;
        _widgets.DataChanged += OnWidgetData;
        _widgets.Finished += OnFocusFinished;
        _widgets.Upcoming += OnUpcoming;
        _productivity.Changed += OnProductivityChanged;
        _productivity.ClipboardCaptured += OnClipboardCaptured;
        _productivity.ReminderDue += OnReminder;
        _expiry.Tick += ExpiryTick;
        _volumeWrite.Tick += VolumeWriteTick;
    }

    public void Update(AppSettings settings, Display? display, Display? dockDisplay, bool animate, PixelRect? fullscreen, InstalledApp[] catalog)
    {
        if (_disposed)
            return;
        bool probe = _settings.NotchBrightness != settings.NotchBrightness || _display?.Id != display?.Id;
        bool privacyChanged = _settings.Privacy != settings.Privacy;
        _settings = settings;
        if (privacyChanged)
        {
            _state.Clear(NotchNoticeKind.Microphone);
            if (_window?.PrivacyOpen == true) _window.DismissModule();
        }
        _display = display;
        _dockDisplay = dockDisplay;
        _animate = animate;
        _fullscreen = fullscreen;
        _catalog = catalog;
        _state.ShelfCount = settings.Productivity.Shelf ? _productivity.Shelf.Length : 0;
        if (!settings.Productivity.Shelf || !settings.Productivity.ShelfDrop) _state.FileDrag = false;
        if (!settings.Productivity.Shelf) _state.Clear(NotchNoticeKind.Shelf);
        if (!settings.Productivity.ClipboardActivity || !settings.Productivity.Clipboard || settings.Productivity.ClipboardPaused)
            _state.Clear(NotchNoticeKind.Clipboard);
        if (!settings.Productivity.Tasks || !settings.Productivity.Reminders) _state.Clear(NotchNoticeKind.Reminder);
        if (!settings.Widgets.Shows(WidgetView.Focus)) _state.Clear(NotchNoticeKind.Focus);
        _widgets.Update(settings.Widgets, settings.ShowNotch);
        _timerActive = _widgets.TimerActive;
        _phone.Update(settings.Phone, settings.ShowNotch);
        if (!settings.Phone.Enabled)
        {
            _state.Clear(NotchNoticeKind.Phone);
            if (_window?.PhoneOpen == true) _window.DismissModule();
        }
        if (!Enabled)
        {
            _productivity.CanNotify(false);
            _state.FileDrag = false;
            _hovered = _pinned = false;
            _window?.DismissModule();
            StopModules();
            _window?.Suspend();
            Render();
            return;
        }

        _window ??= CreateWindow();
        if (_window.Module is { } module && !_productivity.Enabled(module))
            _window.DismissModule();
        if (!_gaming.Enabled)
        {
            _state.Clear(NotchNoticeKind.Performance);
            if (_window.GamingOpen) _window.DismissModule();
        }
        if (_window.Widget is { } widget && !settings.Widgets.Shows(widget))
            _window.DismissModule();
        UpdateHidden();
        _productivity.CanNotify(!_state.Hidden && !_state.FileDrag);
        ReconcileModules();
        if (probe || _settings.NotchBrightness && _brightnessLifetime is null)
            ProbeBrightness();
        Render();
    }

    private bool Enabled => !_disposed && _settings.ShowNotch && _display is not null;
    private bool DockHasSystemControls => !_widgets.HideDockInFocus && Modes?.HidesDock != true && _settings.ShowDock && _settings.Customization.Dock.ShowSystem && _dockDisplay is { } display
        && !(_settings.DockHideInFullscreen && _fullscreen is { } area && OverlayPlacement.ContainsCenter(area, display.WorkArea));

    private NotchWindow CreateWindow()
    {
        var window = new NotchWindow();
        window.OpenSettings += _openSettings;
        window.ToggleRequested += () => ToggleExpanded();
        window.OutsideDismissed += explicitRequest =>
        {
            if (_pinned && !explicitRequest) return;
            _pinned = false;
            _hovered = false;
            Render();
        };
        window.HoverChanged += hovered =>
        {
            if (!hovered && _hovered && !_settings.NotchAutoCollapse) _pinned = true;
            _hovered = hovered;
            if (hovered) _state.Seen(Environment.TickCount64);
            Render();
        };
        window.ModuleLayoutChanged += Render;
        window.ModuleClosed += () => { _pinned = false; Render(); };
        window.MediaCommand += (id, action, position) => _ = SendMedia(id, action, position);
        window.SourceChanged += Select;
        window.VolumeCommand += RequestVolume;
        window.MuteCommand += ToggleMute;
        window.BrightnessCommand += value => _ = WriteBrightness(value);
        window.PowerChanged += ReadBattery;
        window.ProductivityRequested += module => OpenProductivity(module, keyboard: false);
        window.QuickMicrophone += _privacy.ToggleMic;
        window.QuickGameMode += () => Modes?.Toggle(ModeKind.Gaming);
        window.QuickTimer += () => Modes?.Toggle(ModeKind.Focus);
        window.PhoneRequested += OpenPhone;
        window.GamingRequested += OpenGaming;
        window.PrivacyRequested += OpenPrivacy;
        window.WidgetRequested += view => OpenWidgets(view);
        window.EntryAdded += entry => Add(entry);
        window.TaskCompleted += id =>
        {
            if (_productivity.Tasks.FirstOrDefault(item => item.Id == id) is { } task) _productivity.SaveTask(task with { Done = true });
        };
        window.InviteDismissed += view => _widgets.Set(view == WidgetView.Weather ? _widgets.Options with { WeatherInvite = false } : _widgets.Options with { CalendarInvite = false });
        window.DownloadRequested += ShowDownload;
        window.FileDragChanged += dragging =>
        {
            _state.FileDrag = dragging && Enabled && _settings.Productivity.Shelf && _settings.Productivity.ShelfDrop;
            if (_state.FileDrag && window.PrivacyOpen) window.DismissModule();
            _productivity.CanNotify(!_state.Hidden && !_state.FileDrag);
            Render();
        };
        window.FilesDropped += paths =>
        {
            _state.FileDrag = false;
            _productivity.CanNotify(!_state.Hidden);
            int count = _productivity.AddFiles(paths);
            var detail = count > 0 ? Ui.Format("{0} hinzugefügt", count) : Ui.Text("Keine neuen lokalen Dateien");
            _state.Notify(NotchNoticeKind.Shelf, "Dateiablage", detail, Environment.TickCount64, 2500);
            Render();
        };
        return window;
    }

    private void OnProductivityChanged(ProductivityModule module)
    {
        if (module == ProductivityModule.Tasks)
        {
            if (_state.Expanded || _window?.GlanceStale == true) Render();
            return;
        }
        if (module != ProductivityModule.Shelf) return;
        _state.ShelfCount = _settings.Productivity.Shelf ? _productivity.Shelf.Length : 0;
        Render();
    }

    private void OnClipboardCaptured(bool image)
    {
        var options = _settings.Productivity;
        if (!Enabled || _state.Hidden || _state.Expanded || _state.FileDrag ||
            !options.Clipboard || !options.ClipboardActivity || options.ClipboardPaused)
            return;

        _state.Notify(NotchNoticeKind.Clipboard, image ? "Bild kopiert" : "Text kopiert", "", Environment.TickCount64, 1700);
        Render();
    }

    public void OpenPrivacy()
    {
        if (Enabled && !_state.Hidden && !_state.FileDrag && _privacy.Enabled && !(_window?.PhoneOpen == true && _phone.Pairing))
            _window?.ShowPrivacy(_privacy);
    }

    private void PrivacyChanged()
    {
        if (_privacyBadge == _privacy.StatusVisible) _window?.PaintPrivacy(_privacy);
        else { _privacyBadge = _privacy.StatusVisible; Render(); }
    }

    private void MicInvoked()
    {
        if (!Enabled || _state.Hidden) return;
        _state.Notify(NotchNoticeKind.Microphone, PrivacyPanel.MicLabel(_privacy.Mic), "", Environment.TickCount64, 2300);
        Render();
    }

    public void OpenGaming()
    {
        if (Enabled && !_state.Hidden && !_state.FileDrag && _gaming.Enabled && !(_window?.PhoneOpen == true && _phone.Pairing))
            _window?.ShowGaming(_gaming);
    }

    internal void OpenMode(ModeProfile profile)
    {
        if (!Enabled || _state.Hidden || _state.FileDrag || _window?.PhoneOpen == true && _phone.Pairing) return;
        Render();
        _window?.ShowMode(profile);
    }

    private void GamingValues() => _window?.PaintGaming(_gaming);
    private void OnWidgetData() { if (_state.Expanded || _window?.GlanceStale == true) Render(); }

    private void GamingWarning(string label)
    {
        if (_state.Hidden || !_gaming.Enabled) return;
        _state.Notify(NotchNoticeKind.Performance, label, Ui.Text("Richtwert"), Environment.TickCount64, 5000);
        Render();
    }

    private void PhoneRequest()
    {
        if (!Enabled || _state.Hidden) return;
        _state.Notify(NotchNoticeKind.Phone, "Phone Connect", Ui.Text("Verbindungsanfrage"), Environment.TickCount64, 8000);
        Render();
    }

    private void PhoneChanged()
    {
        bool active = _phone.Device is not null || _phone.Pairing;
        bool pairing = _phone.Pairing;
        if (_phonePairing && !pairing && !_hovered && _window?.PhoneOpen == true) _window.DismissModule();
        _phonePairing = pairing;
        if (_phone.Pending is null && _state.NextExpiry is not null) _state.Clear(NotchNoticeKind.Phone);
        bool visibilityChanged = Enabled && UpdateHidden();
        if (visibilityChanged) _productivity.CanNotify(!_state.Hidden && !_state.FileDrag);
        if (_phoneActive != active || visibilityChanged)
        {
            _phoneActive = active;
            Render();
        }
        else _window?.PaintPhone(_phone);
    }

    public void OpenPhone()
    {
        if (Enabled && !_state.Hidden && !_state.FileDrag && _phone.Enabled)
            _window?.ShowPhone(_phone, _productivity, _openSettings);
    }

    internal PhoneMedia? PhoneMedia()
    {
        if (_state.Selected is not { } item) return null;
        return new(item.Title ?? SourceName(item), item.Artist, item.Album, SourceName(item),
            item.Status.ToString().ToLowerInvariant(), item.Timeline?.Elapsed(DateTimeOffset.UtcNow, item.Status == Playback.Playing).TotalSeconds ?? 0,
            item.Timeline?.Duration?.TotalSeconds ?? 0,
            item.Controls.HasFlag(MediaControls.Play), item.Controls.HasFlag(MediaControls.Pause), item.Controls.HasFlag(MediaControls.Next),
            item.Controls.HasFlag(MediaControls.Previous), item.CanSeek, item.Cover is not null);
    }

    internal Task<bool> UsePhoneMedia(PhoneCommand command)
    {
        if (_state.Selected is not { } item || _media is not { } service) return Task.FromResult(false);
        var action = command.Action switch
        {
            "play" => MediaAction.Play, "pause" => MediaAction.Pause, "next" => MediaAction.Next,
            "previous" => MediaAction.Previous, "seek" => MediaAction.Seek, _ => (MediaAction?)null
        };
        return action is { } value ? service.SendAsync(item.Id, value, command.X) : Task.FromResult(false);
    }

    private void OnFocusFinished(FocusPhase phase)
    {
        if (!Enabled) return;
        // The sound follows the Windows sound scheme and also arrives behind a full-screen window.
        System.Media.SystemSounds.Asterisk.Play();
        if (_state.Hidden) return;
        bool own = phase == FocusPhase.Timer;
        _state.Notify(NotchNoticeKind.Focus, own && _widgets.TimerLabel is { } name ? name : "Timer beendet",
            own ? Ui.Text("fertig") : Ui.Text(WidgetPanel.PhaseName(phase)), Environment.TickCount64, own ? 60_000 : 8000);
        Render();
    }

    private void OnUpcoming(AgendaEvent item)
    {
        if (!Enabled || _state.Hidden || !_settings.Productivity.Reminders || !_widgets.Options.Shows(WidgetView.Calendar)) return;
        _state.Notify(NotchNoticeKind.Reminder, item.Title.Length > 0 ? item.Title : "Termin",
            item.Start.ToLocalTime().ToString("t", System.Globalization.CultureInfo.CurrentCulture), Environment.TickCount64, 20_000);
        Render();
    }

    private string? Add(QuickEntry entry)
    {
        if (entry.TimerSeconds is not int seconds) return _productivity.AddTask(new QuickTask(Guid.NewGuid(), entry.Title, "", DateTimeOffset.UtcNow, false, TaskPriority.Normal, entry.Due, entry.RemindAt, null, false));
        _widgets.Start(FocusPhase.Timer, seconds, entry.Title);
        return null;
    }

    private void OnDownload(string path)
    {
        _window?.OfferDownload(path);
        // A file name does not belong into a running stream or recording.
        string name = _privacy.Streaming || _privacy.Recording ? "" : ShortName(System.IO.Path.GetFileName(path));
        _state.Notify(NotchNoticeKind.Download, "Fertig geladen", name, Environment.TickCount64, 5000);
        Render();
    }

    private void ShowDownload(string path)
    {
        try
        {
            // The file is shown, never started.
            var start = new System.Diagnostics.ProcessStartInfo(NexShell.Windows.LocalProgram.Explorer) { UseShellExecute = false };
            start.Arguments = $"/select,\"{path}\"";
            using var process = System.Diagnostics.Process.Start(start);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { _report("Der Ordner konnte nicht geöffnet werden.", ex); }
    }

    private void OnTimerChanged()
    {
        bool quiet = Modes?.Quiet == true || _widgets.InFocus && _widgets.Options.QuietFocus;
        if (_timerActive == _widgets.TimerActive && _state.QuietFocus == quiet && _focusRunning == _widgets.InFocus && Modes?.Current is null) _window?.PaintTimer(_widgets);
        else
        {
            _timerActive = _widgets.TimerActive;
            _focusRunning = _widgets.InFocus;
            _state.QuietFocus = quiet;
            Render();
        }
    }

    private void OnReminder(string title, int count, int seconds)
    {
        System.Media.SystemSounds.Asterisk.Play();
        string detail = count == 1 ? Ui.Text("jetzt") : Ui.Format("und {0} weitere", count - 1);
        _state.Notify(NotchNoticeKind.Reminder, title, detail, Environment.TickCount64, seconds * 1000);
        Render();
    }

    private void ReconcileModules()
    {
        if (_settings.NotchMedia && _media is null)
        {
            var service = new MediaSessions(Post);
            service.Changed += snapshot =>
            {
                if (_media != service)
                    return;
                _state.SetMedia(snapshot);
                Render();
            };
            service.Unavailable += ex => _report("Windows-Mediensitzungen sind derzeit nicht verfügbar.", ex);
            _media = service;
            _ = service.RefreshAsync();
        }
        else if (!_settings.NotchMedia)
            StopMedia();

        if (_settings.NotchDownloads && _downloads is null) _downloads = DownloadWatch.Start(path => Post(() => OnDownload(path)));
        else if (!_settings.NotchDownloads) StopDownloads();

        if (_settings.NotchVolume && _audio is null)
        {
            try
            {
                _audio = _outputAudio.Attach(() => QueueAudio(rebind: true), () => QueueAudio(rebind: false));
                _volume = _audio.Rebind();
            }
            catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException)
            {
                StopAudio();
                _report("Windows-Audio ist derzeit nicht verfügbar.", ex);
            }
        }
        else if (!_settings.NotchVolume)
            StopAudio();

        if (_settings.NotchBattery && _power is null && _window is { } window)
        {
            _power = new SystemPower(window.AttachPower());
            _battery = SystemPower.Read();
        }
        else if (!_settings.NotchBattery)
            StopBattery();

        if (_settings.NotchBluetooth && _bluetooth is null && !_bluetoothWaits)
        {
            try
            {
                var service = new ConnectedBluetooth(Post);
                service.Changed += snapshot => ReadBluetooth(service, snapshot);
                _bluetooth = service;
                service.Start();
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException)
            {
                StopBluetooth();
                _report("Bluetooth-Status ist derzeit nicht verfügbar.", ex);
            }
        }
        else if (!_settings.NotchBluetooth)
            StopBluetooth();
    }

    private void StopDownloads()
    {
        _downloads?.Dispose();
        _downloads = null;
        _state.Clear(NotchNoticeKind.Download);
    }

    private void StopMedia()
    {
        if (_media is null)
            return;
        _media.Dispose();
        _media = null;
        _state.SetMedia(new([], null));
    }

    private void StopAudio()
    {
        _volumeWrite.Stop();
        _pendingVolume = null;
        _audio?.Dispose();
        _audio = null;
        _volume = null;
        _state.Clear(NotchNoticeKind.Volume);
    }

    private void StopBattery()
    {
        _power?.Dispose();
        _power = null;
        _window?.DetachPower();
        _battery = null;
        _state.Clear(NotchNoticeKind.Power);
        _state.Clear(NotchNoticeKind.LowBattery);
        _state.Clear(NotchNoticeKind.CriticalBattery);
    }

    private void StopBluetooth()
    {
        _bluetooth?.Dispose();
        _bluetooth = null;
        _devices = null;
        _state.Clear(NotchNoticeKind.Bluetooth);
    }

    private void CancelBrightness()
    {
        _brightnessLifetime?.Cancel();
        _brightnessLifetime?.Dispose();
        _brightnessLifetime = null;
        _brightness = null;
        _brightnessBusy = false;
    }

    private void StopModules()
    {
        StopDownloads();
        StopMedia();
        StopAudio();
        StopBattery();
        StopBluetooth();
        CancelBrightness();
        _expiry.Stop();
        _state.ClearNotices();
        _state.Expanded = false;
    }

    private void Post(Action callback)
    {
        _dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (!_disposed && Enabled)
                callback();
        });
    }

    private void QueueAudio(bool rebind)
    {
        int work = rebind ? 2 : 1;
        if (Interlocked.Or(ref _audioWork, work) != 0)
            return;

        _dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            int queued = Interlocked.Exchange(ref _audioWork, 0);
            if (!_disposed && _audio is not null)
                ReadAudio((queued & 2) != 0);
        });
    }

    private void ReadAudio(bool rebind)
    {
        if (_audio is not { } audio)
            return;
        var previous = _volume;
        _volume = rebind ? audio.Rebind() : audio.Read();
        if (_volume is { } updated && updated != previous && previous?.Endpoint == updated.Endpoint)
            Notice(NotchNoticeKind.Volume, "Lautstärke", updated.Muted ? "Stumm" : $"{updated.Percent} %");
        else if (previous?.Endpoint != _volume?.Endpoint)
            _state.Clear(NotchNoticeKind.Volume);
        Render();
    }

    private void RequestVolume(int percent)
    {
        if (_volume is null)
            return;
        _pendingVolume = (_volume.Endpoint, percent);
        if (!_volumeWrite.IsEnabled)
            _volumeWrite.Start();
    }

    private void VolumeWriteTick(object? sender, EventArgs e)
    {
        _volumeWrite.Stop();
        var target = _pendingVolume;
        _pendingVolume = null;
        if (_audio is not null && target is { } value && _audio.Rebind()?.Endpoint == value.Endpoint)
        {
            if (!_audio.SetVolume(value.Percent))
                _report("Windows konnte die Lautstärke nicht ändern.", null);
            ReadAudio(rebind: false);
        }
        else if (_audio is not null)
            ReadAudio(rebind: true);
    }

    private void ToggleMute()
    {
        if (_audio is not null && _volume is { } volume)
        {
            if (!_audio.SetMuted(!volume.Muted))
                _report("Windows konnte die Stummschaltung nicht ändern.", null);
            ReadAudio(rebind: false);
        }
    }

    private void ReadBattery()
    {
        if (_power is null || _disposed)
            return;
        var prior = _battery;
        var current = SystemPower.Read();
        if (prior == current)
            return;
        _battery = current;
        if (current is null)
        {
            _state.Clear(NotchNoticeKind.Power);
            _state.Clear(NotchNoticeKind.LowBattery);
            _state.Clear(NotchNoticeKind.CriticalBattery);
        }
        else
        {
            string percentage = current.Percent is int percent ? $"{percent} %" : "";
            if (!current.Low) _state.Clear(NotchNoticeKind.LowBattery);
            if (!current.Critical) _state.Clear(NotchNoticeKind.CriticalBattery);
            if (current.Critical && prior?.Critical != true) Notice(NotchNoticeKind.CriticalBattery, "Akku fast leer", percentage);
            else if (current.Low && prior?.Low != true) Notice(NotchNoticeKind.LowBattery, "Niedriger Akkustand", percentage);
            if (prior is not null && current.PluggedIn is bool plugged && prior.PluggedIn != plugged)
                Notice(NotchNoticeKind.Power, plugged ? "Netzteil verbunden" : "Akkubetrieb", percentage);
        }
        Render();
    }

    private void ReadBluetooth(ConnectedBluetooth service, BluetoothSnapshot snapshot)
    {
        if (_bluetooth != service)
            return;
        if (snapshot.Failed)
        {
            // A watcher that Windows ended never starts again. A new one takes its place once the radio had time to return.
            StopBluetooth();
            _ = RetryBluetooth();
            Render();
            return;
        }
        var last = _devices;
        _devices = snapshot;
        if (last is { Ready: true } && snapshot.Ready)
        {
            var attached = snapshot.Devices.ExceptBy(last.Devices.Select(item => item.Key), item => item.Key).FirstOrDefault();
            var detached = last.Devices.ExceptBy(snapshot.Devices.Select(item => item.Key), item => item.Key).FirstOrDefault();
            if (attached is not null)
                Notice(NotchNoticeKind.Bluetooth, "Bluetooth verbunden", ShortName(attached.Name));
            else if (detached is not null)
                Notice(NotchNoticeKind.Bluetooth, "Bluetooth getrennt", ShortName(detached.Name));
        }
        Render();
    }

    private bool _bluetoothWaits;

    private async Task RetryBluetooth()
    {
        if (_bluetoothWaits) return;
        _bluetoothWaits = true;
        await Task.Delay(30_000);
        _bluetoothWaits = false;
        if (Enabled && _bluetooth is null) ReconcileModules();
    }

    private static string ShortName(string value) => value.Length > 20 ? value[..19] + "…" : value;

    private void ProbeBrightness()
    {
        CancelBrightness();
        if (Enabled && _settings.NotchBrightness && _display is { } display)
        {
            _brightnessLifetime = new CancellationTokenSource();
            _ = ReadBrightness(display, _brightnessLifetime.Token);
        }
    }

    private async Task ReadBrightness(Display display, CancellationToken token)
    {
        try
        {
            var state = await InternalBrightness.ReadAsync(display.Id, token);
            if (!token.IsCancellationRequested)
            {
                _brightness = state;
                Render();
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private double? _nextBrightness;

    private async Task WriteBrightness(double value)
    {
        if (_brightness is not { } known || _display is not { } display || _brightnessLifetime is null)
            return;
        // While one value is on its way, only the latest one waits.
        _nextBrightness = value;
        if (_brightnessBusy) return;
        _brightnessBusy = true;
        var token = _brightnessLifetime.Token;
        try
        {
            while (_nextBrightness is { } next)
            {
                _nextBrightness = null;
                if (await InternalBrightness.WriteAsync(known, next, token) || token.IsCancellationRequested) continue;
                _report("Der Bildschirm hat die Helligkeitsänderung abgelehnt.", null);
                break;
            }
            await ReadBrightness(display, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            if (!token.IsCancellationRequested)
                _brightnessBusy = false;
        }
    }

    private void Notice(NotchNoticeKind kind, string label, string detail) =>
        _state.Notify(kind, label, detail, Environment.TickCount64, _settings.NotchNoticeSeconds * 1000);

    private void ExpiryTick(object? sender, EventArgs e)
    {
        _expiry.Stop();
        Render();
    }

    public void ToggleExpanded(bool keyboard = false)
    {
        if (_state.Hidden || !Enabled)
            return;
        if (_window?.HasModule == true)
        {
            _hovered = _pinned = false;
            _window.RequestModuleClose(navigate: false);
            return;
        }
        // Open for whatever reason, this closes it. It never pins what only the pointer holds open.
        _pinned = !_state.Expanded;
        if (!_pinned) _hovered = false;
        Render();
        if (keyboard && _pinned) _window?.FocusEntry();
    }

    public void OpenWidgets(WidgetView view, bool keyboard = false)
    {
        if (Enabled && !_state.Hidden && !_state.FileDrag && !(_window?.PhoneOpen == true && _phone.Pairing) && _widgets.Options.Shows(view))
            _window?.ShowWidget(_widgets, _productivity, view, keyboard);
        else return;
        // The overview is the first page of the Island itself.
        if (view != WidgetView.Overview) return;
        _pinned = true;
        Render();
        if (keyboard) _window?.FocusEntry();
    }

    public void OpenProductivity(ProductivityModule module, bool create = false, bool keyboard = true)
    {
        if (!Enabled || _state.Hidden || _state.FileDrag || _window is null || (_window.PhoneOpen && _phone.Pairing) || !_productivity.Enabled(module))
            return;
        if (_window.ShowModule(_productivity, module, create))
        {
            Render();
            if (keyboard) _window.FocusModule();
        }
    }

    public void CloseProductivity(ProductivityModule module)
    {
        if (_window?.Module == module)
        {
            _window.DismissModule();
            Render();
        }
    }

    private void Select(long? id)
    {
        _state.Select(id);
        if (_state.Selected is { } selected)
            _media?.ReadArtwork(selected.Id);
        Render();
    }

    public void CycleSource()
    {
        var sources = _state.Sessions;
        var selected = _state.Selected;
        if (selected is null || sources.Count < 2)
            return;
        int index = Array.FindIndex(sources.ToArray(), item => item.Id == selected.Id);
        Select(sources[(index + 1) % sources.Count].Id);
    }

    public void Use(MediaAction action) => _ = SendMedia(_state.Selected?.Id, action, 0);

    internal async Task<ModeActionResult> ResumeSpotify(CancellationToken token)
    {
        // A newly opened desktop player may publish its SMTC session asynchronously.
        for (int attempt = 0; attempt < 8; attempt++)
        {
            token.ThrowIfCancellationRequested();
            if (_media is not { } service) return ModeActionResult.Unavailable;
            var matches = _state.Sessions.Where(item => ModeProfile.IsSpotifySource(item.SourceId)).ToArray();
            if (matches.Length > 1) return ModeActionResult.Unavailable;
            if (matches.SingleOrDefault() is { } item)
            {
                if (item.Status == Playback.Playing) return ModeActionResult.AlreadyOpen;
                if (!item.Controls.HasFlag(MediaControls.Play)) return ModeActionResult.Unavailable;
                return await service.SendAsync(item.Id, MediaAction.Play, 0) ? ModeActionResult.Requested : ModeActionResult.Failed;
            }
            await Task.Delay(350, token);
        }
        return ModeActionResult.Unavailable;
    }

    /// <summary>The state Windows confirms for the one Spotify session, or nothing if it is unknown.</summary>
    internal Playback? SpotifyState() =>
        _state.Sessions.Where(item => ModeProfile.IsSpotifySource(item.SourceId)).Select(item => (Playback?)item.Status).FirstOrDefault();

    internal void PauseSpotify()
    {
        if (_media is { } service && _state.Sessions.FirstOrDefault(item => ModeProfile.IsSpotifySource(item.SourceId)) is { Status: Playback.Playing } item)
            _ = service.SendAsync(item.Id, MediaAction.Pause, 0);
    }

    private async Task SendMedia(long? id, MediaAction action, double elapsed)
    {
        if (id is not long target || _media is not { } service)
            return;
        if (!await service.SendAsync(target, action, elapsed) && _media == service)
            _report("Die Medienquelle hat den Befehl nicht angenommen.", null);
    }

    public void RefreshClock()
    {
        _widgets.RefreshTime();
        if (_window is { IsVisible: true } window) window.RefreshClock();
    }

    public void Resume()
    {
        if (!Enabled)
            return;
        if (_media is { } media) _ = media.RefreshAsync();
        if (_audio is null && _settings.NotchVolume) ReconcileModules();
        ReadAudio(rebind: true);
        ReadBattery();
        ProbeBrightness();
        RefreshClock();
    }

    public void FullscreenChanged(PixelRect? area)
    {
        bool hadDockControls = DockHasSystemControls;
        _fullscreen = area;
        if (!Enabled) return;
        bool visibilityChanged = UpdateHidden();
        if (visibilityChanged)
            _productivity.CanNotify(!_state.Hidden);
        if (_gaming.Active || visibilityChanged || hadDockControls != DockHasSystemControls) Render();
    }

    /// <summary>Shows the Island over a full-screen window while the pointer is at the upper edge.</summary>
    public void Peek(bool visible)
    {
        if (_peek == visible) return;
        _peek = visible;
        if (Enabled && UpdateHidden()) Render();
    }

    private bool _peek;

    private bool Covered => _fullscreen is { } area && _display is { } display && OverlayPlacement.ContainsCenter(area, display.WorkArea);

    private bool UpdateHidden()
    {
        bool allowGaming = _gaming.Active && _gaming.Options.Placement == GamingPlacement.VisibleOnTarget;
        bool hidden = !_phone.InputArmed && !allowGaming && _settings.NotchHideFullscreen && !_peek && Covered;
        if (hidden == _state.Hidden)
            return false;
        _state.Hidden = hidden;
        if (hidden)
        {
            _state.ClearNotices();
            _state.Expanded = false;
            _hovered = _pinned = false;
            _state.FileDrag = false;
            _window?.DismissModule();
        }
        return true;
    }

    private void Render()
    {
        _expiry.Stop();
        ControlsChanged?.Invoke(_state.Selected, _state.Sessions.Count);
        if (!Enabled || _window is null || _window.IsClosing || _display is null)
            return;

        long now = Environment.TickCount64;
        _state.QuietFocus = Modes?.Quiet == true || _widgets.InFocus && _widgets.Options.QuietFocus;
        _state.Expanded = IslandLayout.IsExpanded(_hovered, _pinned, _window.HasModule || _window.Typing,
            _settings.NotchOpenOnHover, _window.Returning);
        var presentation = _state.Present(now, _settings.NotchAutomaticMedia);
        if (!_settings.Customization.Notch.ShowIdle && !presentation.Hidden && !presentation.Expanded
            && presentation.Media is null && presentation.Notice is null && presentation.ShelfCount == 0 && !_widgets.TimerActive && !_phoneActive && !_gaming.Active && !_privacy.StatusVisible)
        {
            _window.Suspend();
            return;
        }
        try
        {
            bool dockControls = DockHasSystemControls;
            _window.BarCovered = Covered;
            bool dockSharesDisplay = dockControls && _dockDisplay?.Id == _display.Id;
            _window.Update(_display, _settings, _animate, presentation, _state.Sessions, SourceName,
                dockControls ? null : _volume, dockControls ? null : _battery,
                dockSharesDisplay ? null : _brightness, dockControls ? null : _devices, _gaming, _privacy, _widgets, _productivity, Modes);
            _window.PaintPhone(_phone);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            _window.Suspend();
            _report("Die Dynamic Notch konnte auf dem Zielbildschirm nicht positioniert werden.", ex);
        }
        if (!presentation.Hidden && _state.NextExpiry is long next)
        {
            _expiry.Interval = TimeSpan.FromMilliseconds(Math.Max(1, next - now));
            _expiry.Start();
        }
    }

    internal void PresentMode() => Render();

    private string SourceName(MediaItem item)
    {
        string id = item.SourceId;
        string? known = _catalog.FirstOrDefault(app => StringComparer.OrdinalIgnoreCase.Equals(app.Key, DockModel.CatalogKey(id)))?.Name;
        if (known is not null)
            return known;
        string name = DockModel.Label(id.Split('!')[0].Split('_')[0]);
        return string.IsNullOrWhiteSpace(name) ? Ui.Text("Windows-Mediensitzung") : ShortName(name);
    }

    public void Dispose()
    {
        _privacy.Changed -= PrivacyChanged;
        _privacy.MicInvoked -= MicInvoked;
        _gaming.Changed -= GamingValues;
        _gaming.Warning -= GamingWarning;
        _phone.Changed -= PhoneChanged;
        _phone.RequestArrived -= PhoneRequest;
        _widgets.TimerChanged -= OnTimerChanged;
        _widgets.Finished -= OnFocusFinished;
        _widgets.Upcoming -= OnUpcoming;
        _widgets.DataChanged -= OnWidgetData;
        _window?.DismissModule();
        _productivity.Changed -= OnProductivityChanged;
        _productivity.ClipboardCaptured -= OnClipboardCaptured;
        _productivity.ReminderDue -= OnReminder;
        if (_disposed)
            return;
        _disposed = true;
        StopModules();
        _expiry.Tick -= ExpiryTick;
        _volumeWrite.Tick -= VolumeWriteTick;
    }
}
