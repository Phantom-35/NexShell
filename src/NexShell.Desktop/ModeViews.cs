using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>What the Island needs from the running modes. Views never start or stop anything themselves.</summary>
internal interface IModes
{
    ModeRun? Current { get; }
    IReadOnlyList<ModeProfile> Profiles { get; }
    InstalledApp[] Catalog { get; }
    IReadOnlyList<string> PinnedApps { get; }
    string Describe(ModeProfile profile);
    Task Activate(Guid id);
    void Stop();
    void Save(ModeProfile profile);
    void OpenSettings(Guid id);
    Task<ImageSource?> Icon(string key);
}

internal static class ModeText
{
    public static string Icon(ModeKind kind) => kind == ModeKind.Gaming ? "IconGame" : "IconFocus";

    public static TextBlock Label(double size, bool strong = false, bool muted = false)
    {
        var text = new TextBlock { FontSize = size, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center };
        if (strong) text.FontWeight = FontWeights.SemiBold;
        if (muted) text.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        return text;
    }
}

/// <summary>One mode on the home view: a click runs it, the small gear changes it.</summary>
internal sealed class ModeTile : Grid
{
    private readonly TextBlock _title = ModeText.Label(17, strong: true);
    private readonly TextBlock _detail = ModeText.Label(12, muted: true);
    private readonly Path _icon = InterfaceIcon.Create("IconGame", 20);
    private readonly Button _start = new();
    private readonly Button _edit;
    private readonly Action<ModeProfile> _run, _setup;
    private ModeProfile? _profile;

    public ModeTile(Action<ModeProfile> run, Action<ModeProfile> setup)
    {
        (_run, _setup) = (run, setup);
        Margin = new Thickness(4);
        Height = 96;
        _icon.HorizontalAlignment = HorizontalAlignment.Left;
        _icon.VerticalAlignment = VerticalAlignment.Top;
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
        text.Children.Add(_title);
        text.Children.Add(_detail);
        var content = new Grid();
        content.Children.Add(_icon);
        content.Children.Add(text);
        _start.Content = content;
        _start.SetResourceReference(StyleProperty, "IslandTile");
        _start.Click += (_, _) => { if (_profile is { } profile) { if (profile.Configured) _run(profile); else _setup(profile); } };
        Children.Add(_start);
        _edit = IslandParts.IconButton(null, Ui.Text("Bearbeiten"), IslandParts.Icon("IconSettings"), () => { if (_profile is { } profile) _setup(profile); });
        _edit.HorizontalAlignment = HorizontalAlignment.Right;
        _edit.VerticalAlignment = VerticalAlignment.Top;
        _edit.Margin = new Thickness(0, 4, 4, 0);
        Children.Add(_edit);
    }

    public void Paint(ModeProfile profile, string detail)
    {
        _profile = profile;
        string name = ModeWorkspace.Name(profile);
        InterfaceIcon.Set(_icon, ModeText.Icon(profile.Kind));
        _title.Text = name;
        _detail.Text = profile.Configured ? detail.Length > 0 ? detail : Ui.Text("Noch leer") : Ui.Text("Einmal einrichten");
        _edit.Visibility = profile.Configured ? Visibility.Visible : Visibility.Collapsed;
        _start.ToolTip = profile.Configured && detail.Length > 0 ? detail : null;
        AutomationProperties.SetName(_start, name);
        AutomationProperties.SetHelpText(_start, _detail.Text);
        AutomationProperties.SetName(_edit, Ui.Format("{0} bearbeiten", name));
    }
}

/// <summary>The running mode: one large clock, the steps with their confirmed result, the music and the way out.</summary>
internal sealed class ModeRunView : StackPanel
{
    private readonly TextBlock _clock = ModeText.Label(60, strong: true);
    private readonly TextBlock _caption = ModeText.Label(13, muted: true);
    private readonly TextBlock _numbers = ModeText.Label(13, muted: true);
    private readonly UniformGrid _steps = new() { Columns = 2 };
    private readonly Border _stepFrame;
    private readonly Border _music;
    private readonly TextBlock _song = ModeText.Label(14, strong: true), _artist = ModeText.Label(12, muted: true);
    private readonly Button _play, _timer;
    private readonly DockPanel _footer = new() { Margin = new Thickness(0, 8, 0, 0) };
    private readonly Button _edit;
    private ModeStep[] _shown = [];

    public ModeRunView(Action stop, Action timer, Action edit, Action<MediaAction> media)
    {
        Margin = new Thickness(0, 0, 0, 4);
        var head = new Grid { Height = 72 };
        _clock.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
        _clock.Margin = new Thickness(-3, -10, 0, 0);
        head.Children.Add(_clock);
        var side = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        _caption.HorizontalAlignment = _numbers.HorizontalAlignment = HorizontalAlignment.Right;
        _numbers.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
        side.Children.Add(_caption);
        side.Children.Add(_numbers);
        head.Children.Add(side);
        Children.Add(head);

        _stepFrame = Frame(_steps);
        Children.Add(_stepFrame);

        var controls = new StackPanel { Orientation = Orientation.Horizontal };
        controls.Children.Add(MediaButton("Vorheriger Titel", "IconPrevious", () => media(MediaAction.Previous)));
        controls.Children.Add(_play = MediaButton("Wiedergabe pausieren", "IconPause", () => media(MediaAction.Toggle)));
        controls.Children.Add(MediaButton("Nächster Titel", "IconNext", () => media(MediaAction.Next)));
        var player = new DockPanel { Height = 48, Margin = new Thickness(8, 0, 0, 0) };
        DockPanel.SetDock(controls, Dock.Right);
        player.Children.Add(controls);
        var track = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        track.Children.Add(_song);
        track.Children.Add(_artist);
        player.Children.Add(track);
        _music = Frame(player);
        Children.Add(_music);

        var end = IslandParts.Primary(Ui.Text("Beenden"), stop);
        end.MinWidth = 120;
        DockPanel.SetDock(end, Dock.Right);
        _footer.LastChildFill = false;
        _footer.Children.Add(end);
        _footer.Children.Add(_edit = IslandParts.Button(null, Ui.Text("Bearbeiten"), edit, "IconSettings"));
        _footer.Children.Add(_timer = IslandParts.Button(null, Ui.Text("Pause"), timer, "IconPause"));
        Children.Add(_footer);
    }

