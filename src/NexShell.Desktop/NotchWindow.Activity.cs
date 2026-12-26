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
    private bool _showPlayer;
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
        if (!_view.Expanded) { _showPlayer = false; return; }
        _activity = NotchState.Activity(modes?.Current?.Profile.Kind, gaming.Active, _view.MediaRests ? _view.Media is null ? null : Playback.Stopped : _view.Media?.Status, _showPlayer);
        bool home = _activity == IslandActivity.Home;
        MediaPanel.Visibility = LinkVisibility(_activity == IslandActivity.Media);
        var weather = widgets.Options.Shows(WidgetView.Weather) && widgets.Weather is { } report && report.Matches(report.Place, DateTimeOffset.UtcNow) ? widgets.Weather : null;
        // The menu bar shows the time already, so the weather takes the place of the large clock.
        bool clock = !_settings.MenuBar;
        ClockPanel.Visibility = LinkVisibility(home && (clock || weather is not null));
        ClockPanel.Height = clock ? 86 : 60;
        ExpandedTime.Visibility = LinkVisibility(clock);
        HomeWeather.Visibility = LinkVisibility(weather is not null);
        HomeWeather.HorizontalAlignment = clock ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        WeatherDetails.Visibility = LinkVisibility(!clock);
        if (weather is not null)
        {
            WeatherGlyph.Data = WidgetPanel.WeatherGeometry(weather.Code);
            WeatherGlyph.Width = WeatherGlyph.Height = clock ? 22 : 30;
            WeatherValue.FontSize = clock ? 22 : 34;
            WeatherValue.Text = $"{weather.Celsius:0}°";
            WeatherText.Text = Ui.Text(WidgetPanel.WeatherName(weather.Code));
            var today = weather.Days.FirstOrDefault(day => day.Date == DateOnly.FromDateTime(DateTime.Today));
            WeatherRange.Text = today is null ? "" : $"{today.Low:0}° / {today.High:0}°" + (today.Rain is int rain and > 0 ? Ui.Format(" · Regen {0} %", rain) : "");
            AutomationProperties.SetName(HomeWeather, $"{Ui.Text("Wetter")} · {weather.Celsius:0} °C · {WeatherText.Text}");
        }
        PaintDay(widgets, productivity);
        PaintModeTiles(home);

        bool showMode = _view.Expanded && !_view.FileDrag && !HasModule && !_showModuleLinks && !_showSources &&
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

    private string? _download;
    private long _downloadUntil;
    internal event Action<QuickEntry>? EntryAdded;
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
        Day.MediaOpened += () => ActivityMediaClicked(this, new RoutedEventArgs());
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
        bool home = _activity == IslandActivity.Home, player = _activity == IslandActivity.Media;
        Day.Visibility = LinkVisibility(home || player);
        if (!home && !player) return;
        bool tasks = _settings.Productivity.Tasks && productivity.Ready(ProductivityModule.Tasks), timer = widgets.Options.Shows(WidgetView.Focus);
        bool calendar = widgets.Options.Shows(WidgetView.Calendar), weather = widgets.Options.Shows(WidgetView.Weather);
        var rows = IslandDay.Plan(calendar ? widgets.Agenda?.Events ?? [] : [], tasks ? productivity.Tasks : [], DateTimeOffset.Now, home ? 3 : 1);
        if (_download is not null && Environment.TickCount64 > _downloadUntil) _download = null;
        // One invitation at a time, and never beside the music.
        WidgetView? invite = !home ? null : weather && widgets.Options is { Location: null, WeatherInvite: true } ? WidgetView.Weather
            : calendar && widgets.Options is { HasCalendar: false, CalendarInvite: true } ? WidgetView.Calendar : null;
        Day.Paint(new(rows, _download is { } path ? System.IO.Path.GetFileName(path) : null,
            home && _view.Media is { } media ? media.Title ?? _sourceName(media) : null, invite, tasks || timer, widgets.TimerActive, tasks, timer));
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

    private void ActivityMediaClicked(object sender, RoutedEventArgs e)
    {
        _showPlayer = true;
        ModuleLayoutChanged?.Invoke();
    }

    private void LeavePlayerClicked(object sender, RoutedEventArgs e)
    {
        _showPlayer = false;
        KeepAfterNavigation();
        ModuleLayoutChanged?.Invoke();
    }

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

    internal void ShowMode(ModeProfile profile)
    {
        if (_modes is not { } modes) return;
        if (_panel is { } current)
        {
            current.RequestLeave(() => { DismissModule(); ShowMode(profile); });
            return;
        }
        if (HasModule) DismissModule();
        _showSources = _showModuleLinks = _returnToLinks = false;
        _modePanel = new ModePanel(modes, profile, id =>
        {
            RequestModuleClose();
            if (modes.Current?.Profile.Id != id) _ = modes.Activate(id);
        }, () => modes.OpenSettings(profile.Id));
        _modePanel.LayoutChanged += WidgetLayoutChanged;
        ModuleHost.Content = _modePanel;
        KeepAfterNavigation();
        WidgetLayoutChanged();
    }

    private void PaintRun(GamingWorkspace gaming)
    {
        if (_runView is null || _activityWidgets is not { } widgets) return;
        var chosen = _modes?.Current?.Profile.TaskId is Guid id
            ? _activityProductivity?.Tasks.FirstOrDefault(item => item.Id == id && !item.Done)?.Title : null;
        _runView.Paint(_activity, _modes?.Current, gaming, widgets, _view.Media, _cover?.Image, chosen);
    }
}
