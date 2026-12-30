using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using NexShell.Core;

namespace NexShell.Desktop;

internal sealed record DayView(DayRow[] Rows, string? Download, WidgetView? Invite, bool Entry, bool TimerBusy, bool Tasks, bool Timer);

/// <summary>What matters today, and one line to add something. Used below the clock and below the player.</summary>
internal sealed class DayPanel : StackPanel
{
    private readonly StackPanel _rows = new();
    private readonly QuickLine _entry = new(plain: true) { Margin = new Thickness(-10, 0, -10, 0) };
    private string? _signature;

    public event Action<DayRow>? Opened;
    public event Action<Guid>? Completed;
    public event Func<QuickEntry, string?>? Added;
    public event Action<WidgetView>? InviteOpened, InviteDismissed;
    public event Action? DownloadOpened, KeyboardWanted, KeyboardDone;

    public bool Typing => _entry.Typing;

    public DayPanel()
    {
        Children.Add(_rows);
        _entry.KeyboardWanted += () => KeyboardWanted?.Invoke();
        _entry.KeyboardDone += () => KeyboardDone?.Invoke();
        _entry.Added += entry => Added?.Invoke(entry);
        Children.Add(_entry);
    }

    public void FocusEntry() { if (_entry.IsVisible) _entry.Focus(); }

    public bool Paint(DayView view)
    {
        bool entryChanged = (_entry.Visibility == Visibility.Visible) != view.Entry;
        _entry.Visibility = view.Entry ? Visibility.Visible : Visibility.Collapsed;
        _entry.Allow(view.Tasks, view.Timer, view.TimerBusy);
        // Rows with the same content stay, so a refresh never interrupts a click.
        string signature = $"{Ui.Revision}|{DateTime.Today:d}|{view.Download}|{view.Invite}|" + string.Join('|', view.Rows.Select(row => row.ToString()));
        if (_signature != signature)
        {
            _signature = signature;
            _rows.Children.Clear();
            if (view.Download is { } file)
                Row("IconFolder", file, Ui.Text("Fertig geladen"), Ui.Format("{0} im Ordner zeigen", file), () => DownloadOpened?.Invoke());
            foreach (var row in view.Rows) Plan(row);
            if (view.Invite is { } invite) Invite(invite);
            return true;
        }
        return entryChanged;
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
        var line = new Grid { Height = 36, Margin = new Thickness(-10, 0, -10, 0) };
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
            Padding = new Thickness(39, 0, trailing + 2, 0), ToolTip = title, Height = 36 };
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
            glyph.Margin = new Thickness(10.5, 0, 0, 0);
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
}
