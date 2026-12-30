using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

public partial class NotchWindow
{
    private IslandActivity _activity;
    private IModes? _modes;
    private WidgetWorkspace? _activityWidgets;
    private ProductivityWorkspace? _activityProductivity;
    private ModeRunView? _runView;

    private void PaintActivity(GamingWorkspace gaming, WidgetWorkspace widgets, ProductivityWorkspace productivity, IModes? modes)
    {
        _gamingValues = gaming;
        _modes = modes;
        _activityWidgets = widgets;
        _activityProductivity = productivity;
        if (!_view.Expanded) { _music = null; return; }
        // Opened by itself the Island shows what is going on. A chosen tab stays until it closes.
        if (_view.Media is null) _music = null;
        _activity = NotchState.Activity(modes?.Current?.Profile.Kind, gaming.Active,
            _view.Media is null || _music == false || _view.MediaRests && _music is null ? null : _view.Media.Status, _music == true);
        bool home = _activity == IslandActivity.Home;
        MediaPanel.Visibility = LinkVisibility(_activity == IslandActivity.Media);
        var weather = widgets.Options.Shows(WidgetView.Weather) && widgets.Weather is { } report && report.Matches(report.Place, DateTimeOffset.UtcNow) ? widgets.Weather : null;
        // The menu bar shows the time already, so the weather takes the place of the large clock.
        bool clock = !_settings.MenuBar;
        ClockPanel.Visibility = LinkVisibility(home && (clock || weather is not null));
        ClockSide.Visibility = LinkVisibility(clock);
        HomeWeather.Visibility = LinkVisibility(weather is not null);
        WeatherNow.Visibility = LinkVisibility(!clock);
        if (home && weather is not null) PaintWeather(weather, clock);
        PaintDay(widgets, productivity);
        PaintModeTiles(home);

        bool showMode = _view.Expanded && !_view.FileDrag && !HasModule && !_showSources &&
            _activity is IslandActivity.Gaming or IslandActivity.Focus;
        ModeActivityHost.Visibility = LinkVisibility(showMode);
        if (!showMode) return;
        if (_runView is null)
        {
            _runView = new ModeRunView(
                () =>
                {
                    KeepAfterNavigation();
                    if (_modes?.Current is not null) _modes.Stop();
                    else if (_activity == IslandActivity.Gaming) QuickGameMode?.Invoke();
                    else QuickTimer?.Invoke();
                },
                () => _activityWidgets?.Toggle(),
                () => { if (_modes?.Current is { } run) ShowMode(run.Profile); },
                action => MediaCommand?.Invoke(_view.Media?.Id, action, 0));
            ModeActivityHost.Content = _runView;
        }
        PaintRun(gaming);
    }

    private string? _weatherShown;

    /// <summary>Now on the left, the next hours beside it. The large clock takes the left place where no menu bar shows the time.</summary>
    private void PaintWeather(WeatherReport weather, bool clock)
    {
        var now = DateTimeOffset.UtcNow;
        var zone = WidgetClock.FindZone(weather.Zone) ?? TimeZoneInfo.Utc;
        var today = weather.Days.FirstOrDefault(day => day.Date == DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime));
        var hours = weather.Hours.Where(hour => hour.Time > now).Take(clock ? 3 : 5).ToArray();
        string name = Ui.Text(WidgetPanel.WeatherName(weather.Code));
        string shown = $"{Ui.Revision}|{clock}|{weather.Fetched.Ticks}|{today?.Date}|{hours.FirstOrDefault()?.Time.Ticks}";
        if (shown == _weatherShown) return;
        _weatherShown = shown;
        WeatherValue.Text = $"{weather.Celsius:0}°";
        WeatherText.Text = today is null ? name : Ui.Format("{0}, bis {1}°", name, $"{today.High:0}");
        AutomationProperties.SetName(HomeWeather, $"{Ui.Text("Wetter")} · {weather.Celsius:0} °C · {name}");
        HomeWeather.ToolTip = today is null ? name : $"{name}, {today.Low:0}° / {today.High:0}°" + (today.Rain is int rain and > 0 ? Ui.Format(" · Regen {0} %", rain) : "");
        WeatherHours.Children.Clear();
        // Beside the clock nothing else says how warm it is now.
        if (clock) Hour(Ui.Text("Jetzt"), weather.Code, weather.Celsius);
        string pattern = System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('H') ? "HH:mm" : "h tt";
        foreach (var hour in hours) Hour(TimeZoneInfo.ConvertTime(hour.Time, zone).ToString(pattern, System.Globalization.CultureInfo.CurrentCulture), hour.Code, hour.Celsius);

