using System.Windows;
using System.Windows.Controls;
using NexShell.Core;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    internal event Action<WidgetView>? OpenWidget;
    internal event Action? ClearWeather;

    private void BuildWidgets(Panel root)
    {
        var card = Card(root, "Widgets", "Wetter, Kalender, Weltuhr und Fokus-Timer erscheinen direkt in der Dynamic Island.");
        Switch(card, "Widgets aktivieren", value => value.Enabled, (options, value) => options with { Enabled = value });
        Switch(card, "Wetter aktivieren", value => value.Weather, (options, value) => options with { Weather = value });
        var privacy = FieldLabel(card, "Open-Meteo erhält bei der Städtesuche den Suchtext und bei Vorhersagen die ausgewählten Koordinaten. Der kostenlose Dienst ist für nichtkommerzielle Nutzung vorgesehen. Der Anbieter kann IP-Adressen und Koordinaten protokollieren.");
        privacy.TextWrapping = TextWrapping.Wrap;
        Source("Wetterstandort", value => value.Location?.Name, WidgetView.Weather, "Wetter öffnen");

        Switch(card, "Kalender aktivieren", value => value.Calendar, (options, value) => options with { Calendar = value });
        Source("Kalenderquelle", value => value.CalendarPath is { } path ? System.IO.Path.GetFileName(path) : null, WidgetView.Calendar, "Kalender öffnen");
        Switch(card, "Weltuhr aktivieren", value => value.WorldClock, (options, value) => options with { WorldClock = value });
        Source("Ausgewählte Weltuhren", value => value.Zones.Length > 0 ? Ui.Format("{0} ausgewählt", value.Zones.Length) : null, WidgetView.WorldClock, "Weltuhr öffnen");
        Switch(card, "Fokus-Timer aktivieren", value => value.Focus, (options, value) => options with { Focus = value });
        Switch(card, "Weniger NexShell-Hinweise im Fokus", value => value.QuietFocus, (options, value) => options with { QuietFocus = value });
        Switch(card, "Dock während Fokus ausblenden", value => value.HideDockDuringFocus, (options, value) => options with { HideDockDuringFocus = value });
        Duration(card, "Standarddauer Fokus", 180, value => value.FocusMinutes, (options, value) => options with { FocusMinutes = value });
        var advanced = Disclosure(card, "Widget-Optionen");
        Duration(advanced, "Kurze Pause", 60, value => value.ShortMinutes, (options, value) => options with { ShortMinutes = value });
        Duration(advanced, "Lange Pause", 120, value => value.LongMinutes, (options, value) => options with { LongMinutes = value });
        Switch(advanced, "Timer-Phasen automatisch wechseln", value => value.AutoAdvance, (options, value) => options with { AutoAdvance = value });
        Pick(advanced, "Format der Weltuhren",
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
        ActionButton(advanced, "Wettercache löschen", () => ClearWeather?.Invoke());

        void Source(string label, Func<WidgetOptions, string?> current, WidgetView view, string action)
        {
            var field = FieldLabel(card, label);
            var button = ActionButton(card, action, () => OpenWidget?.Invoke(view));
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
