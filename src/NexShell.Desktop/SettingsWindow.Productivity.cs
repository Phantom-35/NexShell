using System.Windows;
using System.Windows.Controls;
using NexShell.Core;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    internal event Action<ProductivityModule>? ClearProductivity;

    private void BuildProductivity()
    {
        var root = Host(ProductivityHost);
        var tools = Card(root, null, "Alles liegt in der Dynamic Island und bleibt auf diesem PC. Erinnerungen erscheinen, während NexShell läuft.");
        ModuleCheck(tools, "Aufgaben aktivieren", p => p.Tasks, (p, value) => p with { Tasks = value });
        ModuleCheck(tools, "Erinnerungen in der Island anzeigen", p => p.Reminders, (p, value) => p with { Reminders = value });
        ModuleCheck(tools, "Notizen aktivieren", p => p.Notes, (p, value) => p with { Notes = value });
        ModuleCheck(tools, "Dateiablage aktivieren", p => p.Shelf, (p, value) => p with { Shelf = value });
        ModuleCheck(tools, "Dateireferenzen über Neustarts behalten", p => p.KeepShelf, (p, value) => p with { KeepShelf = value });
        var data = Disclosure(tools, "Daten löschen");
        ModuleClear(data, ProductivityModule.Shelf, "Dateiablage leeren", "Alle Dateireferenzen entfernen?");
        ModuleClear(data, ProductivityModule.Notes, "Alle Notizen löschen", "Alle lokalen Notizen löschen?");
        ModuleClear(data, ProductivityModule.Tasks, "Alle Aufgaben löschen", "Alle lokalen Aufgaben löschen?");
    }

    private void BuildClipboard()
    {
        var clipboard = Card(Host(ClipboardHost), null,
            "Der Verlauf kann kopierte Inhalte speichern. Ausschlusskennzeichen von Windows werden beachtet. Sensible Inhalte ohne Kennzeichen können erfasst werden.");
        ModuleCheck(clipboard, "Zwischenablageverlauf aktivieren", p => p.Clipboard, (p, value) => p with { Clipboard = value });
        ModuleCheck(clipboard, "Zwischenablageverlauf pausieren", p => p.ClipboardPaused, (p, value) => p with { ClipboardPaused = value });
        ModuleCheck(clipboard, "Verlauf verschlüsselt über Neustarts behalten", p => p.KeepClipboard, (p, value) => p with { KeepClipboard = value });
        Note(clipboard, "Beim Ausschalten der Persistenz bleibt die vorhandene Datei bis zur ausdrücklichen Löschung erhalten.");
        var historyOptions = Disclosure(clipboard, "Bilder und Aufbewahrung");
        ModuleCheck(historyOptions, "Kompatible Bilder erfassen", p => p.ClipboardImages, (p, value) => p with { ClipboardImages = value });
        ModuleNumber(historyOptions, "Aufbewahrung in Stunden", 1, 168, 1, " h", p => p.ClipboardHours, (p, value) => p with { ClipboardHours = value });
        ModuleClear(clipboard, ProductivityModule.Clipboard, "Verlauf löschen", "Den gesamten Zwischenablageverlauf löschen?");
    }

    private void ModuleClear(Panel panel, ProductivityModule module, string delete, string confirm)
    {
        ActionButton(panel, delete, () =>
        {
            if (MessageBox.Show(this, Ui.Text(confirm), "NexShell", MessageBoxButton.YesNo, MessageBoxImage.Question,
                    MessageBoxResult.No) == MessageBoxResult.Yes)
                ClearProductivity?.Invoke(module);
        }, "SettingsDestructive");
    }

    private void ModuleCheck(Panel panel, string label, Func<ProductivitySettings, bool> read, Func<ProductivitySettings, bool, ProductivitySettings> write) =>
        Check(panel, label, settings => read(settings.Productivity), (settings, value) => settings with { Productivity = write(settings.Productivity, value) });

    private void ModuleNumber(Panel panel, string label, int min, int max, int step, string unit,
        Func<ProductivitySettings, int> read, Func<ProductivitySettings, int, ProductivitySettings> write) =>
        Number(panel, label, min, max, step, unit, settings => read(settings.Productivity), (settings, value) => settings with { Productivity = write(settings.Productivity, value) });
}
