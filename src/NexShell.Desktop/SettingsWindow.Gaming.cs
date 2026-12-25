using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using NexShell.Core;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    internal event Action? OpenGaming;
    private void BuildGaming(Panel root)
    {
        var card = Card(root, null, "Passive Windows-Messwerte in der Dynamic Island. Was der Modus „Zocken“ startet, stellst du bei den Modi ein.");
        Switch("Performance-Monitoring aktivieren", p => p.Monitor, (p, value) => p with { Monitor = value });
        Switch("Messwerte beim Zocken anzeigen", p => p.Gaming, (p, value) => p with { Gaming = value });
        Pick(card, "Automatische Spielerkennung", Choices((GamingAuto.Off, "Aus"), (GamingAuto.Preferred, "Bevorzugte Anwendungen"), (GamingAuto.Fullscreen, "Vollbildanwendungen")),
            s => s.Gaming.Auto, (s, v) => s with { Gaming = s.Gaming with { Auto = v } });
        Pick(card, "Gaming bei Vollbild", Choices((GamingPlacement.FollowSettings, "Island-Vollbildregel verwenden"), (GamingPlacement.VisibleOnTarget, "Gaming-Island einblenden"),
            (GamingPlacement.PreferSecondDisplay, "Zweiten Monitor bevorzugen")), s => s.Gaming.Placement, (s, v) => s with { Gaming = s.Gaming with { Placement = v } });
        Switch("Performance-Warnungen", p => p.Warnings, (p, value) => p with { Warnings = value });
        var compact = Disclosure(card, "Kompakte Messwerte (bis zu drei)");
        foreach (var (metric, label) in new (GamingMetric, string)[] { (GamingMetric.Fps,"FPS"), (GamingMetric.Gpu,"GPU"), (GamingMetric.Vram,"VRAM"),
            (GamingMetric.Cpu,"CPU"), (GamingMetric.Ram,"RAM"), (GamingMetric.Temperature,"Temperatur") })
        {
            Check(compact, label, s => s.Gaming.Compact.HasFlag(metric), (s, enabled) =>
            {
                var value = s.Gaming.Compact;
                var next = enabled && Enum.GetValues<GamingMetric>().Count(bit => value.HasFlag(bit)) < 3 ? value | metric
                    : !enabled && value != metric ? value & ~metric : value;
                return s with { Gaming = s.Gaming with { Compact = next } };
            });
        }
        var profiles = Disclosure(card, "Bevorzugte Anwendungen");
        var selected = new SettingsRows();
        profiles.Children.Add(selected);
        string? prior = null;
        _readers.Add(s =>
        {
            var values = s.Gaming.Preferred;
            var signature = string.Join('|', values);
            if (signature == prior) return;
            prior = signature;
            selected.Children.Clear();
            if (values.Length == 0) Note(selected, "In der Island die aktive Anwendung merken.");
            foreach (var name in values)
            {
                var row = SettingRow(selected, name, Pill("Entfernen", () => Submit(_value with { Gaming = _value.Gaming with
                    { Preferred = _value.Gaming.Preferred.Where(item => item != name).ToArray() } }), "SettingsDestructive"));
                System.Windows.Automation.AutomationProperties.SetName((Button)row.Content, Ui.Format("{0} entfernen", name));
            }
        });

        var advanced = Disclosure(card, "Performance-Quellen und Verlauf");
        Number(advanced, "Messintervall (ms)", 750, 3000, 250, " ms", s => s.Gaming.IntervalMilliseconds,
            (s, v) => s with { Gaming = s.Gaming with { IntervalMilliseconds = v } });
        Number(advanced, "Verlaufspunkte", 30, 180, 15, "", s => s.Gaming.HistoryPoints,
            (s, v) => s with { Gaming = s.Gaming with { HistoryPoints = v } });
        Pick(advanced, "FPS-Datenquelle", Choices((FpsProvider.Automatic, "Automatisch"), (FpsProvider.PresentMon, "PresentMon"), (FpsProvider.Rtss, "RTSS")),
            s => s.Gaming.FpsSource, (s, v) => s with { Gaming = s.Gaming with { FpsSource = v } });
        var choose = Pill("PresentMon auswählen", () =>
        {
            var picker = new OpenFileDialog { Filter = "PresentMon 2.6.0 (EXE)|*.exe", CheckFileExists = true };
            if (picker.ShowDialog(this) == true)
                Submit(_value with { Gaming = _value.Gaming with { CaptureTool = picker.FileName } });
        });
        var tool = SettingRow(advanced, "PresentMon", choose);
        _readers.Add(s => tool.Hint = s.Gaming.CaptureTool is { } path ? Path.GetFileName(path) : Ui.Text("Nicht ausgewählt"));
        var release = ActionButton(advanced, "PresentMon deaktivieren", () => Submit(_value with { Gaming = _value.Gaming with { CaptureTool = null } }), "SettingsDestructive");
        _readers.Add(s => release.IsEnabled = s.Gaming.CaptureTool is not null);
        var open = ActionButton(card, "Performance öffnen", () => OpenGaming?.Invoke());
        _readers.Add(s => open.IsEnabled = s.ShowNotch && (s.Gaming.Gaming || s.Gaming.Monitor));
        void Switch(string title, Func<GamingOptions, bool> read, Func<GamingOptions, bool, GamingOptions> change) =>
            Check(card, title, s => read(s.Gaming), (s, v) => s with { Gaming = change(s.Gaming, v) });
    }
}
