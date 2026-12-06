using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    private enum IslandMaterial { Glass, Black, Solid, Tinted }

    internal event Action? TaskbarTrial;
    internal event Action? TaskbarKeep;
    internal event Action? TaskbarRestore;
    private TextBlock? _trialStatus;
    private Button? _trialStart, _trialKeep, _taskbarRecovery;
    private ComboBox? _islandMonitorPicker, _dockMonitorPicker;
    private FrameworkElement? _taskbarSpace;
    private (string Status, bool Start, bool Keep) _trial = ("Windows-Taskleiste ist verfügbar.", true, false);

    internal void PaintTaskbarTrial(string status, bool start, bool keep)
    {
        _trial = (status, start, keep);
        if (_trialStatus is not null) _trialStatus.Text = Ui.Text(status);
        if (_trialStart is not null) _trialStart.IsEnabled = start;
        if (_taskbarSpace is not null) _taskbarSpace.IsEnabled = start;
        if (_trialKeep is not null) _trialKeep.Visibility = keep ? Visibility.Visible : Visibility.Collapsed;
    }

    private readonly List<Action<AppSettings>> _readers = [];
    private readonly Dictionary<ShortcutAction, TextBlock> _shortcutLabels = [];
    private IReadOnlyDictionary<ShortcutAction, HotkeyStatus>? _shortcutStates;
    private IReadOnlyList<Display>? _targetDisplays;
    private Display[] _availableTargets = [];
    private CheckBox? _startup;
    private bool _startupValue;
    private int _languageRevision = -1;
    private int _textPercent;

    internal event Action<bool>? EditShortcut;
    internal event Action? RetryShortcuts;
    internal event Action<bool>? StartupChanged;
    internal event Action? OpenLogs;
    internal event Action? ResetAll;

    private void RefreshLanguage()
    {
        if (_languageRevision == Ui.Revision)
            return;
        _languageRevision = Ui.Revision;
        BuildCustomization();
        ThemePicker.ItemsSource = Choices(
            (AppearanceMode.System, "Windows übernehmen"), (AppearanceMode.Dark, "Dunkel"),
            (AppearanceMode.Light, "Hell"), (AppearanceMode.Custom, "Benutzerdefiniert"));
        AccentPicker.ItemsSource = Choices(
            (AccentTone.Neutral, "Neutral"), (AccentTone.Jade, "Jade"), (AccentTone.Blue, "Blau"), (AccentTone.Lilac, "Flieder"),
            (AccentTone.Coral, "Koralle"), (AccentTone.Amber, "Bernstein"));
        _displays = null;
        ApplySettingsSearch();
    }

    private static Choice<T>[] Choices<T>(params (T Item, string Text)[] items) =>
        items.Select(item => new Choice<T>(item.Item, Ui.Text(item.Text))).ToArray();

    private void BuildCustomization()
    {
        _readers.Clear();
        _shortcutLabels.Clear();
        BuildAppearance();
        BuildQuickDesign();
        BuildNotch();
        BuildDock();
        BuildDisplays();
        BuildShortcuts();
        BuildProfiles();
        BuildGeneral();
        BuildModes(Host(ModesHost));
        BuildGaming(Host(GamingHost));
        BuildProductivity();
        BuildClipboard();
        BuildWidgets(Host(WidgetsHost), Host(FocusHost));
        BuildPhone(Host(PhoneHost));
        BuildPrivacy(Host(PrivacyHost), Host(StreamingHost));
        BuildStartPins();
        BuildMonitorLinks();
        BuildOverview();
    }

    private void UpdateCustomization(AppSettings settings, IReadOnlyList<Display> displays)
    {
        if (_textPercent != settings.Customization.TextPercent)
        {
            _textPercent = settings.Customization.TextPercent;
            double scale = _textPercent / 100d;
            FontSize = 14 * scale;
            Resources["SecondaryTextSize"] = 13 * scale;
            Resources["SectionTitleSize"] = 17 * scale;
            Resources["PageTitleSize"] = 41 * scale;
            ResizeSettingsRail();
        }
        if (!ReferenceEquals(displays, _targetDisplays))
        {
            _targetDisplays = displays;
            _availableTargets = displays.ToArray();
        }
        foreach (var reader in _readers)
            reader(settings);
        UpdateServices(_shortcutStates, _startupValue);
    }

    internal void UpdateServices(IReadOnlyDictionary<ShortcutAction, HotkeyStatus>? states, bool startup)
    {
        _shortcutStates = states;
        _startupValue = startup;
        var refreshing = _refreshing;
        _refreshing = true;
        try
        {
            if (_startup is not null)
                _startup.IsChecked = startup;

            foreach (var (action, label) in _shortcutLabels)
            {
                label.Text = Ui.Text((states?.GetValueOrDefault(action) ?? HotkeyStatus.Unassigned) switch
                {
                    HotkeyStatus.Registered => "Registriert", HotkeyStatus.Conflict => "Bereits belegt",
                    HotkeyStatus.Unavailable => "Windows hat die Registrierung abgelehnt",
                    HotkeyStatus.Disabled => "Deaktiviert", _ => "Nicht belegt"
                });
            }
        }
        finally { _refreshing = refreshing; }
    }

    private void BuildQuickDesign()
    {
        var root = Host(QuickDesignHost);
        var pane = Card(root, "Erscheinungsbilder");
        var choices = new WrapPanel { Margin = new Thickness(0, 7, 0, 0) };
        pane.Children.Add(choices);
        foreach (var choice in Choices((ProfilePreset.Standard, "Standard"), (ProfilePreset.Glass, "Liquid Glass"),
            (ProfilePreset.Light, "Hell"), (ProfilePreset.Midnight, "Midnight"), (ProfilePreset.Compact, "Compact")))
        {
            var sample = Customization.ApplyPreset(new AppSettings(), choice.Value);
            var label = new StackPanel();
            var pill = new Border { Width = 70 * sample.NotchScale / 100d, Height = 23,
                CornerRadius = new CornerRadius(10), Margin = new Thickness(4) };
            new OverlayChrome().Apply(pill, sample.Customization.Notch.EffectiveSurface, GlassDensity.Compact);
            label.Children.Add(pill);
            label.Children.Add(new TextBlock { Text = choice.Label, TextAlignment = TextAlignment.Center });
            var button = LinkButton(choice.Label, label, () => Submit(Customization.ApplyPreset(_value, choice.Value)));
            button.Margin = new Thickness(0, 0, 7, 5);
            choices.Children.Add(button);
        }
    }

    private void BuildAppearance()
    {
        var root = Host(AppearanceHost);
        var colors = Disclosure(root, "Individuelle Farben");
        FieldLabel(colors, "Farbwerte als #RRGGBB eingeben und mit Enter übernehmen.");
        Pick(colors, "Akzentquelle", Choices((AccentSource.Palette, "NexShell-Palette"), (AccentSource.Windows, "Windows-Akzent"), (AccentSource.Custom, "Eigene Farbe")),
            s => s.Customization.AccentSource, (s, v) => WithVisual(s, s.Customization with { AccentSource = v }));
        ColorBox(colors, "Eigene Akzentfarbe", s => s.Customization.CustomAccent,
            (s, v) => WithVisual(s, s.Customization with { CustomAccent = v! }), s => s.Customization.AccentSource == AccentSource.Custom);
        ColorBox(colors, "Hintergrund bei benutzerdefiniertem Farbmodus", s => s.Customization.CustomCanvas,
            (s, v) => WithVisual(s, s.Customization with { CustomCanvas = v! }), s => s.Theme == AppearanceMode.Custom);
        var motion = Card(Host(MotionHost), "Animation und Lesbarkeit");
        Check(motion, "Animationen verwenden", s => s.Customization.Animations,
            (s, v) => WithVisual(s, s.Customization with { Animations = v }));
        Number(motion, "Animationsgeschwindigkeit", 50, 180, 5, " %", s => s.Customization.MotionPercent,
            (s, v) => WithVisual(s, s.Customization with { MotionPercent = v }));
        Number(motion, "Textgröße in den Einstellungen", 90, 130, 5, " %", s => s.Customization.TextPercent,
            (s, v) => WithVisual(s, s.Customization with { TextPercent = v }));
        ActionButton(colors, "Darstellung zurücksetzen", () => Submit(Customization.ApplyPreset(_value, ProfilePreset.Standard)));
    }

    private void BuildNotch()
    {
        var material = Card(Host(IslandMaterialHost), "Island-Material");
        Pick(material, "Grundmaterial der Island", Choices((IslandMaterial.Glass, "Liquid Glass"),
            (IslandMaterial.Black, "iPhone Black"), (IslandMaterial.Solid, "Einfarbig"), (IslandMaterial.Tinted, "Getönt")),
            s => s.Customization.Notch.BlackMaterial ? IslandMaterial.Black : s.Customization.Notch.Surface.Material switch
            {
                SurfaceMaterial.Solid => IslandMaterial.Solid,
                SurfaceMaterial.Tinted => IslandMaterial.Tinted,
                _ => IslandMaterial.Glass
            }, (s, v) => WithNotch(s, s.Customization.Notch with
            {
                BlackMaterial = v == IslandMaterial.Black,
                Surface = s.Customization.Notch.Surface with
                {
                    Material = v switch
                    {
                        IslandMaterial.Black => s.Customization.Notch.Surface.Material,
                        IslandMaterial.Solid => SurfaceMaterial.Solid,
                        IslandMaterial.Tinted => SurfaceMaterial.Tinted,
                        _ => SurfaceMaterial.Glass
                    }
                }
            }));
        var host = Host(NotchLayoutHost);
        var tuning = Disclosure(host, "Island-Layout und Farben");
        var shape = Card(tuning, "Form und Position", "Ein Randabstand von 0 verankert die Notch am Arbeitsbereich.");
        Number(shape, "Kompakte Breite", 200, 400, 1, " DIP", s => s.Customization.Notch.CompactWidth,
            (s, v) => WithNotch(s, s.Customization.Notch with { CompactWidth = v }));
        Number(shape, "Kompakte Höhe", 42, 64, 1, " DIP", s => s.Customization.Notch.CompactHeight,
            (s, v) => WithNotch(s, s.Customization.Notch with { CompactHeight = v }));
        Number(shape, "Erweiterte Breite", 420, 560, 1, " DIP", s => s.Customization.Notch.ExpandedWidth,
            (s, v) => WithNotch(s, s.Customization.Notch with { ExpandedWidth = v }));
        Number(shape, "Abstand zum oberen Rand", 0, 36, 1, " DIP", s => s.Customization.Notch.EdgeGap,
            (s, v) => WithNotch(s, s.Customization.Notch with { EdgeGap = v }));
        var behavior = Host(IslandBehaviorHost);
        var quick = Card(behavior, "Island-Schnellaktionen");
        Check(quick, "Mikrofon", s => s.IslandQuickMic, (s, v) => s with { IslandQuickMic = v });
        Check(quick, "Gaming", s => s.IslandQuickGaming, (s, v) => s with { IslandQuickGaming = v });
        Check(quick, "Fokus-Timer", s => s.IslandQuickFocus, (s, v) => s with { IslandQuickFocus = v });
        Check(quick, "Neue Notiz", s => s.IslandQuickNote, (s, v) => s with { IslandQuickNote = v });
        Check(quick, "Zwischenablage", s => s.IslandQuickClipboard, (s, v) => s with { IslandQuickClipboard = v });
        Check(Card(behavior, "Ruhezustand"), "Im Ruhezustand anzeigen", s => s.Customization.Notch.ShowIdle,
            (s, v) => WithNotch(s, s.Customization.Notch with { ShowIdle = v }));
        Surface(tuning, s => s.Customization.Notch.Surface, (s, v) => WithNotch(s, s.Customization.Notch with { Surface = v }), includeMaterial: false);
        ActionButton(tuning, "Notch-Layout zurücksetzen", () => Submit(WithNotch(_value, new())));
    }

    private void BuildDock()
    {
        var host = Host(DockLayoutHost);
        Surface(host, s => s.Customization.Dock.Surface, (s, v) => WithDock(s, s.Customization.Dock with { Surface = v }));
        var launcher = Card(Host(LauncherPreferencesHost), "NexShell Start", "Vorschläge können lokal aus App-Wechseln lernen. NexShell speichert keine Fenstertitel oder Suchtexte.");
        Check(launcher, "App-Vorschläge personalisieren", s => s.LauncherLearning, (s, v) => s with { LauncherLearning = v });
        ActionButton(launcher, "Nutzungsdaten und Ausschlüsse löschen", () => ClearLauncherLearning?.Invoke());
        var taskbar = Card(Host(TaskbarIntegrationHost), "Windows-Taskleiste",
            "Windows steuert sein automatisches Ausblenden. Der abgestimmte Dock-Modus lässt am Rand Platz zum Einblenden der Taskleiste.");
        Pick(taskbar, "Taskleistenintegration", Choices((TaskbarMode.Coexist, "Windows-Taskleiste beibehalten"),
            (TaskbarMode.WindowsAutoHide, "Mit Windows-Auto-Hide abstimmen")),
            s => s.TaskbarIntegration, (s, v) => s with { TaskbarIntegration = v });
        var status = new TextBlock { Margin = new Thickness(0, 7, 0, 0) };
        status.SetResourceReference(StyleProperty, "SecondaryText");
        taskbar.Children.Add(status);
        var action = ActionButton(taskbar, "Windows-Taskleisteneinstellungen öffnen", () =>
        {
            try { ShellApps.OpenSetting(SystemPage.Taskbar); }
            catch (System.ComponentModel.Win32Exception) { Report(Ui.Text("Die Windows-Einstellungen konnten nicht geöffnet werden.")); }
        });
        taskbar.IsVisibleChanged += (_, _) => { if (taskbar.IsVisible) PaintTaskbarStatus(); };
        action.GotKeyboardFocus += (_, _) => PaintTaskbarStatus();
        _taskbarRecovery = ActionButton(taskbar, "Windows-Taskleiste wiederherstellen", () => TaskbarRestore?.Invoke());
        _taskbarRecovery.SetResourceReference(StyleProperty, "AccentButton");
        var trial = Card((Panel)TaskbarIntegrationHost.Content, "Zeitlich begrenzter Test");
        _trialStatus = new TextBlock {
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 7, 0, 0) };
        _trialStatus.SetResourceReference(StyleProperty, "SecondaryText");
        trial.Children.Add(_trialStatus);
        var trialHelp = FieldLabel(trial, "Der Test kann Windows-Auto-Hide vorübergehend für alle Monitore einschalten. Das Dock ersetzt die Taskleiste nur auf seinem Bildschirm.");
        trialHelp.TextWrapping = TextWrapping.Wrap;
        BuildTaskbarSpaceChoices(trial);
        _trialStart = ActionButton(trial, "NexShell als Taskleisten-Ersatz testen (experimentell)", () => TaskbarTrial?.Invoke());
        _trialKeep = ActionButton(trial, "Für diese Sitzung beibehalten", () => TaskbarKeep?.Invoke());
        PaintTaskbarTrial(_trial.Status, _trial.Start, _trial.Keep);
        void PaintTaskbarStatus() => status.Text = Ui.Text(WindowsTaskbar.AutoHide switch
        {
            true => "Windows-Auto-Hide ist aktiv.",
            false => "Windows-Auto-Hide ist aus.",
            null => "Windows-Taskleistenstatus nicht verfügbar."
        });
        var shape = Card(host, "Form und Position");
        Pick(shape, "Ausrichtung am unteren Rand", Choices((OverlayAlignment.Center, "Zentriert"), (OverlayAlignment.Left, "Links"), (OverlayAlignment.Right, "Rechts")),
            s => s.Customization.Dock.Alignment, (s, v) => WithDock(s, s.Customization.Dock with { Alignment = v }));
        var dimensions = Disclosure(shape, "Symbolgrößen und Abstände");
        Number(dimensions, "Symbolgröße", 18, 40, 1, " DIP", s => s.Customization.Dock.IconSize,
            (s, v) => WithDock(s, s.Customization.Dock with { IconSize = v }));
        Number(dimensions, "Symbolabstand", 2, 14, 1, " DIP", s => s.Customization.Dock.ItemSpacing,
            (s, v) => WithDock(s, s.Customization.Dock with { ItemSpacing = v }));
        Number(dimensions, "Innenabstand", 5, 20, 1, " DIP", s => s.Customization.Dock.Padding,
            (s, v) => WithDock(s, s.Customization.Dock with { Padding = v }));
        Number(dimensions, "Abstand zum unteren Rand", 0, 40, 1, " DIP", s => s.Customization.Dock.EdgeGap,
            (s, v) => WithDock(s, s.Customization.Dock with { EdgeGap = v }));
        var content = Card(Host(DockBehaviorHost), "Inhalte und Bewegung");
        Check(content, "Uhr und Datum anzeigen", s => s.Customization.Dock.ShowClock,
            (s, v) => WithDock(s, s.Customization.Dock with { ShowClock = v }));
        Check(content, "System-Schnellzugriffe anzeigen", s => s.Customization.Dock.ShowSystem,
            (s, v) => WithDock(s, s.Customization.Dock with { ShowSystem = v }));
        Check(content, "Laufende Apps zusätzlich zu Pins anzeigen", s => s.Customization.Dock.ShowRunning,
            (s, v) => WithDock(s, s.Customization.Dock with { ShowRunning = v }));
        Pick(content, "Aktivitätsindikator", Choices((DockIndicator.Bar, "Balken"), (DockIndicator.Dot, "Punkt")),
            s => s.Customization.Dock.Indicator, (s, v) => WithDock(s, s.Customization.Dock with { Indicator = v }));
        Number(content, "Größe des Aktivitätsindikators", 2, 6, 1, " DIP", s => s.Customization.Dock.IndicatorSize,
            (s, v) => WithDock(s, s.Customization.Dock with { IndicatorSize = v }));
        Number(content, "Hover-Vergrößerung", 0, 60, 1, " %", s => s.Customization.Dock.HoverZoom,
            (s, v) => WithDock(s, s.Customization.Dock with { HoverZoom = v }));
        Check(content, "Automatisch am Rand einblenden", s => s.Customization.Dock.RevealOnHover,
            (s, v) => WithDock(s, s.Customization.Dock with { RevealOnHover = v }));
        ActionButton(dimensions, "Dock-Layout zurücksetzen", () => Submit(WithDock(_value, new())));
    }

    private void Surface(Panel host, Func<AppSettings, SurfaceStyle> read, Func<AppSettings, SurfaceStyle, AppSettings> write, bool includeMaterial = true)
    {
        var card = Card(host, "Fläche und Rahmen");
        if (includeMaterial)
            Pick(card, "Material", Choices((SurfaceMaterial.Glass, "Adaptives Glas"), (SurfaceMaterial.Solid, "Einfarbig"), (SurfaceMaterial.Tinted, "Getönt")),
                s => read(s).Material, (s, v) => write(s, read(s) with { Material = v }));
        var block = includeMaterial ? Disclosure(card, "Farben und Deckkraft") : card;
        FieldLabel(block, includeMaterial
            ? "Getönt verwendet einen Farbverlauf. Leere Farbfelder übernehmen das Theme."
            : "Leere Farbfelder übernehmen das Theme. iPhone Black verwendet eine feste schwarze Fläche.");
        ColorBox(block, "Hintergrundfarbe", s => read(s).Background, (s, v) => write(s, read(s) with { Background = v }), optional: true);
        ColorBox(block, "Rahmenfarbe", s => read(s).Border, (s, v) => write(s, read(s) with { Border = v }), optional: true);
        Number(block, "Deckkraft", 78, 100, 1, " %", s => read(s).Opacity, (s, v) => write(s, read(s) with { Opacity = v }));
    }

    private void BuildTaskbarSpaceChoices(Panel host)
    {
        FieldLabel(host, "Arbeitsfläche beim Taskleisten-Test");
        var choices = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 4, 0, 5) };
        _taskbarSpace = choices;
        host.Children.Add(choices);
        var group = Guid.NewGuid().ToString();
        foreach (bool reserve in new[] { true, false })
        {
            var title = Ui.Text(reserve ? "Platz reservieren" : "Über Anwendungen schweben");
            var scene = new Grid { Height = 46, Margin = new Thickness(0, 1, 0, 6) };
            scene.SetResourceReference(Panel.BackgroundProperty, "StagePreview");
            var application = new Border { Margin = new Thickness(5, 5, 5, reserve ? 15 : 4), CornerRadius = new CornerRadius(4) };
            application.SetResourceReference(Border.BackgroundProperty, "Raised");
            scene.Children.Add(application);
            var dock = new Border { Width = 49, Height = 7, CornerRadius = new CornerRadius(3.5),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 4) };
            dock.SetResourceReference(Border.BackgroundProperty, "Accent");
            scene.Children.Add(dock);
            var tile = new StackPanel { Margin = new Thickness(1, 4, 7, 4) };
            tile.Children.Add(scene);
            var option = new RadioButton { Content = title, GroupName = group };
            AutomationProperties.SetName(option, title);
            option.Checked += (_, _) => { if (!_refreshing) Submit(_value with { ReserveReplacementDockSpace = reserve }); };
            _readers.Add(settings => option.IsChecked = settings.ReserveReplacementDockSpace == reserve);
            tile.Children.Add(option);
            choices.Children.Add(tile);
        }
        var detail = FieldLabel(host, "Schwebend kann das Dock maximierte Fenster überdecken. Ohne Taskleisten-Test gilt die Windows-Arbeitsfläche.");
        detail.TextWrapping = TextWrapping.Wrap;
    }

    private void BuildDisplays()
    {
        var panel = Card(Host(DisplayTargetsHost), "Bildschirme",
            "Bei einem getrennten Bildschirm verwendet NexShell den primären Bildschirm.");
        var map = new Canvas { Height = 138, Width = 380, ClipToBounds = true };
        panel.Children.Add(new Viewbox { Child = map, StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 7, 0, 9) });
        var extra = new StackPanel();
        var all = new CheckBox { Content = Ui.Text("Dock auf allen Bildschirmen anzeigen") };
        all.Checked += (_, _) => { if (!_refreshing) Submit(_value with { DockOnAllDisplays = true }); };
        all.Unchecked += (_, _) => { if (!_refreshing) Submit(_value with { DockOnAllDisplays = false }); };
        _islandMonitorPicker = Target(panel, "Ziel für Dynamic Notch", s => s.NotchMonitorId, (s, v) => s with { NotchMonitorId = v });
        _dockMonitorPicker = Target(panel, "Ziel für Smart Dock", s => s.DockMonitorId, (s, v) => s with { DockMonitorId = v });
        panel.Children.Add(all);
        panel.Children.Add(extra);
        IReadOnlyList<Display>? last = null;
        AppSettings? lastSettings = null;
        var checks = new Dictionary<string, CheckBox>(StringComparer.OrdinalIgnoreCase);
        _readers.Add(settings =>
        {
            var main = OverlayPlacement.ResolveTarget(_availableTargets, settings.DockMonitorId, settings.MonitorId);
            var island = OverlayPlacement.ResolveTarget(_availableTargets, settings.NotchMonitorId, settings.MonitorId);
            all.IsChecked = settings.DockOnAllDisplays;
            if (!ReferenceEquals(last, _availableTargets))
            {
                last = _availableTargets;
                checks.Clear();
                extra.Children.Clear();
                foreach (var display in _availableTargets)
                {
                    var item = new CheckBox { Content = Ui.Format("Dock zusätzlich auf {0}", display.Name) };
                    item.Checked += (_, _) => Edit(true);
                    item.Unchecked += (_, _) => Edit(false);
                    extra.Children.Add(item);
                    checks[display.Id] = item;
                    void Edit(bool enabled)
                    {
                        if (_refreshing) return;
                        var ids = _value.ExtraDockMonitors.Where(id => !StringComparer.OrdinalIgnoreCase.Equals(id, display.Id));
                        Submit(_value with { ExtraDockMonitors = (enabled ? ids.Append(display.Id) : ids).ToArray() });
                    }
                }
                lastSettings = null;
            }
            foreach (var (id, box) in checks)
            {
                box.Visibility = id == main?.Id || settings.DockOnAllDisplays ? Visibility.Collapsed : Visibility.Visible;
                box.IsChecked = settings.ExtraDockMonitors.Contains(id, StringComparer.OrdinalIgnoreCase);
            }
            if (lastSettings is { } prior && prior.NotchMonitorId == settings.NotchMonitorId &&
                prior.DockMonitorId == settings.DockMonitorId && prior.MonitorId == settings.MonitorId &&
                prior.ShowNotch == settings.ShowNotch && prior.ShowDock == settings.ShowDock &&
                prior.DockOnAllDisplays == settings.DockOnAllDisplays && prior.ExtraDockMonitors.SequenceEqual(settings.ExtraDockMonitors))
                return;
            lastSettings = settings;
            map.Children.Clear();
            if (_availableTargets.Length == 0) return;
            var bounds = _availableTargets.Select(display => display.Bounds ?? display.WorkArea).ToArray();
            int left = bounds.Min(rect => rect.X), top = bounds.Min(rect => rect.Y);
            int right = bounds.Max(rect => rect.X + rect.Width), bottom = bounds.Max(rect => rect.Y + rect.Height);
            double scale = Math.Min(372d / Math.Max(1, right - left), 130d / Math.Max(1, bottom - top));
            for (int i = 0; i < bounds.Length; i++)
            {
                var display = _availableTargets[i];
                var rect = bounds[i];
                bool hasDock = settings.ShowDock && (display.Id == main?.Id || settings.DockOnAllDisplays ||
                    settings.ExtraDockMonitors.Contains(display.Id, StringComparer.OrdinalIgnoreCase));
                bool hasIsland = settings.ShowNotch && display.Id == island?.Id;
                string description = display.Name + (display.Primary ? " · " + Ui.Text("Hauptbildschirm") : "") +
                    (hasIsland ? " · Island" : "") + (hasDock ? " · Dock" : "");
                var body = new Grid();
                var number = new TextBlock { Text = display.Name.Split('·')[0].Trim() + (display.Primary ? " ★" : ""),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
                body.Children.Add(number);
                if (hasIsland) body.Children.Add(Marker(VerticalAlignment.Top, 16));
                if (hasDock) body.Children.Add(Marker(VerticalAlignment.Bottom, 26));
                var tile = new Border { Width = Math.Max(8, rect.Width * scale - 3), Height = Math.Max(8, rect.Height * scale - 3),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), ToolTip = description,
                    ClipToBounds = true, Child = body };
                tile.SetResourceReference(Border.BackgroundProperty, "StagePreview");
                tile.SetResourceReference(Border.BorderBrushProperty, hasIsland || hasDock ? "Accent" : "Outline");
                AutomationProperties.SetName(tile, description);
                Canvas.SetLeft(tile, 4 + (rect.X - left) * scale);
                Canvas.SetTop(tile, 4 + (rect.Y - top) * scale);
                map.Children.Add(tile);
            }
        });

        static Border Marker(VerticalAlignment alignment, double width)
        {
            var marker = new Border { Width = width, Height = 3, Margin = new Thickness(2),
                CornerRadius = new CornerRadius(1.5), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = alignment };
            marker.SetResourceReference(Border.BackgroundProperty, "Accent");
            return marker;
        }
    }

    private ComboBox Target(Panel panel, string caption, Func<AppSettings, string?> read, Func<AppSettings, string?, AppSettings> write)
    {
        var box = ChoiceBox(caption);
        SettingRow(panel, caption, box);
        Display[]? previous = null;
        string? previousId = null;
        box.SelectionChanged += (_, _) =>
        {
            if (!_refreshing && box.SelectedItem is Choice<string?> choice)
                Submit(write(_value, choice.Value));
        };
        _readers.Add(settings =>
        {
            string? id = read(settings);
            if (!ReferenceEquals(previous, _availableTargets) || previousId != id)
            {
                previous = _availableTargets;
                previousId = id;
                var available = new List<Choice<string?>>
                {
                    new(null, Ui.Text("Gemeinsames Ziel verwenden")),
                    new(OverlayPlacement.PrimaryMonitor, Ui.Text("Primärbildschirm (automatisch)"))
                };
                available.AddRange(_availableTargets.Select(item => new Choice<string?>(item.Id, item.Name)));
                if (!available.Any(item => item.Value == id))
                    available.Add(new(id, Ui.Text("Gespeicherter Bildschirm (getrennt)")));
                box.ItemsSource = available;
                box.SelectedItem = available.First(item => item.Value == id);
            }
        });
        return box;
    }

    private void BuildShortcuts()
    {
        var pane = Card(Host(ShortcutsHost), "Globale Tastenkürzel",
            "Feld fokussieren und Strg oder Alt mit Buchstabe, Zahl oder F1–F11 drücken. Entf löst die Belegung.");
        Check(pane, "Globale Tastenkürzel aktivieren", s => s.GlobalShortcuts, (s, v) => s with { GlobalShortcuts = v });
        foreach (var action in Enum.GetValues<ShortcutAction>())
        {
            string name = Ui.Text(ActionLabel(action));
            var box = Input(name);
            box.IsReadOnly = true;
            box.HorizontalAlignment = HorizontalAlignment.Stretch;
            var status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 3, 0, 0) };
            status.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            _shortcutLabels.Add(action, status);
            AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
            var row = new StackPanel();
            row.Children.Add(box);
            row.Children.Add(status);
            SettingRow(pane, ActionLabel(action), row);
            box.GotKeyboardFocus += (_, _) => EditShortcut?.Invoke(true);
            box.LostKeyboardFocus += (_, _) => EditShortcut?.Invoke(false);
            box.PreviewKeyDown += (_, e) =>
            {
                var key = e.Key == Key.System ? e.SystemKey : e.Key;
                if (key == Key.Tab || key == Key.Escape)
                    return;
                e.Handled = true;
                var remaining = _value.Shortcuts.Where(item => item.Action != action).ToArray();
                if (key is Key.Delete or Key.Back)
                {
                    Submit(_value with { Shortcuts = remaining });
                    return;
                }

                var modifiers = Keyboard.Modifiers;
                var candidate = new Shortcut(action, (ShortcutModifiers)(uint)(modifiers & ~ModifierKeys.Windows), KeyInterop.VirtualKeyFromKey(key));
                if (candidate.Valid && !modifiers.HasFlag(ModifierKeys.Windows))
                    Submit(_value with { Shortcuts = [.. remaining, candidate] });
            };
            _readers.Add(settings =>
            {
                box.Text = settings.Shortcuts.FirstOrDefault(item => item.Action == action) is { } binding
                    ? FormatShortcut(binding) : "—";
            });
        }
        ActionButton(pane, "Standard-Tastenkürzel wiederherstellen", () => Submit(_value with { Shortcuts = Shortcut.Defaults() }));
        ActionButton(pane, "Tastenkürzel erneut registrieren", () => RetryShortcuts?.Invoke());
    }

    private static string ActionLabel(ShortcutAction action) => action switch
    {
        ShortcutAction.Notch => "Notch öffnen oder schließen", ShortcutAction.Dock => "Dock anzeigen oder ausblenden",
        ShortcutAction.Search => "App-Suche öffnen", ShortcutAction.Settings => "Einstellungen öffnen",
        ShortcutAction.PlayPause => "Wiedergabe umschalten", ShortcutAction.Next => "Nächster Titel",
        ShortcutAction.Previous => "Vorheriger Titel", ShortcutAction.Shelf => "Dateiablage öffnen",
        ShortcutAction.Clipboard => "Zwischenablageverlauf öffnen", ShortcutAction.Notes => "Notizen öffnen",
        ShortcutAction.NewNote => "Neue Notiz", ShortcutAction.Tasks => "Aufgaben öffnen",
        ShortcutAction.Widgets => "Widgets öffnen", ShortcutAction.WidgetCalendar => "Kalender öffnen",
        ShortcutAction.WidgetFocus => "Fokus-Timer öffnen", ShortcutAction.ToggleFocus => "Fokus-Timer starten oder pausieren",
        ShortcutAction.Performance => "Performance öffnen", ShortcutAction.Gaming => "Gaming umschalten", ShortcutAction.Microphone => "Mikrofon umschalten", _ => "Messung starten oder beenden"
    };

    private static string FormatShortcut(Shortcut shortcut)
    {
        var parts = new List<string>();
        if (shortcut.Modifiers.HasFlag(ShortcutModifiers.Control)) parts.Add(Ui.Text("Strg"));
        if (shortcut.Modifiers.HasFlag(ShortcutModifiers.Alt)) parts.Add("Alt");
        if (shortcut.Modifiers.HasFlag(ShortcutModifiers.Shift)) parts.Add(Ui.Text("Umschalt"));
        parts.Add(shortcut.Key >= 0x70 ? $"F{shortcut.Key - 0x6F}" : ((char)shortcut.Key).ToString());
        return string.Join(" + ", parts);
    }

    private void BuildProfiles()
    {
        var root = Host(ProfilesHost);
        var profiles = Card(root, "Gespeicherte Profile", "Profile speichern Gestaltung und Verhalten. Pins, Bildschirm-IDs und Tastenkürzel bleiben privat.");
        var name = Input(Ui.Text("Profilname"));
        name.MaxLength = 48;
        SettingRow(profiles, "Profilname", name);
        ActionButton(profiles, "Aktuelle Gestaltung speichern", () => SaveProfile(AppearanceProfile.Capture(name.Text, _value)));

        var selection = ChoiceBox("Gespeicherte Profile");
        selection.DisplayMemberPath = nameof(AppearanceProfile.Name);
        SettingRow(profiles, "Gespeicherte Profile", selection);
        AppearanceProfile[] current = [];
        _readers.Add(s =>
        {
            if (current.SequenceEqual(s.Profiles))
                return;
            var selected = (selection.SelectedItem as AppearanceProfile)?.Name;
            current = s.Profiles;
            selection.ItemsSource = s.Profiles;
            selection.SelectedItem = s.Profiles.FirstOrDefault(item => item.Name == selected) ?? s.Profiles.FirstOrDefault();
        });
        var apply = ActionButton(profiles, "Profil anwenden", () =>
        {
            if (selection.SelectedItem is AppearanceProfile profile)
                Submit(profile.Apply(_value));
        });
        var export = ActionButton(profiles, "Profil exportieren", () =>
        {
            if (selection.SelectedItem is AppearanceProfile profile)
                ExportProfile(profile);
        });
        var remove = ActionButton(profiles, "Profil entfernen", () =>
        {
            if (selection.SelectedItem is AppearanceProfile profile)
                Submit(_value with { Profiles = _value.Profiles.Where(item => item != profile).ToArray() });
        });
        void SetSelection() => apply.IsEnabled = export.IsEnabled = remove.IsEnabled = selection.SelectedItem is not null;
        selection.SelectionChanged += (_, _) => SetSelection();
        SetSelection();
        ActionButton(profiles, "Profil importieren", ImportProfile);
    }

    private void SaveProfile(AppearanceProfile profile)
    {
        if (!profile.IsValid())
        {
            Report(Ui.Text("Gib einen gültigen Profilnamen ein."));
            return;
        }
        var entries = _value.Profiles.Where(item => !item.Name.Equals(profile.Name, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (entries.Length >= AppSettings.MaxProfiles)
        {
            Report(Ui.Text("Es können höchstens zwölf Profile gespeichert werden."));
            return;
        }
        Submit(_value with { Profiles = [.. entries, profile] });
    }

    private void ExportProfile(AppearanceProfile profile)
    {
        var picker = new SaveFileDialog { Filter = "NexShell (*.nexshell.json)|*.nexshell.json", FileName = "nexshell-profile.nexshell.json" };
        if (picker.ShowDialog(this) != true) return;
        string temporary = picker.FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = File.Open(temporary, FileMode.CreateNew, FileAccess.Write))
                ProfileFiles.Export(stream, profile);
            File.Move(temporary, picker.FileName, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Report(Ui.Text("Das Profil konnte nicht exportiert werden."));
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private void ImportProfile()
    {
        var picker = new OpenFileDialog { Filter = "NexShell (*.nexshell.json)|*.nexshell.json|JSON|*.json", CheckFileExists = true };
        if (picker.ShowDialog(this) != true) return;
        try
        {
            using var stream = File.OpenRead(picker.FileName);
            SaveProfile(ProfileFiles.Import(stream));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            Report(Ui.Text("Die Datei ist kein gültiges NexShell-Profil."));
        }
    }

    private void BuildGeneral()
    {
        var root = Host(GeneralHost);
        var startup = Card(root, "Startverhalten", "Beim Windows-Start bleiben die Einstellungen geschlossen.");
        _startup = new CheckBox { Content = Ui.Text("Mit Windows starten"), IsChecked = _startupValue, IsEnabled = !_preview };
        _startup.Checked += (_, _) => { if (!_refreshing) StartupChanged?.Invoke(true); };
        _startup.Unchecked += (_, _) => { if (!_refreshing) StartupChanged?.Invoke(false); };
        startup.Children.Add(_startup);
        Check(startup, "Auch beim manuellen Start im Hintergrund bleiben", s => s.StartInBackground, (s, v) => s with { StartInBackground = v });
        var language = Card(root, "Sprache");
        Pick(language, "Oberflächensprache", Choices((UiLanguage.System, "Windows übernehmen"), (UiLanguage.German, "Deutsch"), (UiLanguage.English, "Englisch")),
            s => s.Customization.Language, (s, v) => WithVisual(s, s.Customization with { Language = v }));
        ActionButton(Card(root, "NexShell"), "NexShell beenden", () => ExitRequested?.Invoke());
        BuildRelease(Host(ReleaseHost));
        var support = Host(DiagnosticsHost);
        var recovery = Card(support, "Wiederherstellung");
        ActionButton(recovery, "Rückweg zur Windows-Taskleiste öffnen", OpenTaskbarRecovery);
        var diagnostics = Card(support, "Diagnose");
        var about = Card(support, "Über NexShell");
        var signature = new DockPanel { Margin = new Thickness(0, 9, 0, 3) };
        var emblem = new Image { Source = Brand.WindowIcon(), Width = 42, Height = 42, Margin = new Thickness(0, 0, 12, 0) };
        DockPanel.SetDock(emblem, Dock.Left);
        signature.Children.Add(emblem);
        signature.Children.Add(new TextBlock
        {
            Text = $"NexShell {typeof(App).Assembly.GetName().Version?.ToString(3)}\nPhanDev Studios",
            VerticalAlignment = VerticalAlignment.Center
        });
        about.Children.Add(signature);
        var info = new TextBlock { Margin = new Thickness(0, 12, 0, 5) };
        info.SetResourceReference(StyleProperty, "SecondaryText");
        diagnostics.Children.Add(info);
        _readers.Add(_ => info.Text = Ui.Format("NexShell {0} · Windows-Build {1} · .NET {2} · {3} Bildschirm(e)",
            typeof(App).Assembly.GetName().Version?.ToString(3), Environment.OSVersion.Version.Build,
            Environment.Version, _availableTargets.Length));
        ActionButton(diagnostics, "Diagnosebericht exportieren", ExportDiagnostics);
        ActionButton(diagnostics, "Log-Verzeichnis öffnen", () => OpenLogs?.Invoke());
        ActionButton(diagnostics, "Alle Einstellungen zurücksetzen", () =>
        {
            if (MessageBox.Show(this, Ui.Text("Alle Einstellungen, Pins und gespeicherten Profile zurücksetzen?"), "NexShell",
                                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                ResetAll?.Invoke();
        });
    }

    private void Search_Settings(object sender, RoutedEventArgs e) => ApplySettingsSearch();

    private void ApplySettingsSearch() => FindSettings();

    private static AppSettings WithVisual(AppSettings settings, Customization value) => settings with { Customization = value };
    private static AppSettings WithNotch(AppSettings settings, NotchLayout value) =>
        WithVisual(settings, settings.Customization with { Notch = value });
    private static AppSettings WithDock(AppSettings settings, DockLayout value) =>
        WithVisual(settings, settings.Customization with { Dock = value });

    private static StackPanel Disclosure(Panel parent, string label)
    {
        var items = new StackPanel();
        var group = new Expander { Header = Ui.Text(label), Content = items };
        group.SetResourceReference(StyleProperty, "SettingsDisclosure");
        parent.Children.Add(group);
        return items;
    }

    private static StackPanel Host(ContentControl control)
    {
        var panel = new StackPanel();
        control.Content = panel;
        return panel;
    }

    private static StackPanel Card(Panel parent, string title, string? description = null)
    {
        var panel = new StackPanel();
        var box = new Border { Child = panel };
        box.SetResourceReference(StyleProperty, "Card");
        var heading = new TextBlock { Text = Ui.Text(title), TextWrapping = TextWrapping.Wrap };
        heading.SetResourceReference(StyleProperty, "SettingsSectionTitle");
        panel.Children.Add(heading);
        if (description is not null)
        {
            var help = new TextBlock { Text = Ui.Text(description), Margin = new Thickness(0, 4, 0, 6) };
            help.SetResourceReference(StyleProperty, "SecondaryText");
            panel.Children.Add(help);
        }
        parent.Children.Add(box);
        return panel;
    }

    private static TextBlock FieldLabel(Panel panel, string title)
    {
        var label = new TextBlock { Text = Ui.Text(title), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 3) };
        panel.Children.Add(label);
        return label;
    }

    private static void SettingRow(Panel panel, string title, FrameworkElement control)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(55, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(45, GridUnitType.Star), MaxWidth = 320 });
        var label = new TextBlock { Text = Ui.Text(title), TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(label);
        control.VerticalAlignment = VerticalAlignment.Center;
        if (control is Control) control.HorizontalAlignment = HorizontalAlignment.Stretch;
        Grid.SetColumn(control, 1);
        row.Children.Add(control);
        var line = new Border { Child = row, BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(5, 6, 5, 6), MinHeight = 42, Margin = new Thickness(0, 2, 0, 0) };
        line.SetResourceReference(Border.BorderBrushProperty, "SettingsLine");
        panel.Children.Add(line);
    }

    private void BuildMonitorLinks()
    {
        ActionButton(Host(IslandMonitorLink), "Bildschirm der Island wählen",
            () => Reveal(SettingsArea.Displays, _islandMonitorPicker ?? (FrameworkElement)DisplayPage));
        ActionButton(Host(DockMonitorLink), "Bildschirm des Docks wählen",
            () => Reveal(SettingsArea.Displays, _dockMonitorPicker ?? (FrameworkElement)DisplayPage));
    }

    private void OpenTaskbarRecovery() => Reveal(SettingsArea.Dock, _taskbarRecovery ?? (FrameworkElement)DockTaskbar);

    private static ComboBox ChoiceBox(string title)
    {
        var box = new ComboBox { DisplayMemberPath = "Label" };
        AutomationProperties.SetName(box, Ui.Text(title));
        return box;
    }

    private static TextBox Input(string title)
    {
        var box = new TextBox { Padding = new Thickness(8, 5, 8, 5), MinHeight = 32, MaxWidth = 390, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 135 };
        AutomationProperties.SetName(box, title);
        return box;
    }

    private static Button ActionButton(Panel panel, string title, Action run)
    {
        var label = new TextBlock { Text = Ui.Text(title), TextWrapping = TextWrapping.Wrap };
        var button = new Button { Content = label,
            Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        label.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding(nameof(Control.Foreground)) { Source = button });
        AutomationProperties.SetName(button, Ui.Text(title));
        button.Click += (_, _) => run();
        panel.Children.Add(button);
        return button;
    }

    private void Pick<T>(Panel panel, string title, Choice<T>[] values, Func<AppSettings, T> read, Func<AppSettings, T, AppSettings> write)
    {
        var box = ChoiceBox(title);
        box.ItemsSource = values;
        SettingRow(panel, title, box);
        box.SelectionChanged += (_, _) =>
        {
            if (!_refreshing && box.SelectedItem is Choice<T> selected)
                Submit(write(_value, selected.Value));
        };
        _readers.Add(settings => box.SelectedItem = values.FirstOrDefault(item => EqualityComparer<T>.Default.Equals(item.Value, read(settings))));
    }

    private void Check(Panel panel, string title, Func<AppSettings, bool> read, Func<AppSettings, bool, AppSettings> write)
    {
        var box = new CheckBox { Content = Ui.Text(title) };
        void Changed(object sender, RoutedEventArgs e)
        {
            if (!_refreshing) Submit(write(_value, box.IsChecked == true));
        }
        box.Checked += Changed;
        box.Unchecked += Changed;
        panel.Children.Add(box);
        _readers.Add(s => box.IsChecked = read(s));
    }

    private void Number(Panel panel, string title, int minimum, int maximum, int step, string unit,
        Func<AppSettings, int> read, Func<AppSettings, int, AppSettings> write)
    {
        var slider = new Slider { Minimum = minimum, Maximum = maximum, TickFrequency = step, SmallChange = step,
            LargeChange = step * 3, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(slider, Ui.Text(title));
        var display = new TextBlock { Margin = new Thickness(10, 0, 0, 0), MinWidth = 59, TextAlignment = TextAlignment.Right };
        var row = new DockPanel();
        DockPanel.SetDock(display, Dock.Right);
        row.Children.Add(display);
        row.Children.Add(slider);
        SettingRow(panel, title, row);
        _readers.Add(settings =>
        {
            int value = read(settings);
            slider.Value = value;
            display.Text = value.ToString(CultureInfo.CurrentCulture) + unit;
        });
        slider.ValueChanged += (_, e) =>
        {
            if (!_refreshing) Submit(write(_value, (int)Math.Round(e.NewValue)));
        };
    }

    private void ColorBox(Panel panel, string title, Func<AppSettings, string?> read, Func<AppSettings, string?, AppSettings> write,
        Func<AppSettings, bool>? enabled = null, bool optional = false)
    {
        var box = Input(Ui.Text(title));
        box.MaxLength = 7;
        SettingRow(panel, title, box);
        void Commit()
        {
            if (_refreshing) return;
            string? color = Customization.Hex(box.Text.Trim());
            if (color is null && (!optional || box.Text.Length != 0))
            {
                Report(Ui.Text("Eine Farbe muss im Format #RRGGBB eingegeben werden."));
                return;
            }
            if (color != read(_value)) Submit(write(_value, color));
        }
        box.LostKeyboardFocus += (_, _) => Commit();
        box.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; Commit(); }
        };
        _readers.Add(settings =>
        {
            box.IsEnabled = enabled?.Invoke(settings) ?? true;
            if (!box.IsKeyboardFocusWithin) box.Text = read(settings) ?? "";
        });
    }
}
