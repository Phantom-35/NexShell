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
    private CancellationTokenSource? _checkingRelease;
    private static readonly Uri LatestRelease = new("https://api.github.com/repos/Phantom-35/NexShell/releases/latest");
    private static readonly Uri Releases = new("https://api.github.com/repos/Phantom-35/NexShell/releases?per_page=20");

    private void BuildRelease(Panel root)
    {
        var card = Card(root, "Updates", "NexShell prüft GitHub nur auf Anfrage. Installation und Download erfolgen über die offizielle Release-Seite.");
        var previews = new CheckBox { Content = Ui.Text("Vorabversionen einbeziehen") };
        card.Children.Add(previews);
        var status = FieldLabel(card, "");
        status.TextWrapping = TextWrapping.Wrap;
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status, System.Windows.Automation.AutomationLiveSetting.Polite);
        var notes = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 7, 0, 4) };
        card.Children.Add(notes);
        Uri? page = null;
        var open = ActionButton(card, "Offizielle Release-Seite öffnen", () =>
        {
            if (page is null) return;
            try { using var process = Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            { status.Text = Ui.Text("Die offizielle Release-Seite konnte nicht geöffnet werden."); }
        });
        open.IsEnabled = false;
        Button? check = null;
        check = ActionButton(card, "Nach Updates suchen", async () =>
        {
            if (_checkingRelease is not null) return;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            _checkingRelease = timeout;
            check!.IsEnabled = false;
            page = null;
            open.IsEnabled = false;
            notes.Visibility = Visibility.Collapsed;
            status.Text = Ui.Text("Suche nach veröffentlichten Versionen …");
            try
            {
                bool includePreviews = previews.IsChecked == true;
                var available = await ReadReleases(includePreviews, timeout.Token);
                if (!IsLoaded) return;
                if (available is null)
                    status.Text = Ui.Text("Keine neuere veröffentlichte Version gefunden.");
                else
                {
                    status.Text = Ui.Format(available.Preview ? "Vorabversion {0} verfügbar" : "Stabile Version {0} verfügbar", available.Tag);
                    page = available.Page;
                    open.IsEnabled = true;
                    notes.Text = available.Notes;
                    notes.Visibility = available.Notes.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or JsonException or IOException)
            { if (IsLoaded) status.Text = Ui.Text("Die Update-Suche ist momentan nicht verfügbar."); }
            finally
            {
                _checkingRelease = null;
                check.IsEnabled = true;
            }
        });
    }

    private static async Task<ReleaseInfo?> ReadReleases(bool includePreviews, CancellationToken token)
    {
        using var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });
        http.DefaultRequestHeaders.UserAgent.ParseAdd("NexShell-Update");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        var address = includePreviews ? Releases : LatestRelease;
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
        var app = typeof(App).Assembly.GetName().Version ?? new Version(0, 10, 0);
        return ReleaseInfo.Select(data.ToArray(), new Version(app.Major, app.Minor, Math.Max(0, app.Build)),
            installedPreview: false, includePreviews);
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
