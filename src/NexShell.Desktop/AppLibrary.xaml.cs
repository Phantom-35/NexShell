using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

public partial class AppLibrary : UserControl
{
    private sealed record Row(string Key, string Name, string? Executable, string? Pin, bool CanLaunch, int Windows,
        bool Header = false, string? Reason = null, bool CatalogHeader = false, bool Best = false)
    {
        public bool LetterHeader => Header && !CatalogHeader;
        public string Detail => string.Join(" · ", new[] { Pin is not null ? Ui.Text("Angeheftet") : null, Windows > 0 ? Ui.Format("{0} Fenster", Windows) : null }
            .OfType<string>());
        public override string ToString() => Name;
    }

    private Row[] _installed = [];
    private Row[] _running = [];
    private Row[] _pinned = [];
    private Row[] _dockPinned = [];
    private Dictionary<string, string> _dockPinKeys = new(StringComparer.OrdinalIgnoreCase);
    private bool _dockOverflow;
    private int _languageRevision;
    private Dictionary<string, TrackedWindow[]> _windows = new(StringComparer.OrdinalIgnoreCase);
    private DockIcons? _icons;
    private bool _ready;
    private string? _loadStatus;
    private bool _initialized;
    private Row[] _suggestions = [];
    private Row? _context;
    private FrameworkElement? _menuAnchor;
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
    internal event Action<string>? ToggleDockPin;
    internal event Action<string, string, bool>? MovePin;
    internal event Action? AccountSettings;
    internal event Action? PreferencesRequested;
    internal event Action<string>? ExcludeRequested;
    internal event Action<TrackedWindow, bool>? WindowAction;

    private static readonly Row CatalogHeader = new("", "", null, null, false, 0, Header: true, CatalogHeader: true);
    private Border? _headerSlot;

    public AppLibrary() : this(SessionActions.Available, SessionActions.Execute) { }

