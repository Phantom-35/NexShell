using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using NexShell.Core;

namespace NexShell.Desktop;

/// <summary>
/// A page of the Island. The window draws its title and tabs, the page supplies content, the actions beside the title
/// and, one level deeper, the name of what is open.
/// </summary>
internal interface IIslandPage
{
    /// <summary>What is open inside the page. The title then becomes the way back.</summary>
    string? Detail { get; }
    void Up();
    UIElement? Actions { get; }
    int MeasuredHeight(int width);
}

/// <summary>Shared building blocks of the Island pages. Content lies directly on the glass, without boxes of its own.</summary>
internal static class IslandParts
{
    /// <summary>One left edge for the title, every row and every field.</summary>
    public const double Inset = 20;
    /// <summary>Highest body before a page scrolls.</summary>
    public const int Tallest = 400;
    public static Thickness Insets => new(Inset, 2, Inset, 18);

    public static readonly Geometry Circle = Parse("M 11,3 A 8,8 0 1 1 10.99,3 Z");
    public static readonly Geometry CircleDone = Parse("M 11,3 A 8,8 0 1 1 10.99,3 Z M 7,11 L 10,14 15,8");

    public static Geometry Parse(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }

    public static TextBlock Title(string text) => new SoftText()
    {
        Text = text, FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
        TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis
    };

