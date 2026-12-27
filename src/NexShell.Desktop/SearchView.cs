using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>One line to type in. Apps and files stand below it as soon as something matches.</summary>
internal sealed class SearchView : StackPanel
{
    private const double RowHeight = 42;
    private const int Apps = 4, Files = 5;
    private readonly DockWorkspace _dock;
    private readonly Action<Action> _leave;
    private readonly Action<string, Exception?> _report;
    private readonly TextBox _query = new() { FontSize = 22, MaxLength = 120, Padding = default, BorderThickness = default, Background = Brushes.Transparent, VerticalContentAlignment = VerticalAlignment.Center };
    private readonly SoftText _hint = new() { FontSize = 22, Margin = new Thickness(2, 0, 0, 0), IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _results = new() { Margin = new Thickness(8, 0, 8, 8), Visibility = Visibility.Collapsed };
    private readonly DispatcherTimer _pause = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(90) };
    private readonly List<(Button Row, Action<bool> Run)> _rows = [];
    private FoundFile[] _files = [];
    private bool _waiting, _silent, _enter;
    private int _turn, _selected;
    private (int X, int Y)? _pointer;

    /// <summary>The sheet has to take the new height.</summary>
    internal event Action? Resized;
    /// <summary>Tests bring their own files, so no private name reaches a picture.</summary>
    internal Func<string, int, FoundFile[]?> Find { get; set; } = FileSearch.Find;
    internal string Query { get => _query.Text; set => _query.Text = value; }
    internal bool Waiting => _waiting;
    internal IEnumerable<Button> Rows => _rows.Select(row => row.Row);
    internal int Selected => _selected;

    /// <param name="leave">Closes the search and runs the action afterwards.</param>
    public SearchView(DockWorkspace dock, Action<Action> leave, Action<string, Exception?> report)
    {
        (_dock, _leave, _report) = (dock, leave, report);
        Width = 620;
        _hint.Text = Ui.Text("Apps und Dateien suchen");
        _hint.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        _query.SetResourceReference(Control.ForegroundProperty, "Text");
        _query.SetResourceReference(System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, "Accent");
        AutomationProperties.SetName(_query, _hint.Text);
        var glyph = new System.Windows.Shapes.Path { Width = 22, Height = 22, Margin = new Thickness(0, 0, 14, 0) };
        glyph.SetResourceReference(StyleProperty, "InterfaceGlyph");
        glyph.SetResourceReference(System.Windows.Shapes.Path.DataProperty, "IconSearch");
        glyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Muted");
        DockPanel.SetDock(glyph, Dock.Left);
        var line = new DockPanel { Height = 54, Margin = new Thickness(18, 0, 18, 0), Background = Brushes.Transparent, Cursor = Cursors.IBeam,
            Children = { glyph, new Grid { VerticalAlignment = VerticalAlignment.Center, Children = { _hint, _query } } } };
        line.MouseLeftButtonDown += (_, _) => _query.Focus();
        Children.Add(line);
        Children.Add(_results);
        _query.TextChanged += (_, _) => Typed();
        _pause.Tick += (_, _) => { _pause.Stop(); _ = Look(); };
        PreviewKeyDown += Key;
        _dock.CatalogChanged += Render;
        Unloaded += (_, _) => { _pause.Stop(); _turn++; _dock.CatalogChanged -= Render; };
    }

    private bool _looking, _left;
    private string? _shown;

    /// <summary>The search is closing. An answer that arrives during the fade opens nothing any more.</summary>
    internal void Leave()
    {
        _left = true;
        _enter = false;
        _turn++;
        _pause.Stop();
    }

    internal void Begin()
    {
        _dock.EnsureCatalog();
        _query.Focus();
    }

    private void Typed()
    {
        _turn++;
        _enter = false;
        _hint.Visibility = _query.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        // What still fits stays in place until Windows has answered, so the list does not jump at every letter.
        _files = [.. _files.Where(file => LauncherModel.SearchScore(file.Name, _query.Text) > 0)];
        _waiting = FileSearch.Statement(_query.Text) is not null;
        if (!_waiting) _files = [];
        _pause.Stop();
        if (_waiting) _pause.Start();
        Render();
    }

