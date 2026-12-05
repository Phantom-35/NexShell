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
    private ModeWorkspace? _modes;
    private WidgetWorkspace? _activityWidgets;
    private ProductivityWorkspace? _activityProductivity;
    private ActivitySummary? _activitySummary;

    private void PaintActivity(GamingWorkspace gaming, WidgetWorkspace widgets, ProductivityWorkspace productivity, ModeWorkspace? modes)
    {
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

        bool showMode = _view.Expanded && !_view.FileDrag && !HasModule && !_showModuleLinks && !_showSources &&
            _activity is IslandActivity.Gaming or IslandActivity.Focus;
        ModeActivityHost.Visibility = LinkVisibility(showMode);
        if (!showMode) return;
        if (_activitySummary is null)
        {
            _activitySummary = new ActivitySummary(
                () =>
                {
                    KeepAfterNavigation();
                    _modes?.Toggle(_activity == IslandActivity.Gaming ? ModeKind.Gaming : ModeKind.Focus);
                },
                () => _activityWidgets?.Toggle(),
                () => { _showPlayer = true; ModuleLayoutChanged?.Invoke(); },
                () => { if (_activity == IslandActivity.Gaming) GamingRequested?.Invoke(); else ProductivityRequested?.Invoke(ProductivityModule.Tasks); });
            ModeActivityHost.Content = _activitySummary;
        }
        _activitySummary.Paint(_activity, modes?.Current, gaming, widgets, productivity, _view.Media, _sourceName);
    }

    private void PaintNext(bool home, WidgetWorkspace widgets, ProductivityWorkspace productivity)
    {
        var next = widgets.Options.Shows(WidgetView.Calendar) ? widgets.Agenda?.Events.FirstOrDefault(item => item.End > DateTimeOffset.Now) : null;
        var task = _settings.Productivity.Tasks ? productivity.Tasks.Where(item => !item.Done)
            .OrderBy(item => item.Due ?? DateOnly.MaxValue).ThenByDescending(item => item.Priority).FirstOrDefault() : null;
        _nextIsCalendar = next is not null;
        HomeNext.Visibility = LinkVisibility(home && (next is not null || task is not null));
        if (HomeNext.Visibility != Visibility.Visible) return;
        HomeNextHeading.Text = Ui.Text(next is not null ? "Nächster Termin" : "Nächste Aufgabe");
        HomeNextValue.Text = next is not null ? $"{next.Title} · {next.Start.ToLocalTime():g}" : task!.Title;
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

    private sealed class ActivitySummary : StackPanel
    {
        private readonly TextBlock _title = Text(22, true);
        private readonly TextBlock _context = Text(12);
        private readonly TextBlock _task = Text(15, true);
        private readonly TextBlock _status = Text(12);
        private readonly UniformGrid _metrics = new() { Rows = 1, Margin = new Thickness(0, 12, 0, 8) };
        private readonly TextBlock[] _numbers = [Text(26, true), Text(26, true), Text(26, true)];
        private readonly GamingPanel.Plot _plot = new();
        private readonly Button _timer;
        private readonly Button _more;
        private readonly Button _media;

        public ActivitySummary(Action stop, Action timer, Action media, Action more)
        {
            Margin = new Thickness(0, 8, 0, 4);
            var title = new DockPanel();
            var stopButton = ActionButton("Beenden", "IconClose", stop);
            DockPanel.SetDock(stopButton, Dock.Right);
            title.Children.Add(stopButton);
            var labels = new StackPanel();
            labels.Children.Add(_title);
            labels.Children.Add(_context);
            title.Children.Add(labels);
            Children.Add(title);
            _task.Margin = new Thickness(0, 12, 0, 0);
            Children.Add(_task);
            string[] headings = ["FPS", "GPU", "VRAM"];
            for (int i = 0; i < _numbers.Length; i++)
            {
                var cell = new StackPanel();
                _numbers[i].Typography.NumeralAlignment = System.Windows.FontNumeralAlignment.Tabular;
                cell.Children.Add(new TextBlock { Text = headings[i], FontSize = 11 });
                cell.Children.Add(_numbers[i]);
                _metrics.Children.Add(cell);
            }
            Children.Add(_metrics);
            Children.Add(_plot);
            var footer = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            _more = ActionButton("Details", "IconRight", more);
            _media = ActionButton("Mediensteuerung", "IconMusic", media);
            _timer = ActionButton("Fokus-Timer", "IconClock", timer);
            foreach (var button in new[] { _more, _media, _timer })
            {
                DockPanel.SetDock(button, Dock.Right);
                footer.Children.Add(button);
            }
            _status.TextWrapping = TextWrapping.Wrap;
            _status.VerticalAlignment = VerticalAlignment.Center;
            footer.Children.Add(_status);
            Children.Add(footer);
        }

        public void Paint(IslandActivity activity, ModeRun? run, GamingWorkspace gaming, WidgetWorkspace widgets,
            ProductivityWorkspace productivity, MediaItem? media, Func<MediaItem, string> source)
        {
            bool game = activity == IslandActivity.Gaming;
            _title.Text = run?.Profile.Name is { Length: > 0 } name ? name :
                Ui.Text(game ? "Gaming-Sitzung" : "Konzentriert arbeiten");
            string duration = run is null ? "" : WidgetPanel.Duration((int)Math.Min(int.MaxValue, (NativeWindows.ElapsedMilliseconds - run.Started) / 1000));
            _context.Text = game
                ? string.Join(" · ", new[] { gaming.ObservedGame?.Name, duration, media is null ? null : source(media) }.Where(s => !string.IsNullOrEmpty(s)))
                : widgets.TimerActive ? WidgetPanel.Duration(widgets.TimerSeconds) + " · " + Ui.Text(WidgetPanel.PhaseName(widgets.TimerPhase)) : duration;
            _context.Visibility = LinkVisibility(_context.Text.Length > 0);
            _context.FontSize = !game && widgets.TimerActive ? 22 : 12;
            _context.Typography.NumeralAlignment = System.Windows.FontNumeralAlignment.Tabular;
            var chosen = !game && run?.Profile.TaskId is Guid id
                ? productivity.Tasks.FirstOrDefault(item => item.Id == id && !item.Done) : null;
            _task.Text = chosen?.Title ?? "";
            _task.Visibility = LinkVisibility(chosen is not null);
            _metrics.Visibility = LinkVisibility(game);
            _numbers[0].Text = GamingPanel.Numeric(gaming.Fps);
            _numbers[1].Text = GamingPanel.Percent(gaming.Gpu?.Busy);
            _numbers[2].Text = GamingPanel.Percent(gaming.Gpu?.DedicatedPercent);
            double?[] points = game ? gaming.History.Select(point => point.Gpu).TakeLast(45).ToArray() : [];
            _plot.Visibility = LinkVisibility(points.Count(point => point.HasValue) > 1);
            if (_plot.Visibility == Visibility.Visible)
            {
                _plot.ToolTip = Ui.Text("GPU-Verlauf · 0–100 %");
                _plot.Set(points, 100);
            }
            _timer.Visibility = LinkVisibility(!game && widgets.Options.Shows(WidgetView.Focus));
            InterfaceIcon.Set((System.Windows.Shapes.Path)_timer.Content, widgets.TimerRunning ? "IconPause" : "IconPlay");
            _more.Visibility = LinkVisibility(game || productivity.Enabled(ProductivityModule.Tasks));
            _media.Visibility = LinkVisibility(media is not null);
            _status.Text = run is null ? "" : run.Preparing ? Ui.Text("Profil wird aktiviert …")
                : string.Join(" · ", run.Actions.Select(action => $"{action.Label} {Ui.Text(action.Result switch
                {
                    ModeActionResult.AlreadyOpen => "bereits aktiv",
                    ModeActionResult.Requested => "angefordert",
                    ModeActionResult.Failed => "fehlgeschlagen",
                    _ => "nicht verfügbar"
                })}").Prepend(run.Profile.Quiet ? Ui.Text("NexShell-Routinehinweise reduziert") : "").Where(s => s.Length > 0));
        }

        private static TextBlock Text(double size, bool strong = false)
        {
            var text = new TextBlock { FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis };
            text.SetResourceReference(TextBlock.ForegroundProperty, strong ? "Text" : "Muted");
            if (strong) text.FontWeight = FontWeights.SemiBold;
            return text;
        }

        private static Button ActionButton(string name, string icon, Action action)
        {
            var button = new Button { Width = 36, Height = 36, Content = InterfaceIcon.Create(icon, 17), ToolTip = Ui.Text(name) };
            button.SetResourceReference(StyleProperty, "DockIconButton");
            AutomationProperties.SetName(button, Ui.Text(name));
            button.Click += (_, _) => action();
            return button;
        }
    }
}
