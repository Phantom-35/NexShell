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
    private readonly Dictionary<string, DockWindow> _docks = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<Display> _displays = [];
    private DockWindow? PrimaryDock => _display is { } display ? _docks.GetValueOrDefault(display.Id) : null;
    private DockWindow? _libraryOwner;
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
        _taskbarTarget = PrimaryDock is { OverlayHandle: not 0 } window ? NativeWindows.MonitorBounds(window.OverlayHandle) : null;
        return (PrimaryDock?.OverlayHandle ?? 0, _settings.ReserveReplacementDockSpace ? PrimaryDock?.TaskbarHeight ?? 0 : 0);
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
        if (hidden) _libraryOwner?.DismissPanel();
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

    public void Update(AppSettings settings, Display? display, bool notchOnDisplay, bool animate, IReadOnlyList<Display> displays)
    {
        if (_disposed)
            return;
        _settings = settings;
        _displays = displays;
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
        bool apps = _settings.ShowDock && _display is not null || _library is not null ||
            _settings.ShowNotch && _settings.Modes.Any(profile => profile.Configured);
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
        var targets = _display is { } main && (_settings.ShowDock || _library is not null)
            ? new[] { main }.Concat(_settings.ShowDock
                ? _displays.Where(display => !StringComparer.OrdinalIgnoreCase.Equals(main.Id, display.Id)
                    && (_settings.DockOnAllDisplays || _settings.ExtraDockMonitors.Contains(display.Id, StringComparer.OrdinalIgnoreCase)))
                : []).ToArray()
            : [];
        var targetIds = targets.Select(display => display.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var id in _docks.Keys.Where(id => !targetIds.Contains(id)).ToArray())
        {
            var removed = _docks[id];
            _docks.Remove(id);
            removed.Close();
        }
        if (targets.Length == 0) return;

        var entries = DockModel.Project(_settings.Pins, Catalog, _windows, LocalProgram.Explorer);
        if (_settings.LauncherLearning && _settings.ShowDock)
        {
            var active = entries.FirstOrDefault(entry => entry.Active && IsInstalled(entry.Key));
            var handle = active?.Windows.FirstOrDefault(window => window.Active)?.Handle ?? 0;
            _learning.Observe(active?.Key, () => NativeWindows.BelongsToWindow(NativeWindows.ForegroundWindow, handle) ? active?.Key : null);
        }
        foreach (var display in targets)
        {
            if (!_docks.TryGetValue(display.Id, out var dock))
            {
                dock = CreateDock();
                _docks.Add(display.Id, dock);
            }
            bool primaryDock = StringComparer.OrdinalIgnoreCase.Equals(_display?.Id, display.Id);
            if (primaryDock && _library is not null) _libraryOwner ??= dock;
            bool recovering = primaryDock && _replacementPending;
            bool replacing = primaryDock && _replacingTaskbar;
            bool temporarilyVisible = recovering && !replacing;
            bool hide = !ReferenceEquals(_libraryOwner, dock) && !temporarilyVisible &&
                (!replacing && _focusHidden || _settings.DockHideInFullscreen && _fullscreen is { } area &&
                    OverlayPlacement.ContainsCenter(area, display.Bounds ?? display.WorkArea));
            var presentation = _settings with { ShowDock = true };
            if (recovering || replacing) presentation = presentation with { DockAutoHide = false };
            dock.ReplacesTaskbar = replacing;
            dock.TaskbarTarget = primaryDock ? _taskbarTarget : null;
            try { dock.Update(display, presentation, entries, _animate, hide, Icons, reloadIcons); }
            catch (System.ComponentModel.Win32Exception ex)
            {
                dock.Suspend();
                if (recovering || replacing) TaskbarRestoreRequested?.Invoke();
                report("Das Smart Dock konnte nicht auf dem Zielbildschirm positioniert werden.", ex);
            }
        }

        _library?.Update(Catalog, entries, _settings.StartPins, Icons, _status);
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
        window.OpenLibrary += overflow => ShowLibrary(overflow, window);
        window.OpeningPanel += () =>
        {
            foreach (var other in _docks.Values.Where(dock => dock != window).ToArray()) other.DismissPanel();
        };
        window.LibraryClosed += library =>
        {
            if (_library != library) return;
            _library = null;
            _libraryOwner = null;
            if (_disposed) return;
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

    public void ShowLibrary(bool overflow = false) => ShowLibrary(overflow, PrimaryDock);

    private void ShowLibrary(bool overflow, DockWindow? owner)
    {
        if (_disposed || _display is null) return;
        if (_libraryOwner is not null && _libraryOwner != owner) _libraryOwner.DismissPanel();
        if (_library is null)
        {
            var library = new AppLibrary();
            library.RefreshRequested += () => _ = LoadCatalog();
            library.LaunchProgram += key =>
            {
                _libraryOwner?.DismissPanel();
                _ = Launch(key);
            };
            library.TogglePin += key => TogglePin(key, start: true);
            library.ToggleDockPin += TogglePin;
            library.MovePin += (source, target, after) => MovePin(source, target, after, start: true);
            library.AccountSettings += () => { _libraryOwner?.DismissPanel(); OpenPage(SystemPage.Account); };
            library.PreferencesRequested += () => { _libraryOwner?.DismissPanel(); openLauncherSettings(); };
            library.ExcludeRequested += key =>
            {
                _learning.Exclude(key);
                library.RemoveSuggestion(key);
            };
            library.WindowAction += (window, minimize) =>
            {
                _libraryOwner?.DismissPanel();
                UseWindow(window, minimize);
            };
            _library = library;
            _libraryOwner = owner;
            UpdateTracking();
            Render();
        }
        var candidates = Catalog.Prepend(new InstalledApp(LocalProgram.Explorer, Ui.Text("Datei-Explorer"), LocalProgram.Explorer));
        _library.SetSuggestions(_learning.Recommend(candidates, _settings.StartPins),
            _settings.LauncherLearning, _learning.CanExclude);
        if (_library is { } current && _libraryOwner?.PresentLibrary(current, overflow) != true)
        {
            _library = null;
            _libraryOwner = null;
            UpdateTracking();
            Render();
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
        if (_docks.Values.Any(dock => dock.IsLaunching(key)) || _windows.Any(window =>
            window.AppId is { } id && StringComparer.OrdinalIgnoreCase.Equals(DockModel.CatalogKey(id), key) ||
            window.Executable is { } path && StringComparer.OrdinalIgnoreCase.Equals(path, app?.Executable ?? key)))
            return (title, ModeActionResult.AlreadyOpen);
        return (title, await LaunchCore(key) ? ModeActionResult.Requested : ModeActionResult.Failed);
    }

    internal void EnsureCatalog()
    {
        if (!_loaded && !_loading && !_disposed) _ = LoadCatalog();
    }

    internal TrackedWindow? ActiveWindow => _windows.FirstOrDefault(window => window.Active);

    internal string AppName(string key) =>
        Catalog.FirstOrDefault(app => StringComparer.OrdinalIgnoreCase.Equals(app.Key, key))?.Name ?? DockModel.Label(key);

    private bool Belongs(TrackedWindow window, string key) =>
        window.AppId is { } id && StringComparer.OrdinalIgnoreCase.Equals(DockModel.CatalogKey(id), key) ||
        window.Executable is { } path && StringComparer.OrdinalIgnoreCase.Equals(path,
            Catalog.FirstOrDefault(app => StringComparer.OrdinalIgnoreCase.Equals(app.Key, key))?.Executable ?? key);

    /// <summary>Minimizes other windows and returns exactly those, so ending the mode can bring them back.</summary>
    internal TrackedWindow[] MinimizeExcept(IReadOnlyList<string> keep)
    {
        ReadWindows();
        return _windows.Where(window => !window.Minimized && !keep.Any(key => Belongs(window, key)))
            .Where(WindowTracker.Minimize).ToArray();
    }

    internal void RestoreMinimized(IReadOnlyList<TrackedWindow> windows)
    {
        // Back to front keeps the previous stacking order.
        foreach (var window in windows.Reverse()) WindowTracker.RestoreMinimized(window);
    }

    internal void MinimizeProgram(string name)
    {
        ReadWindows();
        foreach (var window in _windows.Where(window => name.Equals(window.Name, StringComparison.OrdinalIgnoreCase)))
            WindowTracker.Minimize(window);
    }

    internal void CloseFromProfile(IReadOnlyList<string> keys)
    {
        if (keys.Count == 0) return;
        ReadWindows();
        foreach (var window in _windows.Where(window => keys.Any(key => Belongs(window, key)))) WindowTracker.RequestClose(window);
    }

    private async Task<bool> LaunchCore(string key)
    {
        if (_disposed || _docks.Values.Any(dock => dock.IsLaunching(key)))
            return false;
        if (DockModel.IsCatalogKey(key) && !Catalog.Any(app => StringComparer.OrdinalIgnoreCase.Equals(app.Key, key)))
        {
            ActionFailed("Diese App ist im aktuellen Windows-Katalog nicht verfügbar.", null);
            return false;
        }
        try
        {
            foreach (var dock in _docks.Values) dock.BeginLaunch(key);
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
                foreach (var dock in _docks.Values) dock.FinishLaunch(key);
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

    private void TogglePin(string key) => TogglePin(key, start: false);

    private void TogglePin(string key, bool start)
    {
        if (!DockModel.IsPin(key)) return;
        var pins = start ? _settings.StartPins : _settings.Pins;
        var comparer = StringComparer.OrdinalIgnoreCase;
        if (pins.Contains(key, comparer))
            SavePins(pins.Where(pin => !comparer.Equals(pin, key)).ToArray(), start);
        else if (pins.Length < AppSettings.MaxPins)
            SavePins([.. pins, key], start);
        else
            ActionFailed(Ui.Format(start ? "Start unterstützt bis zu {0} Pins." : "Das Dock unterstützt bis zu {0} Pins.",
                AppSettings.MaxPins), null);
    }

    private void MovePin(string source, string target, bool after) => MovePin(source, target, after, start: false);

    private void MovePin(string source, string target, bool after, bool start)
    {
        var pins = start ? _settings.StartPins : _settings.Pins;
        var order = DockModel.MovePin(pins, source, target, after);
        if (!ReferenceEquals(order, pins)) SavePins(order, start);
    }

    private void SavePins(string[] pins, bool start) =>
        save(start ? _settings with { StartPins = pins } : _settings with { Pins = pins });

    private void ActionFailed(string message, Exception? ex)
    {
        report(message, ex);
        if (_library is not null)
            _library.Message(message);
        else
            openSettings();
    }

    public void RefreshClock()
    {
        foreach (var dock in _docks.Values) dock.RefreshClock();
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _learning.Dispose();
        _gameWatch.Stop();
        _gameWatch.Tick -= CheckGameTarget;
        UpdateTracking();
        foreach (var dock in _docks.Values.ToArray()) dock.Close();
        _docks.Clear();
        _shell?.Dispose();
    }
}
