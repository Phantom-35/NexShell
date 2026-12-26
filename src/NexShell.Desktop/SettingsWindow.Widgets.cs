using System.Windows;
using System.Windows.Controls;
using NexShell.Core;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    internal event Action<WidgetView>? OpenWidget;

    private void BuildWidgets(Panel root, Panel focusRoot)
    {
        var card = Card(root, null, "Wetter, Kalender, Weltuhr und Fokus-Timer erscheinen direkt in der Dynamic Island.");
        Switch(card, "Widgets aktivieren", value => value.Enabled, (options, value) => options with { Enabled = value });
        var weather = Card(root, "Wetter");
        Switch(weather, "Wetter aktivieren", value => value.Weather, (options, value) => options with { Weather = value });
        Note(weather, "Open-Meteo erhält bei der Städtesuche den Suchtext und bei Vorhersagen die ausgewählten Koordinaten. Der kostenlose Dienst ist für nichtkommerzielle Nutzung vorgesehen. Der Anbieter kann IP-Adressen und Koordinaten protokollieren.");
        Source(weather, "Wetterstandort", value => value.Location?.Name, WidgetView.Weather, "Wetter öffnen");

        var sources = Card(root, "Kalender und Weltuhr");
        Switch(sources, "Kalender aktivieren", value => value.Calendar, (options, value) => options with { Calendar = value });
        Source(sources, "Kalenderquelle", value => value.CalendarOnline ? Ui.Text("Verbunden") : value.CalendarPath is { } path ? System.IO.Path.GetFileName(path) : null, WidgetView.Calendar, "Kalender öffnen");
        Switch(sources, "Weltuhr aktivieren", value => value.WorldClock, (options, value) => options with { WorldClock = value });
        Source(sources, "Ausgewählte Weltuhren", value => value.Zones.Length > 0 ? Ui.Format("{0} ausgewählt", value.Zones.Length) : null, WidgetView.WorldClock, "Weltuhr öffnen");
        var focus = Card(focusRoot, null);
        Switch(focus, "Fokus-Timer aktivieren", value => value.Focus, (options, value) => options with { Focus = value });
        Switch(focus, "Weniger NexShell-Hinweise im Fokus", value => value.QuietFocus, (options, value) => options with { QuietFocus = value });
        Duration(focus, "Standarddauer Fokus", 180, value => value.FocusMinutes, (options, value) => options with { FocusMinutes = value });
        var advanced = Disclosure(focus, "Pausen");
        Duration(advanced, "Kurze Pause", 60, value => value.ShortMinutes, (options, value) => options with { ShortMinutes = value });
        Duration(advanced, "Lange Pause", 120, value => value.LongMinutes, (options, value) => options with { LongMinutes = value });

        void Source(Panel section, string label, Func<WidgetOptions, string?> current, WidgetView view, string action)
        {
            var button = Pill(action, () => OpenWidget?.Invoke(view));
            var row = SettingRow(section, label, button);
            _readers.Add(settings =>
            {
                row.Hint = current(settings.Widgets) ?? Ui.Text("Nicht ausgewählt");
                button.IsEnabled = settings.ShowNotch && settings.Widgets.Shows(view);
            });
        }

        void Switch(Panel panel, string title, Func<WidgetOptions, bool> read, Func<WidgetOptions, bool, WidgetOptions> change) =>
            Check(panel, title, settings => read(settings.Widgets), (settings, value) => settings with { Widgets = change(settings.Widgets, value) });

        void Duration(Panel panel, string title, int max, Func<WidgetOptions, int> read, Func<WidgetOptions, int, WidgetOptions> change) =>
            Number(panel, title, 1, max, 1, " min", settings => read(settings.Widgets), (settings, value) => settings with { Widgets = change(settings.Widgets, value) });
    }
}
