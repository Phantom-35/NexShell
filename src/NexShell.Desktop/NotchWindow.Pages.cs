using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal enum IslandTab { Today, Music, Plan, Notes, Files, Clock, Phone, System }

/// <summary>
/// The open Island as a small set of places. Tabs stay in the top row, the title below names the page, related pages
/// stand beside each other as titles. Every page has the same width.
/// </summary>
public partial class NotchWindow
{
    private sealed record Section(string Name, Func<bool> Shown, Func<bool> Open, Action Enter);
    private sealed record Place(IslandTab Tab, string Name, string Icon, Section[] Sections);

    private Place[] _places = [];
    private readonly Dictionary<IslandTab, int> _last = [];
    private bool? _music;
    private bool _gamingEnabled, _privacyEnabled;
    private string _titles = "";
    private IslandTab _tab;

    private IIslandPage? Page => (IIslandPage?)_panel ?? (IIslandPage?)_widgetPanel ?? (IIslandPage?)_phonePanel ??
        (IIslandPage?)_gamingPanel ?? (IIslandPage?)_privacyPanel ?? _modePanel;
    private int PageWidth => IslandLayout.Width(_settings.Customization.Notch.ExpandedWidth);
    private bool RailShown => _view.Expanded && !_view.FileDrag && _view.Notice is null;
    private double BarHeight => PageBar.Visibility == Visibility.Visible ? PageBar.Height + PageBar.Margin.Top : 0;
    /// <summary>In the menu bar the resting Island is flat. Its open tabs get the height they have elsewhere.</summary>
    private double RailRoom => RailShown ? Math.Max(0, 48 - _settings.Customization.Notch.CompactHeight) : 0;
    /// <summary>What is on screen inside the open Island. A change of it lets the new content arrive.</summary>
    private string PageKey => _showSources ? "sources" : !HasModule ? _activity.ToString()
        : $"{ModuleHost.Content?.GetType().Name}|{Module}|{Widget}|{_privacyPanel?.PageOpen}|{Page?.Detail is not null}";

    private void BuildPlaces()
    {
        var productivity = () => _settings.Productivity;
        var widgets = () => _settings.Widgets;
        Section Entry(ProductivityModule module) => new(ProductivityPanel.NameOf(module), () => productivity().Enabled(module), () => Module == module, () => ProductivityRequested?.Invoke(module));
        Section Look(WidgetView view) => new(WidgetPanel.Title(view), () => widgets().Shows(view), () => Widget == view, () => WidgetRequested?.Invoke(view));
        Section Guard(int page) => new(PrivacyPanel.PageNames[page], () => _privacyEnabled && PrivacyPanel.Offers(_settings.Privacy, page),
            () => _privacyPanel?.PageOpen == page, () => { PrivacyRequested?.Invoke(); _privacyPanel?.Open(page); });
        _places =
        [
            new(IslandTab.Today, "Heute", "IconOverview", []),
            new(IslandTab.Music, "Musik", "IconMusic", []),
            new(IslandTab.Plan, "Planen", "IconTasks", [Entry(ProductivityModule.Tasks), Look(WidgetView.Calendar)]),
            new(IslandTab.Notes, "Notizen", "IconNote", [Entry(ProductivityModule.Notes)]),
            new(IslandTab.Files, "Ablage", "IconClipboard", [Entry(ProductivityModule.Clipboard), Entry(ProductivityModule.Shelf)]),
            new(IslandTab.Clock, "Uhr", "IconClock", [Look(WidgetView.Focus), Look(WidgetView.WorldClock)]),
            new(IslandTab.Phone, "Handy", "IconPhone", [new("Handy", () => _settings.Phone.Enabled, () => PhoneOpen, () => PhoneRequested?.Invoke())]),
            new(IslandTab.System, "System", "IconPulse", [new("Leistung", () => _gamingEnabled, () => GamingOpen, () => GamingRequested?.Invoke()),
                Guard(0), Guard(1), Guard(2), Guard(3)])
        ];
        foreach (var place in _places)
        {
            var button = new Button { Width = 44, Height = 36, Padding = new Thickness(0), Content = InterfaceIcon.Create(place.Icon, 18), Tag = place };
            button.SetResourceReference(StyleProperty, "IslandQuickAction");
            ToolTipService.SetInitialShowDelay(button, 250);
            button.Click += (_, _) => Go(place);
            Tabs.Children.Add(button);
        }
        CloseIsland.ToolTip = null;
    }

