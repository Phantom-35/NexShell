using System.Windows;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal sealed class DockWorkspace(string profile, OutputAudio outputAudio, Action openSettings, Action openDockSettings, Action openLauncherSettings,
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
    private bool _replacingTaskbar;
    private int _placementFailures;
    private ShellSignals? _signals;
    private SystemStatus? _systemStatus;
    private RemovableDevice[] _devices = [];
    private readonly HashSet<nint> _attention = [];
    private Dictionary<nint, PixelRect> _places = [];
    public event Action? TaskbarRestoreRequested;
    public event Action<MediaAction>? MediaRequested;
    private MediaItem? _media;
    public event Action? FocusRequested;
    private bool? _focusMode;

    public void SetFocusMode(bool? active)
    {
        _focusMode = active;
        foreach (var dock in _docks.Values) dock.SetFocus(active);
    }

    public void SetMedia(MediaItem? media)
    {
        _media = media;
        foreach (var dock in _docks.Values) dock.SetMedia(media);
    }

    private bool _menuBar;

    /// <summary>The menu bar shows status and clock. The Dock then leaves them out.</summary>
    internal void UseMenuBar(bool shown)
    {
        if (_menuBar == shown) return;
        _menuBar = shown;
        Render();
    }

    internal event Action? Rendered;
    internal SystemStatus? Status => _systemStatus;
    internal RemovableDevice[] Devices => _settings.Customization.Dock.ShowDevices ? _devices : [];
    internal bool ReplacesTaskbar => _replacingTaskbar;
    internal DockEntry[] Entries => DockModel.Project([], Catalog, _windows, LocalProgram.Explorer);

    internal void UpdateReplacement(bool active)
    {
        if (_replacingTaskbar == active) return;
        _replacingTaskbar = active;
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
    /// <summary>The catalog without documents and uninstallers, for every list to choose from.</summary>
    public InstalledApp[] Programs { get; private set; } = [];
    public event Action? CatalogChanged;
    public event Action<PixelRect?>? FullscreenChanged;
    public PixelRect? Fullscreen => _fullscreen;
    private bool _peek;

    /// <summary>Shows the Dock over a full-screen window while the pointer is at the lower edge.</summary>
    public void Peek(bool visible)
    {
        if (_peek == visible) return;
        _peek = visible;
        Render();
    }
    public event Action<GameTarget?>? GameTargetChanged;
    private GameTarget? _gameTarget;

    private DockIcons Icons => _icons ??= new DockIcons(Shell, profile);
    internal Task<System.Windows.Media.ImageSource?> GetIcon(string key, string? executable) => Icons.Small(key, executable);
    internal Task<System.Windows.Media.ImageSource?> GetFileIcon(string path, bool folder) => Icons.File(path, folder);

    /// <summary>What the search may offer: everything but the apps the user has hidden.</summary>
    internal IEnumerable<InstalledApp> Findable => Catalog.Where(app => !_settings.HiddenApps.Contains(app.Key, StringComparer.OrdinalIgnoreCase));

    /// <summary>Brings a running program to the front and starts any other one.</summary>
    internal void Use(string key)
    {
        if (_tracker is not null) ReadWindows();
        if (_windows.Where(window => Belongs(window, key)).OrderByDescending(window => window.Active).ThenBy(window => window.Minimized).FirstOrDefault() is { } open)
            UseWindow(open, false);
        else _ = Launch(key);
    }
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
        WatchSystem();
        Render();
        if ((settings.ShowDock || settings.MenuBar) && display is not null && !_loaded && !_loading)
            _ = LoadCatalog();
    }

    // Devices, attention requests and system status only matter while a Dock is on screen.
    private void WatchSystem()
    {
        bool shown = !_disposed && (_settings.ShowDock || _settings.MenuBar) && _display is not null;
        if (shown == _signals is not null) return;
        if (!shown)
        {
            _signals?.Dispose();
            _systemStatus?.Dispose();
            (_signals, _systemStatus) = (null, null);
            _attention.Clear();
            return;
        }
        _systemStatus = new SystemStatus(outputAudio);
        _signals = new ShellSignals();
        _signals.DevicesChanged += () => _ = ReadDevices();
        _signals.AttentionRequested += window =>
        {
            if (!_settings.Customization.Dock.ShowAttention || NativeWindows.BelongsToWindow(NativeWindows.ForegroundWindow, window) ||
                !_windows.Any(item => item.Handle == window) || !_attention.Add(window)) return;
            Render();
        };
        _ = ReadDevices();
    }

    private async Task ReadDevices()
    {
        // A sleeping drive answers late.
        var devices = await Task.Run(RemovableDevices.Read);
        if (_disposed || _signals is null) return;
        _devices = devices;
        Render();
    }

    // Returns whether a window moved to another display.
    private bool PlaceWindows()
    {
        var places = _settings.Customization.Dock.OwnWindowsOnly && _docks.Count > 1
            ? _windows.DistinctBy(window => window.Handle).ToDictionary(window => window.Handle, window => NativeWindows.MonitorBounds(window.Handle)) : [];
        bool same = places.Count == _places.Count && places.All(item => _places.TryGetValue(item.Key, out var before) && before == item.Value);
        _places = places;
        return !same;
    }

    private void UpdateTracking()
    {
        bool apps = (_settings.ShowDock || _settings.MenuBar) && _display is not null || _library is not null ||
            _settings.ShowNotch && _settings.Modes.Any(profile => profile.Configured);
        bool notch = _settings.ShowNotch && (_settings.NotchHideFullscreen || _settings.Gaming.Gaming || _settings.Gaming.Monitor) && _notchOnDisplay;
        bool required = !_disposed && (apps || notch);
        if (_tracker is not null && (!required || _tracksApps != apps))
        {
            _settle.Stop();
            _settle.Tick -= Reconcile;
            _tracker.Changed -= OnWindowEvent;
            WindowSuction.Started -= Departed;
            WindowSuction.Finished -= Arrived;
            WindowSuction.Refused -= Stuck;
            _tracker.GeometryChanged -= OnGeometryChanged;
            _tracker.Dispose();
            _tracker = null;
            _windowsDirty = false;
            _windows = [];
        }

        if (_tracker is null && required)
        {
            _tracksApps = apps;
            _tracker = new WindowTracker(foregroundOnly: !apps) { Own = _ownWindow };
            _tracker.Changed += OnWindowEvent;
            WindowSuction.Started += Departed;
            WindowSuction.Finished += Arrived;
            WindowSuction.Refused += Stuck;
            _tracker.GeometryChanged += OnGeometryChanged;
            _settle.Tick += Reconcile;
            if (!_tracker.HasHooks)
                report("Einige Windows-Fensterereignisse sind nicht verfügbar.", null);
            ReadWindows();
        }
        else if (!required)
            ApplyFullscreen(null);
    }

    private nint _ownWindow;
    internal nint OwnWindow => _ownWindow;

    /// <summary>Shows the settings window like any other program while it is open. Windows does not report events of the own process.</summary>
    internal void ShowOwn(nint window)
    {
        if (_disposed) return;
        _ownWindow = window;
        if (_tracker is not { } tracker) return;
        tracker.Own = window;
        OnWindowEvent();
    }

    private void OnWindowEvent()
    {
        _windowsDirty = true;
        ScheduleReconcile();
    }

    private void OnGeometryChanged(nint window)
    {
        LiquidLens.QueuePosition(window);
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
        if (PlaceWindows() || fullscreen != _fullscreen || !previous.SequenceEqual(_windows))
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
        if (Icons.Even != _settings.Customization.Dock.EvenIcons)
        {
            Icons.Even = _settings.Customization.Dock.EvenIcons;
            reloadIcons = true;
        }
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
        if (targets.Length == 0) { Rendered?.Invoke(); return; }

        var entries = DockModel.Project(_settings.Pins, Catalog, _windows, LocalProgram.Explorer);
        if (_settings.LauncherLearning && _settings.ShowDock)
        {
            var active = entries.FirstOrDefault(entry => entry.Active && IsInstalled(entry.Key));
            var handle = active?.Windows.FirstOrDefault(window => window.Active)?.Handle ?? 0;
            _learning.Observe(active?.Key, () => NativeWindows.BelongsToWindow(NativeWindows.ForegroundWindow, handle) ? active?.Key : null);
        }
        _attention.RemoveWhere(handle => !_settings.Customization.Dock.ShowAttention ||
            _windows.FirstOrDefault(window => window.Handle == handle) is not { Active: false });
        var areas = targets.Select(display => display.Bounds ?? display.WorkArea).ToArray();
        bool separate = _settings.Customization.Dock.OwnWindowsOnly && targets.Length > 1;
        if (separate) PlaceWindows();
        foreach (var display in targets)
        {
            if (!_docks.TryGetValue(display.Id, out var dock))
            {
                dock = CreateDock();
                _docks.Add(display.Id, dock);
            }
            bool primaryDock = StringComparer.OrdinalIgnoreCase.Equals(_display?.Id, display.Id);
            if (primaryDock && _library is not null) _libraryOwner ??= dock;
            bool hide = !ReferenceEquals(_libraryOwner, dock) &&
                (!_replacingTaskbar && _focusHidden || _settings.DockHideInFullscreen && !_peek && _fullscreen is { } area &&
                    OverlayPlacement.ContainsCenter(area, display.Bounds ?? display.WorkArea));
            var presentation = _settings with { ShowDock = true };
            if (_menuBar) presentation = presentation with { Customization = presentation.Customization with
                { Dock = presentation.Customization.Dock with { ShowSystem = false, ShowClock = false, ShowTray = false, ShowDevices = false } } };
            // Without a taskbar a hidden Dock must still come back at the edge.
            if (_replacingTaskbar && _focusHidden) presentation = presentation with { DockAutoHide = true };
            dock.ReplacesTaskbar = _replacingTaskbar;
            dock.SetSystem(_systemStatus, _devices, _attention);
            dock.SetMedia(_media);
            dock.SetFocus(_focusMode);
            var own = separate ? DockModel.Project(_settings.Pins, Catalog,
                DockModel.OnDisplay(_windows, _places, display.Bounds ?? display.WorkArea, areas, primaryDock), LocalProgram.Explorer) : entries;
            try
            {
                dock.Update(display, presentation, own, _animate, hide, Icons, reloadIcons);
                if (primaryDock) _placementFailures = 0;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                dock.Suspend();
                report("Das Smart Dock konnte nicht auf dem Zielbildschirm positioniert werden.", ex);
                if (!primaryDock || !_settings.ReplaceTaskbar) continue;
                // A display that just changed answers a moment later. Without a Dock the taskbar has to come back.
                // Only timed attempts count. Every signal of the same change would otherwise use one up.
                if (_placementPending) continue;
                if (++_placementFailures >= 3) TaskbarRestoreRequested?.Invoke();
                else _ = RetryPlacement();
            }
        }

        if (_library is not null) _library.OffersPower = !_settings.MenuBar;
        _library?.Update(Catalog, entries, _settings.StartPins, Icons, _status, _settings.HiddenApps);
        // With one Dock per display the window shows up on one of them only. The others stop bouncing too.
        if (separate)
            foreach (var entry in entries.Where(item => item.Windows.Length > 0))
                foreach (var dock in _docks.Values) dock.FinishLaunch(entry.Key);
        Rendered?.Invoke();
        QueueLandings();
        _trashWatch ??= new TrashWatch(() => _ = ReadTrash(now: true));
        _ = ReadTrash();
    }

    // Measured after the layout has settled. The movement itself runs on its own thread.
    private bool _landingsQueued;
    private void QueueLandings()
    {
        if (_landingsQueued || _disposed) return;
        _landingsQueued = true;
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            _landingsQueued = false;
            if (_disposed) return;
            WindowSuction.Duration = _animate ? (int)Theme.Motion(_settings, 430) : 0;
            WindowSuction.SetLandings(_docks.Values.Select(dock => dock.Landing()).OfType<DockLanding>().ToArray());
        });
    }

    private void Departed(nint window) => System.Windows.Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
    {
        foreach (var dock in _docks.Values) dock.ShowArrived();
    });

    // Windows shows the pictures of the Dock at once. Ahead of all other work, so the travelling one can leave.
    private void Arrived(nint window) => System.Windows.Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
    {
        foreach (var dock in _docks.Values) dock.ShowArrived();
        WindowSuction.Settled(window);
        if (!_disposed) OnWindowEvent();
    });

    private void Stuck() => System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
    {
        if (!_disposed) ActionFailed("Windows gibt dieses Fenster nicht frei. Programme mit Administratorrechten holst du mit Alt+Tab zurück.", null);
    });

    private long _trashRead;
    private TrashWatch? _trashWatch;
    private async Task ReadTrash(bool now = false)
    {
        long time = Environment.TickCount64;
        if (!now && time - _trashRead < 5000 || _docks.Count == 0) return;
        _trashRead = time;
        bool? full = await Task.Run(RecycleBin.HasItems);
        if (full is { } value) foreach (var dock in _docks.Values) dock.SetTrash(value);
    }

    private async Task Empty(nint owner)
    {
        await Task.Run(() => RecycleBin.AskToEmpty(owner));
        if (!_disposed) await ReadTrash(now: true);
    }

    private bool _placementPending;
    private async Task RetryPlacement()
    {
        _placementPending = true;
        await Task.Delay(900);
        _placementPending = false;
        Render();
    }

    private bool IsInstalled(string key) => StringComparer.OrdinalIgnoreCase.Equals(key, LocalProgram.Explorer) ||
        Find(key) is not null;

    private InstalledApp? Find(string key) => Catalog.FirstOrDefault(app => app.Answers(key));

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
            foreach (var other in _docks.Values.Where(dock => dock != window).ToArray())
            {
                other.DismissPanel();
                other.ReleaseLibrary();
            }
        };
        window.LibraryClosed += library =>
        {
            if (_library != library) return;
            // Kept for the next time, so Start stands at once.
            (_resting, _restingRevision, _restingOwner) = (library, Ui.Revision, window);
            _library = null;
            _libraryOwner = null;
            if (_disposed) return;
            window.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { UpdateTracking(); Render(); });
        };
        window.Closed += (_, _) =>
        {
            if (_restingOwner != window) return;
            _restingOwner = null;
            _resting = null;
        };
        window.OpenSettings += openSettings;
        window.LaunchProgram += key => _ = Launch(key);
        window.TogglePin += TogglePin;
        window.MovePin += MovePin;
        window.WindowAction += UseWindow;
        window.OpenSystemPage += OpenPage;
        window.Report += message => ActionFailed(message, null);
        window.OpenDockSettings += openDockSettings;
        window.CloseWindow += CloseWindow;
        window.EmptyTrash += () => _ = Empty(window.OverlayHandle);
        window.Placed += QueueLandings;
        window.MediaRequested += action => MediaRequested?.Invoke(action);
        window.FocusRequested += () => FocusRequested?.Invoke();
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
            bool current = _restingRevision == Ui.Revision;
            if (!current || owner != _restingOwner) _restingOwner?.ReleaseLibrary();
            _library = current && _resting is { } rested && (rested.Parent is null || owner == _restingOwner)
                ? rested : NewLibrary();
            _resting = null;
            _restingOwner = null;
            _libraryOwner = owner;
            if (_settings.ShowDock && owner is { IsVisible: true } && _docks.ContainsValue(owner))
            {
                // A visible Dock already tracks windows. Opening Start only needs its own rows.
                _library.OffersPower = !_settings.MenuBar;
                _library.Update(Catalog, DockModel.Project(_settings.Pins, Catalog, _windows, LocalProgram.Explorer),
                    _settings.StartPins, Icons, _status, _settings.HiddenApps);
            }
            else
            {
                UpdateTracking();
                Render();
            }
        }
        Offer();
        return;

        void Offer()
        {
            var candidates = Programs.Where(app => !_settings.HiddenApps.Any(app.Answers)).Prepend(new InstalledApp(LocalProgram.Explorer, Ui.Text("Datei-Explorer"), LocalProgram.Explorer));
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
            RefreshCatalog();
        }
    }
    private AppLibrary NewLibrary()
    {
        var library = new AppLibrary();
        library.RefreshRequested += () => { Icons.Clear(); _ = LoadCatalog(); };
        library.HideRequested += (keys, hide) => save(_settings with { HiddenApps = hide ? [.. _settings.HiddenApps, .. keys]
            : _settings.HiddenApps.Except(keys, StringComparer.OrdinalIgnoreCase).ToArray() });
        library.LaunchProgram += key =>
        {
            _libraryOwner?.DismissPanel();
            _ = Launch(key);
        };
        library.TogglePin += key => TogglePin(key, start: true);
        library.ToggleDockPin += TogglePin;
        library.MovePin += (source, target, after) => MovePin(source, target, after, start: true);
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
        return library;
    }

    // Split construction and the bounded first layout so input can run between them.
    private void PrepareLibrary()
    {
        if (PrimaryDock is not { IsVisible: true } dock || _library is not null || _resting is not null) return;
        dock.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            if (_disposed || WindowSuction.Moving || !dock.IsVisible || _library is not null || _resting is not null) return;
            var library = NewLibrary();
            (_resting, _restingRevision) = (library, Ui.Revision);
            dock.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                if (_disposed || WindowSuction.Moving || !dock.IsVisible || _resting != library || _restingRevision != Ui.Revision || library.Parent is not null) return;
                library.Update(Catalog, DockModel.Project(_settings.Pins, Catalog, _windows, LocalProgram.Explorer),
                    _settings.StartPins, Icons, _status, _settings.HiddenApps);
                if (dock.PrepareLibrary(library)) _restingOwner = dock;
            });
        });
    }

    private DockWindow? _restingOwner;
    private AppLibrary? _resting;
    private int _restingRevision;

    /// <summary>Someone looks at the programs. What was installed or removed since the last look appears without a restart.</summary>
    internal void RefreshCatalog()
    {
        if (_disposed || _loading) return;
        if (!_loaded) _ = LoadCatalog();
        else if (Environment.TickCount64 - _catalogRead > 60_000) _ = LoadCatalog(quiet: true);
    }
    private long _catalogRead;
    private bool _loadAgain;

    /// <param name="quiet">Says nothing and changes nothing unless the programs differ.</param>
    private async Task LoadCatalog(bool quiet = false)
    {
        if (_disposed)
            return;
        if (!quiet)
        {
            _status = "Windows-Apps werden geladen …";
            _library?.Message(_status);
        }
        if (_loading)
        {
            // Refreshing has already thrown the pictures away, so it must run in any case.
            _loadAgain |= !quiet;
            return;
        }
        _loading = true;
        try
        {
            // Programs start and icons are drawn on the shared thread. Looking for changes must not hold them up.
            using var apart = quiet ? new ShellApps() : null;
            var apps = await (apart ?? Shell).DiscoverAsync();
            if (_disposed)
                return;
            _catalogRead = Environment.TickCount64;
            if (quiet && (apps.Length == 0 || apps.Length == Catalog.Length && apps.Zip(Catalog).All(pair => pair.First.Same(pair.Second))))
            {
                // An earlier refresh may have failed. This reading worked.
                if (apps.Length > 0 && !_loadAgain && _status.Length > 0) { _status = ""; Render(); }
                return;
            }
            Catalog = apps;
            Programs = StartCatalog.Programs(apps);
            _loaded = true;
            _status = apps.Length == 0 ? "Windows hat keine Apps gemeldet." : "";
            Icons.Know(apps);
            CatalogChanged?.Invoke();
            Render(reloadIcons: true);
            PrepareLibrary();
            _ = Icons.Warm(Programs);
        }
        catch (Exception ex) when (!_disposed)
        {
            _catalogRead = Environment.TickCount64;
            // The list from before still holds.
            if (quiet) return;
            _loaded = true;
            _status = "Windows-Apps konnten nicht geladen werden. Aktualisieren versucht es erneut.";
            _library?.Message(_status);
            report(_status, ex);
        }
        finally
        {
            _loading = false;
            if (_loadAgain && !_disposed)
            {
                _loadAgain = false;
                _ = LoadCatalog();
            }
        }
    }

    public async Task Launch(string key)
        => _ = await LaunchCore(key);

    public async Task<(string Name, ModeActionResult Result)> LaunchFromProfile(string key, CancellationToken token)
    {
        if (!_loaded && !_loading) await LoadCatalog();
        token.ThrowIfCancellationRequested();
        var app = Find(key);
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
        Find(key)?.Name ?? DockModel.Label(key);

    private bool Belongs(TrackedWindow window, string key) =>
        window.AppId is { } id && StringComparer.OrdinalIgnoreCase.Equals(DockModel.CatalogKey(id), key) ||
        window.Executable is { } path && StringComparer.OrdinalIgnoreCase.Equals(path,
            Find(key)?.Executable ?? key);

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

    private readonly Dictionary<string, long> _starting = new(StringComparer.OrdinalIgnoreCase);

    private async Task<bool> LaunchCore(string key)
    {
        // An app without a tile does not bounce, so a slow one gets clicked again.
        if (_disposed || _docks.Values.Any(dock => dock.IsLaunching(key)) ||
            _starting.TryGetValue(key, out long until) && Environment.TickCount64 < until && !_windows.Any(window => Belongs(window, key)))
            return false;
        if (DockModel.IsCatalogKey(key) && Find(key) is null)
        {
            ActionFailed("Diese App ist im aktuellen Windows-Katalog nicht verfügbar.", null);
            return false;
        }
        try
        {
            _starting[key] = Environment.TickCount64 + 4000;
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
                _starting.Remove(key);
                foreach (var dock in _docks.Values) dock.FinishLaunch(key);
                // 1223: the question for administrator rights was answered with no.
                if (ex is not System.ComponentModel.Win32Exception { NativeErrorCode: 1223 })
                    ActionFailed("Die ausgewählte App konnte nicht gestartet werden.", ex);
            }
            return false;
        }
    }

    internal void UseWindow(TrackedWindow window, bool minimize)
    {
        // Closed between the look and the click. Nothing to report, the Dock just catches up.
        if (!WindowTracker.IsCurrent(window)) { OnWindowEvent(); return; }
        bool accepted = (minimize ? WindowSuction.Minimize(window.Handle)
            : WindowSuction.Restore(window.Handle) || WindowTracker.Activate(window));
        if (!accepted)
            report("Windows hat die Fensteraktion abgelehnt oder das Fenster wurde geschlossen.", null);
        OnWindowEvent();
    }

    internal void CloseWindow(TrackedWindow window)
    {
        if (!WindowTracker.RequestClose(window) && WindowTracker.IsCurrent(window)) ActionFailed("Das Fenster konnte nicht geschlossen werden.", null);
    }

    internal void OpenPage(SystemPage page)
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
        _trashWatch?.Dispose();
        WindowSuction.Duration = 0;
        WindowSuction.SetLandings([]);
        _learning.Dispose();
        WatchSystem();
        _gameWatch.Stop();
        _gameWatch.Tick -= CheckGameTarget;
        UpdateTracking();
        foreach (var dock in _docks.Values.ToArray()) dock.Close();
        _docks.Clear();
        _shell?.Dispose();
    }
}