    private async Task Look()
    {
        // One question at a time. A slow index would otherwise collect one waiting thread for every pause in typing.
        if (_looking) return;
        int turn = _turn;
        string text = _query.Text;
        _looking = true;
        FoundFile[]? found;
        try { found = await Task.Run(() => Find(text, Files)); }
        finally { _looking = false; }
        if (turn != _turn)
        {
            if (_waiting && !_pause.IsEnabled && !_left) _ = Look();
            return;
        }
        (_files, _silent, _waiting) = (found ?? [], found is null, false);
        Render();
        if (_enter) Use(false);
    }

    private void Render()
    {
        string text = _query.Text;
        // Files that arrive later must not take away the row someone has already chosen.
        string? chosen = text == _shown && _selected > 0 && _selected < _rows.Count ? AutomationProperties.GetName(_rows[_selected].Row) : null;
        _shown = text;
        _rows.Clear();
        _results.Children.Clear();
        _selected = 0;
        _pointer = NativeWindows.PointerPosition;
        if (!string.IsNullOrWhiteSpace(text))
        {
            var apps = _dock.Findable.Select(app => (App: app, Score: LauncherModel.SearchScore(app.Name, text, app.Executable)))
                .Where(hit => hit.Score > 0).OrderByDescending(hit => hit.Score).ThenBy(hit => hit.App.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
            // A guess helps only while nothing matches properly.
            if (apps.Any(hit => hit.Score >= 60)) apps = [.. apps.Where(hit => hit.Score >= 60)];
            if (apps.Length > 0) Heading("Apps");
            foreach (var (app, _) in apps.Take(Apps))
                Row(app.Name, null, _dock.GetIcon(app.Key, app.Executable), _ => _dock.Use(app.Key));
            if (_files.Length > 0) Heading("Dateien");
            foreach (var file in _files)
                Row(file.Name, Place(file.Path), _dock.GetFileIcon(file.Path, file.Folder), folder =>
                {
                    if (!(folder ? FileSearch.Reveal(file.Path) : FileSearch.Open(file.Path))) _report("Die Datei konnte nicht geöffnet werden.", null);
                });
            if (!_waiting && _silent) Note("Die Windows-Suche antwortet gerade nicht. Dateien fehlen deshalb.");
            else if (!_waiting && _rows.Count == 0) Note("Nichts gefunden.");
        }
        _results.Visibility = _results.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Select(chosen is null ? 0 : Math.Max(0, _rows.FindIndex(item => AutomationProperties.GetName(item.Row) == chosen)));
        Resized?.Invoke();
    }

    private void Heading(string text)
    {
        var title = new SoftText { Text = Ui.Text(text), FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, _rows.Count == 0 ? 2 : 10, 0, 5) };
        title.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        _results.Children.Add(title);
    }

    private void Note(string text)
    {
        var note = new SoftText { Text = Ui.Text(text), FontSize = 13, Margin = new Thickness(10, _rows.Count == 0 ? 2 : 10, 10, 8), TextWrapping = TextWrapping.Wrap };
        note.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        _results.Children.Add(note);
    }

    private void Row(string name, string? place, Task<ImageSource?> picture, Action<bool> run)
    {
        var image = new Grid { Width = 28, Height = 28, Margin = new Thickness(0, 0, 12, 0) };
        _ = Fill();
        var content = new DockPanel { Children = { image } };
        if (place is not null)
        {
            var where = new SoftText { Text = place, FontSize = 12, MaxWidth = 210, Opacity = .92, Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };
            DockPanel.SetDock(where, Dock.Right);
            content.Children.Add(where);
        }
        content.Children.Add(new SoftText { Text = name, FontSize = 14, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis });
        var row = new Button { Content = content, Height = RowHeight, Padding = new Thickness(10, 0, 12, 0), Focusable = false };
        // The search moves its one light itself, for pointer and keys alike.
        MenuPointer.SetLeads(row, false);
        MenuPointer.SetRound(row, new CornerRadius(13));
        row.SetResourceReference(StyleProperty, "MenuRow");
        AutomationProperties.SetName(row, place is null ? name : name + " · " + place);
        int index = _rows.Count;
        // A row that slides under a resting pointer is not meant.
        row.MouseMove += (_, _) =>
        {
            if (NativeWindows.PointerPosition == _pointer) return;
            _pointer = null;
            Select(index);
        };
        row.Click += (_, _) => { _selected = index; Use(Keyboard.Modifiers == ModifierKeys.Control); };
        _rows.Add((row, run));
        _results.Children.Add(row);

        async Task Fill()
        {
            var part = await picture is { } source ? new Image { Source = source } : (UIElement)QuestionCard.Emblem("IconApp", 28);
            RenderOptions.SetBitmapScalingMode(part, BitmapScalingMode.HighQuality);
            image.Children.Add(part);
        }
    }

