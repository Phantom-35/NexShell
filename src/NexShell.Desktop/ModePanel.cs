using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using NexShell.Core;

namespace NexShell.Desktop;

/// <summary>Sets a mode up inside the Island: apps, playlist and the few system changes, saved as they are chosen.</summary>
internal sealed class ModePanel : UserControl, IIslandPage
{
    private readonly Action _back;
    public string? Detail => Heading;
    public UIElement? Actions => null;
    public void Up() => _back();

    private static readonly string[] GameApps = ["Discord", "Steam", "Epic Games Launcher", "OBS Studio", "TeamSpeak", "Battle.net", "EA", "Ubisoft Connect", "Xbox"];
    private static readonly string[] WorkApps = ["Obsidian", "Notion", "Visual Studio Code", "Word", "OneNote", "Outlook", "Claude", "ChatGPT", "Google Chrome", "Firefox"];
    private readonly IModes _modes;
    private readonly StackPanel _body = new() { Margin = IslandParts.Insets };
    private readonly UniformGrid _apps = new() { Columns = 4, Margin = new Thickness(-4, 0, -4, 0) };
    private readonly TextBlock _playlist = ModeText.Label(14, strong: true);
    private readonly TextBlock _hint = IslandParts.Muted("");
    private readonly Button _clear;
    private ModeProfile _profile;

    public event Action? LayoutChanged;
    public string Heading => ModeWorkspace.Name(_profile);
    public string Icon => ModeText.Icon(_profile.Kind);

