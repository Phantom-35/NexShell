using System.Windows;
using System.Windows.Controls;
using NexShell.Core;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    internal event Action<WidgetView>? OpenWidget;
    internal event Action? ClearWeather;

    private void BuildWidgets(Panel root, Panel focusRoot)
    {
        var card = Card(root, "Widgets", "Wetter, Kalender, Weltuhr und Fokus-Timer erscheinen direkt in der Dynamic Island.");
        Switch(card, "Widgets aktivieren", value => value.Enabled, (options, value) => options with { Enabled = value });
        var weather = Card(root, "Wetter");
        Switch(weather, "Wetter aktivieren", value => value.Weather, (options, value) => options with { Weather = value });
        var privacy = FieldLabel(weather, "Open-Meteo erhält bei der Städtesuche den Suchtext und bei Vorhersagen die ausgewählten Koordinaten. Der kostenlose Dienst ist für nichtkommerzielle Nutzung vorgesehen. Der Anbieter kann IP-Adressen und Koordinaten protokollieren.");
        privacy.TextWrapping = TextWrapping.Wrap;
        Source(weather, "Wetterstandort", value => value.Location?.Name, WidgetView.Weather, "Wetter öffnen");

        var sources = Card(root, "Kalender und Weltuhr");
        Switch(sources, "Kalender aktivieren", value => value.Calendar, (options, value) => options with { Calendar = value });
        Source(sources, "Kalenderquelle", value => value.CalendarPath is { } path ? System.IO.Path.GetFileName(path) : null, WidgetView.Calendar, "Kalender öffnen");
        Switch(sources, "Weltuhr aktivieren", value => value.WorldClock, (options, value) => options with { WorldClock = value });
        Source(sources, "Ausgewählte Weltuhren", value => value.Zones.Length > 0 ? Ui.Format("{0} ausgewählt", value.Zones.Length) : null, WidgetView.WorldClock, "Weltuhr öffnen");
        var focus = Card(focusRoot, "Fokus-Timer");
        Switch(focus, "Fokus-Timer aktivieren", value => value.Focus, (options, value) => options with { Focus = value });
        Switch(focus, "Weniger NexShell-Hinweise im Fokus", value => value.QuietFocus, (options, value) => options with { QuietFocus = value });
        Switch(focus, "Dock während Fokus ausblenden", value => value.HideDockDuringFocus, (options, value) => options with { HideDockDuringFocus = value });
        Duration(focus, "Standarddauer Fokus", 180, value => value.FocusMinutes, (options, value) => options with { FocusMinutes = value });
        var advanced = Disclosure(focus, "Pausen und Phasenwechsel");
        Duration(advanced, "Kurze Pause", 60, value => value.ShortMinutes, (options, value) => options with { ShortMinutes = value });
        Duration(advanced, "Lange Pause", 120, value => value.LongMinutes, (options, value) => options with { LongMinutes = value });
        Switch(advanced, "Timer-Phasen automatisch wechseln", value => value.AutoAdvance, (options, value) => options with { AutoAdvance = value });
        Pick(sources, "Format der Weltuhren",
            Choices((ClockFormat.System, "System"), (ClockFormat.Twelve, "12 Stunden"), (ClockFormat.TwentyFour, "24 Stunden")),
            value => value.Widgets.ClockFormat, (settings, value) => settings with { Widgets = settings.Widgets with { ClockFormat = value } });

        var order = Disclosure(card, "Reihenfolge der Widgets");
        var rows = new StackPanel();
        order.Children.Add(rows);
        WidgetView[]? shown = null;
        _readers.Add(settings =>
        {
            if (shown is not null && shown.SequenceEqual(settings.Widgets.Order)) return;
            shown = settings.Widgets.Order;
            rows.Children.Clear();
            for (int i = 0; i < shown.Length; i++)
            {
                int index = i;
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                rows.Children.Add(row);
                var title = FieldLabel(row, WidgetPanel.Title(shown[i]));
                title.Width = 136;
                var up = ActionButton(row, "Nach oben", () => Move(index, -1));
                var down = ActionButton(row, "Nach unten", () => Move(index, 1));
                up.IsEnabled = i > 0;
                down.IsEnabled = i + 1 < shown.Length;
            }
        });
        ActionButton(weather, "Wettercache löschen", () => ClearWeather?.Invoke());

        ActionButton(card, "Fokus-Timer einrichten", () => Reveal(SettingsArea.Activities, ModesFocus));

        void Source(Panel section, string label, Func<WidgetOptions, string?> current, WidgetView view, string action)
        {
            var field = FieldLabel(section, label);
            var button = ActionButton(section, action, () => OpenWidget?.Invoke(view));
            _readers.Add(settings =>
            {
                field.Text = $"{Ui.Text(label)} · {current(settings.Widgets) ?? Ui.Text("Nicht ausgewählt")}";
                button.IsEnabled = settings.ShowNotch && settings.Widgets.Shows(view);
            });
        }

        void Move(int index, int delta)
        {
            var items = _value.Widgets.Order.ToArray();
            if (index + delta < 0 || index + delta >= items.Length) return;
            (items[index], items[index + delta]) = (items[index + delta], items[index]);
            Submit(_value with { Widgets = _value.Widgets with { Order = items } });
        }

        void Switch(Panel panel, string title, Func<WidgetOptions, bool> read, Func<WidgetOptions, bool, WidgetOptions> change) =>
            Check(panel, title, settings => read(settings.Widgets), (settings, value) => settings with { Widgets = change(settings.Widgets, value) });

        void Duration(Panel panel, string title, int max, Func<WidgetOptions, int> read, Func<WidgetOptions, int, WidgetOptions> change) =>
            Number(panel, title, 1, max, 1, " min", settings => read(settings.Widgets), (settings, value) => settings with { Widgets = change(settings.Widgets, value) });
    }
}
