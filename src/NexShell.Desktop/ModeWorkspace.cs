using System.Diagnostics;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal sealed class ModeWorkspace(WidgetWorkspace widgets, GamingWorkspace gaming, DockWorkspace dock,
    Func<CancellationToken, Task<ModeActionResult>> resumeSpotify)
{
    private CancellationTokenSource? _activation;
    private AppSettings _settings = new();
    public ModeRun? Current { get; private set; }
    public bool Quiet => Current?.Profile.Quiet == true;
    public event Action? Changed;

    public void Update(AppSettings settings)
    {
        _settings = settings;
        if (Current?.Profile is { } active && (!Available(active.Kind) || !settings.Modes.Any(profile => profile.Id == active.Id)))
            Stop();
    }

    public bool Available(ModeKind kind) => _settings.ShowNotch && (kind != ModeKind.Gaming || _settings.Gaming.Gaming);

    public void Toggle(ModeKind kind)
    {
        if (Current?.Profile.Kind == kind) { Stop(); return; }
        if (kind == ModeKind.Gaming && Current is null && gaming.Active) { gaming.ToggleGaming(); return; }
        _ = Activate(kind == ModeKind.Focus ? ModeProfile.FocusId : ModeProfile.GamingId);
    }

    public async Task Activate(Guid id)
    {
        var profile = _settings.Modes.FirstOrDefault(entry => entry.Id == id);
        if (profile is null || !Available(profile.Kind) || Current?.Profile.Id == id) return;
        EndCurrent();
        var run = new ModeRun(profile, NativeWindows.ElapsedMilliseconds);
        Current = run;
        gaming.UseProfile(profile.Kind);
        if (profile.Kind == ModeKind.Focus && profile.Timer && !widgets.TimerActive)
        {
            widgets.Start(FocusPhase.Focus, widgets.Options.Seconds(FocusPhase.Focus));
            if (widgets.TimerActive) run.OwnedTimer = widgets.TimerRevision;
        }
        using var lifetime = new CancellationTokenSource();
        _activation = lifetime;
        Changed?.Invoke();
        try
        {
            foreach (var app in profile.Apps)
            {
                if (lifetime.IsCancellationRequested) return;
                var (name, result) = await dock.LaunchFromProfile(app, lifetime.Token);
                if (Current != run) return;
                run.Add(name, result);
                Changed?.Invoke();
            }
            if (lifetime.IsCancellationRequested) return;
            if (profile.SpotifyPlaylist is { } playlist)
                run.Add(Ui.Text("Spotify-Playlist"), OpenPlaylist(playlist));
            if (profile.ResumeSpotify)
            {
                var result = await resumeSpotify(lifetime.Token);
                if (Current != run || lifetime.IsCancellationRequested) return;
                run.Add("Spotify", result);
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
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
        EndCurrent();
        gaming.UseProfile(null, stopGame);
        Changed?.Invoke();
    }

    private void EndCurrent()
    {
        _activation?.Cancel();
        var run = Current;
        Current = null;
        // A timer that the user later edited or started independently is theirs.
        if (run?.OwnedTimer is ulong revision && widgets.TimerRevision == revision && widgets.TimerActive)
            widgets.Stop();
    }

    private static ModeActionResult OpenPlaylist(string playlist)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo($"spotify:playlist:{playlist}") { UseShellExecute = true });
            return ModeActionResult.Requested;
        }
        catch (System.ComponentModel.Win32Exception) { return ModeActionResult.Unavailable; }
    }

    internal static string Name(ModeProfile profile) => profile.Name.Length > 0 ? profile.Name :
        Ui.Text(profile.Kind == ModeKind.Focus ? "Fokus" : "Gaming");
}
