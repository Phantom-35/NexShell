using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NexShell.Core;

namespace NexShell.Desktop;

internal sealed class GamingPanel : UserControl, IDisposable
{
    private readonly GamingWorkspace _work;
    private readonly StackPanel _root = new() { Margin = new Thickness(18, 0, 18, 9) };
    private readonly TextBlock _title;
    private readonly TextBlock _capture;
    private readonly TextBlock _details;
    private readonly TextBlock _memory;
    private readonly TextBlock _sensor;
    private readonly TextBlock _summary;
    private readonly TextBlock _graphTitle;
    private readonly Button _gaming;
    private readonly Button _session;
    private readonly Button _preferred;
    private readonly WrapPanel _adapterButtons;
    private readonly Plot _plot = new();
    private readonly TextBlock _cpuDetails;
    private GamingMetric? _metric;
    private string? _gpuSet;
    private bool _hardwareDetails;
    private int _textPercent = 100;
    public int PreferredHeight { get; private set; } = 323;
    public event Action? LayoutChanged;

    public GamingPanel(GamingWorkspace work, Action back)
    {
        _work = work;
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _root };
        Content = scroll;
        Loaded += (_, _) => { if (TryFindResource("IslandWidgetScrollBar") is Style style) scroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = style; };
        var nav = Row();
        Button(nav, "Zurück zu Medien", back);
        _gaming = Button(nav, "Gaming umschalten", work.ToggleGaming);
        _session = Button(nav, "Messung starten", work.ToggleSession);
        _title = Text("Performance", 19, true);
        _capture = Text("", 11, false);
        _details = Text("", 16, true);
        _graphTitle = Text("", 11, false);
        AutomationProperties.SetName(_plot, Ui.Text("Performance-Verlauf"));
        _root.Children.Add(_plot);
        var metrics = Row();
        foreach (var (metric, label) in new (GamingMetric?, string)[]
        {
            (null,"Frametime"), (GamingMetric.Fps,"FPS"), (GamingMetric.Cpu,"CPU"), (GamingMetric.Gpu,"GPU"),
            (GamingMetric.Ram,"RAM"), (GamingMetric.Vram,"VRAM"), (GamingMetric.Temperature,"Temperatur")
        })
            Button(metrics, label, () => { _metric = metric; Refresh(); });
        _memory = Text("", 12, true);
        _sensor = Text("", 11, false);
        var actions = Row();
        _preferred = Button(actions, "Anwendung merken", work.TogglePreferred);
        Button(actions, "Hardware-Details", () => { _hardwareDetails = !_hardwareDetails; Refresh(); });
        _cpuDetails = Text("", 11, false);
        _adapterButtons = Row();
        _summary = Text("", 11, false);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; back(); } };
        _work.Changed += Refresh;
        Refresh();
    }

    private WrapPanel Row()
    {
        var row = new WrapPanel { Margin = new Thickness(0, 3, 0, 3) };
        _root.Children.Add(row);
        return row;
    }

    private static Button Button(Panel parent, string key, Action action)
    {
        var button = new Button { Content = Ui.Text(key), MinHeight = 27, Padding = new Thickness(7, 2, 7, 2), Margin = new Thickness(0, 0, 4, 3) };
        button.SetResourceReference(StyleProperty, "TextAction");
        button.Click += (_, _) => action();
        parent.Children.Add(button);
        return button;
    }

    private TextBlock Text(string text, int size, bool strong)
    {
        var value = new TextBlock { Text = text, FontSize = size, Tag = size,
            FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 3) };
        if (!strong) value.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        _root.Children.Add(value);
        return value;
    }

    private void Refresh()
    {
        var latest = _work.Latest;
        var gpu = _work.Gpu;
        var frames = _work.Frames.Statistics;
        _gaming.IsEnabled = _work.Options.Gaming;
        _gaming.Content = Ui.Text(_work.Active ? "Gaming aus" : "Gaming ein");
        _session.Content = Ui.Text(_work.Measuring ? "Messung beenden" : "Messung starten");
        _title.Text = _work.Target?.Name is { } name ? Ui.Format("Performance · {0}", name) : "Performance";
        _capture.Text = Ui.Text(_work.CaptureLabel);
        _details.Text = $"{Numeric(_work.Fps, " FPS")}     ·     {Numeric(_work.FrameMilliseconds, " ms")}     ·     1% Low {Numeric(frames?.LowOnePercent)}";
        var history = _work.History;
        var values = _metric switch
        {
            GamingMetric.Cpu => history.Select(i => i.Cpu).ToArray(),
            GamingMetric.Gpu => history.Select(i => i.Adapter == gpu?.Id ? i.Gpu : null).ToArray(),
            GamingMetric.Ram => history.Select(i => i.Ram).ToArray(),
            GamingMetric.Vram => history.Select(i => i.Adapter == gpu?.Id ? i.Vram : null).ToArray(),
            GamingMetric.Temperature => history.Select(i => i.Adapter == gpu?.Id ? i.Temperature : null).ToArray(),
            GamingMetric.Fps => history.Select(i => i.Fps).ToArray(),
            _ => _work.Frames.Recent.Select(x => (double?)x).ToArray()
        };
        bool percent = _metric is GamingMetric.Cpu or GamingMetric.Gpu or GamingMetric.Ram or GamingMetric.Vram;
        double max = percent ? Math.Max(100, values.OfType<double>().DefaultIfEmpty().Max())
            : _metric == GamingMetric.Temperature ? 120 : _metric == GamingMetric.Fps ? Math.Max(60, values.OfType<double>().DefaultIfEmpty().Max())
                : Math.Max(33.3, values.OfType<double>().DefaultIfEmpty().Max());
        string unit = percent ? "%" : _metric == GamingMetric.Temperature ? "°C" : _metric == GamingMetric.Fps ? "FPS" : "ms";
        string metricLabel = _metric switch
        {
            GamingMetric.Temperature => Ui.Text("Temperatur"),
            null => "Frametime",
            _ => _metric.ToString()!.ToUpperInvariant()
        };
        _graphTitle.Text = $"{metricLabel}    0 – {max:0.#} {unit}";
        _plot.Set(values, max);

        _memory.Text = $"CPU {Percent(latest?.Cpu.Usage)}    ·    GPU {Percent(gpu?.Busy)}    ·    RAM {Bytes(latest?.Ram?.Used)} / {Bytes(latest?.Ram?.Total)}\n"
            + $"VRAM {Bytes(gpu?.DedicatedUsage)} / {Bytes(gpu?.DedicatedTotal)}    ·    {Ui.Text("Temperatur")} {Numeric(gpu?.Temperature, " °C")}";
        _sensor.Text = gpu is null ? Ui.Text("Keine GPU-Messquelle verfügbar") :
            $"{gpu.Name}    ·    3D {Percent(gpu.ThreeD)}    ·    {Ui.Text("Gemeinsam")} {Bytes(gpu.SharedUsage)}";
        _preferred.IsEnabled = _work.Target is not null;
        _preferred.Content = Ui.Text(_work.Target is { } target && _work.Options.Preferred.Contains(target.Name, StringComparer.OrdinalIgnoreCase)
            ? "Anwendung nicht mehr merken" : "Anwendung merken");
        _cpuDetails.Visibility = _adapterButtons.Visibility = _hardwareDetails ? Visibility.Visible : Visibility.Collapsed;
        _cpuDetails.Text = $"{latest?.Cpu.Model ?? "CPU"}    ·    {Ui.Text("Logische Kerne")} {(latest?.Cpu.Cores.Length is > 0 ? latest.Cpu.Cores.Length.ToString() : "—")}\n"
            + (latest?.Cpu.Cores is { Length: > 0 } cores ? string.Join("  ", cores.Select(n => $"{n:0}%")) + "\n" : "")
            + $"{Ui.Text("Aktive Anwendung")}  CPU {Percent(latest?.Cpu.ProcessUsage)}  RAM {Bytes(latest?.Cpu.ProcessWorkingSet)}\n"
            + $"{Ui.Text("Physischer RAM verfügbar")} {Bytes(latest?.Ram?.Available)}    ·    {Ui.Text("Gemeinsam maximal")} {Bytes(gpu?.SharedLimit)}\n"
            + $"{Ui.Text("GPU-Takt")} {Numeric(gpu?.ClockMHz, " MHz")}    ·    {Ui.Text("GPU-Leistung")} {Numeric(gpu?.PowerW, " W")}    ·    {Ui.Text("Lüfter")} {Numeric(gpu?.FanPercent, " %")}";
        var gpus = latest?.Gpus ?? [];
        string key = string.Join('|', gpus.Select(item => item.Id)) + ":" + _work.Options.Adapter;
        if (_gpuSet != key)
        {
            _gpuSet = key;
            _adapterButtons.Children.Clear();
            if (gpus.Length > 1)
            {
                Button(_adapterButtons, "GPU automatisch", () => _work.SetAdapter(null));
                foreach (var item in gpus)
                {
                    var button = Button(_adapterButtons, item.Name, () => _work.SetAdapter(item.Id));
                    button.IsEnabled = item.Id != _work.Options.Adapter;
                }
            }
        }
        _summary.Text = _work.Measuring ? Ui.Text("Messung läuft") : _work.Summary is { } s
            ? Ui.Format("Messung · {0} s · {1}", s.Duration.TotalSeconds.ToString("0"), s.Target ?? Ui.Text("System"))
                + (s.Frames is { } f ? $"\nØ {Numeric(f.AverageFps, " FPS")} · 1% Low {Numeric(f.LowOnePercent)} · Ø {Numeric(1000 / f.AverageFps, " ms")} · Max {Numeric(f.MaxMilliseconds, " ms")}" : "")
                + $"\nØ CPU {Percent(s.AverageCpu)} · Ø GPU {Percent(s.AverageGpu)} · RAM {Bytes(s.PeakRam)} · VRAM {Bytes(s.PeakVram)} · {Numeric(s.PeakTemperature, " °C")}"
            : "";
        _summary.Visibility = _summary.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateHeight();
    }

    public void TextScale(int percent)
    {
        if (_textPercent == percent) return;
        _textPercent = percent;
        foreach (var child in _root.Children.OfType<TextBlock>())
            if (child.Tag is int baseline) child.FontSize = baseline * percent / 100d;
        foreach (var button in _root.Children.OfType<Panel>().SelectMany(row => row.Children.OfType<Button>()))
            button.FontSize = 12 * percent / 100d;
        UpdateHeight(notify: false);
    }

    private void UpdateHeight(bool notify = true)
    {
        int details = _hardwareDetails ? 100 : 0;
        int session = _work.Measuring ? 21 : _work.Summary is { } summary ? summary.Frames is null ? 40 : 53 : 0;
        int height = (323 + details + session) * _textPercent / 100;
        if (height == PreferredHeight) return;
        PreferredHeight = height;
        if (notify) LayoutChanged?.Invoke();
    }

    internal static string Percent(double? value) => Numeric(value, " %");
    internal static string Bytes(ulong? bytes) => bytes is ulong b ? $"{b / 1073741824d:N1} GiB" : "—";
    internal static string Numeric(double? value, string unit = "") => value is double d ? $"{d:0}{unit}" : "—";

    public void Dispose() => _work.Changed -= Refresh;

    internal sealed class Plot : FrameworkElement
    {
        private double?[] _values = [];
        private double _max;
        public Plot() { Height = 62; Margin = new Thickness(0, 0, 0, 4); }
        public void Set(double?[] values, double max) { _values = values; _max = max; InvalidateVisual(); }
        protected override void OnRender(DrawingContext dc)
        {
            var accent = TryFindResource("Accent") as Brush ?? Brushes.Silver;
            var outline = TryFindResource("Outline") as Brush ?? Brushes.Gray;
            dc.DrawLine(new Pen(outline, 1), new Point(1, ActualHeight - 1), new Point(ActualWidth, ActualHeight - 1));
            dc.DrawLine(new Pen(outline, .6), new Point(1, ActualHeight / 2), new Point(ActualWidth, ActualHeight / 2));
            if (_values.Length < 2 || _max <= 0) return;
            var pen = new Pen(accent, 1.3);
            Point? previous = null;
            for (int i = 0; i < _values.Length; i++)
            {
                if (_values[i] is not double value) { previous = null; continue; }
                var point = new Point(i * (ActualWidth - 1) / (_values.Length - 1), (ActualHeight - 2) * (1 - Math.Clamp(value / _max, 0, 1)) + 1);
                if (previous is Point last) dc.DrawLine(pen, last, point);
                previous = point;
            }
        }
    }
}
