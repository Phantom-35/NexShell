using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using NexShell.Core;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    private Button? _checkForUpdates;
    private CancellationTokenSource? _checkingRelease;
    private CancellationTokenSource? _downloadingRelease;
    private static readonly Uri LatestRelease = new("https://api.github.com/repos/Phantom-35/NexShell/releases/latest");
    private static readonly Uri Releases = new("https://api.github.com/repos/Phantom-35/NexShell/releases?per_page=20");

    internal void BuildRelease(Panel root, Func<bool, CancellationToken, Task<ReleaseInfo?>>? previewLookup = null)
    {
        var card = Card(root, null);
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        var installed = SettingRow(card, $"NexShell {typeof(App).Assembly.GetName().Version?.ToString(3)}", actions);
        installed.Hint = Ui.Text("Installierte Version");
        var previews = new CheckBox { Content = Ui.Text("Vorabversionen einbeziehen"), IsChecked = Beta };
        card.Children.Add(previews);
        card = Card(root, null);
        var result = (SettingsSection)root.Children[^1];
        result.Visibility = Visibility.Collapsed;
        var status = new SoftText { FontSize = 19, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(14, 12, 14, 12) };
        card.Children.Add(status);
        status.Visibility = Visibility.Collapsed;
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status, System.Windows.Automation.AutomationLiveSetting.Polite);
        var metadata = Note(card, "");
        metadata.Margin = new Thickness(14, -8, 14, 10);
        metadata.Visibility = Visibility.Collapsed;
        var notes = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(16, 4, 16, 16) };
        var meter = new ProgressBar { Minimum = 0, Maximum = 100, Visibility = Visibility.Collapsed, Margin = new Thickness(14, 12, 14, 12) };
        System.Windows.Automation.AutomationProperties.SetName(meter, Ui.Text("Downloadfortschritt"));
        card.Children.Add(meter);
        Uri? page = null;
        // Only a signed release is offered. Whoever could publish a file here cannot sign it.
        ReleaseInfo? signed = null;
        ReleaseInfo? direct = null;
        var open = ActionButton(card, "Offizielle Release-Seite öffnen", () =>
        {
            if (page is null) return;
            try { using var process = Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            { status.Text = Ui.Text("Die offizielle Release-Seite konnte nicht geöffnet werden."); }
        });
        open.IsEnabled = false;
        open.Visibility = Visibility.Collapsed;
        Button? check = null;
        Button? download = null;
        var cancel = ActionButton(card, "Download abbrechen", () => _downloadingRelease?.Cancel());
        cancel.Visibility = Visibility.Collapsed;
        download = ActionButton(card, "Setup herunterladen", async () =>
        {
            if (signed is not { Package: { } target } release || _checkingRelease is not null || _downloadingRelease is not null) return;
            var install = direct;
            string? destination = null;
            if (install is null)
            {
                var dialog = new SaveFileDialog { Filter = "Windows Setup (*.exe)|*.exe", FileName = target.Name,
                    DefaultExt = ".exe", AddExtension = true };
                if (dialog.ShowDialog(this) != true) return;
                if (!string.Equals(Path.GetFileName(dialog.FileName), target.Name, StringComparison.OrdinalIgnoreCase) || File.Exists(dialog.FileName))
                {
                    status.Text = Ui.Text("Wähle einen Ordner ohne gleichnamiges Setup.");
                    return;
                }
                destination = dialog.FileName;
            }
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(8));
            _downloadingRelease = timeout;
            download!.IsEnabled = check!.IsEnabled = false;
            meter.Value = 0;
            meter.Visibility = cancel.Visibility = Visibility.Visible;
            status.Text = Ui.Text("Setup wird heruntergeladen …");
            try
            {
                var progress = new Progress<int>(value =>
                {
                    if (ReferenceEquals(_downloadingRelease, timeout)) meter.Value = value;
                });
                if (install is not null)
                {
                    await UpdateDownload.Install(install, InstalledVersion, progress, timeout.Token);
                    ExitRequested?.Invoke();
                }
                else
                {
                    await UpdateDownload.SaveSigned(release, destination!, progress, timeout.Token);
                    status.Text = Ui.Text("Setup gespeichert. Die Installation startest du selbst.");
                }
            }
            catch (OperationCanceledException) { status.Text = Ui.Text("Download abgebrochen oder Zeitlimit erreicht."); }
            catch (InvalidDataException) { status.Text = Ui.Text("Die Signatur, Größe oder Prüfsumme des Updates ist ungültig."); }
            catch (System.ComponentModel.Win32Exception) { status.Text = Ui.Text("Windows hat das Setup nicht gestartet."); }
            catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException)
            { status.Text = Ui.Text("Das Setup konnte nicht gespeichert werden. Prüfe Verbindung, Speicherplatz und Zielordner."); }
            finally
            {
                _downloadingRelease = null;
                meter.Visibility = cancel.Visibility = Visibility.Collapsed;
                download.IsEnabled = check.IsEnabled = true;
            }
        }, "SettingsPrimary");
        card.Children.Add(notes);
        download.IsEnabled = false;
        download.Visibility = Visibility.Collapsed;
        check = Pill("Nach Updates suchen", async () =>
        {
            if (_checkingRelease is not null || _downloadingRelease is not null) return;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            _checkingRelease = timeout;
            check!.IsEnabled = false;
            page = null;
            signed = null;
            direct = null;
            metadata.Text = "";
            metadata.Visibility = Visibility.Collapsed;
            download.IsEnabled = false;
            download.Visibility = Visibility.Collapsed;
            open.IsEnabled = false;
            open.Visibility = Visibility.Collapsed;
            notes.Children.Clear();
            result.Visibility = Visibility.Visible;
            notes.Visibility = Visibility.Collapsed;
            status.Visibility = Visibility.Visible;
            status.Text = Ui.Text("Suche nach veröffentlichten Versionen …");
            try
            {
                bool includePreviews = previews.IsChecked == true;
                var available = await (_preview && previewLookup is not null ? previewLookup : ReadReleases)(includePreviews, timeout.Token);
                if (!IsLoaded) return;
                if (available is null)
                    status.Text = Ui.Text("Keine neuere veröffentlichte Version gefunden.");
                else
                {
                    status.Text = Ui.Format(available.Preview ? "Vorabversion {0} verfügbar" : "Version {0} verfügbar", available.Tag);
                    page = available.Page;
                    open.IsEnabled = true;
                    open.Visibility = Visibility.Visible;
                    ReleaseNotes.Render(notes, available.Notes);
                    notes.Visibility = available.Notes.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                    signed = available is { Package: not null, Signature: not null } ? available : null;
                    if (!_preview && signed is not null && UpdateDownload.InstalledHere())
                        direct = available;
                    download.Content = Ui.Text(direct is null ? "Setup herunterladen" : "Herunterladen und installieren");
                    System.Windows.Automation.AutomationProperties.SetName(download, (string)download.Content);
                    download.IsEnabled = signed is not null;
                    download.Visibility = signed is null ? Visibility.Collapsed : Visibility.Visible;
                    metadata.Text = string.Join(" · ", new[] { available.Published?.ToLocalTime().ToString("d"),
                        signed is null ? Ui.Text("Kein signiertes Paket verfügbar") : Ui.Format("{0:0.0} MiB", signed.Package!.Bytes / 1048576d) }
                        .OfType<string>());
                    metadata.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or JsonException or IOException or InvalidDataException)
            { if (IsLoaded) status.Text = Ui.Text("Die Update-Suche ist momentan nicht verfügbar."); }
            finally
            {
                _checkingRelease = null;
                check.IsEnabled = true;
            }
        });
        _checkForUpdates = check;
        actions.Children.Add(check);
    }

    private static async Task<ReleaseInfo?> ReadReleases(bool includePreviews, CancellationToken token)
    {
        using var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });
        http.DefaultRequestHeaders.UserAgent.ParseAdd("NexShell-Update");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        if (includePreviews && await ReadChannel(http, Releases, true, token).ConfigureAwait(false) is { } preview)
            return preview;
        return await ReadChannel(http, LatestRelease, false, token).ConfigureAwait(false);
    }

    private static async Task<ReleaseInfo?> ReadChannel(HttpClient http, Uri address, bool includePreviews, CancellationToken token)
    {
        using var response = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        const int limit = 512 * 1024;
        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException();
        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var data = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await stream.ReadAsync(chunk, token).ConfigureAwait(false)) > 0)
        {
            if (data.Length + read > limit) throw new InvalidDataException();
            data.Write(chunk, 0, read);
        }
        return ReleaseInfo.Select(data.ToArray(), InstalledVersion, includePreviews);
    }

    // Everything before 1.0 is a beta. Without the preview channel such a build would never find its successor.
    private static bool Beta => InstalledVersion.Major == 0;

    private static Version InstalledVersion
    {
        get
        {
            var app = typeof(App).Assembly.GetName().Version ?? new Version(0, 10, 0);
            return new(app.Major, app.Minor, Math.Max(0, app.Build));
        }
    }

    private void ExportDiagnostics()
    {
        var dialog = new SaveFileDialog { Filter = "JSON (*.json)|*.json", FileName = "NexShell-Diagnose.json", AddExtension = true };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var report = new
            {
                version = typeof(App).Assembly.GetName().Version?.ToString(3),
                windowsBuild = Environment.OSVersion.Version.Build,
                runtime = Environment.Version.ToString(),
                architecture = RuntimeInformation.ProcessArchitecture.ToString(),
                monitors = _availableTargets.Length,
                renderer = "WPF",
                modules = new { island = _value.ShowNotch, dock = _value.ShowDock, monitoring = _value.Gaming.Monitor,
                    fpsSource = _value.Gaming.FpsSource.ToString(), phone = _value.Phone.Enabled, webcam = _value.Privacy.Camera,
                    obs = _value.Privacy.Obs, clipboard = _value.Productivity.Clipboard }
            };
            File.WriteAllText(dialog.FileName, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
            Report(Ui.Text("Diagnosebericht exportiert."));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Report(Ui.Text("Der Diagnosebericht konnte nicht gespeichert werden.")); }
    }
}
