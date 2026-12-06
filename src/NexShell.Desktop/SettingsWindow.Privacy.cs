using System.Windows;
using System.Windows.Controls;
using NexShell.Core;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    internal event Action? OpenPrivacy;
    internal event Action<string>? ObsPassword;
    internal event Action<ChatProvider, string, string>? ChatCredential;

    private void BuildPrivacy(Panel root, Panel streaming)
    {
        var card = Card(root, "Mikrofon und Kamera", "Die Kameravorschau startet erst durch deine Aktion in der Dynamic Island.");
        Check(card, "Mikrofonsteuerung aktivieren", s => s.Privacy.Microphone,
            (s, v) => s with { Privacy = s.Privacy with { Microphone = v } });
        ActionButton(card, "Mikrofon-Tastenkürzel bearbeiten", () => Reveal(SettingsArea.System, ShortcutPage));
        Check(card, "Datenschutzindikatoren aktivieren", s => s.Privacy.Indicators,
            (s, v) => s with { Privacy = s.Privacy with { Indicators = v } });
        Check(card, "Webcam-Vorschau aktivieren", s => s.Privacy.Camera,
            (s, v) => s with { Privacy = s.Privacy with { Camera = v } });
        Check(card, "Vorschau spiegeln", s => s.Privacy.Mirror,
            (s, v) => s with { Privacy = s.Privacy with { Mirror = v } });
        ActionButton(card, "Datenschutz öffnen", () => OpenPrivacy?.Invoke());

        var obs = Card(streaming, "OBS");
        Check(obs, "OBS-Integration aktivieren", s => s.Privacy.Obs,
            (s, v) => s with { Privacy = s.Privacy with { Obs = v } });
        var twitch = Card(streaming, "Twitch-Chat");
        Check(twitch, "Twitch-Chat aktivieren", s => s.Privacy.Twitch,
            (s, v) => s with { Privacy = s.Privacy with { Twitch = v } });
        var youtube = Card(streaming, "YouTube-Chat");
        Check(youtube, "YouTube-Chat aktivieren", s => s.Privacy.YouTube,
            (s, v) => s with { Privacy = s.Privacy with { YouTube = v } });
        const string trust = "Nur lesende OAuth-Tokens einer eigenen autorisierten Anwendung eingeben. NexShell speichert sie ausschließlich im Arbeitsspeicher.";
        var twitchAccess = Disclosure(twitch, "Chat-Zugang für diese Sitzung");
        var youtubeAccess = Disclosure(youtube, "Chat-Zugang für diese Sitzung");
        FieldLabel(twitchAccess, trust);
        FieldLabel(youtubeAccess, trust);
        ChatFields(twitchAccess, ChatProvider.Twitch, "Twitch-Kanalname", s => s.Privacy.Twitch);
        ChatFields(youtubeAccess, ChatProvider.YouTube, "YouTube-Video-ID", s => s.Privacy.YouTube);

        var options = Disclosure(obs, "OBS-Verbindung");
        Number(options, "OBS-Port auf 127.0.0.1", 1, 65535, 1, "", s => s.Privacy.ObsPort,
            (s, v) => s with { Privacy = s.Privacy with { ObsPort = v } });
        FieldLabel(options, "OBS-WebSocket mit Passwort in OBS selbst einschalten. Das Passwort wird für dieses Windows-Konto geschützt.");
        var password = new PasswordBox { MaxLength = 512, MinHeight = 28, Margin = new Thickness(0, 3, 0, 6) };
        System.Windows.Automation.AutomationProperties.SetName(password, Ui.Text("OBS-Passwort"));
        SettingRow(options, "OBS-Passwort", password);
        ActionButton(options, "OBS-Passwort speichern", () =>
        {
            if (password.Password is { Length: > 0 } value) ObsPassword?.Invoke(value);
            password.Clear();
        });
        ActionButton(options, "Gespeichertes OBS-Passwort löschen", () => { password.Clear(); ObsPassword?.Invoke(""); });
    }

    private void ChatFields(Panel panel, ChatProvider source, string targetLabel, Func<AppSettings, bool> enabled)
    {
        var target = new TextBox { MaxLength = 25, MinHeight = 28, Margin = new Thickness(0, 3, 0, 6) };
        System.Windows.Automation.AutomationProperties.SetName(target, Ui.Text(targetLabel));
        SettingRow(panel, targetLabel, target);
        var token = new PasswordBox { MaxLength = 2048, MinHeight = 28, Margin = new Thickness(0, 3, 0, 6) };
        System.Windows.Automation.AutomationProperties.SetName(token, Ui.Text("OAuth-Token"));
        SettingRow(panel, "OAuth-Token", token);
        var set = ActionButton(panel, "Autorisierung übernehmen", () =>
        {
            if (token.Password is { Length: > 0 } value) ChatCredential?.Invoke(source, target.Text.Trim(), value);
            token.Clear();
        });
        var remove = ActionButton(panel, "Autorisierung vergessen", () => { token.Clear(); target.Clear(); ChatCredential?.Invoke(source, "", ""); });
        _readers.Add(settings => set.IsEnabled = target.IsEnabled = token.IsEnabled = enabled(settings));
    }
}
