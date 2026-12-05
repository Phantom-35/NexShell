using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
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

    private FrameworkElement[] SettingsPages() =>
        [OverviewPage, NotchPage, DockPage, ThemePage, ModesPage, ProductivityPage, GeneralPage];

    private void PrepareSettingsPages()
    {
        MoveDetails(DisplayPage, GeneralPage, "Ui.Displays");
        MoveDetails(ShortcutPage, GeneralPage, "Ui.Shortcuts");
        MoveDetails(ProfilesPage, ThemePage, "Ui.Profiles");
        AddDisplayLink(NotchPage);
        AddDisplayLink(DockPage);
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
            {
                SettingsSearch.Focus();
                SettingsSearch.SelectAll();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape && SearchPage.IsVisible)
            {
                SettingsSearch.Clear();
                e.Handled = true;
            }
        };
        IsVisibleChanged += (_, _) => SetPreviewClock();
        Closed += (_, _) =>
        {
            _previewClock?.Stop();
            _previewClock = null;
        };

        void AddDisplayLink(Panel page) =>
            page.Children.Insert(3, LinkButton(Ui.Text("Bildschirm auswählen"), Ui.Text("Bildschirm auswählen"), () => Reveal(6, DisplayPage)));
    }

    private static void MoveDetails(Panel contents, Panel page, string resource)
    {
        ((Panel)contents.Parent).Children.Remove(contents);
        contents.Children.RemoveAt(0);
        var disclosure = new Expander { Content = contents };
        disclosure.SetResourceReference(HeaderedContentControl.HeaderProperty, resource);
        disclosure.SetResourceReference(StyleProperty, "SettingsDisclosure");
        page.Children.Add(disclosure);
    }

    private void BuildOverview()
    {
        var root = Host(OverviewHost);
        var desktop = new Grid { Height = 228, ClipToBounds = true };
        var artwork = new LinearGradientBrush(Color.FromRgb(25, 34, 52), Color.FromRgb(59, 83, 106), new Point(0, 1), new Point(1, 0));
        artwork.GradientStops.Add(new GradientStop(Color.FromRgb(39, 59, 85), .54));
        desktop.Background = artwork;
        var horizon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M0,177 C200,189 320,34 620,22 L760,49 C462,43 387,230 0,210 Z M60,228 C334,242 452,116 760,91 L760,103 C476,147 381,271 60,237 Z"),
            Fill = new SolidColorBrush(Color.FromArgb(65, 159, 200, 222)), Stretch = Stretch.Fill,
            VerticalAlignment = VerticalAlignment.Stretch, IsHitTestVisible = false
        };
        desktop.Children.Add(horizon);
        root.Children.Add(new Border { CornerRadius = new CornerRadius(14), ClipToBounds = true,
            Child = desktop, Margin = new Thickness(0, 3, 0, 16) });
        var previewLinks = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 15) };
        root.Children.Add(previewLinks);

        _overviewClock = new TextBlock { FontSize = 21, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        _overviewClock.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
        var face = new DockPanel { MinWidth = 115 };
        var chevron = InterfaceIcon.Create("IconChevron", 10);
        DockPanel.SetDock(chevron, Dock.Right);
        face.Children.Add(chevron);
        face.Children.Add(_overviewClock);
        var dock = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var glyph in new[] { "IconLauncher", "IconFolder", "IconApp", "IconSettings" })
        {
            var icon = InterfaceIcon.Create(glyph, 15);
            icon.Margin = new Thickness(4, 0, 4, 0);
            dock.Children.Add(icon);
        }
        _overviewIsland = Preview("Dynamic Island", "Darstellung und Bedienung", face, 1);
        _overviewDock = Preview("Smart Dock", "Apps und Taskleiste", dock, 2);

        Heading(root, "Schnelleinstellungen");
        _overviewMode = Row("Arbeitsprofile", "Gaming, Fokus und eigene Modi", "IconProfiles", () => NavigateTo(4));
        _overviewTheme = Row("Erscheinungsbild", "", "IconAppearance", () => NavigateTo(3));
        Row("Bildschirme", "Island und Dock positionieren", "IconDisplay", () => Reveal(6, DisplayPage));
        Row("Updates", "Version prüfen und installieren", "IconRefresh", () =>
        {
            var target = SearchTargets(GeneralHost).FirstOrDefault(entry => entry.Label == Ui.Text("Nach Updates suchen"));
            if (target is not null) Reveal(6, target.Element);
            else NavigateTo(6);
        });
        SetPreviewClock();

        Border Preview(string title, string description, UIElement sample, int page)
        {
            var capsule = new Border { Child = sample, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(10, 6, 10, 6) };
            var preview = LinkButton(title, capsule, () => NavigateTo(page));
            preview.HorizontalAlignment = HorizontalAlignment.Center;
            preview.VerticalAlignment = page == 1 ? VerticalAlignment.Top : VerticalAlignment.Bottom;
            preview.Margin = page == 1 ? new Thickness(0, 12, 0, 0) : new Thickness(0, 0, 0, 12);
            preview.Padding = new Thickness(3);
            desktop.Children.Add(preview);
            var contents = new StackPanel();
            contents.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold });
            var caption = new TextBlock { Text = Ui.Text(description), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) };
            caption.SetResourceReference(StyleProperty, "SecondaryText");
            contents.Children.Add(caption);
            var button = LinkButton(title, contents, () => NavigateTo(page));
            button.Margin = new Thickness(page == 2 ? 6 : 0, 0, page == 1 ? 6 : 0, 0);
            previewLinks.Children.Add(button);
            return capsule;
        }

        TextBlock Row(string title, string subtitle, string glyph, Action action)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            var arrow = InterfaceIcon.Create("IconRight", 10);
            DockPanel.SetDock(arrow, Dock.Right);
            row.Children.Add(arrow);
            var icon = InterfaceIcon.Create(glyph, 17);
            icon.SetResourceReference(MarginProperty, "InlineIconGap");
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            var labels = new StackPanel();
            labels.Children.Add(new TextBlock { Text = Ui.Text(title), FontWeight = FontWeights.SemiBold });
            var detail = new TextBlock { Text = Ui.Text(subtitle), Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap };
            detail.SetResourceReference(StyleProperty, "SecondaryText");
            labels.Children.Add(detail);
            row.Children.Add(labels);
            root.Children.Add(LinkButton(Ui.Text(title), row, action));
            return detail;
        }
    }

    internal void UpdateActiveProfile(ModeRun? run)
    {
        _runningMode = run?.Profile.Id;
        _runningModeName = run is null ? null : ModeWorkspace.Name(run.Profile);
        if (_overviewMode is not null)
            _overviewMode.Text = _runningMode is not null ? _runningModeName : Ui.Text("Gaming, Fokus und eigene Modi");
    }

    private void RefreshOverview(AppSettings settings, Display? island, Display? dock)
    {
        if (_overviewIsland is null || _overviewDock is null) return;
        OverviewStatus.Text = settings.ShowNotch && island is not null || settings.ShowDock && dock is not null
            ? Ui.Text("NexShell aktiv") : Ui.Text("Desktop-Oberflächen ausgeblendet");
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
        if (_overviewMode is not null && _runningModeName is not null) _overviewMode.Text = _runningModeName;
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

    private static void DetailCards(Panel root, bool leaveFirst)
    {
        var cards = root.Children.OfType<Border>().Skip(leaveFirst ? 1 : 0).ToArray();
        foreach (var card in cards)
        {
            if (card.Child is not StackPanel panel || panel.Children[0] is not TextBlock heading) continue;
            int position = root.Children.IndexOf(card);
            root.Children.Remove(card);
            card.Child = null;
            panel.Children.RemoveAt(0);
            var disclosure = new Expander { Header = heading.Text, Content = panel };
            disclosure.SetResourceReference(StyleProperty, "SettingsDisclosure");
            root.Children.Insert(position, disclosure);
        }
    }

    private void NavigateTo(int page)
    {
        _clearingSearch = true;
        SettingsSearch.Clear();
        _clearingSearch = false;
        SearchPage.Visibility = Visibility.Collapsed;
        Navigation.SelectedIndex = page;
        SettingsPages()[page].Visibility = Visibility.Visible;
        PageScroll.ScrollToTop();
    }

    private void Reveal(int page, FrameworkElement element)
    {
        NavigateTo(page);
        for (DependencyObject? node = element; node is not null; node = LogicalTreeHelper.GetParent(node))
            if (node is Expander section) section.IsExpanded = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            element.BringIntoView();
            if (FocusCue.Current.Keyboard && element.Focusable) element.Focus();
            if (Theme.Animate(_value)) element.BeginAnimation(OpacityProperty, Motion.Curve(.66, 1, Theme.Motion(_value, 190)));
        });
    }

    private sealed record SearchTarget(FrameworkElement Element, string Label, string Context);

    private static IEnumerable<SearchTarget> SearchTargets(DependencyObject node, string context = "")
    {
        if (node is Expander { Header: string section } disclosure)
        {
            yield return new(disclosure, section, context);
            context = section;
        }
        if (node is FrameworkElement element)
        {
            string label = element is Expander ? "" : AutomationProperties.GetName(element);
            if (label.Length == 0 && element is ButtonBase { Content: string action }) label = action;
            if (label.Length == 0 && element is TextBlock { Style: { } style } text &&
                ReferenceEquals(style, text.TryFindResource("SectionTitle"))) label = text.Text;
            if (label.Length > 0) yield return new(element, label, context);
        }
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<FrameworkElement>())
            foreach (var entry in SearchTargets(child, context)) yield return entry;
    }

    private void FindSettings()
    {
        if (_clearingSearch || SearchResults is null) return;
        var query = SettingsSearch.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var pages = SettingsPages();
        SearchResults.Children.Clear();
        if (query.Length == 0)
        {
            SearchPage.Visibility = Visibility.Collapsed;
            for (int i = 0; i < pages.Length; i++)
                pages[i].Visibility = i == Navigation.SelectedIndex ? Visibility.Visible : Visibility.Collapsed;
            return;
        }
        foreach (var page in pages) page.Visibility = Visibility.Collapsed;
        SearchPage.Visibility = Visibility.Visible;
        string[] synonyms = ["", "notch tray battery akku", "taskbar replacement taskleiste app pins", "theme farbe motion kontrast",
            "focus arbeitsprofil automation spotify app gaming fps", "clipboard shelf notes privacy webcam obs", "update upgrade version hotkey shortcut monitor recovery"];
        var matches = pages.Skip(1).SelectMany((page, index) => SearchTargets(page)
            .Select(target => (Page: index + 1, Target: target)))
            .Select(entry =>
            {
                string label = Ui.SearchForms(entry.Target.Label);
                string context = Ui.SearchForms(entry.Target.Context);
                string aliases = SearchAliases(entry.Target.Label);
                int rank = query.All(term => Contains(label, term)) ? 0
                    : query.All(term => Contains(label + " " + context + " " + aliases, term)) ? 1
                    : query.All(term => Contains(label + " " + context + " " + aliases + " " + synonyms[entry.Page], term)) &&
                        query.Any(term => Contains(label + " " + aliases, term)) ? 2 : 3;
                return (entry.Page, entry.Target, Rank: rank);
            }).Where(entry => entry.Rank < 3).OrderBy(entry => entry.Rank)
            .DistinctBy(entry => (entry.Page, entry.Target.Label)).Take(22).ToArray();
        if (matches.Length == 0)
            SearchResults.Children.Add(new TextBlock { Text = Ui.Text("Keine passenden Einstellungen"), TextWrapping = TextWrapping.Wrap });
        foreach (var match in matches)
        {
            var page = (ListBoxItem)Navigation.Items[match.Page];
            string section = AutomationProperties.GetName(page);
            var label = new StackPanel();
            label.Children.Add(new TextBlock { Text = match.Target.Label, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold });
            var category = new TextBlock { Text = section, FontSize = 11 };
            category.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            label.Children.Add(category);
            SearchResults.Children.Add(LinkButton(match.Target.Label, label, () => Reveal(match.Page, match.Target.Element)));
        }
        PageScroll.ScrollToTop();

        static bool Contains(string value, string term) => CultureInfo.CurrentCulture.CompareInfo.IndexOf(value, term,
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
    }

    private static string SearchAliases(string label)
    {
        string forms = Ui.SearchForms(label).ToLowerInvariant();
        if (forms.Contains("taskbar") && forms.Contains("restore")) return "recovery notfall rettung rückbau";
        if (forms.Contains("autostart") || forms.Contains("windows start")) return "startup login anmeldung boot";
        if (forms.Contains("fps")) return "frametime framerate presentmon rtss bildrate";
        if (forms.Contains("update")) return "upgrade aktualisierung beta vorabversion";
        if (forms.Contains("clipboard")) return "kopieren copy paste einfügen";
        return "";
    }
}
