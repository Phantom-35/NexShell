using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

public partial class App : Application
{
    private readonly string _profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NexShell");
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
    private DockWorkspace? _dock;
    private SettingsWindow? _settingsWindow;
    private string? _storageMessage;
    private string? _actionMessage;
    private bool _ending;
    private bool _dirty;
    private bool _readOnly;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            _instance = new SingleInstance();
            if (!_instance.IsOwner)
            {
                _instance.SignalOwner();
                Shutdown();
                return;
            }

            _log = new SessionLog(_profile);
            _log.Write("Start.");
            DispatcherUnhandledException += OnUnhandled;
            FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
                new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(System.Globalization.CultureInfo.CurrentUICulture.IetfLanguageTag)));
            _store = new SettingsStore(_profile);
            var loaded = _store.Load();
            _settings = loaded.Value;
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

            _theme = new Theme(Resources);
            _notch = new NotchWorkspace(Dispatcher, OpenSettings, ReportAction);
            _notch.ControlsChanged += (media, count) => _settingsWindow?.UpdateMediaControls(media, count);
            _dock = new DockWorkspace(OpenSettings, Change, ReportAction);
            _dock.CatalogChanged += Render;
            _dock.FullscreenChanged += _notch.FullscreenChanged;
            _signals = new DesktopSignals();
            _signals.DisplaysChanged += () => Queue(RefreshDisplays);
            _signals.AppearanceChanged += () => Queue(Render);
            _signals.Resumed += () => Queue(() =>
            {
                RefreshDisplays();
                _notch.Resume();
            });
            _signals.TimeChanged += () => Queue(() =>
            {
                _notch?.RefreshClock();
                _dock.RefreshClock();
            });
            _tray = new TrayControl(() => Queue(OpenSettings),
                () => Queue(() => Change(_settings with { ShowNotch = !_settings.ShowNotch })),
                () => Queue(() => Change(_settings with { ShowDock = !_settings.ShowDock })),
                () => Queue(() => Shutdown()),
                () => Queue(_dock.ShowLibrary));
            _instance.Listen(() => Queue(OpenSettings));
            RefreshDisplays();
            OpenSettings();
            _log.Write("Oberflächen bereit.");
        }
        catch (Exception ex)
        {
            _log?.Write("Start fehlgeschlagen.", ex);
            MessageBox.Show("NexShell konnte nicht gestartet werden.", "NexShell", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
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
        _displays = NativeWindows.GetDisplays();
        Render();
    }

    private void Render()
    {
        if (_ending || _theme is null || _signals is null)
            return;
        _theme.Apply(_settings, _settings.Theme == AppearanceMode.System && _signals.IsDark);
        var active = OverlayPlacement.Resolve(_displays, _settings.MonitorId);
        bool animate = Theme.Animate(_settings);
        _tray?.Update(_settings.ShowNotch, _settings.ShowDock);

        _dock?.Update(_settings, active, animate, _theme.IsDark);
        _notch?.Update(_settings, active, animate, _dock?.Fullscreen, _dock?.Catalog ?? []);
        _settingsWindow?.Update(_settings, _displays, active, _theme.IsDark, _dock?.Catalog ?? []);
        ReportStatus();
    }

    private void OpenSettings()
    {
        if (_ending)
            return;
        if (_settingsWindow is null)
        {
            var window = new SettingsWindow();
            window.Changed += Change;
            window.ToggleNotch += () => _notch?.ToggleExpanded();
            window.MediaControl += action => _notch?.Use(action);
            window.NextMediaSource += () => _notch?.CycleSource();
            window.OpenProgram += key => _ = _dock?.Launch(key);
            window.OpenLibrary += () => _dock?.ShowLibrary();
            window.ExitRequested += () => Shutdown();
            window.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow = window;
            window.Update(_settings, _displays, OverlayPlacement.Resolve(_displays, _settings.MonitorId),
                _theme?.IsDark == true, _dock?.Catalog ?? []);
            if (_notch?.Selection is { } selection)
                window.UpdateMediaControls(selection.Item, selection.Count);
            ReportStatus();
            window.Show();
        }
        if (_settingsWindow.WindowState == WindowState.Minimized)
            _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
    }

    private void Change(AppSettings settings)
    {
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

    private void ReportStatus() => _settingsWindow?.Report(_actionMessage ?? _storageMessage);

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log?.Write("Unerwarteter Anwendungsfehler.", e.Exception);
        e.Handled = true;
        if (!_ending)
        {
            MessageBox.Show("NexShell wird nach einem unerwarteten Fehler beendet.", "NexShell", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _ending = true;
        _saveTimer.Stop();
        _saveTimer.Tick -= SaveTick;
        Persist();
        _dock?.Dispose();
        _notch?.Dispose();
        _signals?.Dispose();
        _tray?.Dispose();
        DispatcherUnhandledException -= OnUnhandled;
        _log?.Write($"Beendet, Exitcode {e.ApplicationExitCode}.");
        _instance?.Dispose();
        base.OnExit(e);
    }
}
