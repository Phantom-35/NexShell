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
    private bool _nextIsCalendar;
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
        _activity = NotchState.Activity(modes?.Current?.Profile.Kind, gaming.Active, _view.Media?.Status, _showPlayer);
        bool home = _activity == IslandActivity.Home;
        ClockPanel.Visibility = LinkVisibility(home);
        MediaPanel.Visibility = LinkVisibility(_activity == IslandActivity.Media);
        HomeMedia.Visibility = LinkVisibility(home && _view.Media is not null);
        var weather = widgets.Options.Shows(WidgetView.Weather) ? widgets.Weather : null;
        HomeWeather.Visibility = LinkVisibility(home && weather is not null);
        if (weather is not null)
        {
            HomeWeather.Content = $"{weather.Celsius:0} °C";
            AutomationProperties.SetName(HomeWeather, Ui.Text("Wetter"));
        }
        PaintNext(home, widgets, productivity);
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

    private void PaintNext(bool home, WidgetWorkspace widgets, ProductivityWorkspace productivity)
    {
        var next = widgets.Options.Shows(WidgetView.Calendar) ? widgets.Agenda?.Events.FirstOrDefault(item => item.End > DateTimeOffset.Now) : null;
        var task = _settings.Productivity.Tasks ? productivity.Tasks.Where(item => !item.Done)
            .OrderBy(item => item.Due ?? DateOnly.MaxValue).ThenByDescending(item => item.Priority).FirstOrDefault() : null;
        _nextIsCalendar = next is not null;
        HomeNext.Visibility = LinkVisibility(home && (next is not null || task is not null));
        if (HomeNext.Visibility != Visibility.Visible) return;
        string when = next is not null ? next.Start.ToLocalTime() is var start && start.Date == DateTime.Today ? $"{start:t}" : $"{start:g}"
            : task!.Due is { } due ? due.ToString("d", System.Globalization.CultureInfo.CurrentCulture) : "";
        string kind = Ui.Text(next is not null ? "Nächster Termin" : "Nächste Aufgabe");
        HomeNextHeading.Text = when.Length > 0 ? $"{kind}, {when}" : kind;
        HomeNextValue.Text = next?.Title ?? task!.Title;
        AutomationProperties.SetName(HomeNextLink, $"{HomeNextHeading.Text} · {HomeNextValue.Text}");
    }

    private void HomeNextClicked(object sender, RoutedEventArgs e)
    {
        if (_nextIsCalendar) WidgetRequested?.Invoke(WidgetView.Calendar);
        else ProductivityRequested?.Invoke(ProductivityModule.Tasks);
    }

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
