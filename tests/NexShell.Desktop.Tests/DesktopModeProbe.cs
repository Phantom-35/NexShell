using System.Diagnostics;
using System.IO;
using System.Windows;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    /// <summary>Puts two neutral windows away and brings exactly those back without taking the focus.</summary>
    public static int RunTidy(Application app) => Run(app, async () =>
    {
        using var fixture = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--preview-fixture") { UseShellExecute = false })!;
        using var tracker = new WindowTracker();
        try
        {
            TrackedWindow[] Mine() => tracker.Capture().Windows.Where(window => window.ProcessId == fixture.Id && window.Title is FirstTitle or SecondTitle).ToArray();
            await Until(() => Mine().Length == 2, "The neutral windows did not open.");
            var windows = Mine();
            if (!windows.All(WindowTracker.Minimize)) throw new InvalidOperationException("Windows refused to minimize a neutral window.");
            await Until(() => Mine().Length == 2 && Mine().All(window => window.Minimized), "The windows were not put away.");
            nint front = NativeWindows.ForegroundWindow;
            if (!windows.All(WindowTracker.RestoreMinimized)) throw new InvalidOperationException("Windows refused to restore a neutral window.");
            await Until(() => Mine().Length == 2 && Mine().All(window => !window.Minimized), "The windows did not come back.");
            if (NativeWindows.ForegroundWindow != front) throw new InvalidOperationException("Restoring took the focus.");
            Console.WriteLine("PASS windows are put away and return without taking the focus.");
        }
        finally { if (!fixture.HasExited) fixture.Kill(); }
    });

    /// <summary>
    /// Runs a real mode against the installed Spotify and the real output volume, then checks that ending it gives everything back.
    /// Started by hand only: it is audible for a moment.
    /// </summary>
    public static int RunMode(Application app, string playlist) => Run(app, async () =>
    {
        var display = NativeWindows.GetDisplays().First(item => item.Primary);
        string profile = Path.Combine(Path.GetTempPath(), "NexShell-QA", Guid.NewGuid().ToString("N"));
        var output = new OutputAudio();
        using var productivity = new ProductivityWorkspace(profile, (_, _) => { });
        using var widgets = new WidgetWorkspace(profile, _ => { }, (_, _) => { });
        using var gaming = new GamingWorkspace(app.Dispatcher, _ => { });
        using var privacy = new PrivacyWorkspace(app.Dispatcher, profile);
        using var phone = new PhoneWorkspace(app.Dispatcher, profile, productivity, () => null);
        using var island = new NotchWorkspace(app.Dispatcher, () => { }, (text, ex) => Console.WriteLine($"{text} {ex?.Message}"),
            productivity, widgets, phone, gaming, privacy, output);
        using var dock = new DockWorkspace(profile, output, () => { }, () => { }, () => { }, _ => { }, (text, ex) => Console.WriteLine($"{text} {ex?.Message}"));
        using var modes = new ModeWorkspace(widgets, gaming, dock, island, output, _ => { });
        using var audio = output.Attach(() => { }, () => { });
        int before = audio.Rebind()?.Percent ?? throw new InvalidOperationException("No output device.");
        int target = before >= 10 ? before - 8 : before + 8;
        var settings = new AppSettings
        {
            Modes = [ModeProfile.Defaults()[0], ModeProfile.Defaults()[1] with { SpotifyPlaylist = playlist, Volume = target, HideDock = true }]
        }.Normalize();
        island.Modes = modes;
        modes.Changed += island.PresentMode;
        productivity.Update(settings);
        dock.Update(settings, display, true, false, [display]);
        island.Update(settings, display, display, false, null, []);
        modes.Update(settings);

        await modes.Activate(ModeProfile.GamingId);
        foreach (var step in modes.Current!.Steps) Console.WriteLine($"{step.Kind}: {step.Result}");
        if (modes.Current.Result(ModeStepKind.Music) is not (ModeActionResult.Done or ModeActionResult.AlreadyOpen) ||
            island.SpotifyState() != Playback.Playing) throw new InvalidOperationException("The chosen playlist is not confirmed as playing.");
        if (audio.Read()?.Percent is not int now || Math.Abs(now - target) > 1) throw new InvalidOperationException("The mode volume was not set.");
        if (!modes.HidesDock) throw new InvalidOperationException("The Dock was not released to the mode.");
        Console.WriteLine($"PASS the playlist “{modes.Current.Steps.First(step => step.Kind == ModeStepKind.Music).Label}” plays and the volume is set.");
        modes.Stop();
        for (int i = 0; i < 40 && island.SpotifyState() == Playback.Playing; i++) await Task.Delay(75);
        if (island.SpotifyState() == Playback.Playing) throw new InvalidOperationException("The music survived the mode.");
        if (audio.Read()?.Percent is not int after || Math.Abs(after - before) > 1) throw new InvalidOperationException("The previous volume was not returned.");
        Console.WriteLine("PASS ending the mode pauses its music and returns the volume.");
    });
}