    public static TextBlock Muted(string text, double size = 12)
    {
        var label = new SoftText { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        return label;
    }

    /// <summary>Title on the left, optional status or action on the right.</summary>
    public static DockPanel Header(TextBlock title, UIElement? trailing = null)
    {
        var header = new DockPanel { MinHeight = 32, Margin = new Thickness(0, 0, 0, 6) };
        if (trailing is not null)
        {
            DockPanel.SetDock(trailing, Dock.Right);
            if (trailing is FrameworkElement element)
            {
                element.Margin = new Thickness(12, 0, 0, 0);
                element.VerticalAlignment = VerticalAlignment.Center;
            }
            header.Children.Add(trailing);
        }
        header.Children.Add(title);
        return header;
    }

    /// <summary>Related rows, held together by distance alone.</summary>
    public static StackPanel Group(Panel parent, double top = 0)
    {
        var rows = new StackPanel { Margin = new Thickness(0, top, 0, 0) };
        parent.Children.Add(rows);
        return rows;
    }

    public static TextBlock Caption(Panel parent, string text)
    {
        var caption = Muted(text, 13);
        caption.FontWeight = FontWeights.SemiBold;
        caption.Margin = new Thickness(0, 14, 0, 4);
        parent.Children.Add(caption);
        return caption;
    }

    /// <summary>A quiet capsule. Several in a row offer quick choices.</summary>
    public static Button Chip(Panel? parent, string label, Action run, string? icon = null)
    {
        var button = Button(parent, label, run, icon);
        if (icon is null) button.Content = new SoftText { Text = label, FontSize = 13 };
        button.SetResourceReference(FrameworkElement.StyleProperty, "IslandChip");
        button.MinHeight = 0;
        button.Padding = new Thickness(13, 0, 13, 0);
        button.Margin = new Thickness(0, 0, 6, 6);
        return button;
    }

    /// <summary>Marks one chip of a row as the current choice.</summary>
    public static void Choose(Button chip, bool chosen)
    {
        if (chosen) { chip.SetResourceReference(Control.BackgroundProperty, "Text"); chip.SetResourceReference(Control.ForegroundProperty, "IslandInk"); }
        else { chip.ClearValue(Control.BackgroundProperty); chip.ClearValue(Control.ForegroundProperty); }
        if (chip.Content is SoftText label)
            if (chosen) label.SetResourceReference(TextBlock.ForegroundProperty, "IslandInk"); else label.ClearValue(TextBlock.ForegroundProperty);
        AutomationProperties.SetItemStatus(chip, chosen ? Ui.Text("aktiv") : "");
    }

    /// <summary>An empty page names itself, says what belongs here and offers one step.</summary>
    public static StackPanel Empty(Panel parent, string icon, string title, string text, UIElement? action = null)
    {
        var stack = new StackPanel { Margin = new Thickness(12, 18, 12, 10), HorizontalAlignment = HorizontalAlignment.Center };
        var sign = InterfaceIcon.Create(icon, 30);
        sign.StrokeThickness = 1.6;
        sign.SetResourceReference(Shape.StrokeProperty, "Muted");
        stack.Children.Add(sign);
        var head = Title(title);
        head.HorizontalAlignment = HorizontalAlignment.Center;
        head.Margin = new Thickness(0, 10, 0, 0);
        stack.Children.Add(head);
        var note = Muted(text, 13);
        note.TextAlignment = TextAlignment.Center;
        note.MaxWidth = 400;
        note.Margin = new Thickness(0, 4, 0, 0);
        stack.Children.Add(note);
        if (action is FrameworkElement element)
        {
            element.HorizontalAlignment = HorizontalAlignment.Center;
            element.Margin = new Thickness(0, 14, 0, 0);
            stack.Children.Add(element);
        }
        parent.Children.Add(stack);
        return stack;
    }

    public static WrapPanel Actions(Panel parent, double top = 6)
    {
        var row = new WrapPanel { Margin = new Thickness(0, top, 0, 0) };
        parent.Children.Add(row);
        return row;
    }

    public static Button Button(Panel? parent, string label, Action run, string? icon = null)
    {
        var button = new Button { MinHeight = 32, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 4, 0) };
        button.SetResourceReference(FrameworkElement.StyleProperty, "TextAction");
        if (icon is null) button.Content = label;
        else
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            var glyph = InterfaceIcon.Create(icon, 14);
            glyph.Margin = new Thickness(0, 0, 8, 0);
            content.Children.Add(glyph);
            content.Children.Add(new SoftText { Text = label });
            button.Content = content;
        }
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => run();
        parent?.Children.Add(button);
        return button;
    }

    /// <summary>The one main action of a view, in the confirmed Windows accent.</summary>
    public static Button Primary(string label, Action run)
    {
        var text = new SoftText { Text = label, FontSize = 14, FontWeight = FontWeights.SemiBold };
        text.SetResourceReference(TextBlock.ForegroundProperty, "ControlTileText");
        var button = new Button { Content = text };
        button.SetResourceReference(FrameworkElement.StyleProperty, "IslandPrimary");
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => run();
        return button;
    }

    public static Button IconButton(Panel? parent, string label, Geometry icon, Action run)
    {
        var button = new Button { Width = 32, Height = 32, MinHeight = 0, ToolTip = label, Content = Glyph(icon, 14) };
        button.SetResourceReference(FrameworkElement.StyleProperty, "DockIconButton");
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => run();
        parent?.Children.Add(button);
        return button;
    }

    /// <summary>Deleting asks in its own place: the sign turns into the word, a second press does it.</summary>
    public static void Sure(Panel parent, string label, string icon, string answer, Action run)
    {
        var place = new Grid { VerticalAlignment = VerticalAlignment.Center };
        Button ask = null!, confirm = null!;
        long asked = 0;
        var wait = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(4) };
        ask = IconButton(place, label, Icon(icon), () => Show(true));
        // The word appears under the pointer. The second half of a double click is not an answer.
        confirm = Chip(place, answer, () => { if (Environment.TickCount64 - asked < 600) return; Show(false); run(); });
        confirm.Margin = new Thickness(4, 0, 0, 0);
        confirm.Visibility = Visibility.Collapsed;
        ((SoftText)confirm.Content).SetResourceReference(TextBlock.ForegroundProperty, "Warning");
        wait.Tick += (_, _) => Show(false);
        place.Unloaded += (_, _) => wait.Stop();
        parent.Children.Add(place);

        void Show(bool sure)
        {
            wait.Stop();
            ask.Visibility = sure ? Visibility.Collapsed : Visibility.Visible;
            confirm.Visibility = sure ? Visibility.Visible : Visibility.Collapsed;
            if (sure) { asked = Environment.TickCount64; wait.Start(); confirm.Focus(); }
        }
    }

    public static Path Glyph(Geometry data, double size = 16)
    {
        var path = new Path { Width = size, Height = size, Data = data };
        path.SetResourceReference(FrameworkElement.StyleProperty, "InterfaceGlyph");
        return path;
    }

    /// <summary>Marks the current choice like a segment: a lighter field under the text.</summary>
    public static void Select(Button button, bool selected)
    {
        if (selected) button.SetResourceReference(Control.BackgroundProperty, "Hover");
        else button.ClearValue(Control.BackgroundProperty);
        AutomationProperties.SetItemStatus(button, selected ? Ui.Text("aktiv") : "");
    }

    /// <summary>A 40 px row: icon, title and a trailing value.</summary>
    public static Grid Row(Geometry? icon, TextBlock title, UIElement? trailing = null)
    {
        var row = new Grid { MinHeight = 36 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(icon is null ? 0 : 28) });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MaxWidth = 260 });
        if (icon is not null)
        {
            var glyph = Glyph(icon, 15);
            glyph.HorizontalAlignment = HorizontalAlignment.Left;
            glyph.SetResourceReference(Shape.StrokeProperty, "Muted");
            row.Children.Add(glyph);
        }
        title.VerticalAlignment = VerticalAlignment.Center;
        title.TextWrapping = TextWrapping.NoWrap;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.Margin = new Thickness(0, 0, 8, 0);
        Grid.SetColumn(title, 1);
        row.Children.Add(title);
        if (trailing is not null)
        {
            Grid.SetColumn(trailing, 2);
            row.Children.Add(trailing);
        }
        return row;
    }

    public static Geometry Icon(string key) => (Geometry)Application.Current.FindResource(key);

    /// <summary>Body height that shows the content without dead space; taller content scrolls.</summary>
    public static int Height(FrameworkElement content, int width, int minimum, int maximum)
    {
        content.UpdateLayout();
        content.Measure(new Size(Math.Max(160, width - 2), double.PositiveInfinity));
        return (int)Math.Clamp(Math.Ceiling(content.DesiredSize.Height) + 2, minimum, maximum);
    }
}

