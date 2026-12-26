using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NexShell.Core;
using NexShell.Phone;
using QRCoder;

namespace NexShell.Desktop;

internal sealed class PhonePanel : UserControl, IDisposable
{
    private readonly PhoneWorkspace _work;
    private readonly ProductivityWorkspace _productivity;
    private readonly Action _back;
    private readonly Action _settings;
    private readonly StackPanel _content = new() { Margin = IslandParts.Insets };
    private readonly TextBlock _title = IslandParts.Title("Phone Connect");
    private int _width = 535;
    private readonly StackPanel _body = new();
    private readonly Dictionary<Guid, TextBlock> _progress = [];
    private TextBlock? _lifetime;
    private string? _layout;
    private bool _offers;
    private bool _disposed;
    public event Action? LayoutChanged;
    public bool Pairing => _work.Pairing;
    public int PreferredHeight => MeasuredHeight(_width);
    internal int MeasuredHeight(int width)
    {
        _width = width;
        return IslandParts.Height(_content, width, 120, 454);
    }

    public PhonePanel(PhoneWorkspace work, ProductivityWorkspace productivity, Action back, Action settings)
    {
        _work = work;
        _productivity = productivity;
        _back = back;
        _settings = settings;
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _content };
        _title.Tag = 15;
        _content.Children.Add(IslandParts.Header(_title, IslandParts.Button(null, Ui.Text("Einstellungen"), _settings, "IconSettings")));
        _content.Children.Add(_body);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; _back(); } };
        _work.Changed += Refresh;
        _productivity.Changed += ProductivityChanged;
        _content.SizeChanged += (_, e) => { if (e.HeightChanged) Dispatcher.BeginInvoke(() => { if (!_disposed) LayoutChanged?.Invoke(); }); };
        Refresh();
    }

    private void ProductivityChanged(ProductivityModule module)
    {
        if (module != ProductivityModule.Shelf || !_offers) return;
        _layout = null;
        Refresh();
    }

    private void Refresh()
    {
        if (_disposed) return;
        var offer = _work.Offer;
        var request = _work.Pending;
        var device = _work.Device;
        var items = _work.Items;
        string layout = string.Join('|', offer?.Token, request?.Code, device?.Name, device?.Permissions, _work.Starting, _work.Running,
            _work.Status, _offers, _work.HasSaved, string.Join(',', items.Select(i => (i.Id, i.State))));
        bool resize = layout != _layout;
        if (resize)
        {
            _layout = layout;
            _body.Children.Clear();
            _progress.Clear();
            _lifetime = null;
            _title.Text = request is not null ? Ui.Text("Verbindungsanfrage") : offer is not null ? Ui.Text("Smartphone verbinden")
                : device is not null ? Label(device.Name, device.Browser) : Ui.Text("Smartphone verbinden");
            if (request is not null) Request(request);
            else if (offer is not null) ShowQr(offer);
            else if (device is not null) ShowDevice(device, items);
            else Ready();
            if (_work.Status is { } message && !(_work.Help is not null && device is null)) Text(_body, Ui.Text(message), 11, muted: true);
            LayoutChanged?.Invoke();
        }
        if (_lifetime is not null)
        {
            if (offer is not null)
                _lifetime.Text = Ui.Format("QR-Code gültig für {0} s", Math.Max(0, (int)Math.Ceiling((offer.Expires - DateTimeOffset.UtcNow).TotalSeconds)));
            else if (device is not null)
                _lifetime.Text = Ui.Format("Verbunden seit {0:t}", device.Connected.ToLocalTime());
        }
        foreach (var item in items)
            if (_progress.TryGetValue(item.Id, out var output))
            {
                double rate = item.Sent / Math.Max(1, (DateTimeOffset.UtcNow - item.Created).TotalSeconds) / 1024;
                output.Text = item.Size > 0 ? Ui.Format("{0} % · {1:0} KiB/s", item.Sent * 100 / item.Size, rate) : Ui.Text("Wird übertragen");
            }
    }

    private void Ready()
    {
        var group = Group(_body);
        // A step that is still missing replaces the introduction, so there is one thing to read and one to do.
        bool step = _work.Help is not null && _work.Status is not null;
        Text(group, step ? Ui.Text(_work.Status!) : Ui.Text("Dateien schicken, Musik steuern und das Handy als Trackpad nutzen. QR-Code scannen, Code vergleichen, fertig."), 12, muted: !step);
        var row = Actions(group);
        if (_work.Starting) Button(row, "Abbrechen", () => _work.Stop("Kopplung abgebrochen"));
        else if (_work.Help is { } help)
        {
            Button(row, help.Label, help.Run);
            if (help.Retry is { } retry) Button(row, "Noch einmal versuchen", retry);
        }
        else if (_work.Status != "Bestätigung gesendet") Button(row, "QR-Code erzeugen", _work.StartPair);
        if (_work.Help is null && _work is { CanTravel: true, Starting: false, Running: false }) Button(row, "Von unterwegs mit Tailscale", () => _work.StartPair(true));
        if (_work.Running && _work.Status == "Bestätigung gesendet")
            Button(row, "Abbrechen", () => _work.Stop("Kopplung abgebrochen"));
    }

    // Without a name of its own a phone is called like its browser.
    private static string Label(string name, string browser) => name == browser ? Ui.Text(browser) : name + " · " + Ui.Text(browser);

    private void ShowQr(PairOffer offer)
    {
        var group = Group(_body);
        var sides = new DockPanel();
        group.Children.Add(sides);
        var side = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        if (_work.PairUri is { } address)
        {
            using var code = QRCodeGenerator.GenerateQrCode(address, QRCodeGenerator.ECCLevel.L);
            using var reader = new PngByteQRCode(code);
            // Whole pixels per module keep the code sharp.
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            using var stream = new MemoryStream(reader.GetGraphic(Math.Max(2, (int)(230 * scale / code.ModuleMatrix.Count))), writable: false);
            var image = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var display = new Image { Source = image, Width = image.PixelWidth / scale, Height = image.PixelHeight / scale, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 6, 8, 6) };
            RenderOptions.SetBitmapScalingMode(display, BitmapScalingMode.NearestNeighbor);
            AutomationProperties.SetName(display, Ui.Text("Kurzlebiger Phone-Connect-QR-Code"));
            DockPanel.SetDock(display, Dock.Left);
            sides.Children.Add(display);
        }
        sides.Children.Add(side);
        Text(side, Ui.Text("QR-Code mit der Smartphone-Kamera scannen"), 13, strong: true);
        if (_work.AtHome) Text(side, Ui.Text("Das Handy muss im selben WLAN sein. Nutze das nur in deinem eigenen Netz."), 12, muted: true);
        _lifetime = Text(side, "", 11, muted: true);
        var row = Actions(side);
        Button(row, "Neuer QR-Code", _work.StartPair);
        Button(row, "Kopplung abbrechen", () => _work.Stop("Kopplung abgebrochen"));
    }

    private void Request(PhoneRequest request)
    {
        var group = Group(_body);
        Text(group, Label(request.Name, request.Browser), 13, muted: true);
        Text(group, request.Code.Insert(3, " "), 36, strong: true);
        Text(group, Ui.Text("Nur bestätigen, wenn dein Telefon denselben Code zeigt."), 12, muted: true);
        // Confirming grants these rights at once, so they belong next to the button.
        var rights = Rights.Where(item => item.Permission != PhonePermission.Slides && _work.Options.Available.HasFlag(item.Permission)).ToArray();
        if (rights.Length > 0)
        {
            Caption(_body, "Das Handy darf danach");
            var list = Group(_body);
            foreach (var (_, label) in rights) Text(list, Ui.Text(label), 12);
            group = list;
        }
        var row = Actions(group);
        Button(row, "Gerät bestätigen", () => _work.Approve(request.Code));
        Button(row, "Ablehnen", _work.Reject);
    }

    private static readonly (PhonePermission Permission, string Label)[] Rights =
    [
        (PhonePermission.Upload, "Dateien vom Telefon empfangen"), (PhonePermission.Download, "Dateien ans Telefon senden"),
        (PhonePermission.Media, "Medienfernbedienung"), (PhonePermission.Trackpad, "Trackpad"),
        (PhonePermission.Slides, "PowerPoint-Folien steuern")
    ];

    private void ShowDevice(PhoneDevice device, PhoneTransfer[] items)
    {
        var session = Group(_body);
        _lifetime = Text(session, "", 11, muted: true);
        Button(Actions(session), "Verbindung trennen", () => _work.Stop("Sitzung beendet"));
        Caption(_body, "Berechtigungen");
        var rights = Group(_body);
        if (_work.Options.Available == PhonePermission.None)
            Text(rights, Ui.Text("Funktionsfreigaben im Settings Center aktivieren."), 12, muted: true);
        foreach (var (permission, label) in Rights)
        {
            if (!_work.Options.Available.HasFlag(permission)) continue;
            var toggle = new CheckBox { Content = Ui.Text(label), IsChecked = device.Permissions.HasFlag(permission), Margin = new Thickness(10, 3, 10, 3) };
            toggle.Click += (_, _) =>
            {
                _work.ChangeGrant(permission, toggle.IsChecked == true);
                toggle.IsChecked = _work.Device?.Permissions.HasFlag(permission) == true;
            };
            rights.Children.Add(toggle);
        }

        if (device.Permissions.HasFlag(PhonePermission.Download))
            Button(Actions(rights), _offers ? "Dateiablage schließen" : "Aus Dateiablage anbieten", () => { _offers = !_offers; Refresh(); });
        if (_offers && device.Permissions.HasFlag(PhonePermission.Download))
        {
            if (_productivity.Shelf.Length == 0) Text(rights, Ui.Text("Die Dateiablage ist leer."), 11, muted: true);
            foreach (var path in _productivity.Shelf)
                Button(rights, System.IO.Path.GetFileName(path), () => _work.OfferFile(path), localize: false);
        }
        if (items.Length == 0) return;
        Caption(_body, "Übertragungen");
        var transfers = Group(_body);
        foreach (var item in items)
        {
            var name = Text(transfers, item.Name, 12, strong: true);
            name.TextWrapping = TextWrapping.NoWrap;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.ToolTip = item.Name;
            var row = Actions(transfers);
            var direction = IslandParts.Glyph(IslandParts.Icon(item.Direction == TransferDirection.Incoming ? "IconFolder" : "IconExport"), 13);
            direction.Margin = new Thickness(10, 0, 6, 0);
            row.Children.Add(direction);
            var description = Text(row, Ui.Text(State(item.State)), 11, muted: true);
            if (item.State == TransferState.Active) _progress[item.Id] = description;
            if (item.State == TransferState.Review) Button(row, "Annehmen und speichern", () => _work.Save(item.Id));
            if (item.State is TransferState.Active or TransferState.Waiting or TransferState.Review)
                Button(row, item.State == TransferState.Review ? "Ablehnen" : "Abbrechen", () => _work.CancelTransfer(item.Id));
        }
        if (_work.HasSaved) Button(Actions(_body), "Empfangsordner öffnen", _work.OpenFolder);
    }

    private static StackPanel Group(Panel parent) => IslandParts.Group(parent);

    private void Caption(Panel parent, string key)
    {
        var caption = Text(parent, Ui.Text(key), 12, muted: true, strong: true);
        caption.Margin = new Thickness(0, 10, 0, 4);
    }

    private static string State(TransferState state) => state switch
    {
        TransferState.Active => "Wird übertragen", TransferState.Complete => "Abgeschlossen",
        TransferState.Cancelled => "Abgebrochen", TransferState.Failed => "Fehlgeschlagen",
        TransferState.Review => "Wartet auf Annahme", TransferState.Saving => "Wird gespeichert", _ => "Wartet"
    };

    private static WrapPanel Actions(Panel parent) => IslandParts.Actions(parent, 2);

    private Button Button(Panel parent, string label, Action run, bool localize = true)
    {
        var title = localize ? Ui.Text(label) : label;
        var button = IslandParts.Button(parent, title, run);
        button.Content = new SoftText { Text = title, TextTrimming = TextTrimming.CharacterEllipsis };
        button.MaxWidth = 448;
        button.HorizontalAlignment = HorizontalAlignment.Left;
        return button;
    }

    private double _scale = 1;
    public void SetTextScale(int percent)
    {
        if (Math.Abs(_scale - percent / 100d) < .001) return;
        _scale = percent / 100d;
        FontSize = 12 * _scale;
        UpdateLabels(_body);
    }

    private void UpdateLabels(Panel panel)
    {
        foreach (var item in panel.Children)
            if (item is TextBlock { Tag: int value } label) label.FontSize = value * _scale;
            else if (item is Panel child) UpdateLabels(child);
            else if (item is Border { Child: Panel inner }) UpdateLabels(inner);
    }

    private TextBlock Text(Panel parent, string value, int size, bool muted = false, bool strong = false)
    {
        var block = new SoftText { Text = value, FontSize = size * _scale, Tag = size,
            FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap,
            Margin = parent is WrapPanel ? new Thickness(0, 0, 8, 0) : new Thickness(10, 3, 10, 3), VerticalAlignment = VerticalAlignment.Center };
        if (muted) block.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        parent.Children.Add(block);
        return block;
    }

    public void Dispose()
    {
        _disposed = true;
        _work.Changed -= Refresh;
        _productivity.Changed -= ProductivityChanged;
    }
}
