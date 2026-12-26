using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

public partial class SettingsWindow
{
    private enum IslandMaterial { Glass, Black, Solid, Tinted }

    internal event Action? TaskbarRestore;
    private TextBlock? _taskbarNote;
    private Button? _taskbarRecovery;
    private ComboBox? _islandMonitorPicker, _dockMonitorPicker;
    private string _taskbarStatus = "Aus. Windows zeigt seine eigene Taskleiste.";

    internal void PaintTaskbar(string status)
    {
        _taskbarStatus = status;
        if (_taskbarNote is not null) _taskbarNote.Text = Ui.Text(status);
    }

    internal void ShowTaskbar() => Reveal(SettingsArea.Dock, DockTaskbar);

    private readonly List<Action<AppSettings>> _readers = [];
    private readonly Dictionary<ShortcutAction, (SettingsRow Row, TextBox Field)> _shortcutFields = [];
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
            (AccentTone.Neutral, "NexShell-Blau"), (AccentTone.Jade, "Jade"), (AccentTone.Blue, "Dunkelblau"), (AccentTone.Lilac, "Flieder"),
            (AccentTone.Coral, "Koralle"), (AccentTone.Amber, "Bernstein"));
        _displays = null;
        ApplySettingsSearch();
    }

    private static Choice<T>[] Choices<T>(params (T Item, string Text)[] items) =>
        items.Select(item => new Choice<T>(item.Item, Ui.Text(item.Text))).ToArray();

    private void BuildCustomization()
    {
        _readers.Clear();
        _shortcutFields.Clear();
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
            Resources["SecondaryTextSize"] = 12 * scale;
            Resources["SettingsNoteLine"] = 17 * scale;
            Resources["SettingsTabSize"] = 13 * scale;
            Resources["SettingsValueWidth"] = 64 * scale;
            Resources["PageTitleSize"] = 28 * scale;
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

            foreach (var (action, field) in _shortcutFields)
            {
                var state = states?.GetValueOrDefault(action) ?? HotkeyStatus.Unassigned;
                string status = Ui.Text(state switch
                {
                    HotkeyStatus.Registered => "Registriert", HotkeyStatus.Conflict => "Bereits belegt",
                    HotkeyStatus.Unavailable => "Windows hat die Registrierung abgelehnt",
                    HotkeyStatus.Disabled => "Deaktiviert", _ => "Nicht belegt"
                });
                AutomationProperties.SetItemStatus(field.Field, status);
                // Working shortcuts speak for themselves; only a problem needs words.
                field.Row.Hint = state is HotkeyStatus.Conflict or HotkeyStatus.Unavailable ? status : null;
            }
        }
        finally { _refreshing = refreshing; }
    }

    private void BuildQuickDesign()
    {
        var pane = Card(Host(QuickDesignHost), "Erscheinungsbilder");
        var choices = new UniformGrid { Rows = 1, Margin = new Thickness(9, 9, 9, 10) };
        pane.Children.Add(choices);
        foreach (var choice in Choices((ProfilePreset.Standard, "Standard"), (ProfilePreset.Glass, "Liquid Glass"),
            (ProfilePreset.Light, "Hell"), (ProfilePreset.Midnight, "Midnight"), (ProfilePreset.Compact, "Compact")))
        {
            var sample = Customization.ApplyPreset(new AppSettings(), choice.Value);
            var scene = Scene(70);
            scene.Children.Add(Bar(sample, s => s.Customization.Notch.EffectiveSurface, 44 * sample.NotchScale / 100d, 13, VerticalAlignment.Top));
            scene.Children.Add(Bar(sample, s => s.Customization.Dock.Surface, 62 * sample.DockScale / 100d, 14, VerticalAlignment.Bottom));
            var label = new StackPanel();
            label.Children.Add(scene);
            label.Children.Add(new SoftText { Text = choice.Label, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 6, 0, 2) });
            var button = new Button { Content = label };
            button.SetResourceReference(StyleProperty, "SettingsStageButton");
            AutomationProperties.SetName(button, choice.Label);
            button.Click += (_, _) => Submit(Customization.ApplyPreset(_value, choice.Value));
            choices.Children.Add(button);
        }

        Border Bar(AppSettings sample, Func<AppSettings, SurfaceStyle> surface, double width, double height, VerticalAlignment edge)
        {
            var bar = new Border { Width = width, Height = height, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = edge, Margin = new Thickness(0, 6, 0, 6) };
            // A preset shows its own color mode, not the one that is active now.
            string? tone = sample.Theme switch { AppearanceMode.Light => "#F7F9FD", AppearanceMode.Dark => "#171920", _ => null };
            Paint(bar, _ => surface(sample) with { Background = surface(sample).Background ?? tone, Radius = (int)(height / 2), Shadow = 0 });
            return bar;
        }
    }

    // Keeps a small glass sample in step with the active theme.
    private void Paint(Border sample, Func<AppSettings, SurfaceStyle> style)
    {
        var chrome = new OverlayChrome();
        _readers.Add(settings => chrome.Apply(sample, style(settings), GlassDensity.Compact));
    }

    // A piece of the drawn desktop as the background of a small preview.
    private static Grid Scene(double height)
    {
        var scene = new Grid { Height = height };
        var picture = new Border { CornerRadius = new CornerRadius(11) };
        picture.SetResourceReference(Border.BackgroundProperty, "SettingsWallpaper");
        scene.Children.Add(picture);
        return scene;
    }

    private void BuildAppearance()
    {
        var root = Rows(AppearanceHost);
        var colors = Disclosure(root, "Individuelle Farben");
        Pick(colors, "Akzentquelle", Choices((AccentSource.Palette, "NexShell-Palette"), (AccentSource.Windows, "Windows-Akzent"), (AccentSource.Custom, "Eigene Farbe")),
            s => s.Customization.AccentSource, (s, v) => WithVisual(s, s.Customization with { AccentSource = v }));
        ColorBox(colors, "Eigene Akzentfarbe", s => s.Customization.CustomAccent,
            (s, v) => WithVisual(s, s.Customization with { CustomAccent = v! }), s => s.Customization.AccentSource == AccentSource.Custom);
        ColorBox(colors, "Hintergrund bei benutzerdefiniertem Farbmodus", s => s.Customization.CustomCanvas,
            (s, v) => WithVisual(s, s.Customization with { CustomCanvas = v! }), s => s.Theme == AppearanceMode.Custom);
        Note(colors, "Farbwerte als #RRGGBB eingeben und mit Enter übernehmen.");
        ActionButton(colors, "Darstellung zurücksetzen", () => Submit(Customization.ApplyPreset(_value, ProfilePreset.Standard)), "SettingsDestructive");
        var motion = Rows(MotionHost);
        Number(motion, "Animationsgeschwindigkeit", 50, 180, 5, " %", s => s.Customization.MotionPercent,
            (s, v) => WithVisual(s, s.Customization with { MotionPercent = v }));
        Number(Card(Host(ReadabilityHost), "Lesbarkeit"), "Textgröße in den Einstellungen", 90, 130, 5, " %", s => s.Customization.TextPercent,
            (s, v) => WithVisual(s, s.Customization with { TextPercent = v }));
    }

    private void BuildNotch()
    {
        Pick(Rows(IslandMaterialHost), "Grundmaterial der Island", Choices((IslandMaterial.Glass, "Liquid Glass"),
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
        var tuning = Card(Host(NotchLayoutHost), "Island-Layout und Farben");
        var shape = Disclosure(tuning, "Form und Position");
        Number(shape, "Kompakte Breite", 200, 400, 1, " px", s => s.Customization.Notch.CompactWidth,
            (s, v) => WithNotch(s, s.Customization.Notch with { CompactWidth = v }));
        Number(shape, "Kompakte Höhe", 42, 64, 1, " px", s => s.Customization.Notch.CompactHeight,
            (s, v) => WithNotch(s, s.Customization.Notch with { CompactHeight = v }));
        Number(shape, "Erweiterte Breite", 420, 560, 1, " px", s => s.Customization.Notch.ExpandedWidth,
            (s, v) => WithNotch(s, s.Customization.Notch with { ExpandedWidth = v }));
        Number(shape, "Abstand zum oberen Rand", 0, 36, 1, " px", s => s.Customization.Notch.EdgeGap,
            (s, v) => WithNotch(s, s.Customization.Notch with { EdgeGap = v }));
        Note(shape, "Ein Randabstand von 0 verankert die Island am Arbeitsbereich.");
        var surface = Disclosure(tuning, "Fläche und Rahmen");
        SurfaceColors(surface, s => s.Customization.Notch.Surface, (s, v) => WithNotch(s, s.Customization.Notch with { Surface = v }));
        Note(surface, "Leere Farbfelder übernehmen das Theme. iPhone Black verwendet eine feste schwarze Fläche.");
        ActionButton(tuning, "Island-Layout zurücksetzen", () => Submit(WithNotch(_value, new())), "SettingsDestructive");

        Check(Rows(IslandIdleHost), "Im Ruhezustand anzeigen", s => s.Customization.Notch.ShowIdle,
            (s, v) => WithNotch(s, s.Customization.Notch with { ShowIdle = v }));
        var quick = Card(Host(IslandBehaviorHost), "Island-Schnellaktionen");
        Check(quick, "Mikrofon", s => s.IslandQuickMic, (s, v) => s with { IslandQuickMic = v });
        Check(quick, "Gaming", s => s.IslandQuickGaming, (s, v) => s with { IslandQuickGaming = v });
        Check(quick, "Fokus-Timer", s => s.IslandQuickFocus, (s, v) => s with { IslandQuickFocus = v });
        Check(quick, "Neue Notiz", s => s.IslandQuickNote, (s, v) => s with { IslandQuickNote = v });
        Check(quick, "Zwischenablage", s => s.IslandQuickClipboard, (s, v) => s with { IslandQuickClipboard = v });
    }

    private void BuildDock()
    {
        var shape = Rows(DockShapeHost);
        Pick(shape, "Ausrichtung am unteren Rand", Choices((OverlayAlignment.Center, "Zentriert"), (OverlayAlignment.Left, "Links"), (OverlayAlignment.Right, "Rechts")),
            s => s.Customization.Dock.Alignment, (s, v) => WithDock(s, s.Customization.Dock with { Alignment = v }));
        var dimensions = Disclosure(shape, "Symbolgrößen und Abstände");
        Number(dimensions, "Symbolgröße", 18, 64, 1, " px", s => s.Customization.Dock.IconSize,
            (s, v) => WithDock(s, s.Customization.Dock with { IconSize = v }));
        Number(dimensions, "Symbolabstand", 2, 14, 1, " px", s => s.Customization.Dock.ItemSpacing,
            (s, v) => WithDock(s, s.Customization.Dock with { ItemSpacing = v }));
        Number(dimensions, "Innenabstand", 5, 20, 1, " px", s => s.Customization.Dock.Padding,
            (s, v) => WithDock(s, s.Customization.Dock with { Padding = v }));
        Number(dimensions, "Abstand zum unteren Rand", 0, 40, 1, " px", s => s.Customization.Dock.EdgeGap,
            (s, v) => WithDock(s, s.Customization.Dock with { EdgeGap = v }));
        ActionButton(dimensions, "Dock-Layout zurücksetzen", () => Submit(WithDock(_value, new())), "SettingsDestructive");
        var surface = Card(Host(DockLayoutHost), "Fläche und Rahmen");
        Pick(surface, "Material", Choices((SurfaceMaterial.Glass, "Adaptives Glas"), (SurfaceMaterial.Solid, "Einfarbig"), (SurfaceMaterial.Tinted, "Getönt")),
            s => s.Customization.Dock.Surface.Material, (s, v) => WithDock(s, s.Customization.Dock with { Surface = s.Customization.Dock.Surface with { Material = v } }));
        var paint = Disclosure(surface, "Farben und Deckkraft");
        SurfaceColors(paint, s => s.Customization.Dock.Surface, (s, v) => WithDock(s, s.Customization.Dock with { Surface = v }));
        Note(paint, "Getönt verwendet einen Farbverlauf. Leere Farbfelder übernehmen das Theme.");

        var launcher = Card(Host(LauncherPreferencesHost), "NexShell Start", "Vorschläge können lokal aus App-Wechseln lernen. NexShell speichert keine Fenstertitel oder Suchtexte.");
        Check(launcher, "App-Vorschläge personalisieren", s => s.LauncherLearning, (s, v) => s with { LauncherLearning = v });
        ActionButton(launcher, "Nutzungsdaten und Ausschlüsse löschen", () => ClearLauncherLearning?.Invoke(), "SettingsDestructive");

        Check(Rows(DockRevealHost), "Automatisch am Rand einblenden", s => s.Customization.Dock.RevealOnHover,
            (s, v) => WithDock(s, s.Customization.Dock with { RevealOnHover = v }));
        var content = Card(Host(DockBehaviorHost), "Inhalte und Bewegung");
        Check(content, "Laufende Apps zusätzlich zu Pins anzeigen", s => s.Customization.Dock.ShowRunning,
            (s, v) => WithDock(s, s.Customization.Dock with { ShowRunning = v }));
        Check(content, "Symbole auf einheitlichen Kacheln", s => s.Customization.Dock.EvenIcons,
            (s, v) => WithDock(s, s.Customization.Dock with { EvenIcons = v }));
        Pick(content, "Aktivitätsindikator", Choices((DockIndicator.Bar, "Balken"), (DockIndicator.Dot, "Punkt")),
            s => s.Customization.Dock.Indicator, (s, v) => WithDock(s, s.Customization.Dock with { Indicator = v }));
        Number(content, "Größe des Aktivitätsindikators", 2, 6, 1, " px", s => s.Customization.Dock.IndicatorSize,
            (s, v) => WithDock(s, s.Customization.Dock with { IndicatorSize = v }));
        Number(content, "Hover-Vergrößerung", 0, 60, 1, " %", s => s.Customization.Dock.HoverZoom,
            (s, v) => WithDock(s, s.Customization.Dock with { HoverZoom = v }));

        BuildWindowButtons(Host(WindowButtonsHost));
        var bar = Card(Host(MenuBarHost), null);
        Check(bar, "Menüleiste oben zeigen", s => s.MenuBar, (s, v) => s with { MenuBar = v });
        Note(bar, "Links das NexShell-Menü mit Neustart und Herunterfahren, daneben das aktive Programm. In der Mitte die Island, rechts Status und Uhr statt der Kapsel neben dem Dock. Maximierte Fenster beginnen darunter, im Vollbild verschwindet die Leiste.");
        BuildTaskbar(Host(TaskbarIntegrationHost));
    }

    private SettingsRows? _buttonPrograms;
    private CoveredProgram[] _covered = [];

    private void BuildWindowButtons(Panel host)
    {
        var main = Card(host, null);
        Check(main, "Farbige Fensterknöpfe statt der Windows-Knöpfe", s => s.WindowButtons, (s, v) => s with { WindowButtons = v });
        Note(main, "Rot schließt, Gelb legt ins Dock, Grün macht Vollbild. Zeiger auf Grün lassen zeigt Anordnungen, Alt und Grün füllt bis zum Dock. Ausschalten bringt die Windows-Knöpfe sofort zurück.");
        _buttonPrograms = Card(host, "Programme", "Ausgeschaltete Programme behalten ihre Windows-Knöpfe. Spiele im Vollbild und Programme mit Administratorrechten behalten sie immer.");
        _readers.Add(_ => PaintWindowButtons(_covered));
    }

    internal void PaintWindowButtons(CoveredProgram[] programs)
    {
        _covered = programs;
        if (_buttonPrograms is not { } rows) return;
        rows.Children.Clear();
        var known = programs.Concat(_value.WindowButtonsExcluded.Select(name => new CoveredProgram(name, name)))
            .DistinctBy(item => item.Key, StringComparer.OrdinalIgnoreCase).OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase);
        foreach (var program in known)
        {
            var box = new CheckBox
            {
                Content = program.Name, IsChecked = !_value.WindowButtonsExcluded.Contains(program.Key, StringComparer.OrdinalIgnoreCase)
            };
            box.Click += (_, _) =>
            {
                var others = _value.WindowButtonsExcluded.Where(name => !StringComparer.OrdinalIgnoreCase.Equals(name, program.Key));
                Submit(_value with { WindowButtonsExcluded = (box.IsChecked == true ? others : others.Append(program.Key)).ToArray() });
            };
            rows.Children.Add(box);
        }
        if (rows.Children.Count == 0) Note(rows, "Offene Programme erscheinen hier, sobald die Knöpfe eingeschaltet sind.");
    }

    private void BuildTaskbar(Panel host)
    {
        var main = Card(host, null);
        Check(main, "Windows-Taskleiste durch das Dock ersetzen", s => s.ReplaceTaskbar && s.ShowDock,
            // The clock is the way to the notification center, so it comes along. It can be turned off below.
            (s, v) => (v ? WithDock(s, s.Customization.Dock with { ShowClock = true, ShowSystem = true }) : s)
                with { ReplaceTaskbar = v, ShowDock = v || s.ShowDock });
        _taskbarNote = Note(main, _taskbarStatus);
        AutomationProperties.SetLiveSetting(_taskbarNote, AutomationLiveSetting.Polite);
        LinkRow(main, "NexShell mit Windows starten", () => Reveal(SettingsArea.System, _startup ?? (FrameworkElement)GeneralPage));

        var place = Card(host, "Platz und Bildschirme");
        BuildTaskbarSpaceChoices(place);
        Check(place, "Dock automatisch ausblenden", s => s.DockAutoHide, (s, v) => s with { DockAutoHide = v });
        Check(place, "Dock auf jedem Bildschirm zeigen", s => s.DockOnAllDisplays, (s, v) => s with { DockOnAllDisplays = v });
        Check(place, "Jedes Dock zeigt nur Fenster seines Bildschirms", s => s.Customization.Dock.OwnWindowsOnly,
            (s, v) => WithDock(s, s.Customization.Dock with { OwnWindowsOnly = v }));

        var items = Card(host, "Elemente im Dock");
        Check(items, "Aufgabenansicht", s => s.Customization.Dock.ShowTaskView,
            (s, v) => WithDock(s, s.Customization.Dock with { ShowTaskView = v }));
        Check(items, "Ausgeblendete Symbole (Infobereich)", s => s.Customization.Dock.ShowTray,
            (s, v) => WithDock(s, s.Customization.Dock with { ShowTray = v }));
        Check(items, "USB-Geräte zum Auswerfen", s => s.Customization.Dock.ShowDevices,
            (s, v) => WithDock(s, s.Customization.Dock with { ShowDevices = v }));
        Check(items, "Netzwerk, Lautstärke und Akku", s => s.Customization.Dock.ShowSystem,
            (s, v) => WithDock(s, s.Customization.Dock with { ShowSystem = v }));
        Check(items, "Uhr und Datum anzeigen", s => s.Customization.Dock.ShowClock,
            (s, v) => WithDock(s, s.Customization.Dock with { ShowClock = v }));
        Check(items, "Sekunden in der Uhr", s => s.Customization.Dock.ShowSeconds,
            (s, v) => WithDock(s, s.Customization.Dock with { ShowSeconds = v }));
        Check(items, "Desktop anzeigen am Dock-Ende", s => s.Customization.Dock.ShowDesktop,
            (s, v) => WithDock(s, s.Customization.Dock with { ShowDesktop = v }));
        Check(items, "Hinweis, wenn eine App auf dich wartet", s => s.Customization.Dock.ShowAttention,
            (s, v) => WithDock(s, s.Customization.Dock with { ShowAttention = v }));
        Note(items, "Infobereich und USB-Geräte erscheinen nur, solange sie gebraucht werden.");

        var windows = Card(host, "Windows-Taskleiste");
        LinkRow(windows, "Windows-Taskleisteneinstellungen öffnen", () =>
        {
            try { ShellApps.OpenSetting(SystemPage.Taskbar); }
            catch (System.ComponentModel.Win32Exception) { Report(Ui.Text("Die Windows-Einstellungen konnten nicht geöffnet werden.")); }
        });
        Pick(windows, "Ohne Ersatz", Choices((TaskbarMode.Coexist, "Windows-Taskleiste beibehalten"),
            (TaskbarMode.WindowsAutoHide, "Mit Windows-Auto-Hide abstimmen")),
            s => s.TaskbarIntegration, (s, v) => s with { TaskbarIntegration = v });
        _taskbarRecovery = ActionButton(windows, "Windows-Taskleiste wiederherstellen", () => TaskbarRestore?.Invoke());
        Note(windows, "Zurück geht es auch per Rechtsklick auf das Dock oder jederzeit mit Strg + Alt + Umschalt + F12.");
    }

    private void SurfaceColors(Panel rows, Func<AppSettings, SurfaceStyle> read, Func<AppSettings, SurfaceStyle, AppSettings> write)
    {
        ColorBox(rows, "Hintergrundfarbe", s => read(s).Background, (s, v) => write(s, read(s) with { Background = v }), optional: true);
        ColorBox(rows, "Rahmenfarbe", s => read(s).Border, (s, v) => write(s, read(s) with { Border = v }), optional: true);
        Number(rows, "Deckkraft", 78, 100, 1, " %", s => read(s).Opacity, (s, v) => write(s, read(s) with { Opacity = v }));
    }

    private void BuildTaskbarSpaceChoices(Panel host)
    {
        var block = new StackPanel { Margin = new Thickness(14, 11, 14, 12) };
        block.Children.Add(new SoftText { Text = Ui.Text("Maximierte Fenster"), TextWrapping = TextWrapping.Wrap });
        var choices = new UniformGrid { Columns = 2, Margin = new Thickness(-5, 7, -5, 0) };
        block.Children.Add(choices);
        host.Children.Add(block);
        var group = Guid.NewGuid().ToString();
        foreach (bool reserve in new[] { true, false })
        {
            var title = Ui.Text(reserve ? "Platz reservieren" : "Über Anwendungen schweben");
            var scene = Scene(84);
            var application = new Border { Margin = new Thickness(14, 9, 14, reserve ? 24 : 0),
                CornerRadius = reserve ? new CornerRadius(5) : new CornerRadius(5, 5, 0, 0) };
            application.SetResourceReference(Border.BackgroundProperty, "SettingsField");
            scene.Children.Add(application);
            var dock = new Border { Width = 92, Height = 14, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 5) };
            Paint(dock, _ => new SurfaceStyle { Radius = 7, Shadow = 0 });
            scene.Children.Add(dock);
            var option = new RadioButton { Content = title, GroupName = group, Tag = scene, Margin = new Thickness(0, 0, 0, 2) };
            AutomationProperties.SetName(option, title);
            option.Checked += (_, _) => { if (!_refreshing) Submit(_value with { ReserveReplacementDockSpace = reserve }); };
            _readers.Add(settings => option.IsChecked = settings.ReserveReplacementDockSpace == reserve);
            choices.Children.Add(option);
        }
        Note(host, "Gilt, solange das Dock die Taskleiste ersetzt.");
    }

    private void BuildDisplays()
    {
        var panel = Card(Host(DisplayTargetsHost), null,
            "Bei einem getrennten Bildschirm verwendet NexShell den primären Bildschirm.");
        const double mapWidth = 520, mapHeight = 190;
        var map = new Canvas();
        panel.Children.Add(new Viewbox { Child = map, StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(14, 16, 14, 16) });
        var extra = new SettingsRows();
        var all = new CheckBox { Content = Ui.Text("Dock auf allen Bildschirmen anzeigen") };
        all.Checked += (_, _) => { if (!_refreshing) Submit(_value with { DockOnAllDisplays = true }); };
        all.Unchecked += (_, _) => { if (!_refreshing) Submit(_value with { DockOnAllDisplays = false }); };
        _islandMonitorPicker = Target(panel, "Ziel für Dynamic Island", s => s.NotchMonitorId, (s, v) => s with { NotchMonitorId = v });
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
            double scale = Math.Min(mapWidth / Math.Max(1, right - left), mapHeight / Math.Max(1, bottom - top));
            map.Width = (right - left) * scale;
            map.Height = (bottom - top) * scale;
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
                var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
                label.Children.Add(Caption(display.Name.Split('·')[0].Trim(), 13, FontWeights.SemiBold));
                if (display.Primary) label.Children.Add(Caption(Ui.Text("Hauptbildschirm"), 12, FontWeights.Normal));
                if (hasIsland) body.Children.Add(Marker(VerticalAlignment.Top, .17));
                if (hasDock) body.Children.Add(Marker(VerticalAlignment.Bottom, .36));
                body.Children.Add(label);
                double width = Math.Max(8, rect.Width * scale - 6), height = Math.Max(8, rect.Height * scale - 6);
                var shade = new Border { CornerRadius = new CornerRadius(10), Child = body };
                shade.SetResourceReference(Border.BackgroundProperty, "SettingsStageShade");
                var tile = new Border { Width = width, Height = height, CornerRadius = new CornerRadius(10), ToolTip = description, Child = shade };
                tile.SetResourceReference(Border.BackgroundProperty, "SettingsWallpaper");
                AutomationProperties.SetName(tile, description);
                Canvas.SetLeft(tile, 3 + (rect.X - left) * scale);
                Canvas.SetTop(tile, 3 + (rect.Y - top) * scale);
                map.Children.Add(tile);

                Border Marker(VerticalAlignment edge, double share)
                {
                    var marker = new Border { Width = Math.Max(20, rect.Width * scale * share), Height = edge == VerticalAlignment.Top ? 9 : 12,
                        Margin = new Thickness(0, 6, 0, 6), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = edge };
                    var surface = edge == VerticalAlignment.Top ? settings.Customization.Notch.EffectiveSurface : settings.Customization.Dock.Surface;
                    new OverlayChrome().Apply(marker, surface with { Radius = 5, Shadow = 0 }, GlassDensity.Compact);
                    return marker;
                }
            }
        });

        // White on the drawn scene, with a soft shadow so that it holds over the bright horizon.
        static TextBlock Caption(string text, double size, FontWeight weight) => new SoftText()
        {
            Text = text, FontSize = size, FontWeight = weight, Foreground = SystemParameters.HighContrast ? SystemColors.WindowTextBrush : Brushes.White,
            TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis,
            Effect = SystemParameters.HighContrast ? null : new DropShadowEffect { BlurRadius = 5, ShadowDepth = 0, Opacity = .75 }
        };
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
        var pane = Card(Host(ShortcutsHost), null,
            "Feld fokussieren und Strg oder Alt mit Buchstabe, Zahl oder F1–F11 drücken. Entf löst die Belegung.");
        Check(pane, "Globale Tastenkürzel aktivieren", s => s.GlobalShortcuts, (s, v) => s with { GlobalShortcuts = v });
        foreach (var action in Enum.GetValues<ShortcutAction>())
        {
            var box = Input(Ui.Text(ActionLabel(action)));
            box.IsReadOnly = true;
            box.Width = 240;
            box.TextAlignment = TextAlignment.Center;
            _shortcutFields.Add(action, (SettingRow(pane, ActionLabel(action), box), box));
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
        ActionButton(pane, "Tastenkürzel erneut registrieren", () => RetryShortcuts?.Invoke());
        ActionButton(pane, "Standard-Tastenkürzel wiederherstellen", () => Submit(_value with { Shortcuts = Shortcut.Defaults() }));
    }

    private static string ActionLabel(ShortcutAction action) => action switch
    {
        ShortcutAction.Notch => "Island öffnen oder schließen", ShortcutAction.Dock => "Dock anzeigen oder ausblenden",
        ShortcutAction.Search => "App-Suche öffnen", ShortcutAction.Settings => "Einstellungen öffnen",
        ShortcutAction.PlayPause => "Wiedergabe umschalten", ShortcutAction.Next => "Nächster Titel",
        ShortcutAction.Previous => "Vorheriger Titel", ShortcutAction.Shelf => "Dateiablage öffnen",
        ShortcutAction.Clipboard => "Zwischenablageverlauf öffnen", ShortcutAction.Notes => "Notizen öffnen",
        ShortcutAction.NewNote => "Neue Notiz", ShortcutAction.Tasks => "Aufgaben öffnen",
        ShortcutAction.Widgets => "Widgets öffnen", ShortcutAction.WidgetCalendar => "Kalender öffnen",
        ShortcutAction.WidgetFocus => "Fokus-Timer öffnen", ShortcutAction.ToggleFocus => "Fokus umschalten",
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
        var capture = Card(root, "Aktuelle Gestaltung", "Profile speichern Gestaltung und Verhalten. Pins, Bildschirm-IDs und Tastenkürzel bleiben privat.");
        var name = Input(Ui.Text("Profilname"));
        name.MaxLength = 48;
        SettingRow(capture, "Profilname", name);
        ActionButton(capture, "Aktuelle Gestaltung speichern", () => SaveProfile(AppearanceProfile.Capture(name.Text, _value)));

        var profiles = Card(root, "Gespeicherte Profile");
        var selection = ChoiceBox("Gespeicherte Profile");
        SoftText.SetMember(selection, nameof(AppearanceProfile.Name));
        selection.Tag = Ui.Text("Keine Profile gespeichert");
        SettingRow(profiles, "Profil", selection);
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
        var remove = ActionButton(profiles, "Profil entfernen", () =>
        {
            if (selection.SelectedItem is AppearanceProfile profile)
                Submit(_value with { Profiles = _value.Profiles.Where(item => item != profile).ToArray() });
        }, "SettingsDestructive");
        ActionButton(profiles, "Profil importieren", ImportProfile);
        var export = ActionButton(profiles, "Profil exportieren", () =>
        {
            if (selection.SelectedItem is AppearanceProfile profile)
                ExportProfile(profile);
        });
        var apply = ActionButton(profiles, "Profil anwenden", () =>
        {
            if (selection.SelectedItem is AppearanceProfile profile)
                Submit(profile.Apply(_value));
        }, "SettingsPrimary");
        void SetSelection() => apply.IsEnabled = export.IsEnabled = remove.IsEnabled = selection.SelectedItem is not null;
        selection.SelectionChanged += (_, _) => SetSelection();
        SetSelection();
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
        Pick(Card(root, "Sprache"), "Oberflächensprache", Choices((UiLanguage.System, "Windows übernehmen"), (UiLanguage.German, "Deutsch"), (UiLanguage.English, "Englisch")),
            s => s.Customization.Language, (s, v) => WithVisual(s, s.Customization with { Language = v }));
        SettingRow(Card(root, null), "NexShell", Pill("NexShell beenden", () => ExitRequested?.Invoke()));
        BuildRelease(Host(ReleaseHost));
        var support = Host(DiagnosticsHost);
        LinkRow(Card(support, "Wiederherstellung"), "Rückweg zur Windows-Taskleiste öffnen", OpenTaskbarRecovery);
        var diagnostics = Card(support, "Diagnose");
        var info = Note(diagnostics, "");
        _readers.Add(_ => info.Text = Ui.Format("NexShell {0} · Windows-Build {1} · .NET {2} · Bildschirme: {3}",
            typeof(App).Assembly.GetName().Version?.ToString(3), Environment.OSVersion.Version.Build,
            Environment.Version, _availableTargets.Length));
        ActionButton(diagnostics, "Log-Verzeichnis öffnen", () => OpenLogs?.Invoke());
        ActionButton(diagnostics, "Diagnosebericht exportieren", ExportDiagnostics);
        SettingRow(Card(support, "Zurücksetzen"), "Einstellungen, Pins und Profile", Pill("Alle Einstellungen zurücksetzen", () =>
        {
            if (MessageBox.Show(this, Ui.Text("Alle Einstellungen, Pins und gespeicherten Profile zurücksetzen?"), "NexShell",
                                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                ResetAll?.Invoke();
        }, "SettingsDestructive"));
        var signature = new DockPanel { Margin = new Thickness(14, 12, 14, 12) };
        var emblem = new Image { Source = Brand.WindowIcon(), Width = 36, Height = 36, Margin = new Thickness(0, 0, 12, 0) };
        DockPanel.SetDock(emblem, Dock.Left);
        signature.Children.Add(emblem);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(new SoftText { Text = $"NexShell {typeof(App).Assembly.GetName().Version?.ToString(3)}" });
        words.Children.Add(new SettingsNote { Text = "PhanDev Studios", Margin = new Thickness(0, 1, 0, 0) });
        signature.Children.Add(words);
        Card(support, "Über NexShell").Children.Add(signature);
    }

    private void Search_Settings(object sender, RoutedEventArgs e) => ApplySettingsSearch();

    private void ApplySettingsSearch() => FindSettings();

    private static AppSettings WithVisual(AppSettings settings, Customization value) => settings with { Customization = value };
    private static AppSettings WithNotch(AppSettings settings, NotchLayout value) =>
        WithVisual(settings, settings.Customization with { Notch = value });
    private static AppSettings WithDock(AppSettings settings, DockLayout value) =>
        WithVisual(settings, settings.Customization with { Dock = value });

    private static SettingsRows Disclosure(Panel rows, string label)
    {
        var items = new SettingsRows();
        var group = new Expander { Header = Ui.Text(label), Content = items };
        group.SetResourceReference(StyleProperty, "SettingsDisclosure");
        rows.Children.Add(group);
        return items;
    }

    // A place for whole sections, or with Rows for further rows inside a section written in XAML.
    private static StackPanel Host(ContentControl control)
    {
        var panel = new StackPanel();
        control.Content = panel;
        return panel;
    }

    private static SettingsRows Rows(ContentControl control)
    {
        var rows = new SettingsRows();
        control.Content = rows;
        return rows;
    }

    // Without a title when the page or tab above already names the section.
    private static SettingsRows Card(Panel parent, string? title, string? note = null)
    {
        var rows = new SettingsRows();
        parent.Children.Add(new SettingsSection
        {
            Header = title is null ? null : Ui.Text(title), Note = note is null ? null : Ui.Text(note), Content = rows
        });
        return rows;
    }

    private static SettingsNote Note(Panel panel, string text)
    {
        var note = new SettingsNote { Text = Ui.Text(text) };
        panel.Children.Add(note);
        return note;
    }

    private static SettingsRow SettingRow(Panel panel, string title, FrameworkElement control)
    {
        var row = new SettingsRow { Label = Ui.Text(title), Content = control };
        panel.Children.Add(row);
        return row;
    }

    private void BuildMonitorLinks()
    {
        LinkRow(Host(IslandMonitorLink), "Bildschirm der Island wählen",
            () => Reveal(SettingsArea.Displays, _islandMonitorPicker ?? (FrameworkElement)DisplayPage));
        LinkRow(Host(DockMonitorLink), "Bildschirm des Docks wählen",
            () => Reveal(SettingsArea.Displays, _dockMonitorPicker ?? (FrameworkElement)DisplayPage));
    }

    private void OpenTaskbarRecovery() => Reveal(SettingsArea.Dock, _taskbarRecovery ?? (FrameworkElement)DockTaskbar);

    private static ComboBox ChoiceBox(string title)
    {
        var box = new ComboBox { Tag = Ui.Text("Auswählen") };
        SoftText.SetMember(box, "Label");
        AutomationProperties.SetName(box, Ui.Text(title));
        return box;
    }

    private static TextBox Input(string title)
    {
        var box = new TextBox { Width = 240 };
        AutomationProperties.SetName(box, title);
        return box;
    }

    private static Button Pill(string title, Action run, string? style = null)
    {
        var button = new Button { Content = Ui.Text(title) };
        if (style is not null) button.SetResourceReference(StyleProperty, style);
        AutomationProperties.SetName(button, Ui.Text(title));
        button.Click += (_, _) => run();
        return button;
    }

    // Consecutive actions share one row at the trailing edge. The most important one is added last.
    private static Button ActionButton(Panel panel, string title, Action run, string? style = null)
    {
        if (panel.Children.Count == 0 || panel.Children[^1] is not WrapPanel strip)
        {
            strip = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(6, 0, 14, 0) };
            panel.Children.Add(strip);
        }
        var button = Pill(title, run, style);
        button.Margin = new Thickness(8, 6, 0, 6);
        strip.Children.Add(button);
        return button;
    }

    // A row that leads somewhere else. Returns the quiet value in front of the arrow.
    private static TextBlock LinkRow(Panel panel, string title, Action run, string? glyph = null)
    {
        var content = new DockPanel();
        if (glyph is not null)
        {
            var icon = InterfaceIcon.Create(glyph, 14);
            var tile = new Border { Child = icon, Width = 28, Height = 28, CornerRadius = new CornerRadius(9), Margin = new Thickness(0, 0, 12, 0) };
            tile.SetResourceReference(Border.BackgroundProperty, "SettingsTile");
            content.Children.Add(tile);
        }
        var value = new SoftText { VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right, Margin = new Thickness(12, 0, 0, 0) };
        value.SetResourceReference(ForegroundProperty, "Muted");
        DockPanel.SetDock(value, Dock.Right);
        content.Children.Add(value);
        content.Children.Add(new SoftText { Text = Ui.Text(title), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
        panel.Children.Add(RowButton(Ui.Text(title), content, run));
        return value;
    }

    private static Button RowButton(string accessibleName, object content, Action run)
    {
        var button = new Button { Content = content };
        button.SetResourceReference(StyleProperty, "SettingsRowButton");
        AutomationProperties.SetName(button, accessibleName);
        button.Click += (_, _) => run();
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
            if (_refreshing) return;
            Submit(write(_value, box.IsChecked == true));
            // A change that was not accepted must not stay visible.
            if (box.IsChecked == read(_value)) return;
            _refreshing = true;
            try { box.IsChecked = read(_value); }
            finally { _refreshing = false; }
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
            LargeChange = step * 3 };
        AutomationProperties.SetName(slider, Ui.Text(title));
        var display = new SoftText();
        display.SetResourceReference(StyleProperty, "SettingsValue");
        display.Margin = new Thickness(12, 0, 0, 0);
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
        box.Width = 120;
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