/// <summary>A text field that says inside what belongs there. An optional answer stands at its right end.</summary>
internal sealed class IslandField : Grid
{
    private readonly TextBlock _hint, _answer;
    private readonly double _left;
    public TextBox Box { get; }

    public IslandField(string hint, int limit, string? icon = null, bool plain = false)
    {
        Height = plain ? 36 : 38;
        // As a row it keeps the columns of the other rows.
        _left = icon is null ? 13 : plain ? 39 : 37;
        // The shared text field applies its padding inside and outside of the text, so each side counts twice.
        Box = new TextBox { MaxLength = limit, FontSize = 14, Padding = new Thickness(_left / 2 - 1.5, 0, 5, 0), VerticalContentAlignment = VerticalAlignment.Center,
            BorderBrush = Brushes.Transparent };
        if (plain)
        {
            Box.Background = Brushes.Transparent;
            Box.MouseEnter += (_, _) => Lit();
            Box.MouseLeave += (_, _) => Lit();
            Box.IsKeyboardFocusedChanged += (_, _) => Lit();
        }
        else Box.SetResourceReference(Control.BackgroundProperty, "IslandDisc");
        AutomationProperties.SetName(Box, hint);
        Children.Add(Box);
        if (icon is not null)
        {
            var sign = InterfaceIcon.Create(icon, 14);
            sign.HorizontalAlignment = HorizontalAlignment.Left;
            sign.VerticalAlignment = VerticalAlignment.Center;
            sign.Margin = new Thickness(plain ? 12 : 13, 0, 0, 0);
            sign.IsHitTestVisible = false;
            sign.SetResourceReference(Shape.StrokeProperty, "Muted");
            Children.Add(sign);
        }
        _hint = IslandParts.Muted(hint, 14);
        _hint.Margin = new Thickness(_left, 0, 12, 0);
        _hint.TextWrapping = TextWrapping.NoWrap;
        _hint.TextTrimming = TextTrimming.CharacterEllipsis;
        _hint.IsHitTestVisible = false;
        Children.Add(_hint);
        _answer = IslandParts.Muted("", 12);
        _answer.HorizontalAlignment = HorizontalAlignment.Right;
        _answer.Margin = new Thickness(0, 0, 12, 0);
        _answer.IsHitTestVisible = false;
        _answer.TextWrapping = TextWrapping.NoWrap;
        AutomationProperties.SetLiveSetting(_answer, AutomationLiveSetting.Polite);
        Children.Add(_answer);
        Box.TextChanged += (_, _) => Paint();
        Paint();

        void Lit()
        {
            if (Box.IsMouseOver || Box.IsKeyboardFocused) Box.SetResourceReference(Control.BackgroundProperty, "ListHover");
            else Box.Background = Brushes.Transparent;
        }
    }

    public string Hint { set { _hint.Text = value; } }

