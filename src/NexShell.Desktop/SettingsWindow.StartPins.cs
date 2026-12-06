using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using NexShell.Core;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    private void BuildStartPins()
    {
        var card = Card(Host(StartPinsHost), "Start-Pins", "NexShell Start und das Smart Dock speichern ihre Pins separat.");
        var list = new ListBox { DisplayMemberPath = nameof(Pin.Name), MaxHeight = 175, Margin = new Thickness(0, 4, 0, 6) };
        list.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "RailItem");
        list.SetResourceReference(BackgroundProperty, "SettingsCanvas");
        list.SetResourceReference(BorderBrushProperty, "SettingsLine");
        AutomationProperties.SetName(list, Ui.Text("An Start angeheftete Apps"));
        card.Children.Add(list);
        var app = ChoiceBox("App für Start auswählen");
        SettingRow(card, "App für Start auswählen", app);
        var actions = new WrapPanel();
        card.Children.Add(actions);
        var add = ActionButton(actions, "An Start anheften", () =>
        {
            if (app.SelectedItem is Choice<string> item && CanAdd(item.Value))
                Submit(_value with { StartPins = [.. _value.StartPins, item.Value] });
        });
        var up = ActionButton(actions, "Nach oben", () => Move(-1));
        var down = ActionButton(actions, "Nach unten", () => Move(1));
        var remove = ActionButton(actions, "Von Start lösen", () =>
        {
            if (list.SelectedItem is Pin selection)
                Submit(_value with { StartPins = _value.StartPins.Where(key => !StringComparer.OrdinalIgnoreCase.Equals(key, selection.Path)).ToArray() });
        });
        foreach (var button in actions.Children.OfType<Button>()) button.Margin = new Thickness(0, 6, 8, 1);
        app.SelectionChanged += (_, _) => UpdateButtons();
        list.SelectionChanged += (_, _) => UpdateButtons();

        InstalledApp[]? catalog = null;
        string[] previous = [];
        _readers.Add(settings =>
        {
            if (!ReferenceEquals(catalog, _catalog) || !previous.SequenceEqual(settings.StartPins, StringComparer.OrdinalIgnoreCase))
            {
                var selection = (list.SelectedItem as Pin)?.Path;
                var adding = (app.SelectedItem as Choice<string>)?.Value;
                catalog = _catalog;
                previous = settings.StartPins;
                var entries = catalog ?? [];
                var names = entries.ToDictionary(item => item.Key, item => item.Name, StringComparer.OrdinalIgnoreCase);
                var pins = previous.Select(key => new Pin(key, names.GetValueOrDefault(key) ?? DockModel.Label(key))).ToArray();
                list.ItemsSource = pins;
                list.SelectedItem = pins.FirstOrDefault(item => item.Path == selection);
                var available = entries.Where(item => !previous.Contains(item.Key, StringComparer.OrdinalIgnoreCase))
                    .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(item => new Choice<string>(item.Key, item.Name)).ToArray();
                app.ItemsSource = available;
                app.SelectedItem = available.FirstOrDefault(item => item.Value == adding);
            }
            UpdateButtons();
        });

        bool CanAdd(string key) => _value.StartPins.Length < AppSettings.MaxPins &&
            !_value.StartPins.Contains(key, StringComparer.OrdinalIgnoreCase);

        void UpdateButtons()
        {
            add.IsEnabled = app.SelectedItem is Choice<string> item && CanAdd(item.Value);
            int index = list.SelectedIndex;
            up.IsEnabled = index > 0;
            down.IsEnabled = index >= 0 && index < list.Items.Count - 1;
            remove.IsEnabled = index >= 0;
        }

        void Move(int offset)
        {
            var pins = _value.StartPins.ToArray();
            int index = list.SelectedIndex;
            int target = index + offset;
            if (index < 0 || target < 0 || target >= pins.Length) return;
            (pins[index], pins[target]) = (pins[target], pins[index]);
            Submit(_value with { StartPins = pins });
        }
    }
}