    internal AppLibrary(Func<SessionAction, bool> available, Func<SessionAction, bool> execute)
    {
        _available = available;
        _execute = execute;
        InitializeComponent();
        LauncherLayout.Children.Remove(CatalogSections);
        CatalogSections.Visibility = Visibility.Visible;
        AccountLabel.Text = SessionActions.DisplayName;
        AccountButton.ToolTip = AccountLabel.Text;
        AutomationProperties.SetName(AccountButton, Ui.Text("Benutzerkonto"));
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) e.Handled = DismissFlyout();
        };
        PreviewMouseDown += (_, e) =>
        {
            if (SessionView.Visibility != Visibility.Visible || e.OriginalSource is not DependencyObject source ||
                SessionView.IsAncestorOf(source) || _menuAnchor?.IsAncestorOf(source) == true) return;
            DismissFlyout();
            e.Handled = true;
        };
        _initialized = true;
    }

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

    private void HeaderSlotLoaded(object sender, RoutedEventArgs e) => AttachHeader((Border)sender);
    private void HeaderSlotChanged(object sender, DependencyPropertyChangedEventArgs e) => AttachHeader((Border)sender);
    private void HeaderSlotUnloaded(object sender, RoutedEventArgs e) => ReleaseHeader((Border)sender);

    private void ReleaseHeader(Border slot)
    {
        if (ReferenceEquals(slot, _headerSlot))
        {
            slot.Child = null;
            _headerSlot = null;
        }
    }

    private void AttachHeader(Border slot)
    {
        if (!slot.IsLoaded || slot.DataContext is not Row { CatalogHeader: true })
        {
            ReleaseHeader(slot);
            return;
        }
        if (ReferenceEquals(slot, _headerSlot)) return;
        if (_headerSlot is not null) _headerSlot.Child = null;
        _headerSlot = slot;
        slot.Child = CatalogSections;
    }

    private void PaintSuggestions()
    {
        bool home = string.IsNullOrWhiteSpace(Query.Text) && RunningOnly.IsChecked != true &&
            PinnedOnly.IsChecked != true && SessionView.Visibility != Visibility.Visible;
        if (PinnedApps.ItemsSource is not Row[] old || !old.SequenceEqual(_pinned)) PinnedApps.ItemsSource = _pinned;
        PinnedSection.Visibility = home && _pinned.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        var recommendations = _suggestions.Take(_shortPanel ? 2 : 4).ToArray();
        if (Suggestions.ItemsSource is not Row[] shown || !shown.SequenceEqual(recommendations))
            Suggestions.ItemsSource = recommendations;
        SuggestionTitle.Text = Ui.Text("Empfohlen");
        SuggestionSection.Visibility = home && _suggestions.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void Update(InstalledApp[] catalog, DockEntry[] entries, string[] startPins, DockIcons icons, string status)
    {
        _icons = icons;
        var index = entries.ToDictionary(entry => entry.Key, StringComparer.OrdinalIgnoreCase);
        _windows = entries.Where(entry => entry.Windows.Length > 0)
            .ToDictionary(entry => entry.Key, entry => entry.Windows, StringComparer.OrdinalIgnoreCase);
        var catalogKeys = catalog.Select(app => app.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var startKeys = startPins.ToHashSet(StringComparer.OrdinalIgnoreCase);
        Row ForStart(DockEntry entry) => FromEntry(entry) with { Pin = startKeys.Contains(entry.Key) ? entry.Key : null };
        var installed = catalog.Select(app => index.TryGetValue(app.Key, out var item)
                ? ForStart(item) : new Row(app.Key, app.Name, app.Executable, startKeys.Contains(app.Key) ? app.Key : null, true, 0))
            .Concat(entries.Where(entry => !catalogKeys.Contains(entry.Key) && (entry.Pin is not null || entry.Key == LocalProgram.Explorer))
                .Select(ForStart)).DistinctBy(row => row.Key, StringComparer.OrdinalIgnoreCase).ToArray();
        var installedByKey = installed.ToDictionary(row => row.Key, StringComparer.OrdinalIgnoreCase);
        var running = entries.Where(entry => entry.Windows.Length > 0).Select(ForStart).ToArray();
        var pinned = startPins.Select(key => installedByKey.GetValueOrDefault(key) ??
            new Row(key, DockModel.Label(key), AppSettings.IsExecutablePath(key) ? key : null, key, AppSettings.IsExecutablePath(key), 0)).ToArray();
        var dockPinned = entries.Where(entry => entry.Pin is not null).Select(ForStart).ToArray();
        bool languageChanged = _languageRevision != Ui.Revision;
        if (_loadStatus != status || languageChanged)
        {
            _loadStatus = status;
            Message(status);
        }
        bool changed = !_ready || languageChanged || _dockOverflow && !dockPinned.SequenceEqual(_dockPinned) || !(PinnedOnly.IsChecked == true ? pinned.SequenceEqual(_pinned)
            : RunningOnly.IsChecked == true ? running.SequenceEqual(_running) : installed.SequenceEqual(_installed));
        _languageRevision = Ui.Revision;
        _ready = true;
        _installed = installed;
        _running = running;
        _pinned = pinned;
        _dockPinned = dockPinned;
        _dockPinKeys = entries.Where(entry => entry.Pin is not null)
            .ToDictionary(entry => entry.Key, entry => entry.Pin!, StringComparer.OrdinalIgnoreCase);
        if (changed) Filter();
        else PaintSuggestions();
    }

    internal void Message(string status) => Feedback.Text = Ui.Text(status);

    internal void FocusSearch(bool overflow)
    {
        CloseSessionMenu();
        ClearContext();
        _dockOverflow = overflow;
        PinnedOnly.IsChecked = overflow;
        if (overflow)
        {
            RunningOnly.IsChecked = false;
            Query.Clear();
        }
        ClearGroup();
        Filter(resetScroll: true);
        Query.Focus();
        Query.SelectAll();
    }

    private static Row FromEntry(DockEntry entry) => new(entry.Key, entry.Key == LocalProgram.Explorer ? Ui.Text("Datei-Explorer") : entry.Name, entry.Executable,
        entry.Pin, entry.CanLaunch, entry.Windows.Length);

    private void FilterChanged(object sender, RoutedEventArgs e)
    {
        if (_initialized)
        {
            if (PinnedOnly.IsChecked != true) _dockOverflow = false;
            CloseSessionMenu();
            ClearGroup();
            ClearContext();
            Filter(resetScroll: true);
        }
    }

    private void Filter(bool resetScroll = false)
    {
        var current = Results.SelectedItem as Row;
        var pinSource = _dockOverflow ? _dockPinned : _pinned;
        var source = PinnedOnly.IsChecked == true
            ? RunningOnly.IsChecked == true ? pinSource.Where(row => row.Windows > 0) : pinSource
            : RunningOnly.IsChecked == true ? _running : _installed;
        bool search = !string.IsNullOrWhiteSpace(Query.Text);
        var culture = CultureInfo.CurrentCulture;
        var matches = source.Select(row => (Row: row, Score: search ? LauncherModel.SearchScore(row.Name, Query.Text, row.Executable) : 0))
            .Where(item => item.Score >= 0).OrderByDescending(item => item.Score)
            .ThenByDescending(item => search && item.Row.Pin is not null)
            .ThenBy(item => item.Row.Name, StringComparer.CurrentCultureIgnoreCase).Select(item => item.Row).ToArray();
        if (search && matches.Length > 0) matches[0] = matches[0] with { Best = true };
        var rows = search ? matches : matches.GroupBy(row => LauncherModel.AlphabetGroup(row.Name, culture))
            .SelectMany(group => new[] { new Row("", group.Key, null, null, false, 0, Header: true) }.Concat(group)).ToArray();
        bool filtered = RunningOnly.IsChecked == true || PinnedOnly.IsChecked == true;
        ListTitle.Text = Ui.Text(search ? "Suchergebnisse" : filtered ? "Apps" : "Alle Apps");
        ShowTarget();
        EveryApp.IsChecked = !filtered;
        EmptyText.Text = search ? Ui.Format("Keine App passt zu „{0}“.", Query.Text.Trim())
            : Ui.Text(RunningOnly.IsChecked == true ? "Gerade läuft keine passende App." : "Noch keine App angeheftet.");
        EmptyState.Visibility = matches.Length == 0 && (search || filtered) ? Visibility.Visible : Visibility.Collapsed;
        if (resetScroll) FluidScroll.Reset(Results, toTop: true);
        Results.ItemsSource = new[] { CatalogHeader }.Concat(rows).ToArray();
        Results.SelectedItem = resetScroll ? matches.FirstOrDefault() :
            matches.FirstOrDefault(row => row.Key == current?.Key) ?? matches.FirstOrDefault();
        Message(_loadStatus ?? "");
        PaintSuggestions();
    }

    // At rest the arrow keys have a target that is not shown, so Enter must not launch it.
    private bool Searching => !string.IsNullOrWhiteSpace(Query.Text);
    private void ShowTarget() => Results.Tag = Searching || _menuAnchor is ListBoxItem ? "active" : null;

    private void EveryAppClicked(object sender, RoutedEventArgs e)
    {
        RunningOnly.IsChecked = PinnedOnly.IsChecked = false;
        EveryApp.IsChecked = true;
    }

    private void ClearClicked(object sender, RoutedEventArgs e)
    {
        Query.Clear();
        Query.Focus();
    }

    private void SearchFieldDown(object sender, MouseButtonEventArgs e)
    {
        Query.Focus();
        e.Handled = true;
    }

    // Rows fade out where more content follows. The mask uses absolute units: a relative one would follow the content bounds.
    private void ResultsScrolled(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource is not ScrollViewer viewer ||
            viewer.Template.FindName("PART_ScrollContentPresenter", viewer) is not ScrollContentPresenter content) return;
        double height = viewer.ViewportHeight;
        if (SystemParameters.HighContrast || height < 80)
        {
            content.OpacityMask = null;
            return;
        }
        byte top = Edge(viewer.VerticalOffset), bottom = Edge(viewer.ScrollableHeight - viewer.VerticalOffset);
        if (content.OpacityMask is LinearGradientBrush { GradientStops: { Count: 4 } stops } current &&
            current.EndPoint.Y == height && stops[0].Color.A == top && stops[3].Color.A == bottom) return;
        var mask = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute, StartPoint = new(0, 0), EndPoint = new(0, height),
            GradientStops = [new(Color.FromArgb(top, 0, 0, 0), 0), new(Colors.Black, 24 / height),
                new(Colors.Black, 1 - 36 / height), new(Color.FromArgb(bottom, 0, 0, 0), 1)]
        };
        mask.Freeze();
        content.OpacityMask = mask;

        static byte Edge(double hidden) => (byte)(255 * (1 - Math.Clamp(hidden / 24, 0, 1)));
    }

    private void RefreshClicked(object sender, RoutedEventArgs e) => RefreshRequested?.Invoke();
    private void PreferencesClicked(object sender, RoutedEventArgs e) => PreferencesRequested?.Invoke();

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

    private void PinnedContext(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Button { DataContext: Row row }) return;
        ShowContext(row, (Button)sender);
        e.Handled = true;
    }

    private void PinnedKey(object sender, KeyEventArgs e)
    {
        if (sender is not Button { DataContext: Row row } ||
            e.Key != Key.Apps && (e.Key != Key.F10 || Keyboard.Modifiers != ModifierKeys.Shift)) return;
        ShowContext(row, (Button)sender);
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

    private void ShowSessionMenu(bool account)
    {
        var anchor = account ? AccountButton : PowerButton;
        bool toggling = _menuAnchor == anchor;
        CloseSessionMenu();
        if (toggling) return;
        SessionAction[] items = account ? [SessionAction.Lock, SessionAction.SignOut] :
            [SessionAction.Sleep, SessionAction.Hibernate, SessionAction.ShutDown, SessionAction.Restart];
        foreach (var item in items.Where(_available))
            AddMenuRow(Label(item), item switch
            {
                SessionAction.Sleep => "IconFocus",
                SessionAction.Hibernate => "StartIconHibernate",
                SessionAction.Lock => "StartIconLock",
                SessionAction.SignOut => "IconSignOut",
                SessionAction.Restart => "IconRefresh",
                _ => "IconPower"
            }, () => _ = Execute(item));
        if (account) AddMenuRow("Kontoeinstellungen öffnen", "IconSettings", () =>
        {
            CloseSessionMenu();
            AccountSettings?.Invoke();
        });
        OpenFlyout(anchor, account ? HorizontalAlignment.Left : HorizontalAlignment.Right);
    }

    private void AddMenuRow(string title, string glyph, Action run)
    {
        var button = new Button { Height = 36, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new(10, 0, 10, 0) };
        var row = new DockPanel();
        var icon = new System.Windows.Shapes.Path { Style = (Style)FindResource("InterfaceGlyph"), Data = (Geometry)FindResource(glyph),
            Width = 16, Height = 16, Margin = new(0, 0, 12, 0) };
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        row.Children.Add(new TextBlock { Text = Ui.Text(title), VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis });
        button.Content = row;
        AutomationProperties.SetName(button, Ui.Text(title));
        button.SetResourceReference(StyleProperty, "TextAction");
        button.Click += (_, _) => run();
        SessionContent.Children.Add(button);
    }

    private void OpenFlyout(FrameworkElement anchor, HorizontalAlignment alignment, bool nearRow = false)
    {
        if (SessionContent.Children.Count == 0) return;
        _menuAnchor = anchor;
        SessionView.HorizontalAlignment = alignment;
        double left = 0, bottom = 44;
        if (nearRow && IsVisible && LauncherLayout.ActualHeight > 0)
        {
            SessionContent.Measure(new Size(SessionView.Width - 10, double.PositiveInfinity));
            var origin = anchor.TranslatePoint(new Point(), LauncherLayout);
            double menu = SessionContent.DesiredSize.Height + 10;
            double top = origin.Y >= menu + 4 ? origin.Y - menu - 4 : origin.Y + anchor.ActualHeight + 4;
            bottom = Math.Max(0, LauncherLayout.ActualHeight - top - menu);
            if (alignment == HorizontalAlignment.Left)
                left = Math.Clamp(origin.X + (anchor.ActualWidth - SessionView.Width) / 2, 0,
                    Math.Max(0, LauncherLayout.ActualWidth - SessionView.Width));
        }
        SessionView.Margin = new Thickness(left, 0, 0, bottom);
        ShowTarget();
        SessionView.Visibility = Visibility.Visible;
        if (FluidScroll.Animate && Equals(FindResource("InterfaceMotion"), "animate"))
            SessionView.BeginAnimation(OpacityProperty, Motion.Curve(.6, 1, 105));
        (SessionContent.Children[0] as Button)?.Focus();
    }

    private async Task Execute(SessionAction action)
    {
        if (_busyAction) return;
        _busyAction = true;
        DismissFlyout();
        try
        {
            bool accepted = await Task.Run(() => _execute(action));
            if (IsLoaded && !accepted) Message("Windows hat die Energieaktion nicht angenommen.");
        }
        catch (System.ComponentModel.Win32Exception) { if (IsLoaded) Message("Windows hat die Energieaktion nicht angenommen."); }
        finally { _busyAction = false; }
    }

    private void CloseSessionMenu()
    {
        if (SessionView?.Visibility != Visibility.Visible) return;
        SessionView.Visibility = Visibility.Collapsed;
        SessionView.BeginAnimation(OpacityProperty, null);
        SessionContent.Children.Clear();
        _menuAnchor = null;
        _context = null;
        ShowTarget();
    }

    internal bool DismissFlyout()
    {
        if (_menuAnchor is not { } anchor) return false;
        CloseSessionMenu();
        anchor.Focus();
        return true;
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
            ItemsControl.ContainerFromElement(Results, source) is ListBoxItem { DataContext: Row { Header: false } row } anchor)
        {
            Results.SelectedItem = row;
            ShowContext(row, anchor);
            e.Handled = true;
        }
    }

    private void ShowContext(Row row, FrameworkElement anchor)
    {
        CloseSessionMenu();
        _context = row;
        if (row.CanLaunch)
            AddMenuRow("App starten", "IconApp", () => { DismissFlyout(); LaunchProgram?.Invoke(row.Key); });
        void PinAction(bool pinned, string add, string remove, Action<string>? toggle) =>
            AddMenuRow(pinned ? remove : add, pinned ? "IconUnpin" : "IconPin", () =>
            {
                DismissFlyout();
                toggle?.Invoke(row.Key);
            });

        bool startPinned = _pinned.Any(pin => StringComparer.OrdinalIgnoreCase.Equals(pin.Key, row.Key));
        bool dockPinned = _dockPinKeys.TryGetValue(row.Key, out var dockPin);
        if (row.CanLaunch || startPinned)
            PinAction(startPinned, "An Start anheften", "Von Start lösen", TogglePin);
        if (row.Key != LocalProgram.Explorer && (row.CanLaunch || dockPinned))
            PinAction(dockPinned, "Im Dock anheften", "Vom Dock lösen", key => ToggleDockPin?.Invoke(dockPin ?? key));
        if (_canExclude && row.Reason is not null)
            AddMenuRow((string)FindResource("Ui.HideLauncherSuggestion"), "IconHide", () => { DismissFlyout(); ExcludeRequested?.Invoke(row.Key); });
        if (SessionContent.Children.Count > 0) OpenFlyout(anchor,
            anchor is ListBoxItem ? HorizontalAlignment.Right : HorizontalAlignment.Left, nearRow: true);
    }

    private void ClearContext()
    {
        if (_context is not null) CloseSessionMenu();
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
        else if (Searching || e.Key != Key.Enter)
            ResultsKey(sender, e);
    }

    private void ResultsKey(object sender, KeyEventArgs e)
    {
        if ((e.Key == Key.Apps || e.Key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift)
            && Results.SelectedItem is Row { Header: false } row)
        {
            if (Results.ItemContainerGenerator.ContainerFromItem(row) is ListBoxItem anchor)
                ShowContext(row, anchor);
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
