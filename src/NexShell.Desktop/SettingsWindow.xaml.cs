using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

public partial class SettingsWindow : Window
{
    private sealed record Choice<T>(T Value, string Label)
    {
        public override string ToString() => Label;
    }

    private sealed record Pin(string Path, string Name)
    {
        public override string ToString() => Name;
    }
    private AppSettings _value = new();
    private IReadOnlyList<Display>? _displays;
    private InstalledApp[]? _catalog;
    private bool _refreshing = true;
    private bool _darkCaption;
    private readonly bool _preview;

    internal event Action<AppSettings>? Changed;
    internal event Action? ToggleNotch;
    internal event Action<MediaAction>? MediaControl;
    internal event Action? NextMediaSource;
    internal event Action<string>? OpenProgram;
    internal event Action? OpenLibrary;
    internal event Action? ClearLauncherLearning;
    internal void ShowLauncherPreferences()
    {
        Reveal(SettingsArea.Dock, LauncherPreferencesHost);
    }
    private ComboBox? _modeChooser;
    internal void ShowMode(Guid id)
    {
        Reveal(SettingsArea.Activities, ModesProfiles);
        if (_modeChooser is { ItemsSource: IEnumerable<Choice<Guid>> choices } chooser) chooser.SelectedItem = choices.FirstOrDefault(item => item.Value == id);
    }
    internal event Action? ExitRequested;

    public SettingsWindow(bool preview = false)
    {
        _preview = preview;
        InitializeComponent();
        Icon = Brand.WindowIcon();
        InterfaceIcon.Set(NotchPrevious, "IconPrevious", 12);
        InterfaceIcon.Set(NotchPlayPause, "IconPlay", 12);
        InterfaceIcon.Set(NotchNext, "IconNext", 12);
        foreach (var key in new[] { NotchPrevious, NotchPlayPause, NotchNext }) InterfaceIcon.Fill(key);
        PrepareSettingsPages();
        VersionLabel.Text = $"NexShell {typeof(App).Assembly.GetName().Version?.ToString(3)}";
        Closed += (_, _) =>
        {
            _checkingRelease?.Cancel();
            _downloadingRelease?.Cancel();
        };
        Navigation.SelectedIndex = 0;
        UpdatePinButtons();
        _refreshing = false;
    }

    private void SettingsSwitchState(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox check || check.Template?.FindName("SettingsThumb", check) is not FrameworkElement
            { RenderTransform: TranslateTransform thumb } element)
            return;

        // WPF can share and freeze transforms declared in a control template.
        if (thumb.IsFrozen)
        {
            thumb = thumb.CloneCurrentValue();
            element.RenderTransform = thumb;
        }

