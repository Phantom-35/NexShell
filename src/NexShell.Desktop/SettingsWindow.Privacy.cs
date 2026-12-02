using System.Windows;
using System.Windows.Controls;
using NexShell.Core;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    internal event Action? OpenPrivacy;
    internal event Action<string>? ObsPassword;
    internal event Action<ChatProvider, string, string>? ChatCredential;

    private void BuildPrivacy(Panel root)
    {
        var card = Card(root, "Datenschutz und Streaming", "Mikrofon, Kamera und OBS innerhalb der Dynamic Island.");
        Check(card, "Mikrofonsteuerung aktivieren", s => s.Privacy.Microphone,
            (s, v) => s with { Privacy = s.Privacy with { Microphone = v } });
        FieldLabel(card, "Ctrl + Alt + M schaltet das Windows-Standardaufnahmegerät um. Das Kürzel ist unter Tastenkürzel einstellbar.");
        Check(card, "Datenschutzindikatoren aktivieren", s => s.Privacy.Indicators,
            (s, v) => s with { Privacy = s.Privacy with { Indicators = v } });
        Check(card, "Webcam-Vorschau aktivieren", s => s.Privacy.Camera,
            (s, v) => s with { Privacy = s.Privacy with { Camera = v } });
        Check(card, "Vorschau spiegeln", s => s.Privacy.Mirror,
            (s, v) => s with { Privacy = s.Privacy with { Mirror = v } });
        Check(card, "OBS-Integration aktivieren", s => s.Privacy.Obs,
            (s, v) => s with { Privacy = s.Privacy with { Obs = v } });
        Check(card, "Twitch-Chat aktivieren", s => s.Privacy.Twitch,
            (s, v) => s with { Privacy = s.Privacy with { Twitch = v } });
        Check(card, "YouTube-Chat aktivieren", s => s.Privacy.YouTube,
            (s, v) => s with { Privacy = s.Privacy with { YouTube = v } });
        ActionButton(card, "Datenschutz öffnen", () => OpenPrivacy?.Invoke());

        var chat = Disclosure(card, "Chat-Zugang für diese Sitzung");
        FieldLabel(chat, "Nur lesende OAuth-Tokens einer eigenen autorisierten Anwendung eingeben. NexShell speichert sie ausschließlich im Arbeitsspeicher.");
        ChatFields(chat, ChatProvider.Twitch, "Twitch-Kanalname", s => s.Privacy.Twitch);
        ChatFields(chat, ChatProvider.YouTube, "YouTube-Video-ID", s => s.Privacy.YouTube);

        var options = Disclosure(card, "OBS-Verbindung");
        Number(options, "OBS-Port auf 127.0.0.1", 1, 65535, 1, "", s => s.Privacy.ObsPort,
            (s, v) => s with { Privacy = s.Privacy with { ObsPort = v } });
        FieldLabel(options, "OBS-WebSocket mit Passwort in OBS selbst einschalten. Das Passwort wird für dieses Windows-Konto geschützt.");
        var password = new PasswordBox { MaxLength = 512, MinHeight = 28, Margin = new Thickness(0, 3, 0, 6) };
        System.Windows.Automation.AutomationProperties.SetName(password, Ui.Text("OBS-Passwort"));
        options.Children.Add(password);
        ActionButton(options, "OBS-Passwort speichern", () =>
        {
            if (password.Password is { Length: > 0 } value) ObsPassword?.Invoke(value);
            password.Clear();
        });
        ActionButton(options, "Gespeichertes OBS-Passwort löschen", () => { password.Clear(); ObsPassword?.Invoke(""); });
    }

    private void ChatFields(Panel panel, ChatProvider source, string targetLabel, Func<AppSettings, bool> enabled)
    {
        FieldLabel(panel, targetLabel);
        var target = new TextBox { MaxLength = 25, MinHeight = 28, Margin = new Thickness(0, 3, 0, 6) };
        System.Windows.Automation.AutomationProperties.SetName(target, Ui.Text(targetLabel));
        panel.Children.Add(target);
        var token = new PasswordBox { MaxLength = 2048, MinHeight = 28, Margin = new Thickness(0, 3, 0, 6) };
        System.Windows.Automation.AutomationProperties.SetName(token, Ui.Text("OAuth-Token"));
        panel.Children.Add(token);
        var set = ActionButton(panel, "Autorisierung übernehmen", () =>
        {
            if (token.Password is { Length: > 0 } value) ChatCredential?.Invoke(source, target.Text.Trim(), value);
            token.Clear();
        });
        var remove = ActionButton(panel, "Autorisierung vergessen", () => { token.Clear(); target.Clear(); ChatCredential?.Invoke(source, "", ""); });
        _readers.Add(settings => set.IsEnabled = target.IsEnabled = token.IsEnabled = enabled(settings));
    }
}
