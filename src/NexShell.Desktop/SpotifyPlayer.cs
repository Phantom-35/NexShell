using System.Diagnostics;
using System.Windows.Automation;
using NexShell.Core;

namespace NexShell.Desktop;

/// <summary>
/// Opens a playlist through Spotify's registered link and starts it with the page's own play button.
/// A playlist link only navigates and media sessions can only continue the previous queue, so the button is
/// invoked through Windows UI Automation. No account access, no pointer or keyboard input, no pixels.
/// </summary>
internal static class SpotifyPlayer
{
    private static readonly TimeSpan LoadLimit = TimeSpan.FromSeconds(25);
    private static readonly Condition Buttons = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
    private static readonly Condition Pages = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document);

    /// <param name="knownName">The playlist's name from an earlier run, used to recognise its page.</param>
    /// <param name="state">Reads the confirmed Spotify playback state from the Windows media session.</param>
    public static async Task<(ModeActionResult Result, string? Name)> Play(string playlist, string? knownName, Func<Playback?> state, CancellationToken token)
    {
        if (ModeProfile.ParsePlaylist(playlist) is not { } id) return (ModeActionResult.Unavailable, null);
        // The page does not expose its id. A changed title, the known name or a settled page identify it instead.
        string? before = await Task.Run(() => IsRunning() && Page() is { } open ? Title(open) : null, token);
        try
        {
            using var link = Process.Start(new ProcessStartInfo($"spotify:playlist:{id}") { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception) { return (ModeActionResult.Unavailable, null); }

        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < LoadLimit)
        {
            await Task.Delay(450, token);
            var target = await Task.Run(Find, token);
            if (target is not { } page || !PlaylistPage.Accept(page.Name, before, knownName, clock.Elapsed)) continue;
            bool playing = state() == Playback.Playing;
            if (!await Task.Run(() => Invoke(page.Button), token)) continue;
            // From here on the music has changed. Even a mode that ends now has to know the outcome.
            token = CancellationToken.None;
            if (!playing)
                return (await Settles(state, Playback.Playing, token) ? ModeActionResult.Done : ModeActionResult.Requested, page.Name);
            // The same button pauses a playlist that is already running. Undo that and leave the music alone.
            if (!await Settles(state, Playback.Paused, token, 900)) return (ModeActionResult.Done, page.Name);
            await Task.Run(() => Invoke(page.Button), token);
            return (await Settles(state, Playback.Playing, token) ? ModeActionResult.AlreadyOpen : ModeActionResult.Requested, page.Name);
        }
        // The playlist is open, but NexShell could not confirm a play button. Say so instead of claiming success.
        return (ModeActionResult.Requested, null);
    }

    public static bool IsRunning() => MainWindow() != 0;

    private static async Task<bool> Settles(Func<Playback?> state, Playback wanted, CancellationToken token, int limit = 4000)
    {
        for (int waited = 0; waited < limit; waited += 150)
        {
            if (state() == wanted) return true;
            await Task.Delay(150, token);
        }
        return state() == wanted;
    }

    private static nint MainWindow()
    {
        var processes = Process.GetProcessesByName("Spotify");
        try { return processes.Select(item => { try { return item.MainWindowHandle; } catch (InvalidOperationException) { return 0; } }).FirstOrDefault(handle => handle != 0); }
        finally { foreach (var item in processes) item.Dispose(); }
    }

    private static AutomationElement? Page()
    {
        try { return MainWindow() is not 0 and var window ? AutomationElement.FromHandle(window).FindFirst(TreeScope.Descendants, Pages) : null; }
        catch (Exception ex) when (Gone(ex)) { return null; }
    }

    private static string? Title(AutomationElement page)
    {
        try
        {
            string title = page.Current.Name ?? "";
            int end = title.LastIndexOf(" | ", StringComparison.Ordinal);
            return end > 0 ? title[..end].Trim() : null;
        }
        catch (Exception ex) when (Gone(ex)) { return null; }
    }

    private static (AutomationElement Button, string Name)? Find()
    {
        if (Page() is not { } page || Title(page) is not { Length: > 0 } shown) return null;
        try
        {
            (AutomationElement Button, double Size)? best = null;
            foreach (AutomationElement button in page.FindAll(TreeScope.Descendants, Buttons))
            {
                var info = button.Current;
                var area = info.BoundingRectangle;
                if (area.IsEmpty || !info.IsEnabled || !(info.ClassName ?? "").Contains("button-primary", StringComparison.Ordinal)) continue;
                // The playlist's play button is the largest round primary button; "show more" is wide, the player bar's is smaller.
                double ratio = area.Width / Math.Max(1, area.Height);
                if (ratio is < .85 or > 1.18 || best is { } known && known.Size >= area.Width) continue;
                best = (button, area.Width);
            }
            return best is { } pick && (pick.Button.Current.Name ?? "").Contains(shown, StringComparison.CurrentCultureIgnoreCase)
                ? (pick.Button, shown) : null;
        }
        catch (Exception ex) when (Gone(ex)) { return null; }
    }

    private static bool Invoke(AutomationElement button)
    {
        try { ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke(); return true; }
        catch (Exception ex) when (Gone(ex)) { return false; }
    }

    private static bool Gone(Exception ex) => ex is ElementNotAvailableException or ElementNotEnabledException or InvalidOperationException
        or System.Runtime.InteropServices.COMException or ArgumentException or TimeoutException;
}