    // The last two folders tell files with the same name apart.
    private static string Place(string path) =>
        string.Join(" › ", (Path.GetDirectoryName(path) ?? "").Split('\\', StringSplitOptions.RemoveEmptyEntries).TakeLast(2));

    private void Select(int index)
    {
        if (_rows.Count == 0) return;
        _selected = Math.Clamp(index, 0, _rows.Count - 1);
        for (int i = 0; i < _rows.Count; i++) MenuPointer.SetOpen(_rows[i].Row, i == _selected);
    }

    private void Use(bool folder)
    {
        if (_rows.Count == 0) return;
        var run = _rows[_selected].Run;
        _leave(() => run(folder));
    }

    private void Key(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case System.Windows.Input.Key.Down: Select(_selected + 1); break;
            case System.Windows.Input.Key.Up: Select(_selected - 1); break;
            case System.Windows.Input.Key.Enter:
                // Faster than the answer: the first file opens as soon as it is there.
                if (_rows.Count == 0 && _waiting) _enter = true;
                else Use(Keyboard.Modifiers == ModifierKeys.Control);
                break;
            case System.Windows.Input.Key.Tab: break;
            default: return;
        }
        e.Handled = true;
    }
}

/// <summary>Opens the search in the middle of the display where the pointer is.</summary>
internal sealed class SearchWorkspace(DockWorkspace dock, Action<string, Exception?> report) : IDisposable
{
    private AppSettings _settings = new();
    private IReadOnlyList<Display> _displays = [];
    private bool _animate;
    private MenuPanel? _panel;
    private long _closed;
    private bool _pressed;

    internal event Action<bool>? Changed;
    internal MenuPanel? Panel => _panel;
    internal SearchView? View { get; private set; }
    /// <summary>Tests own the window, so it closes with them.</summary>
    internal Action<Window>? Created { get; set; }

    public void Update(AppSettings settings, IReadOnlyList<Display> displays, bool animate)
    {
        if (!_displays.SequenceEqual(displays)) _panel?.Dismiss();
        (_settings, _displays, _animate) = (settings, displays, animate);
    }

    /// <summary>The press on the button already closed an open search. The click after it must not open it again.</summary>
    public void Press() => _pressed = _panel?.IsOpen == true || Environment.TickCount64 - _closed < 150;

    public void Click(Display display)
    {
        bool pressed = _pressed;
        _pressed = false;
        if (pressed) _panel?.Dismiss();
        else Open(display);
    }

    public void Toggle()
    {
        if (_panel?.IsOpen == true) { _panel.Dismiss(); return; }
        var display = NativeWindows.PointerPosition is { } at
            ? _displays.FirstOrDefault(item => (item.Bounds ?? item.WorkArea) is var area && at.X >= area.X && at.X < area.X + area.Width && at.Y >= area.Y && at.Y < area.Y + area.Height) : null;
        if ((display ?? _displays.FirstOrDefault(item => item.Primary)) is { } place) Open(place);
    }

    internal void Open(Display display)
    {
        if (_panel is null)
        {
            _panel = new MenuPanel();
            Created?.Invoke(_panel);
            _panel.Dismissed += () =>
            {
                _closed = Environment.TickCount64;
                View?.Leave();
                View = null;
                Changed?.Invoke(false);
            };
        }
        var panel = _panel;
        View = new SearchView(dock, run =>
        {
            panel.Dismiss();
            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Input, run);
        }, report);
        View.Resized += panel.Fit;
        panel.MotionMs = _animate ? Theme.Motion(_settings, 145) : 0;
        panel.Open(display, _settings, View, -1, right: false);
        View.Begin();
        Changed?.Invoke(true);
    }

    public void Dispose()
    {
        _panel?.Close();
        _panel = null;
    }
}
