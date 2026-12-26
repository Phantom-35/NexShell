using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Shapes;
using Microsoft.Win32;
using NexShell.Core;

namespace NexShell.Desktop;

/// <summary>Weather, calendar, timer and world clock. Setting something up is one line on the page itself.</summary>
internal sealed class WidgetPanel : UserControl, IDisposable, IIslandPage
{
    private readonly WidgetWorkspace _work;
    private readonly ProductivityWorkspace _productivity;
    private readonly Action _back;
    private readonly Action _keyboard;
    private readonly StackPanel _setup = new();
    private readonly StackPanel _data = new();
    private readonly StackPanel _root;
    private readonly ScrollViewer _scroll;
    private bool _disposed, _built, _adding;
    private int _width = 500, _height;
    private TextBlock? _time, _name;
    private IslandRing? _ring;
    private Button? _play, _end;
    private WrapPanel? _choices;
    private (FocusPhase Phase, int Minutes) _choice;
    public WidgetView View { get; private set; }
    public event Action? ViewChanged;
    public event Func<QuickEntry, string?>? EntryAdded;

    public string? Detail => View == WidgetView.Weather ? _adding ? Ui.Text("Ort ändern") : City(_work.Options.Location?.Name) ?? Ui.Text("Wetter")
        : View == WidgetView.WorldClock && _adding ? Ui.Text("Stadt hinzufügen") : null;
    public UIElement? Actions { get; private set; }

