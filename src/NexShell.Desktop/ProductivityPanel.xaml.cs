
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using NexShell.Core;

namespace NexShell.Desktop;

public partial class ProductivityPanel : UserControl, IDisposable
{
    private sealed record Row(object Key, string Title, string Detail, Geometry Icon, ImageSource? Preview = null,
        string? TaskAction = null, bool Favorite = false)
    {
        public bool IsTask => TaskAction is not null;
        public override string ToString() => Title + " · " + Detail;
    }

    private readonly ProductivityWorkspace _work;
    private readonly Action _keyboard;
    private (bool Editing, int Count) _lastShape;
    private readonly Dictionary<string, ShelfFile> _files = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _preview;
    private ProductivityModule _module;
    private QuickNote? _note;
    private QuickTask? _task;
    private bool _changing;
    private bool _fixedClipboardSelection;
    private bool _taskDirty;
    private bool _newNotePending;
    private bool _focusNewNote;
    private int _taskFilter;
    private int _language = -1;
    private int _textScale;
    private Point? _dragStart;
    private Action? _confirmAction;

    internal ProductivityPanel(ProductivityWorkspace work, Action keyboard)
    {
        _work = work;
        _keyboard = keyboard;
        InitializeComponent();
        Resources["HeadingSize"] = 15d;
        Resources["DetailSize"] = 12d;
        _work.Changed += OnData;
        AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((_, e) =>
        {
            for (var node = e.OriginalSource as DependencyObject; node is not null && node != this;
                 node = node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node))
                if (node is TextBox) { _keyboard(); break; }
        }), handledEventsToo: true);
        Items.PreviewMouseLeftButtonDown += StartDrag;
        Items.PreviewMouseMove += DragRow;
        Items.PreviewMouseLeftButtonUp += (_, _) => _dragStart = null;
        Items.AddHandler(MouseLeftButtonUpEvent, new MouseButtonEventHandler(ClipboardRowClicked), handledEventsToo: true);
    }

    internal ProductivityModule Module => _module;
    internal bool Editing => _note is not null || _task is not null || _confirmAction is not null;
    internal bool ProtectOutsideDismiss => _taskDirty || _confirmAction is not null;
    internal int ShelfCount => _work.Shelf.Length;
    internal int Count => _module switch
    {
        ProductivityModule.Shelf => _work.Shelf.Length, ProductivityModule.Clipboard => _work.History.Length,
        ProductivityModule.Notes => _work.Notes.Length, _ => _work.Tasks.Length
    };
    internal event Action? BackRequested;
    internal event Action? ModuleChanged;
    internal void RequestLeave(Action close) => AfterDiscard(close);
    internal void FocusEntry() => Search.Focus();

    internal static string NameOf(ProductivityModule module) => module switch
    {
        ProductivityModule.Shelf => "Dateiablage", ProductivityModule.Clipboard => "Zwischenablage",
        ProductivityModule.Notes => "Notizen", _ => "Aufgaben"
    };

    internal static string GlyphFor(ProductivityModule module) => module switch
    {
        ProductivityModule.Shelf => "\uE8B7", ProductivityModule.Clipboard => "\uE77F",
        ProductivityModule.Notes => "\uE70B", _ => "\uE9D5"
    };

    internal bool Present(ProductivityModule module, bool create = false)
    {
        if (!_work.Enabled(module))
            return false;
        if (module != _module && _taskDirty)
        {
            AfterDiscard(() => { if (Present(module, create)) ModuleChanged?.Invoke(); });
            return false;
        }
        bool switching = module != _module || _language < 0;
        if (switching)
        {
            DismissConfirmation();
            _fixedClipboardSelection = false;
            _note = null;
            _task = null;
            _taskDirty = false;
            _newNotePending = false;
            _focusNewNote = false;
            _dragStart = null;
            CancelPreview();
            _files.Clear();
        }
        _module = module;
        _work.Open(module);
        _newNotePending |= create && module == ProductivityModule.Notes;
        if (switching)
        {
            _changing = true;
            Search.Clear();
            _changing = false;
            Feedback.Text = "";
        }
        RefreshChrome();
        ShowModule();
        return true;
    }

    internal void RefreshAppearance(int scale)
    {
        if (_textScale != scale)
        {
            _textScale = scale;
            FontSize = 14 * scale / 100d;
            Resources["SecondaryTextSize"] = 13 * scale / 100d;
            Resources["HeadingSize"] = 15 * scale / 100d;
            Resources["DetailSize"] = 12 * scale / 100d;
        }
        if (_language != Ui.Revision)
        {
            RefreshChrome();
            if (_note is null && !_taskDirty)
                RefreshRows();
        }
    }

    private void RefreshChrome()
    {
        _language = Ui.Revision;
        AutomationProperties.SetName(Search, Ui.Text("Einträge suchen"));
        AutomationProperties.SetName(Items, Ui.Text(NameOf(_module)));
        ListTools.Children.Clear();
        if (_module == ProductivityModule.Notes)
            ListTools.Children.Add(Tool("Neue Notiz", () => { _newNotePending = true; ShowModule(); }));
        else if (_module == ProductivityModule.Tasks)
            ListTools.Children.Add(Tool("Neue Aufgabe", () => AfterDiscard(NewTask)));
        else if (_module != ProductivityModule.Shelf)
            ListTools.Children.Add(Button("Liste leeren", Clear));
        else
        {
            ListTools.Children.Add(Tool("Dateien auswählen", PickFiles));
            ListTools.Children.Add(Button("Liste leeren", Clear));
        }
        StyleModuleLayout();
    }

    // The Island header already names the module; this row only carries search and actions.
    private bool Searchable => _module != ProductivityModule.Shelf && Count > 0;

    private Button Tool(string label, Action action) => Searchable ? IconButton(label, "IconPlus", action)
        : IslandParts.Button(null, Ui.Text(label), action, "IconPlus");

    private bool _searchable;

    private void StyleModuleLayout()
    {
        bool shelf = _module == ProductivityModule.Shelf;
        bool noteEditor = _module == ProductivityModule.Notes && _note is not null;
        bool checklist = _module == ProductivityModule.Tasks && _task is null;
        bool stacked = shelf || checklist;
        bool empty = Count == 0 && !shelf && _note is null && _task is null;
        ListWidth.Width = stacked || noteEditor || empty ? new GridLength(0) : new GridLength(3, GridUnitType.Star);
        PickerRow.Height = checklist && _work.Tasks.Length > 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
        DetailRow.Height = checklist && _work.Tasks.Length > 0 ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        Picker.Visibility = noteEditor || empty || shelf && _work.Shelf.Length == 0 || checklist && _work.Tasks.Length == 0
            ? Visibility.Collapsed : Visibility.Visible;
        Picker.Margin = stacked ? new Thickness(0, 0, 0, 8) : new Thickness(0, 0, 12, 0);
        if (_searchable != Searchable)
        {
            _searchable = Searchable;
            RefreshChrome();
            return;
        }
        SearchRow.Visibility = Searchable ? Visibility.Visible : Visibility.Collapsed;
        DockPanel.SetDock(ListTools, Searchable ? Dock.Right : Dock.Left);
        ListTools.Margin = new Thickness(Searchable ? 8 : 0, 0, 0, 0);
        Header.Visibility = noteEditor || empty && _module == ProductivityModule.Clipboard ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetColumnSpan(Picker, stacked ? 2 : 1);
        Grid.SetRowSpan(Picker, stacked ? 1 : 2);
        Grid.SetRow(DetailFrame, stacked ? 1 : 0);
        Grid.SetRowSpan(DetailFrame, stacked ? 1 : 2);
        Grid.SetColumn(DetailFrame, stacked || empty ? 0 : 1);
        Grid.SetColumnSpan(DetailFrame, stacked || empty ? 2 : 1);
        Items.MaxHeight = shelf ? 86 : double.PositiveInfinity;
        Items.Tag = shelf ? "Shelf" : null;
        if (shelf && ListTools.Children.Count == 2)
            ListTools.Children[1].Visibility = _work.Shelf.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ScrollViewer.SetHorizontalScrollBarVisibility(Items, ScrollBarVisibility.Disabled);
        ScrollViewer.SetCanContentScroll(Items, !shelf);
        if (shelf) Items.ItemsPanel = (ItemsPanelTemplate)FindResource("ShelfItems");
        else Items.ClearValue(ItemsControl.ItemsPanelProperty);
    }

    private void ShowModule()
    {
        if (!_work.Ready(_module))
        {
            RefreshRows(paint: false);
            Details.Children.Clear();
            Text("Lokale Daten werden geladen …");
            return;
        }
        if (_module == ProductivityModule.Shelf)
            _ = LoadShelf();
        if (_newNotePending)
        {
            _newNotePending = false;
            NewNote();
            return;
        }
        RefreshRows();
    }

    private void OnData(ProductivityModule module)
    {
        if (_module != module)
            return;
        if (module == ProductivityModule.Shelf)
        {
            foreach (var path in _files.Keys.Where(path => !_work.Shelf.Contains(path, StringComparer.OrdinalIgnoreCase)).ToArray())
                _files.Remove(path);
            _ = LoadShelf();
        }
        if (_newNotePending && _work.Ready(module))
        {
            ShowModule();
            return;
        }
        RefreshRows(paint: _note is null && !_taskDirty);
    }

    private async Task LoadShelf()
    {
        CancelPreview();
        _preview = new CancellationTokenSource();
        var token = _preview.Token;
        var paths = _work.Shelf;
        bool previews = _work.Options.ShelfPreviews;
        try
        {
            // Metadata and previews are limited to the bounded shelf and are discarded when the panel closes.
            var result = await Task.Run(() => paths.Select(path => ShelfFiles.Inspect(path, previews, token)).ToArray(), token);
            if (token.IsCancellationRequested)
                return;
            _files.Clear();
            foreach (var file in result) _files.Add(file.Path, file);
            RefreshRows();
        }
        catch (OperationCanceledException) { }
    }

    private void CancelPreview()
    {
        _preview?.Cancel();
        _preview?.Dispose();
        _preview = null;
    }

    private void SearchChanged(object sender, TextChangedEventArgs e)
    {
        if (!_changing && Details is not null)
            RefreshRows(paint: _note is null && !_taskDirty);
    }

    private void RefreshRows(bool paint = true)
    {
        var selected = _module switch
        {
            ProductivityModule.Notes when _note is not null => _note.Id,
            ProductivityModule.Tasks when _task is not null => _task.Id,
            _ => (Items.SelectedItem as Row)?.Key
        };
        IEnumerable<Row> rows = _module switch
        {
            ProductivityModule.Shelf => _work.Shelf.Select(ShelfRow),
            ProductivityModule.Clipboard => _work.History.Select(ClipRow),
            ProductivityModule.Notes => _work.Notes.OrderByDescending(item => item.Favorite).ThenByDescending(item => item.Updated).Select(NoteRow),
            _ => _work.Tasks.Where(item => _taskFilter == 0 || item.Done == (_taskFilter == 2))
                .OrderBy(item => item.Done).ThenByDescending(item => item.Priority)
                .ThenBy(item => item.Due ?? DateOnly.MaxValue).ThenByDescending(item => item.Created).Select(TaskRow)
        };
        var query = Search.Text.Trim();
        var matches = rows.Where(row => ClipboardHistory.Match(row.Title, query) || ClipboardHistory.Match(row.Detail, query)
            || FullTextMatches(row.Key, query)).ToArray();
        _changing = true;
        Items.ItemsSource = matches;
        Items.SelectedItem = _module == ProductivityModule.Clipboard && !_fixedClipboardSelection
            ? matches.FirstOrDefault() : matches.FirstOrDefault(row => Equals(row.Key, selected));
        _changing = false;
        if (paint) Paint();
    }

    private bool FullTextMatches(object key, string query) => key is Guid id && (_module switch
    {
        ProductivityModule.Notes => ClipboardHistory.Match(_work.Notes.FirstOrDefault(note => note.Id == id)?.Text, query),
        ProductivityModule.Clipboard => ClipboardHistory.Match(_work.History.FirstOrDefault(item => item.Id == id)?.Text, query),
        ProductivityModule.Tasks => ClipboardHistory.Match(_work.Tasks.FirstOrDefault(item => item.Id == id)?.Details, query),
        _ => false
    });

    private Row ShelfRow(string path)
    {
        var file = _files.GetValueOrDefault(path);
        string info = file switch
        {
            null => Ui.Text("Datei wird geprüft …"),
            { Available: false } => Ui.Text("Quelle nicht verfügbar"),
            { Folder: true } => Ui.Text("Ordner"),
            _ => (Path.GetExtension(path).Length > 1 ? Path.GetExtension(path)[1..].ToUpperInvariant() : Ui.Text("Datei"))
                + " · " + Size(file.Bytes ?? 0)
        };
        return new(path, Path.GetFileName(path), info, IslandParts.Icon(file is { Folder: true } ? "IconFolder" : "IconNote"), file?.Image);
    }

    private static Row ClipRow(ClipboardItem clip) => new(clip.Id,
        clip.Text is { } text ? FirstLine(text) : Ui.Text("Bild"),
        clip.CopiedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)
        + (clip.Pixels is null ? "" : " · " + Size(clip.Pixels.Length)), IslandParts.Icon("IconClipboard"), Favorite: clip.Favorite);

    private static Row NoteRow(QuickNote note) => new(note.Id,
        string.IsNullOrWhiteSpace(note.Title) ? note.Text.Length == 0 ? Ui.Text("Notiz ohne Titel") : FirstLine(note.Text) : note.Title,
        note.Updated.ToLocalTime().ToString("g", CultureInfo.CurrentCulture), IslandParts.Icon("IconNote"), Favorite: note.Favorite);

    private static Row TaskRow(QuickTask task)
    {
        string state = task switch
        {
            { Done: true } => "Erledigt",
            { Dismissed: false, RemindAt: { } at } when at <= DateTimeOffset.UtcNow => "Erinnerung fällig",
            { Due: { } due } when due < DateOnly.FromDateTime(DateTime.Today) => "Überfällig",
            { Priority: TaskPriority.High } => "Hohe Priorität",
            _ => "Offen"
        };
        return new(task.Id, task.Title, Ui.Text(state)
            + (task.Due is { } date ? " · " + date.ToString("d", CultureInfo.CurrentCulture) : ""),
            task.Done ? IslandParts.CircleDone : IslandParts.Circle, TaskAction: Ui.Text(task.Done ? "Wieder öffnen" : "Als erledigt markieren"));
    }

    private void TaskMarkClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Row { Key: Guid id } } && _work.Tasks.FirstOrDefault(task => task.Id == id) is { } task)
            AfterDiscard(() => _work.SaveTask(task with { Done = !task.Done }));
    }

    private static string FirstLine(string value, int maxLength = 90)
    {
        int limit = Math.Min(maxLength, value.Length);
        int newline = value.AsSpan(0, limit).IndexOfAny('\r', '\n');
        return (newline < 0 ? value[..limit] : value[..newline]) + (value.Length > limit || newline >= 0 ? "…" : "");
    }

    private static string Size(long bytes) => bytes < 1024 ? Ui.Format("{0} B", bytes)
        : bytes < 1024 * 1024 ? Ui.Format("{0:0.#} KiB", bytes / 1024d) : Ui.Format("{0:0.#} MiB", bytes / (1024d * 1024d));

    private void SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_changing || !ReferenceEquals(e.Source, Items))
            return;
        var selection = Items.SelectedItem;
        if (_module == ProductivityModule.Clipboard) _fixedClipboardSelection = selection is not null;
        if (_taskDirty)
        {
            SetSelection(Items.Items.Cast<Row>().FirstOrDefault(row => Equals(row.Key, _task?.Id)));
            AfterDiscard(() => { SetSelection(selection); LoadSelection(); });
            return;
        }
        LoadSelection();
    }

    private void SetSelection(object? selection)
    {
        _changing = true;
        Items.SelectedItem = selection;
        _changing = false;
    }

    private void LoadSelection()
    {
        _note = null;
        _task = null;
        Paint();
    }

    private void Paint()
    {
        Details.Children.Clear();
        if (_work.Unavailable(_module))
            Text("Lokale Daten sind beschädigt oder nicht lesbar. In den Einstellungen können sie ausdrücklich gelöscht werden.");
        if (!_work.Ready(_module))
        {
            Text("Lokale Daten werden geladen …");
            return;
        }
        if (_module == ProductivityModule.Tasks) TaskSummary();
        var row = Items.SelectedItem as Row;
        switch (_module)
        {
            case ProductivityModule.Shelf: PaintShelf(row); break;
            case ProductivityModule.Clipboard: PaintClipboard(row); break;
            case ProductivityModule.Notes: PaintNote(row); break;
            case ProductivityModule.Tasks: PaintTask(row); break;
        }
        StyleModuleLayout();
        if (_lastShape != (Editing, Count))
        {
            _lastShape = (Editing, Count);
            ModuleChanged?.Invoke();
        }
    }

    private void PaintShelf(Row? row)
    {
        Text(Ui.Format("{0} von {1} Einträgen", _work.Shelf.Length, _work.Options.ShelfLimit), translated: true);
        if (row?.Key is not string path)
        {
            Text(_work.Options.ShelfDrop ? "Dateien oder Ordner hier ablegen."
                : "Dateidrops auf die Notch sind ausgeschaltet. Du kannst Dateien über die Schaltfläche auswählen.");
            return;
        }
        TitleText(row.Title);
        Text(row.Detail, translated: true);
        if (_files.GetValueOrDefault(path) is { } file)
        {
            Image(file.Image);
            if (file.Available) AddButton("Speicherort öffnen", () => _ = OpenLocation(path));
        }
        AddButton("Dateipfad kopieren", () => Copy(path));
        AddButton("Entfernen", () => _work.RemoveFile(path));
        AddButton("Verfügbarkeit prüfen", () => _ = LoadShelf());
    }

    private void PickFiles()
    {
        var picker = new OpenFileDialog { Multiselect = true, CheckFileExists = true, Title = Ui.Text("Dateien auswählen") };
        if (picker.ShowDialog(Window.GetWindow(this)) == true)
            Feedback.Text = Ui.Format("{0} hinzugefügt", _work.AddFiles(picker.FileNames.Where(ShelfFiles.LocalDrive).ToArray()));
    }

    private async Task OpenLocation(string path)
    {
        try
        {
            var fresh = await Task.Run(() => ShelfFiles.Inspect(path, false, CancellationToken.None));
            if (IsVisible && fresh.Available)
                ShelfFiles.ShowLocation(fresh);
            else
                Feedback.Text = Ui.Text("Quelle nicht verfügbar");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Feedback.Text = Ui.Text("Speicherort konnte nicht geöffnet werden.");
        }
    }

    private void StartDrag(object sender, MouseButtonEventArgs e)
    {
        _dragStart = _module == ProductivityModule.Shelf
            && ItemsControl.ContainerFromElement(Items, e.OriginalSource as DependencyObject) is ListBoxItem ? e.GetPosition(Items) : null;
    }

    private async void DragRow(object sender, MouseEventArgs e)
    {
        if (_dragStart is not Point start || e.LeftButton != MouseButtonState.Pressed)
            return;
        Point now = e.GetPosition(Items);
        if (Math.Abs(now.X - start.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(now.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;
        _dragStart = null;
        if (Items.SelectedItem is Row { Key: string path } && _files.GetValueOrDefault(path) is { Available: true })
        {
            var file = await Task.Run(() => ShelfFiles.Inspect(path, false, CancellationToken.None));
            if (IsVisible && _module == ProductivityModule.Shelf && _work.Enabled(_module) && Mouse.LeftButton == MouseButtonState.Pressed)
            {
                if (file.Available)
                    System.Windows.DragDrop.DoDragDrop(Items, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy);
                else
                {
                    _files[path] = file;
                    RefreshRows();
                }
            }
        }
    }

    private void PaintClipboard(Row? row)
    {
        if (_work.Options.ClipboardPaused) Text("Der Verlauf ist pausiert.");
        if (row?.Key is not Guid id || _work.History.FirstOrDefault(item => item.Id == id) is not { } clip)
        {
            Text(_work.History.Length == 0 ? "Noch keine unterstützten Inhalte im Verlauf." : "Klicke auf einen Eintrag, um ihn erneut zu kopieren.");
            return;
        }
        if (clip.Text is { } text)
        {
            var preview = new SoftText
            {
                Text = FirstLine(text, 128),
                TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
                MaxHeight = 42, Margin = new Thickness(0, 0, 0, 6)
            };
            Details.Children.Add(preview);
        }
        else if (clip.Pixels is { } pixels && ShelfFiles.ClipboardPreview(pixels) is { } image)
            Details.Children.Add(new Image { Source = image, MaxHeight = 54, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 5) });
        AddButton("In Zwischenablage kopieren", () => Copy(clip.Text, clip.Pixels));
        AddButton(clip.Favorite ? "Favorit entfernen" : "Als Favorit markieren", () => _work.ToggleClipboardFavorite(id));
        AddButton("Entfernen", () => _work.RemoveClipboard(id));
    }

    private void ClipboardRowClicked(object sender, MouseButtonEventArgs e)
    {
        if (_module == ProductivityModule.Clipboard && e.OriginalSource is DependencyObject origin
            && ItemsControl.ContainerFromElement(Items, origin) is ListBoxItem { DataContext: Row { Key: Guid id } }
            && _work.History.FirstOrDefault(item => item.Id == id) is { } clip)
            Copy(clip.Text, clip.Pixels);
    }

    private void NewNote()
    {
        _keyboard();
        // An empty note is used first instead of piling up another one.
        if (_work.Notes.FirstOrDefault(item => string.IsNullOrWhiteSpace(item.Title) && string.IsNullOrWhiteSpace(item.Text)) is { } blank)
        {
            _note = blank;
            _focusNewNote = true;
            RefreshRows();
            return;
        }
        if (_work.Notes.Length >= QuickNote.Limit)
        {
            Feedback.Text = Ui.Text("Das Limit für Notizen wurde erreicht.");
            return;
        }
        _note = QuickNote.New(DateTimeOffset.UtcNow);
        _work.SaveNote(_note);
        _focusNewNote = true;
        RefreshRows();
    }

    private void PaintNote(Row? row)
    {
        _note ??= row?.Key is Guid id ? _work.Notes.FirstOrDefault(item => item.Id == id) : null;
        if (_note is not { } note)
        {
            Text("Erstelle eine Notiz oder wähle eine zum Bearbeiten aus.");
            return;
        }
        var title = Edit("Titel (optional)", note.Title, 120);
        var body = Edit("Notiztext", note.Text, QuickNote.TextLimit, multiline: true);
        title.BorderThickness = body.BorderThickness = new Thickness(0, 0, 0, 1);
        title.Background = body.Background = Brushes.Transparent;
        body.MinHeight = 65;
        var tools = new WrapPanel { Margin = new Thickness(0, 1, 0, 5) };
        Details.Children.Add(tools);
        tools.Children.Add(IconButton("Zur Notizliste", "IconBack", () =>
        {
            SetSelection(null);
            LoadSelection();
        }));
        Text(Ui.Format("Erstellt {0:g} · bearbeitet {1:g}", note.Created.ToLocalTime(), note.Updated.ToLocalTime()), translated: true);
        void Save()
        {
            if (_note is null) return;
            _note = _note with { Title = title.Text, Text = body.Text, Updated = DateTimeOffset.UtcNow };
            _work.SaveNote(_note);
        }
        title.TextChanged += (_, _) => Save();
        body.TextChanged += (_, _) => Save();
        tools.Children.Add(IconButton(note.Favorite ? "Favorit entfernen" : "Als Favorit markieren", note.Favorite ? "IconStar" : "IconStar", () =>
        {
            _note = _note! with { Favorite = !_note!.Favorite };
            Save();
            RefreshRows();
        }));
        tools.Children.Add(IconButton("In Zwischenablage kopieren", "IconCopy", () => Copy(body.Text)));
        tools.Children.Add(IconButton("Als Text exportieren", "IconExport", () => ExportNote(body.Text)));
        tools.Children.Add(IconButton("Notiz löschen", "IconDelete", () => Confirm("Diese Notiz löschen?", () =>
        {
            if (_note?.Id == note.Id) _note = null;
            _work.RemoveNote(note.Id);
        })));
        if (_focusNewNote)
        {
            _focusNewNote = false;
            Dispatcher.BeginInvoke(() => title.Focus());
        }
    }

    private async void ExportNote(string contents)
    {
        var dialog = new SaveFileDialog { Filter = Ui.Text("Textdatei") + " (*.txt)|*.txt", FileName = "nexshell-note.txt" };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        try { await File.WriteAllTextAsync(dialog.FileName, contents); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Feedback.Text = Ui.Text("Die Notiz konnte nicht exportiert werden."); }
    }

    private void TaskSummary()
    {
        int completed = _work.Tasks.Count(item => item.Done);
        var summary = new SoftText { Text = Ui.Format("{0} von {1} erledigt", completed, _work.Tasks.Length) };
        summary.SetResourceReference(StyleProperty, "SecondaryText");
        Details.Children.Add(summary);
        if (_work.Tasks.Length > 0)
        {
            var progress = new ProgressBar { Height = 4, Margin = new Thickness(0, 4, 0, 3), Maximum = _work.Tasks.Length, Value = completed };
            progress.SetResourceReference(StyleProperty, "IslandWidgetProgress");
            AutomationProperties.SetName(progress, summary.Text);
            Details.Children.Add(progress);
        }
        var filters = new WrapPanel { Margin = new Thickness(0, 5, 0, 8) };
        string[] names = ["Alle Aufgaben", "Offen", "Erledigt"];
        for (int i = 0; i < names.Length; i++)
        {
            int filter = i;
            var button = new RadioButton
            {
                Content = Ui.Text(names[i]), IsChecked = filter == _taskFilter, GroupName = "TaskFilters",
                Margin = new Thickness(0, 0, 4, 0)
            };
            button.SetResourceReference(StyleProperty, "TaskFilter");
            button.Click += (_, _) =>
            {
                if (filter == _taskFilter) return;
                ((RadioButton)filters.Children[_taskFilter]).IsChecked = true;
                AfterDiscard(() =>
                {
                    _taskFilter = filter;
                    _task = null;
                    RefreshRows();
                });
            };
            filters.Children.Add(button);
        }
        Details.Children.Add(filters);
    }

    private void NewTask()
    {
        _keyboard();
        if (_work.Tasks.Length >= QuickTask.Limit)
        {
            Feedback.Text = Ui.Text("Das Limit für Aufgaben wurde erreicht.");
            return;
        }
        _task = new(Guid.NewGuid(), "", "", DateTimeOffset.UtcNow, false, TaskPriority.Normal, null,
            _work.Options.DefaultReminderMinutes == 0 ? null : DateTimeOffset.Now.AddMinutes(_work.Options.DefaultReminderMinutes), null, false);
        _changing = true;
        Items.SelectedIndex = -1;
        _changing = false;
        Paint();
        Details.Children.OfType<TextBox>().FirstOrDefault()?.Focus();
    }

    private void PaintTask(Row? row)
    {
        var existing = row?.Key is Guid id ? _work.Tasks.FirstOrDefault(item => item.Id == id) : null;
        if (_task is null || existing?.Id == _task.Id)
            _task = existing;
        if (_task is not { } task)
        {
            if (_work.Tasks.Length == 0) Text("Erstelle eine Aufgabe oder wähle einen Eintrag aus.");
            return;
        }
        var title = Edit("Aufgabentitel", task.Title, 160);
        var details = Edit("Beschreibung (optional)", task.Details, 2000, multiline: true);
        var due = Edit("Fälligkeit (JJJJ-MM-TT)", task.Due?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "", 10);
        var reminder = Edit("Erinnerung (JJJJ-MM-TT HH:mm)", task.RemindAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "", 16);
        var priority = new CheckBox { Content = Ui.Text("Hohe Priorität"), IsChecked = task.Priority == TaskPriority.High };
        Details.Children.Add(priority);
        foreach (var editor in new[] { title, details, due, reminder })
            editor.TextChanged += (_, _) => _taskDirty = true;
        priority.Checked += (_, _) => _taskDirty = true;
        priority.Unchecked += (_, _) => _taskDirty = true;
        AddButton("Aufgabe speichern", () =>
        {
            var next = task with { Title = title.Text.Trim(), Details = details.Text,
                Priority = priority.IsChecked == true ? TaskPriority.High : TaskPriority.Normal };
            if (!next.Valid)
            {
                Feedback.Text = Ui.Text("Gib der Aufgabe einen Titel.");
                return;
            }
            if (!ReadDates(due.Text.Trim(), reminder.Text.Trim(), task, out var day, out var when))
                return;
            _taskDirty = false;
            _task = (next with { Due = day }).Reschedule(when);
            _work.SaveTask(_task);
            Feedback.Text = Ui.Text("Aufgabe gespeichert.");
        });
        if (existing is not null || _work.Tasks.Any(item => item.Id == task.Id))
        {
            AddButton(task.Done ? "Wieder öffnen" : "Als erledigt markieren", () => UpdateTask(task with { Done = !task.Done }));
            if (!task.Done && task.RemindAt <= DateTimeOffset.UtcNow && !task.Dismissed)
            {
                AddButton("Erinnerung schließen", () => UpdateTask(task with { Dismissed = true }));
                AddButton("In 10 Minuten erinnern", () => UpdateTask(task.Reschedule(DateTimeOffset.UtcNow.AddMinutes(10))));
            }
            AddButton("Aufgabe löschen", () => Confirm("Diese Aufgabe löschen?", () =>
            {
                _taskDirty = false;
                _task = null;
                _work.RemoveTask(task.Id);
            }));
        }
    }

    private void UpdateTask(QuickTask value) => AfterDiscard(() =>
    {
        _task = value;
        _work.SaveTask(value);
    });

    private bool ReadDates(string due, string reminder, QuickTask original, out DateOnly? day, out DateTimeOffset? instant)
    {
        day = null;
        instant = null;
        if (due.Length != 0)
        {
            if (!DateOnly.TryParseExact(due, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                Feedback.Text = Ui.Text("Fälligkeit im angegebenen Format eingeben.");
                return false;
            }
            day = parsed;
        }
        if (reminder.Length == 0)
            return true;
        if (reminder == original.RemindAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))
        {
            instant = original.RemindAt;
            return true;
        }
        if (DateTime.TryParseExact(reminder, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var clock)
            && QuickTask.ToInstant(clock, TimeZoneInfo.Local) is { } result)
        {
            instant = result;
            return true;
        }
        Feedback.Text = Ui.Text("Erinnerung im angegebenen Format und mit gültiger Ortszeit eingeben.");
        return false;
    }

    private void AfterDiscard(Action then)
    {
        if (!_taskDirty)
        {
            then();
            return;
        }
        Confirm("Ungespeicherte Aufgabenänderungen verwerfen?", () =>
        {
            _taskDirty = false;
            then();
        });
    }

    private void Clear()
    {
        var module = _module;
        string prompt = module == ProductivityModule.Shelf ? "Alle Dateireferenzen entfernen?" : "Den gesamten Zwischenablageverlauf löschen?";
        Confirm(prompt, () => _work.Clear(module));
    }

    private void Copy(string? text, byte[]? pixels = null) =>
        Feedback.Text = Ui.Text(_work.Copy(text, pixels) ? "Kopiert." : "Die Windows-Zwischenablage ist gerade nicht verfügbar.");

    private void Confirm(string message, Action action)
    {
        _confirmAction = action;
        ConfirmationText.Text = Ui.Text(message);
        Confirmation.Visibility = Visibility.Visible;
        AutomationProperties.SetLiveSetting(ConfirmationText, AutomationLiveSetting.Polite);
        CancelConfirm.Focus();
    }

    private void FinishConfirmation(object sender, RoutedEventArgs e)
    {
        var action = ReferenceEquals(sender, ApplyConfirm) ? _confirmAction : null;
        DismissConfirmation();
        action?.Invoke();
    }

    private void DismissConfirmation()
    {
        _confirmAction = null;
        Confirmation.Visibility = Visibility.Collapsed;
    }

    private void TitleText(string title)
    {
        var text = new SoftText { Text = title, Margin = new Thickness(0, 5, 0, 5) };
        text.SetResourceReference(StyleProperty, "SectionTitle");
        Details.Children.Add(text);
    }

    private void Text(string value, bool translated = false)
    {
        var text = new SoftText { Text = translated ? value : Ui.Text(value), Margin = new Thickness(0, 0, 0, 7) };
        text.SetResourceReference(StyleProperty, "SecondaryText");
        Details.Children.Add(text);
    }

    private TextBox Edit(string label, string value, int length, bool multiline = false)
    {
        Text(label);
        var box = new TextBox { Text = value, MaxLength = length, MinHeight = multiline ? 90 : 31,
            AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            VerticalScrollBarVisibility = multiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden,
            Padding = new Thickness(7, 4, 7, 4), Margin = new Thickness(0, 0, 0, 9) };
        AutomationProperties.SetName(box, Ui.Text(label));
        Details.Children.Add(box);
        return box;
    }

    private void Image(ImageSource? source)
    {
        if (source is not null)
            Details.Children.Add(new Image { Source = source, Height = 96, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left });
    }

    private static Button Button(string label, Action action)
    {
        return IslandParts.Button(null, Ui.Text(label), action);
    }

    private static Button IconButton(string label, string glyph, Action action)
    {
        var button = Button(label, action);
        InterfaceIcon.Set(button, glyph, 15);
        button.Width = 32;
        button.Height = 32;
        button.MinHeight = 0;
        button.Padding = new Thickness(0);
        button.ToolTip = Ui.Text(label);
        AutomationProperties.SetName(button, Ui.Text(label));
        button.SetResourceReference(StyleProperty, "DockIconButton");
        return button;
    }

    private void AddButton(string label, Action action)
    {
        var button = Button(label, action);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.Margin = new Thickness(-10, 4, 0, 0);
        Details.Children.Add(button);
    }

    private void OnPanelKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        if (_confirmAction is not null) DismissConfirmation();
        else BackRequested?.Invoke();
        e.Handled = true;
    }

    public void Dispose()
    {
        _work.Changed -= OnData;
        CancelPreview();
        _files.Clear();
    }
}
