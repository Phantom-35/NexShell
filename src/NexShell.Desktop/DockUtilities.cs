using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;
using Windows.Devices.Radios;
using Windows.Networking.Connectivity;
using Windows.System.Power;

namespace NexShell.Desktop;

internal sealed class DockUtilities : UserControl, IDisposable
{
    private enum Page { Home, Wifi, Bluetooth, Audio, Accessibility, Display, Energy, Airplane, NightLight, More }

    private readonly Display _display;
    private readonly Action<SystemPage> _openSystem;
    private readonly Action _openSettings;
    private readonly double _motion;
    private readonly DockPanel _frame = new() { LastChildFill = true };
    private readonly StackPanel _content = new();
    private readonly TextBlock _title = new() { FontSize = 17, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _notice = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
    private readonly CancellationTokenSource _lifetime = new();
    private readonly DispatcherTimer _brightnessDelay = new() { Interval = TimeSpan.FromMilliseconds(225) };
    private readonly Dictionary<RadioKind, Radio[]> _radios = [];
    private readonly Dictionary<RadioKind, Button> _radioButtons = [];
    private readonly Dictionary<RadioKind, ReportedSwitch> _radioSwitches = [];
    private readonly Button _back;
    private OutputAudio.Lease? _audio;
    private ConnectedBluetooth? _bluetooth;
    private Action? _audioRefresh;
    private EventHandler? _applyBrightness;
    private CancellationTokenSource? _page;
    private CancellationTokenSource? _wifiRequest;
    private StackPanel? _wirelessList;
    private bool _wifiDisclosed;
    private bool _changingRadio;
    private bool _disposed;

    public DockUtilities(Display display, OutputAudio outputAudio, Action<SystemPage> openSystem, Action openSettings, double motion)
    {
        _display = display;
        _openSystem = openSystem;
        _openSettings = openSettings;
        _motion = motion;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        ForegroundResource(_notice, "Muted");
        ForegroundResource(_title, "Text");

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        _back = Icon("Zurück", "IconBack", () => Show(Page.Home), 31);
        DockPanel.SetDock(_back, Dock.Left);
        header.Children.Add(_back);
        header.Children.Add(_title);
        DockPanel.SetDock(header, Dock.Top);
        _frame.Children.Add(header);

        var footer = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 6, 0, 0) };
        var settings = Icon("NexShell-Einstellungen", "IconSettings", _openSettings, 31);
        DockPanel.SetDock(settings, Dock.Right);
        footer.Children.Add(settings);
        if (SystemPower.Read() is { Percent: int level } battery)
        {
            var batteryLabel = new TextBlock { Text = Ui.Format(battery.Charging ? "{0} % · lädt" : "{0} %", level),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 9, 0) };
            ForegroundResource(batteryLabel, "Muted");
            AutomationProperties.SetName(batteryLabel, Ui.Text("Akku"));
            DockPanel.SetDock(batteryLabel, Dock.Right);
            footer.Children.Add(batteryLabel);
        }
        footer.Children.Add(_notice);
        DockPanel.SetDock(footer, Dock.Bottom);
        _frame.Children.Add(footer);

        _frame.Children.Add(new ScrollViewer
        {
            Content = _content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.VerticalOnly,
            ClipToBounds = true
        });
        Content = _frame;
        try { _audio = outputAudio.Attach(() => Post(() => RefreshAudio(true)), () => Post(() => RefreshAudio(false))); }
        catch (Exception ex) when (AccessError(ex) || ex is InvalidCastException) { }
        SystemParameters.StaticPropertyChanged += ParametersChanged;
        NetworkInformation.NetworkStatusChanged += NetworkChanged;
        Show(Page.Home);
        _ = ReadRadios(_lifetime.Token);
    }

    private void Show(Page page)
    {
        ClosePage();
        var request = new CancellationTokenSource();
        _page = request;
        var token = request.Token;
        _title.Text = Ui.Text(page switch
        {
            Page.Wifi => "WLAN", Page.Bluetooth => "Bluetooth", Page.Audio => "Audio-Ausgabe",
            Page.Accessibility => "Barrierefreiheit", Page.Display => "Anzeige",
            Page.Energy => "Energie", Page.Airplane => "Flugzeugmodus", Page.NightLight => "Nachtmodus",
            Page.More => "Weitere Systemaktionen", _ => "Schnellsteuerung"
        });
        _back.Visibility = page == Page.Home ? Visibility.Collapsed : Visibility.Visible;
        _content.Children.Clear();
        if (page != Page.Home) _content.Children.Add(Divider());
        Message("");
        switch (page)
        {
            case Page.Home: Home(token); break;
            case Page.Wifi: Wifi(); break;
            case Page.Bluetooth: Bluetooth(token); break;
            case Page.Audio: AudioDetails(); break;
            case Page.Accessibility: Accessibility(); break;
            case Page.Display: _ = Brightness(token, details: true); break;
            case Page.Energy: Energy(); break;
            case Page.Airplane: SystemDetail("Flugzeugmodus wird in Windows gesteuert.", "Windows-Flugzeugmodus", SystemPage.Airplane); break;
            case Page.NightLight: SystemDetail("Nachtmodus wird in Windows gesteuert.", "Windows-Nachtmodus", SystemPage.NightLight); break;
            case Page.More: More(); break;
        }
        PaintRadios();
        _content.BeginAnimation(OpacityProperty, null);
        if (_motion > 0)
            _content.BeginAnimation(OpacityProperty, Motion.Curve(.85, 1, _motion));
    }

    private void Home(CancellationToken token)
    {
        var grid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 4) };
        grid.Children.Add(Tile("WLAN", "IconWifi", Page.Wifi, RadioKind.WiFi));
        grid.Children.Add(Tile("Bluetooth", "IconBluetooth", Page.Bluetooth, RadioKind.Bluetooth));
        grid.Children.Add(Tile("Flugzeugmodus", "IconPlane", Page.Airplane));
        grid.Children.Add(Tile("Energie", "IconBattery", Page.Energy));
        grid.Children.Add(Tile("Barrierefreiheit", "IconAccessibility", Page.Accessibility));
        grid.Children.Add(Tile("Nachtmodus", "IconFocus", Page.NightLight));
        grid.Children.Add(Tile("Anzeige", "IconDisplay", Page.Display));
        grid.Children.Add(Tile("Audio-Ausgabe", "IconVolume", Page.Audio));
        grid.Children.Add(Tile("Weitere Systemaktionen", "IconMore", Page.More));
        _content.Children.Add(grid);
        _content.Children.Add(Divider());
        Volume();
        _ = Brightness(token, details: false);
    }

    private FrameworkElement Tile(string label, string icon, Page destination, RadioKind? radio = null)
    {
        var tile = new StackPanel { Margin = new Thickness(3, 0, 3, 8) };
        var shell = new Border { CornerRadius = new CornerRadius(8), Height = 37, BorderThickness = new Thickness(1) };
        shell.SetResourceReference(Border.BackgroundProperty, "ControlTile");
        shell.SetResourceReference(Border.BorderBrushProperty, "Outline");
        var buttons = new DockPanel();
        shell.Child = buttons;
        if (radio is { } kind)
        {
            var detail = Icon(Ui.Format("{0} · Details", Ui.Text(label)), "IconRight", () => Show(destination), 30, localize: false);
            DockPanel.SetDock(detail, Dock.Right);
            buttons.Children.Add(detail);
            var main = Icon(label, icon, () => _ = ChangeRadio(kind), 0);
            _radioButtons[kind] = main;
            buttons.Children.Add(main);
        }
        else buttons.Children.Add(Icon(label, icon, () => Show(destination), 0));
        tile.Children.Add(shell);
        tile.Children.Add(new TextBlock
        {
            Text = Ui.Text(label), FontSize = 12, Margin = new Thickness(0, 4, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
        });
        return tile;
    }

    private async Task ReadRadios(CancellationToken token)
    {
        try
        {
            var devices = await Radio.GetRadiosAsync().AsTask(token);
            token.ThrowIfCancellationRequested();
            foreach (var group in devices.Where(radio => radio.Kind is RadioKind.WiFi or RadioKind.Bluetooth).GroupBy(radio => radio.Kind))
            {
                _radios[group.Key] = group.ToArray();
                foreach (var radio in group) radio.StateChanged += RadioChanged;
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex) when (AccessError(ex)) { Message("Windows-Funkstatus nicht verfügbar"); }
        PaintRadios();
    }

    private void RadioChanged(Radio sender, object args) => Post(PaintRadios);

    private async Task ChangeRadio(RadioKind kind)
    {
        if (_changingRadio || !_radios.TryGetValue(kind, out var matches) || matches.Length != 1) return;
        var radio = matches[0];
        if (radio.State is not (RadioState.On or RadioState.Off)) return;
        var next = radio.State == RadioState.On ? RadioState.Off : RadioState.On;
        var token = _lifetime.Token;
        _changingRadio = true;
        Message("");
        PaintRadios();
        try
        {
            var access = await Radio.RequestAccessAsync().AsTask(token);
            if (access != RadioAccessStatus.Allowed || await radio.SetStateAsync(next).AsTask(token) != RadioAccessStatus.Allowed)
            {
                Message("Windows hat die Änderung abgelehnt.");
                return;
            }
            for (int attempt = 0; attempt < 8 && radio.State != next; attempt++)
                await Task.Delay(150, token);
            if (radio.State != next) Message("Windows hat den neuen Zustand nicht bestätigt.");
            else if (kind == RadioKind.WiFi)
            {
                _wifiRequest?.Cancel();
                _wirelessList?.Children.Clear();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (AccessError(ex)) { Message("Windows hat die Änderung abgelehnt."); }
        finally
        {
            _changingRadio = false;
            if (!_disposed) PaintRadios();
        }
    }

    private void PaintRadios()
    {
        foreach (var kind in _radioButtons.Keys.Concat(_radioSwitches.Keys))
        {
            var devices = _radios.GetValueOrDefault(kind) ?? [];
            var state = devices.Length == 1 ? devices[0].State : RadioState.Unknown;
            string label = Ui.Text(kind == RadioKind.WiFi ? "WLAN" : "Bluetooth");
            string status = Ui.Text(state switch
            {
                RadioState.On => "Ein", RadioState.Off => "Aus", RadioState.Disabled => "Von Windows gesperrt", _ => "Funkstatus nicht verfügbar"
            });
            Control target = _radioSwitches.TryGetValue(kind, out var toggle) ? toggle : _radioButtons[kind];
            target.IsEnabled = !_changingRadio && state is RadioState.On or RadioState.Off;
            target.ToolTip = $"{label} · {status}";
            ToolTipService.SetShowOnDisabled(target, true);
            AutomationProperties.SetName(target, label);
            AutomationProperties.SetItemStatus(target, status);
            if (toggle is not null)
            {
                toggle.IsChecked = state switch { RadioState.On => true, RadioState.Off => false, _ => null };
                toggle.Content = _changingRadio ? Ui.Text("Wird geändert …") : status;
                continue;
            }
            var button = (Button)target;
            string ink = state == RadioState.On ? "ControlTileText" : button.IsEnabled ? "Text" : "DisabledText";
            button.SetResourceReference(ForegroundProperty, ink);
            if (button.Parent is DockPanel { Parent: Border shell })
            {
                shell.SetResourceReference(Border.BackgroundProperty, state == RadioState.On ? "ControlTileOn" : "ControlTile");
                foreach (var detail in ((DockPanel)shell.Child).Children.OfType<Button>().Where(action => action != button))
                    detail.SetResourceReference(ForegroundProperty, state == RadioState.On ? "ControlTileText" : "Text");
            }
        }
    }

    private void Wifi()
    {
        RadioRow("WLAN", "IconWifi", RadioKind.WiFi);
        Heading(_content, "Netzwerke");
        ConnectionProfile? active = null;
        try { active = NetworkInformation.GetInternetConnectionProfile(); }
        catch (Exception ex) when (AccessError(ex)) { }
        if (active is { IsWlanConnectionProfile: true }) Line(_content, "WLAN-Verbindung aktiv");
        else if (active is not null) Line(_content, "Anderer Netzwerkadapter aktiv");
        Line(_content, "Die Netzwerkliste benötigt möglicherweise Windows-Standortzugriff.");
        var actions = new WrapPanel();
        actions.Children.Add(Button("Netzwerke anzeigen", () => _ = ReadWifi(false)));
        actions.Children.Add(Button("Liste aktualisieren", () => _ = ReadWifi(true)));
        _content.Children.Add(actions);
        _wirelessList = new StackPanel();
        _content.Children.Add(_wirelessList);
        SystemLink("Windows-WLAN öffnen", SystemPage.Wifi);
    }

    private async Task ReadWifi(bool scan, WirelessNetwork? change = null)
    {
        if (_wirelessList is not { } target || _page is null) return;
        if (change is not null && _wifiRequest is not null) return;
        _wifiDisclosed = true;
        _wifiRequest?.Cancel();
        var request = CancellationTokenSource.CreateLinkedTokenSource(_page.Token);
        _wifiRequest = request;
        var token = request.Token;
        Message(change is null ? "Netzwerke werden gelesen …" : "Windows verarbeitet die Verbindungsanfrage …");
        try
        {
            if (change is not null || scan)
            {
                await Task.Run(() =>
                {
                    if (change is not null) WirelessNetworks.Change(change, token);
                    else WirelessNetworks.Refresh(token);
                }, token);
                await Task.Delay(change is null ? 1800 : 850, token);
            }
            var entries = await Task.Run(() => WirelessNetworks.Read(token), token);
            if (change is not null)
            {
                for (int attempt = 0; attempt < 4 && !ConnectionConfirmed(entries, change); attempt++)
                {
                    await Task.Delay(700, token);
                    entries = await Task.Run(() => WirelessNetworks.Read(token), token);
                }
            }
            token.ThrowIfCancellationRequested();
            target.Children.Clear();
            foreach (var item in entries)
            {
                string state = Ui.Text(item.Connected ? "Verbunden" : item.Secured ? "Geschützt" : "Offen");
                var row = Row(item.Name, state + " · " + item.Signal + " %", "IconWifi");
                if (item.Connected || item.Connectable && item.Profile is not null)
                    RowAction(row, Button(item.Connected ? "Trennen" : "Verbinden", () => _ = ReadWifi(false, item)));
                target.Children.Add(row);
            }
            if (entries.Length == 0) Line(target, "Keine sichtbaren WLAN-Netze gemeldet");
            Message(change is null || ConnectionConfirmed(entries, change) ? "" : "Windows hat den Verbindungswechsel noch nicht bestätigt.");
        }
        catch (OperationCanceledException) { }
        catch (UnauthorizedAccessException)
        {
            if (!token.IsCancellationRequested) Message("Windows erlaubt die WLAN-Abfrage nicht. Prüfe den Standortzugriff.");
        }
        catch (Exception ex) when (AccessError(ex))
        {
            if (!token.IsCancellationRequested) Message("Der WLAN-Adapter ist nicht verfügbar oder Windows hat die Anfrage abgelehnt.");
        }
        finally
        {
            if (ReferenceEquals(_wifiRequest, request)) _wifiRequest = null;
            request.Dispose();
        }
    }

    private static bool ConnectionConfirmed(WirelessNetwork[] list, WirelessNetwork requested) =>
        list.Any(item => item.Adapter == requested.Adapter && item.Profile == requested.Profile &&
            StringComparer.Ordinal.Equals(item.Name, requested.Name) && item.Connected) != requested.Connected;

    private void NetworkChanged(object sender) => Post(() =>
    {
        if (_wifiDisclosed && _wifiRequest is null) _ = ReadWifi(false);
    });

    private void Bluetooth(CancellationToken token)
    {
        RadioRow("Bluetooth", "IconBluetooth", RadioKind.Bluetooth);
        var devices = new StackPanel();
        _content.Children.Add(devices);
        BluetoothDeviceStatus[] connected = [], paired = [];
        bool ready = false, connectedFailed = false, pairedLoaded = false, pairedFailed = false;
        try
        {
            _bluetooth = new ConnectedBluetooth(action => Post(action, token));
            _bluetooth.Changed += snapshot =>
            {
                if (token.IsCancellationRequested) return;
                connected = snapshot.Devices;
                ready = snapshot.Ready;
                connectedFailed = snapshot.Failed;
                RenderDevices();
            };
            _bluetooth.Start();
        }
        catch (Exception ex) when (AccessError(ex)) { connectedFailed = true; }
        RenderDevices();
        _ = ReadPaired();
        _content.Children.Add(Divider());
        SystemLink("Gerät in Windows hinzufügen oder verwalten", SystemPage.Bluetooth);

        async Task ReadPaired()
        {
            try
            {
                paired = await ConnectedBluetooth.ReadPaired(token);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (AccessError(ex)) { pairedFailed = true; }
            finally
            {
                pairedLoaded = true;
                if (!token.IsCancellationRequested) RenderDevices();
            }
        }

        void RenderDevices()
        {
            devices.Children.Clear();
            Heading(devices, "Verbundene Geräte");
            foreach (var item in connected.Take(24))
                devices.Children.Add(Row(item.Name, Ui.Text("Verbunden"), BluetoothIcon(item.Kind)));
            if (connected.Length == 0) Line(devices,
                ready ? "Keine verbundenen Bluetooth-Geräte erkannt" : connectedFailed
                    ? "Bluetooth-Status nicht verfügbar" : "Bluetooth-Status wird geladen …");

            Heading(devices, "Gekoppelte Geräte");
            var others = paired.Where(item => !connected.Any(current => StringComparer.OrdinalIgnoreCase.Equals(current.Key, item.Key))).Take(24).ToArray();
            foreach (var item in others)
                devices.Children.Add(Row(item.Name, Ui.Text(ready ? "Gekoppelt" : "Verbindung unbekannt"), BluetoothIcon(item.Kind)));
            if (others.Length == 0) Line(devices, !pairedLoaded ? "Bluetooth-Status wird geladen …" :
                pairedFailed ? "Bluetooth-Status nicht verfügbar" : "Keine weiteren gekoppelten Geräte");
        }
    }

    private static string BluetoothIcon(BluetoothDeviceKind kind) => kind switch
    {
        BluetoothDeviceKind.Audio => "IconVolume", BluetoothDeviceKind.Phone => "IconPhone",
        BluetoothDeviceKind.Gamepad => "IconGame", BluetoothDeviceKind.Keyboard => "IconKeyboard",
        BluetoothDeviceKind.Mouse => "IconMouse", _ => "IconBluetooth"
    };

    private void RadioRow(string title, string glyph, RadioKind kind)
    {
        var row = Row(Ui.Text(title), "", glyph);
        var toggle = new ReportedSwitch { IsThreeState = true, IsChecked = null, FontSize = 12 };
        toggle.SetResourceReference(StyleProperty, "ReportedSwitch");
        toggle.Requested += (_, _) => _ = ChangeRadio(kind);
        RowAction(row, toggle);
        _radioSwitches[kind] = toggle;
        _content.Children.Add(row);
        _content.Children.Add(Divider());
    }

    private void Volume(StackPanel? outputDevices = null)
    {
        var row = new DockPanel { Margin = new Thickness(0, 2, 0, 4) };
        var mute = Icon("Stumm", "IconVolume", () =>
        {
            if (_audio?.Read() is not { } state) return;
            if (!_audio.SetMuted(!state.Muted)) Message("Windows hat die Änderung abgelehnt.");
            RefreshAudio(false);
        }, 35);
        DockPanel.SetDock(mute, Dock.Left);
        row.Children.Add(mute);
        var value = new TextBlock { Width = 43, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        ForegroundResource(value, "Text");
        DockPanel.SetDock(value, Dock.Right);
        row.Children.Add(value);
        if (outputDevices is null)
        {
            var detail = Icon("Audio-Ausgabe", "IconRight", () => Show(Page.Audio), 30);
            DockPanel.SetDock(detail, Dock.Right);
            row.Children.Add(detail);
        }
        var slider = new Slider { Minimum = 0, Maximum = 100, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
        slider.SetResourceReference(StyleProperty, "ControlCenterSlider");
        AutomationProperties.SetName(slider, Ui.Text("Systemlautstärke"));
        row.Children.Add(slider);
        _content.Children.Add(row);
        bool read = false;
        slider.ValueChanged += (_, e) =>
        {
            if (read || _disposed || _audio is null) return;
            if (!_audio.SetVolume((int)Math.Round(e.NewValue))) Message("Windows hat die Änderung abgelehnt.");
            RefreshAudio(false);
        };
        _audioRefresh = () =>
        {
            var state = _audio?.Read();
            read = true;
            slider.IsEnabled = mute.IsEnabled = state is not null;
            if (state is not null) slider.Value = state.Percent;
            value.Text = state is null ? "—" : state.Percent + " %";
            InterfaceIcon.Set(mute, state?.Muted == true ? "IconVolumeOff" : "IconVolume");
            mute.ToolTip = Ui.Text(state?.Muted == true ? "Ton einschalten" : "Stumm");
            AutomationProperties.SetName(mute, (string)mute.ToolTip);
            read = false;
        };
        if (outputDevices is not null)
        {
            _audioCatalog = () =>
            {
                outputDevices.Children.Clear();
                AudioOutput[] entries;
                try { entries = _audio?.RenderDevices() ?? []; }
                catch (COMException) { entries = []; }
                foreach (var item in entries)
                {
                    var device = Row(item.Name, item.Default ? Ui.Text("Standardausgabe") : "", "IconVolume");
                    if (item.Default)
                    {
                        var check = InterfaceIcon.Create("IconCheck", 16);
                        check.SetResourceReference(System.Windows.Shapes.Path.StrokeProperty, "Accent");
                        DockPanel.SetDock(check, Dock.Right);
                        device.Children.Insert(1, check);
                    }
                    outputDevices.Children.Add(device);
                }
                if (entries.Length == 0) Line(outputDevices, "Keine Audioausgabe verfügbar");
            };
        }
        RefreshAudio(true);
    }

    private Action? _audioCatalog;
    private Display? _brightnessTarget;

    private void RefreshAudio(bool rebind)
    {
        if (rebind) _audio?.Rebind();
        _audioRefresh?.Invoke();
        if (rebind) _audioCatalog?.Invoke();
    }

    private void AudioDetails()
    {
        var devices = new StackPanel();
        Heading(_content, "Systemlautstärke");
        Volume(devices);
        _content.Children.Add(Divider());
        Heading(_content, "Ausgabegeräte");
        _content.Children.Add(devices);
        Line(_content, "Standardgerät und App-Mixer werden in Windows verwaltet.");
        SystemLink("Windows-Soundeinstellungen", SystemPage.Sound);
    }

    private async Task Brightness(CancellationToken token, bool details)
    {
        var target = details ? _brightnessTarget ?? _display : _display;
        if (details)
        {
            var displays = NativeWindows.GetDisplays();
            target = displays.FirstOrDefault(display => display.Id == target.Id) ?? _display;
            if (displays.Count > 1)
            {
                var selector = new ComboBox
                {
                    ItemsSource = displays, DisplayMemberPath = nameof(Display.Name),
                    SelectedItem = target, Margin = new Thickness(0, 0, 0, 7)
                };
                AutomationProperties.SetName(selector, Ui.Text("Zielbildschirm"));
                selector.SelectionChanged += (_, _) =>
                {
                    if (selector.SelectedItem is not Display selected || selected == target) return;
                    _brightnessTarget = selected;
                    Show(Page.Display);
                };
                _content.Children.Add(selector);
            }
            else Line(_content, target.Name, localize: false);
        }
        var host = new StackPanel();
        _content.Children.Add(host);
        if (details) SystemLink("Windows-Anzeigeeinstellungen", SystemPage.Display);
        MonitorBrightnessReading? state;
        try { state = await MonitorBrightness.Read(target, token); }
        catch (OperationCanceledException) { return; }
        catch (Exception ex) when (AccessError(ex)) { state = null; }
        if (token.IsCancellationRequested) return;
        if (state is null)
        {
            if (details) Line(host, "Helligkeit für diesen Bildschirm nicht verfügbar");
            return;
        }
        var row = Row(Ui.Text("Bildschirmhelligkeit"), state.Percent + " %", "IconAppearance");
        host.Children.Add(row);
        var slider = new Slider { Minimum = 0, Maximum = 100, Value = state.Percent, IsMoveToPointEnabled = true };
        slider.SetResourceReference(StyleProperty, "ControlCenterSlider");
        AutomationProperties.SetName(slider, Ui.Text("Bildschirmhelligkeit"));
        host.Children.Add(slider);
        bool busy = false;
        slider.ValueChanged += (_, _) => { if (!busy && !token.IsCancellationRequested) { _brightnessDelay.Stop(); _brightnessDelay.Start(); } };
        _applyBrightness = async (_, _) =>
        {
            _brightnessDelay.Stop();
            if (token.IsCancellationRequested) return;
            busy = true;
            int value = (int)Math.Round(slider.Value);
            try
            {
                bool changed = await state.Set(value, token);
                if (!token.IsCancellationRequested)
                {
                    var current = changed ? await MonitorBrightness.Read(target, token) : null;
                    if (!token.IsCancellationRequested)
                    {
                        if (current is not null) ((TextBlock)((StackPanel)row.Children[^1]).Children[1]).Text = current.Percent + " %";
                        else Message("Helligkeit konnte nicht bestätigt werden");
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (AccessError(ex)) { Message("Helligkeit konnte nicht bestätigt werden"); }
            finally
            {
                busy = false;
                if (!token.IsCancellationRequested && Math.Round(slider.Value) != value) _brightnessDelay.Start();
            }
        };
        _brightnessDelay.Tick += _applyBrightness;
    }

    private Action? _accessibilityRefresh;

    private void Accessibility()
    {
        AddFeature("Einrastfunktion", SystemAccessibility.StickyKeys, SystemAccessibility.SetStickyKeys);
        AddFeature("Umschalttasten", SystemAccessibility.ToggleKeys, SystemAccessibility.SetToggleKeys);
        _accessibilityRefresh?.Invoke();
        SystemLink("Windows-Barrierefreiheit öffnen", SystemPage.Accessibility);
        SystemLink("Windows-Untertiteleinstellungen", SystemPage.Captions);

        void AddFeature(string label, Func<bool?> read, Func<bool, bool> write)
        {
            var row = Row(Ui.Text(label), "", "IconAccessibility");
            var toggle = new ReportedSwitch { IsThreeState = true, FontSize = 12 };
            toggle.SetResourceReference(StyleProperty, "ReportedSwitch");
            AutomationProperties.SetName(toggle, Ui.Text(label));
            toggle.Requested += (_, _) =>
            {
                if (read() is bool state && !write(!state)) Message("Windows hat die Änderung abgelehnt.");
                _accessibilityRefresh?.Invoke();
            };
            RowAction(row, toggle);
            _content.Children.Add(row);
            _accessibilityRefresh += () =>
            {
                bool? state = read();
                toggle.IsEnabled = state.HasValue;
                toggle.IsChecked = state;
                toggle.Content = Ui.Text(state.HasValue ? state.Value ? "Ein" : "Aus" : "Nicht verfügbar");
                AutomationProperties.SetItemStatus(toggle, (string)toggle.Content);
            };
        }
    }

    private void ParametersChanged(object? sender, PropertyChangedEventArgs e) => Post(() => _accessibilityRefresh?.Invoke());

    private void Energy()
    {
        if (SystemPower.Read() is { Percent: int percent } battery)
            _content.Children.Add(Row(Ui.Text("Akku"), Ui.Format(battery.Charging ? "{0} % · lädt" : "{0} %", percent), "IconBattery"));
        try
        {
            if (PowerManager.EnergySaverStatus is EnergySaverStatus.On or EnergySaverStatus.Off)
                _content.Children.Add(Row(Ui.Text("Energiesparmodus"), Ui.Text(PowerManager.EnergySaverStatus == EnergySaverStatus.On ? "Ein" : "Aus"), "IconBattery"));
        }
        catch (Exception ex) when (AccessError(ex)) { }
        SystemLink("Windows-Energieeinstellungen", SystemPage.Energy);
    }

    private void SystemDetail(string explanation, string label, SystemPage page)
    {
        Line(_content, explanation);
        SystemLink(label, page);
    }

    private void More()
    {
        SystemLink("Windows-VPN", SystemPage.Vpn);
        SystemLink("Windows-Mobiler Hotspot", SystemPage.Hotspot);
        SystemLink("Windows-Projektion", SystemPage.Projection);
    }

    private void SystemLink(string label, SystemPage page)
    {
        var link = Button(label, () => _openSystem(page));
        link.HorizontalAlignment = link.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var row = new DockPanel();
        var arrow = InterfaceIcon.Create("IconExternal", 13);
        arrow.Margin = new Thickness(12, 0, 0, 0);
        DockPanel.SetDock(arrow, Dock.Right);
        row.Children.Add(arrow);
        row.Children.Add(new TextBlock { Text = Ui.Text(label), TextTrimming = TextTrimming.CharacterEllipsis });
        link.Content = row;
        _content.Children.Add(link);
    }

    private static Border Divider()
    {
        var line = new Border { Height = 1, Margin = new Thickness(0, 4, 0, 5) };
        line.SetResourceReference(Border.BackgroundProperty, "Outline");
        return line;
    }

    private static DockPanel Row(string title, string details, string icon)
    {
        var row = new DockPanel { MinHeight = 37, Margin = new Thickness(0, 2, 0, 2) };
        var glyph = InterfaceIcon.Create(icon, 17);
        glyph.Margin = new Thickness(4, 0, 9, 0);
        glyph.SetResourceReference(System.Windows.Shapes.Path.StrokeProperty, "Accent");
        DockPanel.SetDock(glyph, Dock.Left);
        row.Children.Add(glyph);
        var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var name = new TextBlock { Text = title, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis };
        ForegroundResource(name, "Text");
        body.Children.Add(name);
        var caption = new TextBlock { Text = details, FontSize = 11 };
        ForegroundResource(caption, "Muted");
        if (details.Length > 0) body.Children.Add(caption);
        row.Children.Add(body);
        return row;
    }

    private static void RowAction(DockPanel row, Control action)
    {
        DockPanel.SetDock(action, Dock.Right);
        row.Children.Insert(1, action);
    }

    private static void ForegroundResource(TextBlock text, string key) => text.SetResourceReference(TextBlock.ForegroundProperty, key);

    private static void Heading(Panel panel, string title)
    {
        var text = new TextBlock { Text = Ui.Text(title), FontSize = 12, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(4, 8, 4, 3) };
        ForegroundResource(text, "Text");
        panel.Children.Add(text);
    }

    private static void Line(Panel panel, string label, bool localize = true)
    {
        var text = new TextBlock { Text = localize ? Ui.Text(label) : label, FontSize = 12, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(2, 3, 2, 5) };
        ForegroundResource(text, "Muted");
        panel.Children.Add(text);
    }

    private static Button Button(string label, Action run, bool localize = true)
    {
        string text = localize ? Ui.Text(label) : label;
        var button = new Button { Content = text, MinHeight = 29, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Left };
        button.SetResourceReference(StyleProperty, "TextAction");
        AutomationProperties.SetName(button, text);
        button.Click += (_, _) => run();
        return button;
    }

    private static Button Icon(string label, string glyph, Action run, int width, bool localize = true)
    {
        var button = Button(label, run, localize);
        button.SetResourceReference(StyleProperty, "DockIconButton");
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        if (width > 0) button.Width = width;
        InterfaceIcon.Set(button, glyph, 16);
        button.ToolTip = AutomationProperties.GetName(button);
        return button;
    }

    private void Message(string status)
    {
        if (_disposed) return;
        _notice.Text = Ui.Text(status);
        _notice.Visibility = status.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Post(Action action, CancellationToken token = default)
    {
        if (!Dispatcher.HasShutdownStarted && !token.IsCancellationRequested)
            Dispatcher.BeginInvoke(() => { if (!_disposed && !token.IsCancellationRequested) action(); });
    }

    private static bool AccessError(Exception ex) =>
        ex is COMException or UnauthorizedAccessException or InvalidOperationException or Win32Exception;

    private void ClosePage()
    {
        _page?.Cancel();
        _page?.Dispose();
        _page = null;
        _wirelessList = null;
        _wifiRequest?.Cancel();
        _wifiDisclosed = false;
        _radioButtons.Clear();
        _radioSwitches.Clear();
        _audioRefresh = _audioCatalog = _accessibilityRefresh = null;
        _bluetooth?.Dispose();
        _bluetooth = null;
        _brightnessDelay.Stop();
        if (_applyBrightness is not null) _brightnessDelay.Tick -= _applyBrightness;
        _applyBrightness = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _lifetime.Cancel();
        ClosePage();
        _lifetime.Dispose();
        foreach (var radio in _radios.Values.SelectMany(items => items)) radio.StateChanged -= RadioChanged;
        _radios.Clear();
        _audio?.Dispose();
        _audio = null;
        SystemParameters.StaticPropertyChanged -= ParametersChanged;
        NetworkInformation.NetworkStatusChanged -= NetworkChanged;
    }
}
