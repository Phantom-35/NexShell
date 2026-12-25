using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using NexShell.Core;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    private readonly OverlayChrome _overviewIslandChrome = new();
    private readonly OverlayChrome _overviewDockChrome = new();
    private Border? _overviewIsland, _overviewDock;
    private TextBlock? _overviewClock, _overviewTheme;
    private DispatcherTimer? _previewClock;
    private bool _clearingSearch;
    private Guid? _runningMode;
    private string? _runningModeName;
    private TextBlock? _overviewMode;
    private Button? _stopModeButton;

    internal Func<string, string?, Task<ImageSource?>>? AppIcon { get; set; }

    private void SettingsAppIconLoaded(object sender, RoutedEventArgs e) => _ = PaintAppIcon((Image)sender);
    private void SettingsAppIconChanged(object sender, DependencyPropertyChangedEventArgs e) => _ = PaintAppIcon((Image)sender);

    private async Task PaintAppIcon(Image image)
    {
        image.Source = null;
        if (image.DataContext is not Pin pin || AppIcon is not { } read) return;
        var executable = _catalog?.FirstOrDefault(candidate => candidate.Key == pin.Path)?.Executable;
        var icon = await read(pin.Path, executable ?? (AppSettings.IsExecutablePath(pin.Path) ? pin.Path : null));
        if (ReferenceEquals(image.DataContext, pin)) image.Source = icon;
    }

    private DockPanel AppRow(string key, string label)
    {
        var row = new DockPanel { MinHeight = 32, Margin = new Thickness(14, 6, 14, 6) };
        var icon = AppPicture(key, label, 22);
        icon.Margin = new Thickness(0, 0, 11, 0);
        row.Children.Add(icon);
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        return row;
    }

    // The neutral glyph shows until Windows delivers the real icon, or when there is none.
    private Grid AppPicture(string key, string label, double size)
    {
        var picture = new Grid { Width = size, Height = size };
        var fallback = InterfaceIcon.Create("IconApp", size * .72);
        var image = new Image { DataContext = new Pin(key, label) };
        image.Loaded += async (_, _) =>
        {
            await PaintAppIcon(image);
            fallback.Visibility = image.Source is null ? Visibility.Visible : Visibility.Hidden;
        };
        picture.Children.Add(fallback);
        picture.Children.Add(image);
        return picture;
    }

    private TextBlock? _overviewStatus, _overviewDisplays;
    private CheckBox? _overviewIslandToggle, _overviewDockToggle;
    private StackPanel? _overviewDockItems;
    private string? _dockPreviewContent;

    private void BuildOverview()
    {
        var root = Host(OverviewHost);
        _dockPreviewContent = null;
        // New borders need a fresh coat, even when the style itself did not change.
        _overviewIslandChrome.Dispose();
        _overviewDockChrome.Dispose();

        // The one thing to look at first: this desktop, with Island and Dock as they are configured now.
        var desktop = new Grid { Height = 268 };
        var stage = new Border { Child = desktop, Margin = new Thickness(0, 0, 0, 20), CornerRadius = new CornerRadius(20) };
        stage.SetResourceReference(Border.BackgroundProperty, "SettingsWallpaper");
        root.Children.Add(stage);
        _overviewStatus = new TextBlock
        {
            Text = Ui.Text("Desktop-Oberflächen ausgeblendet"), FontWeight = FontWeights.SemiBold, Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        desktop.Children.Add(_overviewStatus);

        _overviewClock = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        _overviewClock.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
        var face = new DockPanel { MinWidth = 132 };
        var pulse = InterfaceIcon.Create("IconPulse", 14);
        pulse.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Accent");
        DockPanel.SetDock(pulse, Dock.Right);
        face.Children.Add(pulse);
        face.Children.Add(_overviewClock);
        _overviewDockItems = new StackPanel { Orientation = Orientation.Horizontal };
        _overviewIsland = Preview("Dynamic Island", face, SettingsArea.Island, IslandLook, new Thickness(13, 6, 13, 6));
        _overviewDock = Preview("Smart Dock", _overviewDockItems, SettingsArea.Dock, DockLook, new Thickness(8));

        const double iconInset = 54;
        var surfaces = Card(root, null);
        surfaces.Inset = iconInset;
        _overviewIslandToggle = Surface("Dynamic Island", "IconNotch", "Island anzeigen", () => Reveal(SettingsArea.Island, IslandLook),
            visible => _value with { ShowNotch = visible });
        _overviewDockToggle = Surface("Smart Dock", "IconDock", "Dock anzeigen", () => Reveal(SettingsArea.Dock, DockLook),
            visible => _value with { ShowDock = visible });
        var places = Card(root, null);
        places.Inset = iconInset;
        _overviewDisplays = LinkRow(places, "Bildschirme", () => NavigateTo(SettingsArea.Displays), "IconDisplay");
        _overviewTheme = LinkRow(places, "Erscheinungsbild", () => Reveal(SettingsArea.Design, ThemeLook), "IconAppearance");
        _overviewMode = LinkRow(places, "Arbeitsprofile", () => Reveal(SettingsArea.Activities, ModesProfiles), "IconProfiles");
        LinkRow(places, "Windows-Taskleiste wiederherstellen", OpenTaskbarRecovery, "IconRefresh");
        SetPreviewClock();

        Border Preview(string title, UIElement sample, SettingsArea area, FrameworkElement destination, Thickness padding)
        {
            var capsule = new Border { Child = sample, Padding = padding };
            var preview = new Button { Content = capsule, HorizontalAlignment = HorizontalAlignment.Center };
            preview.SetResourceReference(StyleProperty, "SettingsStageButton");
            AutomationProperties.SetName(preview, title);
            preview.Click += (_, _) => Reveal(area, destination);
            bool island = area == SettingsArea.Island;
            preview.VerticalAlignment = island ? VerticalAlignment.Top : VerticalAlignment.Bottom;
            preview.Margin = island ? new Thickness(8, 7, 8, 0) : new Thickness(8, 0, 8, 9);
            desktop.Children.Add(preview);
            return capsule;
        }

        CheckBox Surface(string title, string glyph, string switchName, Action open, Func<bool, AppSettings> change)
        {
            var row = new DockPanel();
            var toggle = new CheckBox { Padding = new Thickness(0, 6, 14, 6), VerticalAlignment = VerticalAlignment.Center,
                ToolTip = Ui.Text(switchName) };
            AutomationProperties.SetName(toggle, Ui.Text(switchName));
            toggle.Checked += (_, _) => Submit(change(true));
            toggle.Unchecked += (_, _) => Submit(change(false));
            DockPanel.SetDock(toggle, Dock.Right);
            row.Children.Add(toggle);
            LinkRow(row, title, open, glyph);
            surfaces.Children.Add(row);
            return toggle;
        }
    }

    // Launcher, the first pinned apps and the clock: what the real Dock would show, at a glance.
    private void PaintDockPreview(StackPanel items, AppSettings settings, int limit)
    {
        items.Children.Clear();
        items.Children.Add(Tile(InterfaceIcon.Create("IconLauncher", 17)));
        foreach (var key in settings.Pins.Take(limit))
            items.Children.Add(Tile(AppPicture(key, _catalog?.FirstOrDefault(app => app.Key == key)?.Name ?? DockModel.Label(key), 24)));
        items.Children.Add(Tile(InterfaceIcon.Create("IconSettings", 17)));
        if (settings.Customization.Dock.ShowClock)
            items.Children.Add(new TextBlock
            {
                Text = DateTime.Now.ToString("t", CultureInfo.CurrentCulture), FontSize = 13, FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 6, 0)
            });

        static Border Tile(UIElement content)
        {
            var tile = new Border { Child = content, Width = 34, Height = 34, CornerRadius = new CornerRadius(10), Margin = new Thickness(2, 0, 2, 0) };
            tile.SetResourceReference(Border.BackgroundProperty, "ControlTile");
            return tile;
        }
    }

    internal void UpdateActiveProfile(ModeRun? run)
    {
        _runningMode = run?.Profile.Id;
        _runningModeName = run is null ? null : ModeWorkspace.Name(run.Profile);
        if (_stopModeButton is not null) _stopModeButton.IsEnabled = run is not null;
        if (_overviewMode is not null)
            _overviewMode.Text = _runningModeName ?? "";
    }

    private void RefreshOverview(AppSettings settings, Display? island, Display? dock)
    {
        if (_overviewIsland is null || _overviewDock is null) return;
        _overviewStatus!.Visibility = settings.ShowNotch && island is not null || settings.ShowDock && dock is not null
            ? Visibility.Collapsed : Visibility.Visible;
        _overviewIslandToggle!.IsChecked = settings.ShowNotch;
        _overviewDockToggle!.IsChecked = settings.ShowDock;
        _overviewDisplays!.Text = _availableTargets.Length.ToString(CultureInfo.CurrentCulture);
        string content = string.Join('|', settings.Pins.Append(settings.Customization.Dock.ShowClock.ToString()));
        if (_dockPreviewContent != content)
        {
            _dockPreviewContent = content;
            PaintDockPreview(_overviewDockItems!, settings, 6);
            PaintDockPreview(DockSampleItems, settings, 4);
        }
        var dockPreview = (FrameworkElement)_overviewDock.Parent;
        dockPreview.HorizontalAlignment = settings.Customization.Dock.Alignment switch
        {
            OverlayAlignment.Left => HorizontalAlignment.Left,
            OverlayAlignment.Right => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center
        };
        ((UIElement)_overviewIsland.Parent).Visibility = settings.ShowNotch ? Visibility.Visible : Visibility.Hidden;
        dockPreview.Visibility = settings.ShowDock ? Visibility.Visible : Visibility.Hidden;
        _overviewIslandChrome.Apply(_overviewIsland, settings.Customization.Notch.EffectiveSurface, GlassDensity.Compact);
        _overviewDockChrome.Apply(_overviewDock, settings.Customization.Dock.Surface);
        _overviewIsland.LayoutTransform = new ScaleTransform(settings.NotchScale / 110d, settings.NotchScale / 110d);
        _overviewDock.LayoutTransform = new ScaleTransform(settings.DockScale / 110d, settings.DockScale / 110d);
        _overviewTheme!.Text = $"""{(settings.Customization.Notch.BlackMaterial ? "iPhone Black" : Ui.Text("Liquid Glass"))} · {Ui.Text(settings.Theme switch
        {
            AppearanceMode.Dark => "Dunkel", AppearanceMode.Light => "Hell", AppearanceMode.Custom => "Benutzerdefiniert", _ => "Windows übernehmen"
        })}""";
        if (_overviewMode is not null) _overviewMode.Text = _runningModeName ?? "";
    }

    private void SetPreviewClock()
    {
        if (!IsVisible) { _previewClock?.Stop(); return; }
        PaintPreviewClock();
        if (_previewClock is null)
        {
            _previewClock = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(15) };
            _previewClock.Tick += (_, _) => PaintPreviewClock();
        }
        _previewClock.Start();
    }

    private void PaintPreviewClock()
    {
        string time = DateTime.Now.ToString("t", CultureInfo.CurrentCulture);
        IslandPreviewClock.Text = time;
        if (_overviewClock is not null) _overviewClock.Text = time;
    }
}
