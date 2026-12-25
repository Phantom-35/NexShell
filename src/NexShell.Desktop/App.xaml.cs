using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

public partial class App : Application
{
    private string _profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NexShell");
    private bool _preview;

    private readonly DispatcherTimer _saveTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(350) };
    private AppSettings _settings = new();
    private IReadOnlyList<Display> _displays = [];
    private SingleInstance? _instance;
    private DesktopSignals? _signals;
    private SessionLog? _log;
    private SettingsStore? _store;
    private Theme? _theme;
    private TrayControl? _tray;
    private NotchWorkspace? _notch;
    private WidgetWorkspace? _widgets;
    private PhoneWorkspace? _phone;
    private GamingWorkspace? _gaming;
    private PrivacyWorkspace? _privacy;
    private DockWorkspace? _dock;
    private TaskbarSession? _taskbar;
    private ModeWorkspace? _modes;
    private SettingsWindow? _settingsWindow;
    private Hotkeys? _hotkeys;
    private ProductivityWorkspace? _productivity;
    private bool _editingShortcut;
    private bool _startupEnabled;
    private string? _storageMessage;
    private string? _actionMessage;
    private bool _ending;
    private bool _dirty;
    private bool _readOnly;
    private readonly OutputAudio _outputAudio = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is ["--restore-taskbar"] || e.Args.Length > 0 && e.Args[0] == "--taskbar-guard")
        {
            Shutdown(TaskbarGuard.Run(e.Args));
            return;
        }
        try
        {
            bool background = e.Args.Contains("--background", StringComparer.OrdinalIgnoreCase);
            if (Array.IndexOf(e.Args, "--preview-profile") is int index && index >= 0)
            {
                if (index + 1 >= e.Args.Length || !Path.IsPathFullyQualified(e.Args[index + 1]))
                    throw new ArgumentException("Expected an absolute developer profile directory.");
                _profile = Path.GetFullPath(e.Args[index + 1]);
                _preview = true;
            }
            _instance = new SingleInstance();
            if (!_instance.IsOwner)
            {
                if (!background) _instance.SignalOwner();
                ExitApplication();
                return;
            }

            if (!_preview) _ = Task.Run(TaskbarGuard.RestoreManually);

            _log = new SessionLog(_profile);
            _log.Write("Start.");
            if (!_preview) _ = Task.Run(UpdateDownload.CollectStale);
            DispatcherUnhandledException += OnUnhandled;
            FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
                new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(System.Globalization.CultureInfo.CurrentUICulture.IetfLanguageTag)));
            _store = new SettingsStore(_profile);
            var loaded = _store.Load();
            _settings = loaded.Value;
            Ui.Apply(Resources, _settings.Customization.Language);
            _readOnly = loaded.Status == SettingsLoadStatus.TooNew;
            _storageMessage = loaded.Status switch
            {
                SettingsLoadStatus.Recovered => "Einstellungen wurden aus der Sicherung geladen.",
                SettingsLoadStatus.DefaultsAfterError => "Die Einstellungsdatei konnte nicht gelesen werden. Standardwerte sind aktiv.",
                SettingsLoadStatus.TooNew => "Die Einstellungsdatei stammt aus einer neueren Version. Änderungen gelten bis zum Beenden.",
                _ => null
            };
            if (loaded.Status != SettingsLoadStatus.Ready)
                _log.Write($"Einstellungen geladen: {loaded.Status}.");
            _saveTimer.Tick += SaveTick;

            FluidScroll.Register();
            _theme = new Theme(Resources);
            _hotkeys = new Hotkeys(InvokeShortcut);
            _startupEnabled = ReadStartup();
            _productivity = new ProductivityWorkspace(_profile, ReportAction);
            _widgets = new WidgetWorkspace(_profile, options => Change(_settings with { Widgets = options }), ReportAction);
            _phone = new PhoneWorkspace(Dispatcher, _profile, _productivity, () => _notch);
            _gaming = new GamingWorkspace(Dispatcher, options => Change(_settings with { Gaming = options }));
            _gaming.ActivityChanged += () => Queue(Render);
            _privacy = new PrivacyWorkspace(Dispatcher, _profile);
            _notch = new NotchWorkspace(Dispatcher, OpenSettings, ReportAction, _productivity, _widgets, _phone, _gaming, _privacy, _outputAudio);
            _notch.ControlsChanged += (media, count) => _settingsWindow?.UpdateMediaControls(media, count);
            _dock = new DockWorkspace(_profile, _outputAudio, OpenSettings,
                () => { OpenSettings(); _settingsWindow?.ShowLauncherPreferences(); }, Change, ReportAction);
            _modes = new ModeWorkspace(_widgets, _gaming, _dock, _notch, _outputAudio, profile =>
                Change(_settings with { Modes = _settings.Modes.Select(item => item.Id == profile.Id ? profile : item).ToArray() }));
            _modes.SetupRequested += _notch.OpenMode;
            _modes.SettingsRequested += id => { OpenSettings(); _settingsWindow?.ShowMode(id); };
            _modes.Changed += RefreshFocusDock;
            _notch.Modes = _modes;
            _modes.Changed += _notch.PresentMode;
            _modes.Changed += () => _settingsWindow?.UpdateActiveProfile(_modes.Current);
            _widgets.TimerChanged += RefreshFocusDock;
            _taskbar = new TaskbarSession(RefreshTaskbarSession);
            _dock.TaskbarRestoreRequested += _taskbar.Restore;
            _dock.CatalogChanged += Render;
            _dock.FullscreenChanged += _notch.FullscreenChanged;
            _dock.FullscreenChanged += _ =>
            {
                if (_gaming is { Active: true, Options.Placement: GamingPlacement.PreferSecondDisplay }) Queue(Render);
            };
            _dock.GameTargetChanged += _gaming.SelectTarget;
            _signals = new DesktopSignals();
            _signals.DisplaysChanged += () => Queue(RefreshDisplays);
            _signals.AppearanceChanged += () => Queue(Render);
            _signals.Suspending += () => Queue(() => { _modes.Stop(); _gaming.Suspend(true); _privacy.StopPreview(); _dock.ResetLearningContext(); });
            _signals.SessionLocked += () => Queue(() => { _modes.Stop(); _privacy.StopPreview(); _dock.ResetLearningContext(); });
            _signals.Resumed += () => Queue(() =>
            {
                _gaming.Suspend(false);
                RefreshDisplays();
                _notch.Resume();
                _productivity.Recheck();
            });
            _signals.TimeChanged += () => Queue(() =>
            {
                TimeZoneInfo.ClearCachedData();
                _notch?.RefreshClock();
                _dock.RefreshClock();
                _productivity.Recheck();
            });
            _tray = new TrayControl(Brand.TrayIcon(), () => Queue(OpenSettings),
                () => Queue(() => Change(_settings with { ShowNotch = !_settings.ShowNotch })),
                () => Queue(() => Change(_settings with { ShowDock = !_settings.ShowDock })),
                () => Queue(() => ExitApplication()),
                () => Queue(() => _dock.ShowLibrary()));
            _instance.Listen(() => Queue(OpenSettings));
            RefreshDisplays();
            if (!background && !_settings.StartInBackground)
                OpenSettings();
            _log.Write("Oberflächen bereit.");
        }
        catch (Exception ex)
        {
            _log?.Write("Start fehlgeschlagen.", ex);
            MessageBox.Show(Ui.Text("NexShell konnte nicht gestartet werden."), "NexShell", MessageBoxButton.OK, MessageBoxImage.Error);
            ExitApplication(1);
        }
    }

    private void Queue(Action action)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (!_ending && !Dispatcher.HasShutdownStarted)
                action();
        });
    }

    private void RefreshDisplays()
    {
        var displays = NativeWindows.GetDisplays();
        _displays = displays;
        Render();
    }

    private void Render()
    {
        if (_ending || _theme is null || _signals is null)
            return;
        Ui.Apply(Resources, _settings.Customization.Language);
        _theme.Apply(_settings, _settings.Theme == AppearanceMode.System && _signals.IsDark,
            _signals.AccentColor);
        _gaming?.Update(_settings.Gaming, _settings.ShowNotch);
        _privacy?.Update(_settings.ShowNotch ? _settings.Privacy : _settings.Privacy with { Camera = false, Obs = false, Indicators = false, Twitch = false, YouTube = false });
        var (notch, dock) = Targets();
        bool animate = Theme.Animate(_settings);
        FluidScroll.Animate = animate;
        _tray?.Update(_settings.ShowNotch, _settings.ShowDock);
        _tray?.SetLanguage(Ui.German);

        _productivity?.Update(_settings);
        _modes?.Update(_settings);
        RefreshFocusDock();
        _dock?.Update(_settings, dock, notch is not null, animate, _displays);
        _notch?.Update(_settings, notch, dock, animate, _dock?.Fullscreen, _dock?.Catalog ?? []);
        UpdateShortcuts();
        _settingsWindow?.Update(_settings, _displays, notch, dock, _theme.IsDark, _dock?.Catalog ?? []);
        if (_notch?.Selection is { } selection)
            _settingsWindow?.UpdateMediaControls(selection.Item, selection.Count);
        ReportStatus();
    }

    private void RefreshFocusDock() => _dock?.SetFocusHidden(_widgets?.HideDockInFocus == true || _modes?.HidesDock == true);

    private void OpenSettings()
    {
        if (_ending)
            return;
        if (_settingsWindow is null)
        {
            var window = new SettingsWindow(_preview);
            if (_dock is { } dockWorkspace) window.AppIcon = dockWorkspace.GetIcon;
            window.UpdateActiveProfile(_modes?.Current);
            window.Changed += Change;
            window.ToggleNotch += () => _notch?.ToggleExpanded();
            window.MediaControl += action => _notch?.Use(action);
            window.NextMediaSource += () => _notch?.CycleSource();
            window.OpenProgram += key => _ = _dock?.Launch(key);
            window.OpenLibrary += () => _dock?.ShowLibrary();
            window.ClearLauncherLearning += () => _dock?.ClearLearning();
            window.TaskbarTrial += StartTaskbarTrial;
            window.TaskbarKeep += () => _taskbar?.Keep();
            window.TaskbarRestore += () => _taskbar?.Restore();
            window.EditShortcut += editing => { _editingShortcut = editing; UpdateShortcuts(); };
            window.RetryShortcuts += () => UpdateShortcuts(retry: true);
            window.StartupChanged += ConfigureStartup;
            window.OpenLogs += OpenLogs;
            window.ResetAll += ResetAll;
            window.OpenPhone += () => _notch?.OpenPhone();
            window.ClearPhone += () =>
            {
                _phone?.Clear();
                Change(_settings with { Phone = new() });
            };
            window.OpenGaming += () => _notch?.OpenGaming();
            window.ActivateMode += id => { if (_modes is { } modes) _ = modes.Activate(id); };
            window.StopMode += () => _modes?.Stop();
            window.ProfileTasks = () => _productivity?.Tasks ?? [];
            window.OpenPrivacy += () => _notch?.OpenPrivacy();
            window.ObsPassword += value => _privacy?.SavePassword(value);
            window.ChatCredential += (provider, target, token) => _privacy?.Chat.Configure(provider, target, token);
            window.OpenWidget += view => _notch?.OpenWidgets(view);
            window.ClearWeather += () => _widgets?.ClearWeather();
            window.OpenProductivity += module => OpenProductivity(module);
            window.ClearProductivity += module =>
            {
                _notch?.CloseProductivity(module);
                _productivity?.Clear(module);
            };
            window.ExitRequested += () => ExitApplication();
            window.Closed += (_, _) =>
            {
                _settingsWindow = null;
                _editingShortcut = false;
                if (!_ending) UpdateShortcuts();
            };
            _settingsWindow = window;
            var (notch, dock) = Targets();
            window.Update(_settings, _displays, notch, dock, _theme?.IsDark == true, _dock?.Catalog ?? []);
            UpdateShortcuts();
            if (_notch?.Selection is { } selection)
                window.UpdateMediaControls(selection.Item, selection.Count);
            ReportStatus();
            window.Show();
            RefreshTaskbarSession();
        }
        if (_settingsWindow.WindowState == WindowState.Minimized)
            _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
    }

    private void OpenProductivity(ProductivityModule module, bool create = false) =>
        _notch?.OpenProductivity(module, create);

    private void StartTaskbarTrial()
    {
        if (_taskbar is not { CanStart: true } session || !_settings.ShowDock || _dock is null) return;
        var (handle, height) = _dock.PrepareTaskbarTrial();
        session.Start(handle, height);
        RefreshTaskbarSession();
    }

    private void RefreshTaskbarSession()
    {
        if (_ending || _taskbar is not { } session) return;
        if (!_settings.ShowDock && session.Running) session.Restore();
        if (session.Ready && Targets().Dock is { } display)
            _dock?.UpdateTaskbarSession(session.Running, session.Ready, display);
        else
            _dock?.UpdateTaskbarSession(session.Running, false, null);
        _settingsWindow?.PaintTaskbarTrial(session.Status, _settings.ShowDock && session.CanStart,
            session.Ready && !session.Confirmed);
    }

    private (Display? Notch, Display? Dock) Targets()
    {
        var notch = OverlayPlacement.ResolveTarget(_displays, _settings.NotchMonitorId, _settings.MonitorId);
        if (_gaming is { Active: true, Options.Placement: GamingPlacement.PreferSecondDisplay } && _dock?.Fullscreen is { } area
            && notch is not null && OverlayPlacement.ContainsCenter(area, notch.WorkArea))
            notch = _displays.FirstOrDefault(display => !OverlayPlacement.ContainsCenter(area, display.WorkArea)) ?? notch;
        return (notch, OverlayPlacement.ResolveTarget(_displays, _settings.DockMonitorId, _settings.MonitorId));
    }

    private void UpdateShortcuts(bool retry = false)
    {
        var settings = _editingShortcut ? _settings with { GlobalShortcuts = false } : _settings;
        _hotkeys?.Update(settings, retry);
        _settingsWindow?.UpdateServices(_hotkeys?.States, _startupEnabled);
    }

    private void InvokeShortcut(ShortcutAction action)
    {
        switch (action)
        {
            case ShortcutAction.Notch: _notch?.ToggleExpanded(); break;
            case ShortcutAction.Dock: Change(_settings with { ShowDock = !_settings.ShowDock }); break;
            case ShortcutAction.Search: _dock?.ShowLibrary(); break;
            case ShortcutAction.Settings: OpenSettings(); break;
            case ShortcutAction.PlayPause: _notch?.Use(MediaAction.Toggle); break;
            case ShortcutAction.Next: _notch?.Use(MediaAction.Next); break;
            case ShortcutAction.Previous: _notch?.Use(MediaAction.Previous); break;
            case ShortcutAction.Shelf: OpenProductivity(ProductivityModule.Shelf); break;
            case ShortcutAction.Clipboard: OpenProductivity(ProductivityModule.Clipboard); break;
            case ShortcutAction.Notes: OpenProductivity(ProductivityModule.Notes); break;
            case ShortcutAction.NewNote: OpenProductivity(ProductivityModule.Notes, create: true); break;
            case ShortcutAction.Tasks: OpenProductivity(ProductivityModule.Tasks); break;
            case ShortcutAction.Widgets: _notch?.OpenWidgets(WidgetView.Overview, keyboard: true); break;
            case ShortcutAction.WidgetCalendar: _notch?.OpenWidgets(WidgetView.Calendar, keyboard: true); break;
            case ShortcutAction.WidgetFocus: _notch?.OpenWidgets(WidgetView.Focus, keyboard: true); break;
            case ShortcutAction.ToggleFocus: _modes?.Toggle(ModeKind.Focus); break;
            case ShortcutAction.Performance: _notch?.OpenGaming(); break;
            case ShortcutAction.Gaming: _modes?.Toggle(ModeKind.Gaming); break;
            case ShortcutAction.Microphone: _privacy?.ToggleMic(); break;
            case ShortcutAction.Measure: _gaming?.ToggleSession(); break;
        }
    }

    private bool ReadStartup()
    {
        if (_preview) return false;
        try { return UserStartup.IsEnabled(); }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or InvalidOperationException or System.Security.SecurityException)
        {
            _log?.Write("Windows-Autostart konnte nicht gelesen werden.", ex);
            return false;
        }
    }

    private void ConfigureStartup(bool enabled)
    {
        if (_preview) return;
        try { UserStartup.SetEnabled(enabled); }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or InvalidOperationException or System.Security.SecurityException)
        {
            ReportAction("Windows-Autostart konnte nicht geändert werden.", ex);
        }
        _startupEnabled = ReadStartup();
        UpdateShortcuts();
    }

    private void OpenLogs()
    {
        try
        {
            Directory.CreateDirectory(_profile);
            using var explorer = Process.Start(new ProcessStartInfo(_profile) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            ReportAction("Das Log-Verzeichnis konnte nicht geöffnet werden.", ex);
        }
    }

    private void ResetAll()
    {
        if (_readOnly)
        {
            ReportStatus();
            return;
        }
        if (_startupEnabled) ConfigureStartup(false);
        Change(new AppSettings { WelcomeDismissed = true });
    }

    private void Change(AppSettings settings)
    {
        if (_taskbar is { Running: true } session &&
            (!settings.ShowDock || settings.DockMonitorId != _settings.DockMonitorId || settings.MonitorId != _settings.MonitorId ||
             settings.TaskbarIntegration != _settings.TaskbarIntegration || settings.DockScale != _settings.DockScale ||
             settings.ReserveReplacementDockSpace != _settings.ReserveReplacementDockSpace ||
             settings.Customization.Dock != _settings.Customization.Dock))
        {
            session.Restore();
            _dock?.UpdateTaskbarSession(false, false, null);
        }
        _settings = settings.Normalize();
        _actionMessage = null;
        _dirty = !_readOnly;
        if (_dirty)
        {
            _saveTimer.Stop();
            _saveTimer.Start();
        }
        Render();
    }

    private void ReportAction(string message, Exception? error)
    {
        _log?.Write(message, error);
        _actionMessage = message;
        ReportStatus();
    }

    private void SaveTick(object? sender, EventArgs e)
    {
        _saveTimer.Stop();
        Persist();
    }

    private void Persist()
    {
        if (!_dirty || _store is null)
            return;
        try
        {
            _store.Save(_settings);
            _dirty = false;
            _storageMessage = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _log?.Write("Einstellungen konnten nicht gespeichert werden.", ex);
            _storageMessage = "Einstellungen konnten nicht gespeichert werden. Prüfe den Zugriff auf das Benutzerprofil.";
        }
        ReportStatus();
    }

    private void ReportStatus() => _settingsWindow?.Report((_actionMessage ?? _storageMessage) is { } message ? Ui.Text(message) : null);

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log?.Write("Unerwarteter Anwendungsfehler.", e.Exception);
        e.Handled = true;
        if (!_ending)
        {
            MessageBox.Show(Ui.Text("NexShell wird nach einem unerwarteten Fehler beendet."), "NexShell", MessageBoxButton.OK, MessageBoxImage.Error);
            ExitApplication(1);
        }
    }

    private void ExitApplication(int exitCode = 0)
    {
        if (_ending) return;
        _ending = true;
        Shutdown(exitCode);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _ending = true;
        _saveTimer.Stop();
        _saveTimer.Tick -= SaveTick;
        Persist();
        _taskbar?.Shutdown();
        _modes?.Dispose();
        _dock?.Dispose();
        _notch?.Dispose();
        _widgets?.Dispose();
        _phone?.Dispose();
        _gaming?.Dispose();
        _privacy?.Dispose();
        _productivity?.Dispose();
        _hotkeys?.Dispose();
        _signals?.Dispose();
        _tray?.Dispose();
        DispatcherUnhandledException -= OnUnhandled;
        _log?.Write($"Beendet, Exitcode {e.ApplicationExitCode}.");
        _instance?.Dispose();
        base.OnExit(e);
    }
}
