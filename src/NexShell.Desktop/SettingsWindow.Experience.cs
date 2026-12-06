using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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

    private FrameworkElement AppRow(string key, string label)
    {
        var row = new DockPanel();
        var icon = new Image { Width = 20, Height = 20, Margin = new Thickness(0, 0, 9, 0), DataContext = new Pin(key, label) };
        icon.Loaded += SettingsAppIconLoaded;
        row.Children.Add(icon);
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        return row;
    }

    private TextBlock? _overviewStatus, _overviewDisplays, _overviewIslandSubtitle, _overviewDockSubtitle;
    private CheckBox? _overviewIslandToggle, _overviewDockToggle;
    private UniformGrid? _quickGrid;
    private static readonly Uri SettingsArtwork = new("pack://application:,,,/NexShell;component/Assets/SettingsTitanium.jpg");

    private void BuildOverview()
    {
        var root = Host(OverviewHost);
        var hero = new Grid { MinHeight = 312, ClipToBounds = true };
        hero.SetResourceReference(Panel.BackgroundProperty, "SettingsPanel");
        var artwork = new ImageBrush(new BitmapImage(SettingsArtwork)) { Stretch = Stretch.UniformToFill };
        artwork.Freeze();
        var atmosphere = new Grid { IsHitTestVisible = false, Background = artwork };
        atmosphere.SetResourceReference(VisibilityProperty, "AtmosphereVisibility");
        atmosphere.SetResourceReference(OpacityProperty, "SettingsArtworkOpacity");
        atmosphere.Children.Add(new Border
        {
            Background = new LinearGradientBrush(Color.FromArgb(245, 8, 13, 25), Color.FromArgb(24, 8, 13, 25), new Point(0, .45), new Point(1, .55))
        });
        hero.Children.Add(atmosphere);

        var body = new Grid { Margin = new Thickness(24, 23, 24, 21) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54, GridUnitType.Star) });
        hero.Children.Add(body);
        var intro = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 17, 0) };
        body.Children.Add(intro);
        var eyebrow = new TextBlock { Text = Ui.Text("Desktop-Vorschau"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 9) };
        eyebrow.SetResourceReference(ForegroundProperty, "SettingsStageSignal");
        intro.Children.Add(eyebrow);
        var headline = new TextBlock
        {
            Text = Ui.Text("Dein Desktop."), FontFamily = new FontFamily("Bahnschrift, Segoe UI"),
            FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, LineStackingStrategy = LineStackingStrategy.BlockLineHeight
        };
        headline.SetResourceReference(FontSizeProperty, "SettingsHeadlineSize");
        headline.SetResourceReference(ForegroundProperty, "SettingsStageText");
        intro.Children.Add(headline);
        var description = new TextBlock
        {
            Text = Ui.Text("Richte Island und Dock ein und weise ihnen einen Bildschirm zu."),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 16), MaxWidth = 272, HorizontalAlignment = HorizontalAlignment.Left
        };
        description.SetResourceReference(ForegroundProperty, "SettingsStageText");
        intro.Children.Add(description);
        var arrangeLabel = new TextBlock { Text = Ui.Text("Bildschirme anordnen"), TextWrapping = TextWrapping.Wrap };
        arrangeLabel.SetResourceReference(ForegroundProperty, "SettingsSignalText");
        var arrange = LinkButton(arrangeLabel.Text, arrangeLabel, () => NavigateTo(SettingsArea.Displays));
        arrange.SetResourceReference(StyleProperty, "SettingsHeroAction");
        arrange.ClearValue(PaddingProperty);
        arrange.HorizontalAlignment = HorizontalAlignment.Left;
        intro.Children.Add(arrange);

        var stage = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 460 };
        Grid.SetColumn(stage, 1);
        body.Children.Add(stage);
        var desktop = new Grid { Height = 178, ClipToBounds = true };
        desktop.SetResourceReference(Panel.BackgroundProperty, "SettingsScreenBrush");
        var screenArtwork = new Border { Background = artwork, IsHitTestVisible = false };
        screenArtwork.SetResourceReference(VisibilityProperty, "AtmosphereVisibility");
        screenArtwork.SetResourceReference(OpacityProperty, "SettingsScreenArtworkOpacity");
        desktop.Children.Add(screenArtwork);
        var screen = new Border { Child = desktop, CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), Padding = new Thickness(4) };
        screen.SetResourceReference(Border.BorderBrushProperty, "SettingsStageSignal");
        screen.SetResourceReference(Border.BackgroundProperty, "SettingsScreenFrame");
        stage.Children.Add(screen);
        _overviewStatus = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        _overviewStatus.SetResourceReference(ForegroundProperty, "SettingsStageText");
        stage.Children.Add(_overviewStatus);

        _overviewClock = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        _overviewClock.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
        var face = new DockPanel { MinWidth = 89 };
        var chevron = InterfaceIcon.Create("IconChevron", 10);
        DockPanel.SetDock(chevron, Dock.Right);
        face.Children.Add(chevron);
        face.Children.Add(_overviewClock);
        var dock = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var glyph in new[] { "IconLauncher", "IconFolder", "IconApp", "IconSettings" })
        {
            var icon = InterfaceIcon.Create(glyph, 16);
            var tile = new Border { Child = icon, Padding = new Thickness(5), Margin = new Thickness(2, 0, 2, 0), CornerRadius = new CornerRadius(4) };
            tile.SetResourceReference(Border.BackgroundProperty, "SettingsSelection");
            dock.Children.Add(tile);
        }
        _overviewIsland = Preview("Dynamic Island", face, SettingsArea.Island, IslandLook);
        _overviewDock = Preview("Smart Dock", dock, SettingsArea.Dock, DockLook);

        var frame = new Border { Child = hero, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 16) };
        frame.SetResourceReference(Border.BorderBrushProperty, "SettingsLine");
        root.Children.Add(frame);
        Heading(root, "Schnellzugriff");
        var quick = new UniformGrid();
        _quickGrid = quick;
        ResizeSettingsRail();
        root.Children.Add(quick);
        _overviewIslandSubtitle = Quick("Dynamic Island", "IconNotch", () => Reveal(SettingsArea.Island, IslandLook), "", "Island anzeigen", true);
        _overviewDockSubtitle = Quick("Smart Dock", "IconDock", () => Reveal(SettingsArea.Dock, DockLook), "", "Dock anzeigen", false);
        _overviewDisplays = Quick("Bildschirme", "IconDisplay", () => NavigateTo(SettingsArea.Displays), "Island und Dock positionieren");
        _overviewTheme = Quick("Erscheinungsbild", "IconAppearance", () => Reveal(SettingsArea.Design, ThemeLook), "");
        _overviewMode = Quick("Arbeitsprofile", "IconProfiles", () => Reveal(SettingsArea.Activities, ModesProfiles), "Gaming und Fokus");
        Quick("Updates", "IconRefresh", OpenUpdates, "Version prüfen");
        var recovery = LinkButton(Ui.Text("Windows-Taskleiste wiederherstellen"), Ui.Text("Windows-Taskleiste wiederherstellen"), OpenTaskbarRecovery);
        recovery.HorizontalAlignment = HorizontalAlignment.Right;
        root.Children.Add(recovery);
        SetPreviewClock();

        Border Preview(string title, UIElement sample, SettingsArea area, FrameworkElement destination)
        {
            var capsule = new Border { Child = sample, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(9, 5, 9, 5) };
            var preview = LinkButton(title, capsule, () => Reveal(area, destination));
            preview.HorizontalAlignment = HorizontalAlignment.Center;
            preview.VerticalAlignment = area == SettingsArea.Island ? VerticalAlignment.Top : VerticalAlignment.Bottom;
            preview.Margin = area == SettingsArea.Island ? new Thickness(0, 9, 0, 0) : new Thickness(0, 0, 0, 8);
            preview.Padding = new Thickness(3);
            desktop.Children.Add(preview);
            return capsule;
        }

        TextBlock Quick(string title, string glyph, Action action, string subtitle, string? switchName = null, bool island = false)
        {
            var row = new DockPanel { LastChildFill = true };
            var icon = InterfaceIcon.Create(glyph, 17);
            icon.SetResourceReference(MarginProperty, "InlineIconGap");
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            labels.Children.Add(new TextBlock { Text = Ui.Text(title), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold });
            var detail = new TextBlock { Text = Ui.Text(subtitle), Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap };
            detail.SetResourceReference(StyleProperty, "SecondaryText");
            labels.Children.Add(detail);
            row.Children.Add(labels);
            var tile = new DockPanel();
            if (switchName is not null)
            {
                var toggle = new CheckBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
                AutomationProperties.SetName(toggle, Ui.Text(switchName));
                ToolTipService.SetToolTip(toggle, Ui.Text(switchName));
                toggle.Checked += Toggle;
                toggle.Unchecked += Toggle;
                DockPanel.SetDock(toggle, Dock.Right);
                tile.Children.Add(toggle);
                if (island) _overviewIslandToggle = toggle;
                else _overviewDockToggle = toggle;

                void Toggle(object sender, RoutedEventArgs e)
                {
                    bool visible = toggle.IsChecked == true;
                    Submit(island ? _value with { ShowNotch = visible } : _value with { ShowDock = visible });
                }
            }

            var button = LinkButton(Ui.Text(title), row, action);
            button.SetResourceReference(StyleProperty, "SettingsTileButton");
            button.ClearValue(PaddingProperty);
            tile.Children.Add(button);
            var frame = new Border { Child = tile, Margin = new Thickness(0, 0, 8, 8), BorderThickness = new Thickness(1) };
            frame.SetResourceReference(Border.BorderBrushProperty, "SettingsLine");
            frame.SetResourceReference(Border.BackgroundProperty, "SettingsPanel");
            quick.Children.Add(frame);
            return detail;
        }
    }

    internal void UpdateActiveProfile(ModeRun? run)
    {
        _runningMode = run?.Profile.Id;
        _runningModeName = run is null ? null : ModeWorkspace.Name(run.Profile);
        if (_stopModeButton is not null) _stopModeButton.IsEnabled = run is not null;
        if (_overviewMode is not null)
            _overviewMode.Text = _runningMode is not null ? _runningModeName : Ui.Text("Gaming und Fokus");
    }

    private void RefreshOverview(AppSettings settings, Display? island, Display? dock)
    {
        if (_overviewIsland is null || _overviewDock is null) return;
        _overviewStatus!.Text = settings.ShowNotch && island is not null || settings.ShowDock && dock is not null
            ? Ui.Text("NexShell aktiv") : Ui.Text("Desktop-Oberflächen ausgeblendet");
        _overviewIslandToggle!.IsChecked = settings.ShowNotch;
        _overviewDockToggle!.IsChecked = settings.ShowDock;
        _overviewDisplays!.Text = Ui.Format("{0} Bildschirm(e)", _availableTargets.Length);
        _overviewIslandSubtitle!.Text = Ui.Text(settings.ShowNotch ? "Sichtbar" : "Ausgeblendet");
        _overviewDockSubtitle!.Text = Ui.Text(settings.ShowDock ? "Sichtbar" : "Ausgeblendet");
        var dockPreview = (FrameworkElement)_overviewDock.Parent;
        dockPreview.HorizontalAlignment = settings.Customization.Dock.Alignment switch
        {
            OverlayAlignment.Left => HorizontalAlignment.Left,
            OverlayAlignment.Right => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center
        };
        _overviewIsland.Visibility = settings.ShowNotch ? Visibility.Visible : Visibility.Hidden;
        _overviewDock.Visibility = settings.ShowDock ? Visibility.Visible : Visibility.Hidden;
        _overviewIslandChrome.Apply(_overviewIsland, settings.Customization.Notch.EffectiveSurface, GlassDensity.Compact);
        _overviewDockChrome.Apply(_overviewDock, settings.Customization.Dock.Surface);
        _overviewIsland.LayoutTransform = new ScaleTransform(settings.NotchScale / 110d, settings.NotchScale / 110d);
        _overviewDock.LayoutTransform = new ScaleTransform(settings.DockScale / 110d, settings.DockScale / 110d);
        _overviewTheme!.Text = $"""{(settings.Customization.Notch.BlackMaterial ? "iPhone Black" : Ui.Text("Liquid Glass"))} · {Ui.Text(settings.Theme switch
        {
            AppearanceMode.Dark => "Dunkel", AppearanceMode.Light => "Hell", AppearanceMode.Custom => "Benutzerdefiniert", _ => "Windows übernehmen"
        })}""";
        if (_overviewMode is not null) _overviewMode.Text = _runningModeName ?? Ui.Text("Gaming und Fokus");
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

    private static void Heading(Panel panel, string title)
    {
        var heading = new TextBlock { Text = Ui.Text(title), Margin = new Thickness(0, 15, 0, 4) };
        heading.SetResourceReference(StyleProperty, "SectionTitle");
        panel.Children.Add(heading);
    }

    private static Button LinkButton(string accessibleName, object content, Action action)
    {
        var button = new Button { Content = content, MinHeight = 38, Padding = new Thickness(5, 6, 5, 6),
            HorizontalContentAlignment = HorizontalAlignment.Stretch };
        button.SetResourceReference(StyleProperty, "TextAction");
        AutomationProperties.SetName(button, accessibleName);
        button.Click += (_, _) => action();
        return button;
    }

}
