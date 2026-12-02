using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

public partial class AppLibrary : UserControl
{
    private sealed record Row(string Key, string Name, string? Executable, string? Pin, bool CanLaunch, int Windows)
    {
        public string Detail => string.Join(" · ", new[] { Pin is not null ? Ui.Text("Angepinnt") : null, Windows > 0 ? Ui.Format("{0} Fenster", Windows) : null }
            .OfType<string>());
        public override string ToString() => Name;
    }

    private Row[] _installed = [];
    private Row[] _running = [];
    private Row[] _pinned = [];
    private int _languageRevision;
    private Dictionary<string, TrackedWindow[]> _windows = new(StringComparer.OrdinalIgnoreCase);
    private DockIcons? _icons;
    private bool _ready;
    private string? _loadStatus;

    internal event Action? RefreshRequested;
    internal event Action<string>? LaunchProgram;
    internal event Action<string>? TogglePin;
    internal event Action<TrackedWindow, bool>? WindowAction;

    public AppLibrary() => InitializeComponent();

    internal void Update(InstalledApp[] catalog, DockEntry[] entries, DockIcons icons, string status)
    {
        _icons = icons;
        var index = entries.ToDictionary(entry => entry.Key, StringComparer.OrdinalIgnoreCase);
        _windows = entries.Where(entry => entry.Windows.Length > 0)
            .ToDictionary(entry => entry.Key, entry => entry.Windows, StringComparer.OrdinalIgnoreCase);
        var catalogKeys = catalog.Select(app => app.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var installed = catalog.Select(app => index.TryGetValue(app.Key, out var item)
                ? FromEntry(item) : new Row(app.Key, app.Name, app.Executable, null, true, 0))
            .Concat(entries.Where(entry => entry.Pin is not null && !catalogKeys.Contains(entry.Key)).Select(FromEntry)).ToArray();
        var running = entries.Where(entry => entry.Windows.Length > 0).Select(FromEntry).ToArray();
        var pinned = entries.Where(entry => entry.Pin is not null).Select(FromEntry).ToArray();
        bool languageChanged = _languageRevision != Ui.Revision;
        if (_loadStatus != status || languageChanged)
        {
            _loadStatus = status;
            Message(status);
        }
        if (_ready && !languageChanged && installed.SequenceEqual(_installed)
            && running.SequenceEqual(_running) && pinned.SequenceEqual(_pinned))
            return;
        _languageRevision = Ui.Revision;
        _ready = true;
        _installed = installed;
        _running = running;
        _pinned = pinned;
        Filter();
    }

    internal void Message(string status) => Feedback.Text = Ui.Text(status);

    internal void FocusSearch(bool overflow)
    {
        PinnedOnly.IsChecked = overflow;
        if (overflow)
        {
            RunningOnly.IsChecked = false;
            Query.Clear();
        }
        ClearGroup();
        Query.Focus();
        Query.SelectAll();
    }

    private static Row FromEntry(DockEntry entry) => new(entry.Key, entry.Name, entry.Executable,
        entry.Pin, entry.CanLaunch, entry.Windows.Length);

    private void FilterChanged(object sender, RoutedEventArgs e)
    {
        if (Results is not null && Group is not null)
        {
            ClearGroup();
            Filter();
        }
    }

    private void Filter()
    {
        var current = Results.SelectedItem as Row;
        var source = PinnedOnly.IsChecked == true
            ? RunningOnly.IsChecked == true ? _pinned.Where(row => row.Windows > 0) : _pinned
            : RunningOnly.IsChecked == true ? _running : _installed;
        var terms = Query.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var comparison = CultureInfo.CurrentCulture.CompareInfo;
        var matching = source.Where(row => terms.All(term => comparison.IndexOf(row.Name,
                term, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0));
        var matches = (PinnedOnly.IsChecked == true ? matching : matching.OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase)).ToArray();

        Results.ItemsSource = matches;
        Results.SelectedItem = matches.FirstOrDefault(row => row.Key == current?.Key) ?? matches.FirstOrDefault();
        ResultCount.Text = Ui.Format(matches.Length == 1 ? "{0} App" : "{0} Apps", matches.Length);
    }

    private void SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (OpenButton is null)
            return;
        var row = Results.SelectedItem as Row;
        OpenButton.Content = Ui.Text(row is { Windows: > 0 } && (RunningOnly.IsChecked == true || !row.CanLaunch) ? "Fenster öffnen" : "App starten");
        OpenButton.IsEnabled = row is { CanLaunch: true } || row?.Windows > 0;
        PinButton.Content = Ui.Text(row?.Pin is null ? "Anpinnen" : "Vom Dock lösen");
        PinButton.IsEnabled = row is not null && row.Key != LocalProgram.Explorer && (row.CanLaunch || row.Pin is not null);
    }

    private void RefreshClicked(object sender, RoutedEventArgs e) => RefreshRequested?.Invoke();

    private void PinClicked(object sender, RoutedEventArgs e)
    {
        if (Results.SelectedItem is Row row)
            TogglePin?.Invoke(row.Pin ?? row.Key);
    }

    private void OpenClicked(object sender, RoutedEventArgs e) => OpenSelection();
    private void DoubleClickRow(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(Results, source) is ListBoxItem)
            OpenSelection();
    }

    private void SearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && Results.SelectedItem is { } selection)
        {
            (Results.ItemContainerGenerator.ContainerFromItem(selection) as ListBoxItem)?.Focus();
            e.Handled = true;
        }
        else
            ResultsKey(sender, e);
    }

    private void ResultsKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        OpenSelection();
        e.Handled = true;
    }

    private void OpenSelection()
    {
        if (Group.Visibility == Visibility.Visible) { OpenWindow(); return; }
        if (Results.SelectedItem is not Row row) return;
        if ((RunningOnly.IsChecked == true || !row.CanLaunch) && _windows.TryGetValue(row.Key, out var windows))
        {
            if (windows.Length == 1)
            {
                WindowAction?.Invoke(windows[0], false);
                return;
            }
            Group.ItemsSource = windows.OrderByDescending(window => window.Active).ThenBy(window => window.Minimized);
            Group.Visibility = Visibility.Visible;
            Results.Visibility = Visibility.Collapsed;
            Group.SelectedIndex = 0;
            Group.Focus();
        }
        else if (row.CanLaunch)
            LaunchProgram?.Invoke(row.Key);
    }

    private void ClearGroup()
    {
        Group.Visibility = Visibility.Collapsed;
        Group.ItemsSource = null;
        Results.Visibility = Visibility.Visible;
    }

    private void GroupKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; OpenWindow(); }
        else if (e.Key == Key.Escape) { e.Handled = true; ClearGroup(); Query.Focus(); }
    }

    private void GroupDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(Group, source) is ListBoxItem)
            OpenWindow();
    }

    private void OpenWindow()
    {
        if (Group.SelectedItem is TrackedWindow window) WindowAction?.Invoke(window, false);
    }

    private void IconReady(object sender, RoutedEventArgs e) => _ = FillIcon((Image)sender);
    private void IconDataChanged(object sender, DependencyPropertyChangedEventArgs e) => _ = FillIcon((Image)sender);

    private async Task FillIcon(Image image)
    {
        if (!image.IsLoaded || _icons is null)
            return;
        image.Source = null;
        if (image.DataContext is Row row && (row.CanLaunch || row.Executable is not null)
            && await _icons.Get(row.CanLaunch ? row.Key : row.Executable!, row.Executable) is { } icon
            && ReferenceEquals(image.DataContext, row))
            image.Source = icon;
    }
}