    public void Paint(IslandActivity activity, ModeRun? run, GamingWorkspace gaming, WidgetWorkspace widgets, MediaItem? media, string? task)
    {
        bool game = activity == IslandActivity.Gaming;
        bool countdown = widgets.TimerActive && !game;
        int seconds = run is null ? 0 : (int)Math.Min(int.MaxValue, (NativeWindows.ElapsedMilliseconds - run.Started) / 1000);
        _clock.Text = countdown ? WidgetPanel.Duration(widgets.TimerSeconds) : run is null ? DateTime.Now.ToString("t") : Elapsed(seconds);
        _caption.Text = task ?? (countdown ? widgets.TimerPhase == FocusPhase.Focus ? "" : Ui.Text(WidgetPanel.PhaseName(widgets.TimerPhase)) :
            game && gaming.ObservedGame?.Name is { } name ? System.IO.Path.GetFileNameWithoutExtension(name) : "");
        _numbers.Text = !game ? "" : string.Join("   ", new[]
        {
            gaming.Fps is double fps ? $"{fps:0} FPS" : null, gaming.Gpu?.Busy is double load ? $"GPU {load:0} %" : null,
            gaming.Gpu?.Temperature is double heat ? $"{heat:0} °C" : null
        }.OfType<string>());
        _numbers.Visibility = _numbers.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        var steps = run?.Steps.Where(step => step.Kind != ModeStepKind.Timer).ToArray() ?? [];
        if (!_shown.SequenceEqual(steps))
        {
            _shown = steps;
            _steps.Children.Clear();
            foreach (var step in steps) _steps.Children.Add(Row(step));
        }
        _stepFrame.Visibility = steps.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        _music.Visibility = media is null ? Visibility.Collapsed : Visibility.Visible;
        if (media is not null)
        {
            _song.Text = media.Title ?? Ui.Text("Unbekannter Titel");
            _artist.Text = media.Artist ?? "";
            _artist.Visibility = _artist.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            bool playing = media.Status == Playback.Playing;
            ((Path)_play.Content).Data = IslandParts.Icon(playing ? "IconPause" : "IconPlay");
            AutomationProperties.SetName(_play, Ui.Text(playing ? "Wiedergabe pausieren" : "Wiedergabe starten"));
            _play.IsEnabled = media.CanToggle;
        }
        _timer.Visibility = countdown ? Visibility.Visible : Visibility.Collapsed;
        if (countdown && _timer.Content is StackPanel { Children: [Path glyph, TextBlock label] })
        {
            InterfaceIcon.Set(glyph, widgets.TimerRunning ? "IconPause" : "IconPlay");
            label.Text = Ui.Text(widgets.TimerRunning ? "Pause" : "Weiter");
            AutomationProperties.SetName(_timer, label.Text);
        }
        _edit.Visibility = run is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private static string Elapsed(int seconds) => seconds >= 3600 ? $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}" : $"{seconds / 60:00}:{seconds % 60:00}";

    private static Border Frame(UIElement content)
    {
        var frame = new Border { Child = content, Margin = new Thickness(0, 8, 0, 0) };
        frame.SetResourceReference(StyleProperty, "GlassGroup");
        return frame;
    }

    private static Button MediaButton(string name, string icon, Action run)
    {
        var button = new Button { Width = 40, Height = 40 };
        button.SetResourceReference(StyleProperty, "DockIconButton");
        var glyph = new Path { Width = 17, Height = 17, Stretch = Stretch.Uniform, Data = IslandParts.Icon(icon) };
        glyph.SetBinding(Shape.FillProperty, new System.Windows.Data.Binding("Foreground") { Source = button });
        button.Content = glyph;
        AutomationProperties.SetName(button, Ui.Text(name));
        button.Click += (_, _) => run();
        return button;
    }

    private static UIElement Row(ModeStep step)
    {
        bool good = step.Result is ModeActionResult.Done or ModeActionResult.AlreadyOpen ||
            step.Result == ModeActionResult.Requested && step.Kind != ModeStepKind.Music;
        var row = new DockPanel { Height = 32, Margin = new Thickness(8, 0, 8, 0) };
        var mark = InterfaceIcon.Create(good ? "IconCheck" : step.Result == ModeActionResult.Running ? "IconMore" : "IconClose", 14);
        mark.SetResourceReference(Shape.StrokeProperty, good ? "Accent" : step.Result == ModeActionResult.Running ? "Muted" : "Warning");
        DockPanel.SetDock(mark, Dock.Left);
        row.Children.Add(mark);
        var label = ModeText.Label(13);
        string state = step.Result switch
        {
            ModeActionResult.Running => Ui.Text("startet"),
            ModeActionResult.Requested when step.Kind == ModeStepKind.Music => Ui.Text("in Spotify auf Play tippen"),
            ModeActionResult.Unavailable => Ui.Text("nicht gefunden"),
            ModeActionResult.Failed => Ui.Text("ging nicht"),
            _ => ""
        };
        label.Text = state.Length > 0 ? $"{step.Label}: {state}" : step.Label;
        label.ToolTip = label.Text;
        label.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(label);
        return row;
    }
}
