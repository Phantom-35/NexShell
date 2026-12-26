using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    private enum SettingsArea { Overview, Island, Dock, Displays, Design, Activities, Modules, Privacy, System }

    private sealed record SubPage(ListBox Navigation, ListBoxItem Item);
    private sealed record SearchTarget(FrameworkElement Element, string Label, string Context);

    private readonly Dictionary<StackPanel, SubPage> _sections = [];
    private readonly Dictionary<FrameworkElement, StackPanel> _pageHeaders = [];
    private FrameworkElement? _locatedSetting;
    private AdornerLayer? _locatedLayer;
    private SettingsLocationAdorner? _locationMarker;

    private FrameworkElement[] SettingsPages() =>
        [OverviewPage, NotchPage, DockPage, DisplayPage, ThemePage, ModesPage, ProductivityPage, PrivacyPage, GeneralPage];

    private void PrepareSettingsPages()
    {
        foreach (var page in SettingsPages().Skip(1).Cast<StackPanel>())
            MoveHeader(page, 1);
        MoveHeader(SearchPage, 1);
        Sections(NotchPage, (IslandLook, "SettingsView"), (IslandBehavior, "SettingsOperation"), (IslandContent, "SettingsMediaNotices"));
        Sections(DockPage, (DockLook, "SettingsView"), (DockApps, "SettingsAppsStart"), (DockBehavior, "SettingsWindowsHover"), (DockWindowButtons, "SettingsWindowButtons"), (DockMenuBar, "SettingsMenuBar"), (DockTaskbar, "SettingsTaskbar"));
        Sections(ThemePage, (ThemeLook, "SettingsColorsPresets"), (ThemeMotion, "SettingsReadingMotion"), (ProfilesPage, "SettingsDesignProfiles"));
        Sections(ModesPage, (ModesProfiles, "SettingsProfileEdit"), (ModesFocus, "WidgetText4"), (ModesGaming, "SettingsGamingPerformance"));
        Sections(ProductivityPage, (ProductivityTools, "Productivity"), (ProductivityWidgets, "SettingsWidgets"), (ProductivityPhone, "SettingsPhoneConnect"));
        Sections(PrivacyPage, (PrivacyDevices, "SettingsDevices"), (PrivacyClipboard, "Clipboard"), (PrivacyStreaming, "Privacy660"));
        Sections(GeneralPage, (GeneralBasics, "General"), (ShortcutPage, "Shortcuts"), (GeneralUpdates, "Beta0"), (GeneralDiagnostics, "SettingsDiagnostics"));
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control && !IsShortcutFieldFocused())
            {
                SettingsSearch.Focus();
                SettingsSearch.SelectAll();
                e.Handled = true;
            }
            else if (e.Key == Key.Escape && SearchPage.IsVisible)
            {
                SettingsSearch.Clear();
                (Navigation.SelectedItem as ListBoxItem)?.Focus();
                e.Handled = true;
            }
            else if (SettingsSearch.IsKeyboardFocused && SearchPage.IsVisible && SearchResults.Children.OfType<Button>().FirstOrDefault() is { } result)
            {
                if (e.Key == Key.Down) e.Handled = result.Focus();
                if (e.Key == Key.Enter)
                {
                    result.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    e.Handled = true;
                }
            }
        };
        SizeChanged += (_, _) => ResizeSettingsRail();
        ResizeSettingsRail();
        IsVisibleChanged += (_, _) => SetPreviewClock();
        Closed += (_, _) =>
        {
            ClearSettingsLocation();
            _previewClock?.Stop();
            _previewClock = null;
        };
    }

    private void MoveHeader(StackPanel page, int count)
    {
        var header = new StackPanel();
        _pageHeaders.Add(page, header);
        for (int i = 0; i < count; i++)
        {
            var item = page.Children[0];
            page.Children.RemoveAt(0);
            header.Children.Add(item);
        }
    }

    private void ShowSettingsHeader(FrameworkElement? page)
    {
        var header = page is null ? null : _pageHeaders.GetValueOrDefault(page);
        SettingsPageHeader.Content = header;
        SettingsPageHeader.Visibility = header is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private bool IsShortcutFieldFocused() => ShortcutPage.IsVisible && ShortcutPage.IsKeyboardFocusWithin &&
        Keyboard.FocusedElement is TextBox { IsReadOnly: true };

    private void ResizeSettingsRail()
    {
        bool narrow = (ActualWidth > 0 ? ActualWidth : Width) < 910;
        NavigationRail.Width = new GridLength(narrow ? 64 : 232);
        Resources["SettingsNavText"] = narrow ? Visibility.Collapsed : Visibility.Visible;
        // The icon rail has no room for a field, so the search moves above the page.
        var home = narrow ? ContentSearch : SidebarSearch;
        if (ReferenceEquals(home.Child, SearchField)) return;
        SidebarSearch.Child = ContentSearch.Child = null;
        home.Child = SearchField;
        ContentSearch.Visibility = narrow ? Visibility.Visible : Visibility.Collapsed;
        SidebarSearch.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Sections(StackPanel page, params (StackPanel Panel, string Key)[] tabs)
    {
        var navigation = new ListBox();
        navigation.SetResourceReference(StyleProperty, "SettingsTabs");
        navigation.SetResourceReference(AutomationProperties.NameProperty, "Ui.SettingsPages");
        navigation.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "SettingsSubTab");
        _pageHeaders[page].Children.Add(navigation);

        foreach (var (panel, key) in tabs)
        {
            var item = new ListBoxItem();
            item.SetResourceReference(ContentControl.ContentProperty, "Ui." + key);
            _sections.Add(panel, new(navigation, item));
            navigation.Items.Add(item);
        }

        int shown = 0;
        navigation.SelectionChanged += (_, e) =>
        {
            if (!ReferenceEquals(e.Source, navigation)) return;
            int direction = navigation.SelectedIndex - shown;
            shown = navigation.SelectedIndex;
            foreach (var (panel, _) in tabs)
                panel.Visibility = _sections[panel].Item.IsSelected ? Visibility.Visible : Visibility.Collapsed;
            if (!page.IsVisible) return;
            PageScroll.ScrollToTop();
            Slide(direction, vertical: false);
        };
        navigation.SelectedIndex = 0;
    }

    private void HeaderUpdates_Click(object sender, RoutedEventArgs e) => OpenUpdates();

    internal void ShowUpdates() => OpenUpdates();
    private void OpenUpdates() => Reveal(SettingsArea.System, _checkForUpdates ?? (FrameworkElement)GeneralUpdates);

    private void NavigateTo(SettingsArea area)
    {
        ClearSettingsLocation();
        _clearingSearch = true;
        SettingsSearch.Clear();
        _clearingSearch = false;
        SearchPage.Visibility = Visibility.Collapsed;
        Navigation.SelectedIndex = (int)area;
        SettingsPages()[(int)area].Visibility = Visibility.Visible;
        ShowSettingsHeader(SettingsPages()[(int)area]);
        PageScroll.ScrollToTop();
    }

    private void Reveal(SettingsArea area, FrameworkElement element)
    {
        NavigateTo(area);
        for (DependencyObject? node = element; node is not null; node = LogicalTreeHelper.GetParent(node))
        {
            if (node is Expander expander) expander.IsExpanded = true;
            if (node is StackPanel panel && _sections.TryGetValue(panel, out var section))
                section.Navigation.SelectedItem = section.Item;
        }
        _locatedSetting = element;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (!ReferenceEquals(_locatedSetting, element) || !element.IsVisible) return;
            element.BringIntoView();
            PageScroll.UpdateLayout();
            var y = element.TranslatePoint(new Point(0, 0), PageScroll).Y;
            PageScroll.ScrollToVerticalOffset(PageScroll.VerticalOffset + y - PageScroll.ViewportHeight * .24);
            if (FocusCue.Current.Keyboard && element.Focusable && element.IsEnabled) element.Focus();
            if (element is Control && AdornerLayer.GetAdornerLayer(element) is { } layer)
            {
                _locatedLayer = layer;
                _locationMarker = new SettingsLocationAdorner(element) { IsHitTestVisible = false };
                layer.Add(_locationMarker);
            }
        });
    }

    private void ClearSettingsLocation()
    {
        if (_locationMarker is not null) _locatedLayer?.Remove(_locationMarker);
        _locationMarker = null;
        _locatedLayer = null;
        _locatedSetting = null;
    }

    private sealed class SettingsLocationAdorner(FrameworkElement element) : Adorner(element)
    {
        protected override void OnRender(DrawingContext drawing)
        {
            if (element.TryFindResource("SettingsSignal") is not Brush brush) return;
            var bounds = new Rect(element.RenderSize);
            double radius = Math.Min(element is ButtonBase and not CheckBox ? 16 : 12, bounds.Height / 2);
            drawing.DrawRoundedRectangle(null, new Pen(brush, 2), bounds, radius, radius);
        }
    }

    private IEnumerable<SearchTarget> SearchTargets(DependencyObject node, string context = "")
    {
        if (node is StackPanel panel && _sections.TryGetValue(panel, out var tab) && tab.Item.Content is string title)
            context = title;
        if (node is SettingsSection { Header: string heading } group)
        {
            yield return new(group, heading, context);
            context = PathLabel(context, heading);
        }
        if (node is Expander { Header: string section } disclosure)
        {
            yield return new(disclosure, section, context);
            context = PathLabel(context, section);
        }
        if (node is FrameworkElement element && element is not (Expander or ListBoxItem))
        {
            string label = AutomationProperties.GetName(element);
            if (label.Length == 0 && element is ButtonBase { Content: string action }) label = action;
            if (label.Length > 0 && (element.Visibility != Visibility.Collapsed || element is ListBox))
                yield return new(element, label, context);
        }
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<FrameworkElement>())
            foreach (var entry in SearchTargets(child, context)) yield return entry;
    }

    // The chosen page is chosen already, so a click on it only ends the search.
    private void Navigation_Clicked(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (SearchPage.IsVisible && e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(Navigation, source) is ListBoxItem { IsSelected: true }) SettingsSearch.Clear();
    }

    private void FindSettings()
    {
        if (_clearingSearch || SearchResults is null) return;
        ClearSettingsLocation();
        var query = SettingsSearch.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var pages = SettingsPages();
        SearchResults.Children.Clear();
        if (query.Length == 0)
        {
            SearchPage.Visibility = Visibility.Collapsed;
            for (int i = 0; i < pages.Length; i++)
                pages[i].Visibility = i == Navigation.SelectedIndex ? Visibility.Visible : Visibility.Collapsed;
            ShowSettingsHeader(pages.ElementAtOrDefault(Navigation.SelectedIndex));
            return;
        }
        foreach (var page in pages) page.Visibility = Visibility.Collapsed;
        SearchPage.Visibility = Visibility.Visible;
        ShowSettingsHeader(SearchPage);
        var matches = pages.Skip(1).SelectMany((page, index) => SearchTargets(page)
            .Select(target => (Area: (SettingsArea)(index + 1), Target: target)))
            .Select(entry =>
            {
                string area = AreaName(entry.Area);
                string label = Ui.SearchForms(entry.Target.Label);
                string path = string.Join(' ', entry.Target.Context.Split(" › ").Prepend(area).Select(Ui.SearchForms));
                string aliases = SearchAliases(entry.Target.Label);
                int rank = query.All(term => Contains(label, term)) ? 0
                    : query.All(term => Contains(label + " " + aliases, term)) ? 1
                    : query.All(term => Contains(label + " " + aliases + " " + path, term)) &&
                        query.Any(term => Contains(label + " " + aliases, term)) ? 2 : 3;
                return (entry.Area, entry.Target, Rank: rank);
            }).Where(entry => entry.Rank < 3).OrderBy(entry => entry.Rank)
            .DistinctBy(entry => (entry.Area, entry.Target.Label, entry.Target.Context)).ToArray();
        if (matches.Length == 0)
            Note(SearchResults, "Keine passenden Einstellungen");
        foreach (var match in matches)
        {
            var label = new StackPanel();
            label.Children.Add(new SoftText { Text = match.Target.Label, TextWrapping = TextWrapping.Wrap });
            var category = new SettingsNote { Text = PathLabel(AreaName(match.Area), match.Target.Context), Margin = new Thickness(0, 1, 0, 0) };
            label.Children.Add(category);
            var button = RowButton(match.Target.Label, label, () => Reveal(match.Area, match.Target.Element));
            AutomationProperties.SetHelpText(button, category.Text);
            SearchResults.Children.Add(button);
        }
        PageScroll.ScrollToTop();

        static bool Contains(string value, string term) => CultureInfo.CurrentCulture.CompareInfo.IndexOf(value, term,
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
    }

    private string AreaName(SettingsArea area) => AutomationProperties.GetName((ListBoxItem)Navigation.Items[(int)area]);
    private static string PathLabel(string parent, string child) => parent.Length == 0 ? child
        : child.Length == 0 || parent == child || parent.EndsWith(" › " + child, StringComparison.Ordinal) ? parent : parent + " › " + child;

    private static string SearchAliases(string label)
    {
        string forms = Ui.SearchForms(label).ToLowerInvariant();
        if (forms.Contains("taskbar") && forms.Contains("restore")) return "recovery notfall rettung rückbau";
        if (forms.Contains("autostart") || forms.Contains("windows start")) return "startup login anmeldung boot";
        if (forms.Contains("fps")) return "frametime framerate presentmon rtss bildrate";
        if (forms.Contains("update")) return "upgrade aktualisierung beta vorabversion";
        if (forms.Contains("clipboard")) return "kopieren copy paste einfügen";
        if (forms.Contains("island")) return "notch";
        return "";
    }
}
