using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using Microsoft.Win32;
using NexShell.Core;

namespace NexShell.Desktop;

internal sealed class WidgetPanel : UserControl, IDisposable
{
    private readonly WidgetWorkspace _work;
    private readonly ProductivityWorkspace _productivity;
    private readonly Action _back;
    private readonly Action _keyboard;
    private readonly StackPanel _data = new();
    private readonly StackPanel _tools = new();
    private readonly StackPanel _root;
    private readonly ScrollViewer _scroll;
    private TextBlock? _timer;
    private ProgressBar? _progress;
    private Button? _toggle;
    private TextBlock? _phase;
    private FocusPhase _selectedPhase;
    private StackPanel? _phaseButtons;
    private FrameworkElement? _header;
    private Button? _forget, _reload;
    private StackPanel? _connect;
    private TextBox? _minutes;
    private Button? _end;
    private Button? _reset;
    private bool _disposed;
    private bool _built;
    private int _textSize;
    private int _preferredHeight;
    private int _width = 434;
    private TextBlock _title = new SoftText();
    private TextBlock _status = new SoftText();
    public WidgetView View { get; private set; }
    public event Action? ViewChanged;

    public WidgetPanel(WidgetWorkspace work, ProductivityWorkspace productivity, Action back, Action keyboard)
    {
        _work = work;
        _productivity = productivity;
        _back = back;
        _keyboard = keyboard;
        _textSize = 100;
        _root = new StackPanel { Margin = IslandParts.Insets };
        _scroll = new ScrollViewer { Content = _root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Content = _scroll;
        _work.DataChanged += PaintData;
        _work.TimerChanged += PaintTimer;
        _productivity.Changed += ChangedProductivity;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            GoBack();
        };
        AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((_, e) =>
        {
            if (e.OriginalSource is DependencyObject node)
            {
                while (node is not null && node != this)
                {
                    if (node is TextBox) { _keyboard(); break; }
                    node = node is System.Windows.Media.Visual ? System.Windows.Media.VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
                }
            }
        }), true);
    }

    public static string Title(WidgetView view) => view switch
    {
        WidgetView.Weather => "Wetter", WidgetView.Calendar => "Kalender", WidgetView.WorldClock => "Weltuhr",
        WidgetView.Focus => "Fokus-Timer", _ => "Widgets"
    };

    public static string PhaseName(FocusPhase phase) => phase switch
    {
        FocusPhase.ShortBreak => "Kurze Pause", FocusPhase.LongBreak => "Lange Pause", FocusPhase.Timer => "Timer", _ => "Fokus"
    };

    public static string Duration(int seconds) => $"{seconds / 60:00}:{seconds % 60:00}";

    public void FocusNavigation()
    {
        MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    public void Show(WidgetView view)
    {
        if (!_work.Options.Shows(view) || _built && View == view) return;
        _built = true;
        View = view;
        _timer = _phase = null;
        _progress = null;
        _toggle = _end = _reset = null;
        _selectedPhase = _work.TimerPhase;
        _phaseButtons = null;
        _forget = _reload = null;
        _connect = null;
        _minutes = null;
        _root.Children.Clear();
        _data.Children.Clear();
        _tools.Children.Clear();
        _title = IslandParts.Title(Ui.Text(Title(View)));
        _title.Tag = 15d;
        _title.FontSize = 15 * _textSize / 100d;
        _status = IslandParts.Muted("");
        _status.Tag = 12d;
        _status.MaxWidth = 220;
        _status.TextWrapping = TextWrapping.NoWrap;
        _status.TextTrimming = TextTrimming.CharacterEllipsis;
        // The Island header already shows this name and the local time.
        _header = IslandParts.Header(_title, _status);
        if (View != WidgetView.WorldClock) _root.Children.Add(_header);
        switch (View)
        {
            case WidgetView.Weather: WeatherTools(); break;
            case WidgetView.Calendar: CalendarTools(); break;
            case WidgetView.WorldClock: ClockTools(); break;
            case WidgetView.Focus: FocusTools(); break;
        }
        // Keep focused controls apart from refreshed data and preserve their selection.
        if (View == WidgetView.WorldClock) { _root.Children.Add(_data); _root.Children.Add(_tools); }
        else { _root.Children.Add(_tools); _root.Children.Add(_data); }
        _scroll.ScrollToTop();
        _work.Show(view);
        PaintData();
        PaintTimer();
        _preferredHeight = MeasuredHeight(_width);
        ViewChanged?.Invoke();
    }

    private void GoBack() => _back();

    private void ChangedProductivity(ProductivityModule module)
    {
        if (module == ProductivityModule.Tasks && View == WidgetView.Calendar) PaintData();
    }

    private void PaintData()
    {
        if (_disposed || !_built || View == WidgetView.Focus) return;
        _data.Children.Clear();
        switch (View)
        {
            case WidgetView.Overview: PaintOverview(); break;
            case WidgetView.Weather: PaintWeather(); break;
            case WidgetView.Calendar: PaintCalendar(); break;
            case WidgetView.WorldClock: PaintClocks(); break;
        }
        FoldHeader();
        Resize();
    }

    // The Island header above already names the module, so an empty second line would only be a gap.
    private void FoldHeader()
    {
        if (_header is null) return;
        bool title = _title.Visibility == Visibility.Visible && _title.Text.Length > 0;
        _header.Visibility = title || _status.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_forget is not null) _forget.Visibility = View == WidgetView.Weather && _work.Options.Location is null ||
            View == WidgetView.Calendar && !_work.Options.HasCalendar ? Visibility.Collapsed : Visibility.Visible;
        if (_reload is not null) _reload.Visibility = _work.Options.HasCalendar ? Visibility.Visible : Visibility.Collapsed;
        if (_connect is not null) _connect.Visibility = _work.Options.HasCalendar ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Resize()
    {
        var height = MeasuredHeight(_width);
        if (height != _preferredHeight)
        {
            _preferredHeight = height;
            ViewChanged?.Invoke();
        }
    }

    internal int MeasuredHeight(int width)
    {
        _width = width;
        return IslandParts.Height(_root, width, 96, 425);
    }

    private void PaintOverview()
    {
        _title.Text = DateTime.Today.ToString("D");
        var rows = IslandParts.Group(_data);
        foreach (var view in _work.Options.Order.Where(_work.Options.Shows))
        {
            var value = Label(Summary(view), 12, muted: true);
            var row = IslandParts.Row(IslandParts.Icon(IconKey(view)), Label(Ui.Text(Title(view)), 13, strong: true), value);
            var button = new Button { Content = row, HorizontalContentAlignment = HorizontalAlignment.Stretch, MinHeight = 40, Padding = new Thickness(10, 2, 10, 2) };
            button.SetResourceReference(StyleProperty, "TextAction");
            AutomationProperties.SetName(button, Ui.Text(Title(view)));
            button.Click += (_, _) => Show(view);
            rows.Children.Add(button);
            if (view == WidgetView.Focus) _timer = value;
        }
        if (_work.Options.Shows(WidgetView.Weather)) WeatherCredit(_data);
    }

    public static string IconKey(WidgetView view) => view switch
    {
        WidgetView.Calendar => "IconCalendar", WidgetView.WorldClock => "IconWorld", WidgetView.Focus => "IconFocus",
        WidgetView.Weather => "IconAppearance", _ => "IconOverview"
    };

    private string Summary(WidgetView view) => view switch
    {
        WidgetView.Weather => _work.Weather is { } w && w.Matches(w.Place, DateTimeOffset.UtcNow) ? $"{Temperature(w.Celsius)} · {Ui.Text(WeatherName(w.Code))}" + (w.Stale(DateTimeOffset.UtcNow) ? " · " + Ui.Text("Veraltet") : "")
            : Ui.Text(_work.Options.Location is null ? "Stadt auswählen" : "Keine Wetterdaten"),
        WidgetView.Calendar => _work.Agenda?.Events.FirstOrDefault(e => e.End > DateTimeOffset.Now) is { } e ? $"{EventTime(e)} · {EventTitle(e)}"
            : Ui.Text(_work.Options.HasCalendar ? "Keine anstehenden Termine" : "Kalender verbinden"),
        WidgetView.WorldClock => string.Join("  ·  ", _work.Options.Zones.Take(2).Select(id =>
            WidgetClock.FindZone(id) is { } zone ? $"{ClockLabel(id, zone)} {ReadClock(zone).Format(_work.Options.ClockFormat, CultureInfo.CurrentCulture)}" : "—")),
        WidgetView.Focus => _work.TimerActive ? Duration(_work.TimerSeconds) : Ui.Format("{0} min", _work.Options.FocusMinutes),
        _ => ""
    };

    private void WeatherTools()
    {
        var group = IslandParts.Group(_tools);
        var row = Horizontal(group);
        Text(row, Ui.Text("Stadt"), 12, muted: true).Margin = new Thickness(10, 0, 10, 0);
        var query = Input(row, "Stadt suchen", "", 180, 80);
        var results = new StackPanel();
        var button = Button(row, "Suchen", () => { });
        button.Click += async (_, _) => await Search();
        query.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter && button.IsEnabled) { e.Handled = true; await Search(); }
        };
        _forget = Button(row, "Standort entfernen", () =>
        {
            _work.Set(_work.Options with { Location = null });
            _work.ClearWeather();
        });
        var note = Text(group, Ui.Text("Die Städtesuche sendet den Suchtext an Open-Meteo. Für Vorhersagen werden die gewählten Koordinaten gesendet."), 11, muted: true);
        note.Margin = new Thickness(8, 2, 8, 6);
        group.Children.Add(results);

        async Task Search()
        {
            if (query.Text.Trim().Length < 2) return;
            var input = query.Text;
            button.IsEnabled = false;
            results.Children.Clear();
            Text(results, Ui.Text("Städte werden gesucht …"), 11, muted: true);
            try
            {
                var places = await _work.Search(input);
                if (_disposed || View != WidgetView.Weather || !group.Children.Contains(results)) return;
                results.Children.Clear();
                if (places is null || places.Length == 0) Text(results, Ui.Text(places is null ? "Suche abgebrochen." : "Keine passenden Städte."), 11, muted: true);
                foreach (var place in places ?? [])
                    Button(results, place.Name, () =>
                    {
                        results.Children.Clear();
                        query.Clear();
                        _work.Set(_work.Options with { Location = place });
                    }, translated: true);
            }
            catch (Exception ex) when (WidgetWorkspace.Recoverable(ex))
            {
                if (_disposed || View != WidgetView.Weather) return;
                results.Children.Clear();
                Text(results, Ui.Text("Städtesuche nicht verfügbar."), 11, muted: true);
            }
            finally { button.IsEnabled = true; Resize(); }
        }
    }

    private void PaintWeather()
    {
        var now = DateTimeOffset.UtcNow;
        // Without a city the header above already says it all.
        _title.Text = _work.Options.Location?.Name ?? "";
        _title.Visibility = _title.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _status.Text = "";
        if (_work.Weather is not { } report || !report.Matches(report.Place, now))
        {
            Text(_data, Ui.Text(_work.WeatherMessage ?? (_work.Options.Location is null ? "Stadt auswählen" : "Keine Wetterdaten")), 12, muted: true)
                .Margin = new Thickness(0, 8, 0, 0);
            WeatherCredit(_data);
            return;
        }
        if (report.Stale(now)) _status.Text = Ui.Text("Veraltet");
        if (_work.WeatherMessage is { } message) Text(_data, Ui.Text(message), 11, muted: true);
        var zone = WidgetClock.FindZone(report.Zone) ?? TimeZoneInfo.Utc;
        var current = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        current.Children.Add(WeatherIcon(report.Code, 30));
        Text(current, Temperature(report.Celsius), 26, strong: true).Margin = new Thickness(12, 0, 12, 0);
        Text(current, Ui.Text(WeatherName(report.Code)), 13);
        _data.Children.Add(current);
        string direction = report.Direction is int degrees ? $" · {degrees}°" : "";
        Text(_data, Ui.Format("Gefühlt {0} · Wind {1:0} km/h{2}", Temperature(report.Feels), report.Wind, direction), 12, muted: true);
        var hours = report.Hours.Where(h => h.Time >= now.AddHours(-1)).Take(6).ToArray();
        if (hours.Length > 0)
        {
            Caption(_data, "Stündlich");
            var strip = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 6, 0, 6) };
            IslandParts.Group(_data).Children.Add(strip);
            foreach (var hour in hours)
            {
                var cell = new StackPanel();
                strip.Children.Add(cell);
                Text(cell, TimeZoneInfo.ConvertTime(hour.Time, zone).ToString("t"), 11, muted: true).HorizontalAlignment = HorizontalAlignment.Center;
                var icon = WeatherIcon(hour.Code, 16);
                icon.Margin = new Thickness(0, 3, 0, 3);
                cell.Children.Add(icon);
                Text(cell, Temperature(hour.Celsius), 12).HorizontalAlignment = HorizontalAlignment.Center;
                if (hour.Rain is int rain) Text(cell, $"{rain} %", 11, muted: true).HorizontalAlignment = HorizontalAlignment.Center;
            }
        }
        Caption(_data, "Tage");
        var days = IslandParts.Group(_data);
        foreach (var day in report.Days)
        {
            var row = IslandParts.Row(WeatherGeometry(day.Code), Label(day.Date.ToString(Ui.German ? "ddd, d. MMM" : "ddd, d MMM"), 13),
                Label($"{Temperature(day.Low)} / {Temperature(day.High)}{(day.Rain is int rain ? $" · {rain} %" : "")}", 12, muted: true));
            row.Margin = new Thickness(10, 0, 10, 0);
            days.Children.Add(row);
        }
        Text(_data, Ui.Format("Aktualisiert {0:g}", TimeZoneInfo.ConvertTime(report.Fetched, zone)), 11, muted: true);
        WeatherCredit(_data);
    }

    private void Caption(Panel parent, string key)
    {
        var caption = Text(parent, Ui.Text(key), 12, muted: true, strong: true);
        caption.Margin = new Thickness(0, 10, 0, 4);
    }

    private void WeatherCredit(Panel parent)
    {
        // Links carry their own colours, so this line stays a plain TextBlock.
        var credit = new TextBlock { FontSize = 11 * _textSize / 100.0, Tag = 11.0 };
        credit.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        parent.Children.Add(credit);
        credit.Margin = new Thickness(0, 6, 0, 0);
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

    private static string Temperature(double value) => $"{value:0}°C";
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

    private static System.Windows.Shapes.Path WeatherIcon(int code, double size)
    {
        var icon = IslandParts.Glyph(WeatherGeometry(code), size);
        icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Accent");
        icon.VerticalAlignment = VerticalAlignment.Center;
        return icon;
    }

    internal static string WeatherName(int code) => code switch
    {
        < 0 => "Unbekannt", 0 => "Klar", 1 or 2 => "Teilweise bewölkt", 3 => "Bewölkt", <= 48 => "Nebel",
        <= 57 => "Nieselregen", <= 67 => "Regen", <= 77 => "Schnee", <= 82 => "Regenschauer", <= 86 => "Schneeschauer", _ => "Gewitter"
    };

    private void CalendarTools()
    {
        var group = IslandParts.Group(_tools);
        _connect = new StackPanel();
        group.Children.Add(_connect);
        Text(_connect, Ui.Text("Kalender-Adresse"), 13, strong: true).Margin = new Thickness(10, 6, 10, 4);
        var line = Horizontal(_connect);
        var address = Input(line, "Kalender-Adresse", "", 330, CalendarAddress.Limit);
        Button? join = null;
        join = Button(line, "Verbinden", () => _ = Join());
        address.KeyDown += (_, e) => { if (e.Key == Key.Enter && join.IsEnabled) { e.Handled = true; _ = Join(); } };
        Text(_connect, Ui.Text("Füge die geheime iCal-Adresse deines Kalenders ein. Google Kalender: Einstellungen, dein Kalender, Privatadresse im iCal-Format. Outlook: Einstellungen, Freigegebene Kalender, Kalender veröffentlichen, ICS."), 12, muted: true)
            .Margin = new Thickness(10, 2, 10, 4);

        async Task Join()
        {
            if (address.Text.Trim().Length == 0) return;
            join!.IsEnabled = false;
            bool joined = await _work.Subscribe(address.Text);
            if (_disposed) return;
            join.IsEnabled = true;
            if (joined) address.Clear();
        }

        var row = Horizontal(group);
        Button(row, "ICS-Datei auswählen", () =>
        {
            var picker = new OpenFileDialog { Filter = "iCalendar (*.ics)|*.ics", CheckFileExists = true, Multiselect = false };
            if (picker.ShowDialog(Window.GetWindow(this)) == true)
                {
                _work.ForgetCalendar();
                _work.Set(_work.Options with { CalendarPath = picker.FileName, CalendarOnline = false });
            }
        });
        _reload = Button(row, "Neu laden", _work.RefreshCalendar);
        _forget = Button(row, "Quelle entfernen", _work.ForgetCalendar);
    }

    private void PaintCalendar()
    {
        var today = DateTime.Today;
        _title.Text = today.ToString("D");
        _status.Text = _work.Options.CalendarOnline ? Ui.Text("Verbunden") : _work.Options.CalendarPath is { } path ? Path.GetFileName(path) : "";
        if (_work.CalendarMessage is { } problem) Text(_data, Ui.Text(problem), 12, muted: true);
        var events = _work.Agenda?.Events ?? [];
        var tasks = _productivity.Enabled(ProductivityModule.Tasks) ? _productivity.Tasks
            .Where(item => !item.Done && item.Due is { } due && due >= DateOnly.FromDateTime(today) && due < DateOnly.FromDateTime(today.AddDays(14))) : [];
        var agenda = events.Select(item => (Day: item.Start.LocalDateTime.Date < today ? today : item.Start.LocalDateTime.Date,
            Title: EventTitle(item), Detail: EventTime(item), Location: item.Location, Icon: "IconCalendar"))
            .Concat(tasks.Select(task => (Day: task.Due!.Value.ToDateTime(TimeOnly.MinValue), Title: task.Title,
                Detail: Ui.Text("Aufgabe"), Location: (string?)null, Icon: "IconTasks"))).OrderBy(row => row.Day).Take(100).ToArray();
        if (agenda.Length == 0 && _work.Options.HasCalendar) Text(_data, Ui.Text(_work.Agenda is null && _work.CalendarMessage is null ? "Kalender wird geladen …" : "Keine anstehenden Termine"), 12, muted: true)
            .Margin = new Thickness(0, 8, 0, 0);
        foreach (var day in agenda.GroupBy(row => row.Day))
        {
            var caption = Text(_data, day.Key == today ? Ui.Text("Heute") : day.Key.ToString(Ui.German ? "ddd, d. MMM" : "ddd, d MMM"), 12, muted: true, strong: true);
            caption.Margin = new Thickness(0, 8, 0, 4);
            var rows = IslandParts.Group(_data);
            foreach (var item in day)
            {
                var row = IslandParts.Row(IslandParts.Icon(item.Icon), Label(item.Title, 13, strong: true), Label(item.Detail, 12, muted: true));
                row.Margin = new Thickness(10, 0, 10, 0);
                row.ToolTip = item.Location is { Length: > 0 } location ? $"{item.Title} · {location}" : item.Title;
                rows.Children.Add(row);
                if (item.Location is { Length: > 0 } place) Text(rows, place, 11, muted: true).Margin = new Thickness(38, 0, 10, 4);
            }
        }
        if (_work.Agenda?.Limited == true || agenda.Length == 100)
            Text(_data, Ui.Text("Weitere Termine wurden begrenzt."), 11, muted: true);
    }

    private static string EventTitle(AgendaEvent item) => item.Title.Length == 0 ? Ui.Text("Ohne Titel") : item.Title;
    private static string EventTime(AgendaEvent item) => item.AllDay ? Ui.Text("Ganztägig")
        : item.Start.LocalDateTime.Date != item.End.LocalDateTime.Date
            ? $"{item.Start.LocalDateTime:g} – {item.End.LocalDateTime:g}" : $"{item.Start.LocalDateTime:t}–{item.End.LocalDateTime:t}";

    private void ClockTools()
    {
        var group = IslandParts.Group(_tools, 10);
        var row = Horizontal(group);
        Text(row, Ui.Text("Zeitzone"), 12, muted: true).Margin = new Thickness(10, 0, 10, 0);
        var query = Input(row, "Zeitzone suchen", "", 200, 90);
        var results = new StackPanel();
        group.Children.Add(results);
        var zones = TimeZoneInfo.GetSystemTimeZones();
        Button(row, "Suchen", Find);
        query.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Find();
        };
        Text(group, Ui.Text("Suche nach einer Stadt oder Windows-Zeitzone."), 11, muted: true).Margin = new Thickness(8, 2, 8, 4);

        void Find()
        {
            results.Children.Clear();
            if (_work.Options.Zones.Length >= 8)
            {
                Text(results, Ui.Text("Bis zu acht Weltuhren sind möglich."), 11, muted: true);
                Resize();
                return;
            }
            var value = query.Text.Trim();
            if (value.Length == 0) return;
            var found = zones.Where(zone => Match(zone.DisplayName) || Match(zone.Id) || Iana(zone.Id) is { } mapped && Match(mapped)).Take(6).ToArray();
            if (found.Length == 0) Text(results, Ui.Text("Keine passende Zeitzone."), 11, muted: true);
            foreach (var zone in found)
                Button(results, zone.DisplayName, () =>
                {
                    if (!_work.Options.Zones.Any(id => (Iana(id) ?? id).Equals(Iana(zone.Id) ?? zone.Id, StringComparison.OrdinalIgnoreCase)))
                        _work.Set(_work.Options with { Zones = [.. _work.Options.Zones, zone.Id] });
                    query.Clear();
                    results.Children.Clear();
                }, translated: true);
            Resize();

            bool Match(string text) => CultureInfo.CurrentCulture.CompareInfo.IndexOf(text.Replace('_', ' '), value,
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }
    }

    private static string? Iana(string id) =>
        id.Contains('/') ? id : TimeZoneInfo.TryConvertWindowsIdToIanaId(id, out string? mapped) ? mapped : null;

    private void PaintClocks()
    {
        _status.Text = Ui.Format("Lokal · {0}", ReadClock(TimeZoneInfo.Local).Format(_work.Options.ClockFormat, CultureInfo.CurrentCulture));
        if (_work.Options.Zones.Length == 0)
        {
            Text(_data, Ui.Text("Keine Weltuhren ausgewählt."), 12, muted: true);
            return;
        }
        var options = _work.Options;
        var rows = IslandParts.Group(_data);
        for (int i = 0; i < options.Zones.Length; i++)
        {
            var id = options.Zones[i];
            if (WidgetClock.FindZone(id) is not { } zone) continue;
            var reading = ReadClock(zone);
            string label = ClockLabel(id, zone);
            string detail = reading.Format(options.ClockFormat, CultureInfo.CurrentCulture);
            string sign = reading.Difference < TimeSpan.Zero ? "−" : "+";
            string diff = $"{(int)reading.Difference.Duration().TotalHours:00}:{reading.Difference.Duration().Minutes:00}";
            var row = new Grid { Margin = new Thickness(10, 0, 4, 0), MinHeight = 40 };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            Text(names, label, 13, strong: true).Margin = new Thickness(0);
            Text(names, $"{sign}{diff}" + (reading.DifferentDay ? $" · {reading.Time:d MMM}" : ""), 11, muted: true).Margin = new Thickness(0);
            row.Children.Add(names);
            var time = Label(detail, 20, strong: true);
            time.Margin = new Thickness(8, 0, 12, 0);
            time.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
            Grid.SetColumn(time, 1);
            row.Children.Add(time);
            var commands = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(commands, 2);
            row.Children.Add(commands);
            int index = i;
            var up = IslandParts.IconButton(commands, Ui.Text("Nach oben"), MoveUp, () => Move(index, -1));
            up.IsEnabled = i > 0;
            var down = IslandParts.IconButton(commands, Ui.Text("Nach unten"), IslandParts.Icon("IconChevron"), () => Move(index, 1));
            down.IsEnabled = i < options.Zones.Length - 1;
            IslandParts.IconButton(commands, Ui.Text("Zeitzone entfernen"), IslandParts.Icon("IconClose"),
                () => _work.Set(_work.Options with { Zones = _work.Options.Zones.Where(z => z != id).ToArray() }));
            rows.Children.Add(row);
        }
    }

    private static readonly System.Windows.Media.Geometry MoveUp = IslandParts.Parse("M 4,14 L 11,7 18,14");

    private void Move(int index, int delta)
    {
        var zones = _work.Options.Zones.ToArray();
        if (index >= zones.Length || index + delta < 0 || index + delta >= zones.Length) return;
        (zones[index], zones[index + delta]) = (zones[index + delta], zones[index]);
        _work.Set(_work.Options with { Zones = zones });
    }

    private static string ClockLabel(string id, TimeZoneInfo zone) =>
        Iana(id) is { } mapped ? mapped.Split('/')[^1].Replace('_', ' ') : zone.DisplayName;

    private static ClockReading ReadClock(TimeZoneInfo zone) => WidgetClock.Read(DateTimeOffset.UtcNow, TimeZoneInfo.Local, zone);

    private void FocusTools()
    {
        _phase = _title;
        _timer = Text(_tools, "", 40, strong: true);
        _timer.Margin = new Thickness(0);
        _timer.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
        _timer.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
        _progress = new ProgressBar { Height = 4, Minimum = 0, Maximum = 1, Margin = new Thickness(0, 4, 0, 10), IsHitTestVisible = false };
        _progress.SetResourceReference(StyleProperty, "IslandWidgetProgress");
        AutomationProperties.SetName(_progress, Ui.Text("Timer-Fortschritt"));
        _tools.Children.Add(_progress);
        var group = IslandParts.Group(_tools);
        _phaseButtons = Horizontal(group);
        foreach (var phase in Enum.GetValues<FocusPhase>())
            Button(_phaseButtons, PhaseName(phase), () =>
            {
                _selectedPhase = phase;
                if (_minutes is not null) _minutes.Text = (_work.Options.Seconds(phase) / 60).ToString();
                PaintTimer();
            }).Tag = phase;
        var row = Horizontal(group);
        Text(row, Ui.Text("Minuten"), 12, muted: true).Margin = new Thickness(10, 0, 10, 0);
        _minutes = Input(row, "Dauer in Minuten", (_work.Options.Seconds(_selectedPhase) / 60).ToString(), 56, 3);
        _minutes.TextChanged += (_, _) => PaintTimer();
        _toggle = IslandParts.IconButton(row, Ui.Text("Timer starten"), IslandParts.Icon("IconPlay"), () =>
        {
            if (_work.TimerActive) _work.Toggle();
            else if (_minutes is not null && int.TryParse(_minutes.Text, out int amount) && amount is >= 1 and <= 180)
                _work.Start(_selectedPhase, amount * 60);
        });
        InterfaceIcon.Fill(_toggle);
        var actions = IslandParts.Actions(_tools);
        _end = Button(actions, "Beenden", _work.Stop);
        _reset = Button(actions, "Neu starten", _work.Reset);
    }

    private void PaintTimer()
    {
        if (_disposed || _timer is null) return;
        if (View == WidgetView.Overview) { _timer.Text = Summary(WidgetView.Focus); return; }
        if (View != WidgetView.Focus || _phase is null || _toggle is null || _progress is null) return;
        var phase = _work.TimerActive ? _work.TimerPhase : _selectedPhase;
        // The segments below name the phase already.
        _phase.Text = _work.TimerActive ? _work.TimerName : Ui.Text(PhaseName(phase));
        _phase.Visibility = _phaseButtons is null || _work.TimerActive && _work.TimerLabel is not null ? Visibility.Visible : Visibility.Collapsed;
        _status.Text = _work.TimerActive && !_work.TimerRunning ? Ui.Text("Pausiert") : "";
        FoldHeader();
        bool valid = int.TryParse(_minutes?.Text, out int amount) && amount is >= 1 and <= 180;
        _timer.Text = _work.TimerActive ? Duration(_work.TimerSeconds) : valid ? Duration(amount * 60) : "—:—";
        _progress.Value = _work.Progress;
        string action = Ui.Text(_work.TimerRunning ? "Pausieren" : _work.TimerActive ? "Fortsetzen" : "Timer starten");
        ((System.Windows.Shapes.Path)_toggle.Content).Data = IslandParts.Icon(_work.TimerRunning ? "IconPause" : "IconPlay");
        _toggle.ToolTip = action;
        _toggle.IsEnabled = _work.TimerActive || valid;
        AutomationProperties.SetName(_toggle, action);
        if (_phaseButtons is not null)
        {
            _phaseButtons.IsEnabled = !_work.TimerActive;
            foreach (var button in _phaseButtons.Children.OfType<Button>())
                IslandParts.Select(button, Equals(button.Tag, phase));
        }
        if (_minutes is not null) _minutes.IsEnabled = !_work.TimerActive;
        if (_end is not null) _end.IsEnabled = _work.TimerActive;
        if (_reset is not null) _reset.IsEnabled = _work.TimerActive;
    }

    private static StackPanel Horizontal(Panel parent)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
        parent.Children.Add(row);
        return row;
    }

    private TextBlock Text(Panel parent, string value, double size, bool muted = false, bool strong = false)
    {
        var label = Label(value, size, muted, strong);
        label.TextWrapping = TextWrapping.Wrap;
        label.Margin = parent is StackPanel { Orientation: Orientation.Horizontal } ? new Thickness(0, 2, 8, 3) : new Thickness(0, 2, 0, 3);
        parent.Children.Add(label);
        return label;
    }

    private TextBlock Label(string value, double size, bool muted = false, bool strong = false)
    {
        var label = new SoftText { Text = value, FontSize = size * _textSize / 100, Tag = size,
            FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center };
        if (muted) label.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        return label;
    }

    private static Button Button(Panel parent, string title, Action run, bool translated = false) =>
        IslandParts.Button(parent, translated ? title : Ui.Text(title), run);

    private static TextBox Input(Panel parent, string title, string value, int width, int limit)
    {
        var field = new TextBox { Text = value, Width = width, MaxLength = limit, MinHeight = 32, VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0) };
        AutomationProperties.SetName(field, Ui.Text(title));
        field.ToolTip = Ui.Text(title);
        parent.Children.Add(field);
        return field;
    }

    public void RefreshAppearance(int percent)
    {
        if (_textSize == percent) return;
        _textSize = percent;
        FontSize = 12 * percent / 100d;
        foreach (var label in Descendants(_root))
            if (label.Tag is double size) label.FontSize = size * percent / 100;

        static IEnumerable<TextBlock> Descendants(DependencyObject root)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                if (child is TextBlock label) yield return label;
                else foreach (var nested in Descendants(child)) yield return nested;
            }
        }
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
