using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>
/// Runs one mode at a time. Every step reports what actually happened, and ending a mode gives back what it changed
/// unless the user has changed it since.
/// </summary>
internal sealed class ModeWorkspace : IModes, IDisposable
{
    private readonly WidgetWorkspace _widgets;
    private readonly GamingWorkspace _gaming;
    private readonly DockWorkspace _dock;
    private readonly NotchWorkspace _notch;
    private readonly OutputAudio _output;
    private readonly Action<ModeProfile> _save;
    private readonly DispatcherTimer _gameTick = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3) };
    private CancellationTokenSource? _activation;
    private AppSettings _settings = new();
    private BorrowedVolume? _volume;
    private TrackedWindow[] _tidied = [];
    private List<string> _started = [];
    private bool _startedMusic;
    private uint? _candidate, _game, _dismissedGame;

    public ModeWorkspace(WidgetWorkspace widgets, GamingWorkspace gaming, DockWorkspace dock, NotchWorkspace notch, OutputAudio output, Action<ModeProfile> save)
    {
        (_widgets, _gaming, _dock, _notch, _output) = (widgets, gaming, dock, notch, output);
        _save = save;
        _gameTick.Tick += CheckGame;
    }

    public ModeRun? Current { get; private set; }
    public bool Quiet => Current?.Profile.Quiet == true;
    public bool HidesDock => Current?.Profile.HideDock == true;
    public IReadOnlyList<ModeProfile> Profiles => _settings.Modes;
    public InstalledApp[] Catalog
    {
        get { _dock.EnsureCatalog(); return _dock.Programs; }
    }
    public IReadOnlyList<string> PinnedApps => _settings.Pins;
    public event Action? Changed;
    /// <summary>A mode without any content asks to be set up instead of pretending to run.</summary>
    public event Action<ModeProfile>? SetupRequested;

    public event Action<Guid>? SettingsRequested;

    public void Save(ModeProfile profile) => _save(profile);
    public void OpenSettings(Guid id) => SettingsRequested?.Invoke(id);

    public Task<System.Windows.Media.ImageSource?> Icon(string key) =>
        _dock.GetIcon(key, Catalog.FirstOrDefault(app => app.Key.Equals(key, StringComparison.OrdinalIgnoreCase))?.Executable);

    public void Update(AppSettings settings)
    {
        _settings = settings;
        if (Current?.Profile is { } active && (!settings.ShowNotch || !settings.Modes.Any(profile => profile.Id == active.Id)))
            Stop();
        bool watch = _game is not null || settings.ShowNotch && settings.Modes.Any(profile => profile.StartWithGame);
        if (_gameTick.IsEnabled != watch) _gameTick.IsEnabled = watch;
    }

    public bool Available(ModeKind kind) => _settings.ShowNotch;

    public ModeProfile? Find(Guid id) => _settings.Modes.FirstOrDefault(profile => profile.Id == id);

    public void Toggle(ModeKind kind)
    {
        if (Current?.Profile.Kind == kind) { Stop(); return; }
        if (kind == ModeKind.Gaming && Current is null && _gaming.Active) { _gaming.ToggleGaming(); return; }
        if (Find(kind == ModeKind.Focus ? ModeProfile.FocusId : ModeProfile.GamingId) is not { } profile) return;
        if (profile.Configured || SetupRequested is null) _ = Activate(profile.Id);
        else SetupRequested(profile);
    }

    public async Task Activate(Guid id)
    {
        var profile = Find(id);
        if (profile is null || !Available(profile.Kind) || Current?.Profile.Id == id) return;
        EndCurrent();
        var run = new ModeRun(profile, NativeWindows.ElapsedMilliseconds);
        Current = run;
        _gaming.UseProfile(profile.Kind);
        using var lifetime = new CancellationTokenSource();
        _activation = lifetime;
        var token = lifetime.Token;

        foreach (var app in profile.Apps) run.Set(ModeStepKind.App, _dock.AppName(app), ModeActionResult.Running, app);
        if (profile.SpotifyPlaylist is not null || profile.ResumeSpotify)
            run.Set(ModeStepKind.Music, profile.PlaylistName ?? "Spotify", ModeActionResult.Running);
        if (profile.HideDock) run.Set(ModeStepKind.Dock, Ui.Text("Dock ausgeblendet"), ModeActionResult.Done);
        if (profile.TidyWindows)
        {
            _tidied = _dock.MinimizeExcept(profile.Apps);
            run.Set(ModeStepKind.Windows, Ui.Format("{0} Fenster weggeräumt", _tidied.Length), ModeActionResult.Done);
        }
        if (profile.Volume is int level)
            run.Set(ModeStepKind.Volume, Ui.Format("Lautstärke {0} %", level), BorrowVolume(level) ? ModeActionResult.Done : ModeActionResult.Failed);
        if (profile.Timer && !_widgets.TimerActive)
        {
            _widgets.Start(FocusPhase.Focus, _widgets.Options.Seconds(FocusPhase.Focus));
            if (_widgets.TimerActive) run.OwnedTimer = _widgets.TimerRevision;
            run.Set(ModeStepKind.Timer, Ui.Format("{0} Minuten Timer", _widgets.Options.Seconds(FocusPhase.Focus) / 60),
                _widgets.TimerActive ? ModeActionResult.Done : ModeActionResult.Failed);
        }
        Changed?.Invoke();
        try
        {
            foreach (var app in profile.Apps)
            {
                var (name, result) = await _dock.LaunchFromProfile(app, token);
                if (result == ModeActionResult.Requested && Current == run) _started.Add(app);
                if (Current != run || token.IsCancellationRequested) return;
                run.Set(ModeStepKind.App, name, result, app);
                Changed?.Invoke();
            }
            if (profile.SpotifyPlaylist is { } playlist)
            {
                bool open = SpotifyPlayer.IsRunning();
                var (result, name) = await SpotifyPlayer.Play(playlist, profile.PlaylistName, _notch.SpotifyState, token);
                if (Current != run)
                {
                    // The mode ended while its music was starting.
                    if (Current is null && result == ModeActionResult.Done) _notch.PauseSpotify();
                    return;
                }
                _startedMusic = result == ModeActionResult.Done;
                run.Set(ModeStepKind.Music, name ?? profile.PlaylistName ?? "Spotify", result);
                if (name is not null && name != profile.PlaylistName && Find(profile.Id) is { } saved && saved.SpotifyPlaylist == playlist)
                    _save(saved with { PlaylistName = name });
                // A player that NexShell opened stays out of the way once the music is confirmed.
                if (!open && result == ModeActionResult.Done) _dock.MinimizeProgram("Spotify");
            }
            else if (profile.ResumeSpotify)
            {
                var result = await _notch.ResumeSpotify(token);
                if (Current != run) return;
                _startedMusic = result == ModeActionResult.Requested;
                run.Set(ModeStepKind.Music, "Spotify", _startedMusic ? ModeActionResult.Done : result);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            if (_activation == lifetime) _activation = null;
            if (Current == run)
            {
                run.Preparing = false;
                Changed?.Invoke();
            }
        }
    }

    public void Stop()
    {
        if (Current is null) return;
        bool stopGame = Current.Profile.Kind == ModeKind.Gaming;
        _dismissedGame = _game ?? _candidate;
        EndCurrent();
        _gaming.UseProfile(null, stopGame);
        Changed?.Invoke();
    }

    private void EndCurrent()
    {
        _activation?.Cancel();
        var run = Current;
        Current = null;
        _game = null;
        if (run is null) return;
        if (_startedMusic) _notch.PauseSpotify();
        _startedMusic = false;
        ReturnVolume();
        // A timer that the user later edited or started independently is theirs.
        if (run.OwnedTimer is ulong revision && _widgets.TimerRevision == revision && _widgets.TimerActive)
            _widgets.Stop();
        _dock.RestoreMinimized(_tidied);
        _tidied = [];
        if (run.Profile.CloseApps) _dock.CloseFromProfile(_started);
        _started = [];
    }

    private bool BorrowVolume(int level) => WithOutput(audio =>
    {
        if (audio.Rebind() is not { } before) return false;
        if (before.Percent == level) return true;
        if (!audio.SetVolume(level)) return false;
        _volume = new(before.Endpoint, before.Percent, level);
        return true;
    });

    private void ReturnVolume()
    {
        if (_volume is not { } borrowed) return;
        _volume = null;
        WithOutput(audio => borrowed.Restore(audio.Rebind()) is int before && audio.SetVolume(before));
    }

    private bool WithOutput(Func<OutputAudio.Lease, bool> use)
    {
        try
        {
            using var audio = _output.Attach(static () => { }, static () => { });
            return use(audio);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException) { return false; }
    }

    // A game counts after it stayed in front for one full interval, so a passing launcher window starts nothing.
    private void CheckGame(object? sender, EventArgs e)
    {
        if (_game is uint running)
        {
            if (Alive(running)) return;
            Stop();
            return;
        }
        var front = _dock.ActiveWindow;
        uint? seen = front is not null && GameLibrary.IsGame(front.Executable, _settings.Gaming.Preferred) ? front.ProcessId : null;
        if (_dismissedGame is uint dismissed && !Alive(dismissed)) _dismissedGame = null;
        if (seen is null || seen == _dismissedGame) { _candidate = null; return; }
        if (_candidate != seen) { _candidate = seen; return; }
        if (Current is not null || _settings.Modes.FirstOrDefault(profile => profile.StartWithGame) is not { } profile) return;
        _ = Activate(profile.Id);
        if (Current?.Profile.Id == profile.Id) _game = seen;
    }

    private static bool Alive(uint pid)
    {
        try { using var process = Process.GetProcessById((int)pid); return !process.HasExited; }
        catch (ArgumentException) { return false; }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { return true; }
    }

    internal static string Name(ModeProfile profile) => profile.Name.Length > 0 ? profile.Name :
        Ui.Text(profile.Kind == ModeKind.Focus ? "Fokus" : "Zocken");

    /// <summary>One line that says what the mode will do, in the order the user cares about.</summary>
    public string Describe(ModeProfile profile)
    {
        var parts = profile.Apps.Select(_dock.AppName).ToList();
        if (profile.SpotifyPlaylist is not null) parts.Add(profile.PlaylistName is { } name ? $"„{name}“" : "Spotify");
        else if (profile.ResumeSpotify) parts.Add("Spotify");
        if (profile.Timer) parts.Add(Ui.Format("{0} Min.", _widgets.Options.Seconds(FocusPhase.Focus) / 60));
        if (profile.TidyWindows) parts.Add(Ui.Text("Fenster weg"));
        if (profile.HideDock) parts.Add(Ui.Text("Dock weg"));
        if (profile.Volume is int level) parts.Add(Ui.Format("Ton {0} %", level));
        return string.Join(" · ", parts);
    }

    public void Dispose()
    {
        _gameTick.Stop();
        _gameTick.Tick -= CheckGame;
        Stop();
    }
}
