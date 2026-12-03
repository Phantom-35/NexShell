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
    private readonly StackPanel _content = new() { Margin = new Thickness(18, 1, 18, 10) };
    private readonly StackPanel _body = new();
    private readonly Dictionary<Guid, TextBlock> _progress = [];
    private TextBlock? _lifetime;
    private string? _layout;
    private bool _offers;
    private bool _disposed;
    public event Action? LayoutChanged;
    public bool Pairing => _work.Pairing;
    public int PreferredHeight => _work.Device is not null ? 454 : _work.Offer is not null ? 346 : _work.Pending is not null ? 270 : 210;

    public PhonePanel(PhoneWorkspace work, ProductivityWorkspace productivity, Action back, Action settings)
    {
        _work = work;
        _productivity = productivity;
        _back = back;
        _settings = settings;
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _content };
        Content = scroll;
        Loaded += (_, _) => { if (TryFindResource("IslandWidgetScrollBar") is Style style) scroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = style; };
        var line = new Border { Height = 1 };
        line.SetResourceReference(Border.BackgroundProperty, "Outline");
        _content.Children.Add(line);
        var nav = Actions(_content);
        Button(nav, "Zurück zur Island", _back);
        Button(nav, "Einstellungen", _settings);
        _content.Children.Add(_body);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; _back(); } };
        _work.Changed += Refresh;
        _productivity.Changed += ProductivityChanged;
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
            if (request is not null) Request(request);
            else if (offer is not null) ShowQr(offer);
            else if (device is not null) ShowDevice(device, items);
            else Ready();
            if (_work.Status is { } message) Text(_body, Ui.Text(message), 11, muted: true);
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
        Text(_body, Ui.Text("Smartphone verbinden"), 21, strong: true);
        Text(_body, Ui.Text("Öffne die lokale Seite per QR-Code und bestätige das Gerät hier. Die Verbindung erfordert vertrauenswürdiges HTTPS."), 12, muted: true);
        var row = Actions(_body);
        if (_work.Starting) Button(row, "Abbrechen", () => _work.Stop("Kopplung abgebrochen"));
        else if (_work.Status != "Bestätigung gesendet") Button(row, "QR-Code erzeugen", _work.StartPair);
        if (_work.Running && _work.Status == "Bestätigung gesendet")
            Button(row, "Abbrechen", () => _work.Stop("Kopplung abgebrochen"));
    }

    private void ShowQr(PairOffer offer)
    {
        Text(_body, Ui.Text("QR-Code mit der Smartphone-Kamera scannen"), 15, strong: true);
        if (_work.PairUri is { } address)
        {
            using var code = QRCodeGenerator.GenerateQrCode(address, QRCodeGenerator.ECCLevel.M);
            using var reader = new PngByteQRCode(code);
            using var stream = new MemoryStream(reader.GetGraphic(5), writable: false);
            var image = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var display = new Image { Source = image, Width = 194, Height = 194, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 3, 0, 4) };
            RenderOptions.SetBitmapScalingMode(display, BitmapScalingMode.NearestNeighbor);
            AutomationProperties.SetName(display, Ui.Text("Kurzlebiger Phone-Connect-QR-Code"));
            _body.Children.Add(display);
        }
        _lifetime = Text(_body, "", 11, muted: true);
        var row = Actions(_body);
        Button(row, "Neuer QR-Code", _work.StartPair);
        Button(row, "Kopplung abbrechen", () => _work.Stop("Kopplung abgebrochen"));
    }

    private void Request(PhoneRequest request)
    {
        Text(_body, Ui.Text("Verbindungsanfrage"), 20, strong: true);
        Text(_body, request.Name + " · " + Ui.Text(request.Browser), 13, muted: true);
        Text(_body, request.Code.Insert(3, " "), 36, strong: true);
        Text(_body, Ui.Text("Nur bestätigen, wenn dein Telefon denselben Code zeigt."), 12, muted: true);
        var row = Actions(_body);
        Button(row, "Gerät bestätigen", () => _work.Approve(request.Code));
        Button(row, "Ablehnen", _work.Reject);
    }

    private void ShowDevice(PhoneDevice device, PhoneTransfer[] items)
    {
        Text(_body, device.Name + " · " + Ui.Text(device.Browser), 20, strong: true);
        _lifetime = Text(_body, "", 11, muted: true);
        Button(Actions(_body), "Verbindung trennen", () => _work.Stop("Sitzung beendet"));
        Text(_body, Ui.Text("Berechtigungen"), 14, strong: true);
        if (_work.Options.Available == PhonePermission.None)
            Text(_body, Ui.Text("Funktionsfreigaben im Settings Center aktivieren."), 12, muted: true);
        foreach (var (permission, label) in new (PhonePermission, string)[]
        {
            (PhonePermission.Upload, "Dateien vom Telefon empfangen"), (PhonePermission.Download, "Dateien ans Telefon senden"),
            (PhonePermission.Media, "Medienfernbedienung"), (PhonePermission.Trackpad, "Trackpad"),
            (PhonePermission.Slides, "PowerPoint-Folien steuern")
        })
        {
            if (!_work.Options.Available.HasFlag(permission)) continue;
            var toggle = new CheckBox { Content = Ui.Text(label), IsChecked = device.Permissions.HasFlag(permission), Margin = new Thickness(0, 2, 0, 2) };
            toggle.Click += (_, _) =>
            {
                _work.ChangeGrant(permission, toggle.IsChecked == true);
                toggle.IsChecked = _work.Device?.Permissions.HasFlag(permission) == true;
            };
            _body.Children.Add(toggle);
        }

        if (device.Permissions.HasFlag(PhonePermission.Download))
            Button(Actions(_body), _offers ? "Dateiablage schließen" : "Aus Dateiablage anbieten", () => { _offers = !_offers; Refresh(); });
        if (_offers && device.Permissions.HasFlag(PhonePermission.Download))
        {
            if (_productivity.Shelf.Length == 0) Text(_body, Ui.Text("Die Dateiablage ist leer."), 11, muted: true);
            foreach (var path in _productivity.Shelf)
                Button(_body, System.IO.Path.GetFileName(path), () => _work.OfferFile(path), localize: false);
        }
        if (items.Length == 0) return;
        Text(_body, Ui.Text("Übertragungen"), 14, strong: true);
        foreach (var item in items)
        {
            Text(_body, (item.Direction == TransferDirection.Incoming ? "↓ " : "↑ ") + item.Name, 12, strong: true);
            var row = Actions(_body);
            var description = Text(row, Ui.Text(State(item.State)), 11, muted: true);
            if (item.State == TransferState.Active) _progress[item.Id] = description;
            if (item.State == TransferState.Review) Button(row, "Annehmen und speichern", () => _work.Save(item.Id));
            if (item.State is TransferState.Active or TransferState.Waiting or TransferState.Review)
                Button(row, item.State == TransferState.Review ? "Ablehnen" : "Abbrechen", () => _work.CancelTransfer(item.Id));
        }
        if (_work.HasSaved) Button(Actions(_body), "Empfangsordner öffnen", _work.OpenFolder);
    }

    private static string State(TransferState state) => state switch
    {
        TransferState.Active => "Wird übertragen", TransferState.Complete => "Abgeschlossen",
        TransferState.Cancelled => "Abgebrochen", TransferState.Failed => "Fehlgeschlagen",
        TransferState.Review => "Wartet auf Annahme", TransferState.Saving => "Wird gespeichert", _ => "Wartet"
    };

    private static WrapPanel Actions(Panel parent)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 4, 0, 3) };
        parent.Children.Add(row);
        return row;
    }

    private Button Button(Panel parent, string label, Action run, bool localize = true)
    {
        var title = localize ? Ui.Text(label) : label;
        var content = new TextBlock { Text = title, TextTrimming = TextTrimming.CharacterEllipsis };
        var button = new Button { Content = content, MinHeight = 28, Padding = new Thickness(7, 2, 7, 2), MaxWidth = 448,
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 1, 5, 1) };
        button.SetResourceReference(StyleProperty, "TextAction");
        AutomationProperties.SetName(button, title);
        button.Click += (_, _) => run();
        parent.Children.Add(button);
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
    }

    private TextBlock Text(Panel parent, string value, int size, bool muted = false, bool strong = false)
    {
        var block = new TextBlock { Text = value, FontSize = size * _scale, Tag = size,
            FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 5, 2) };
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