        double target = check.IsChecked switch { true => 18, null => 9, _ => 0 };
        double previous = thumb.X;
        thumb.BeginAnimation(TranslateTransform.XProperty, null);
        thumb.X = target;
        if (e.RoutedEvent != LoadedEvent && !_refreshing && check != ReduceMotion && Theme.Animate(_value))
            thumb.BeginAnimation(TranslateTransform.XProperty, Motion.Curve(previous, target, Theme.Motion(_value, 135)));
    }

    private readonly OverlayChrome _sampleChrome = new();
    private readonly OverlayChrome _dockSampleChrome = new();

    private void SettingsButtonPress(object sender, MouseButtonEventArgs e) => SettingsButtonMotion(sender, e);

    private void SettingsButtonMotion(object sender, MouseEventArgs e)
    {
        if (sender is Button button && Theme.Animate(_value) &&
            button.Template?.FindName("Pill", button) is FrameworkElement pill)
            pill.BeginAnimation(OpacityProperty, new DoubleAnimation(e is MouseButtonEventArgs ? .70 : .84, 1,
                TimeSpan.FromMilliseconds(Theme.Motion(_value, 120))) { FillBehavior = FillBehavior.Stop });
    }

    private void Welcome_Click(object sender, RoutedEventArgs e) => Submit(_value with { WelcomeDismissed = true });

    internal void Update(AppSettings settings, IReadOnlyList<Display> displays, Display? active, Display? dock, bool dark,
        InstalledApp[] catalog)
    {
        _refreshing = true;
        try
        {
            RefreshLanguage();
            Welcome.Visibility = settings.WelcomeDismissed ? Visibility.Collapsed : Visibility.Visible;
            NotchEnabled.IsChecked = settings.ShowNotch;
            NotchPreview.IsEnabled = settings.ShowNotch && active is not null;
            DockEnabled.IsChecked = settings.ShowDock;
            ReduceMotion.IsChecked = settings.ReduceMotion || !settings.Customization.Animations;
            NotchScale.Value = settings.NotchScale;
            IslandSampleScale.ScaleX = IslandSampleScale.ScaleY = settings.NotchScale / 100d;
            _sampleChrome.Apply(IslandMaterialSample, settings.Customization.Notch.EffectiveSurface, GlassDensity.Compact);
            UpdateIslandSizePresets(settings.NotchScale);
            NotchMedia.IsChecked = !settings.NotchMedia ? false :
                settings.NotchAutomaticMedia && settings.NotchCompactMedia ? true : null;
            RoutineNotices.IsChecked = Mixed(settings.NotchVolume, settings.NotchBrightness, settings.NotchBluetooth);
            NotchBattery.IsChecked = settings.NotchBattery;
            NotchDownloads.IsChecked = settings.NotchDownloads;
            NotchAutoCollapse.IsChecked = settings.NotchAutoCollapse;
            NotchOpenOnHover.IsChecked = settings.NotchOpenOnHover;
            NotchHideFullscreen.IsChecked = settings.NotchHideFullscreen;
            DockScale.Value = settings.DockScale;
            DockSampleScale.ScaleX = DockSampleScale.ScaleY = settings.DockScale / 100d;
            _dockSampleChrome.Apply(DockMaterialSample, settings.Customization.Dock.Surface);
            AutoHide.IsChecked = settings.DockAutoHide;
            HideFullscreen.IsChecked = settings.DockHideInFullscreen;
            ShowPreviews.IsChecked = settings.DockPreviews;
            ThemePicker.SelectedValue = settings.Theme;
            AccentPicker.SelectedValue = settings.Accent;
            bool missing = settings.MonitorId is not null && !displays.Any(display => display.Id == settings.MonitorId);
            if (!ReferenceEquals(displays, _displays) || _value.MonitorId != settings.MonitorId)
            {
                var options = new List<Choice<string?>> { new(null, Ui.Text("Primärbildschirm (automatisch)")) };
                options.AddRange(displays.Select(display => new Choice<string?>(display.Id, display.Name)));
                if (missing)
                    options.Add(new(settings.MonitorId, Ui.Text("Gespeicherter Bildschirm (getrennt)")));
                DisplayPicker.ItemsSource = options;
                DisplayPicker.SelectedItem = options.First(choice => choice.Value == settings.MonitorId);
                _displays = displays;
            }
            bool missingTarget = new[] { settings.NotchMonitorId ?? settings.MonitorId, settings.DockMonitorId ?? settings.MonitorId }
                .Any(id => id is not (null or OverlayPlacement.PrimaryMonitor) && !displays.Any(display => display.Id == id));
            DisplayRow.Hint = Ui.Format(missingTarget
                ? "Der gewählte Bildschirm ist getrennt. Aktuell: {0}." : "Aktuell: {0}.",
                string.Join(" / ", new[] { active?.Name, dock?.Name }.OfType<string>().Distinct()));

            if (!ReferenceEquals(catalog, _catalog) || !_value.Pins.SequenceEqual(settings.Pins, StringComparer.OrdinalIgnoreCase))
            {
                var selected = Pins.SelectedItem as Pin;
                var names = catalog.ToDictionary(app => app.Key, app => app.Name, StringComparer.OrdinalIgnoreCase);
                var entries = settings.Pins.Select(pin => new Pin(pin, names.GetValueOrDefault(pin) ?? DockModel.Label(pin))).ToArray();
                Pins.ItemsSource = entries;
                Pins.SelectedItem = entries.FirstOrDefault(pin => pin.Path == selected?.Path);
                _catalog = catalog;
            }
            _value = settings;
            UpdateCustomization(settings, displays);
            RefreshOverview(settings, active, dock);
            _darkCaption = dark;
            ApplyMaterial();
            UpdatePinButtons();
        }
        finally { _refreshing = false; }
    }

    internal void Report(string? message)
    {
        StatusText.Text = message;
        Status.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Navigation_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (PageScroll is null || !ReferenceEquals(e.Source, Navigation))
            return;
        ClearSettingsLocation();
        if (SearchPage.IsVisible && Navigation.SelectedIndex >= 0)
        {
            _clearingSearch = true;
            SettingsSearch.Clear();
            _clearingSearch = false;
        }
        var pages = SettingsPages();
        int previous = Array.FindIndex(pages, page => page.Visibility == Visibility.Visible);
        SearchPage.Visibility = Visibility.Collapsed;
        for (int i = 0; i < pages.Length; i++)
            pages[i].Visibility = i == Navigation.SelectedIndex ? Visibility.Visible : Visibility.Collapsed;
        ShowSettingsHeader(pages.ElementAtOrDefault(Navigation.SelectedIndex));
        PageScroll.ScrollToTop();
        if (Navigation.SelectedIndex >= 0) Slide(Navigation.SelectedIndex - previous, vertical: true);
    }

    // New content arrives from the side the selection moved to.
    private void Slide(int direction, bool vertical)
    {
        if (!IsLoaded || direction == 0 || !Theme.Animate(_value)) return;
        var shift = new TranslateTransform();
        SettingsPageBody.RenderTransform = shift;
        double duration = Theme.Motion(_value, 190);
        shift.BeginAnimation(vertical ? TranslateTransform.YProperty : TranslateTransform.XProperty,
            Motion.Curve(Math.Sign(direction) * 12, 0, duration));
        SettingsPageBody.BeginAnimation(OpacityProperty, Motion.Curve(0, 1, duration));
    }

    private void Submit(AppSettings settings)
    {
        if (!_refreshing && settings != _value)
            Changed?.Invoke(settings);
    }

    private void Visibility_Changed(object sender, RoutedEventArgs e)
    {
        if (!_refreshing)
            Submit(_value with { ShowNotch = NotchEnabled.IsChecked == true, ShowDock = DockEnabled.IsChecked == true });
    }

    private void Motion_Changed(object sender, RoutedEventArgs e) =>
        // One switch for one question. The older second value follows it, so nothing stays off out of sight.
        Submit(_value with { ReduceMotion = ReduceMotion.IsChecked == true, Customization = _value.Customization with { Animations = ReduceMotion.IsChecked != true } });

    private void DockBehavior_Changed(object sender, RoutedEventArgs e)
    {
        if (!_refreshing)
            Submit(_value with
            {
                DockAutoHide = AutoHide.IsChecked == true,
                DockHideInFullscreen = HideFullscreen.IsChecked == true,
                DockPreviews = ShowPreviews.IsChecked == true
            });
    }

    private void OpenLibrary_Click(object sender, RoutedEventArgs e) => OpenLibrary?.Invoke();

    internal void UpdateMediaControls(MediaItem? media, int sources)
    {
        MediaControlRow.Label = media?.Title ?? Ui.Text(media is null ? "Keine Mediensitzung" : "Unbekannter Titel");
        NotchPrevious.IsEnabled = media?.Controls.HasFlag(MediaControls.Previous) == true;
        NotchNext.IsEnabled = media?.Controls.HasFlag(MediaControls.Next) == true;
        NotchPlayPause.IsEnabled = media?.CanToggle == true;
        bool playing = media?.Status == Playback.Playing;
        string toggle = Ui.Text(playing ? "Wiedergabe pausieren" : "Wiedergabe starten");
        InterfaceIcon.Set(NotchPlayPause, playing ? "IconPause" : "IconPlay", 12);
        AutomationProperties.SetName(NotchPlayPause, toggle);
        NotchPlayPause.ToolTip = toggle;
        NotchCycle.IsEnabled = sources > 1;
    }

    private void MediaControlClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string value } && Enum.TryParse<MediaAction>(value, out var action))
            MediaControl?.Invoke(action);
    }

    private void CycleMediaClicked(object sender, RoutedEventArgs e) => NextMediaSource?.Invoke();

    private void NotchOptionsChanged(object sender, RoutedEventArgs e)
    {
        if (_refreshing)
            return;
        if (ReferenceEquals(sender, NotchMedia))
        {
            bool enabled = NotchMedia.IsChecked == true;
            Submit(_value with { NotchMedia = enabled, NotchAutomaticMedia = enabled, NotchCompactMedia = enabled });
            return;
        }
        if (ReferenceEquals(sender, RoutineNotices))
        {
            bool enabled = RoutineNotices.IsChecked == true;
            Submit(_value with { NotchVolume = enabled, NotchBrightness = enabled, NotchBluetooth = enabled });
            return;
        }
        Submit(_value with
        {
            NotchBattery = NotchBattery.IsChecked == true,
            NotchDownloads = NotchDownloads.IsChecked == true,
            NotchAutoCollapse = NotchAutoCollapse.IsChecked == true,
            NotchOpenOnHover = NotchOpenOnHover.IsChecked == true,
            NotchHideFullscreen = NotchHideFullscreen.IsChecked == true
        });
    }

    private static bool? Mixed(bool first, bool second, bool third) =>
        first == second && second == third ? first : null;

    private void Scale_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_refreshing)
            return;
        Submit(_value with { NotchScale = (int)NotchScale.Value, DockScale = (int)DockScale.Value });
    }

    private void IslandSizePreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string value } && int.TryParse(value, out var scale))
            NotchScale.Value = scale;
    }

    private void UpdateIslandSizePresets(int scale)
    {
        SetPreset(IslandCompactPreset, scale == 85);
        SetPreset(IslandStandardPreset, scale == 100);
        SetPreset(IslandLargePreset, scale == 120);

        static void SetPreset(Button button, bool selected)
        {
            button.SetResourceReference(Control.ForegroundProperty, selected ? "SettingsSegmentText" : "Muted");
            if (selected) button.SetResourceReference(BackgroundProperty, "SettingsSegment");
            else button.Background = System.Windows.Media.Brushes.Transparent;
            AutomationProperties.SetItemStatus(button, selected ? Ui.Text("aktiv") : "");
        }
    }

    private void Theme_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ThemePicker.SelectedValue is AppearanceMode value)
            Submit(_value with { Theme = value });
    }

    private void Accent_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (AccentPicker.SelectedValue is AccentTone value)
            Submit(_value with { Accent = value, Customization = _value.Customization with { AccentSource = AccentSource.Palette } });
    }

    private void Display_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (DisplayPicker.SelectedItem is Choice<string?> choice)
            Submit(_value with { MonitorId = choice.Value });
    }

    private void ToggleNotch_Click(object sender, RoutedEventArgs e) => ToggleNotch?.Invoke();
    private void Pins_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdatePinButtons();
    private void Pins_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(Pins, source) is ListBoxItem { DataContext: Pin pin })
            OpenProgram?.Invoke(pin.Path);
    }

    private void UpdatePinButtons()
    {
        int index = Pins.SelectedIndex;
        int count = Pins.Items.Count;
        NoPins.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Pins.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        AddPin.IsEnabled = count < AppSettings.MaxPins;
        LaunchPin.IsEnabled = RemovePin.IsEnabled = index >= 0;
        MoveUp.IsEnabled = index > 0;
        MoveDown.IsEnabled = index >= 0 && index < count - 1;
    }

    private void AddPin_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Title = Ui.Text("Lokale Desktop-App auswählen"),
            Filter = Ui.Text("Windows-Programme (*.exe)") + "|*.exe",
            CheckFileExists = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
        };
        if (picker.ShowDialog(this) != true)
            return;

        var path = picker.FileName;
        if (!LocalProgram.IsAvailable(path))
        {
            Report(Ui.Text("Wähle eine vorhandene EXE-Datei auf einem lokalen Laufwerk."));
            return;
        }
        if (_value.Pins.Contains(path, StringComparer.OrdinalIgnoreCase)
            || StringComparer.OrdinalIgnoreCase.Equals(path, LocalProgram.Explorer))
        {
            Report(Ui.Text("Diese App ist bereits im Dock."));
            return;
        }
        Submit(_value with { Pins = [.. _value.Pins, path] });
        Pins.SelectedIndex = Pins.Items.Count - 1;
    }

    private void LaunchPin_Click(object sender, RoutedEventArgs e)
    {
        if (Pins.SelectedItem is Pin pin)
            OpenProgram?.Invoke(pin.Path);
    }

    private void MoveUp_Click(object sender, RoutedEventArgs e) => MovePin(-1);
    private void MoveDown_Click(object sender, RoutedEventArgs e) => MovePin(1);

    private void MovePin(int step)
    {
        int index = Pins.SelectedIndex;
        int next = index + step;
        if (index < 0 || next < 0 || next >= _value.Pins.Length)
            return;
        var pins = (string[])_value.Pins.Clone();
        (pins[index], pins[next]) = (pins[next], pins[index]);
        Submit(_value with { Pins = pins });
    }

    private void RemovePin_Click(object sender, RoutedEventArgs e)
    {
        int index = Pins.SelectedIndex;
        if (index < 0)
            return;
        Submit(_value with { Pins = _value.Pins.Where((_, position) => position != index).ToArray() });
        Pins.SelectedIndex = Math.Min(index, Pins.Items.Count - 1);
    }
}
