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
        var empty = new TextBlock { Text = Ui.Text("Noch keine Apps an Start angeheftet."), Margin = new Thickness(14, 13, 14, 13) };
        empty.SetResourceReference(ForegroundProperty, "Muted");
        card.Children.Add(empty);
        var list = new ListBox();
        list.SetResourceReference(StyleProperty, "SettingsList");
        AutomationProperties.SetName(list, Ui.Text("An Start angeheftete Apps"));
        card.Children.Add(list);
        var app = ChoiceBox("App für Start auswählen");
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 6, 14, 6) };
        card.Children.Add(tools);
        var up = Tool("Nach oben", "IconChevron", () => Move(-1), flip: true);
        var down = Tool("Nach unten", "IconChevron", () => Move(1));
        var remove = Tool("Von Start lösen", "IconDelete", () =>
        {
            if (list.SelectedItem is Pin selection)
                Submit(_value with { StartPins = _value.StartPins.Where(key => !StringComparer.OrdinalIgnoreCase.Equals(key, selection.Path)).ToArray() });
        });
        var pick = new StackPanel { Orientation = Orientation.Horizontal };
        pick.Children.Add(app);
        SettingRow(card, "App hinzufügen", pick);
        var add = Pill("An Start anheften", () =>
        {
            if (app.SelectedItem is Choice<string> item && CanAdd(item.Value))
                Submit(_value with { StartPins = [.. _value.StartPins, item.Value] });
        });
        add.Margin = new Thickness(8, 0, 0, 0);
        pick.Children.Add(add);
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

        Button Tool(string title, string glyph, Action run, bool flip = false)
        {
            var icon = InterfaceIcon.Create(glyph, 13);
            if (flip) icon.LayoutTransform = new System.Windows.Media.RotateTransform(180);
            var button = new Button { Content = icon, ToolTip = Ui.Text(title) };
            button.SetResourceReference(StyleProperty, "SettingsIconButton");
            AutomationProperties.SetName(button, Ui.Text(title));
            button.Click += (_, _) => run();
            tools.Children.Add(button);
            return button;
        }

        void UpdateButtons()
        {
            empty.Visibility = list.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            list.Visibility = tools.Visibility = list.Items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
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
