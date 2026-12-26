using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using NexShell.Core;

namespace NexShell.Desktop;

internal sealed record DayView(DayRow[] Rows, string? Download, string? Media, WidgetView? Invite, bool Entry, bool TimerBusy, bool Tasks, bool Timer);

/// <summary>What matters today, and one line to add something. Used below the clock and below the player.</summary>
internal sealed class DayPanel : StackPanel
{
    private readonly StackPanel _rows = new();
    private readonly Grid _entry = new() { Height = 38, Margin = new Thickness(0, 6, 0, 4) };
    private readonly TextBox _input = new() { MaxLength = QuickEntry.Limit, FontSize = 14, Padding = new Thickness(17, 0, 5, 0), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly TextBlock _hint = IslandParts.Muted("", 14), _meaning = IslandParts.Muted("", 12);
    private readonly DispatcherTimer _confirm = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2.2) };
    private DayView? _shown;
    private string? _signature;

    public event Action<DayRow>? Opened;
    public event Action<Guid>? Completed;
    public event Action<QuickEntry>? Added;
    public event Action<WidgetView>? InviteOpened, InviteDismissed;
    public event Action? DownloadOpened, MediaOpened, KeyboardWanted, KeyboardDone;

    public bool Typing => _input.IsKeyboardFocusWithin;

    public DayPanel()
    {
        Children.Add(_rows);
        _input.SetResourceReference(Control.BackgroundProperty, "ControlTile");
        _input.BorderBrush = Brushes.Transparent;
        _entry.Children.Add(_input);
        var plus = InterfaceIcon.Create("IconPlus", 14);
        plus.HorizontalAlignment = HorizontalAlignment.Left;
        plus.VerticalAlignment = VerticalAlignment.Center;
        plus.Margin = new Thickness(13, 0, 0, 0);
        plus.IsHitTestVisible = false;
        plus.SetResourceReference(Shape.StrokeProperty, "Muted");
        _entry.Children.Add(plus);
        _hint.Margin = new Thickness(37, 0, 12, 0);
        _hint.TextWrapping = TextWrapping.NoWrap;
        _hint.TextTrimming = TextTrimming.CharacterEllipsis;
        _hint.IsHitTestVisible = false;
        _entry.Children.Add(_hint);
        _meaning.HorizontalAlignment = HorizontalAlignment.Right;
        _meaning.Margin = new Thickness(0, 0, 12, 0);
        _meaning.IsHitTestVisible = false;
        _meaning.TextWrapping = TextWrapping.NoWrap;
        AutomationProperties.SetLiveSetting(_meaning, AutomationLiveSetting.Polite);
        _entry.Children.Add(_meaning);
        Children.Add(_entry);

        _input.PreviewMouseLeftButtonDown += (_, _) => KeyboardWanted?.Invoke();
        _input.TextChanged += (_, _) => { _confirm.Stop(); PaintEntry(); };
        _input.IsKeyboardFocusWithinChanged += (_, _) => PaintEntry();
        _input.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; Submit(); }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (_input.Text.Length > 0) _input.Clear();
                else KeyboardDone?.Invoke();
            }
        };
        _confirm.Tick += (_, _) => { _confirm.Stop(); PaintEntry(); };
        Unloaded += (_, _) => _confirm.Stop();
    }

    public void FocusEntry() { if (_entry.IsVisible) _input.Focus(); }

    public void Paint(DayView view)
    {
        _shown = view;
        _entry.Visibility = view.Entry ? Visibility.Visible : Visibility.Collapsed;
        _hint.Text = Ui.Text(view is { Tasks: true, Timer: true } ? "Aufgabe oder „10 min Pizza“" : view.Tasks ? "Neue Aufgabe" : "„10 min Pizza“");
        AutomationProperties.SetName(_input, Ui.Text("Aufgabe oder Timer hinzufügen"));
        // Rows with the same content stay, so a refresh never interrupts a click.
        string signature = $"{Ui.Revision}|{DateTime.Today:d}|{view.Download}|{view.Media}|{view.Invite}|" + string.Join('|', view.Rows.Select(row => row.ToString()));
        if (_signature != signature)
        {
            _signature = signature;
            _rows.Children.Clear();
            if (view.Download is { } file)
                Row("IconFolder", file, Ui.Text("Fertig geladen"), Ui.Format("{0} im Ordner zeigen", file), () => DownloadOpened?.Invoke());
            if (view.Media is { } song)
                Row("IconMusic", song, Ui.Text("Pausiert"), Ui.Text("Player öffnen"), () => MediaOpened?.Invoke());
            foreach (var row in view.Rows) Plan(row);
            if (view.Invite is { } invite) Invite(invite);
        }
        PaintEntry();
    }

    private void Plan(DayRow row)
    {
        string when = When(row);
        if (row.Task is not Guid id)
        {
            Row("IconCalendar", row.Title.Length > 0 ? row.Title : Ui.Text("Termin"), when, Ui.Text("Kalender öffnen"), () => Opened?.Invoke(row));
            return;
        }
        var line = Row(null, row.Title, when, Ui.Text("Aufgaben öffnen"), () => Opened?.Invoke(row), row.Late);
        var circle = IslandParts.Glyph(IslandParts.Circle, 18);
        circle.SetResourceReference(Shape.StrokeProperty, "Muted");
        var tick = new Button { Width = 34, Height = 34, MinHeight = 0, Content = circle, ToolTip = Ui.Text("Erledigt"), HorizontalAlignment = HorizontalAlignment.Left };
        tick.SetResourceReference(StyleProperty, "DockIconButton");
        AutomationProperties.SetName(tick, Ui.Format("{0} erledigen", row.Title));
        tick.Click += (_, _) =>
        {
            // The mark is seen before the row leaves.
            tick.IsHitTestVisible = false;
            circle.Data = IslandParts.CircleDone;
            circle.SetResourceReference(Shape.StrokeProperty, "Accent");
            line.Opacity = .55;
            var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(420) };
            wait.Tick += (_, _) => { wait.Stop(); Completed?.Invoke(id); };
            wait.Start();
        };
        line.Children.Add(tick);
    }

    private void Invite(WidgetView view)
    {
        bool weather = view == WidgetView.Weather;
        var line = Row(weather ? "IconAppearance" : "IconCalendar", Ui.Text(weather ? "Wetter für deinen Ort zeigen" : "Kalender verbinden"), "",
            Ui.Text("Einrichten"), () => InviteOpened?.Invoke(view), trailing: 38);
        var close = IslandParts.IconButton(line, Ui.Text("Nicht mehr anzeigen"), IslandParts.Icon("IconClose"), () => InviteDismissed?.Invoke(view));
        ((Path)close.Content).Width = ((Path)close.Content).Height = 10;
        close.HorizontalAlignment = HorizontalAlignment.Right;
    }

    private Grid Row(string? icon, string title, string detail, string help, Action open, bool late = false, double trailing = 8)
    {
        var line = new Grid { Height = 36, Margin = new Thickness(-8, 0, -8, 0) };
        var name = new SoftText { Text = title, FontSize = 14, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };
        var note = IslandParts.Muted(detail, 13);
        note.TextWrapping = TextWrapping.NoWrap;
        note.Margin = new Thickness(12, 0, 0, 0);
        if (late) note.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        var content = new DockPanel();
        DockPanel.SetDock(note, Dock.Right);
        content.Children.Add(note);
        content.Children.Add(name);
        var button = new Button { Content = content, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(37, 0, trailing, 0), ToolTip = title, Height = 36 };
        button.SetResourceReference(StyleProperty, "TextAction");
        AutomationProperties.SetName(button, detail.Length > 0 ? $"{title} · {detail}" : title);
        AutomationProperties.SetHelpText(button, help);
        button.Click += (_, _) => open();
        line.Children.Add(button);
        if (icon is not null)
        {
            var glyph = InterfaceIcon.Create(icon, 17);
            glyph.HorizontalAlignment = HorizontalAlignment.Left;
            glyph.VerticalAlignment = VerticalAlignment.Center;
            glyph.Margin = new Thickness(8.5, 0, 0, 0);
            glyph.IsHitTestVisible = false;
            glyph.SetResourceReference(Shape.StrokeProperty, "Muted");
            line.Children.Add(glyph);
        }
        _rows.Children.Add(line);
        return line;
    }

    internal static string When(DayRow row)
    {
        var culture = CultureInfo.CurrentCulture;
        var today = DateOnly.FromDateTime(DateTime.Today);
        string time = row.When is { } at ? at.ToLocalTime().ToString("t", culture) : "";
        if (row.Day is not { } day) return "";
        if (row.Late) return day == today ? time : Ui.Text("Überfällig");
        string date = day == today ? time.Length > 0 ? "" : Ui.Text("Heute") : day == today.AddDays(1) ? Ui.Text("Morgen")
            : day.ToString(day < today.AddDays(7) ? "dddd" : "d", culture);
        return string.Join(" ", new[] { date, time }.Where(part => part.Length > 0));
    }

    private void PaintEntry()
    {
        _hint.Visibility = _input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_confirm.IsEnabled) return;
        _meaning.Text = Read() is { } entry ? Meaning(entry) : "";
        // The typed line never runs below the explanation.
        _meaning.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        // The shared text field applies its padding inside and outside of the text, so each side counts twice.
        double right = _meaning.Text.Length > 0 ? _meaning.DesiredSize.Width + 10 : 10;
        _input.Padding = new Thickness(17, 0, right / 2, 0);
    }

    private QuickEntry? Read()
    {
        var now = DateTimeOffset.Now;
        if (_shown is not { } view || QuickEntry.Parse(_input.Text, now) is not { } entry) return null;
        if (entry.TimerSeconds is null) return view.Tasks ? entry : null;
        // One timer runs at a time. The next one becomes a reminder at the same moment.
        return view.Timer && !view.TimerBusy ? entry : view.Tasks ? entry.AsReminder(now, Ui.Text("Timer")) : null;
    }

    private static string Meaning(QuickEntry entry)
    {
        if (entry.TimerSeconds is int seconds)
            return seconds % 60 == 0 ? Ui.Format("Timer · {0} min", seconds / 60) : Ui.Format("Timer · {0} s", seconds);
        if (entry.Due is null) return Ui.Text("Aufgabe");
        string when = When(new(DayRowKind.Task, "", entry.RemindAt, entry.Due, false, null));
        return Ui.Format(entry.RemindAt is null ? "Aufgabe · {0}" : "Erinnerung · {0}", when);
    }

    private void Submit()
    {
        if (Read() is not { } entry) return;
        string done = Meaning(entry);
        _input.Clear();
        _confirm.Start();
        _meaning.Text = "✓ " + done;
        Added?.Invoke(entry);
    }
}