    public string Answer
    {
        set
        {
            _answer.Text = value;
            // The typed line never runs below the answer.
            _answer.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Box.Padding = new Thickness(_left / 2 - 1.5, 0, value.Length > 0 ? _answer.DesiredSize.Width / 2 + 5 : 5, 0);
        }
    }

    private void Paint() => _hint.Visibility = Box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>Text written straight onto the glass, without a field around it.</summary>
internal sealed class PlainField : Grid
{
    public TextBox Box { get; }
    private readonly SoftText _hint;
    public FontWeight FontWeight { set => Box.FontWeight = _hint.FontWeight = value; }

    public PlainField(string text, int limit, double size, string hint, bool many)
    {
        Box = new TextBox { Text = text, MaxLength = limit, FontSize = size, Padding = new Thickness(0), BorderThickness = new Thickness(0), Background = Brushes.Transparent,
            TextWrapping = TextWrapping.Wrap, AcceptsReturn = many, MinHeight = many ? 72 : size * 1.6, VerticalContentAlignment = many ? VerticalAlignment.Top : VerticalAlignment.Center };
        AutomationProperties.SetName(Box, hint);
        _hint = new SoftText { Text = hint, FontSize = size, IsHitTestVisible = false, Margin = new Thickness(2, 0, 0, 0), VerticalAlignment = many ? VerticalAlignment.Top : VerticalAlignment.Center };
        _hint.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        Children.Add(_hint);
        Children.Add(Box);
        Box.TextChanged += (_, _) => Paint();
        Paint();
    }

    private void Paint() => _hint.Visibility = Box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>One entry of a list: sign, title, a second line and a note. Its tools replace the note while the pointer rests on it.</summary>
internal sealed class IslandRow : Grid
{
    private readonly StackPanel _tools = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    private readonly Grid _text = new();
    public Button Surface { get; }
    public TextBlock Title { get; }
    public TextBlock Note { get; }

    public IslandRow(string title, string? detail = null, string? note = null, Action? open = null)
    {
        Height = detail is null ? 40 : 52;
        Margin = new Thickness(-10, 0, -10, 0);
        Title = new SoftText { Text = title, FontSize = 14, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };
        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        lines.Children.Add(Title);
        if (detail is not null)
        {
            Title.FontWeight = FontWeights.SemiBold;
            var second = IslandParts.Muted(detail, 12);
            second.TextWrapping = TextWrapping.NoWrap;
            second.TextTrimming = TextTrimming.CharacterEllipsis;
            second.Margin = new Thickness(0, 1, 0, 0);
            lines.Children.Add(second);
        }
        Note = IslandParts.Muted(note ?? "", 13);
        Note.TextWrapping = TextWrapping.NoWrap;
        Note.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
        Note.Margin = new Thickness(14, 0, 0, 0);
        _text.ColumnDefinitions.Add(new ColumnDefinition());
        _text.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _text.Children.Add(lines);
        SetColumn(Note, 1);
        _text.Children.Add(Note);
        Surface = new Button { Content = _text, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, Padding = new Thickness(10, 0, 10, 0) };
        Surface.SetResourceReference(StyleProperty, "TextAction");
        AutomationProperties.SetName(Surface, string.Join(" · ", new[] { title, detail, note }.Where(part => !string.IsNullOrEmpty(part))));
        if (open is null) { Surface.Cursor = null; Surface.Focusable = false; Surface.IsHitTestVisible = false; }
        else Surface.Click += (_, _) => open();
        Children.Add(Surface);
        Children.Add(_tools);
        MouseEnter += (_, _) => Reveal();
        MouseLeave += (_, _) => Reveal();
        IsKeyboardFocusWithinChanged += (_, _) => Reveal();
        // Without a surface of its own a row still notices the pointer.
        Background = Brushes.Transparent;
    }

    public IslandRow Lead(UIElement sign, double width = 30)
    {
        if (sign is FrameworkElement element)
        {
            element.HorizontalAlignment = HorizontalAlignment.Left;
            element.VerticalAlignment = VerticalAlignment.Center;
            element.Margin = new Thickness(element is Button ? 1 : 10, 0, 0, 0);
            if (element is not Button) element.IsHitTestVisible = false;
        }
        Children.Add(sign);
        Surface.Padding = new Thickness(10 + width, 0, 10, 0);
        return this;
    }

    public IslandRow Lead(string icon)
    {
        var sign = InterfaceIcon.Create(icon, 17);
        sign.SetResourceReference(Shape.StrokeProperty, "Muted");
        return Lead(sign);
    }

