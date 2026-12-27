using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Path = System.IO.Path;
using Shape = System.Windows.Shapes.Shape;
using System.Windows.Threading;
using Microsoft.Win32;
using NexShell.Core;

namespace NexShell.Desktop;

/// <summary>
/// Tasks, notes, clipboard and files. Each is one list; a task or a note opens in the same place, one level deeper.
/// Everything typed is saved at once, so nothing asks before it closes.
/// </summary>
internal sealed class ProductivityPanel : UserControl, IDisposable, IIslandPage
{
    private const int Batch = 40, SearchFrom = 7;
    private readonly ProductivityWorkspace _work;
    private readonly Action _keyboard;
    private readonly Func<QuickEntry, string?> _add;
    private readonly StackPanel _root = new() { Margin = IslandParts.Insets };
    private readonly StackPanel _list = new();
    private readonly ScrollViewer _scroll;
    private readonly TextBlock _feedback = IslandParts.Muted("", 13);
    private readonly DispatcherTimer _quiet = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(3) };
    private readonly Dictionary<string, ShelfFile> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Guid, ImageSource?> _images = [];
    private CancellationTokenSource? _preview;
    private ProductivityModule _module;
    private QuickNote? _note;
    private QuickTask? _task;
    private QuickLine? _entry;
    private IslandField? _search;
    private bool _built, _create, _done, _disposed;
    private int _shown = Batch;

    public event Action? BackRequested;
    public event Action? LayoutChanged;

    public ProductivityPanel(ProductivityWorkspace work, Action keyboard, Func<QuickEntry, string?> add)
    {
        (_work, _keyboard, _add) = (work, keyboard, add);
        Content = _scroll = new ScrollViewer { Content = _root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        AutomationProperties.SetLiveSetting(_feedback, AutomationLiveSetting.Polite);
        _feedback.Visibility = Visibility.Collapsed;
        _feedback.Margin = new Thickness(0, 8, 0, 0);
        _quiet.Tick += (_, _) => Say("");
        _work.Changed += OnData;
        AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((_, e) =>
        {
            for (var node = e.OriginalSource as DependencyObject; node is not null && node != this;
                 node = node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node))
                if (node is TextBox) { _keyboard(); break; }
        }), true);
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            if (Detail is null) BackRequested?.Invoke(); else Up();
        };
    }

    internal ProductivityModule Module => _module;
    public UIElement? Actions { get; private set; }
    public string? Detail => _note is not null ? Ui.Text("Notiz") : _task is not null ? Ui.Text("Aufgabe") : null;
    public int MeasuredHeight(int width) => IslandParts.Height(_root, width, _note is not null ? 270 : 150, IslandParts.Tallest);

    internal static string NameOf(ProductivityModule module) => module switch
    {
        ProductivityModule.Shelf => "Dateien", ProductivityModule.Clipboard => "Zwischenablage",
        ProductivityModule.Notes => "Notizen", _ => "Aufgaben"
    };

    internal void Present(ProductivityModule module, bool create)
    {
        if (!_built || module != _module)
        {
            _note = null;
            _task = null;
            _shown = Batch;
            _done = false;
            CancelPreview();
            _module = module;
            _built = true;
        }
        _create |= create && module == ProductivityModule.Notes;
        _work.Open(module);
        Build();
        if (module == ProductivityModule.Shelf) _ = LoadShelf();
    }

    internal void FocusEntry()
    {
        if (_entry is { IsVisible: true }) _entry.Focus();
        else if (_search is { IsVisible: true }) _search.Box.Focus();
        else MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    public void Up()
    {
        if (_note is { } note && string.IsNullOrWhiteSpace(note.Title) && string.IsNullOrWhiteSpace(note.Text)) _work.RemoveNote(note.Id);
        _note = null;
        _task = null;
        Build();
    }

    private void Build()
    {
        if (_disposed) return;
        _root.Children.Clear();
        _list.Children.Clear();
        _entry = null;
        _search = null;
        Actions = null;
        if (_work.Unavailable(_module))
            IslandParts.Empty(_root, "IconBell", Ui.Text("Nicht lesbar"), Ui.Text("Lokale Daten sind beschädigt oder nicht lesbar. In den Einstellungen können sie ausdrücklich gelöscht werden."));
        else if (!_work.Ready(_module)) _root.Children.Add(IslandParts.Muted(Ui.Text("Lokale Daten werden geladen …"), 13));
        else
        {
            if (_create) { _create = false; NewNote(); }
            if (_note is { } note) EditNote(note);
            else if (_task is { } task) EditTask(task);
            else
            {
                if (_module == ProductivityModule.Tasks) AddLine();
                else if (_module != ProductivityModule.Shelf && Count >= SearchFrom) AddSearch();
                _root.Children.Add(_list);
                Tools();
                Fill();
            }
        }
        _root.Children.Add(_feedback);
        _scroll.ScrollToTop();
        LayoutChanged?.Invoke();
    }

    private int Count => _module switch
    {
        ProductivityModule.Shelf => _work.Shelf.Length, ProductivityModule.Clipboard => _work.History.Length,
        ProductivityModule.Notes => _work.Notes.Length, _ => _work.Tasks.Length
    };

    private void AddLine()
    {
        _entry = new QuickLine { Margin = new Thickness(0, 4, 0, 8) };
        _entry.Allow(tasks: true, timer: false, busy: false);
        _entry.KeyboardWanted += _keyboard;
        _entry.KeyboardDone += () => BackRequested?.Invoke();
        _entry.Added += entry => _add(entry.AsReminder(DateTimeOffset.Now, Ui.Text("Aufgabe")));
        _root.Children.Add(_entry);
    }

    private void AddSearch()
    {
        _search = new IslandField(Ui.Text("Suchen"), 80, "IconSearch") { Margin = new Thickness(0, 4, 0, 8) };
        _search.Box.TextChanged += (_, _) => { _shown = Batch; Fill(); LayoutChanged?.Invoke(); };
        _root.Children.Add(_search);
    }

    private void Tools()
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal };
        if (_module == ProductivityModule.Tasks)
        {
            if (_work.Tasks.Any(task => task.Done)) IslandParts.Sure(bar, Ui.Text("Erledigte löschen"), "IconDelete", Ui.Text("Erledigte löschen"), _work.ClearDoneTasks);
            Actions = bar;
            return;
        }
        if (Count > 0 && _module != ProductivityModule.Notes)
            IslandParts.Sure(bar, Ui.Text("Liste leeren"), "IconDelete", Ui.Text("Alle entfernen"), () => _work.Clear(_module));
        if (_module == ProductivityModule.Notes) IslandParts.IconButton(bar, Ui.Text("Neue Notiz"), IslandParts.Icon("IconPlus"), () => { _create = true; Build(); });
        if (_module == ProductivityModule.Shelf) IslandParts.IconButton(bar, Ui.Text("Dateien auswählen"), IslandParts.Icon("IconPlus"), PickFiles);
        Actions = bar;
    }

    private void OnData(ProductivityModule module)
    {
        if (_disposed || module != _module) return;
        // An open editor keeps its text and caret. It closes only when its entry is gone.
        if (_note is { } note) { if (_work.Notes.Any(item => item.Id == note.Id)) return; _note = null; }
        if (_task is { } task) { if (_work.Tasks.Any(item => item.Id == task.Id)) return; _task = null; }
        if (module == ProductivityModule.Shelf) _ = LoadShelf();
        // A line that is being typed in stays where it is.
        bool rebuild = !_list.IsVisible || _create || _module is not (ProductivityModule.Tasks or ProductivityModule.Shelf) && (Count >= SearchFrom) != (_search is not null);
        if (rebuild) { Build(); return; }
        Tools();
        Fill();
        LayoutChanged?.Invoke();
    }

    private void Fill()
    {
        _list.Children.Clear();
        if (Count == 0) { Welcome(); return; }
        string query = _search?.Box.Text.Trim() ?? "";
        switch (_module)
        {
            case ProductivityModule.Tasks: FillTasks(); break;
            case ProductivityModule.Notes:
                Rows(_work.Notes.Where(note => ClipboardHistory.Match(note.Title, query) || ClipboardHistory.Match(note.Text, query))
                    .OrderByDescending(note => note.Favorite).ThenByDescending(note => note.Updated).ToArray(), NoteRow);
                break;
            case ProductivityModule.Clipboard:
                if (_work.Options.ClipboardPaused) _list.Children.Add(IslandParts.Muted(Ui.Text("Der Verlauf ist pausiert."), 13));
                Rows(_work.History.Where(clip => query.Length == 0 || ClipboardHistory.Match(clip.Text, query)).ToArray(), ClipRow);
                break;
            default: Rows(_work.Shelf, FileRow); break;
        }
    }

    private void Rows<T>(T[] items, Func<T, UIElement> row)
    {
        if (items.Length == 0) _list.Children.Add(IslandParts.Muted(Ui.Text("Nichts gefunden."), 13));
        foreach (var item in items.Take(_shown)) _list.Children.Add(row(item));
        if (items.Length <= _shown) return;
        var more = IslandParts.Chip(_list, Ui.Format("{0} weitere zeigen", items.Length - _shown), () => { _shown += Batch; Fill(); LayoutChanged?.Invoke(); });
        more.HorizontalAlignment = HorizontalAlignment.Left;
        more.Margin = new Thickness(0, 8, 0, 0);
    }

    private void Welcome()
    {
        switch (_module)
        {
            case ProductivityModule.Tasks:
                IslandParts.Empty(_list, "IconTasks", Ui.Text("Nichts offen"), Ui.Text("Schreib oben eine Aufgabe auf. Mit „morgen 15 Uhr“ erinnert dich NexShell."));
                break;
            case ProductivityModule.Notes:
                IslandParts.Empty(_list, "IconNote", Ui.Text("Noch keine Notizen"), Ui.Text("Was dir einfällt, bleibt hier auf diesem PC."),
                    IslandParts.Primary(Ui.Text("Neue Notiz"), () => { _create = true; Build(); }));
                break;
            case ProductivityModule.Clipboard:
                IslandParts.Empty(_list, "IconClipboard", Ui.Text(_work.Options.ClipboardPaused ? "Der Verlauf ist pausiert." : "Noch nichts kopiert"),
                    Ui.Text("Was du kopierst, erscheint hier. Ein Klick kopiert es erneut."));
                break;
            default:
                IslandParts.Empty(_list, "IconFolder", Ui.Text("Platz für Dateien"),
                    Ui.Text(_work.Options.ShelfDrop ? "Zieh Dateien auf die Island und von hier in jedes Programm." : "Hier sammelst du Dateien und ziehst sie später in jedes Programm."),
                    IslandParts.Primary(Ui.Text("Dateien auswählen"), PickFiles));
                break;
        }
    }

    // Tasks

    private void FillTasks()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var open = _work.Tasks.Where(task => !task.Done).OrderBy(task => Day(task) ?? DateOnly.MaxValue)
            .ThenByDescending(task => task.Priority).ThenBy(task => task.RemindAt ?? DateTimeOffset.MaxValue).ThenByDescending(task => task.Created).ToArray();
        var done = _work.Tasks.Where(task => task.Done).OrderByDescending(task => task.Created).ToArray();
        if (open.Length > 0) Rows(open, TaskRow);
        else IslandParts.Empty(_list, "IconCheck", Ui.Text("Alles erledigt"), Ui.Text("Schreib oben die nächste Aufgabe auf."));
        if (done.Length == 0) return;
        var title = IslandParts.Chip(_list, Ui.Format(_done ? "Erledigte ausblenden" : "{0} erledigt", done.Length), () => { _done = !_done; Fill(); LayoutChanged?.Invoke(); });
        title.HorizontalAlignment = HorizontalAlignment.Left;
        title.Margin = new Thickness(0, 10, 0, 4);
        if (_done) Rows(done, TaskRow);
    }

    private static DateOnly? Day(QuickTask task) => task.Due ?? (task.RemindAt is { } at ? DateOnly.FromDateTime(at.LocalDateTime) : null);

    private static string When(QuickTask task)
    {
        var now = DateTimeOffset.Now;
        return IslandDay.Plan([], [task], now, 1) is [var row] ? DayPanel.When(row) : "";
    }

    private UIElement TaskRow(QuickTask task)
    {
        bool late = !task.Done && (Day(task) < DateOnly.FromDateTime(DateTime.Today) || task is { Dismissed: false } && task.RemindAt <= DateTimeOffset.Now);
        var row = new IslandRow(task.Title, note: task.Done ? "" : When(task), open: () => { _task = task; Build(); });
        if (task.Priority == TaskPriority.High) row.Title.FontWeight = FontWeights.SemiBold;
        if (late) row.Note.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        if (task.Done) row.Title.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        row.Lead(Tick(task, row));
        if (task.Done) row.Tool(Ui.Text("Aufgabe löschen"), "IconDelete", () => _work.RemoveTask(task.Id));
        return row;
    }

    private Button Tick(QuickTask task, UIElement? row)
    {
        var circle = IslandParts.Glyph(task.Done ? IslandParts.CircleDone : IslandParts.Circle, 18);
        circle.SetResourceReference(Shape.StrokeProperty, task.Done ? "Accent" : "Muted");
        var tick = new Button { Width = 34, Height = 34, MinHeight = 0, Content = circle, ToolTip = Ui.Text(task.Done ? "Wieder öffnen" : "Erledigt") };
        tick.SetResourceReference(StyleProperty, "DockIconButton");
        AutomationProperties.SetName(tick, Ui.Format(task.Done ? "{0} wieder öffnen" : "{0} erledigen", task.Title));
        tick.Click += (_, _) =>
        {
            tick.IsHitTestVisible = false;
            circle.Data = task.Done ? IslandParts.Circle : IslandParts.CircleDone;
            circle.SetResourceReference(Shape.StrokeProperty, task.Done ? "Muted" : "Accent");
            if (row is not null) row.Opacity = .55;
            // The mark is seen before the row leaves.
            var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) };
            wait.Tick += (_, _) =>
            {
                wait.Stop();
                // Leaving the page meanwhile does not take the tick back.
                if (_work.Tasks.FirstOrDefault(item => item.Id == task.Id) is not { } current) return;
                if (_task?.Id == task.Id) _task = null;
                _work.SaveTask(current with { Done = !task.Done });
            };
            wait.Start();
        };
        return tick;
    }

    private void EditTask(QuickTask task)
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal };
        var star = IslandParts.IconButton(bar, Ui.Text("Wichtig"), IslandParts.Icon("IconStar"), () => { });
        IslandParts.Sure(bar, Ui.Text("Aufgabe löschen"), "IconDelete", Ui.Text("Löschen"), () => { _task = null; _work.RemoveTask(task.Id); });
        Actions = bar;

        var head = new DockPanel { Margin = new Thickness(-9, 4, 0, 0) };
        head.Children.Add(Tick(task, null));
        var title = Plain(task.Title, 160, 20, Ui.Text("Aufgabe"));
        title.FontWeight = FontWeights.SemiBold;
        title.Margin = new Thickness(4, 0, 0, 0);
        head.Children.Add(title);
        _root.Children.Add(head);

        var choices = new WrapPanel { Margin = new Thickness(0, 14, 0, 2) };
        var today = DateOnly.FromDateTime(DateTime.Today);
        var chips = new List<(Button Chip, DateOnly? Day)>();
        var time = new IslandField(Ui.Text("Anderer Termin, zum Beispiel „Freitag 15 Uhr“"), 60, "IconBell") { Margin = new Thickness(0, 2, 0, 0) };
        foreach (var (name, day) in new (string, DateOnly?)[] { ("Heute", today), ("Morgen", today.AddDays(1)), ("Nächste Woche", today.AddDays(7)), ("Ohne Datum", null) })
            chips.Add((IslandParts.Chip(choices, Ui.Text(name), () => { Save((_task! with { Due = day }).Reschedule(null)); Paint(); }), day));
        _root.Children.Add(choices);
        if (!task.Done && !task.Dismissed && task.RemindAt <= DateTimeOffset.UtcNow)
        {
            var due = new WrapPanel();
            IslandParts.Chip(due, Ui.Text("In 10 Minuten erinnern"), () => { Save(_task!.Reschedule(DateTimeOffset.UtcNow.AddMinutes(10))); due.Visibility = Visibility.Collapsed; Paint(); });
            IslandParts.Chip(due, Ui.Text("Erinnerung schließen"), () => { Save(_task! with { Dismissed = true }); due.Visibility = Visibility.Collapsed; Paint(); });
            _root.Children.Add(due);
        }

        QuickEntry? Read() => QuickEntry.Parse(time.Box.Text + " x", DateTimeOffset.Now) is { Title: "x", TimerSeconds: null, Due: not null } found ? found : null;
        time.Box.TextChanged += (_, _) => Paint();
        time.Box.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Take(); } };
        time.Box.LostKeyboardFocus += (_, _) => Take();
        _root.Children.Add(time);

        var details = Plain(task.Details, 2000, 14, Ui.Text("Notiz zur Aufgabe"), many: true);
        details.Margin = new Thickness(0, 14, 0, 0);
        _root.Children.Add(details);
        star.Click += (_, _) => { Save(_task! with { Priority = _task!.Priority == TaskPriority.High ? TaskPriority.Normal : TaskPriority.High }); Paint(); };
        title.Box.TextChanged += (_, _) => { if (title.Box.Text.Trim().Length > 0) Save(_task! with { Title = title.Box.Text.Trim() }); };
        details.Box.TextChanged += (_, _) => Save(_task! with { Details = details.Box.Text });
        Paint();

        void Take()
        {
            if (_task is null || Read() is not { } found) return;
            Save((_task with { Due = found.Due }).Reschedule(found.RemindAt));
            time.Box.Clear();
            Paint();
        }

        void Save(QuickTask next)
        {
            if (_task is null) return;
            _task = next;
            _work.SaveTask(next);
        }

        void Paint()
        {
            if (_task is not { } now) return;
            foreach (var (chip, day) in chips) IslandParts.Choose(chip, now.RemindAt is null && now.Due == day);
            bool high = now.Priority == TaskPriority.High;
            if (high) star.SetResourceReference(ForegroundProperty, "Accent"); else star.ClearValue(ForegroundProperty);
            AutomationProperties.SetItemStatus(star, high ? Ui.Text("aktiv") : "");
            time.Answer = Read() is { } found ? DayPanel.When(new(DayRowKind.Task, "", found.RemindAt, found.Due, false, null)) : time.Box.Text.Length > 0 ? "" : now.RemindAt is null && chips.Any(item => item.Day == now.Due) ? "" : When(now);
        }
    }

    // Notes

    private UIElement NoteRow(QuickNote note)
    {
        string title = string.IsNullOrWhiteSpace(note.Title) ? Line(note.Text) : note.Title;
        string more = string.IsNullOrWhiteSpace(note.Title) ? Line(note.Text.TrimStart().Split('\n', 2) is [_, var rest] ? rest : "") : Line(note.Text);
        var row = new IslandRow(title.Length > 0 ? title : Ui.Text("Neue Notiz"), more.Length > 0 ? more : Ui.Text("Kein weiterer Text"), Ago(note.Updated), () => { _note = note; Build(); });
        if (note.Favorite) row.Lead("IconStar");
        row.Tool(Ui.Text(note.Favorite ? "Favorit entfernen" : "Als Favorit markieren"), "IconStar", () =>
        {
            _work.SaveNote(note with { Favorite = !note.Favorite });
            // The workspace answers only once it has written. The rows must not act on the old note until then.
            Fill();
        });
        row.Tool(Ui.Text("In Zwischenablage kopieren"), "IconCopy", () => Copy(note.Text));
        return row;
    }

    private void NewNote()
    {
        // An empty note is used first instead of piling up another one.
        if (_work.Notes.FirstOrDefault(item => string.IsNullOrWhiteSpace(item.Title) && string.IsNullOrWhiteSpace(item.Text)) is { } blank) _note = blank;
        else if (_work.Notes.Length >= QuickNote.Limit) { Say(Ui.Text("Das Limit für Notizen wurde erreicht.")); return; }
        else
        {
            var note = QuickNote.New(DateTimeOffset.UtcNow);
            _work.SaveNote(note);
            _note = note;
        }
    }

    private void EditNote(QuickNote note)
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal };
        Button star = null!;
        star = IslandParts.IconButton(bar, "", IslandParts.Icon("IconStar"), () => { Save(_note! with { Favorite = !_note!.Favorite }); Star(); });
        IslandParts.IconButton(bar, Ui.Text("In Zwischenablage kopieren"), IslandParts.Icon("IconCopy"), () => Copy(_note?.Text));
        IslandParts.IconButton(bar, Ui.Text("Als Text exportieren"), IslandParts.Icon("IconExport"), () => Export(_note?.Text ?? ""));
        IslandParts.Sure(bar, Ui.Text("Notiz löschen"), "IconDelete", Ui.Text("Löschen"), () => { _note = null; _work.RemoveNote(note.Id); });
        Actions = bar;
        Star();
        var title = Plain(note.Title, 120, 20, Ui.Text("Titel"));
        title.FontWeight = FontWeights.SemiBold;
        title.Margin = new Thickness(0, 4, 0, 4);
        var body = Plain(note.Text, QuickNote.TextLimit, 14, Ui.Text("Schreib los …"), many: true);
        _root.Children.Add(title);
        _root.Children.Add(body);
        title.Box.TextChanged += (_, _) => Save(_note! with { Title = title.Box.Text });
        body.Box.TextChanged += (_, _) => Save(_note! with { Text = body.Box.Text });
        title.Box.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; body.Box.Focus(); } };
        _keyboard();
        var target = note.Text.Length == 0 && note.Title.Length == 0 ? title.Box : body.Box;
        target.CaretIndex = target.Text.Length;
        Dispatcher.BeginInvoke(() => target.Focus(), DispatcherPriority.Input);

        void Save(QuickNote next)
        {
            if (_note is null) return;
            _note = next with { Updated = DateTimeOffset.UtcNow };
            _work.SaveNote(_note);
        }

        void Star()
        {
            bool on = _note?.Favorite == true;
            string name = Ui.Text(on ? "Favorit entfernen" : "Als Favorit markieren");
            star.ToolTip = name;
            AutomationProperties.SetName(star, name);
            if (on) star.SetResourceReference(ForegroundProperty, "Accent"); else star.ClearValue(ForegroundProperty);
        }
    }

    private async void Export(string contents)
    {
        var dialog = new SaveFileDialog { Filter = Ui.Text("Textdatei") + " (*.txt)|*.txt", FileName = "nexshell-note.txt" };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        try { await File.WriteAllTextAsync(dialog.FileName, contents); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Say(Ui.Text("Die Notiz konnte nicht exportiert werden.")); }
    }

    // Clipboard

    private UIElement ClipRow(ClipboardItem clip)
    {
        IslandRow row = null!;
        row = new IslandRow(clip.Text is { } text ? Line(text) : Ui.Text("Bild"), note: Ago(clip.CopiedAt), open: () =>
        {
            if (!Copy(clip.Text, clip.Pixels)) return;
            row.Note.Text = Ui.Text("Kopiert");
            row.Note.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
            row.HoldNote();
        });
        if (clip.Pixels is { } pixels)
        {
            if (!_images.TryGetValue(clip.Id, out var image)) _images[clip.Id] = image = ShelfFiles.ClipboardPreview(pixels);
            if (image is not null) row.Lead(Picture(image), 54);
        }
        else if (clip.Favorite) row.Lead("IconStar");
        row.Tool(Ui.Text(clip.Favorite ? "Favorit entfernen" : "Als Favorit markieren"), "IconStar", () => _work.ToggleClipboardFavorite(clip.Id));
        row.Tool(Ui.Text("Entfernen"), "IconClose", () => _work.RemoveClipboard(clip.Id));
        return row;
    }

    // Files

    private UIElement FileRow(string path)
    {
        var file = _files.GetValueOrDefault(path);
        string info = file switch
        {
            null => "", { Available: false } => Ui.Text("Nicht mehr da"), { Folder: true } => Ui.Text("Ordner"),
            _ => Size(file.Bytes ?? 0)
        };
        var row = new IslandRow(Path.GetFileName(path), note: info, open: () => _ = Reveal(path));
        row.Surface.ToolTip = path;
        AutomationProperties.SetHelpText(row.Surface, Ui.Text("Speicherort öffnen"));
        if (file?.Image is { } image) row.Lead(Picture(image), 54);
        else row.Lead(file is { Folder: true } ? "IconFolder" : "IconNote");
        row.Tool(Ui.Text("Dateipfad kopieren"), "IconCopy", () => { if (Copy(path)) Say(Ui.Text("Kopiert.")); });
        row.Tool(Ui.Text("Entfernen"), "IconClose", () => _work.RemoveFile(path));
        Point? start = null;
        row.Surface.PreviewMouseLeftButtonDown += (_, e) => start = e.GetPosition(row);
        row.Surface.PreviewMouseLeftButtonUp += (_, _) => start = null;
        row.Surface.PreviewMouseMove += (_, e) =>
        {
            if (start is not { } from || e.LeftButton != MouseButtonState.Pressed) return;
            var now = e.GetPosition(row);
            if (Math.Abs(now.X - from.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(now.Y - from.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            start = null;
            row.Surface.ReleaseMouseCapture();
            _ = Carry(path, row);
        };
        return row;
    }

    private async Task Carry(string path, DependencyObject source)
    {
        var file = await Task.Run(() => ShelfFiles.Inspect(path, false, CancellationToken.None));
        if (_disposed || Mouse.LeftButton != MouseButtonState.Pressed || !_work.Enabled(ProductivityModule.Shelf)) return;
        if (file.Available) System.Windows.DragDrop.DoDragDrop(source, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy);
        else { _files[path] = file; Fill(); }
    }

    private async Task Reveal(string path)
    {
        try
        {
            var fresh = await Task.Run(() => ShelfFiles.Inspect(path, false, CancellationToken.None));
            if (_disposed) return;
            if (fresh.Available) ShelfFiles.ShowLocation(fresh); else Say(Ui.Text("Quelle nicht verfügbar"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Say(Ui.Text("Speicherort konnte nicht geöffnet werden."));
        }
    }

    private void PickFiles()
    {
        var picker = new OpenFileDialog { Multiselect = true, CheckFileExists = true, Title = Ui.Text("Dateien auswählen") };
        if (picker.ShowDialog(Window.GetWindow(this)) == true && !_disposed) _work.AddFiles(picker.FileNames.Where(ShelfFiles.LocalDrive).ToArray());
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
            // Metadata and previews are limited to the bounded shelf and are discarded when the page closes.
            var result = await Task.Run(() => paths.Select(path => ShelfFiles.Inspect(path, previews, token)).ToArray(), token);
            if (token.IsCancellationRequested || _disposed || _module != ProductivityModule.Shelf) return;
            _files.Clear();
            foreach (var file in result) _files[file.Path] = file;
            Fill();
            LayoutChanged?.Invoke();
        }
        catch (OperationCanceledException) { }
    }

    private void CancelPreview()
    {
        _preview?.Cancel();
        _preview?.Dispose();
        _preview = null;
    }

    // Shared

    private bool Copy(string? text, byte[]? pixels = null)
    {
        bool copied = _work.Copy(text, pixels);
        if (!copied) Say(Ui.Text("Die Windows-Zwischenablage ist gerade nicht verfügbar."));
        return copied;
    }

    private void Say(string message)
    {
        _quiet.Stop();
        if (_disposed || _feedback.Text == message) return;
        _feedback.Text = message;
        _feedback.Visibility = message.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (message.Length > 0) _quiet.Start();
        LayoutChanged?.Invoke();
    }

    private static PlainField Plain(string text, int limit, double size, string hint, bool many = false) => new(text, limit, size, hint, many);

    private static Border Picture(ImageSource image)
    {
        var frame = new Border { Width = 42, Height = 30, CornerRadius = new CornerRadius(7),
            Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill } };
        RenderOptions.SetBitmapScalingMode(frame, BitmapScalingMode.HighQuality);
        return frame;
    }

    private static string Ago(DateTimeOffset time)
    {
        var local = time.LocalDateTime;
        return local.Date == DateTime.Today ? local.ToString("t", CultureInfo.CurrentCulture)
            : local.Date == DateTime.Today.AddDays(-1) ? Ui.Text("Gestern") : local.ToString("d", CultureInfo.CurrentCulture);
    }

    private static string Line(string value)
    {
        value = value.TrimStart();
        int limit = Math.Min(120, value.Length), end = value.AsSpan(0, limit).IndexOfAny('\r', '\n');
        return (end < 0 ? value[..limit] : value[..end]).TrimEnd();
    }

    private static string Size(long bytes) => bytes < 1024 ? Ui.Format("{0} B", bytes)
        : bytes < 1024 * 1024 ? Ui.Format("{0:0.#} KiB", bytes / 1024d) : Ui.Format("{0:0.#} MiB", bytes / (1024d * 1024d));

    public void Dispose()
    {
        if (_note is { } note && string.IsNullOrWhiteSpace(note.Title) && string.IsNullOrWhiteSpace(note.Text)) _work.RemoveNote(note.Id);
        _note = null;
        _disposed = true;
        _quiet.Stop();
        CancelPreview();
        _work.Changed -= OnData;
    }
}
