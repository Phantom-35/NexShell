using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    internal event Action? OpenPhone;
    internal event Action? ClearPhone;

    private void BuildPhone(Panel root)
    {
        var card = Card(root, "Phone Connect", "Telefon im privaten Netz mit der Island verbinden. Jede Berechtigung wird für die Sitzung am PC freigegeben.");
        void Toggle(string name, Func<PhoneOptions, bool> read, Func<PhoneOptions, bool, PhoneOptions> update) =>
            Check(card, name, s => read(s.Phone), (s, v) => s with { Phone = update(s.Phone, v) });
        Toggle("Phone Connect aktivieren", s => s.Enabled, (s, v) => s with { Enabled = v });
        var hint = FieldLabel(card, "Für jede Verbindung werden ein privates Netzwerk und vertrauenswürdiges HTTPS benötigt.");
        hint.TextWrapping = TextWrapping.Wrap;
        Toggle("Dateiübertragungen erlauben", s => s.Files, (s, v) => s with { Files = v });
        Toggle("Medienfernbedienung erlauben", s => s.Media, (s, v) => s with { Media = v });
        Toggle("Trackpad erlauben", s => s.Trackpad, (s, v) => s with { Trackpad = v });
        Toggle("Präsentationssteuerung erlauben", s => s.Slides, (s, v) => s with { Slides = v });

        var folder = FieldLabel(card, "Empfangsordner");
        folder.TextWrapping = TextWrapping.Wrap;
        _readers.Add(s => folder.Text = Ui.Format("Empfangsordner · {0}", s.Phone.Folder ?? Ui.Text("Dokumente")));
        ActionButton(card, "Empfangsordner wählen", () =>
        {
            var picker = new OpenFolderDialog { Title = Ui.Text("Empfangsordner wählen") };
            if (picker.ShowDialog(this) == true) Submit(_value with { Phone = _value.Phone with { Folder = picker.FolderName } });
        });
        var open = ActionButton(card, "Phone Connect öffnen", () => OpenPhone?.Invoke());
        _readers.Add(s => open.IsEnabled = s.ShowNotch && s.Phone.Enabled);
        var clear = ActionButton(card, "Phone-Verbindungsdaten löschen", () => { });
        var confirm = ActionButton(card, "Löschen bestätigen", () => { });
        var cancel = ActionButton(card, "Abbrechen", () => { });
        void SetConfirmation(bool shown)
        {
            clear.Visibility = shown ? Visibility.Collapsed : Visibility.Visible;
            confirm.Visibility = cancel.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        }
        SetConfirmation(false);
        clear.Click += (_, _) => SetConfirmation(true);
        cancel.Click += (_, _) => SetConfirmation(false);
        confirm.Click += (_, _) => { SetConfirmation(false); ClearPhone?.Invoke(); };

        var advanced = Disclosure(card, "HTTPS und Netzwerk");
        var description = FieldLabel(advanced, "Verwende ein bereits vertrautes Serverzertifikat aus dem persönlichen Windows-Zertifikatspeicher. Akzeptiere keine Browser-Zertifikatswarnung.");
        description.TextWrapping = TextWrapping.Wrap;
        var networkLabel = FieldLabel(advanced, "Private Netzwerkschnittstelle");
        var networks = new ComboBox { DisplayMemberPath = nameof(NetworkChoice.Label) };
        AutomationProperties.SetName(networks, networkLabel.Text);
        advanced.Children.Add(networks);
        var scan = ActionButton(advanced, "Private Netzwerke ermitteln", () => { });
        var networkResult = FieldLabel(advanced, "");
        scan.Click += async (_, _) =>
        {
            scan.IsEnabled = false;
            try
            {
                var values = (await Task.Run(PhoneNetworks.Eligible)).Select(n => new NetworkChoice(n.Address.ToString(), $"{n.Name} · {n.Address}")).ToArray();
                networks.ItemsSource = values;
                networks.SelectedItem = values.FirstOrDefault(n => n.Address == _value.Phone.Address) ?? values.FirstOrDefault();
                networkResult.Text = values.Length == 0 ? Ui.Text("Kein passendes privates Windows-Netzwerk.") : "";
            }
            catch (Exception ex) when (ex is System.Net.NetworkInformation.NetworkInformationException
                or System.Runtime.InteropServices.COMException or InvalidOperationException)
            { networkResult.Text = Ui.Text("Private Netzwerke konnten nicht ermittelt werden."); }
            finally { scan.IsEnabled = true; }
        };

        TextBox Entry(string key)
        {
            FieldLabel(advanced, key);
            var entry = Input(Ui.Text(key));
            advanced.Children.Add(entry);
            return entry;
        }

        var address = Entry("Lokale IPv4-Adresse");
        var host = Entry("HTTPS-Name oder IP-SAN");
        var fingerprint = Entry("Zertifikat-Fingerabdruck (SHA-1)");
        address.MaxLength = 15;
        host.MaxLength = 253;
        fingerprint.MaxLength = 48;
        PhoneOptions? shown = null;
        _readers.Add(s =>
        {
            if (shown == s.Phone) return;
            shown = s.Phone;
            if (!address.IsKeyboardFocusWithin) address.Text = shown.Address ?? "";
            if (!host.IsKeyboardFocusWithin) host.Text = shown.Host ?? "";
            if (!fingerprint.IsKeyboardFocusWithin) fingerprint.Text = shown.Certificate ?? "";
        });
        networks.SelectionChanged += (_, _) =>
        {
            if (networks.SelectedItem is NetworkChoice picked && !_refreshing) address.Text = picked.Address;
        };
        ActionButton(advanced, "HTTPS-Konfiguration speichern", () =>
        {
            var input = (_value.Phone with { Address = address.Text.Trim(), Host = host.Text.Trim(), Certificate = fingerprint.Text.Trim() }).Normalize();
            if (input.Address is null || input.Host is null || input.Certificate is null)
            { networkResult.Text = Ui.Text("IPv4-Adresse, Zertifikatsname und Fingerabdruck prüfen."); return; }
            Submit(_value with { Phone = input });
            networkResult.Text = Ui.Text("HTTPS-Konfiguration gespeichert");
        });
        Number(advanced, "HTTPS-Port", 1024, 65535, 1, "", s => s.Phone.Port, (s, v) => s with { Phone = s.Phone with { Port = v } });
        Number(advanced, "Maximale Größe je Datei", 8, 256, 1, " MiB", s => s.Phone.LimitMiB, (s, v) => s with { Phone = s.Phone with { LimitMiB = v } });
        Number(advanced, "Maximale Sitzungsdauer", 5, 60, 1, " min", s => s.Phone.SessionMinutes, (s, v) => s with { Phone = s.Phone with { SessionMinutes = v } });
    }

    private sealed record NetworkChoice(string Address, string Label);
}
