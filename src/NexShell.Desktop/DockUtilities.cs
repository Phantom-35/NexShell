using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;
using Windows.Devices.Radios;
using Windows.Networking.Connectivity;
using Windows.System.Power;
using Path = System.Windows.Shapes.Path;

namespace NexShell.Desktop;

internal sealed class DockUtilities : UserControl, IDisposable
{
    /// <summary>Space right of the groups in which the scroll bar floats.</summary>
    private const double Gutter = 14;
    /// <summary>Monitors that answered a brightness request, so the slider is there at once next time.</summary>
    private static readonly HashSet<string> Dimmable = [];

    private enum Page { Home, Wifi, Bluetooth, Audio, Accessibility, Display, Energy, Airplane, NightLight, More }

    private readonly Display _display;
    private readonly Action<SystemPage> _openSystem;
    private readonly Action _openSettings;
    private readonly double _motion;
    private readonly Grid _frame = new() { Margin = new Thickness(2, 4, 2, 5) };
    private readonly StackPanel _content = new() { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, Gutter, 0) };
    private readonly ScrollViewer _scroll;
    private readonly TranslateTransform _slide = new();
    private readonly TextBlock _title;
    private readonly TextBlock _notice = GlassParts.Text("", 12, wrap: true);
    private readonly Border _noticeRow;
    private readonly FrameworkElement _header;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly DispatcherTimer _brightnessDelay = new() { Interval = TimeSpan.FromMilliseconds(225) };
    private readonly Dictionary<RadioKind, Radio[]> _radios = [];
    private readonly Dictionary<RadioKind, Button> _radioButtons = [];
    private readonly Dictionary<RadioKind, ReportedSwitch> _radioSwitches = [];
    private readonly Dictionary<RadioKind, TextBlock> _radioCaptions = [];
    private readonly Dictionary<RadioKind, string> _connections = [];
    private readonly Button _back;
    private OutputAudio.Lease? _audio;
    private ConnectedBluetooth? _bluetooth;
    private Action? _audioRefresh;
    private EventHandler? _applyBrightness;
    private CancellationTokenSource? _page;
    private CancellationTokenSource? _wifiRequest;
    private GlassParts.Group? _wirelessList;
    private bool _wifiDisclosed;
    private bool _changingRadio;
    private bool _radiosRead;
    private double _target = double.NaN;
    private int _resize;
    /// <summary>The page still waits for its content. It may grow, but shrinks only once it is complete.</summary>
    private bool _loading;
    private bool _disposed;

    /// <summary>Free space the window keeps above the panel. Its size then stays the same on every page,
    /// because resizing a layered window makes the whole dock jump for a frame.</summary>
    public double Reserve => double.IsInfinity(MaxHeight) ? 0 : Math.Max(0, MaxHeight - DesiredSize.Height);

    public DockUtilities(Display display, OutputAudio outputAudio, Action<SystemPage> openSystem, Action openSettings, double motion)
    {
        _display = display;
        _openSystem = openSystem;
        _openSettings = openSettings;
        _motion = motion;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        _frame.RowDefinitions.Add(new() { Height = GridLength.Auto });
        _frame.RowDefinitions.Add(new());
        _frame.RowDefinitions.Add(new() { Height = GridLength.Auto });

        _title = GlassParts.Text("", 20, strong: true);
        _title.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
        AutomationProperties.SetHeadingLevel(_title, AutomationHeadingLevel.Level1);
        _back = GlassParts.Round(Ui.Text("Zurück"), "PartBack", () => Show(Page.Home));
        _back.Margin = new Thickness(0, 0, 12, 0);
        var settings = GlassParts.Round(Ui.Text("NexShell-Einstellungen"), "IconSettings", _openSettings);
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(_back, Dock.Left);
        DockPanel.SetDock(settings, Dock.Right);
        header.Children.Add(_back);
        header.Children.Add(settings);
        header.Children.Add(_title);
        _header = header;
        _frame.Children.Add(header);

        _scroll = new ScrollViewer { Content = _content, Style = GlassParts.Style("PartScroll"),
            Margin = new Thickness(0, 0, -Gutter, 0), RenderTransform = _slide };
        _scroll.ScrollChanged += (_, _) => FadeEdges();
        Grid.SetRow(_scroll, 1);
        _frame.Children.Add(_scroll);

        AutomationProperties.SetLiveSetting(_notice, AutomationLiveSetting.Polite);
        _noticeRow = new Border { Child = GlassParts.Line(GlassParts.Icon("PartInfo", 18), _notice),
            Padding = new Thickness(12, 12, 12, 2), Visibility = Visibility.Collapsed };
        Grid.SetRow(_noticeRow, 2);
        _frame.Children.Add(_noticeRow);
        Content = _frame;
        _content.SizeChanged += (_, _) => QueueFit();
        _noticeRow.SizeChanged += (_, _) => QueueFit();
        _noticeRow.IsVisibleChanged += (_, _) => QueueFit();
        Loaded += (_, _) =>
        {
            if (!double.IsNaN(_target)) return;
            Height = _target = ActualHeight;
            QueueFit();
        };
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
        bool focused = IsKeyboardFocusWithin;
        _title.Text = Ui.Text(page switch
        {
            Page.Wifi => "WLAN", Page.Bluetooth => "Bluetooth", Page.Audio => "Audio-Ausgabe",
            Page.Accessibility => "Barrierefreiheit", Page.Display => "Anzeige",
            Page.Energy => "Energie", Page.Airplane => "Flugzeugmodus", Page.NightLight => "Nachtmodus",
            Page.More => "Weitere Systemaktionen", _ => "Schnellsteuerung"
        });
        _back.Visibility = page == Page.Home ? Visibility.Collapsed : Visibility.Visible;
        _content.Children.Clear();
        Message("");
        switch (page)
        {
            case Page.Home: Home(token); break;
            case Page.Wifi: Wifi(); break;
            case Page.Bluetooth: Bluetooth(token); break;
            case Page.Audio: AudioDetails(); break;
            case Page.Accessibility: Accessibility(); break;
            case Page.Display: _ = Brightness(token, details: true, new StackPanel()); break;
            case Page.Energy: Energy(); break;
            case Page.Airplane: SystemDetail("IconPlane", "Flugzeugmodus wird in Windows gesteuert.", "Windows-Flugzeugmodus", SystemPage.Airplane); break;
            case Page.NightLight: SystemDetail("IconFocus", "Nachtmodus wird in Windows gesteuert.", "Windows-Nachtmodus", SystemPage.NightLight); break;
            case Page.More: More(); break;
        }
        PaintRadios();
        _scroll.ScrollToTop();
        Enter(page == Page.Home ? -12 : 12);
        if (!IsLoaded) return;
        UpdateLayout();
        Fit();
        if (!focused) return;
        if (page == Page.Home) _frame.MoveFocus(new(FocusNavigationDirection.First));
        else _back.Focus();
    }

    // A page comes from the side it lies on: details from the right, the overview from the left.
    private void Enter(double from)
    {
        _scroll.BeginAnimation(OpacityProperty, null);
        _title.BeginAnimation(OpacityProperty, null);
        _slide.BeginAnimation(TranslateTransform.XProperty, null);
        if (_motion <= 0) return;
        _scroll.BeginAnimation(OpacityProperty, Page(0, 1));
        if (!IsLoaded) return;
        _title.BeginAnimation(OpacityProperty, Page(0, 1));
        _slide.BeginAnimation(TranslateTransform.XProperty, Page(from, 0));

        DoubleAnimation Page(double start, double end)
        {
            var change = Motion.Curve(start, end, PageMotion);
            Timeline.SetDesiredFrameRate(change, GlassFrames);
            return change;
        }
    }

    /// <summary>At 60 frames the dispatcher never idles, and the compositor needs idle time to resize the glass.
    /// The panel then shows sharp background below its text until the movement ends.</summary>
    private const int GlassFrames = 40;
    private double PageMotion => _motion * 1.35;

    private void QueueFit()
    {
        if (!double.IsNaN(_target)) Dispatcher.BeginInvoke(DispatcherPriority.Render, Fit);
    }

    // Moves the panel to the height its page needs.
    private void Fit()
    {
        if (_disposed || double.IsNaN(_target)) return;
        double natural = _frame.Margin.Top + _header.DesiredSize.Height + _content.DesiredSize.Height +
            _noticeRow.DesiredSize.Height + _frame.Margin.Bottom;
        double target = Math.Min(natural, MaxHeight);
        if (Math.Abs(target - _target) < .5 || _loading && target < _target) return;
        double from = Height;
        int current = ++_resize;
        _target = target;
        BeginAnimation(HeightProperty, null);
        Height = from;
        if (_motion <= 0) { Finish(); return; }
        _scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        var change = new DoubleAnimation(from, target, TimeSpan.FromMilliseconds(PageMotion))
            { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
        change.Completed += (_, _) => { if (current == _resize && !_disposed) Finish(); };
        Timeline.SetDesiredFrameRate(change, GlassFrames);
        BeginAnimation(HeightProperty, change);

        void Finish()
        {
            _scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            Height = target;
            BeginAnimation(HeightProperty, null);
        }
    }

    // Rows run out softly where the list continues.
    private void FadeEdges()
    {
        bool above = _scroll.VerticalOffset > .5, below = _scroll.VerticalOffset < _scroll.ScrollableHeight - .5;
        if (SystemParameters.HighContrast || !above && !below) { _scroll.OpacityMask = null; return; }
        double edge = Math.Min(.3, 22 / Math.Max(1, _scroll.ViewportHeight));
        var mask = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        mask.GradientStops.Add(new(above ? Colors.Transparent : Colors.Black, 0));
        mask.GradientStops.Add(new(Colors.Black, edge));
        mask.GradientStops.Add(new(Colors.Black, 1 - edge));
        mask.GradientStops.Add(new(below ? Colors.Transparent : Colors.Black, 1));
        mask.Freeze();
        _scroll.OpacityMask = mask;
    }

    private void Home(CancellationToken token)
    {
        var top = new Grid();
        top.ColumnDefinitions.Add(new() { Width = new GridLength(1.3, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new() { Width = new GridLength(12) });
        top.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        top.Children.Add(new GlassParts.Group()
            .Add(Connection("WLAN", "IconWifi", Page.Wifi, RadioKind.WiFi))
            .Add(Connection("Bluetooth", "IconBluetooth", Page.Bluetooth, RadioKind.Bluetooth), hairline: false));

        var side = new Grid();
        side.RowDefinitions.Add(new());
        side.RowDefinitions.Add(new() { Height = new GridLength(12) });
        side.RowDefinitions.Add(new());
        var battery = SystemPower.Read();
        side.Children.Add(Tile("Energie", battery is null ? "PartBolt" : "IconBattery", Page.Energy, PowerCaption(battery)));
        var screens = Tile("Anzeige", "IconDisplay", Page.Display, NativeWindows.GetDisplays().Count is var count && count == 1
            ? Ui.Text("1 Bildschirm") : Ui.Format("{0} Bildschirme", count));
        Grid.SetRow(screens, 2);
        side.Children.Add(screens);
        Grid.SetColumn(side, 2);
        top.Children.Add(side);
        _content.Children.Add(top);

        Volume();
        var brightness = new StackPanel();
        _content.Children.Add(brightness);
        _ = Brightness(token, details: false, brightness);

        var more = new Grid { Margin = new Thickness(0, 16, 0, 0) };
        (string Label, string Short, string Icon, Page Page)[] shortcuts =
        [
            ("Flugzeugmodus", "Flugzeugmodus", "IconPlane", Page.Airplane), ("Nachtmodus", "Nachtmodus", "IconFocus", Page.NightLight),
            ("Barrierefreiheit", "Barrierefreiheit", "IconAccessibility", Page.Accessibility), ("Weitere Systemaktionen", "Mehr", "IconMore", Page.More)
        ];
        foreach (var item in shortcuts)
        {
            var shortcut = GlassParts.Button("PartShortcut", Ui.Text(item.Label), () => Show(item.Page));
            shortcut.Tag = Ui.Text(item.Short);
            shortcut.Content = GlassParts.Icon(item.Icon, 19, ink: null);
            Grid.SetColumn(shortcut, more.ColumnDefinitions.Count);
            more.ColumnDefinitions.Add(new());
            more.Children.Add(shortcut);
        }
        _content.Children.Add(more);
        ReadConnections(token);
    }

    // The disc switches the adapter, everything right of it leads to the details.
    private DockPanel Connection(string label, string icon, Page destination, RadioKind kind)
    {
        var row = new DockPanel { Height = 56 };
        var toggle = GlassParts.Round(Ui.Text(label), icon, () => _ = ChangeRadio(kind), 40, 20);
        toggle.Margin = new Thickness(6, 0, 0, 0);
        _radioButtons[kind] = toggle;
        DockPanel.SetDock(toggle, Dock.Left);
        row.Children.Add(toggle);
        var caption = GlassParts.Text("", 12, "Muted");
        _radioCaptions[kind] = caption;
        var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        body.Children.Add(GlassParts.Text(Ui.Text(label), strong: true));
        body.Children.Add(caption);
        var content = new DockPanel();
        var chevron = Chevron();
        DockPanel.SetDock(chevron, Dock.Right);
        content.Children.Add(chevron);
        content.Children.Add(body);
        var detail = GlassParts.Button("PartRow", Ui.Format("{0} · Details", Ui.Text(label)), () => Show(destination));
        detail.Margin = new Thickness(4, 4, 0, 4);
        detail.Content = content;
        row.Children.Add(detail);
        return row;
    }

    private Button Tile(string label, string icon, Page destination, string caption)
    {
        var tile = GlassParts.Button("PartTile", Ui.Text(label), () => Show(destination));
        tile.Content = GlassParts.Line(GlassParts.Icon(icon, 19), GlassParts.Text(Ui.Text(label), strong: true),
            caption.Length == 0 ? null : GlassParts.Text(caption, 12, "Muted"), Chevron());
        AutomationProperties.SetItemStatus(tile, caption);
        return tile;
    }

    private static Path Chevron()
    {
        var chevron = GlassParts.Icon("IconRight", 10, "Muted");
        chevron.Margin = new Thickness(6, 0, 0, 0);
        return chevron;
    }

    private static string PowerCaption(NexShell.Core.BatteryStatus? battery)
    {
        if (battery is { Percent: int level }) return Ui.Format(battery.Charging ? "{0} % · lädt" : "{0} %", level);
        try { return PowerManager.PowerSupplyStatus == PowerSupplyStatus.Adequate ? Ui.Text("Netzbetrieb") : ""; }
        catch (Exception ex) when (AccessError(ex)) { return ""; }
    }

    private void ReadConnections(CancellationToken token)
    {
        ReadWirelessConnection(token);
        try
        {
            _bluetooth = new ConnectedBluetooth(action => Post(action, token));
            _bluetooth.Changed += snapshot =>
            {
                if (token.IsCancellationRequested) return;
                Connected(RadioKind.Bluetooth, snapshot.Devices.Length switch
                {
                    0 => null, 1 => snapshot.Devices[0].Name, var count => Ui.Format("{0} verbunden", count)
                });
            };
            _bluetooth.Start();
        }
        catch (Exception ex) when (AccessError(ex)) { }
    }

    private void ReadWirelessConnection(CancellationToken token) => _ = Task.Run(() =>
    {
        bool active = false;
        try { active = NetworkInformation.GetInternetConnectionProfile() is { IsWlanConnectionProfile: true }; }
        catch (Exception ex) when (AccessError(ex)) { }
        Post(() => Connected(RadioKind.WiFi, active ? Ui.Text("Verbunden") : null), token);
    });

    private void Connected(RadioKind kind, string? description)
    {
        if (description is null) _connections.Remove(kind);
        else _connections[kind] = description;
        PaintRadios();
    }

    private async Task ReadRadios(CancellationToken token)
    {
        try
        {
            var devices = await Radio.GetRadiosAsync().AsTask(token);
            token.ThrowIfCancellationRequested();
            _radiosRead = true;
            foreach (var group in devices.Where(radio => radio.Kind is RadioKind.WiFi or RadioKind.Bluetooth).GroupBy(radio => radio.Kind))
            {
                _radios[group.Key] = group.ToArray();
                foreach (var radio in group) radio.StateChanged += RadioChanged;
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex) when (AccessError(ex)) { _radiosRead = true; Message("Windows-Funkstatus nicht verfügbar"); }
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
                WifiIntroduction();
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
            string brief = _changingRadio ? Ui.Text("Wird geändert …") : state switch
            {
                RadioState.On or RadioState.Off => status, RadioState.Disabled => Ui.Text("Gesperrt"),
                _ => _radiosRead ? Ui.Text("Nicht verfügbar") : ""
            };
            Control target = _radioSwitches.TryGetValue(kind, out var toggle) ? toggle : _radioButtons[kind];
            target.IsEnabled = !_changingRadio && state is RadioState.On or RadioState.Off;
            target.ToolTip = $"{label} · {status}";
            ToolTipService.SetShowOnDisabled(target, true);
            AutomationProperties.SetName(target, label);
            AutomationProperties.SetItemStatus(target, status);
            if (toggle is not null)
            {
                toggle.IsChecked = state switch { RadioState.On => true, RadioState.Off => false, _ => null };
                toggle.Content = brief;
                continue;
            }
            var button = (Button)target;
            button.SetResourceReference(ForegroundProperty, state == RadioState.On ? "ControlTileText" : "Text");
            button.SetResourceReference(BackgroundProperty, state == RadioState.On ? "ControlTileOn" : "Raised");
            _radioCaptions[kind].Text = state == RadioState.On && !_changingRadio ? _connections.GetValueOrDefault(kind) ?? brief : brief;
        }
    }

    private void Wifi()
    {
        ConnectionProfile? active = null;
        try { active = NetworkInformation.GetInternetConnectionProfile(); }
        catch (Exception ex) when (AccessError(ex)) { }
        RadioRow("WLAN", "IconWifi", RadioKind.WiFi, active is null ? null
            : active.IsWlanConnectionProfile ? "WLAN-Verbindung aktiv" : "Anderer Netzwerkadapter aktiv");

        var refresh = GlassParts.Round(Ui.Text("Liste aktualisieren"), "IconRefresh", () => _ = ReadWifi(true), 32, 14);
        refresh.SetResourceReference(BackgroundProperty, "ControlTile");
        var heading = new DockPanel { Margin = new Thickness(0, 10, 0, 6) };
        DockPanel.SetDock(refresh, Dock.Right);
        heading.Children.Add(refresh);
        var caption = GlassParts.Caption(Ui.Text("Netzwerke"));
        caption.Margin = new Thickness(12, 0, 12, 0);
        heading.Children.Add(caption);
        _content.Children.Add(heading);
        _wirelessList = new GlassParts.Group();
        WifiIntroduction();
        _content.Children.Add(_wirelessList);
        Links(("Windows-WLAN öffnen", "IconWifi", SystemPage.Wifi, null));
    }

    private void WifiIntroduction() => WifiState("Die Netzwerkliste benötigt möglicherweise Windows-Standortzugriff.",
        GlassParts.Pill(Ui.Text("Netzwerke anzeigen"), () => _ = ReadWifi(false)));

    private void WifiState(string text, UIElement? action = null, bool busy = false)
    {
        _wirelessNetworks = false;
        _wirelessList?.Clear();
        _wirelessList?.Add(GlassParts.State(Ui.Text(text), busy, _motion, action));
    }

    // Without a list the group itself explains what happened. An existing list stays readable.
    private void WifiFailure(string text)
    {
        if (_wirelessNetworks) { Message(text); return; }
        Message("");
        WifiState(text, GlassParts.Pill(Ui.Text("Erneut versuchen"), () => _ = ReadWifi(false)));
    }

    private bool _wirelessNetworks;

    private async Task ReadWifi(bool scan, WirelessNetwork? change = null)
    {
        if (_wirelessList is not { } target || _page is null) return;
        if (change is not null && _wifiRequest is not null) return;
        _wifiDisclosed = true;
        _wifiRequest?.Cancel();
        var request = CancellationTokenSource.CreateLinkedTokenSource(_page.Token);
        _wifiRequest = request;
        var token = request.Token;
        if (_wirelessNetworks) Message(change is null ? "Netzwerke werden gelesen …" : "Windows verarbeitet die Verbindungsanfrage …");
        else WifiState("Netzwerke werden gelesen …", busy: true);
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
            if (entries.Length == 0) WifiState("Keine sichtbaren WLAN-Netze gemeldet");
            else
            {
                target.Clear();
                _wirelessNetworks = true;
                foreach (var item in entries)
                {
                    string state = Ui.Text(item.Connected ? "Verbunden" : item.Secured ? "Geschützt" : "Offen");
                    UIElement? action = item.Connected || item.Connectable && item.Profile is not null
                        ? GlassParts.Pill(Ui.Text(item.Connected ? "Trennen" : "Verbinden"), () => _ = ReadWifi(false, item)) : null;
                    if (action is not null) AutomationProperties.SetHelpText(action, item.Name);
                    target.Add(GlassParts.Row("IconWifi", item.Name, Ui.Format("{0}, Signal {1} %", state, item.Signal), action));
                }
            }
            Message(change is null || ConnectionConfirmed(entries, change) ? "" : "Windows hat den Verbindungswechsel noch nicht bestätigt.");
        }
        catch (OperationCanceledException) { }
        catch (UnauthorizedAccessException)
        {
            if (!token.IsCancellationRequested) WifiFailure("Windows erlaubt die WLAN-Abfrage nicht. Prüfe den Standortzugriff.");
        }
        catch (Exception ex) when (AccessError(ex))
        {
            if (!token.IsCancellationRequested) WifiFailure("Der WLAN-Adapter ist nicht verfügbar oder Windows hat die Anfrage abgelehnt.");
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
        if (_radioCaptions.ContainsKey(RadioKind.WiFi) && _page is { } page) ReadWirelessConnection(page.Token);
    });

    private void Bluetooth(CancellationToken token)
    {
        RadioRow("Bluetooth", "IconBluetooth", RadioKind.Bluetooth);
        var devices = new StackPanel();
        _content.Children.Add(devices);
        BluetoothDeviceStatus[] connected = [], paired = [];
        _loading = true;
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
        Links(("Gerät in Windows hinzufügen oder verwalten", "IconPlus", SystemPage.Bluetooth, null));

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
                if (!token.IsCancellationRequested)
                {
                    _loading = false;
                    RenderDevices();
                    QueueFit();
                }
            }
        }

        void RenderDevices()
        {
            devices.Children.Clear();
            var others = paired.Where(item => !connected.Any(current => StringComparer.OrdinalIgnoreCase.Equals(current.Key, item.Key))).Take(24).ToArray();
            if (connected.Length > 0) Section("Verbunden", connected.Take(24), "Verbunden", null);
            if (others.Length > 0)
                Section("Gekoppelt", others, ready ? "Gekoppelt" : "Verbindung unbekannt", connectedFailed ? "Verbindung unbekannt" : null);
            if (connected.Length > 0 || others.Length > 0) return;
            bool failed = pairedFailed || connectedFailed;
            devices.Children.Add(GlassParts.Caption(Ui.Text("Meine Geräte")));
            devices.Children.Add(new GlassParts.Group().Add(GlassParts.State(Ui.Text(!pairedLoaded ? "Bluetooth-Status wird geladen …" :
                failed ? "Bluetooth-Status nicht verfügbar" : "Noch kein Gerät gekoppelt"), !pairedLoaded, _motion)));
        }

        void Section(string caption, IEnumerable<BluetoothDeviceStatus> items, string status, string? note)
        {
            devices.Children.Add(GlassParts.Caption(Ui.Text(caption)));
            var group = new GlassParts.Group();
            foreach (var item in items)
            {
                var row = GlassParts.Row(BluetoothIcon(item.Kind), item.Name, note is null ? null : Ui.Text(note));
                AutomationProperties.SetName(row, item.Name);
                AutomationProperties.SetItemStatus(row, Ui.Text(status));
                group.Add(row);
            }
            devices.Children.Add(group);
        }
    }

    private static string BluetoothIcon(BluetoothDeviceKind kind) => kind switch
    {
        BluetoothDeviceKind.Audio => "IconVolume", BluetoothDeviceKind.Phone => "IconPhone",
        BluetoothDeviceKind.Gamepad => "IconGame", BluetoothDeviceKind.Keyboard => "IconKeyboard",
        BluetoothDeviceKind.Mouse => "IconMouse", _ => "IconBluetooth"
    };

    private void RadioRow(string title, string glyph, RadioKind kind, string? detail = null)
    {
        var toggle = Switch(() => _ = ChangeRadio(kind));
        _radioSwitches[kind] = toggle;
        _content.Children.Add(new GlassParts.Group().Add(GlassParts.Row(glyph, Ui.Text(title), detail is null ? null : Ui.Text(detail), toggle)));
    }

    private static ReportedSwitch Switch(Action request)
    {
        var toggle = new ReportedSwitch { IsThreeState = true, IsChecked = null, FontSize = 12, Margin = new Thickness(8, -4, -7, -4) };
        toggle.SetResourceReference(StyleProperty, "ReportedSwitch");
        toggle.Requested += (_, _) => request();
        return toggle;
    }

    /// <summary>Title line and thick slider. The title line leads to the details if there are any.</summary>
    private GlassParts.Group Level(TextBlock value, Slider slider, UIElement symbol, FrameworkElement title, Button? link)
    {
        var line = new DockPanel();
        if (link is not null)
        {
            var chevron = Chevron();
            DockPanel.SetDock(chevron, Dock.Right);
            line.Children.Add(chevron);
        }
        value.Margin = new Thickness(12, 0, 0, 0);
        DockPanel.SetDock(value, Dock.Right);
        line.Children.Add(value);
        line.Children.Add(title);
        FrameworkElement head;
        if (link is null) head = new Border { Child = line, Height = 32, Padding = new Thickness(8, 0, 8, 0) };
        else
        {
            link.MinHeight = 0;
            link.Height = 32;
            link.Padding = new Thickness(8, 0, 8, 0);
            link.Content = line;
            head = link;
        }
        slider.Style = GlassParts.Style("PartCapsule");
        var lane = new Grid { Margin = new Thickness(8, 2, 8, 8) };
        lane.Children.Add(slider);
        lane.Children.Add(symbol);
        return new GlassParts.Group().Add(head).Add(lane, hairline: false);
    }

    private void Volume(GlassParts.Group? outputDevices = null)
    {
        var mute = GlassParts.Round(Ui.Text("Stumm"), "IconVolume", () =>
        {
            if (_audio?.Read() is not { } state) return;
            if (!_audio.SetMuted(!state.Muted)) Message("Windows hat die Änderung abgelehnt.");
            RefreshAudio(false);
        }, 40, 18);
        mute.HorizontalAlignment = HorizontalAlignment.Left;
        mute.Background = Brushes.Transparent;
        mute.SetResourceReference(ForegroundProperty, "Overlay");
        var glyph = (Path)mute.Content;
        var value = GlassParts.Text("", 13, "Muted");
        var slider = new Slider();
        AutomationProperties.SetName(slider, Ui.Text("Systemlautstärke"));

        var title = new DockPanel();
        var name = GlassParts.Text(Ui.Text(outputDevices is null ? "Lautstärke" : "Systemlautstärke"), strong: true);
        DockPanel.SetDock(name, Dock.Left);
        title.Children.Add(name);
        var output = GlassParts.Text("", 12, "Muted");
        output.Margin = new Thickness(8, 1, 0, 0);
        title.Children.Add(output);
        Button? link = null;
        if (outputDevices is null)
        {
            link = GlassParts.Button("PartRow", Ui.Text("Audio-Ausgabe"), () => Show(Page.Audio));
            link.ToolTip = Ui.Text("Audio-Ausgabe");
        }
        var group = Level(value, slider, mute, title, link);
        if (outputDevices is null) group.Margin = new Thickness(0, 12, 0, 0);
        _content.Children.Add(group);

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
            bool muted = state?.Muted == true;
            read = true;
            slider.IsEnabled = mute.IsEnabled = state is not null;
            // A drag keeps its precise position while Windows reports whole percents.
            if (state is not null && (int)Math.Round(slider.Value) != state.Percent) slider.Value = state.Percent;
            slider.SetResourceReference(ForegroundProperty, state is null ? "DisabledText" : muted ? "Muted" : "Accent");
            value.Text = state is null ? Ui.Text("Nicht verfügbar") : muted ? Ui.Text("Stumm") : state.Percent + " %";
            GlassParts.SetIcon(glyph, muted ? "IconVolumeOff" : "IconVolume");
            mute.ToolTip = Ui.Text(muted ? "Ton einschalten" : "Stumm");
            AutomationProperties.SetName(mute, (string)mute.ToolTip);
            read = false;
        };
        _audioCatalog = () =>
        {
            AudioOutput[] entries;
            try { entries = _audio?.RenderDevices() ?? []; }
            catch (COMException) { entries = []; }
            if (outputDevices is null)
            {
                output.Text = entries.FirstOrDefault(item => item.Default) is { } current ? DeviceName(current.Name).Name : "";
                return;
            }
            outputDevices.Clear();
            foreach (var item in entries)
            {
                var (label, driver) = DeviceName(item.Name);
                var device = GlassParts.Row("IconVolume", label, driver, item.Default ? GlassParts.Icon("IconCheck", 16, "Accent") : null);
                AutomationProperties.SetName(device, item.Name);
                if (item.Default) AutomationProperties.SetItemStatus(device, Ui.Text("Standardausgabe"));
                outputDevices.Add(device);
            }
            if (entries.Length == 0) outputDevices.Add(GlassParts.State(Ui.Text("Keine Audioausgabe verfügbar"), false, _motion));
        };
        RefreshAudio(true);
    }

    // Windows reports "Name (Treiber)".
    private static (string Name, string? Driver) DeviceName(string name)
    {
        int split = name.IndexOf(" (", StringComparison.Ordinal);
        return split > 0 && name.EndsWith(')') ? (name[..split], name[(split + 2)..^1]) : (name, null);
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
        var devices = new GlassParts.Group();
        Volume(devices);
        _content.Children.Add(GlassParts.Caption(Ui.Text("Ausgabegeräte")));
        _content.Children.Add(devices);
        Links(("Windows-Soundeinstellungen", "IconSettings", SystemPage.Sound, "Standardgerät und App-Mixer"));
    }

    private async Task Brightness(CancellationToken token, bool details, StackPanel host)
    {
        var target = details ? _brightnessTarget ?? _display : _display;
        if (details)
        {
            var displays = NativeWindows.GetDisplays();
            target = displays.FirstOrDefault(display => display.Id == target.Id) ?? _display;
            var screens = new GlassParts.Group();
            if (displays.Count > 1) _content.Children.Add(GlassParts.Caption(Ui.Text("Zielbildschirm")));
            foreach (var item in displays.Count > 1 ? displays : [target])
            {
                string? size = item.Bounds is { } bounds ? $"{bounds.Width} × {bounds.Height}" : null;
                if (displays.Count <= 1) { screens.Add(GlassParts.Row("IconDisplay", item.Name, size)); continue; }
                bool chosen = item.Id == target.Id;
                var choice = GlassParts.Button("PartRow", item.Name, () =>
                {
                    if (chosen) return;
                    _brightnessTarget = item;
                    Show(Page.Display);
                });
                choice.Content = GlassParts.Line(GlassParts.Icon("IconDisplay", 18), GlassParts.Text(item.Name),
                    size is null ? null : GlassParts.Text(size, 12, "Muted"), chosen ? GlassParts.Icon("IconCheck", 16, "Accent") : null);
                if (chosen) AutomationProperties.SetItemStatus(choice, Ui.Text("Zielbildschirm"));
                screens.Add(choice);
            }
            _content.Children.Add(screens);
            if (_content.Children[0] is TextBlock first) first.Margin = new Thickness(12, 0, 12, 6);
            _content.Children.Add(host);
            Links(("Windows-Anzeigeeinstellungen", "IconDisplay", SystemPage.Display, null));
        }
        var slider = new Slider { IsEnabled = false };
        slider.SetResourceReference(ForegroundProperty, "DisabledText");
        AutomationProperties.SetName(slider, Ui.Text("Bildschirmhelligkeit"));
        var percent = GlassParts.Text("", 13, "Muted");
        var sun = GlassParts.Icon("IconAppearance", 19, "Overlay");
        sun.HorizontalAlignment = HorizontalAlignment.Left;
        sun.Margin = new Thickness(11, 0, 0, 0);
        var level = Level(percent, slider, sun, GlassParts.Text(Ui.Text("Bildschirmhelligkeit"), strong: true), null);
        var spaced = new Thickness(0, 12, 0, 0);
        level.Margin = spaced;
        if (Dimmable.Contains(target.Id)) host.Children.Add(level);
        else if (details)
            host.Children.Add(new GlassParts.Group { Margin = spaced }.Add(GlassParts.State(Ui.Text("Helligkeit wird geprüft …"), true, _motion)));

        MonitorBrightnessReading? state;
        try
        {
            var reading = MonitorBrightness.Read(target, token);
            // Some monitors answer after many seconds or never. A late answer still brings the slider back.
            if (await Task.WhenAny(reading, Task.Delay(4000, token)) != reading && !token.IsCancellationRequested) Unavailable();
            state = await reading;
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex)
        {
            // Nobody awaits this task, so any escaping error would leave the page loading forever.
            System.Diagnostics.Trace.TraceWarning("NexShell brightness read failed: {0}", ex.GetType().Name);
            state = null;
        }
        if (token.IsCancellationRequested) return;
        if (state is null)
        {
            Unavailable();
            return;
        }
        Dimmable.Add(target.Id);
        slider.Value = state.Percent;
        slider.IsEnabled = true;
        slider.SetResourceReference(ForegroundProperty, "Accent");
        percent.Text = state.Percent + " %";
        if (level.Parent is null)
        {
            host.Children.Clear();
            host.Children.Add(level);
        }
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
                        if (current is not null) percent.Text = current.Percent + " %";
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

        void Unavailable()
        {
            Dimmable.Remove(target.Id);
            host.Children.Clear();
            if (details) host.Children.Add(new GlassParts.Group { Margin = spaced }.Add(
                GlassParts.State(Ui.Text("Helligkeit für diesen Bildschirm nicht verfügbar"), false, _motion)));
        }
    }

    private Action? _accessibilityRefresh;

    private void Accessibility()
    {
        var group = new GlassParts.Group();
        AddFeature("Einrastfunktion", SystemAccessibility.StickyKeys, SystemAccessibility.SetStickyKeys);
        AddFeature("Umschalttasten", SystemAccessibility.ToggleKeys, SystemAccessibility.SetToggleKeys);
        _content.Children.Add(group);
        _accessibilityRefresh?.Invoke();
        Links(("Windows-Barrierefreiheit öffnen", "IconAccessibility", SystemPage.Accessibility, null),
            ("Windows-Untertiteleinstellungen", "PartCaptions", SystemPage.Captions, null));

        void AddFeature(string label, Func<bool?> read, Func<bool, bool> write)
        {
            var toggle = Switch(() =>
            {
                if (read() is bool state && !write(!state)) Message("Windows hat die Änderung abgelehnt.");
                _accessibilityRefresh?.Invoke();
            });
            AutomationProperties.SetName(toggle, Ui.Text(label));
            group.Add(GlassParts.Row("IconKeyboard", Ui.Text(label), null, toggle));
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
        var group = new GlassParts.Group();
        var battery = SystemPower.Read();
        if (battery is { Percent: int })
            group.Add(GlassParts.Row("IconBattery", Ui.Text("Akku"), null, Value(PowerCaption(battery))));
        else if (PowerCaption(null) is { Length: > 0 } supply)
            group.Add(GlassParts.Row("PartBolt", Ui.Text("Stromversorgung"), null, Value(supply)));
        try
        {
            if (PowerManager.EnergySaverStatus is EnergySaverStatus.On or EnergySaverStatus.Off)
                group.Add(GlassParts.Row("IconBattery", Ui.Text("Energiesparmodus"), null,
                    Value(Ui.Text(PowerManager.EnergySaverStatus == EnergySaverStatus.On ? "Ein" : "Aus"))));
        }
        catch (Exception ex) when (AccessError(ex)) { }
        if (!group.Empty) _content.Children.Add(group);
        Links(("Windows-Energieeinstellungen", "IconPower", SystemPage.Energy, null));

        static TextBlock Value(string text) => GlassParts.Text(text, 13, "Muted");
    }

    private void SystemDetail(string icon, string explanation, string label, SystemPage page) =>
        _content.Children.Add(new GlassParts.Group()
            .Add(new Border { MinHeight = 52, Padding = new Thickness(8, 6, 8, 6),
                Child = GlassParts.Line(GlassParts.Icon(icon, 19), GlassParts.Text(Ui.Text(explanation), wrap: true)) })
            .Add(Link(label, "IconSettings", page)));

    private void More() => Links(("Windows-VPN", "IconShield", SystemPage.Vpn, null),
        ("Windows-Mobiler Hotspot", "PartHotspot", SystemPage.Hotspot, null), ("Windows-Projektion", "PartProject", SystemPage.Projection, null));

    private void Links(params (string Label, string Icon, SystemPage Page, string? Detail)[] links)
    {
        var group = new GlassParts.Group();
        if (_content.Children.Count > 0) group.Margin = new Thickness(0, 12, 0, 0);
        foreach (var link in links) group.Add(Link(link.Label, link.Icon, link.Page, link.Detail));
        _content.Children.Add(group);
    }

    /// <summary>A row that leaves NexShell and opens Windows.</summary>
    private Button Link(string label, string icon, SystemPage page, string? detail = null)
    {
        var link = GlassParts.Button("PartRow", Ui.Text(label), () => _openSystem(page));
        link.Content = GlassParts.Line(GlassParts.Icon(icon, 18), GlassParts.Text(Ui.Text(label)),
            detail is null ? null : GlassParts.Text(Ui.Text(detail), 12, "Muted"), GlassParts.Icon("IconExternal", 14, "Muted"));
        return link;
    }

    private void Message(string status)
    {
        if (_disposed) return;
        _notice.Text = Ui.Text(status);
        _noticeRow.Visibility = status.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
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
        _loading = false;
        _wirelessNetworks = false;
        _wifiRequest?.Cancel();
        _wifiDisclosed = false;
        _radioButtons.Clear();
        _radioSwitches.Clear();
        _radioCaptions.Clear();
        _connections.Clear();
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
