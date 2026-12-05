using System.Windows;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal sealed class DockWorkspace(string profile, OutputAudio outputAudio, Action openSettings, Action openLauncherSettings,
    Action<AppSettings> save, Action<string, Exception?> report) : IDisposable
{
    private readonly LauncherLearning _learning = new(profile, () => report("Launcher-Nutzungsdaten sind nicht verfügbar.", null));
    private readonly DispatcherTimer _settle = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(110) };
    private readonly DispatcherTimer _gameWatch = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
    private WindowTracker? _tracker;
    private ShellApps? _shell;
    private DockIcons? _icons;
    private DockWindow? _window;
    private AppLibrary? _library;
    private AppSettings _settings = new();
    private bool _focusHidden;
    private bool _replacementPending;
    private bool _replacingTaskbar;
    private PixelRect? _taskbarTarget;
    public event Action? TaskbarRestoreRequested;

    internal (nint Handle, int Height) PrepareTaskbarTrial()
    {
        if (!_settings.ShowDock || _display is null) return default;
        _replacementPending = true;
        Render();
        _taskbarTarget = _window is { OverlayHandle: not 0 } window ? NativeWindows.MonitorBounds(window.OverlayHandle) : null;
        return (_window?.OverlayHandle ?? 0, _window?.TaskbarHeight ?? 0);
    }

    internal void UpdateTaskbarSession(bool pending, bool active, Display? display)
    {
        if ((_replacementPending, _replacingTaskbar) == (pending, active)) return;
        (_replacementPending, _replacingTaskbar) = (pending, active);
        if (!pending) _taskbarTarget = null;
        if (display is not null) _display = display;
        Render();
    }

    internal void SetFocusHidden(bool hidden)
    {
        if (_focusHidden == hidden) return;
        _focusHidden = hidden;
        if (hidden) _window?.DismissLibrary();
        Render();
    }
    private TrackedWindow[] _windows = [];
    private PixelRect? _fullscreen;
    private Display? _display;
    private bool _notchOnDisplay;
    private string _status = "";
    private bool _animate;
    private bool _loaded;
    private bool _loading;
    private bool _disposed;
    private bool _tracksApps;
    private bool _windowsDirty;

    public InstalledApp[] Catalog { get; private set; } = [];
    public event Action? CatalogChanged;
    public event Action<PixelRect?>? FullscreenChanged;
    public PixelRect? Fullscreen => _fullscreen;
    public event Action<GameTarget?>? GameTargetChanged;
    private GameTarget? _gameTarget;

    private DockIcons Icons => _icons ??= new DockIcons(Shell);
    internal Task<System.Windows.Media.ImageSource?> GetIcon(string key, string? executable) => Icons.Get(key, executable);
    private ShellApps Shell => _shell ??= new ShellApps();

    public void Update(AppSettings settings, Display? display, bool notchOnDisplay, bool animate)
    {
        if (_disposed)
            return;
        _settings = settings;
        _learning.Enable(settings.LauncherLearning && settings.ShowDock && display is not null);
        bool displayChanged = _display != display;
        _display = display;
        _notchOnDisplay = notchOnDisplay;
        _animate = animate;
        UpdateTracking();
        WatchGamingTarget();
        if (displayChanged) ReadWindows();
        ReadGameTarget();
        Render();
        if (settings.ShowDock && display is not null && !_loaded && !_loading)
            _ = LoadCatalog();
    }

    private void UpdateTracking()
    {
        bool apps = _settings.ShowDock && _display is not null || _library is not null;
        bool notch = _settings.ShowNotch && (_settings.NotchHideFullscreen || _settings.Gaming.Gaming || _settings.Gaming.Monitor) && _notchOnDisplay;
        bool required = !_disposed && (apps || notch);
        if (_tracker is not null && (!required || _tracksApps != apps))
        {
            _settle.Stop();
            _settle.Tick -= Reconcile;
            _tracker.Changed -= OnWindowEvent;
            _tracker.GeometryChanged -= ScheduleReconcile;
            _tracker.Dispose();
            _tracker = null;
            _windowsDirty = false;
            _windows = [];
        }

        if (_tracker is null && required)
        {
            _tracksApps = apps;
            _tracker = new WindowTracker(foregroundOnly: !apps);
            _tracker.Changed += OnWindowEvent;
            _tracker.GeometryChanged += ScheduleReconcile;
            _settle.Tick += Reconcile;
            if (!_tracker.HasHooks)
                report("Einige Windows-Fensterereignisse sind nicht verfügbar.", null);
            ReadWindows();
        }
        else if (!required)
            ApplyFullscreen(null);
    }

    private void OnWindowEvent()
    {
        _windowsDirty = true;
        ScheduleReconcile();
    }

    private void ScheduleReconcile()
    {
        if (!_settle.IsEnabled)
            _settle.Start();
    }

    private void ReadWindows()
    {
        if (_tracker is null)
            return;
        if (_tracksApps)
        {
            var snapshot = _tracker.Capture();
            _windows = snapshot.Windows;
            ApplyFullscreen(snapshot.Fullscreen);
        }
        else
            ApplyFullscreen(_tracker.CaptureFullscreen());
    }

    private void ApplyFullscreen(PixelRect? area)
    {
        if (_fullscreen == area)
            return;
        _fullscreen = area;
        if (!_disposed)
            FullscreenChanged?.Invoke(area);
    }

    private void Reconcile(object? sender, EventArgs e)
    {
        _settle.Stop();
        var previous = _windows;
        var fullscreen = _fullscreen;
        if (_windowsDirty)
        {
            _windowsDirty = false;
            ReadWindows();
        }
        else
            ApplyFullscreen(_tracker?.CaptureFullscreen());
        ReadGameTarget();
        if (fullscreen != _fullscreen || !previous.SequenceEqual(_windows))
            Render();
    }

    private void WatchGamingTarget()
    {
        bool needsWatch = _settings.ShowNotch && _notchOnDisplay && _settings.Gaming.Gaming
            && (_settings.Gaming.Auto != GamingAuto.Off || _settings.Gaming.Placement == GamingPlacement.PreferSecondDisplay);
        if (_gameWatch.IsEnabled == needsWatch) return;
        if (needsWatch)
        {
            _gameWatch.Tick += CheckGameTarget;
            _gameWatch.Start();
        }
        else
        {
            _gameWatch.Stop();
            _gameWatch.Tick -= CheckGameTarget;
        }
    }

    private void CheckGameTarget(object? sender, EventArgs e)
    {
        var before = _fullscreen;
        ReadGameTarget();
        if (before != _fullscreen) Render();
    }

    private void ReadGameTarget()
    {
        if (!_settings.ShowNotch || (!_settings.Gaming.Gaming && !_settings.Gaming.Monitor)) return;
        if (_tracker is null) return;
        var target = _tracker.CaptureGameTarget(out var gameArea);
        // Keep the existing Dock geometry for windows without a suitable process.
        if (target is not null) ApplyFullscreen(gameArea);
        if (_gameTarget != target)
        {
            _gameTarget = target;
            GameTargetChanged?.Invoke(target);
        }
    }

    private void Render(bool reloadIcons = false)
    {
        if (_disposed)
            return;
        if ((!_settings.ShowDock || _display is null) && _library is null)
        {
            _window?.Suspend();
            return;
        }

        var entries = DockModel.Project(_settings.Pins, Catalog, _windows, LocalProgram.Explorer);
        if (_settings.LauncherLearning && _settings.ShowDock)
        {
            var active = entries.FirstOrDefault(entry => entry.Active && IsInstalled(entry.Key));
            var handle = active?.Windows.FirstOrDefault(window => window.Active)?.Handle ?? 0;
            _learning.Observe(active?.Key, () => NativeWindows.BelongsToWindow(NativeWindows.ForegroundWindow, handle) ? active?.Key : null);
        }
        if ((_settings.ShowDock || _library is not null) && _display is { } display)
        {
            _window ??= CreateDock();
            bool temporarilyVisible = _replacementPending && !_replacingTaskbar;
            bool hide = _library is null && !temporarilyVisible && (!_replacingTaskbar && _focusHidden || _settings.DockHideInFullscreen &&
                _fullscreen is { } area && OverlayPlacement.ContainsCenter(area, display.WorkArea));
            var presentation = _library is not null && !_settings.ShowDock ? _settings with { ShowDock = true } : _settings;
            if (_replacementPending || _replacingTaskbar) presentation = presentation with { DockAutoHide = false };
            _window.ReplacesTaskbar = _replacingTaskbar;
            _window.TaskbarTarget = _taskbarTarget;
            try { _window.Update(display, presentation, entries, _animate, hide, Icons, reloadIcons); }
            catch (System.ComponentModel.Win32Exception ex)
            {
                _window.Suspend();
                if (_replacementPending || _replacingTaskbar) TaskbarRestoreRequested?.Invoke();
                report("Das Smart Dock konnte nicht auf dem Zielbildschirm positioniert werden.", ex);
            }
        }
        else
            _window?.Suspend();

        _library?.Update(Catalog, entries, Icons, _status);
    }

    private bool IsInstalled(string key) => StringComparer.OrdinalIgnoreCase.Equals(key, LocalProgram.Explorer) ||
        Catalog.Any(app => StringComparer.OrdinalIgnoreCase.Equals(app.Key, key));

    public void ClearLearning()
    {
        _learning.Clear();
        _library?.SetSuggestions([], false, _learning.CanExclude);
    }

    public void ResetLearningContext() => _learning.ForgetContext();

    private DockWindow CreateDock()
    {
        var window = new DockWindow(outputAudio);
        window.OpenLibrary += ShowLibrary;
        window.LibraryClosed += library =>
        {
            if (_library != library) return;
            _library = null;
            window.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { UpdateTracking(); Render(); });
        };
        window.OpenSettings += openSettings;
        window.LaunchProgram += key => _ = Launch(key);
        window.TogglePin += TogglePin;
        window.MovePin += MovePin;
        window.WindowAction += UseWindow;
        window.OpenSystemPage += OpenPage;
        window.Report += message => ActionFailed(message, null);
        window.RestoreTaskbar += () => TaskbarRestoreRequested?.Invoke();
        return window;
    }

    public void ShowLibrary(bool overflow = false)
    {
        if (_disposed || _display is null) return;
        if (_library is null)
        {
            var library = new AppLibrary();
            library.RefreshRequested += () => _ = LoadCatalog();
            library.LaunchProgram += key =>
            {
                _window?.DismissLibrary();
                _ = Launch(key);
            };
            library.TogglePin += TogglePin;
            library.MovePin += MovePin;
            library.AccountSettings += () => { _window?.DismissLibrary(); OpenPage(SystemPage.Account); };
            library.PreferencesRequested += () => { _window?.DismissLibrary(); openLauncherSettings(); };
            library.ExcludeRequested += key =>
            {
                _learning.Exclude(key);
                library.RemoveSuggestion(key);
            };
            library.WindowAction += (window, minimize) =>
            {
                _window?.DismissLibrary();
                UseWindow(window, minimize);
            };
            _library = library;
            UpdateTracking();
            Render();
        }
        var candidates = Catalog.Prepend(new InstalledApp(LocalProgram.Explorer, Ui.Text("Datei-Explorer"), LocalProgram.Explorer));
        _library.SetSuggestions(_learning.Recommend(candidates, _settings.Pins.Append(LocalProgram.Explorer)),
            _settings.LauncherLearning, _learning.CanExclude);
        if (_library is { } current && _window?.PresentLibrary(current, overflow) != true)
        {
            _library = null;
            UpdateTracking();
            return;
        }
        if (!_loaded && !_loading) _ = LoadCatalog();
    }

    private async Task LoadCatalog()
    {
        if (_loading || _disposed)
            return;
        _loading = true;
        _status = "Windows-Apps werden geladen …";
        _library?.Message(_status);
        try
        {
            var apps = await Shell.DiscoverAsync();
            if (_disposed)
                return;
            Catalog = apps;
            _loaded = true;
            _status = apps.Length == 0 ? "Windows hat keine Apps gemeldet." : "";
            Icons.Clear();
            CatalogChanged?.Invoke();
            Render(reloadIcons: true);
        }
        catch (Exception ex) when (!_disposed)
        {
            _loaded = true;
            _status = "Windows-Apps konnten nicht geladen werden. Aktualisieren versucht es erneut.";
            _library?.Message(_status);
            report(_status, ex);
        }
        finally { _loading = false; }
    }

    public async Task Launch(string key)
        => _ = await LaunchCore(key);

    public async Task<(string Name, ModeActionResult Result)> LaunchFromProfile(string key, CancellationToken token)
    {
        if (!_loaded && !_loading) await LoadCatalog();
        token.ThrowIfCancellationRequested();
        var app = Catalog.FirstOrDefault(value => StringComparer.OrdinalIgnoreCase.Equals(value.Key, key));
        bool existingPin = _settings.Pins.Contains(key, StringComparer.OrdinalIgnoreCase);
        string title = app?.Name ?? DockModel.Label(key);
        if (_disposed || app is null && (!existingPin || !AppSettings.IsExecutablePath(key)))
            return (title, ModeActionResult.Unavailable);
        if (_tracker is not null) ReadWindows();
        if (_window?.IsLaunching(key) == true || _windows.Any(window =>
            window.AppId is { } id && StringComparer.OrdinalIgnoreCase.Equals(DockModel.CatalogKey(id), key) ||
            window.Executable is { } path && StringComparer.OrdinalIgnoreCase.Equals(path, app?.Executable ?? key)))
            return (title, ModeActionResult.AlreadyOpen);
        return (title, await LaunchCore(key) ? ModeActionResult.Requested : ModeActionResult.Failed);
    }

    private async Task<bool> LaunchCore(string key)
    {
        if (_disposed || _window?.IsLaunching(key) == true)
            return false;
        if (DockModel.IsCatalogKey(key) && !Catalog.Any(app => StringComparer.OrdinalIgnoreCase.Equals(app.Key, key)))
        {
            ActionFailed("Diese App ist im aktuellen Windows-Katalog nicht verfügbar.", null);
            return false;
        }
        try
        {
            _window?.BeginLaunch(key);
            await Shell.LaunchAsync(key);
            // Some packaged apps expose their frame before the application window is attached.
            await Task.Delay(700);
            if (!_disposed && _tracker is not null)
            {
                ReadWindows();
                Render();
            }
            return true;
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                _window?.FinishLaunch(key);
                ActionFailed("Die ausgewählte App konnte nicht gestartet werden.", ex);
            }
            return false;
        }
    }

    private void UseWindow(TrackedWindow window, bool minimize)
    {
        if (!(minimize ? WindowTracker.Minimize(window) : WindowTracker.Activate(window)))
            ActionFailed("Windows hat die Fensteraktion abgelehnt oder das Fenster wurde geschlossen.", null);
        OnWindowEvent();
    }

    private void OpenPage(SystemPage page)
    {
        try { ShellApps.OpenSetting(page); }
        catch (System.ComponentModel.Win32Exception ex) { ActionFailed("Die Windows-Einstellungen konnten nicht geöffnet werden.", ex); }
    }

    private void TogglePin(string key)
    {
        if (!DockModel.IsPin(key))
            return;
        var comparer = StringComparer.OrdinalIgnoreCase;
        if (_settings.Pins.Contains(key, comparer))
            save(_settings with { Pins = _settings.Pins.Where(pin => !comparer.Equals(pin, key)).ToArray() });
        else if (_settings.Pins.Length < AppSettings.MaxPins)
            save(_settings with { Pins = [.. _settings.Pins, key] });
        else
            ActionFailed(Ui.Format("Das Dock unterstützt bis zu {0} Pins.", AppSettings.MaxPins), null);
    }

    private void MovePin(string source, string target, bool after)
    {
        var order = DockModel.MovePin(_settings.Pins, source, target, after);
        if (!ReferenceEquals(order, _settings.Pins))
            save(_settings with { Pins = order });
    }

    private void ActionFailed(string message, Exception? ex)
    {
        report(message, ex);
        if (_library is not null)
            _library.Message(message);
        else
            openSettings();
    }

    public void RefreshClock() => _window?.RefreshClock();

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _learning.Dispose();
        _gameWatch.Stop();
        _gameWatch.Tick -= CheckGameTarget;
        UpdateTracking();
        _shell?.Dispose();
    }
}