    public ModePanel(IModes modes, ModeProfile profile, Action<Guid> start, Action openSettings, Action back)
    {
        _modes = modes;
        _back = back;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; back(); } };
        _profile = profile.Configured ? profile : Suggest(profile);

        _body.Children.Add(Section("Apps öffnen", IslandParts.Chip(null, Ui.Text("Andere Apps"), openSettings)));
        _body.Children.Add(_apps);
        BuildApps();

        _body.Children.Add(Section("Musik starten"));
        var music = IslandParts.Group(_body);
        var row = new DockPanel { MinHeight = 40, Margin = new Thickness(0) };
        var paste = IslandParts.Chip(null, Ui.Text("Link einfügen"), PastePlaylist);
        _clear = IslandParts.IconButton(null, Ui.Text("Playlist entfernen"), IslandParts.Icon("IconClose"), () => SetPlaylist(null, null));
        foreach (var button in new[] { _clear, paste })
        {
            button.VerticalAlignment = VerticalAlignment.Center;
            button.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(button, Dock.Right);
            row.Children.Add(button);
        }
        row.Children.Add(_playlist);
        music.Children.Add(row);
        _hint.Margin = new Thickness(0, 0, 0, 8);
        AutomationProperties.SetLiveSetting(_hint, AutomationLiveSetting.Polite);
        music.Children.Add(_hint);
        PaintPlaylist();

        _body.Children.Add(Section("Am PC"));
        var system = IslandParts.Group(_body);
        VolumeRow(system);
        Switch(system, "Andere Fenster wegräumen", _profile.TidyWindows, on => _profile with { TidyWindows = on });
        Switch(system, "Dock ausblenden", _profile.HideDock, on => _profile with { HideDock = on });
        if (_profile.Kind == ModeKind.Focus)
            Switch(system, "Fokus-Timer starten", _profile.Timer, on => _profile with { Timer = on });
        else
            Switch(system, "Von selbst starten, wenn ein Spiel läuft", _profile.StartWithGame, on => _profile with { StartWithGame = on });
        Switch(system, "Geöffnete Apps am Ende schließen", _profile.CloseApps, on => _profile with { CloseApps = on });

        var go = IslandParts.Primary(Ui.Text(modes.Current?.Profile.Id == profile.Id ? "Fertig" : "Speichern und starten"),
            () => { Save(_profile with { Ready = true }); start(_profile.Id); });
        go.Height = 44;
        go.Margin = new Thickness(IslandParts.Inset, 8, IslandParts.Inset, 18);
        // The list may scroll, the way to start never does.
        DockPanel.SetDock(go, Dock.Bottom);
        var page = new DockPanel();
        page.Children.Add(go);
        page.Children.Add(new ScrollViewer { Content = _body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        Content = page;
    }

    public int MeasuredHeight(int width) => IslandParts.Height(_body, width, 160, 430) + 70;

    private ModeProfile Suggest(ModeProfile profile)
    {
        if (profile.Kind == ModeKind.Focus) return profile with { TidyWindows = true, HideDock = true };
        return Find("Discord") is { } chat ? profile with { Apps = [chat.Key] } : profile;
    }

    private InstalledApp? Find(string name) => _modes.Catalog.FirstOrDefault(app => app.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private void Save(ModeProfile profile)
    {
        _profile = profile;
        _modes.Save(profile);
    }

    private static DockPanel Section(string title, UIElement? trailing = null)
    {
        var label = IslandParts.Title(Ui.Text(title));
        var header = IslandParts.Header(label, trailing);
        header.Margin = new Thickness(0, 6, 0, 2);
        return header;
    }

    private void BuildApps()
    {
        var known = (_profile.Kind == ModeKind.Gaming ? GameApps : WorkApps).Select(Find).OfType<InstalledApp>().Select(app => app.Key);
        var offered = _profile.Apps.Concat(known).Concat(_modes.PinnedApps).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(key => !AppName(key).StartsWith("Spotify", StringComparison.OrdinalIgnoreCase)).Take(8);
        foreach (string key in offered) _apps.Children.Add(AppTile(key));
    }

    private string AppName(string key) => _modes.Catalog.FirstOrDefault(app => app.Key.Equals(key, StringComparison.OrdinalIgnoreCase))?.Name ?? DockModel.Label(key);

    private Button AppTile(string key)
    {
        string name = AppName(key);
        var image = new Image { Width = 34, Height = 34 };
        var label = ModeText.Label(12);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.Margin = new Thickness(0, 6, 0, 0);
        label.Text = name;
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(image);
        stack.Children.Add(label);
        var tick = InterfaceIcon.Create("IconCheck", 10);
        tick.StrokeThickness = 2.2;
        tick.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "ControlTileText");
        var check = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Child = tick, Margin = new Thickness(0, -1, -1, 0),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
        check.SetResourceReference(BackgroundProperty, "ControlTileOn");
        var content = new Grid();
        content.Children.Add(stack);
        content.Children.Add(check);
        var tile = new Button { Height = 84, Margin = new Thickness(4), Padding = new Thickness(8), Content = content };
        tile.SetResourceReference(StyleProperty, "IslandTile");
        tile.Click += (_, _) =>
        {
            var apps = Chosen() ? _profile.Apps.Where(item => !item.Equals(key, StringComparison.OrdinalIgnoreCase)).ToArray()
                : [.. _profile.Apps.Take(7), key];
            Save(_profile with { Apps = apps });
            Paint();
        };
        Paint();
        _ = LoadIcon();
        return tile;

        bool Chosen() => _profile.Apps.Contains(key, StringComparer.OrdinalIgnoreCase);

        void Paint()
        {
            bool on = Chosen();
            // The chosen app keeps its own colours; ring and check mark carry the state.
            tile.SetResourceReference(BorderBrushProperty, on ? "ControlTileOn" : "IslandTileEdge");
            tile.BorderThickness = new Thickness(on ? 2 : 1);
            label.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
            label.SetResourceReference(TextBlock.ForegroundProperty, on ? "Text" : "Muted");
            check.Visibility = on ? Visibility.Visible : Visibility.Hidden;
            AutomationProperties.SetName(tile, name);
            AutomationProperties.SetItemStatus(tile, on ? Ui.Text("aktiv") : "");
        }

        async Task LoadIcon()
        {
            if (await _modes.Icon(key) is { } icon) image.Source = icon;
        }
    }

    private void SetPlaylist(string? id, string? name)
    {
        Save(_profile with { SpotifyPlaylist = id, PlaylistName = name, ResumeSpotify = false });
        PaintPlaylist();
    }

    private void PaintPlaylist(string? hint = null)
    {
        bool chosen = _profile.SpotifyPlaylist is not null;
        _playlist.Text = chosen ? _profile.PlaylistName ?? Ui.Text("Spotify-Playlist") : Ui.Text("Keine Playlist");
        _playlist.ToolTip = _playlist.Text;
        _clear.Visibility = chosen ? Visibility.Visible : Visibility.Collapsed;
        if (!chosen) hint ??= "In Spotify bei der Playlist auf ··· › Teilen › Link kopieren, dann hier einfügen.";
        _hint.Text = hint is null ? "" : Ui.Text(hint);
        _hint.Visibility = hint is null ? Visibility.Collapsed : Visibility.Visible;
        LayoutChanged?.Invoke();
    }

    private void PastePlaylist()
    {
        string text;
        try { text = Clipboard.ContainsText() ? Clipboard.GetText() : ""; }
        catch (System.Runtime.InteropServices.COMException) { text = ""; }
        if (text.Length <= 400 && ModeProfile.ParsePlaylist(text) is { } id) SetPlaylist(id, null);
        else PaintPlaylist("In der Zwischenablage liegt kein Link zu einer Spotify-Playlist.");
    }

    private void Switch(Panel parent, string label, bool on, Func<bool, ModeProfile> change)
    {
        var box = new CheckBox { Content = null, IsChecked = on, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, -8, 0) };
        AutomationProperties.SetName(box, Ui.Text(label));
        box.Click += (_, _) => Save(change(box.IsChecked == true));
        parent.Children.Add(Line(label, box, () => { box.IsChecked = box.IsChecked != true; Save(change(box.IsChecked == true)); }));
    }

    private void VolumeRow(Panel parent)
    {
        var value = ModeText.Label(13, muted: true);
        value.Width = 44;
        value.TextAlignment = TextAlignment.Right;
        value.Margin = new Thickness(8, 0, 12, 0);
        var slider = new Slider { Width = 132, Minimum = 0, Maximum = 100, Value = _profile.Volume ?? 40, VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true };
        AutomationProperties.SetName(slider, Ui.Text("Lautstärke"));
        var box = new CheckBox { IsChecked = _profile.Volume is not null, Margin = new Thickness(0, 0, -8, 0) };
        AutomationProperties.SetName(box, Ui.Text("Lautstärke einstellen"));
        var side = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        side.Children.Add(slider);
        side.Children.Add(value);
        side.Children.Add(box);
        parent.Children.Add(Line("Lautstärke einstellen", side, null));
        Paint();
        box.Click += (_, _) => { Save(_profile with { Volume = box.IsChecked == true ? (int)slider.Value : null }); Paint(); };
        slider.ValueChanged += (_, _) => Paint();
        slider.LostMouseCapture += (_, _) => Commit();
        slider.PreviewMouseLeftButtonUp += (_, _) => Commit();
        slider.KeyUp += (_, _) => Commit();

        void Commit() { if (box.IsChecked == true && _profile.Volume != (int)slider.Value) Save(_profile with { Volume = (int)slider.Value }); }
        void Paint()
        {
            value.Text = $"{slider.Value:0} %";
            slider.Visibility = value.Visibility = box.IsChecked == true ? Visibility.Visible : Visibility.Hidden;
        }
    }

    private static Grid Line(string label, FrameworkElement trailing, Action? toggle)
    {
        var text = ModeText.Label(14);
        text.Text = Ui.Text(label);
        var row = IslandParts.Row(null, text, trailing);
        row.Margin = new Thickness(0);
        trailing.VerticalAlignment = VerticalAlignment.Center;
        if (toggle is not null)
        {
            text.Cursor = Cursors.Hand;
            text.MouseLeftButtonUp += (_, _) => toggle();
        }
        return row;
    }
}
