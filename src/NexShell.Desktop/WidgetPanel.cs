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
    private TextBox? _minutes;
    private Button? _end;
    private Button? _reset;
    private bool _disposed;
    private bool _built;
    private int _textSize;
    private int _preferredHeight;
    public WidgetView View { get; private set; }
    public event Action? ViewChanged;

    public WidgetPanel(WidgetWorkspace work, ProductivityWorkspace productivity, Action back, Action keyboard)
    {
        _work = work;
        _productivity = productivity;
        _back = back;
        _keyboard = keyboard;
        _textSize = 100;
        _root = new StackPanel { Margin = new Thickness(18, 1, 18, 10) };
        _scroll = new ScrollViewer { Content = _root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Content = _scroll;
        Loaded += (_, _) =>
        {
            if (TryFindResource("IslandWidgetScrollBar") is Style style)
                _scroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = style;
        };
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

    public static string Glyph(WidgetView view) => view switch
    {
        WidgetView.Weather => "\uE706", WidgetView.Calendar => "\uE787", WidgetView.WorldClock => "\uE774",
        WidgetView.Focus => "\uE916", _ => "\uE80A"
    };

    public static string PhaseName(FocusPhase phase) => phase switch
    {
        FocusPhase.ShortBreak => "Kurze Pause", FocusPhase.LongBreak => "Lange Pause", _ => "Fokus"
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
        _minutes = null;
        _root.Children.Clear();
        _data.Children.Clear();
        _tools.Children.Clear();
        Text(_root, Ui.Text(Title(View)), 15, strong: true);
        switch (View)
        {
            case WidgetView.Weather: WeatherTools(); break;
            case WidgetView.Calendar: CalendarTools(); break;
            case WidgetView.WorldClock: ClockTools(); break;
            case WidgetView.Focus: FocusTools(); break;
        }
        // Keep focused controls apart from refreshed data and preserve their selection.
        _root.Children.Add(_tools);
        _root.Children.Add(_data);
        _scroll.ScrollToTop();
        _preferredHeight = PreferredHeight();
        _work.Show(view);
        PaintData();
        PaintTimer();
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
        var height = PreferredHeight();
        if (height != _preferredHeight)
        {
            _preferredHeight = height;
            ViewChanged?.Invoke();
        }
    }

    public int PreferredHeight() => View switch
    {
        WidgetView.Overview => 82 + 33 * _work.Options.Order.Count(_work.Options.Shows) + (_work.Options.Shows(WidgetView.Weather) ? 18 : 0),
        WidgetView.Calendar => Math.Clamp(149 + 43 * (_work.Agenda?.Events.Length ?? 0), 205, 388),
        WidgetView.WorldClock => Math.Clamp(112 + 42 * _work.Options.Zones.Length, 160, 410),
        WidgetView.Weather => 420,
        _ => 228
    };

    internal int MeasuredHeight(int width)
    {
        _root.Measure(new Size(Math.Max(160, width - 18), double.PositiveInfinity));
        return (int)Math.Clamp(Math.Ceiling(_root.DesiredSize.Height) + 12, 118, 425);
    }

    private void PaintOverview()
    {
        var now = DateTimeOffset.Now;
        Text(_data, now.ToString("D"), 13, muted: true);
        foreach (var view in _work.Options.Order.Where(_work.Options.Shows))
        {
            var row = Line(Glyph(view), Ui.Text(Title(view)), Summary(view));
            var button = new Button { Content = row, HorizontalContentAlignment = HorizontalAlignment.Stretch, MinHeight = 32, Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(0, 0, 0, 4) };
            button.SetResourceReference(StyleProperty, "TextAction");
            AutomationProperties.SetName(button, Ui.Text(Title(view)));
            button.Click += (_, _) => Show(view);
            _data.Children.Add(button);
            if (view == WidgetView.Weather) WeatherCredit(_data);
            if (view == WidgetView.Focus)
                _timer = (TextBlock)row.Children[2];
        }
    }

    private string Summary(WidgetView view) => view switch
    {
        WidgetView.Weather => _work.Weather is { } w && w.Matches(w.Place, DateTimeOffset.UtcNow) ? $"{Temperature(w.Celsius)} · {Ui.Text(WeatherName(w.Code))}" + (w.Stale(DateTimeOffset.UtcNow) ? " · " + Ui.Text("Veraltet") : "")
            : Ui.Text(_work.Options.Location is null ? "Stadt auswählen" : "Keine Wetterdaten"),
        WidgetView.Calendar => _work.Agenda?.Events.FirstOrDefault(e => e.End > DateTimeOffset.Now) is { } e ? $"{EventTime(e)} · {EventTitle(e)}"
            : Ui.Text(_work.Options.CalendarPath is null ? "ICS-Datei auswählen" : "Keine anstehenden Termine"),
        WidgetView.WorldClock => string.Join("  ·  ", _work.Options.Zones.Take(2).Select(id =>
            WidgetClock.FindZone(id) is { } zone ? $"{ClockLabel(id, zone)} {ReadClock(zone).Format(_work.Options.ClockFormat, CultureInfo.CurrentCulture)}" : "—")),
        WidgetView.Focus => _work.TimerActive ? Duration(_work.TimerSeconds) : Ui.Format("{0} min", _work.Options.FocusMinutes),
        _ => ""
    };

    private void WeatherTools()
    {
        Text(_tools, Ui.Text("Die Städtesuche sendet den Suchtext an Open-Meteo. Für Vorhersagen werden die gewählten Koordinaten gesendet."), 11, muted: true);
        var row = Horizontal(_tools);
        Text(row, Ui.Text("Stadt"), 12);
        var query = Input(row, "Stadt suchen", "", 165, 80);
        var results = new StackPanel { Margin = new Thickness(0, 0, 0, 4) };
        var button = Button(row, "Suchen", () => { });
        button.Click += async (_, _) => await Search();
        query.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter && button.IsEnabled) { e.Handled = true; await Search(); }
        };
        Button(row, "Standort entfernen", () =>
        {
            _work.Set(_work.Options with { Location = null });
            _work.ClearWeather();
        });
        _tools.Children.Add(results);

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
                if (_disposed || View != WidgetView.Weather || !_tools.Children.Contains(results)) return;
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
            finally { button.IsEnabled = true; }
        }
    }

    private void PaintWeather()
    {
        var now = DateTimeOffset.UtcNow;
        if (_work.Options.Location is { } place)
            Text(_data, place.Name, 15, strong: true);
        WeatherCredit(_data);
        if (_work.Weather is not { } report || !report.Matches(report.Place, now))
        {
            Text(_data, Ui.Text(_work.WeatherMessage ?? (_work.Options.Location is null ? "Stadt auswählen" : "Keine Wetterdaten")), 12, muted: true);
            return;
        }
        if (report.Stale(now)) Text(_data, Ui.Text("Veraltet"), 11, strong: true);
        if (_work.WeatherMessage is { } message) Text(_data, Ui.Text(message), 11, muted: true);
        var zone = WidgetClock.FindZone(report.Zone) ?? TimeZoneInfo.Utc;
        Text(_data, $"{WeatherSymbol(report.Code)}  {Temperature(report.Celsius)}  ·  {Ui.Text(WeatherName(report.Code))}", 20, strong: true);
        string direction = report.Direction is int degrees ? $" · {degrees}°" : "";
        Text(_data, Ui.Format("Gefühlt {0} · Wind {1:0} km/h{2}", Temperature(report.Feels), report.Wind, direction), 12, muted: true);
        Text(_data, Ui.Text("Stündlich"), 13, strong: true);
        var hours = report.Hours.Where(h => h.Time >= now.AddHours(-1)).Take(6).ToArray();
        if (hours.Length > 0)
        {
            var strip = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 2, 0, 5) };
            _data.Children.Add(strip);
            foreach (var hour in hours)
            {
                var cell = new StackPanel();
                strip.Children.Add(cell);
                Text(cell, TimeZoneInfo.ConvertTime(hour.Time, zone).ToString("t"), 11, muted: true);
                Text(cell, $"{WeatherSymbol(hour.Code)} {Temperature(hour.Celsius)}", 12);
                if (hour.Rain is int rain) Text(cell, $"{rain} %", 10, muted: true);
            }
        }
        Text(_data, Ui.Text("Tage"), 13, strong: true);
        foreach (var day in report.Days)
        {
            _data.Children.Add(Line(WeatherSymbol(day.Code), day.Date.ToString("ddd, d MMM"),
                $"{Temperature(day.Low)} / {Temperature(day.High)}{(day.Rain is int rain ? $" · {rain} %" : "")}", symbolFont: true));
        }
        Text(_data, Ui.Format("Aktualisiert {0:g}", TimeZoneInfo.ConvertTime(report.Fetched, zone)), 10, muted: true);
    }

    private void WeatherCredit(Panel parent)
    {
        var credit = Text(parent, "", 10, muted: true);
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
    private static string WeatherSymbol(int code) => code switch { < 0 => "—", 0 => "☀", <= 3 => "☁", <= 48 => "≋", <= 67 => "☂", <= 77 => "❄", <= 82 => "☂", <= 86 => "❄", _ => "ϟ" };
    private static string WeatherName(int code) => code switch
    {
        < 0 => "Unbekannt", 0 => "Klar", 1 or 2 => "Teilweise bewölkt", 3 => "Bewölkt", <= 48 => "Nebel",
        <= 57 => "Nieselregen", <= 67 => "Regen", <= 77 => "Schnee", <= 82 => "Regenschauer", <= 86 => "Schneeschauer", _ => "Gewitter"
    };

    private void CalendarTools()
    {
        var row = Horizontal(_tools);
        Button(row, "ICS-Datei auswählen", () =>
        {
            var picker = new OpenFileDialog { Filter = "iCalendar (*.ics)|*.ics", CheckFileExists = true, Multiselect = false };
            if (picker.ShowDialog(Window.GetWindow(this)) == true)
                _work.Set(_work.Options with { CalendarPath = picker.FileName });
        });
        Button(row, "Neu laden", _work.RefreshCalendar);
        Button(row, "Quelle entfernen", () => _work.Set(_work.Options with { CalendarPath = null }));
    }

    private void PaintCalendar()
    {
        var today = DateTime.Today;
        Text(_data, today.ToString("D"), 16, strong: true);
        if (_work.Options.CalendarPath is { } path)
            Text(_data, Path.GetFileName(path), 11, muted: true);
        if (_work.CalendarMessage is { } problem) Text(_data, Ui.Text(problem), 12, muted: true);
        var events = _work.Agenda?.Events ?? [];
        var tasks = _productivity.Enabled(ProductivityModule.Tasks) ? _productivity.Tasks
            .Where(item => !item.Done && item.Due is { } due && due >= DateOnly.FromDateTime(today) && due < DateOnly.FromDateTime(today.AddDays(14))) : [];
        var agenda = events.Select(item => (Day: item.Start.LocalDateTime.Date < today ? today : item.Start.LocalDateTime.Date,
            Title: EventTitle(item), Detail: EventTime(item), Location: item.Location, Glyph: "\uE787"))
            .Concat(tasks.Select(task => (Day: task.Due!.Value.ToDateTime(TimeOnly.MinValue), Title: task.Title,
                Detail: Ui.Text("Aufgabe"), Location: (string?)null, Glyph: "\uE73A"))).OrderBy(row => row.Day).Take(100).ToArray();
        if (agenda.Length == 0) Text(_data, Ui.Text(_work.Options.CalendarPath is null ? "Wähle eine lokale ICS-Datei für Termine."
            : _work.Agenda is null && _work.CalendarMessage is null ? "Kalender wird geladen …" : "Keine anstehenden Termine"), 12, muted: true);
        foreach (var day in agenda.GroupBy(row => row.Day))
        {
            Text(_data, day.Key == today ? Ui.Text("Heute") : day.Key.ToString("ddd, d MMM"), 12, strong: true);
            foreach (var item in day)
            {
                _data.Children.Add(Line(item.Glyph, item.Title, item.Detail));
                if (item.Location is { Length: > 0 } location) Text(_data, $"      {location}", 11, muted: true);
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
        var row = Horizontal(_tools);
        Text(row, Ui.Text("Zeitzone"), 12);
        var query = Input(row, "Zeitzone suchen", "", 170, 90);
        var results = new StackPanel();
        _tools.Children.Add(results);
        var zones = TimeZoneInfo.GetSystemTimeZones();
        Button(row, "Suchen", Find);
        query.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Find();
        };
        Text(_tools, Ui.Text("Suche nach einer Stadt oder Windows-Zeitzone."), 11, muted: true);

        void Find()
        {
            results.Children.Clear();
            if (_work.Options.Zones.Length >= 8)
            {
                Text(results, Ui.Text("Bis zu acht Weltuhren sind möglich."), 11, muted: true);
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

            bool Match(string text) => CultureInfo.CurrentCulture.CompareInfo.IndexOf(text.Replace('_', ' '), value,
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }
    }

    private static string? Iana(string id) =>
        id.Contains('/') ? id : TimeZoneInfo.TryConvertWindowsIdToIanaId(id, out string? mapped) ? mapped : null;

    private void PaintClocks()
    {
        Text(_data, Ui.Format("Lokal · {0}", ReadClock(TimeZoneInfo.Local).Format(_work.Options.ClockFormat, CultureInfo.CurrentCulture)), 13, muted: true);
        if (_work.Options.Zones.Length == 0) Text(_data, Ui.Text("Keine Weltuhren ausgewählt."), 12, muted: true);
        var options = _work.Options;
        for (int i = 0; i < options.Zones.Length; i++)
        {
            var id = options.Zones[i];
            if (WidgetClock.FindZone(id) is not { } zone) continue;
            var reading = ReadClock(zone);
            string label = ClockLabel(id, zone);
            string detail = reading.Format(options.ClockFormat, CultureInfo.CurrentCulture);
            string sign = reading.Difference < TimeSpan.Zero ? "−" : "+";
            string diff = $"{(int)reading.Difference.Duration().TotalHours:00}:{reading.Difference.Duration().Minutes:00}";
            var row = new Grid { Margin = new Thickness(0, 3, 0, 3), MinHeight = 32 };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            Text(names, label, 13, strong: true);
            Text(names, $"{sign}{diff}" + (reading.DifferentDay ? $" · {reading.Time:d MMM}" : ""), 11, muted: true);
            row.Children.Add(names);
            var time = Label(detail, 23, strong: true);
            time.VerticalAlignment = VerticalAlignment.Center;
            time.Margin = new Thickness(7, 0, 10, 0);
            time.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
            Grid.SetColumn(time, 1);
            row.Children.Add(time);
            var commands = new StackPanel { Orientation = Orientation.Horizontal };
            Grid.SetColumn(commands, 2);
            row.Children.Add(commands);
            int index = i;
            var up = Button(commands, "Nach oben", () => Move(index, -1), content: "↑");
            up.IsEnabled = i > 0;
            var down = Button(commands, "Nach unten", () => Move(index, 1), content: "↓");
            down.IsEnabled = i < options.Zones.Length - 1;
            Button(commands, "Zeitzone entfernen", () => _work.Set(_work.Options with { Zones = _work.Options.Zones.Where(z => z != id).ToArray() }), content: "×");
            _data.Children.Add(row);
        }
    }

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
        _phase = Text(_tools, "", 13, muted: true);
        _timer = Text(_tools, "", 41, strong: true);
        _timer.Margin = new Thickness(0);
        _progress = new ProgressBar { Height = 4, Minimum = 0, Maximum = 1, Margin = new Thickness(0, 5, 0, 9), IsHitTestVisible = false };
        _progress.SetResourceReference(StyleProperty, "IslandWidgetProgress");
        AutomationProperties.SetName(_progress, Ui.Text("Timer-Fortschritt"));
        _tools.Children.Add(_progress);
        _phaseButtons = Horizontal(_tools);
        foreach (var phase in Enum.GetValues<FocusPhase>())
            Button(_phaseButtons, PhaseName(phase), () =>
            {
                _selectedPhase = phase;
                if (_minutes is not null) _minutes.Text = (_work.Options.Seconds(phase) / 60).ToString();
                PaintTimer();
            });
        var row = Horizontal(_tools);
        Text(row, Ui.Text("Minuten"), 11, muted: true);
        _minutes = Input(row, "Dauer in Minuten", (_work.Options.Seconds(_selectedPhase) / 60).ToString(), 52, 3);
        _minutes.TextChanged += (_, _) => PaintTimer();
        _toggle = Button(row, "Timer starten", () =>
        {
            if (_work.TimerActive) _work.Toggle();
            else if (_minutes is not null && int.TryParse(_minutes.Text, out int amount) && amount is >= 1 and <= 180)
                _work.Start(_selectedPhase, amount * 60);
        });
        _toggle.FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets");
        _toggle.MinWidth = 34;
        _toggle.SetResourceReference(StyleProperty, "DockIconButton");
        var actions = Horizontal(_tools);
        _end = Button(actions, "Beenden", _work.Stop);
        _reset = Button(actions, "Neu starten", _work.Reset);
    }

    private void PaintTimer()
    {
        if (_disposed || _timer is null) return;
        if (View == WidgetView.Overview) { _timer.Text = Summary(WidgetView.Focus); return; }
        if (View != WidgetView.Focus || _phase is null || _toggle is null || _progress is null) return;
        var phase = _work.TimerActive ? _work.TimerPhase : _selectedPhase;
        _phase.Text = Ui.Text(PhaseName(phase));
        bool valid = int.TryParse(_minutes?.Text, out int amount) && amount is >= 1 and <= 180;
        _timer.Text = _work.TimerActive ? Duration(_work.TimerSeconds) : valid ? Duration(amount * 60) : "—:—";
        _progress.Value = _work.Progress;
        string action = Ui.Text(_work.TimerRunning ? "Pausieren" : _work.TimerActive ? "Fortsetzen" : "Timer starten");
        _toggle.Content = _work.TimerRunning ? "\uE769" : "\uE768";
        _toggle.ToolTip = action;
        _toggle.IsEnabled = _work.TimerActive || valid;
        AutomationProperties.SetName(_toggle, action);
        if (_phaseButtons is not null) _phaseButtons.IsEnabled = !_work.TimerActive;
        if (_minutes is not null) _minutes.IsEnabled = !_work.TimerActive;
        if (_end is not null) _end.IsEnabled = _work.TimerActive;
        if (_reset is not null) _reset.IsEnabled = _work.TimerActive;
    }

    private static StackPanel Horizontal(Panel parent)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 4) };
        parent.Children.Add(row);
        return row;
    }

    private static void Rule(Panel parent)
    {
        var line = new Border { Height = 1, Margin = new Thickness(0, 0, 0, 2) };
        line.SetResourceReference(Border.BackgroundProperty, "Outline");
        parent.Children.Add(line);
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
        var label = new TextBlock { Text = value, FontSize = size * _textSize / 100, Tag = size,
            FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center };
        if (muted) label.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        return label;
    }

    private Grid Line(string glyph, string title, string detail, bool symbolFont = false)
    {
        var row = new Grid { Margin = new Thickness(0, 1, 0, 1), MinHeight = 22 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(23) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MaxWidth = 250 });
        var icon = Label(glyph, 13, true);
        icon.FontFamily = new(symbolFont ? "Segoe UI Symbol" : "Segoe MDL2 Assets");
        row.Children.Add(icon);
        var heading = Label(title, 12, strong: true);
        heading.Margin = new Thickness(0, 0, 7, 0);
        heading.ToolTip = title;
        Grid.SetColumn(heading, 1);
        row.Children.Add(heading);
        var value = Label(detail, 11, true);
        value.ToolTip = detail;
        Grid.SetColumn(value, 2);
        row.Children.Add(value);
        return row;
    }

    private static Button Button(Panel parent, string title, Action run, bool translated = false, string? content = null)
    {
        string label = translated ? title : Ui.Text(title);
        var button = new Button { Content = content ?? label, Margin = new Thickness(0, 2, 5, 2), MinHeight = 26, Padding = new Thickness(8, 2, 8, 2) };
        button.SetResourceReference(StyleProperty, "TextAction");
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => run();
        parent.Children.Add(button);
        return button;
    }

    private static TextBox Input(Panel parent, string title, string value, int width, int limit)
    {
        var field = new TextBox { Text = value, Width = width, MaxLength = limit, Margin = new Thickness(0, 1, 5, 1) };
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