    public WidgetPanel(WidgetWorkspace work, ProductivityWorkspace productivity, Action back, Action keyboard)
    {
        (_work, _productivity, _back, _keyboard) = (work, productivity, back, keyboard);
        _root = new StackPanel { Margin = IslandParts.Insets };
        _root.Children.Add(_setup);
        _root.Children.Add(_data);
        Content = _scroll = new ScrollViewer { Content = _root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        _work.DataChanged += PaintData;
        _work.TimerChanged += PaintTimer;
        _productivity.Changed += ChangedProductivity;
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            Up();
        };
        AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((_, e) =>
        {
            for (var node = e.OriginalSource as DependencyObject; node is not null && node != this;
                 node = node is System.Windows.Media.Visual ? System.Windows.Media.VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node))
                if (node is TextBox) { _keyboard(); break; }
        }), true);
    }

    public static string Title(WidgetView view) => view switch
    {
        WidgetView.Weather => "Wetter", WidgetView.Calendar => "Kalender", WidgetView.WorldClock => "Weltuhr",
        WidgetView.Focus => "Timer", _ => "Heute"
    };

    public static string PhaseName(FocusPhase phase) => phase switch
    {
        FocusPhase.ShortBreak => "Kurze Pause", FocusPhase.LongBreak => "Lange Pause", FocusPhase.Timer => "Timer", _ => "Fokus"
    };

    public static string Duration(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";

    public void FocusNavigation()
    {
        if (Boxes(_setup).FirstOrDefault() is { } box) box.Focus();
        else MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    public void Up()
    {
        if (_adding && (View != WidgetView.Weather || _work.Options.Location is not null)) { _adding = false; Rebuild(); }
        else _back();
    }

    public void Show(WidgetView view)
    {
        if (!_work.Options.Shows(view) || _built && View == view) return;
        _built = true;
        _adding = false;
        View = view;
        _work.Show(view);
        Rebuild();
    }

    private void Rebuild()
    {
        if (_disposed) return;
        _setup.Children.Clear();
        _data.Children.Clear();
        Actions = null;
        (_time, _name, _ring, _play, _end, _choices) = (null, null, null, null, null, null);
        switch (View)
        {
            case WidgetView.Weather: WeatherSetup(); break;
            case WidgetView.Calendar: CalendarSetup(); break;
            case WidgetView.WorldClock: ClockSetup(); break;
            case WidgetView.Focus: TimerPage(); break;
        }
        _configured = Configured;
        _scroll.ScrollToTop();
        PaintData();
        PaintTimer();
        ViewChanged?.Invoke();
    }

    private object? _configured;
    private object? Configured => View switch
    {
        WidgetView.Weather => _work.Options.Location, WidgetView.Calendar => _work.Options.HasCalendar,
        WidgetView.WorldClock => _work.Options.Zones.Length < 8, _ => null
    };

    private void ChangedProductivity(ProductivityModule module)
    {
        if (module == ProductivityModule.Tasks && View == WidgetView.Calendar) PaintData();
    }

    private void PaintData()
    {
        if (_disposed || !_built || View == WidgetView.Focus) return;
        // A chosen city or a connected calendar turns the setup into the page.
        if (!Equals(_configured, Configured)) { _adding = false; Rebuild(); return; }
        _data.Children.Clear();
        switch (View)
        {
            case WidgetView.Weather: PaintWeather(); break;
            case WidgetView.Calendar: PaintCalendar(); break;
            case WidgetView.WorldClock: PaintClocks(); break;
        }
        Resize();
    }

    private void Resize()
    {
        int height = MeasuredHeight(_width);
        if (height == _height) return;
        _height = height;
        ViewChanged?.Invoke();
    }

    public int MeasuredHeight(int width)
    {
        _width = width;
        return IslandParts.Height(_root, width, 150, IslandParts.Tallest);
    }

    // Weather

    private void WeatherSetup()
    {
        if (_work.Options.Location is not null && !_adding)
        {
            Actions = IslandParts.IconButton(null, Ui.Text("Ort ändern"), IslandParts.Icon("IconSearch"), () => { _adding = true; Rebuild(); FocusNavigation(); });
            return;
        }
        _adding = true;
        var query = new IslandField(Ui.Text("Stadt suchen"), 80, "IconSearch") { Margin = new Thickness(0, 4, 0, 6) };
        _setup.Children.Add(query);
        var results = new StackPanel();
        _setup.Children.Add(results);
        var note = Note(_setup, Ui.Text("Die Städtesuche sendet den Suchtext an Open-Meteo. Für Vorhersagen werden die gewählten Koordinaten gesendet."));
        note.Margin = new Thickness(0, 10, 0, 0);
        if (_work.Options.Location is not null)
        {
            var forget = IslandParts.Chip(_setup, Ui.Text("Standort entfernen"), () => { _work.Set(_work.Options with { Location = null }); _work.ClearWeather(); });
            forget.HorizontalAlignment = HorizontalAlignment.Left;
            forget.Margin = new Thickness(0, 12, 0, 0);
        }
        bool busy = false;
        query.Box.KeyDown += async (_, e) =>
        {
            if (e.Key != Key.Enter || busy) return;
            e.Handled = true;
            string input = query.Box.Text;
            if (input.Trim().Length < 2) return;
            busy = true;
            query.Answer = Ui.Text("Sucht …");
            try
            {
                var places = await _work.Search(input);
                if (Gone()) return;
                results.Children.Clear();
                if (places is null || places.Length == 0) Note(results, Ui.Text(places is null ? "Suche abgebrochen." : "Keine passenden Städte."));
                foreach (var place in places ?? [])
                {
                    var parts = place.Name.Split(',', 2, StringSplitOptions.TrimEntries);
                    results.Children.Add(new IslandRow(parts[0], note: parts.Length > 1 ? parts[1] : "", open: () =>
                    {
                        _work.Set(_work.Options with { Location = place });
                        if (_adding) { _adding = false; Rebuild(); }
                    }));
                }
            }
            catch (Exception ex) when (WidgetWorkspace.Recoverable(ex))
            {
                if (Gone()) return;
                results.Children.Clear();
                Note(results, Ui.Text("Städtesuche nicht verfügbar."));
            }
            finally { busy = false; if (!Gone()) { query.Answer = ""; Resize(); } }

            bool Gone() => _disposed || !_setup.Children.Contains(results);
        };
    }

    private void PaintWeather()
    {
        if (_adding) { WeatherCredit(_data); return; }
        var now = DateTimeOffset.UtcNow;
        if (_work.Weather is not { } report || !report.Matches(report.Place, now))
        {
            Note(_data, Ui.Text(_work.WeatherMessage ?? "Keine Wetterdaten")).Margin = new Thickness(0, 8, 0, 0);
            WeatherCredit(_data);
            return;
        }
        var zone = WidgetClock.FindZone(report.Zone) ?? TimeZoneInfo.Utc;
        var today = report.Days.FirstOrDefault(day => day.Date == DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime));

        var current = new Grid { Height = 78 };
        var side = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        var left = new StackPanel { Orientation = Orientation.Horizontal };
        var degrees = Label($"{report.Celsius:0}°", 64, strong: true);
        degrees.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
        degrees.Margin = new Thickness(0, -10, 18, 0);
        left.Children.Add(degrees);
        left.Children.Add(WeatherIcon(report.Code, 40));
        current.Children.Add(left);
        foreach (var (line, strong) in new (string?, bool)[]
        {
            (Ui.Text(WeatherName(report.Code)), true),
            (today is null ? null : Ui.Format("{0}° bis {1}°, gefühlt {2}°", $"{today.Low:0}", $"{today.High:0}", $"{report.Feels:0}"), false),
            (Ui.Format("Wind {0} km/h", $"{report.Wind:0}"), false)
        })
        {
            if (line is null) continue;
            var text = Label(line, strong ? 15 : 13, muted: !strong, strong: strong);
            text.HorizontalAlignment = HorizontalAlignment.Right;
            text.Margin = new Thickness(0, 1, 0, 1);
            side.Children.Add(text);
        }
        current.Children.Add(side);
        _data.Children.Add(current);

        var hours = report.Hours.Where(h => h.Time >= now.AddHours(-1)).Take(7).ToArray();
        if (hours.Length > 0)
        {
            var strip = new UniformGrid { Rows = 1, Margin = new Thickness(-12, 14, -12, 12) };
            _data.Children.Add(strip);
            foreach (var hour in hours)
            {
                var cell = new StackPanel();
                strip.Children.Add(cell);
                Center(cell, TimeZoneInfo.ConvertTime(hour.Time, zone).ToString("t"), 12, muted: true);
                var icon = WeatherIcon(hour.Code, 20);
                icon.Margin = new Thickness(0, 8, 0, 6);
                cell.Children.Add(icon);
                Center(cell, $"{hour.Celsius:0}°", 14);
                Center(cell, hour.Rain is int rain and >= 10 ? $"{rain} %" : "", 12, accent: true);
            }
        }

        // One shared scale from the coldest to the warmest day.
        double low = report.Days.Select(day => day.Low).DefaultIfEmpty().Min(), high = report.Days.Select(day => day.High).DefaultIfEmpty().Max();
        foreach (var day in report.Days)
        {
            var row = new Grid { Height = 34 };
            foreach (double width in new double[] { 96, 34, 52, 40, 0, 40 })
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = width == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(width) });
            Put(Label(day.Date == today?.Date ? Ui.Text("Heute") : day.Date.ToString("dddd", CultureInfo.CurrentCulture), 14), 0);
            var sign = WeatherIcon(day.Code, 18);
            sign.HorizontalAlignment = HorizontalAlignment.Left;
            Put(sign, 1);
            var wet = Label(day.Rain is int rain and >= 10 ? $"{rain} %" : "", 12);
            wet.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
            Put(wet, 2);
            Put(Right(Label($"{day.Low:0}°", 14, muted: true)), 3);
            Put(new RangeBar(low, high, day.Low, day.High) { Margin = new Thickness(12, 0, 8, 0) }, 4);
            Put(Right(Label($"{day.High:0}°", 14)), 5);
            _data.Children.Add(row);

            void Put(UIElement element, int column) { Grid.SetColumn(element, column); row.Children.Add(element); }
        }
        var when = Note(_data, (report.Stale(now) ? Ui.Text("Veraltet") + ", " : "") + Ui.Format("Aktualisiert {0:g}", TimeZoneInfo.ConvertTime(report.Fetched, zone)), 12);
        when.Margin = new Thickness(0, 12, 0, 0);
        if (_work.WeatherMessage is { } message) Note(_data, Ui.Text(message), 12);
        WeatherCredit(_data);

        static TextBlock Right(TextBlock text) { text.HorizontalAlignment = HorizontalAlignment.Right; text.Typography.NumeralAlignment = FontNumeralAlignment.Tabular; return text; }
        static void Center(Panel cell, string value, double size, bool muted = false, bool accent = false)
        {
            var text = Label(value, size, muted);
            text.HorizontalAlignment = HorizontalAlignment.Center;
            if (accent) text.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
            cell.Children.Add(text);
        }
    }

    /// <summary>The span of one day inside the span of the whole week.</summary>
    private sealed class RangeBar(double low, double high, double from, double to) : FrameworkElement
    {
        protected override void OnRender(System.Windows.Media.DrawingContext dc)
        {
            if (ActualWidth < 8) return;
            double span = Math.Max(1, high - low), y = ActualHeight / 2 - 2.5;
            double start = (from - low) / span * ActualWidth, end = (to - low) / span * ActualWidth;
            if (end - start < 8) { start = Math.Clamp((start + end) / 2 - 4, 0, ActualWidth - 8); end = start + 8; }
            dc.DrawRoundedRectangle(TryFindResource("IslandTrack") as System.Windows.Media.Brush, null, new Rect(0, y, ActualWidth, 5), 2.5, 2.5);
            dc.DrawRoundedRectangle(TryFindResource("Accent") as System.Windows.Media.Brush, null, new Rect(start, y, end - start, 5), 2.5, 2.5);
        }
    }

    private void WeatherCredit(Panel parent)
    {
        // Links carry their own colours, so this line stays a plain TextBlock.
        var credit = new TextBlock { FontSize = 12 };
        credit.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        parent.Children.Add(credit);
        credit.Margin = new Thickness(0, 14, 0, 0);
        credit.Inlines.Add(Link("Open-Meteo", "https://open-meteo.com/"));
        credit.Inlines.Add(" · ");
        credit.Inlines.Add(Link("GeoNames", "https://www.geonames.org/"));
        credit.Inlines.Add(" · ");
        credit.Inlines.Add(Link("CC BY 4.0", "https://creativecommons.org/licenses/by/4.0/"));
        credit.Inlines.Add(" · " + Ui.Text("Gerundete Anzeigewerte"));

        static Hyperlink Link(string title, string address)
        {
            var link = new Hyperlink(new Run(title)) { NavigateUri = new Uri(address), ToolTip = address };
            link.SetResourceReference(TextElement.ForegroundProperty, "Accent");
            link.RequestNavigate += (_, evt) =>
            {
                evt.Handled = true;
                try { using var browser = Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { link.ToolTip = address; }
            };
            return link;
        }
    }

    private static string? City(string? place) => place?.Split(',')[0].Trim() is { Length: > 0 } city ? city : null;
    private const string Cloud = "M 6,17 H 16 A 4,4 0 0 0 16.5,9 A 5.5,5.5 0 0 0 6,10 A 3.5,3.5 0 0 0 6,17 Z";
    private static readonly System.Windows.Media.Geometry CloudShape = IslandParts.Parse(Cloud),
        FogShape = IslandParts.Parse("M 3,7 H 19 M 5,11 H 17 M 3,15 H 19"),
        RainShape = IslandParts.Parse("M 6,13 H 16 A 4,4 0 0 0 16.5,5 A 5.5,5.5 0 0 0 6,6 A 3.5,3.5 0 0 0 6,13 Z M 8,16 L 7,19 M 12,16 L 11,19 M 16,16 L 15,19"),
        SnowShape = IslandParts.Parse("M 11,2 V 20 M 3,6.5 L 19,15.5 M 19,6.5 L 3,15.5"),
        StormShape = IslandParts.Parse("M 12,2 L 5,12 H 10 L 9,20 17,9 H 12 Z");

    internal static System.Windows.Media.Geometry WeatherGeometry(int code) => code switch
    {
        < 0 => CloudShape, 0 => IslandParts.Icon("IconAppearance"), <= 3 => CloudShape, <= 48 => FogShape,
        <= 67 => RainShape, <= 77 => SnowShape, <= 82 => RainShape, <= 86 => SnowShape, _ => StormShape
    };

    private static Path WeatherIcon(int code, double size)
    {
        var icon = IslandParts.Glyph(WeatherGeometry(code), size);
        icon.SetResourceReference(Shape.StrokeProperty, "Text");
        icon.VerticalAlignment = VerticalAlignment.Center;
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        return icon;
    }

    internal static string WeatherName(int code) => code switch
    {
        < 0 => "Unbekannt", 0 => "Klar", 1 or 2 => "Teilweise bewölkt", 3 => "Bewölkt", <= 48 => "Nebel",
        <= 57 => "Nieselregen", <= 67 => "Regen", <= 77 => "Schnee", <= 82 => "Regenschauer", <= 86 => "Schneeschauer", _ => "Gewitter"
    };

    // Calendar

    private void CalendarSetup()
    {
        if (_work.Options.HasCalendar)
        {
            var bar = new StackPanel { Orientation = Orientation.Horizontal };
            IslandParts.IconButton(bar, Ui.Text("Neu laden"), IslandParts.Icon("IconRefresh"), _work.RefreshCalendar);
            IslandParts.Sure(bar, Ui.Text("Kalender trennen"), "IconDelete", Ui.Text("Trennen"), _work.ForgetCalendar);
            Actions = bar;
            return;
        }
        Heading(_setup, Ui.Text("Kalender verbinden")).Margin = new Thickness(0, 6, 0, 0);
        Note(_setup, Ui.Text("Füge die geheime iCal-Adresse ein. Google: Einstellungen, dein Kalender, Privatadresse im iCal-Format. Outlook: Einstellungen, Freigegebene Kalender, Kalender veröffentlichen, ICS.")).Margin = new Thickness(0, 4, 0, 10);
        var address = new IslandField(Ui.Text("Kalender-Adresse"), CalendarAddress.Limit, "IconCalendar");
        _setup.Children.Add(address);
        var actions = IslandParts.Actions(_setup, 10);
        Button join = null!;
        join = IslandParts.Primary(Ui.Text("Verbinden"), () => _ = Join());
        join.Height = 32;
        join.Padding = new Thickness(16, 0, 16, 0);
        join.Margin = new Thickness(0, 0, 8, 6);
        join.IsEnabled = false;
        actions.Children.Add(join);
        IslandParts.Chip(actions, Ui.Text("ICS-Datei auswählen"), () =>
        {
            var picker = new OpenFileDialog { Filter = "iCalendar (*.ics)|*.ics", CheckFileExists = true, Multiselect = false };
            if (picker.ShowDialog(Window.GetWindow(this)) != true) return;
            _work.ForgetCalendar();
            _work.Set(_work.Options with { CalendarPath = picker.FileName, CalendarOnline = false });
        });
        address.Box.TextChanged += (_, _) => join.IsEnabled = address.Box.Text.Trim().Length > 0;
        address.Box.KeyDown += (_, e) => { if (e.Key == Key.Enter && join.IsEnabled) { e.Handled = true; _ = Join(); } };

        async Task Join()
        {
            join.IsEnabled = false;
            address.Answer = Ui.Text("Verbindet …");
            bool joined = await _work.Subscribe(address.Box.Text);
            if (_disposed) return;
            address.Answer = "";
            join.IsEnabled = true;
            if (joined) address.Box.Clear();
        }
    }

    private void PaintCalendar()
    {
        var today = DateTime.Today;
        if (_work.CalendarMessage is { } problem) Note(_data, Ui.Text(problem)).Margin = new Thickness(0, 8, 0, 0);
        var events = _work.Agenda?.Events ?? [];
        var tasks = _productivity.Enabled(ProductivityModule.Tasks) ? _productivity.Tasks
            .Where(item => !item.Done && item.Due is { } due && due >= DateOnly.FromDateTime(today) && due < DateOnly.FromDateTime(today.AddDays(14))) : [];
        var agenda = events.Select(item => (Day: item.Start.LocalDateTime.Date < today ? today : item.Start.LocalDateTime.Date,
            Title: item.Title.Length == 0 ? Ui.Text("Ohne Titel") : item.Title, Time: EventTime(item), item.Location, Task: false))
            .Concat(tasks.Select(task => (Day: task.Due!.Value.ToDateTime(TimeOnly.MinValue), task.Title,
                Time: task.RemindAt is { } at && at.LocalDateTime.Date == task.Due.Value.ToDateTime(TimeOnly.MinValue) ? at.LocalDateTime.ToString("t") : "", Location: (string?)null, Task: true)))
            .OrderBy(row => row.Day).Take(100).ToArray();
        if (agenda.Length == 0 && _work.Options.HasCalendar && _work.CalendarMessage is null)
            IslandParts.Empty(_data, "IconCalendar", Ui.Text(_work.Agenda is null ? "Kalender wird geladen …" : "Nichts geplant"), _work.Agenda is null ? "" : Ui.Text("In den nächsten zwei Wochen ist alles frei."));
        foreach (var day in agenda.GroupBy(row => row.Day))
        {
            IslandParts.Caption(_data, day.Key == today ? Ui.Text("Heute") : day.Key == today.AddDays(1) ? Ui.Text("Morgen") : day.Key.ToString(Ui.German ? "dddd, d. MMMM" : "dddd, d MMMM"));
            foreach (var item in day)
            {
                var row = new IslandRow(item.Title, item.Location is { Length: > 0 } place ? place : null, item.Time);
                row.ToolTip = item.Title;
                _data.Children.Add(row.Lead(item.Task ? "IconTasks" : "IconCalendar"));
            }
        }
        if (_work.Agenda?.Limited == true || agenda.Length == 100) Note(_data, Ui.Text("Weitere Termine wurden begrenzt."), 12);
    }

    private static string EventTime(AgendaEvent item) => item.AllDay ? Ui.Text("Ganztägig")
        : item.Start.LocalDateTime.Date != item.End.LocalDateTime.Date
            ? $"{item.Start.LocalDateTime:g} – {item.End.LocalDateTime:g}" : $"{item.Start.LocalDateTime:t} – {item.End.LocalDateTime:t}";

    // World clock

    private void ClockSetup()
    {
        if (!_adding)
        {
            if (_work.Options.Zones.Length < 8)
                Actions = IslandParts.IconButton(null, Ui.Text("Stadt hinzufügen"), IslandParts.Icon("IconPlus"), () => { _adding = true; Rebuild(); FocusNavigation(); });
            return;
        }
        var query = new IslandField(Ui.Text("Stadt oder Zeitzone"), 90, "IconSearch") { Margin = new Thickness(0, 4, 0, 6) };
        _setup.Children.Add(query);
        var results = new StackPanel();
        _setup.Children.Add(results);
        var zones = TimeZoneInfo.GetSystemTimeZones();
        query.Box.TextChanged += (_, _) => Find();
        query.Box.KeyDown += (_, e) => { if (e.Key == Key.Enter && results.Children.OfType<IslandRow>().FirstOrDefault() is { } first) { e.Handled = true; first.Surface.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); } };

        void Find()
        {
            results.Children.Clear();
            string value = query.Box.Text.Trim();
            var found = value.Length < 2 ? [] : zones.Where(zone => Match(zone.DisplayName) || Match(zone.Id) || Iana(zone.Id) is { } mapped && Match(mapped)).Take(6).ToArray();
            if (found.Length == 0 && value.Length >= 2) Note(results, Ui.Text("Keine passende Zeitzone."));
            foreach (var zone in found)
                results.Children.Add(new IslandRow(ClockLabel(zone.Id, zone), zone.DisplayName, ReadClock(zone).Format(_work.Options.ClockFormat, CultureInfo.CurrentCulture), () =>
                {
                    _adding = false;
                    if (!_work.Options.Zones.Any(id => (Iana(id) ?? id).Equals(Iana(zone.Id) ?? zone.Id, StringComparison.OrdinalIgnoreCase)))
                        _work.Set(_work.Options with { Zones = [.. _work.Options.Zones, zone.Id] });
                    Rebuild();
                }));
            Resize();

            bool Match(string text) => CultureInfo.CurrentCulture.CompareInfo.IndexOf(text.Replace('_', ' '), value,
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }
    }

    private static string? Iana(string id) =>
        id.Contains('/') ? id : TimeZoneInfo.TryConvertWindowsIdToIanaId(id, out string? mapped) ? mapped : null;

    private void PaintClocks()
    {
        if (_adding) return;
        var options = _work.Options;
        if (options.Zones.Length == 0)
        {
            IslandParts.Empty(_data, "IconWorld", Ui.Text("Keine Weltuhren ausgewählt."), Ui.Text("Füge oben rechts eine Stadt hinzu."));
            return;
        }
        for (int i = 0; i < options.Zones.Length; i++)
        {
            string id = options.Zones[i];
            int index = i;
            if (WidgetClock.FindZone(id) is not { } zone) continue;
            var reading = ReadClock(zone);
            var gap = reading.Difference.Duration();
            string hours = gap.Minutes == 0 ? $"{(int)gap.TotalHours}" : $"{(int)gap.TotalHours}:{gap.Minutes:00}";
            string detail = gap == TimeSpan.Zero ? Ui.Text("Gleiche Zeit wie hier")
                : Ui.Format(reading.Difference < TimeSpan.Zero ? "{0} Std. zurück" : "{0} Std. voraus", hours);
            if (reading.DifferentDay) detail += ", " + reading.Time.ToString("dddd", CultureInfo.CurrentCulture);
            var row = new IslandRow(ClockLabel(id, zone), detail, reading.Format(options.ClockFormat, CultureInfo.CurrentCulture)) { Height = 58 };
            row.Note.FontSize = 28;
            row.Note.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
            row.Note.SetResourceReference(TextBlock.ForegroundProperty, "Text");
            if (i > 0) row.Tool(Ui.Text("Nach oben"), "IconChevron", () => Move(index)).RenderTransform = new System.Windows.Media.RotateTransform(180, 16, 16);
            row.Tool(Ui.Text("Zeitzone entfernen"), "IconClose", () => _work.Set(_work.Options with { Zones = _work.Options.Zones.Where(z => z != id).ToArray() }));
            _data.Children.Add(row);
        }
    }

    private void Move(int index)
    {
        var zones = _work.Options.Zones.ToArray();
        if (index < 1 || index >= zones.Length) return;
        (zones[index], zones[index - 1]) = (zones[index - 1], zones[index]);
        _work.Set(_work.Options with { Zones = zones });
    }

    private static string ClockLabel(string id, TimeZoneInfo zone) =>
        Iana(id) is { } mapped ? mapped.Split('/')[^1].Replace('_', ' ') : zone.DisplayName;

    private static ClockReading ReadClock(TimeZoneInfo zone) => WidgetClock.Read(DateTimeOffset.UtcNow, TimeZoneInfo.Local, zone);

    // Timer

    private void TimerPage()
    {
        if (_choice.Minutes == 0) _choice = (FocusPhase.Focus, _work.Options.FocusMinutes);
        var page = new Grid { Margin = new Thickness(0, 6, 0, 0) };
        page.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(196) });
        page.ColumnDefinitions.Add(new ColumnDefinition());
        _setup.Children.Add(page);

        var dial = new Grid { Width = 172, Height = 172, HorizontalAlignment = HorizontalAlignment.Left };
        _ring = new IslandRing { Stroke = 9 };
        _ring.SetResourceReference(IslandRing.BrushProperty, "Accent");
        _ring.SetResourceReference(IslandRing.TrackProperty, "IslandTrack");
        dial.Children.Add(_ring);
        var inside = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        _time = Label("", 38, strong: true);
        _time.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
        _time.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
        _name = Label("", 13, muted: true);
        _name.MaxWidth = 116;
        _time.HorizontalAlignment = _name.HorizontalAlignment = HorizontalAlignment.Center;
        inside.Children.Add(_time);
        inside.Children.Add(_name);
        dial.Children.Add(inside);
        page.Children.Add(dial);

        var side = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(side, 1);
        page.Children.Add(side);
        _choices = new WrapPanel();
        side.Children.Add(_choices);
        var options = _work.Options;
        foreach (var choice in new[] { (FocusPhase.Focus, options.FocusMinutes), (FocusPhase.ShortBreak, options.ShortMinutes), (FocusPhase.LongBreak, options.LongMinutes),
                     (FocusPhase.Timer, 5), (FocusPhase.Timer, 10), (FocusPhase.Timer, 30), (FocusPhase.Timer, 60) })
        {
            string label = choice.Item1 == FocusPhase.Timer ? Ui.Format("{0} min", choice.Item2) : $"{Ui.Text(PhaseName(choice.Item1))} {choice.Item2}";
            IslandParts.Chip(_choices, label, () => { _choice = choice; PaintTimer(); }).Tag = choice;
        }
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        side.Children.Add(actions);
        _play = new Button { Width = 48, Height = 48 };
        _play.SetResourceReference(StyleProperty, "IslandPlay");
        var sign = new Path { Width = 18, Height = 18, Stretch = System.Windows.Media.Stretch.Uniform };
        sign.SetResourceReference(Shape.FillProperty, "IslandInk");
        _play.Content = sign;
        _play.Click += (_, _) => { if (_work.TimerActive) _work.Toggle(); else _work.Start(_choice.Phase, _choice.Minutes * 60); };
        actions.Children.Add(_play);
        _end = IslandParts.Chip(actions, Ui.Text("Beenden"), _work.Stop);
        _end.Margin = new Thickness(12, 0, 0, 0);
        _end.VerticalAlignment = VerticalAlignment.Center;

        var own = new QuickLine { Margin = new Thickness(0, 16, 0, 0) };
        own.Allow(tasks: false, timer: true, busy: false);
        own.KeyboardWanted += _keyboard;
        own.KeyboardDone += _back;
        own.Added += entry => EntryAdded?.Invoke(entry);
        _setup.Children.Add(own);
        _own = own;
    }

    private QuickLine? _own;

    private void PaintTimer()
    {
        if (_disposed || View != WidgetView.Focus || _time is null || _name is null || _ring is null || _play is null || _end is null || _choices is null) return;
        bool active = _work.TimerActive;
        _time.Text = Duration(active ? _work.TimerSeconds : _choice.Minutes * 60);
        _name.Text = active ? _work.TimerRunning ? _work.TimerName : Ui.Text("Pausiert") : Ui.Text(PhaseName(_choice.Phase));
        _ring.Set(active ? _work.Progress : 0, active && !_work.TimerRunning);
        string action = Ui.Text(_work.TimerRunning ? "Pausieren" : active ? "Fortsetzen" : "Timer starten");
        ((Path)_play.Content).Data = IslandParts.Icon(_work.TimerRunning ? "IconPause" : "IconPlay");
        _play.ToolTip = action;
        AutomationProperties.SetName(_play, action);
        var show = active ? Visibility.Collapsed : Visibility.Visible;
        bool changed = _choices.Visibility != show;
        _choices.Visibility = show;
        _end.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        if (_own is not null) _own.Visibility = show;
        if (!active) foreach (Button chip in _choices.Children) IslandParts.Choose(chip, Equals(chip.Tag, _choice));
        if (changed) Resize();
    }

    private static TextBlock Heading(Panel parent, string text)
    {
        var title = IslandParts.Title(text);
        parent.Children.Add(title);
        return title;
    }

    private static TextBlock Note(Panel parent, string text, double size = 13)
    {
        var note = IslandParts.Muted(text, size);
        parent.Children.Add(note);
        return note;
    }

    private static TextBlock Label(string value, double size, bool muted = false, bool strong = false)
    {
        var label = new SoftText { Text = value, FontSize = size, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
            TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        if (muted) label.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        return label;
    }

    private static IEnumerable<TextBox> Boxes(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            if (child is TextBox box) yield return box;
            else foreach (var nested in Boxes(child)) yield return nested;
    }

    public void Dispose()
    {
        _disposed = true;
        _work.DataChanged -= PaintData;
        _work.TimerChanged -= PaintTimer;
        _productivity.Changed -= ChangedProductivity;
        _work.Show(null);
    }
}