    private void Go(Place place)
    {
        if (_phonePanel?.Pairing == true && place.Tab != IslandTab.Phone) return;
        KeepAfterNavigation();
        _showSources = false;
        if (place.Tab is IslandTab.Today or IslandTab.Music)
        {
            _music = place.Tab == IslandTab.Music;
            if (HasModule) RequestModuleClose(); else ModuleLayoutChanged?.Invoke();
            return;
        }
        // The same tab again leaves what is open inside the page.
        if (_tab == place.Tab && HasModule) { if (Page?.Detail is not null) Page.Up(); return; }
        var shown = place.Sections.Where(section => section.Shown()).ToArray();
        if (shown.Length == 0) return;
        int last = _last.GetValueOrDefault(place.Tab);
        (last < place.Sections.Length && place.Sections[last].Shown() ? place.Sections[last] : shown[0]).Enter();
    }

    private void PaintPages(GamingWorkspace gaming, PrivacyWorkspace privacy)
    {
        (_gamingEnabled, _privacyEnabled) = (gaming.Enabled, privacy.Enabled);
        Rail.Visibility = LinkVisibility(RailShown);
        // The resting header keeps its place, but nothing of it may shine through or take a click.
        Toggle.Visibility = RailShown ? Visibility.Hidden : Visibility.Visible;
        _tab = HasModule ? _places.FirstOrDefault(place => place.Sections.Any(section => section.Open()))?.Tab ?? IslandTab.Today
            : _activity == IslandActivity.Media ? IslandTab.Music : IslandTab.Today;
        if (_places.First(place => place.Tab == _tab) is { Sections.Length: > 0 } now)
            _last[_tab] = Array.FindIndex(now.Sections, section => section.Open());
        PaintBar();
        if (!_view.Expanded) return;

        bool pairing = _phonePanel?.Pairing == true;
        int index = 0, selected = 0;
        foreach (Button button in Tabs.Children)
        {
            var place = (Place)button.Tag;
            bool shown = place.Tab == IslandTab.Today || (place.Tab == IslandTab.Music ? _view.Media is not null : place.Sections.Any(section => section.Shown()));
            button.Visibility = LinkVisibility(shown);
            button.IsEnabled = !pairing || place.Tab == IslandTab.Phone;
            bool active = place.Tab == _tab;
            if (active) { selected = index; button.SetResourceReference(Control.ForegroundProperty, "Text"); }
            else button.ClearValue(Control.ForegroundProperty);
            string name = Ui.Text(place.Name);
            button.ToolTip = name;
            AutomationProperties.SetName(button, name);
            AutomationProperties.SetItemStatus(button, active ? Ui.Text("aktiv") : "");
            if (shown) index++;
        }
        MoveMark(selected * 44, _animate && Rail.IsVisible);
        AutomationProperties.SetName(CloseIsland, Ui.Text("Notch einklappen"));

        QuickMic.Visibility = LinkVisibility(_settings.IslandQuickMic && _settings.Privacy.Microphone && privacy.Mic is MicrophoneState.Muted or MicrophoneState.Unmuted);
        bool muted = privacy.Mic == MicrophoneState.Muted;
        InterfaceIcon.Set(QuickMic, muted ? "IconMicOff" : "IconMic", 16);
        if (muted) QuickMic.SetResourceReference(Control.ForegroundProperty, "Accent"); else QuickMic.ClearValue(Control.ForegroundProperty);
        QuickMic.ToolTip = Ui.Text(PrivacyPanel.MicLabel(privacy.Mic));
        AutomationProperties.SetName(QuickMic, Ui.Text("Mikrofon"));
        AutomationProperties.SetHelpText(QuickMic, (string)QuickMic.ToolTip);
        AutomationProperties.SetItemStatus(QuickMic, muted ? Ui.Text("aktiv") : "");
    }

