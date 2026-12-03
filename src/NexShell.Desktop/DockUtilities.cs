using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal sealed class DockUtilities : UserControl, IDisposable
{
    private enum Page { Sound, Connections, Display }

    private readonly Display _display;
    private readonly Action<SystemPage> _openSystem;
    private readonly Action _openSettings;
    private readonly Action _position;
    private readonly StackPanel _body = new();
    private readonly List<Button> _tabs = [];
    private readonly DispatcherTimer _brightnessDelay = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private CancellationTokenSource? _page;
    private SystemAudio? _audio;
    private ConnectedBluetooth? _bluetooth;
    private bool _refreshing;
    private EventHandler? _applyBrightness;
    private NetworkAddressChangedEventHandler? _networkChanged;
    private bool _disposed;

    public DockUtilities(Display display, Action<SystemPage> openSystem, Action openSettings, Action position)
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        _display = display;
        _openSystem = openSystem;
        _openSettings = openSettings;
        _position = position;
        var root = new StackPanel();
        var heading = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
        var settings = Button("NexShell-Einstellungen", _openSettings, "⚙");
        DockPanel.SetDock(settings, Dock.Right);
        heading.Children.Add(settings);
        heading.Children.Add(new TextBlock
        {
            Text = Ui.Text("Schnellsteuerung"), FontWeight = FontWeights.SemiBold, FontSize = 15,
            VerticalAlignment = VerticalAlignment.Center
        });
        root.Children.Add(heading);
        var categories = new UniformGrid { Rows = 1 };
        foreach (var (page, label) in new[] { (Page.Sound, "Audio"), (Page.Connections, "Verbindungen"), (Page.Display, "Anzeige") })
        {
            var tab = Button(label, () => ShowPage(page));
            _tabs.Add(tab);
            categories.Children.Add(tab);
        }
        var rail = new Border { Child = categories, CornerRadius = new CornerRadius(17),
            Padding = new Thickness(4), Margin = new Thickness(0, 2, 0, 11) };
        rail.SetResourceReference(Border.BackgroundProperty, "Raised");
        root.Children.Add(rail);
        root.Children.Add(_body);
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        ShowPage(Page.Sound);
    }

    private void ShowPage(Page page)
    {
        ReleasePage();
        _page = new();
        var token = _page.Token;
        foreach (var tab in _tabs) tab.Background = System.Windows.Media.Brushes.Transparent;
        _tabs[(int)page].SetResourceReference(Control.BackgroundProperty, "AccentFill");
        _body.Children.Clear();
        switch (page)
        {
            case Page.Sound: Sound(token); break;
            case Page.Connections: Connections(token); break;
            case Page.Display: _ = Displays(token); break;
        }
        _position();
    }

    private void Sound(CancellationToken token)
    {
        var value = Line("");
        var slider = new Slider { Minimum = 0, Maximum = 100, IsMoveToPointEnabled = true, Margin = new Thickness(0, 5, 0, 6) };
        AutomationProperties.SetName(slider, Ui.Text("Systemlautstärke"));
        _body.Children.Add(slider);
        var footer = new WrapPanel();
        var mute = Button("Stumm", () =>
        {
            if (_audio?.Read() is { } current) _audio.SetMuted(!current.Muted);
        });
        footer.Children.Add(mute);
        footer.Children.Add(Button("Windows-Soundeinstellungen", () => _openSystem(SystemPage.Sound)));
        _body.Children.Add(footer);
        try
        {
            _audio = new SystemAudio(() => Post(token, () => Refresh(rebind: true)), () => Post(token, () => Refresh(rebind: false)));
        }
        catch (COMException) { }
        slider.ValueChanged += (_, e) =>
        {
            if (!_refreshing && !token.IsCancellationRequested)
            {
                _audio?.SetVolume((int)Math.Round(e.NewValue));
                Refresh(rebind: false);
            }
        };
        Refresh(rebind: true);

        void Refresh(bool rebind)
        {
            var state = rebind ? _audio?.Rebind() : _audio?.Read();
            slider.IsEnabled = mute.IsEnabled = state is not null;
            _refreshing = true;
            if (state is not null) slider.Value = state.Percent;
            _refreshing = false;
            value.Text = state is null ? Ui.Text("Keine Audioausgabe verfügbar")
                : Ui.Format("Standardausgabe · {0} %", state.Percent);
            mute.Content = Ui.Text(state?.Muted == true ? "Ton einschalten" : "Stumm");
            AutomationProperties.SetName(mute, mute.Content.ToString());
        }
    }

    private void Connections(CancellationToken token)
    {
        var network = Line(Ui.Text("Netzwerkstatus wird geladen …"));
        _body.Children.Add(Button("Windows-Netzwerkeinstellungen", () => _openSystem(SystemPage.Network)));
        var bluetooth = Line(Ui.Text("Bluetooth-Status wird geladen …"));
        _body.Children.Add(Button("Windows-Bluetooth-Einstellungen", () => _openSystem(SystemPage.Bluetooth)));
        try
        {
            _bluetooth = new ConnectedBluetooth(action => Post(token, action));
            _bluetooth.Changed += snapshot =>
            {
                if (!snapshot.Ready || token.IsCancellationRequested) return;
                bluetooth.Text = snapshot.Devices.Length == 0 ? Ui.Text("Keine verbundenen Bluetooth-Geräte erkannt")
                    : Ui.Format("Bluetooth · {0} verbunden", snapshot.Devices.Length);
            };
            _bluetooth.Start();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            bluetooth.Text = Ui.Text("Bluetooth-Status nicht verfügbar");
        }
        bool reading = false, pending = false;
        async void Refresh()
        {
            if (reading) { pending = true; return; }
            reading = true;
            do
            {
                pending = false;
                await ReadNetwork(token, network);
            } while (pending && !token.IsCancellationRequested);
            reading = false;
        }
        _networkChanged = (_, _) => Post(token, Refresh);
        NetworkChange.NetworkAddressChanged += _networkChanged;
        Refresh();
    }

    private async Task ReadNetwork(CancellationToken token, TextBlock output)
    {
        string status;
        try
        {
            var types = await Task.Run(() => NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up)
                .Select(adapter => adapter.NetworkInterfaceType).Distinct().ToArray(), token);
            bool wifi = types.Contains(NetworkInterfaceType.Wireless80211);
            bool ethernet = types.Any(type => type is NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet
                or NetworkInterfaceType.FastEthernetFx or NetworkInterfaceType.FastEthernetT);
            status = wifi && ethernet ? "WLAN und Ethernet aktiv" : wifi ? "WLAN-Adapter aktiv"
                : ethernet ? "Ethernet-Adapter aktiv" : "Kein aktiver WLAN- oder Ethernet-Adapter erkannt";
        }
        catch (OperationCanceledException) { return; }
        catch (NetworkInformationException) { status = "Netzwerkstatus nicht verfügbar"; }
        if (!token.IsCancellationRequested) output.Text = Ui.Text(status);
    }

    private async Task Displays(CancellationToken token)
    {
        var displays = NativeWindows.GetDisplays();
        Line(Ui.Format("{0} · {1} Bildschirme", _display.Name, displays.Count));
        if (SystemPower.Read() is { Percent: int percent } battery)
            Line(Ui.Format(battery.Charging ? "Akku · {0} % · lädt" : "Akku · {0} %", percent));
        var brightness = Line(Ui.Text("Helligkeit wird geprüft …"));
        _body.Children.Add(Button("Windows-Anzeigeeinstellungen", () => _openSystem(SystemPage.Display)));
        BrightnessStatus? state;
        try { state = await InternalBrightness.ReadAsync(_display.Id, token); }
        catch (OperationCanceledException) { return; }
        if (token.IsCancellationRequested) return;
        if (state is null)
        {
            brightness.Text = Ui.Text("Helligkeit für diesen Bildschirm nicht verfügbar");
            return;
        }
        brightness.Text = Ui.Format("Helligkeit · {0} %", state.Percent);
        var slider = new Slider { Minimum = 0, Maximum = 100, Value = state.Percent, IsMoveToPointEnabled = true, Margin = new Thickness(0, 4, 0, 5) };
        AutomationProperties.SetName(slider, Ui.Text("Bildschirmhelligkeit"));
        _body.Children.Insert(_body.Children.Count - 1, slider);
        bool writing = false;
        slider.ValueChanged += (_, _) =>
        {
            if (writing || token.IsCancellationRequested) return;
            _brightnessDelay.Stop();
            _brightnessDelay.Start();
        };
        _applyBrightness = async (_, _) =>
        {
            _brightnessDelay.Stop();
            int level = state.ClosestLevel(slider.Value);
            writing = true;
            try
            {
                bool changed = await InternalBrightness.WriteAsync(state, level, token);
                if (!token.IsCancellationRequested)
                    brightness.Text = changed ? Ui.Format("Helligkeit · {0} %", level) : Ui.Text("Helligkeit konnte nicht geändert werden");
            }
            catch (OperationCanceledException) { }
            finally
            {
                writing = false;
                if (!token.IsCancellationRequested && state.ClosestLevel(slider.Value) != level)
                    _brightnessDelay.Start();
            }
        };
        _brightnessDelay.Tick += _applyBrightness;
        _position();
    }

    private TextBlock Line(string text)
    {
        var line = new TextBlock { Text = text, Margin = new Thickness(0, 3, 0, 5), FontSize = 12, TextWrapping = TextWrapping.Wrap };
        line.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        _body.Children.Add(line);
        return line;
    }

    private static Button Button(string label, Action action, string? content = null)
    {
        var button = new Button { Content = content ?? Ui.Text(label), MinHeight = 28, FontSize = 12,
            Margin = new Thickness(0, 0, 4, 3), Padding = new Thickness(8, 3, 8, 3), HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(button, Ui.Text(label));
        button.Click += (_, _) => action();
        return button;
    }

    private void Post(CancellationToken token, Action action)
    {
        if (!token.IsCancellationRequested && !Dispatcher.HasShutdownStarted)
            Dispatcher.BeginInvoke(() => { if (!token.IsCancellationRequested) action(); });
    }

    private void ReleasePage()
    {
        _page?.Cancel();
        _page?.Dispose();
        _page = null;
        _audio?.Dispose();
        _audio = null;
        _bluetooth?.Dispose();
        _bluetooth = null;
        _brightnessDelay.Stop();
        if (_applyBrightness is not null) _brightnessDelay.Tick -= _applyBrightness;
        _applyBrightness = null;
        if (_networkChanged is not null) NetworkChange.NetworkAddressChanged -= _networkChanged;
        _networkChanged = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ReleasePage();
        Content = null;
    }
}