        void Hour(string time, int code, double celsius)
        {
            var cell = new StackPanel { Width = 50 };
            Line(IslandParts.Muted(time, 12), 0);
            var icon = InterfaceIcon.Create("IconAppearance", 20);
            icon.Data = WidgetPanel.WeatherGeometry(code);
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            icon.Margin = new Thickness(0, 8, 0, 7);
            cell.Children.Add(icon);
            Line(new SoftText { Text = $"{celsius:0}°", FontSize = 14, FontWeight = FontWeights.SemiBold }, 2);
            WeatherHours.Children.Add(cell);

            void Line(TextBlock text, double left)
            {
                text.HorizontalAlignment = HorizontalAlignment.Center;
                text.TextWrapping = TextWrapping.NoWrap;
                text.Margin = new Thickness(left, 0, 0, 0);
                text.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
                cell.Children.Add(text);
            }
        }
    }

    private string? _download;
    private long _downloadUntil;
    internal event Func<QuickEntry, string?>? EntryAdded;
    internal event Action<Guid>? TaskCompleted;
    internal event Action<WidgetView>? InviteDismissed;
    internal event Action<string>? DownloadRequested;
    internal bool Typing => Day.Typing;

    internal void OfferDownload(string path)
    {
        _download = path;
        _downloadUntil = Environment.TickCount64 + 600_000;
    }

    private void ConnectDay()
    {
        Day.Opened += row =>
        {
            if (row.Kind == DayRowKind.Event) WidgetRequested?.Invoke(WidgetView.Calendar);
            else ProductivityRequested?.Invoke(ProductivityModule.Tasks);
        };
        Day.Completed += id => TaskCompleted?.Invoke(id);
        Day.Added += entry => EntryAdded?.Invoke(entry);
        Day.InviteOpened += view => WidgetRequested?.Invoke(view);
        Day.InviteDismissed += view => InviteDismissed?.Invoke(view);
        Day.DownloadOpened += () =>
        {
            if (_download is not { } path) return;
            _download = null;
            DownloadRequested?.Invoke(path);
            ModuleLayoutChanged?.Invoke();
        };
        Day.KeyboardWanted += () => SetKeyboardMode(true);
        Day.KeyboardDone += () =>
        {
            SetKeyboardMode(false);
            OutsideDismissed?.Invoke(true);
        };
        // While somebody types the Island stays open; leaving the line hands it back to the pointer.
        Day.IsKeyboardFocusWithinChanged += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (!Day.Typing && !HasModule) SetKeyboardMode(false);
            ModuleLayoutChanged?.Invoke();
        });
    }

    internal void FocusEntry()
    {
        if (!Day.IsVisible) return;
        SetKeyboardMode(true);
        Day.FocusEntry();
    }

    private void PaintDay(WidgetWorkspace widgets, ProductivityWorkspace productivity)
    {
        bool home = _activity == IslandActivity.Home;
        Day.Visibility = LinkVisibility(home);
        if (!home) return;
        bool tasks = _settings.Productivity.Tasks && productivity.Ready(ProductivityModule.Tasks), timer = widgets.Options.Shows(WidgetView.Focus);
        bool calendar = widgets.Options.Shows(WidgetView.Calendar), weather = widgets.Options.Shows(WidgetView.Weather);
        var rows = IslandDay.Plan(calendar ? widgets.Agenda?.Events ?? [] : [], tasks ? productivity.Tasks : [], DateTimeOffset.Now, 4);
        if (_download is not null && Environment.TickCount64 > _downloadUntil) _download = null;
        // One invitation at a time.
        WidgetView? invite = weather && widgets.Options is { Location: null, WeatherInvite: true } ? WidgetView.Weather
            : calendar && widgets.Options is { HasCalendar: false, CalendarInvite: true } ? WidgetView.Calendar : null;
        if (Day.Paint(new(rows, _download is { } path ? System.IO.Path.GetFileName(path) : null,
            invite, tasks || timer, widgets.TimerActive, tasks, timer)))
        {
            // The new rows must reach the synchronous height measurement in this same update.
            Day.InvalidateMeasure();
            NotchContent.InvalidateMeasure();
            Details.InvalidateMeasure();
        }
    }

    private IslandGlance? ReadGlance() => _activityWidgets is not { } widgets || _activityProductivity is not { } productivity ? null
        : IslandDay.Glance(widgets.Options.Shows(WidgetView.Calendar) ? widgets.Agenda?.Events ?? [] : [],
            _settings.Productivity.Tasks ? productivity.Tasks : [], widgets.Options.Shows(WidgetView.Weather) ? widgets.Weather : null, DateTimeOffset.Now);

    private IslandGlance? _glance;

    private void PaintGlance(bool visible)
    {
        _glance = ReadGlance();
        Glance.Visibility = LinkVisibility(visible && _glance is not null);
        if (Glance.Visibility != Visibility.Visible || _glance is not { } glance) return;
        GlanceGlyph.Data = glance.Kind switch
        {
            GlanceKind.Weather => WidgetPanel.WeatherGeometry(glance.Code), GlanceKind.Event => IslandParts.Icon("IconCalendar"),
            GlanceKind.Reminder => IslandParts.Icon("IconBell"), _ => IslandParts.Icon("IconTasks")
        };
        GlanceText.Text = glance.Kind switch
        {
            GlanceKind.Weather => $"{glance.Number}°", GlanceKind.Tasks => Ui.Format("{0} heute", glance.Number),
            _ => $"{glance.When?.ToLocalTime():t}  {(string.IsNullOrEmpty(glance.Title) ? Ui.Text("Termin") : glance.Title)}"
        };
        // Beside the clock there is room for a short text only.
        GlanceText.MaxWidth = _settings.MenuBar ? 190 : 118;
        Glance.Margin = new Thickness(_settings.MenuBar ? -12 : 12, 0, 1, 0);
        AutomationProperties.SetName(Glance, GlanceText.Text);
    }

    internal bool GlanceStale => !_view.Expanded && !_view.Hidden && ReadGlance() != _glance;

    private void PaintModeTiles(bool home)
    {
        var profiles = home && _modes is { } modes ? modes.Profiles.Take(4).ToArray() : [];
        ModeTiles.Visibility = LinkVisibility(profiles.Length > 0);
        while (ModeTiles.Children.Count > profiles.Length) ModeTiles.Children.RemoveAt(ModeTiles.Children.Count - 1);
        while (ModeTiles.Children.Count < profiles.Length) ModeTiles.Children.Add(new ModeTile(StartMode, ShowMode));
        for (int i = 0; i < profiles.Length; i++) ((ModeTile)ModeTiles.Children[i]).Paint(profiles[i], _modes!.Describe(profiles[i]), _modes.Current?.Profile.Id == profiles[i].Id);
    }

    private void StartMode(ModeProfile profile)
    {
        KeepAfterNavigation();
        _ = _modes?.Activate(profile.Id);
    }

    private ModePanel? _modePanel;
    internal bool ModeOpen => _modePanel is not null;

    private void PaintRun(GamingWorkspace gaming)
    {
        if (_runView is null || _activityWidgets is not { } widgets) return;
        var chosen = _modes?.Current?.Profile.TaskId is Guid id
            ? _activityProductivity?.Tasks.FirstOrDefault(item => item.Id == id && !item.Done)?.Title : null;
        _runView.Paint(_activity, _modes?.Current, gaming, widgets, _view.Media, _cover?.Image, chosen);
    }
}