    private void MoveMark(double x, bool animate)
    {
        if (TabMark.RenderTransform.IsFrozen) TabMark.RenderTransform = new TranslateTransform();
        var move = (TranslateTransform)TabMark.RenderTransform;
        if (Equals(TabMark.Tag, x)) return;
        double from = move.X;
        TabMark.Tag = x;
        move.BeginAnimation(TranslateTransform.XProperty, null);
        move.X = x;
        double time = animate ? Theme.Motion(_settings, 340) : 0;
        if (time <= 0) return;
        var slide = Transition(from, x, time);
        slide.EasingFunction = IslandSpring.Open;
        slide.FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop;
        move.BeginAnimation(TranslateTransform.XProperty, slide);
    }

    /// <summary>The title row: the way back with the name of what is open, or the related pages beside each other.</summary>
    private void PaintBar()
    {
        bool shown = RailShown && (HasModule || _showSources);
        PageBar.Visibility = LinkVisibility(shown);
        if (!shown) { PageActions.Content = null; return; }
        string? detail = _showSources ? Ui.Text("Quellen") : Page?.Detail;
        BackLink.Visibility = LinkVisibility(detail is not null);
        BackLink.ToolTip = Ui.Text("Zurück");
        AutomationProperties.SetName(BackLink, Ui.Text("Zurück"));
        var actions = _showSources ? null : Page?.Actions;
        if (!ReferenceEquals(PageActions.Content, actions)) PageActions.Content = actions;

        var sections = detail is not null ? [] : _places.First(place => place.Tab == _tab).Sections.Where(section => section.Shown()).ToArray();
        string state = $"{Ui.Revision}|{detail}|" + string.Join('|', sections.Select(section => section.Name + section.Open()));
        if (_titles == state) return;
        _titles = state;
        PageTitles.Children.Clear();
        double size = sections.Length > 3 ? 15 : 20;
        if (detail is not null) { PageTitles.Children.Add(Heading(detail, 18)); return; }
        foreach (var section in sections)
        {
            bool open = section.Open();
            var title = Heading(Ui.Text(section.Name), size);
            if (sections.Length == 1) { PageTitles.Children.Add(title); continue; }
            if (!open) title.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            var button = new Button { Content = title, Padding = new Thickness(0), Margin = new Thickness(0, 0, sections.Length > 3 ? 14 : 18, 0), MinHeight = 36 };
            button.SetResourceReference(StyleProperty, "DockIconButton");
            AutomationProperties.SetName(button, title.Text);
            AutomationProperties.SetItemStatus(button, open ? Ui.Text("aktiv") : "");
            if (!open)
            {
                button.MouseEnter += (_, _) => title.SetResourceReference(TextBlock.ForegroundProperty, "Text");
                button.MouseLeave += (_, _) => title.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                button.Click += (_, _) => { KeepAfterNavigation(); section.Enter(); };
            }
            PageTitles.Children.Add(button);
        }

        static TextBlock Heading(string text, double size)
        {
            var title = IslandParts.Title(text);
            title.FontSize = size;
            title.MaxWidth = 340;
            title.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
            return title;
        }
    }

    private void QuickMicClicked(object sender, RoutedEventArgs e) => QuickMicrophone?.Invoke();
    private void WeatherClicked(object sender, RoutedEventArgs e) => WidgetRequested?.Invoke(WidgetView.Weather);
    private void FocusMomentClicked(object sender, RoutedEventArgs e) => WidgetRequested?.Invoke(WidgetView.Focus);

    private void BackClicked(object sender, RoutedEventArgs e)
    {
        KeepAfterNavigation();
        if (_showSources) { _showSources = false; ModuleLayoutChanged?.Invoke(); }
        else if (Page?.Detail is not null) Page.Up();
        else RequestModuleClose();
    }

    private void KeepAfterNavigation()
    {
        _return.Begin(NativeWindows.PointerPosition, Environment.TickCount64, (int)Theme.Motion(_settings, IslandMotion.Change));
        ResetDismissFocus();
    }

    /// <summary>Replaces the page. The Island keeps its place and width.</summary>
    private void Enter(FrameworkElement page)
    {
        DismissModule(restoreFocus: false);
        _showSources = false;
        ModuleHost.Content = page;
    }

    private void Repaint() => ModuleLayoutChanged?.Invoke();

    internal void ShowPrivacy(PrivacyWorkspace work)
    {
        if (PrivacyOpen) return;
        var page = new PrivacyPanel(work, () => RequestModuleClose());
        Enter(page);
        _privacyPanel = page;
        page.LayoutChanged += Repaint;
        Repaint();
    }

