using System.Windows;
using System.Windows.Controls;
using NexShell.Core;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    internal event Action<ProductivityModule>? OpenProductivity;
    internal event Action<ProductivityModule>? ClearProductivity;

    private void BuildProductivity()
    {
        var root = Host(ProductivityHost);
        var modes = Host(ModesHost);
        BuildModes(modes);
        BuildGaming(modes);
        DetailCards(modes, leaveFirst: true);
        var shelf = Card(root, "Dateiablage", "Dateien und Ordner auf die erweiterbare Notch ziehen. Die Ablage speichert Verweise auf lokale Originale.");
        ModuleCheck(shelf, "Dateiablage aktivieren", p => p.Shelf, (p, value) => p with { Shelf = value });
        ModuleCheck(shelf, "Dateidrops auf der Notch erlauben", p => p.ShelfDrop, (p, value) => p with { ShelfDrop = value });
        ModuleCheck(shelf, "Dateireferenzen über Neustarts behalten", p => p.KeepShelf, (p, value) => p with { KeepShelf = value });
        var shelfOptions = Disclosure(shelf, "Ablageoptionen");
        ModuleCheck(shelfOptions, "Bildvorschauen in der Dateiablage", p => p.ShelfPreviews, (p, value) => p with { ShelfPreviews = value });
        ModuleNumber(shelfOptions, "Maximale Anzahl Dateien", 4, ShelfModel.Maximum, 1, "", p => p.ShelfLimit, (p, value) => p with { ShelfLimit = value });
        ModuleActions(shelf, ProductivityModule.Shelf, "Dateiablage öffnen", "Dateiablage leeren", "Alle Dateireferenzen entfernen?");

        var clipboard = Card(root, "Zwischenablage",
            "Der Verlauf kann kopierte Inhalte speichern. Ausschlusskennzeichen von Windows werden beachtet. Sensible Inhalte ohne Kennzeichen können erfasst werden.");
        ModuleCheck(clipboard, "Zwischenablageverlauf aktivieren", p => p.Clipboard, (p, value) => p with { Clipboard = value });
        ModuleCheck(clipboard, "Zwischenablageverlauf pausieren", p => p.ClipboardPaused, (p, value) => p with { ClipboardPaused = value });
        ModuleCheck(clipboard, "Kopierhinweis ohne Inhalt anzeigen", p => p.ClipboardActivity, (p, value) => p with { ClipboardActivity = value });
        ModuleCheck(clipboard, "Verlauf verschlüsselt über Neustarts behalten", p => p.KeepClipboard, (p, value) => p with { KeepClipboard = value });
        var retention = new TextBlock { Text = Ui.Text("Beim Ausschalten der Persistenz bleibt die vorhandene Datei bis zur ausdrücklichen Löschung erhalten.") };
        retention.SetResourceReference(StyleProperty, "SecondaryText");
        clipboard.Children.Add(retention);
        var historyOptions = Disclosure(clipboard, "Formate und Speichergrenzen");
        ModuleCheck(historyOptions, "Text erfassen", p => p.ClipboardText, (p, value) => p with { ClipboardText = value });
        ModuleCheck(historyOptions, "Kompatible Bilder erfassen", p => p.ClipboardImages, (p, value) => p with { ClipboardImages = value });
        ModuleNumber(historyOptions, "Maximale Einträge im Verlauf", 5, ClipboardHistory.Maximum, 1, "",
            p => p.ClipboardLimit, (p, value) => p with { ClipboardLimit = value });
        ModuleNumber(historyOptions, "Aufbewahrung in Stunden", 1, 168, 1, " h", p => p.ClipboardHours, (p, value) => p with { ClipboardHours = value });
        ModuleNumber(historyOptions, "Maximale Größe pro Zwischenablagebild", 1, 4, 1, " MiB",
            p => p.ClipboardImageMiB, (p, value) => p with { ClipboardImageMiB = value });
        ModuleActions(clipboard, ProductivityModule.Clipboard, "Zwischenablageverlauf öffnen", "Verlauf löschen", "Den gesamten Zwischenablageverlauf löschen?");

        var notes = Card(root, "Notizen", "Lokaler Texteditor mit automatischer Speicherung. Einzelne Notizen können im Editor als Textdatei exportiert werden.");
        ModuleCheck(notes, "Notizen aktivieren", p => p.Notes, (p, value) => p with { Notes = value });
        ModuleActions(notes, ProductivityModule.Notes, "Notizen öffnen", "Alle Notizen löschen", "Alle lokalen Notizen löschen?");

        var tasks = Card(root, "Aufgaben", "Erinnerungen erscheinen in der Notch, während NexShell läuft. Offene Fälligkeiten sind in der Aufgabenliste sichtbar.");
        ModuleCheck(tasks, "Aufgaben aktivieren", p => p.Tasks, (p, value) => p with { Tasks = value });
        ModuleCheck(tasks, "Notch-Erinnerungen anzeigen", p => p.Reminders, (p, value) => p with { Reminders = value });
        var reminderOptions = Disclosure(tasks, "Erinnerungsoptionen");
        ModuleNumber(reminderOptions, "Anzeigedauer einer Erinnerung", 4, 20, 1, " s", p => p.ReminderSeconds, (p, value) => p with { ReminderSeconds = value });
        ModuleNumber(reminderOptions, "Standardvorlauf für neue Erinnerungen in Minuten (0 = aus)", 0, 1440, 1, " min",
            p => p.DefaultReminderMinutes, (p, value) => p with { DefaultReminderMinutes = value });
        ModuleActions(tasks, ProductivityModule.Tasks, "Aufgaben öffnen", "Alle Aufgaben löschen", "Alle lokalen Aufgaben löschen?");
        BuildWidgets(root);
        BuildPhone(root);
        BuildPrivacy(root);
        DetailCards(root, leaveFirst: false);
        var sections = root.Children.OfType<Expander>().ToArray();
        foreach (var (index, label) in new[] { (0, "Produktivität"), (4, "Aktivitäten"), (5, "Verbindung und Datenschutz") })
        {
            var title = new TextBlock { Text = Ui.Text(label), Margin = new Thickness(0, 20, 0, 1) };
            title.SetResourceReference(StyleProperty, "SectionTitle");
            root.Children.Insert(root.Children.IndexOf(sections[index]), title);
        }
    }

    private void ModuleActions(Panel panel, ProductivityModule module, string open, string delete, string confirm)
    {
        var button = ActionButton(panel, open, () => OpenProductivity?.Invoke(module));
        _readers.Add(settings => button.IsEnabled = settings.ShowNotch && settings.Productivity.Enabled(module));
        ActionButton(panel, delete, () =>
        {
            if (MessageBox.Show(this, Ui.Text(confirm), "NexShell", MessageBoxButton.YesNo, MessageBoxImage.Question,
                    MessageBoxResult.No) == MessageBoxResult.Yes)
                ClearProductivity?.Invoke(module);
        });
    }

    private void ModuleCheck(Panel panel, string label, Func<ProductivitySettings, bool> read, Func<ProductivitySettings, bool, ProductivitySettings> write) =>
        Check(panel, label, settings => read(settings.Productivity), (settings, value) => settings with { Productivity = write(settings.Productivity, value) });

    private void ModuleNumber(Panel panel, string label, int min, int max, int step, string unit,
        Func<ProductivitySettings, int> read, Func<ProductivitySettings, int, ProductivitySettings> write) =>
        Number(panel, label, min, max, step, unit, settings => read(settings.Productivity), (settings, value) => settings with { Productivity = write(settings.Productivity, value) });
}
