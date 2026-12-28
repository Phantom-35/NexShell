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
    private MenuBarWorkspace? _bar;
    private TaskbarSession? _taskbar;
    private WindowButtons? _windowButtons;
    private string[] _windowButtonsExcluded = [];
    private EdgePeek? _peek;
    private ModeWorkspace? _modes;
    private SettingsWindow? _settingsWindow;
    private SearchWorkspace? _search;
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

    public App()
    {
        if (!Environment.GetCommandLineArgs().Contains("--taskbar-guard")) _ = Task.Run(SettingsStore.Warm);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is ["--restore-taskbar"] || e.Args.Length > 0 && e.Args[0] == "--taskbar-guard")
        {
            Shutdown(TaskbarGuard.Run(e.Args));
            return;
        }
        if (e.Args is ["--quit"])
        {
            SingleInstance.AskToExit();
            Shutdown();
            return;
        }
        try
        {
            // A session that ended on an error hands over. It still holds the mutex and the taskbar for a moment.
            int ended = Array.IndexOf(e.Args, After);
            if (ended >= 0 && ended + 1 < e.Args.Length && int.TryParse(e.Args[ended + 1], out int previous)) WaitFor(previous);
            _arguments = e.Args.Where((_, position) => ended < 0 || position != ended && position != ended + 1).ToArray();
            bool background = e.Args.Contains("--background", StringComparer.OrdinalIgnoreCase);
            if (Array.IndexOf(e.Args, "--preview-profile") is int index && index >= 0)
            {
                if (index + 1 >= e.Args.Length || !Path.IsPathFullyQualified(e.Args[index + 1]))
                    throw new ArgumentException("Expected an absolute developer profile directory.");
                _profile = Path.GetFullPath(e.Args[index + 1]);
                _preview = true;
            }
            bool early = e.Args.Contains(UserStartup.Early, StringComparer.OrdinalIgnoreCase);
            if (early && !ReadStartup())
            {
                // The user turned the entry off in Windows.
                try { _ = UserStartup.Align(early: false); } catch (InvalidOperationException) { }
                Shutdown();
                return;
            }
            _instance = new SingleInstance();
            if (!_instance.IsOwner)
            {
                if (!background) _instance.SignalOwner();
                ExitApplication();
                return;
            }

            _log = new SessionLog(_profile);
            _log.Write("Start.");
            if (!_preview) _ = Task.Run(UpdateDownload.CollectStale);
            DispatcherUnhandledException += OnUnhandled;
            AppDomain.CurrentDomain.UnhandledException += OnLost;
            FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
                new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(System.Globalization.CultureInfo.CurrentUICulture.IetfLanguageTag)));
            _store = new SettingsStore(_profile);
            var loaded = _store.Load();
            _settings = loaded.Value;
            Ui.Apply(Resources, _settings.Customization.Language);
            _readOnly = loaded.Status == SettingsLoadStatus.TooNew;
            // Left over from a session that could not clean up. A new guard does this itself before it takes over.
            if (!_preview && !(_settings.ReplaceTaskbar && _settings.ShowDock)) _ = Task.Run(TaskbarGuard.RestoreManually);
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
            if (early) UserStartup.WaitForDesktop(TimeSpan.FromSeconds(20));
            _taskbar = new TaskbarSession(RefreshTaskbarSession, KeepWindowsTaskbar);
            // Its own process needs some time to start. It waits for the Dock before it takes the taskbar away.
            if (!_preview && _settings.ReplaceTaskbar && _settings.ShowDock) _taskbar.Want(true);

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
            _notch.ControlsChanged += (media, count) =>
            {
                _bar?.SetMedia(media);
                _dock?.SetMedia(media);
            };
            _dock = new DockWorkspace(_profile, _outputAudio, OpenSettings,
                () => { OpenSettings(); _settingsWindow?.ShowTaskbar(); },
                () => { OpenSettings(); _settingsWindow?.ShowLauncherPreferences(); }, Change, ReportAction);
            // It stands at its final place from the first moment instead of moving down when the taskbar is gone.
            if (_taskbar.Wanted) _dock.UpdateReplacement(true);
            _bar = new MenuBarWorkspace(_dock, _outputAudio, OpenSettings,
                () => { OpenSettings(); _settingsWindow?.ShowUpdates(); }, ReportAction, reserve: !_preview);
            _bar.Search = _search = new SearchWorkspace(_dock, ReportAction);
            _bar.MediaRequested += _notch.Use;
            _bar.FocusRequested += () => _modes?.Toggle(ModeKind.Focus);
            _modes = new ModeWorkspace(_widgets, _gaming, _dock, _notch, _outputAudio, profile =>
                Change(_settings with { Modes = _settings.Modes.Select(item => item.Id == profile.Id ? profile : item).ToArray() }));
            _modes.SetupRequested += _notch.OpenMode;
            _modes.SettingsRequested += id => { OpenSettings(); _settingsWindow?.ShowMode(id); };
            _modes.Changed += RefreshFocusDock;
            _notch.Modes = _modes;
            _modes.Changed += _notch.PresentMode;
            _modes.Changed += () => _settingsWindow?.UpdateActiveProfile(_modes.Current);
            _widgets.TimerChanged += RefreshFocusDock;
            _dock.TaskbarRestoreRequested += KeepWindowsTaskbar;
            _dock.MediaRequested += _notch.Use;
            _dock.FocusRequested += () => _modes?.Toggle(ModeKind.Focus);
            _modes.Changed += ShowFocusState;
            _dock.CatalogChanged += Render;
            _dock.FullscreenChanged += _notch.FullscreenChanged;
            _dock.FullscreenChanged += _ =>
            {
                UpdateShortcuts();
                if (_gaming is { Active: true, Options.Placement: GamingPlacement.PreferSecondDisplay }) Queue(Render);
            };
            _dock.GameTargetChanged += _gaming.SelectTarget;
            _signals = new DesktopSignals();
            _signals.DisplaysChanged += () => Queue(() => { RefreshDisplays(); _displayCheck.Stop(); _displayCheck.Start(); });
            _displayCheck.Tick += (_, _) => { _displayCheck.Stop(); if (!_ending && !_displays.SequenceEqual(NativeWindows.GetDisplays())) RefreshDisplays(); };
            _signals.AppearanceChanged += () => Queue(Render);
            // A mode survives the lock screen and standby. Only the user or the end of the game ends it.
            _signals.Suspending += () => Queue(() => { _gaming.Suspend(true); _privacy.StopPreview(); _dock.ResetLearningContext(); });
            _signals.SessionLocked += () => Queue(() => { _privacy.StopPreview(); _dock.ResetLearningContext(); });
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
                _bar?.RefreshClock();
                _productivity.Recheck();
            });
            _tray = new TrayControl(Brand.TrayIcon(), () => Queue(OpenSettings),
                () => Queue(() => Change(_settings with { ShowNotch = !_settings.ShowNotch })),
                () => Queue(() => Change(_settings with { ShowDock = !_settings.ShowDock })),
                () => Queue(() => ExitApplication()),
                () => Queue(() => _dock.ShowLibrary()),
                () => Queue(() => Change(_settings with { ReplaceTaskbar = !_settings.ReplaceTaskbar })),
                () => Queue(() => Change(_settings with { WindowButtons = !_settings.WindowButtons })),
                () => Queue(() => Change(_settings with { MenuBar = !_settings.MenuBar })));
            _instance.Listen(() => Queue(OpenSettings));
            _instance.ListenForExit(() => Queue(() => ExitApplication()));
            RefreshDisplays();
            if (!background && !_settings.StartInBackground)
                OpenSettings();
            _log.Write("Oberflächen bereit.");
            if (!_preview) _ = AlignStartup(TimeSpan.FromSeconds(6), report: false);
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

    // Windows reports a display before it has its final size, above all after standby.
    private readonly DispatcherTimer _displayCheck = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(1500) };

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
        LiquidLens.Enabled = _settings.Customization.LiquidGlass;
        LiveScene.Enabled = _settings.Customization is { LiquidGlass: true, LiveGlass: true };
        _theme.Apply(_settings, _settings.Theme == AppearanceMode.System && _signals.IsDark,
            _signals.AccentColor);
        _gaming?.Update(_settings.Gaming, _settings.ShowNotch);
        _privacy?.Update(_settings.ShowNotch ? _settings.Privacy : _settings.Privacy with { Camera = false, Obs = false, Indicators = false, Twitch = false, YouTube = false });
        var (notch, dock) = Targets();
        bool animate = Theme.Animate(_settings);
        FluidScroll.Animate = animate;
        _tray?.Update(_settings.ShowNotch, _settings.ShowDock, _settings.ReplaceTaskbar, _settings.WindowButtons, _settings.MenuBar);
        _tray?.SetLanguage(Ui.German);

        _modes?.Update(_settings);
        ShowFocusState();
        RefreshFocusDock();
        _dock?.Update(_settings, dock, notch is not null, animate, _displays);
        _bar?.Update(_settings, _displays, animate);
        _search?.Update(_settings, _displays, animate);
        _dock?.UseMenuBar(_bar?.Shown == true);
        // Only the Island shows these. The Dock does not wait for the calendars.
        _productivity?.Update(_settings);
        // The Dock is on screen before the taskbar leaves.
        _taskbar?.Want(!_preview && _settings.ReplaceTaskbar && _settings.ShowDock && dock is not null);
        UpdateWindowButtons();
        _notch?.Update(MenuBarWorkspace.Island(_settings), MenuBarWorkspace.Island(_settings, notch), dock, animate, _dock?.Fullscreen, _dock?.Programs ?? []);
        UpdateShortcuts();
        _settingsWindow?.Update(_settings, _displays, notch, dock, _theme.IsDark, _dock?.Catalog ?? []);
        ReportStatus();
    }

    private void UpdateWindowButtons()
    {
        if (!_settings.WindowButtons || _ending)
        {
            _windowButtons?.Dispose();
            _windowButtons = null;
            _peek?.Dispose();
            _peek = null;
            return;
        }
        if (_windowButtons is null)
        {
            _windowButtonsExcluded = _settings.WindowButtonsExcluded;
            _windowButtons = new WindowButtons(_windowButtonsExcluded);
            _windowButtons.ProgramsChanged += () => Queue(() => _settingsWindow?.PaintWindowButtons(_windowButtons?.Programs ?? []));
            _peek = new EdgePeek(visible => _dock?.Peek(visible), visible => { _notch?.Peek(visible); _bar?.Peek(visible); });
        }
        else if (!_windowButtonsExcluded.SequenceEqual(_settings.WindowButtonsExcluded))
        {
            _windowButtonsExcluded = _settings.WindowButtonsExcluded;
            _windowButtons.Exclude(_windowButtonsExcluded);
        }
    }

    private void ShowFocusState()
    {
        bool? active = _modes?.Available(ModeKind.Focus) == true ? _modes.Current?.Profile.Kind == ModeKind.Focus : null;
        _dock?.SetFocusMode(active);
        _bar?.SetFocusMode(active);
    }

    private void RefreshFocusDock() => _dock?.SetFocusHidden(_widgets?.HideDockInFocus == true || _modes?.HidesDock == true);

    private void OpenSettings()
    {
        if (_ending)
            return;
        if (_settingsWindow is null)
        {
            var window = new SettingsWindow(_preview) { DockSpace = _settings.ShowDock && !_settings.DockAutoHide ? 84 * _settings.DockScale / 100d : 0 };
            if (_dock is { } dockWorkspace) window.AppIcon = dockWorkspace.GetIcon;
            window.UpdateActiveProfile(_modes?.Current);
            window.Changed += Change;
            window.OpenProgram += key => _ = _dock?.Launch(key);
            window.NeedApps += () => _dock?.RefreshCatalog();
            window.ClearLauncherLearning += () => _dock?.ClearLearning();
            window.TaskbarRestore += RestoreTaskbar;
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
            window.ObsPassword += value => _privacy?.SavePassword(value);
            window.ChatCredential += (provider, target, token) => _privacy?.Chat.Configure(provider, target, token);
            window.OpenWidget += view => _notch?.OpenWidgets(view);
            window.ClearProductivity += module =>
            {
                _notch?.CloseProductivity(module);
                _productivity?.Clear(module);
            };
            window.ExitRequested += () => ExitApplication();
            window.Closed += (_, _) =>
            {
                _settingsWindow = null;
                _dock?.ShowOwn(0);
                _editingShortcut = false;
                if (!_ending) UpdateShortcuts();
            };
            _settingsWindow = window;
            var (notch, dock) = Targets();
            window.Update(_settings, _displays, notch, dock, _theme?.IsDark == true, _dock?.Catalog ?? []);
            UpdateShortcuts();
            ReportStatus();
            window.Show();
            // Its own events reach nobody else, so the Dock hears from here when it moves to the front or leaves.
            nint handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            void Tell(object? sender, EventArgs e) => _dock?.ShowOwn(handle);
            window.Activated += Tell;
            window.Deactivated += Tell;
            window.StateChanged += Tell;
            _dock?.ShowOwn(handle);
            RefreshTaskbarSession();
            window.PaintWindowButtons(_windowButtons?.Programs ?? []);
        }
        if (_settingsWindow.WindowState == WindowState.Minimized)
            _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
    }

    private void OpenProductivity(ProductivityModule module, bool create = false) =>
        _notch?.OpenProductivity(module, create);

    private void KeepWindowsTaskbar()
    {
        if (!_ending && _settings.ReplaceTaskbar) Change(_settings with { ReplaceTaskbar = false });
    }

    private void RestoreTaskbar()
    {
        KeepWindowsTaskbar();
        // Also clears what an earlier, interrupted session left behind.
        if (_taskbar?.Ready != true) _ = Task.Run(TaskbarGuard.RestoreManually);
    }

    private void RefreshTaskbarSession()
    {
        if (_ending || _taskbar is not { } session) return;
        _dock?.UpdateReplacement(session.Ready);
        _settingsWindow?.PaintTaskbar(session.Status);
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
        _hotkeys?.Update(settings, retry, fullscreen: _dock?.Fullscreen is not null);
        _settingsWindow?.UpdateServices(_hotkeys?.States, _startupEnabled);
    }

    private void InvokeShortcut(ShortcutAction action)
    {
        switch (action)
        {
            case ShortcutAction.Notch: _notch?.ToggleExpanded(keyboard: true); break;
            case ShortcutAction.Dock: Change(_settings with { ShowDock = !_settings.ShowDock }); break;
            case ShortcutAction.Search: _dock?.ShowLibrary(); break;
            case ShortcutAction.Find: _search?.Toggle(); break;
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

    // Versions from 0.33.0 to 0.33.4 created the task for everyone. It goes unless the setting asks for it.
    private async Task AlignStartup(TimeSpan delay, bool report)
    {
        await Task.Delay(delay);
        bool early = _settings.EarlyStartup, done = false;
        try { done = await Task.Run(() => UserStartup.Align(early)); }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        if (report && !done && !_ending) ReportAction(NoEarlyStartup, null);
    }

    private const string NoEarlyStartup = "Windows hat den schnelleren Start nicht eingerichtet. NexShell startet weiter normal mit Windows.";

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
        try { if (!UserStartup.SetEnabled(enabled, _settings.EarlyStartup)) ReportAction(NoEarlyStartup, null); }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or InvalidOperationException or System.Security.SecurityException)
        {
            ReportAction("Windows-Autostart konnte nicht geändert werden.", ex);
        }
        _startupEnabled = ReadStartup();
        if (enabled && UserStartup.Blocked)
            ReportAction("Windows hat den Autostart von NexShell abgeschaltet. Schalte ihn im Task-Manager unter Autostart wieder ein.", null);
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
        bool startup = settings.EarlyStartup != _settings.EarlyStartup;
        settings = settings.Normalize();
        if (!_preview && TaskbarIntegration.SpaceChanges(_settings, settings)) DesktopIcons.KeepPlaces();
        _settings = settings;
        _actionMessage = null;
        if (startup && !_preview) _ = AlignStartup(TimeSpan.Zero, report: true);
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
            _saveTimer.Interval = TimeSpan.FromMilliseconds(350);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            if (_storageMessage is null) _log?.Write("Einstellungen konnten nicht gespeichert werden.", ex);
            // A backup or virus scanner may hold the file for a moment.
            if (ex is not InvalidOperationException && !_ending)
            {
                _saveTimer.Interval = TimeSpan.FromSeconds(5);
                _saveTimer.Start();
            }
            _storageMessage = "Einstellungen konnten nicht gespeichert werden. Prüfe den Zugriff auf das Benutzerprofil.";
        }
        ReportStatus();
    }

    private void ReportStatus() => _settingsWindow?.Report((_actionMessage ?? _storageMessage) is { } message ? Ui.Text(message) : null);

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log?.Write("Unerwarteter Anwendungsfehler.", e.Exception);
        e.Handled = true;
        if (_ending || _failing) return;
        var answer = _faults.Next(Environment.TickCount64, e.Exception is OutOfMemoryException);
        if (answer == FaultAnswer.GoOn) return;
        if (answer == FaultAnswer.Restart)
        {
            _restart = true;
            ExitApplication(1);
        }
        else
        {
            // The box lets other work go on, and the same error may come again below it.
            _failing = true;
            MessageBox.Show(Ui.Text("NexShell wird nach einem unerwarteten Fehler beendet."), "NexShell", MessageBoxButton.OK, MessageBoxImage.Error);
            ExitApplication(1);
        }
    }

    private const string After = "--after";
    private readonly FaultPolicy _faults = new(Environment.TickCount64);
    private string[] _arguments = [];
    private bool _restart, _failing;

    // Nothing can stop the end of the process here. The next session starts by itself and waits for it.
    private void OnLost(object sender, UnhandledExceptionEventArgs e)
    {
        _log?.Write("Unerwarteter Anwendungsfehler.", e.ExceptionObject as Exception);
        if (!_ending && _faults.Next(Environment.TickCount64, fatal: true) == FaultAnswer.Restart) StartAgain();
    }

    private void StartAgain()
    {
        if (Environment.ProcessPath is not { } program) return;
        var start = new System.Diagnostics.ProcessStartInfo(program) { UseShellExecute = false };
        foreach (string argument in _arguments.Where(item => !item.Equals("--background", StringComparison.OrdinalIgnoreCase))
            .Concat(["--background", After, Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture)])) start.ArgumentList.Add(argument);
        try { using var next = System.Diagnostics.Process.Start(start); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { _log?.Write("Neustart fehlgeschlagen.", ex); }
    }

    private static void WaitFor(int process)
    {
        try
        {
            using var previous = System.Diagnostics.Process.GetProcessById(process);
            previous.WaitForExit(10_000);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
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
        // One that fails must not keep the others from tidying up, or the restart from happening.
        foreach (var part in new IDisposable?[] { _taskbar, _windowButtons, _peek, _modes, _search, _bar, _dock, _notch, _widgets, _phone, _gaming, _privacy, _productivity, _hotkeys, _signals, _tray })
            try { part?.Dispose(); }
            catch (Exception ex) { _log?.Write("Aufräumen unvollständig.", ex); }
        DispatcherUnhandledException -= OnUnhandled;
        _log?.Write($"Beendet, Exitcode {e.ApplicationExitCode}.");
        _instance?.Dispose();
        if (_restart) StartAgain();
        base.OnExit(e);
    }
}