    internal void ShowGaming(GamingWorkspace work)
    {
        if (GamingOpen) return;
        var page = new GamingPanel(work, () => RequestModuleClose());
        Enter(page);
        _gamingPanel = page;
        _gamingWork = work;
        page.LayoutChanged += Repaint;
        work.SetVisible(true);
        Repaint();
    }

    internal void ShowPhone(PhoneWorkspace work, ProductivityWorkspace productivity, Action settings)
    {
        if (PhoneOpen) return;
        var page = new PhonePanel(work, productivity, () => RequestModuleClose(), settings);
        Enter(page);
        _phonePanel = page;
        page.LayoutChanged += Repaint;
        Repaint();
    }

    internal void ShowWidget(WidgetWorkspace work, ProductivityWorkspace productivity, WidgetView view, bool keyboard)
    {
        if (!work.Options.Shows(view)) return;
        // The overview is the first page itself.
        if (view == WidgetView.Overview) { _music = false; if (HasModule) RequestModuleClose(); else Repaint(); return; }
        if (_widgetPanel is null)
        {
            var page = new WidgetPanel(work, productivity, () => RequestModuleClose(), () => SetKeyboardMode(true));
            Enter(page);
            _widgetPanel = page;
            page.EntryAdded += entry => EntryAdded?.Invoke(entry);
            page.ViewChanged += Repaint;
        }
        _showSources = false;
        _widgetPanel.Show(view);
        Repaint();
        if (!keyboard) return;
        SetKeyboardMode(true);
        _widgetPanel?.FocusNavigation();
    }

    internal bool ShowModule(ProductivityWorkspace work, ProductivityModule target, bool create)
    {
        if (!work.Enabled(target)) return false;
        if (_panel is null)
        {
            var page = new ProductivityPanel(work, () => SetKeyboardMode(true), entry => EntryAdded?.Invoke(entry));
            Enter(page);
            _panel = page;
            page.BackRequested += () => RequestModuleClose();
            page.LayoutChanged += Repaint;
        }
        _showSources = false;
        _panel.Present(target, create);
        Repaint();
        return true;
    }

    internal void ShowMode(ModeProfile profile)
    {
        if (_modes is not { } modes) return;
        var page = new ModePanel(modes, profile, id =>
        {
            RequestModuleClose();
            if (modes.Current?.Profile.Id != id) _ = modes.Activate(id);
        }, () => modes.OpenSettings(profile.Id), () => RequestModuleClose());
        Enter(page);
        _modePanel = page;
        page.LayoutChanged += Repaint;
        _music = false;
        KeepAfterNavigation();
        Repaint();
    }

    internal void FocusModule()
    {
        SetKeyboardMode(true);
        if (_panel is { IsKeyboardFocusWithin: false } panel) panel.FocusEntry();
    }

    internal void RequestModuleClose(bool navigate = true)
    {
        if (!HasModule) return;
        if (navigate) KeepAfterNavigation();
        DismissModule();
        if (navigate) ResetDismissFocus();
        else _return.Reset();
        ModuleClosed?.Invoke();
    }

    internal void DismissModule(bool restoreFocus = true)
    {
        if (!HasModule) return;
        var page = Page;
        var gaming = _gamingWork;
        if (_widgetPanel is { } widget) widget.ViewChanged -= Repaint;
        if (_phonePanel is { } phone) phone.LayoutChanged -= Repaint;
        if (_gamingPanel is { } performance) performance.LayoutChanged -= Repaint;
        if (_privacyPanel is { } privacy) privacy.LayoutChanged -= Repaint;
        if (_modePanel is { } mode) mode.LayoutChanged -= Repaint;
        if (_panel is { } entries) entries.LayoutChanged -= Repaint;
        (_panel, _widgetPanel, _phonePanel, _gamingPanel, _privacyPanel, _modePanel, _gamingWork) = (null, null, null, null, null, null, null);
        PageActions.Content = null;
        ModuleHost.Content = null;
        (page as IDisposable)?.Dispose();
        gaming?.SetVisible(false);
        if (restoreFocus) SetKeyboardMode(false);
    }
}