    public Button Tool(string label, string icon, Action run)
    {
        var button = IslandParts.IconButton(_tools, label, IslandParts.Icon(icon), run);
        _tools.Margin = new Thickness(0, 0, 4, 0);
        return button;
    }

    private bool _held;

    /// <summary>The note just answered a press, so the tools leave it on screen until the pointer returns.</summary>
    public void HoldNote() { _held = true; Reveal(); }

    private void Reveal()
    {
        if (_tools.Children.Count == 0) return;
        if (!IsMouseOver) _held = false;
        bool show = !_held && (IsMouseOver || IsKeyboardFocusWithin && FocusCue.Current.Keyboard);
        _tools.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        Note.Visibility = show ? Visibility.Hidden : Visibility.Visible;
        // The title ends where the tools begin.
        double room = show ? Math.Max(0, _tools.Children.Count * 32 + 4 - Note.ActualWidth - 14) : 0;
        _text.Margin = new Thickness(0, 0, room, 0);
    }
}

/// <summary>One typed line that becomes a task, a reminder or a timer.</summary>
internal sealed class QuickLine : Grid
{
    private readonly IslandField _field;
    private readonly DispatcherTimer _confirm = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2.2) };
    private bool _tasks, _timer, _busy;

    /// <summary>Takes the entry. An answer is the reason why it was not saved.</summary>
    public event Func<QuickEntry, string?>? Added;
    public event Action? KeyboardWanted, KeyboardDone;
    public bool Typing => _field.Box.IsKeyboardFocusWithin;

    /// <param name="plain">The line is the last row of a list and looks like one.</param>
    public QuickLine(bool plain = false)
    {
        _field = new(Ui.Text("Aufgabe oder Timer hinzufügen"), QuickEntry.Limit, "IconPlus", plain);
        Children.Add(_field);
        _field.Box.PreviewMouseLeftButtonDown += (_, _) => KeyboardWanted?.Invoke();
        _field.Box.TextChanged += (_, _) => { _confirm.Stop(); Paint(); };
        _field.Box.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; Submit(); }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (_field.Box.Text.Length > 0) _field.Box.Clear();
                else KeyboardDone?.Invoke();
            }
        };
        _confirm.Tick += (_, _) => { _confirm.Stop(); Paint(); };
        Unloaded += (_, _) => _confirm.Stop();
    }

    public void Allow(bool tasks, bool timer, bool busy)
    {
        (_tasks, _timer, _busy) = (tasks, timer, busy);
        _field.Hint = Ui.Text(tasks && timer ? "Aufgabe oder „10 min Pizza“" : tasks ? "Neue Aufgabe, zum Beispiel „Freitag Bericht“" : "„10 min Pizza“");
        Paint();
    }

    public new void Focus() => _field.Box.Focus();

    private void Paint()
    {
        if (!_confirm.IsEnabled) _field.Answer = Read() is { } entry ? Meaning(entry) : "";
    }

    private QuickEntry? Read()
    {
        var now = DateTimeOffset.Now;
        if (QuickEntry.Parse(_field.Box.Text, now) is not { } entry) return null;
        if (entry.TimerSeconds is null) return _tasks ? entry : null;
        // One timer runs at a time. The next one becomes a reminder at the same moment.
        return _timer && !_busy ? entry : _tasks ? entry.AsReminder(now, Ui.Text("Timer")) : null;
    }

    private static string Meaning(QuickEntry entry)
    {
        if (entry.TimerSeconds is int seconds)
            return seconds % 60 == 0 ? Ui.Format("Timer · {0} min", seconds / 60) : Ui.Format("Timer · {0} s", seconds);
        if (entry.Due is null) return Ui.Text("Aufgabe");
        string when = DayPanel.When(new(DayRowKind.Task, "", entry.RemindAt, entry.Due, false, null));
        return Ui.Format(entry.RemindAt is null ? "Aufgabe · {0}" : "Erinnerung · {0}", when);
    }

    private void Submit()
    {
        if (Read() is not { } entry) return;
        string done = Meaning(entry);
        string? refused = Added?.Invoke(entry);
        // What could not be saved stays in the line.
        if (refused is null) _field.Box.Clear();
        _confirm.Stop();
        _confirm.Start();
        _field.Answer = refused is null ? "✓ " + done : Ui.Text(refused);
    }
}
