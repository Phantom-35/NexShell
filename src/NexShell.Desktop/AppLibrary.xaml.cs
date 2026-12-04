using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

public partial class AppLibrary : UserControl
{
    private sealed record Row(string Key, string Name, string? Executable, string? Pin, bool CanLaunch, int Windows,
        bool Header = false, string? Reason = null)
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
    private readonly FluidScroll _scroll;
    private readonly FluidScroll _groupScroll;
    private Row[] _suggestions = [];
    private Row? _context;
    private bool _canExclude;
    private Point? _pinDrag;
    private bool _busyAction;
    private bool _shortPanel;
    private readonly Func<SessionAction, bool> _available;
    private readonly Func<SessionAction, bool> _execute;
    private const string StartPin = "NexShell.Start.Pin";

    internal event Action? RefreshRequested;
    internal event Action<string>? LaunchProgram;
    internal event Action<string>? TogglePin;
    internal event Action<string, string, bool>? MovePin;
    internal event Action? AccountSettings;
    internal event Action? PreferencesRequested;
    internal event Action<string>? ExcludeRequested;
    internal event Action<TrackedWindow, bool>? WindowAction;

    public AppLibrary() : this(SessionActions.Available, SessionActions.Execute) { }

    internal AppLibrary(Func<SessionAction, bool> available, Func<SessionAction, bool> execute)
    {
        _available = available;
        _execute = execute;
        InitializeComponent();
        AccountLabel.Text = SessionActions.DisplayName;
        AccountButton.ToolTip = AccountLabel.Text;
        AutomationProperties.SetName(AccountButton, Ui.Text("Benutzerkonto"));
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || !SessionView.IsVisible) return;
            e.Handled = true;
            CloseSessionMenu();
            Query.Focus();
        };
        _scroll = new(Results);
        _groupScroll = new(Group);
        _scroll.Attach();
        _groupScroll.Attach();
    }

    internal void AnimateScrolling(bool animate) => _scroll.Animate = _groupScroll.Animate = animate;

    internal void SetSuggestions(LauncherSuggestion[] suggestions, bool personalized, bool canExclude)
    {
        _canExclude = canExclude;
        _suggestions = suggestions.Where(item => personalized && item.Reason != LauncherReason.Pinned)
            .Select(item => new Row(item.App.Key, item.App.Name, item.App.Executable, null, true, 0,
            Reason: Ui.Text(item.Reason switch
            {
                LauncherReason.Sequence => "Häufig nach der vorherigen App geöffnet",
                LauncherReason.Time => "Häufig zu dieser Zeit verwendet",
                LauncherReason.Habit => "Regelmäßig verwendet",
                _ => "Im Dock angeheftet"
            }))).ToArray();
        PaintSuggestions();
    }

    internal void RemoveSuggestion(string key)
    {
        _suggestions = _suggestions.Where(row => row.Key != key).ToArray();
        PaintSuggestions();
        ClearContext();
    }

    private void PaintSuggestions()
    {
        bool home = string.IsNullOrWhiteSpace(Query.Text) && RunningOnly.IsChecked != true &&
            PinnedOnly.IsChecked != true && SessionView.Visibility != Visibility.Visible;
        int pinCount = _shortPanel ? 4 : 8;
        var pins = _pinned.Take(pinCount).ToArray();
        if (PinnedApps.ItemsSource is not Row[] old || !old.SequenceEqual(pins)) PinnedApps.ItemsSource = pins;
        PinnedSection.Visibility = home && _pinned.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        AllPins.Content = Ui.Format("Alle {0} anzeigen", _pinned.Length);
        AllPins.Visibility = _pinned.Length > pinCount ? Visibility.Visible : Visibility.Collapsed;
        var recommendations = _suggestions.Take(_shortPanel ? 2 : 4).ToArray();
        if (Suggestions.ItemsSource is not Row[] shown || !shown.SequenceEqual(recommendations))
            Suggestions.ItemsSource = recommendations;
        SuggestionTitle.Text = Ui.Text("Empfohlen");
        SuggestionSection.Visibility = home && _suggestions.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void Update(InstalledApp[] catalog, DockEntry[] entries, DockIcons icons, string status)
    {
        _icons = icons;
        var index = entries.ToDictionary(entry => entry.Key, StringComparer.OrdinalIgnoreCase);
        _windows = entries.Where(entry => entry.Windows.Length > 0)
            .ToDictionary(entry => entry.Key, entry => entry.Windows, StringComparer.OrdinalIgnoreCase);
        var catalogKeys = catalog.Select(app => app.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var installed = catalog.Select(app => index.TryGetValue(app.Key, out var item)
                ? FromEntry(item) : new Row(app.Key, app.Name, app.Executable, null, true, 0))
            .Concat(entries.Where(entry => !catalogKeys.Contains(entry.Key) && (entry.Pin is not null || entry.Key == LocalProgram.Explorer))
                .Select(FromEntry)).ToArray();
        var running = entries.Where(entry => entry.Windows.Length > 0).Select(FromEntry).ToArray();
        var pinned = entries.Where(entry => entry.Pin is not null).Select(FromEntry).ToArray();
        bool languageChanged = _languageRevision != Ui.Revision;
        if (_loadStatus != status || languageChanged)
        {
            _loadStatus = status;
            Message(status);
        }
        bool changed = !_ready || languageChanged || !(PinnedOnly.IsChecked == true ? pinned.SequenceEqual(_pinned)
            : RunningOnly.IsChecked == true ? running.SequenceEqual(_running) : installed.SequenceEqual(_installed));
        _languageRevision = Ui.Revision;
        _ready = true;
        _installed = installed;
        _running = running;
        _pinned = pinned;
        if (changed) Filter();
        else PaintSuggestions();
    }

    internal void Message(string status) => Feedback.Text = Ui.Text(status);

    internal void FocusSearch(bool overflow)
    {
        CloseSessionMenu();
        ClearContext();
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

    private static Row FromEntry(DockEntry entry) => new(entry.Key, entry.Key == LocalProgram.Explorer ? Ui.Text("Datei-Explorer") : entry.Name, entry.Executable,
        entry.Pin, entry.CanLaunch, entry.Windows.Length);

    private void FilterChanged(object sender, RoutedEventArgs e)
    {
        if (_scroll is not null)
        {
            CloseSessionMenu();
            ClearGroup();
            ClearContext();
            Filter(resetScroll: true);
        }
    }

    private void Filter(bool resetScroll = false)
    {
        var current = Results.SelectedItem as Row;
        var source = PinnedOnly.IsChecked == true
            ? RunningOnly.IsChecked == true ? _pinned.Where(row => row.Windows > 0) : _pinned
            : RunningOnly.IsChecked == true ? _running : _installed;
        bool search = !string.IsNullOrWhiteSpace(Query.Text);
        var culture = CultureInfo.CurrentCulture;
        var matches = source.Select(row => (Row: row, Score: search ? LauncherModel.SearchScore(row.Name, Query.Text, row.Executable) : 0))
            .Where(item => item.Score >= 0).OrderByDescending(item => item.Score)
            .ThenByDescending(item => search && item.Row.Pin is not null)
            .ThenBy(item => item.Row.Name, StringComparer.CurrentCultureIgnoreCase).Select(item => item.Row).ToArray();
        var rows = search ? matches : matches.GroupBy(row => LauncherModel.AlphabetGroup(row.Name, culture))
            .SelectMany(group => new[] { new Row("", group.Key, null, null, false, 0, Header: true) }.Concat(group)).ToArray();
        ListTitle.Text = Ui.Text(search ? "Suchergebnisse" : "Alle Apps");
        _scroll.Reset(resetScroll);
        Results.ItemsSource = rows;
        Results.SelectedItem = resetScroll ? matches.FirstOrDefault() :
            matches.FirstOrDefault(row => row.Key == current?.Key) ?? matches.FirstOrDefault();
        ResultCount.Text = matches.Length == 0 && search ? Ui.Text("Keine passenden Apps") :
            Ui.Format(matches.Length == 1 ? "{0} App" : "{0} Apps", matches.Length);
        PaintSuggestions();
    }

    private void SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePinAction();

    private void UpdatePinAction()
    {
        if (PinButton is null)
            return;
        var row = _context ?? Results.SelectedItem as Row;
        string pin = Ui.Text(row?.Pin is null ? "Anpinnen" : "Vom Dock lösen");
        PinGlyph.Data = (System.Windows.Media.Geometry)FindResource(row?.Pin is null ? "IconPin" : "IconUnpin");
        PinButton.ToolTip = pin;
        System.Windows.Automation.AutomationProperties.SetName(PinButton, pin);
        PinButton.IsEnabled = row is not null && row.Key != LocalProgram.Explorer && (row.CanLaunch || row.Pin is not null);
    }

    private void RefreshClicked(object sender, RoutedEventArgs e) => RefreshRequested?.Invoke();
    private void PreferencesClicked(object sender, RoutedEventArgs e) => PreferencesRequested?.Invoke();

    private void PinClicked(object sender, RoutedEventArgs e)
    {
        if ((_context ?? Results.SelectedItem as Row) is { Header: false } row)
            TogglePin?.Invoke(row.Pin ?? row.Key);
        ClearContext();
    }

    private void ExcludeClicked(object sender, RoutedEventArgs e)
    {
        if (_canExclude && _context is { Header: false } row) ExcludeRequested?.Invoke(row.Key);
    }

    private void SuggestionClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: Row row }) return;
        if (row.CanLaunch) LaunchProgram?.Invoke(row.Key);
        else Message("Diese App ist im aktuellen Windows-Katalog nicht verfügbar.");
    }

    internal void UpdateViewport(double height)
    {
        bool shortPanel = height < 445;
        if (_shortPanel == shortPanel) return;
        _shortPanel = shortPanel;
        PaintSuggestions();
    }

    private void AllPinsClicked(object sender, RoutedEventArgs e) => FocusSearch(overflow: true);

    private void PinnedContext(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Button { DataContext: Row row }) return;
        ShowContext(row);
        e.Handled = true;
    }

    private void PinnedKey(object sender, KeyEventArgs e)
    {
        if (sender is not Button { DataContext: Row row } ||
            e.Key != Key.Apps && (e.Key != Key.F10 || Keyboard.Modifiers != ModifierKeys.Shift)) return;
        ShowContext(row);
        e.Handled = true;
    }

    private void PinnedDown(object sender, MouseButtonEventArgs e) => _pinDrag = e.GetPosition(this);

    private void PinnedMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _pinDrag is not { } start ||
            sender is not Button { DataContext: Row { Pin: { } key }, IsMouseCaptured: true } button) return;
        var point = e.GetPosition(this);
        if (Math.Abs(point.X - start.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(point.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _pinDrag = null;
        button.ReleaseMouseCapture();
        _ = DragDrop.DoDragDrop(button, new DataObject(StartPin, key), DragDropEffects.Move);
    }

    private void PinnedDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(StartPin, false) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void PinnedDrop(object sender, DragEventArgs e)
    {
        if (sender is Button { DataContext: Row { Pin: { } target } } button && e.Data.GetData(StartPin, false) is string source)
        {
            bool after = e.GetPosition(button).X >= button.ActualWidth / 2;
            Dispatcher.BeginInvoke(() => MovePin?.Invoke(source, target, after));
        }
        e.Handled = true;
    }

    private void AccountClicked(object sender, RoutedEventArgs e) => ShowSessionMenu(account: true);
    private void PowerClicked(object sender, RoutedEventArgs e) => ShowSessionMenu(account: false);

    private void ShowSessionMenu(bool account, SessionAction? confirm = null)
    {
        ClearContext();
        ClearGroup();
        SessionView.Visibility = Visibility.Visible;
        Results.Visibility = Visibility.Collapsed;
        PaintSuggestions();
        SessionContent.Children.Clear();
        var back = AddSessionButton(SessionContent, "Zurück", () => { CloseSessionMenu(); (account ? AccountButton : PowerButton).Focus(); });
        var heading = new TextBlock { Text = Ui.Text(account ? "Benutzerkonto" : "Energieaktionen"),
            FontWeight = FontWeights.SemiBold, Margin = new Thickness(6, 8, 0, 5) };
        SessionContent.Children.Add(heading);
        if (confirm is { } action)
        {
            SessionContent.Children.Add(new TextBlock { Text = Ui.Text("Speichere offene Arbeit vor dieser Aktion."),
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 2, 0, 5) });
            AddSessionButton(SessionContent, Label(action), () => _ = Execute(action, account), primary: true);
            AddSessionButton(SessionContent, "Abbrechen", () => ShowSessionMenu(account));
        }
        else
        {
            SessionAction[] items = account ? [SessionAction.Lock, SessionAction.SignOut] :
                [SessionAction.Lock, SessionAction.Sleep, SessionAction.Hibernate, SessionAction.ShutDown, SessionAction.Restart];
            foreach (var item in items.Where(_available))
                AddSessionButton(SessionContent, Label(item), () => ShowSessionMenu(account, item));
            if (account) AddSessionButton(SessionContent, "Kontoeinstellungen öffnen", () => AccountSettings?.Invoke());
        }
        back.Focus();
    }

    private static Button AddSessionButton(Panel panel, string title, Action run, bool primary = false)
    {
        var button = new Button { Content = Ui.Text(title), MinHeight = 32, HorizontalContentAlignment = HorizontalAlignment.Left };
        button.SetResourceReference(StyleProperty, primary ? "AccentButton" : "TextAction");
        button.Click += (_, _) => run();
        panel.Children.Add(button);
        return button;
    }

    private async Task Execute(SessionAction action, bool account)
    {
        if (_busyAction) return;
        _busyAction = true;
        try
        {
            bool accepted = await Task.Run(() => _execute(action));
            if (!IsLoaded) return;
            ShowSessionMenu(account);
            if (!accepted) Message("Windows hat die Energieaktion nicht angenommen.");
        }
        catch (System.ComponentModel.Win32Exception) { if (IsLoaded) Message("Windows hat die Energieaktion nicht angenommen."); }
        finally { _busyAction = false; }
    }

    private void CloseSessionMenu()
    {
        if (SessionView?.Visibility != Visibility.Visible) return;
        SessionView.Visibility = Visibility.Collapsed;
        SessionContent.Children.Clear();
        Results.Visibility = Visibility.Visible;
        PaintSuggestions();
    }

    private static string Label(SessionAction action) => action switch
    {
        SessionAction.Lock => "Sperren",
        SessionAction.SignOut => "Abmelden",
        SessionAction.Sleep => "Energie sparen",
        SessionAction.Hibernate => "Ruhezustand",
        SessionAction.ShutDown => "Herunterfahren",
        _ => "Neu starten"
    };

    private void RowContext(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(Results, source) is ListBoxItem { DataContext: Row { Header: false } row })
        {
            Results.SelectedItem = row;
            ShowContext(row);
            e.Handled = true;
        }
    }

    private void ShowContext(Row row)
    {
        _context = row;
        ContextActions.Visibility = Visibility.Visible;
        ExcludeButton.Visibility = _canExclude && row.CanLaunch ? Visibility.Visible : Visibility.Collapsed;
        UpdatePinAction();
        if (PinButton.IsEnabled) PinButton.Focus();
        else if (ExcludeButton.IsVisible) ExcludeButton.Focus();
    }

    private void ClearContext()
    {
        if (ContextActions is null || _context is null) return;
        _context = null;
        ContextActions.Visibility = Visibility.Collapsed;
    }

    private void ResultClicked(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source ||
            ItemsControl.ContainerFromElement(Results, source) is not ListBoxItem { DataContext: Row { Header: false } row }) return;
        Results.SelectedItem = row;
        e.Handled = true;
        OpenSelection();
    }

    private void SearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && Results.SelectedItem is { } selection)
        {
            Results.ScrollIntoView(selection);
            Results.UpdateLayout();
            (Results.ItemContainerGenerator.ContainerFromItem(selection) as ListBoxItem)?.Focus();
            e.Handled = true;
        }
        else
            ResultsKey(sender, e);
    }

    private void ResultsKey(object sender, KeyEventArgs e)
    {
        if ((e.Key == Key.Apps || e.Key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift)
            && Results.SelectedItem is Row { Header: false } row)
        {
            ShowContext(row);
            e.Handled = true;
            return;
        }
        if (e.Key != Key.Enter) return;
        OpenSelection();
        e.Handled = true;
    }

    private void OpenSelection()
    {
        if (Group.Visibility == Visibility.Visible) { OpenWindow(); return; }
        if (Results.SelectedItem is not Row { Header: false } row) return;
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
        var fallback = (image.Parent as Grid)?.Children.OfType<System.Windows.Shapes.Path>().FirstOrDefault();
        if (fallback is not null) fallback.Visibility = Visibility.Visible;
        if (image.DataContext is Row { Header: false } row && (row.CanLaunch || row.Executable is not null)
            && await _icons.Get(row.CanLaunch ? row.Key : row.Executable!, row.Executable) is { } icon
            && ReferenceEquals(image.DataContext, row))
        {
            image.Source = icon;
            if (fallback is not null) fallback.Visibility = Visibility.Hidden;
        }
    }
}
