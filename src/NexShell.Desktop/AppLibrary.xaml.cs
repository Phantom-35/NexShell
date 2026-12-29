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
        string? Reason = null, bool CatalogHeader = false, bool Best = false, Row[]? Cells = null)
    {
        /// <summary>Carries other content: the sections above the grid or one line of it.</summary>
        public bool Frame => CatalogHeader || Cells is not null;
        public AppGroup Group { get; init; }
        /// <summary>Documents, uninstallers and hidden programs: only a search shows them.</summary>
        public bool Quiet { get; init; }
        /// <summary>Tells programs of the same name apart.</summary>
        public string? Place { get; init; }
        /// <summary>Set for a folder tile.</summary>
        public Row[]? Contents { get; init; }
        public string? FolderId { get; init; }
        /// <summary>The open folder below its line.</summary>
        public bool Band { get; init; }
        public string Hint => Contents is { } apps ? Ui.Format("{0} · {1} Apps", Name, apps.Length) : Reason is null ? Name : Name + " · " + Reason;
        public string Detail => string.Join(" · ", new[] { Place, Group == AppGroup.Hidden ? Ui.Text("Ausgeblendet") : null,
            Pin is not null ? Ui.Text("Angeheftet") : null, Windows > 0 ? Ui.Format("{0} Fenster", Windows) : null }.OfType<string>());
        public bool Same(Row other) => Contents is null ? this == other :
            other.Contents is { } theirs && this == (other with { Contents = Contents }) && Contents.SequenceEqual(theirs);
        public override string ToString() => Name;
    }

    private Row[] _installed = [];
    private Row[] _running = [];
    private Row[] _pinned = [];
    private Row[] _dockPinned = [];
    private Dictionary<string, string> _dockPinKeys = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Has to match the columns of the grid in the markup.</summary>
    private const int Columns = 6;
    private AppGroup? _group;
    private InstalledApp[] _catalog = [];
    private string[] _hidden = [];
    private StartItem[] _arranged = [];
    private Dictionary<string, (AppGroup Group, bool Quiet)> _kinds = new(StringComparer.OrdinalIgnoreCase);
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
    private readonly Func<SessionAction, bool> _available;
    private readonly Func<SessionAction, bool> _execute;
    private const string StartPin = "NexShell.Start.Pin";

    internal event Action? RefreshRequested;
    internal event Action<string>? LaunchProgram;
    internal event Action<string>? TogglePin;
    internal event Action<string>? ToggleDockPin;
    internal event Action<string, string, bool>? MovePin;
    internal event Action? PreferencesRequested;
    internal event Action<string>? ExcludeRequested;
    internal event Action<string[], bool>? HideRequested;
    internal event Action<TrackedWindow, bool>? WindowAction;

    private static readonly Row CatalogHeader = new("", "", null, null, false, 0, CatalogHeader: true);
    private Border? _headerSlot;

    public AppLibrary() : this(SessionActions.Available, SessionActions.Execute) { }

    internal AppLibrary(Func<SessionAction, bool> available, Func<SessionAction, bool> execute)
    {
        _available = available;
        _execute = execute;
        InitializeComponent();
        LauncherLayout.Children.Remove(CatalogSections);
        CatalogSections.Visibility = Visibility.Visible;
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

    /// <summary>The menu bar offers the same in its first menu. Without it Start is the way to switch the PC off.</summary>
    internal bool OffersPower
    {
        set => PowerButton.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The programs that would be closed, for the question before that.</summary>
    private Task<ImageSource?>[] OpenPictures() => _icons is null ? [] : _running.Where(row => row.Key != LocalProgram.Explorer).Select(row => _icons.Small(row.CanLaunch ? row.Key : row.Executable ?? row.Key, row.Executable)).ToArray();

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
        ClearContext();
        Filter();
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
        bool home = !Searching && !Filtered;
        if (PinnedApps.ItemsSource is not Row[] old || !old.SequenceEqual(_pinned)) PinnedApps.ItemsSource = _pinned;
        PinnedSection.Visibility = home && _pinned.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        var recommendations = Recommended();
        if (Suggestions.ItemsSource is not Row[] shown || !shown.SequenceEqual(recommendations))
            Suggestions.ItemsSource = recommendations;
        SuggestionTitle.Text = Ui.Text("Empfohlen");
        SuggestionSection.Visibility = home && recommendations.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // What is pinned already stands above.
    private Row[] Recommended() => _suggestions.Where(row => !_pinned.Any(pin => pin.Key == row.Key)).Take(Columns).ToArray();

    internal void Update(InstalledApp[] catalog, DockEntry[] entries, string[] startPins, DockIcons icons, string status, string[]? hidden = null)
    {
        _icons = icons;
        hidden ??= [];
        bool arranged = !ReferenceEquals(catalog, _catalog) || !hidden.SequenceEqual(_hidden);
        if (arranged)
        {
            (_catalog, _hidden) = (catalog, hidden);
            _arranged = StartCatalog.Arrange(catalog, hidden);
            _kinds = catalog.ToDictionary(app => app.Key, app => hidden.Any(app.Answers) ? (AppGroup.Hidden, true)
                : (AppGroups.Of(app), StartCatalog.IsExtra(app)), StringComparer.OrdinalIgnoreCase);
        }
        var index = entries.ToDictionary(entry => entry.Key, StringComparer.OrdinalIgnoreCase);
        _windows = entries.Where(entry => entry.Windows.Length > 0)
            .ToDictionary(entry => entry.Key, entry => entry.Windows, StringComparer.OrdinalIgnoreCase);
        var catalogKeys = catalog.Select(app => app.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // A pin may still name another identity of the same program.
        startPins = startPins.Select(key => catalogKeys.Contains(key) ? key : StringComparer.OrdinalIgnoreCase.Equals(key, StartCatalog.ExplorerKey) ? LocalProgram.Explorer
            : catalog.FirstOrDefault(app => app.Answers(key))?.Key ?? key).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var startKeys = startPins.ToHashSet(StringComparer.OrdinalIgnoreCase);
        Row Mark(Row row, InstalledApp app)
        {
            var (group, quiet) = _kinds[app.Key];
            return row with { Group = group, Quiet = quiet };
        }
        Row ForStart(DockEntry entry) => FromEntry(entry) with { Pin = startKeys.Contains(entry.Key) ? entry.Key : null };
        // NexShell adds the File Explorer under its own key.
        var installed = catalog.Where(app => !StringComparer.OrdinalIgnoreCase.Equals(app.Key, StartCatalog.ExplorerKey))
            .Select(app => Mark(index.TryGetValue(app.Key, out var item)
                ? ForStart(item) : new Row(app.Key, app.Name, app.Executable, startKeys.Contains(app.Key) ? app.Key : null, true, 0), app))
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
        // Search also includes windows with no installed app, and pins can change order independently of the catalog.
        bool changed = !_ready || languageChanged || arranged || !pinned.SequenceEqual(_pinned)
            || _dockOverflow && !dockPinned.SequenceEqual(_dockPinned)
            || Searching && !_dockOverflow && !running.SequenceEqual(_running)
            || (Searching || PinnedOnly.IsChecked != true) && !installed.SequenceEqual(_installed);
        _languageRevision = Ui.Revision;
        _ready = true;
        _installed = installed;
        _running = running;
        _pinned = pinned;
        _dockPinned = dockPinned;
        _dockPinKeys = entries.Where(entry => entry.Pin is not null)
            .ToDictionary(entry => entry.Key, entry => entry.Pin!, StringComparer.OrdinalIgnoreCase);
        PaintGroups();
        if (changed) Filter();
        else PaintSuggestions();
    }

    internal void Message(string status)
    {
        Feedback.Text = Ui.Text(status);
        FeedbackPlate.Visibility = status.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    internal bool Prepared { get; set; }

    internal void FocusSearch(bool overflow)
    {
        CloseSessionMenu();
        ClearContext();
        bool unchanged = !overflow && !_dockOverflow && !Filtered && Query.Text.Length == 0 && Results.ItemsSource is not null;
        _dockOverflow = overflow;
        _group = null;
        // Both setters raise FilterChanged. Only filter once, with the final query and pin mode.
        _resettingSearch = true;
        try
        {
            PinnedOnly.IsChecked = overflow;
            Query.Clear();
        }
        finally { _resettingSearch = false; }
        PaintGroups();
        ClearGroup();
        CloseFolder(animate: false);
        if (unchanged)
        {
            FluidScroll.Reset(Results, toTop: true);
            Results.SelectedItem = null;
        }
        else Filter(resetScroll: true);
        Query.Focus();
        Query.SelectAll();
    }

    private static Row FromEntry(DockEntry entry) => new(entry.Key, entry.Key == LocalProgram.Explorer ? Ui.Text("Datei-Explorer") : entry.Name, entry.Executable,
        entry.Pin, entry.CanLaunch, entry.Windows.Length);

    private bool _resettingSearch;

    private void FilterChanged(object sender, RoutedEventArgs e)
    {
        if (_initialized && !_resettingSearch)
        {
            // One chip is active at a time. Typing searches everything.
            if (sender is System.Windows.Controls.Primitives.ToggleButton { IsChecked: true })
            {
                _group = null;
            }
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
        bool search = Searching, filtered = Filtered;
        Row[] shown;
        if (search)
        {
            // Typing searches everything, whatever group is open.
            var source = _dockOverflow ? pinSource : _installed.Concat(_pinned).Concat(_running).DistinctBy(row => row.Key, StringComparer.OrdinalIgnoreCase);
            shown = source.Select(row => (Row: row, Score: LauncherModel.SearchScore(row.Name, Query.Text, row.Executable)))
                .Where(item => item.Score >= 0).OrderBy(item => item.Row.Quiet).ThenByDescending(item => item.Score)
                .ThenByDescending(item => item.Row.Pin is not null)
                .ThenBy(item => item.Row.Name, StringComparer.CurrentCultureIgnoreCase).Select(item => item.Row).ToArray();
            var places = _catalog.ToDictionary(app => app.Key, app => app.FolderName, StringComparer.OrdinalIgnoreCase);
            var twins = shown.GroupBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase).Where(group => group.Count() > 1).Select(group => group.Key)
                .ToHashSet(StringComparer.CurrentCultureIgnoreCase);
            shown = shown.Select(row => twins.Contains(row.Name) && places.GetValueOrDefault(row.Key) is { Length: > 0 } place
                ? row with { Place = place == StartCatalog.ToolsFolder ? Ui.Text("Windows-Tools") : place } : row).ToArray();
            if (shown.Length > 0) shown[0] = shown[0] with { Best = true };
        }
        else if (PinnedOnly.IsChecked == true) shown = pinSource;
        else if (_group is { } group) shown = ByName(_installed.Where(row => row.Group == group && (!row.Quiet || group == AppGroup.Hidden)));
        else shown = Tiles();
        ListTitle.Text = Ui.Text("Weitere Apps");
        ListTitle.Visibility = !search && !filtered && (_pinned.Length > 0 || Recommended().Length > 0) ? Visibility.Visible : Visibility.Collapsed;
        ShowTarget();
        // A search always looks through everything, so the filters step aside.
        Filters.Visibility = !search && (Groups.Children.Count > 0 || _dockOverflow) ? Visibility.Visible : Visibility.Collapsed;
        ClearButton.Visibility = Query.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        EveryApp.IsChecked = !filtered;
        PinnedOnly.Visibility = _dockOverflow ? Visibility.Visible : Visibility.Collapsed;
        foreach (var chip in Groups.Children.OfType<System.Windows.Controls.Primitives.ToggleButton>()) chip.IsChecked = Equals(chip.Tag, _group);
        EmptyText.Text = search ? Ui.Format("Keine App passt zu „{0}“.", Query.Text.Trim())
            : Ui.Text("Noch keine App angeheftet.");
        EmptyState.Visibility = shown.Length == 0 && (search || filtered) ? Visibility.Visible : Visibility.Collapsed;
        if (resetScroll) FluidScroll.Reset(Results, toTop: true);
        // The same programs keep their tiles. Building them again is the slowest part of opening Start.
        if (Results.ItemsSource is null || _shownSearch != search || shown.Length != _shownRows.Length || !shown.Zip(_shownRows).All(pair => pair.First.Same(pair.Second)))
        {
            string? reopen = search ? null : _openFolder?.FolderId;
            _openFolder = _band = null;
            (_shownRows, _shownSearch) = (shown, search);
            _lines = new(new[] { CatalogHeader }.Concat(search ? shown
                : shown.Chunk(Columns).Select(cells => new Row("", "", null, null, false, 0, Cells: cells))));
            Results.ItemsSource = _lines;
            if (reopen is not null && shown.FirstOrDefault(row => row.FolderId == reopen) is { } folder) ShowFolder(folder, animate: false);
        }
        Results.SelectedItem = !search ? null : resetScroll ? shown.FirstOrDefault() :
            shown.FirstOrDefault(row => row.Key == current?.Key) ?? shown.FirstOrDefault();
        Message(_loadStatus ?? "");
        PaintSuggestions();

        static Row[] ByName(IEnumerable<Row> rows) => rows.OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    /// <summary>Programs and folders from A to Z. At rest every program appears once: above, or here.</summary>
    private Row[] Tiles()
    {
        var rows = _installed.ToDictionary(row => row.Key, StringComparer.OrdinalIgnoreCase);
        var above = _pinned.Concat(Recommended()).Select(row => row.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Fits(Row row) => !above.Contains(row.Key);
        var known = _catalog.Select(app => app.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // A program beside a folder of the same name would look like the same thing twice.
        var names = _arranged.Where(item => item.App is not null).Select(item => item.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        return _arranged.Select(item =>
            {
                if (item.App is { } app) return rows.GetValueOrDefault(app.Key) is { } row && Fits(row) ? row : null;
                var contents = item.Folder!.Apps.Select(member => rows.GetValueOrDefault(member.Key)).OfType<Row>().ToArray();
                return contents.Length == 0 ? null : contents.Length == 1 ? Fits(contents[0]) ? contents[0] : null : new Row("", names.Contains(item.Folder.Name) ? Ui.Format("{0} Tools", item.Folder.Name) : FolderName(item.Folder), null, null, false, 0)
                    { Contents = contents, FolderId = item.Folder.Id, Group = AppGroup.Programs };
            }).OfType<Row>()
            // Programs without an entry in Windows: the File Explorer and files pinned by hand.
            .Concat(_installed.Where(row => !known.Contains(row.Key) && Fits(row)))
            .OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    private static string FolderName(StartFolder folder) => folder.Id == StartCatalog.ToolsFolder ? Ui.Text("Windows-Tools") : folder.Name;

    private Row[] _shownRows = [];
    private bool _shownSearch;
    private System.Collections.ObjectModel.ObservableCollection<Row> _lines = [];
    private Row? _openFolder, _band;

    // A folder opens right below its own line, so the place of everything else stays clear.
    private void ShowFolder(Row folder, bool animate)
    {
        if (folder.Contents is not { } contents) return;
        bool closing = _openFolder is { } open && open.FolderId == folder.FolderId;
        int before = _openFolder is null ? -1 : LineOf(_openFolder), line = LineOf(folder);
        // Moving on within the same line only exchanges the contents.
        CloseFolder(animate && (closing || before != line));
        if (closing || line < 0) return;
        _openFolder = folder;
        _band = new Row("", folder.Name, null, null, false, 0, Cells: contents) { Band = true, FolderId = folder.FolderId };
        _lines.Insert(LineOf(folder) + 1, _band);
        PaintFolders();
        Results.UpdateLayout();
        if (Results.ItemContainerGenerator.ContainerFromItem(_band) is not ListBoxItem)
        {
            // Below the visible part the line does not exist yet.
            Results.ScrollIntoView(_band);
            Results.UpdateLayout();
        }
        if (Results.ItemContainerGenerator.ContainerFromItem(_band) is not ListBoxItem container || FluidScroll.Viewer(Results) is not { } viewer) return;
        var band = _band;
        double height = container.ActualHeight, from = viewer.VerticalOffset, shift = Hidden(viewer, container, height);
        if (!animate || !Moves || before == line)
        {
            if (shift > 0) FluidScroll.To(viewer, from + shift);
            return;
        }
        // The list follows while the folder grows, as one movement.
        var grow = Motion.Curve(0, height, 240);
        if (shift > 0)
            grow.CurrentTimeInvalidated += (_, _) =>
            {
                if (_band == band) viewer.ScrollToVerticalOffset(from + shift * Math.Clamp(container.ActualHeight / height, 0, 1));
            };
        grow.Completed += (_, _) =>
        {
            if (_band == band && shift > 0) viewer.ScrollToVerticalOffset(from + shift);
        };
        container.BeginAnimation(HeightProperty, grow);
        container.BeginAnimation(OpacityProperty, Motion.Curve(0, 1, 260));
    }

    // How far the list has to move for the whole folder. Its own tile must not leave at the top.
    private static double Hidden(ScrollViewer viewer, ListBoxItem band, double height)
    {
        if (!viewer.IsAncestorOf(band)) return 0;
        double top = band.TranslatePoint(new Point(), viewer).Y;
        // The lower edge of the list fades out.
        return Math.Max(0, Math.Min(top + height + 60 - viewer.ViewportHeight, top - 104));
    }

    private int LineOf(Row folder) => _lines.ToList().FindIndex(row => !row.Band && row.Cells?.Any(cell => cell.FolderId is not null && cell.FolderId == folder.FolderId) == true);

    private static bool Moves => FluidScroll.Animate && SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;

    private bool CloseFolder(bool animate)
    {
        if (_band is not { } band) return false;
        (_openFolder, _band) = (null, null);
        PaintFolders();
        if (!animate || !Moves || Results.ItemContainerGenerator.ContainerFromItem(band) is not ListBoxItem container)
        {
            _lines.Remove(band);
            return true;
        }
        container.IsHitTestVisible = false;
        var shrink = new System.Windows.Media.Animation.DoubleAnimation(container.ActualHeight, 0, TimeSpan.FromMilliseconds(170))
            { EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut } };
        var lines = _lines;
        shrink.Completed += (_, _) =>
        {
            lines.Remove(band);
            // The list uses the container again for another line.
            container.BeginAnimation(HeightProperty, null);
            container.BeginAnimation(OpacityProperty, null);
            container.ClearValue(IsHitTestVisibleProperty);
        };
        container.BeginAnimation(HeightProperty, shrink);
        container.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(120)));
        return true;
    }

    private void PaintFolders()
    {
        foreach (var face in Faces(Results)) face.Open = _openFolder is { } open && face.DataContext is Row row && row.FolderId == open.FolderId;

        static IEnumerable<FolderFace> Faces(DependencyObject root)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is FolderFace face) yield return face;
                else foreach (var inner in Faces(child)) yield return inner;
            }
        }
    }

    // At rest the arrow keys have a target that is not shown, so Enter must not launch it.
    private bool Searching => !string.IsNullOrWhiteSpace(Query.Text);
    private bool Filtered => PinnedOnly.IsChecked == true || _group is not null;

    // Only filters with something in them, in a fixed order. What is hidden shows up after asking for it.
    private void PaintGroups()
    {
        var present = Enum.GetValues<AppGroup>().Where(group => group != AppGroup.Programs && (group != AppGroup.Hidden || _group == group) && _installed.Any(row => row.Group == group && (!row.Quiet || group == AppGroup.Hidden))).ToArray();
        if (_group is { } current && !present.Contains(current)) _group = null;
        if (!Groups.Children.OfType<System.Windows.Controls.Primitives.ToggleButton>().Select(chip => (AppGroup)chip.Tag).SequenceEqual(present))
        {
            Groups.Children.Clear();
            foreach (var group in present)
            {
                var chip = new System.Windows.Controls.Primitives.ToggleButton { Tag = group, Style = (Style)FindResource("StartSegment") };
                chip.Click += (_, _) => Choose(group);
                Groups.Children.Add(chip);
            }
        }
        foreach (var chip in Groups.Children.OfType<System.Windows.Controls.Primitives.ToggleButton>())
        {
            string name = Ui.Text((AppGroup)chip.Tag switch
            {
                AppGroup.Games => "Spiele", AppGroup.Tools => "Windows-Tools", _ => "Ausgeblendet"
            });
            if (chip.Content is SoftText label && label.Text == name) continue;
            chip.Content = new SoftText { Style = null, Text = name };
            AutomationProperties.SetName(chip, name);
        }
    }

    private void ShowTarget() => Results.Tag = Searching || _menuAnchor is ListBoxItem ? "active" : null;

    private void EveryAppClicked(object sender, RoutedEventArgs e) => Choose(null);

    private void Choose(AppGroup? group)
    {
        _group = group;
        PinnedOnly.IsChecked = false;
        PaintGroups();
        FilterChanged(this, new RoutedEventArgs());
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
        if (SystemParameters.HighContrast || height < 120)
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
                new(Colors.Black, 1 - 72 / height), new(Color.FromArgb(bottom, 0, 0, 0), 1)]
        };
        mask.Freeze();
        content.OpacityMask = mask;

        static byte Edge(double hidden) => (byte)(255 * (1 - Math.Clamp(hidden / 24, 0, 1)));
    }

    private void MoreClicked(object sender, RoutedEventArgs e)
    {
        bool toggling = _menuAnchor == MoreButton;
        CloseSessionMenu();
        if (toggling) return;
        if (_installed.Any(row => row.Group == AppGroup.Hidden))
            AddMenuRow("Ausgeblendete Apps", "IconHide", () => { DismissFlyout(); Query.Clear(); Choose(AppGroup.Hidden); });
        AddMenuRow("Launcher-Einstellungen", "IconSettings", () => { DismissFlyout(); PreferencesRequested?.Invoke(); });
        AddMenuRow("Aktualisieren", "IconRefresh", () => { DismissFlyout(); RefreshRequested?.Invoke(); });
        OpenFlyout(MoreButton, HorizontalAlignment.Right, near: true);
    }

    private void CellClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: Row row }) return;
        if (row.Contents is not null) ShowFolder(row, animate: true);
        else if (!Open(row)) Message("Diese App ist im aktuellen Windows-Katalog nicht verfügbar.");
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

    private void PowerClicked(object sender, RoutedEventArgs e)
    {
        bool toggling = _menuAnchor == PowerButton;
        CloseSessionMenu();
        if (toggling) return;
        // The order of the first menu of the bar.
        foreach (var item in new[] { SessionAction.Sleep, SessionAction.Hibernate, SessionAction.Restart, SessionAction.ShutDown, SessionAction.Lock, SessionAction.SignOut }.Where(_available))
            AddMenuRow(Label(item), Glyph(item), () => { if (item is SessionAction.Restart or SessionAction.ShutDown or SessionAction.SignOut) AskFirst(item); else _ = Execute(item); });
        OpenFlyout(PowerButton, HorizontalAlignment.Right, near: true);
    }

    internal static string Glyph(SessionAction action) => action switch
    {
        SessionAction.Sleep => "IconFocus",
        SessionAction.Hibernate => "StartIconHibernate",
        SessionAction.Lock => "StartIconLock",
        SessionAction.SignOut => "IconSignOut",
        SessionAction.Restart => "IconRefresh",
        _ => "IconPower"
    };

    internal static string Question(SessionAction action) => Ui.Text(action switch
    {
        SessionAction.Restart => "PC jetzt neu starten?", SessionAction.ShutDown => "PC jetzt herunterfahren?", _ => "Jetzt abmelden?"
    });

    internal static string Warning(bool open) => Ui.Text(open ? "Speichere vorher, woran du gerade arbeitest. Diese Programme werden geschlossen:"
        : "Speichere vorher, woran du gerade arbeitest.");

    // Everything that closes programs asks first, like the menu of the bar does.
    private void AskFirst(SessionAction action)
    {
        CloseSessionMenu();
        var open = OpenPictures();
        var card = QuestionCard.Build(QuestionCard.Emblem(Glyph(action)), Question(action), Warning(open.Length > 0), Ui.Text(Label(action)),
            () => _ = Execute(action), () => DismissFlyout(), 304, open);
        card.Margin = new Thickness(18);
        SessionContent.Children.Add(card);
        OpenFlyout(PowerButton, HorizontalAlignment.Right, near: true);
    }

    private void AddMenuRow(string title, string glyph, Action run)
    {
        var button = new Button { Height = 28, FontSize = 13, Padding = new(10, 0, 10, 0) };
        var row = new DockPanel();
        var icon = new System.Windows.Shapes.Path { Style = (Style)FindResource("InterfaceGlyph"), Data = (Geometry)FindResource(glyph),
            Width = 16, Height = 16, Margin = new(0, 0, 12, 0) };
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        row.Children.Add(new SoftText { Text = Ui.Text(title), VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis });
        button.Content = row;
        AutomationProperties.SetName(button, Ui.Text(title));
        button.SetResourceReference(StyleProperty, "MenuRow");
        button.Click += (_, _) => run();
        SessionContent.Children.Add(button);
    }

    private void OpenFlyout(FrameworkElement anchor, HorizontalAlignment alignment, bool near = false)
    {
        if (SessionContent.Children.Count == 0) return;
        _menuAnchor = anchor;
        SessionView.HorizontalAlignment = alignment;
        SessionView.Width = SessionContent.Children[0] is Button ? 236 : 350;
        double left = 0, right = 0, bottom = 0;
        if (near && IsVisible && LauncherLayout.ActualHeight > 0)
        {
            SessionContent.Measure(new Size(SessionView.Width - 10, double.PositiveInfinity));
            var origin = anchor.TranslatePoint(new Point(), LauncherLayout);
            double menu = SessionContent.DesiredSize.Height + 10;
            double top = origin.Y >= menu + 4 ? origin.Y - menu - 4 : origin.Y + anchor.ActualHeight + 4;
            bottom = Math.Max(0, LauncherLayout.ActualHeight - top - menu);
            if (alignment == HorizontalAlignment.Right && anchor is Button) right = Math.Max(0, LauncherLayout.ActualWidth - origin.X - anchor.ActualWidth);
            else if (alignment == HorizontalAlignment.Left)
                left = Math.Clamp(origin.X + (anchor.ActualWidth - SessionView.Width) / 2, 0,
                    Math.Max(0, LauncherLayout.ActualWidth - SessionView.Width));
        }
        SessionView.Margin = new Thickness(left, 0, right, bottom);
        ShowTarget();
        SessionView.Visibility = Visibility.Visible;
        if (FluidScroll.Animate && Equals(FindResource("InterfaceMotion"), "animate"))
            SessionView.BeginAnimation(OpacityProperty, Motion.Curve(.6, 1, 105));
        SessionContent.Children.OfType<Button>().FirstOrDefault()?.Focus();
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
        if (_menuAnchor is not { } anchor) return !Searching && CloseFolder(animate: true);
        CloseSessionMenu();
        anchor.Focus();
        return true;
    }

    internal static string Label(SessionAction action) => action switch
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
            ItemsControl.ContainerFromElement(Results, source) is ListBoxItem { DataContext: Row { Frame: false } row } anchor)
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
        if (row.Contents is { } contents)
        {
            AddMenuRow("Ordner ausblenden", "IconHide", () => Hide(row.Name, contents.Select(app => app.Key).ToArray(), hide: true));
            OpenFlyout(anchor, HorizontalAlignment.Left, near: true);
            return;
        }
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
        // A pin is the opposite wish. It has to go first.
        else if (row.Group == AppGroup.Hidden)
            AddMenuRow("Wieder anzeigen", "IconPlus", () => Hide(row.Name, _hidden.Where(key => _catalog.First(app => app.Key == row.Key).Answers(key)).ToArray(), hide: false));
        else if (!startPinned && !row.Quiet && _kinds.ContainsKey(row.Key))
            AddMenuRow("App ausblenden", "IconHide", () => Hide(row.Name, [row.Key], hide: true));
        if (SessionContent.Children.Count > 0) OpenFlyout(anchor,
            anchor is ListBoxItem ? HorizontalAlignment.Right : HorizontalAlignment.Left, near: true);
    }

    private void Hide(string name, string[] keys, bool hide)
    {
        CloseSessionMenu();
        HideRequested?.Invoke(keys, hide);
        Message(Ui.Format(hide ? "{0} ist ausgeblendet." : "{0} ist wieder da.", name));
    }

    private void ClearContext()
    {
        if (_context is not null) CloseSessionMenu();
    }

    private void ResultClicked(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source ||
            ItemsControl.ContainerFromElement(Results, source) is not ListBoxItem { DataContext: Row { Frame: false } row }) return;
        Results.SelectedItem = row;
        e.Handled = true;
        OpenSelection();
    }

    private void SearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && !Searching)
        {
            Results.UpdateLayout();
            e.Handled = FirstCell(Results)?.Focus() == true;
        }
        else if (e.Key == Key.Down && Results.SelectedItem is { } selection)
        {
            Results.ScrollIntoView(selection);
            Results.UpdateLayout();
            (Results.ItemContainerGenerator.ContainerFromItem(selection) as ListBoxItem)?.Focus();
            e.Handled = true;
        }
        else if (Searching || e.Key != Key.Enter)
            ResultsKey(sender, e);
    }

    private void Step(Button cell, Key key)
    {
        // Every line of the panel from top to bottom: pins, suggestions, all apps.
        var lines = new List<(ItemsControl? Section, Row? Line, int First, int Count)>();
        foreach (var section in new[] { PinnedApps, Suggestions })
            if (section.IsVisible)
                for (int first = 0; first < section.Items.Count; first += Columns)
                    lines.Add((section, null, first, Math.Min(Columns, section.Items.Count - first)));
        foreach (var row in Results.Items.OfType<Row>().Where(row => row.Cells is not null))
            for (int first = 0; first < row.Cells!.Length; first += Columns)
                lines.Add((null, row, first, Math.Min(Columns, row.Cells.Length - first)));
        if (ItemsControl.ItemsControlFromItemContainer(VisualTreeHelper.GetParent(cell)) is not { } owner) return;
        int index = owner.Items.IndexOf(cell.DataContext);
        int line = lines.FindIndex(item => (item.Section is { } section ? section == owner : ReferenceEquals(item.Line, owner.DataContext))
            && index >= item.First && index < item.First + item.Count);
        if (line < 0) return;
        int column = index - lines[line].First;
        if (key == Key.Up && line == 0) { Query.Focus(); return; }
        (line, column) = key switch
        {
            Key.Left when column == 0 => (line - 1, Columns),
            Key.Left => (line, column - 1),
            Key.Right when column + 1 == lines[line].Count => (line + 1, 0),
            Key.Right => (line, column + 1),
            Key.Up => (line - 1, column),
            _ => (line + 1, column)
        };
        if (line < 0 || line >= lines.Count) return;
        var target = lines[line];
        column = Math.Min(column, target.Count - 1);
        ItemsControl? holder = target.Section;
        if (holder is null)
        {
            Results.ScrollIntoView(target.Line);
            Results.UpdateLayout();
            holder = Results.ItemContainerGenerator.ContainerFromItem(target.Line) is ListBoxItem container ? Line(container) : null;
        }
        if (holder?.ItemContainerGenerator.ContainerFromIndex(target.First + column) is not { } found || FirstCell(found) is not { } next) return;
        next.Focus();
        next.BringIntoView();

        static ItemsControl? Line(DependencyObject root)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is ItemsControl { Name: "Line" } line || (line = Line(child)!) is not null) return line;
            }
            return null;
        }
    }

    private static Button? FirstCell(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Button { DataContext: Row { Frame: false }, IsVisible: true } cell || (cell = FirstCell(child)!) is not null) return cell;
        }
        return null;
    }

    private void ResultsKey(object sender, KeyEventArgs e)
    {
        // The list only knows lines. Inside the grid the arrow keys go from app to app.
        if (Keyboard.FocusedElement is Button { DataContext: Row { Frame: false } } cell && Results.IsAncestorOf(cell))
        {
            if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down)) return;
            e.Handled = true;
            Step(cell, e.Key);
            return;
        }
        if ((e.Key == Key.Apps || e.Key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift)
            && Results.SelectedItem is Row { Frame: false } row)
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
        if (Results.SelectedItem is Row { Frame: false } row) Open(row);
    }

    private bool Open(Row row)
    {
        // A running program comes to the front. Another copy stays available through its menu.
        if (row.CanLaunch && _windows.TryGetValue(row.Key, out var open) && open.Length > 0)
        {
            WindowAction?.Invoke(open.OrderByDescending(window => window.Active).ThenBy(window => window.Minimized).First(), false);
            return true;
        }
        if (!row.CanLaunch && _windows.TryGetValue(row.Key, out var windows))
        {
            if (windows.Length == 1)
            {
                WindowAction?.Invoke(windows[0], false);
                return true;
            }
            Group.ItemsSource = windows.OrderByDescending(window => window.Active).ThenBy(window => window.Minimized);
            Group.Visibility = Visibility.Visible;
            Results.Visibility = Visibility.Collapsed;
            Group.SelectedIndex = 0;
            Group.Focus();
        }
        else if (row.CanLaunch)
            LaunchProgram?.Invoke(row.Key);
        else return false;
        return true;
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
        if (!image.IsLoaded || _icons is null) return;
        var fallback = (image.Parent as Grid)?.Children.OfType<System.Windows.Shapes.Path>().FirstOrDefault();
        if (image.DataContext is not Row { Frame: false, Contents: null } row || !row.CanLaunch && row.Executable is null)
        {
            image.Source = null;
            if (fallback is not null) fallback.Visibility = image.DataContext is Row { Frame: false, Contents: null } ? Visibility.Visible : Visibility.Hidden;
            return;
        }
        var picture = _icons.Small(row.CanLaunch ? row.Key : row.Executable!, row.Executable);
        bool late = !picture.IsCompleted;
        // The place stays empty for the moment. A stand-in that is exchanged at once only flickers.
        if (late)
        {
            image.Source = null;
            if (fallback is not null) fallback.Visibility = Visibility.Hidden;
        }
        var icon = await picture;
        if (!ReferenceEquals(image.DataContext, row)) return;
        image.Source = icon;
        if (fallback is not null) fallback.Visibility = icon is null ? Visibility.Visible : Visibility.Hidden;
        if (late && Moves) image.BeginAnimation(OpacityProperty, Motion.Curve(0, 1, 140));
    }

    private void FolderReady(object sender, RoutedEventArgs e) => _ = FillFolder((FolderFace)sender);
    private void FolderDataChanged(object sender, DependencyPropertyChangedEventArgs e) => _ = FillFolder((FolderFace)sender);

    private async Task FillFolder(FolderFace face)
    {
        if (!face.IsLoaded || _icons is null) return;
        if (face.DataContext is not Row { Contents: { } contents } row)
        {
            face.Icons = null;
            return;
        }
        face.Open = _openFolder is { } open && open.FolderId == row.FolderId;
        var pictures = contents.Take(FolderFace.Places).Select(app => _icons.Small(app.Key, app.Executable)).ToArray();
        if (!pictures.All(picture => picture.IsCompleted)) face.Icons = [];
        var icons = await Task.WhenAll(pictures);
        if (ReferenceEquals(face.DataContext, row)) face.Icons = icons;
    }
}
