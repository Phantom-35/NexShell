using System.Windows;
using System.Windows.Controls;
using NexShell.Core;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    internal event Action<Guid>? ActivateMode;
    internal event Action? StopMode;
    internal Func<QuickTask[]>? ProfileTasks { get; set; }

    private void BuildModes(Panel root)
    {
        var card = Card(root, null, "Ein Modus öffnet deine Apps, startet deine Playlist und stellt den PC passend ein. Beim Beenden macht er das wieder rückgängig.");
        var chooser = ChoiceBox("Arbeitsprofile");
        _modeChooser = chooser;
        ModeProfile? displayed = null;
        var summary = SettingRow(card, "Arbeitsprofil", chooser);
        var profileApps = new SettingsRows();
        card.Children.Add(profileApps);
        ActionButton(card, "Profil anlegen", () =>
        {
            if (_value.Modes.Length >= 12) return;
            var profile = new ModeProfile { Id = Guid.NewGuid(), Name = Ui.Text("Eigenes Profil"), Kind = ModeKind.Focus };
            Submit(_value with { Modes = [.. _value.Modes, profile] });
            chooser.SelectedItem = ((IEnumerable<Choice<Guid>>)chooser.ItemsSource).FirstOrDefault(item => item.Value == profile.Id);
        });
        var stop = ActionButton(card, "Aktives Arbeitsprofil beenden", () => StopMode?.Invoke());
        stop.IsEnabled = _runningMode is not null;
        _stopModeButton = stop;
        ActionButton(card, "Profil starten", () =>
        {
            if (chooser.SelectedItem is Choice<Guid> selected) ActivateMode?.Invoke(selected.Value);
        }, "SettingsPrimary");
        var details = Disclosure(card, "Profil bearbeiten");
        var name = Input(Ui.Text("Profilname"));
        name.MaxLength = 48;
        SettingRow(details, "Profilname", name);
        var kind = ChoiceBox("Profiltyp");
        kind.SelectedValuePath = "Value";
        kind.ItemsSource = Choices((ModeKind.Focus, "Fokus"), (ModeKind.Gaming, "Zocken"));
        SettingRow(details, "Profiltyp", kind);
        var quiet = Option("NexShell-Routinehinweise reduzieren");
        var timer = Option("Beim Start einen Fokus-Timer starten");
        var tidy = Option("Andere Fenster wegräumen");
        var hideDock = Option("Dock ausblenden");
        var closeApps = Option("Geöffnete Apps am Ende schließen");
        var withGame = Option("Von selbst starten, wenn ein Spiel läuft");
        var task = ChoiceBox("Aktuelle Aufgabe");
        task.SelectedValuePath = "Value";
        SettingRow(details, "Aktuelle Aufgabe", task);
        var app = ChoiceBox("Apps beim Profilstart öffnen");
        var chosen = new List<string>();
        var pickApp = new StackPanel { Orientation = Orientation.Horizontal };
        pickApp.Children.Add(app);
        SettingRow(details, "Apps beim Profilstart öffnen", pickApp);
        var apps = new SettingsRows();
        details.Children.Add(apps);
        var addApp = Pill("App hinzufügen", () =>
        {
            if (app.SelectedItem is Choice<string> picked && chosen.Count < 8 &&
                !chosen.Contains(picked.Value, StringComparer.OrdinalIgnoreCase))
            {
                chosen.Add(picked.Value);
                RenderApps();
            }
        });
        addApp.Margin = new Thickness(8, 0, 0, 0);
        pickApp.Children.Add(addApp);
        var media = Disclosure(details, "Spotify-Aktionen");
        var resume = new CheckBox { Content = Ui.Text("Vorhandene Spotify-Wiedergabe starten oder fortsetzen") };
        media.Children.Add(resume);
        var playlist = Input(Ui.Text("Spotify-Playlist-Link"));
        playlist.MaxLength = 250;
        SettingRow(media, "Spotify-Playlist-Link", playlist);
        var feedback = Note(details, "");
        System.Windows.Automation.AutomationProperties.SetLiveSetting(feedback, System.Windows.Automation.AutomationLiveSetting.Polite);
        var remove = ActionButton(details, "Eigenes Profil entfernen", () =>
        {
            if (chooser.SelectedItem is Choice<Guid> selected && Custom(selected.Value))
                Submit(_value with { Modes = _value.Modes.Where(item => item.Id != selected.Value).ToArray() });
        }, "SettingsDestructive");
        ActionButton(details, "Profil speichern", Save, "SettingsPrimary");

        InstalledApp[]? appCatalog = null;
        QuickTask[]? taskCatalog = null;
        _readers.Add(settings =>
        {
            if (!ReferenceEquals(appCatalog, _catalog))
            {
                appCatalog = _catalog;
                var candidates = (appCatalog ?? []).Concat(settings.Pins.Where(AppSettings.IsExecutablePath)
                    .Select(key => new InstalledApp(key, DockModel.Label(key), key)));
                app.ItemsSource = candidates.DistinctBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                    .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(item => new Choice<string>(item.Key, item.Name)).ToArray();
            }
            if (ProfileTasks?.Invoke() is { } tasks && !ReferenceEquals(taskCatalog, tasks))
            {
                var selectedTask = task.SelectedItem is Choice<Guid?> before ? before.Value : displayed?.TaskId;
                taskCatalog = tasks;
                task.ItemsSource = tasks.Where(item => !item.Done).Select(item => new Choice<Guid?>(item.Id, item.Title))
                    .Prepend(new(null, Ui.Text("Keine Aufgabe"))).ToArray();
                task.SelectedValue = selectedTask;
            }
            Guid id = (chooser.SelectedItem as Choice<Guid>)?.Value ?? ModeProfile.FocusId;
            var options = settings.Modes.Select(profile => new Choice<Guid>(profile.Id, ModeWorkspace.Name(profile))).ToArray();
            if (chooser.ItemsSource is not Choice<Guid>[] old || !old.SequenceEqual(options))
            {
                chooser.ItemsSource = options;
                chooser.SelectedItem = options.FirstOrDefault(item => item.Value == id) ?? options.FirstOrDefault();
            }
            Load();
        });
        chooser.SelectionChanged += (_, _) => Load();

        CheckBox Option(string label)
        {
            var box = new CheckBox { Content = Ui.Text(label) };
            details.Children.Add(box);
            return box;
        }

        static bool Custom(Guid id) => id != ModeProfile.FocusId && id != ModeProfile.GamingId;

        void Load()
        {
            if (chooser.SelectedItem is not Choice<Guid> selected ||
                _value.Modes.FirstOrDefault(item => item.Id == selected.Value) is not { } profile ||
                ReferenceEquals(displayed, profile)) return;
            // Every settings change brings new but equal profiles. Only a real difference may replace what is being edited.
            bool same = displayed is not null && displayed.Apps.SequenceEqual(profile.Apps) &&
                displayed with { Apps = profile.Apps, PlaylistName = profile.PlaylistName } == profile;
            displayed = profile;
            if (same) return;
            summary.Hint = string.Join(" · ", new[] {
                Ui.Text(profile.Kind == ModeKind.Gaming ? "Zocken" : "Fokus"),
                profile.Quiet ? Ui.Text("NexShell-Routinehinweise reduziert") : null,
                profile.Timer ? Ui.Text("Fokus-Timer") : null,
                profile.TaskId is not null ? Ui.Text("Aktuelle Aufgabe") : null,
                profile.SpotifyPlaylist is not null ? profile.PlaylistName ?? "Spotify" : profile.ResumeSpotify ? "Spotify" : null,
                profile.Volume is int level ? Ui.Format("Lautstärke {0} %", level) : null,
                profile.TidyWindows ? Ui.Text("Fenster weg") : null,
                profile.HideDock ? Ui.Text("Dock weg") : null
            }.OfType<string>());
            profileApps.Children.Clear();
            foreach (var key in profile.Apps)
                profileApps.Children.Add(AppRow(key, _catalog?.FirstOrDefault(item => item.Key == key)?.Name ?? DockModel.Label(key)));
            name.Text = ModeWorkspace.Name(profile);
            kind.SelectedValue = profile.Kind;
            kind.IsEnabled = remove.IsEnabled = Custom(profile.Id);
            quiet.IsChecked = profile.Quiet;
            timer.IsChecked = profile.Timer;
            tidy.IsChecked = profile.TidyWindows;
            hideDock.IsChecked = profile.HideDock;
            closeApps.IsChecked = profile.CloseApps;
            withGame.IsChecked = profile.StartWithGame;
            withGame.IsEnabled = profile.Kind == ModeKind.Gaming;
            task.SelectedValue = profile.TaskId;
            playlist.Text = profile.SpotifyPlaylist ?? "";
            resume.IsChecked = profile.ResumeSpotify;
            feedback.Text = "";
            chosen.Clear();
            chosen.AddRange(profile.Apps);
            RenderApps();
        }

        void RenderApps()
        {
            apps.Children.Clear();
            foreach (string key in chosen)
            {
                var label = _catalog?.FirstOrDefault(item => item.Key == key)?.Name ?? DockModel.Label(key);
                var row = AppRow(key, label);
                var drop = Pill("Entfernen", () => { chosen.Remove(key); RenderApps(); });
                System.Windows.Automation.AutomationProperties.SetName(drop, Ui.Format("{0} entfernen", label));
                DockPanel.SetDock(drop, Dock.Right);
                row.Children.Insert(0, drop);
                apps.Children.Add(row);
            }
        }

        void Save()
        {
            if (displayed is not { } profile || string.IsNullOrWhiteSpace(name.Text)) return;
            if (!string.IsNullOrWhiteSpace(playlist.Text) && ModeProfile.ParsePlaylist(playlist.Text) is null)
            {
                feedback.Text = Ui.Text("Bitte einen gültigen Spotify-Playlist-Link eingeben.");
                return;
            }
            var edited = profile with
            {
                // The own name of a built-in mode is not stored, so it follows the language.
                Name = name.Text.Trim() is var typed && !Custom(profile.Id) && typed == ModeWorkspace.Name(profile with { Name = "" }) ? "" : typed, Kind = kind.SelectedValue is ModeKind mode ? mode : profile.Kind,
                Quiet = quiet.IsChecked == true, TidyWindows = tidy.IsChecked == true, HideDock = hideDock.IsChecked == true,
                CloseApps = closeApps.IsChecked == true, StartWithGame = withGame.IsChecked == true, Ready = true,
                PlaylistName = ModeProfile.ParsePlaylist(playlist.Text) == profile.SpotifyPlaylist ? profile.PlaylistName : null, Timer = timer.IsChecked == true, // A finished or not yet loaded task is not in the list and stays as it was.
                TaskId = task.SelectedItem is Choice<Guid?> pickedTask ? pickedTask.Value : profile.TaskId,
                SpotifyPlaylist = ModeProfile.ParsePlaylist(playlist.Text), ResumeSpotify = resume.IsChecked == true, Apps = chosen.ToArray()
            };
            Submit(_value with { Modes = _value.Modes.Select(value => value.Id == edited.Id ? edited : value).ToArray() });
            feedback.Text = Ui.Text("Profil gespeichert");
        }
    }
}
