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
    private readonly StackPanel _root = new() { Margin = IslandParts.Insets };
    private readonly TextBlock _title;
    private readonly TextBlock _capture;
    private readonly TextBlock _details;
    private readonly TextBlock _memory;
    private readonly TextBlock _sensor;
    private readonly TextBlock _summary;
    private readonly TextBlock _graphTitle;

    private readonly Button _session;
    private readonly Button _preferred;
    private readonly WrapPanel _adapterButtons;
    private readonly Plot _plot = new();
    private readonly TextBlock _cpuDetails;
    private GamingMetric? _metric;
    private string? _gpuSet;
    private bool _hardwareDetails;
    private int _textPercent = 100;
    private int _width = 535;
    private readonly Dictionary<Button, GamingMetric?> _metricButtons = [];
    public int PreferredHeight { get; private set; } = 323;
    public event Action? LayoutChanged;

    public GamingPanel(GamingWorkspace work, Action back)
    {
        _work = work;
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _root };
        _title = IslandParts.Title("Performance");
        _capture = Text(null, "", 12, false);
        _capture.TextWrapping = TextWrapping.NoWrap;
        _capture.TextTrimming = TextTrimming.CharacterEllipsis;
        _capture.MaxWidth = 260;
        _capture.Margin = new Thickness(0);
        _title.Tag = 15;
        _root.Children.Add(IslandParts.Header(_title, _capture));

        var live = IslandParts.Group(_root);
        var readings = new StackPanel { Margin = new Thickness(8, 4, 8, 2) };
        live.Children.Add(readings);
        _details = Text(readings, "", 16, true);
        _graphTitle = Text(readings, "", 11, false);
        AutomationProperties.SetName(_plot, Ui.Text("Performance-Verlauf"));
        readings.Children.Add(_plot);
        var metrics = new WrapPanel();
        live.Children.Add(metrics);
        foreach (var (metric, label) in new (GamingMetric?, string)[]
        {
            (null,"Frametime"), (GamingMetric.Fps,"FPS"), (GamingMetric.Cpu,"CPU"), (GamingMetric.Gpu,"GPU"),
            (GamingMetric.Ram,"RAM"), (GamingMetric.Vram,"VRAM"), (GamingMetric.Temperature,"Temperatur")
        })
            _metricButtons.Add(Button(metrics, label, () => { _metric = metric; Refresh(); }), metric);

        var system = IslandParts.Group(_root, 10);
        var values = new StackPanel { Margin = new Thickness(8, 4, 8, 2) };
        system.Children.Add(values);
        _memory = Text(values, "", 13, true);
        _sensor = Text(values, "", 11, false);
        _cpuDetails = Text(values, "", 11, false);
        _adapterButtons = new WrapPanel();
        system.Children.Add(_adapterButtons);

        _summary = Text(_root, "", 11, false);
        _summary.Margin = new Thickness(0, 8, 0, 0);
        var actions = IslandParts.Actions(_root);
        _session = Button(actions, "Messung starten", work.ToggleSession);
        _preferred = Button(actions, "Als Spiel merken", work.TogglePreferred);
        Button(actions, "Hardware-Details", () => { _hardwareDetails = !_hardwareDetails; Refresh(); });
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; back(); } };
        _work.Changed += Refresh;
        Refresh();
    }

    private static Button Button(Panel parent, string key, Action action) => IslandParts.Button(parent, Ui.Text(key), action);

    private static TextBlock Text(Panel? parent, string text, int size, bool strong)
    {
        var value = new SoftText { Text = text, FontSize = size, Tag = size,
            FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 3) };
        if (!strong) value.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        parent?.Children.Add(value);
        return value;
    }

    private void Refresh()
    {
        var latest = _work.Latest;
        var gpu = _work.Gpu;
        var frames = _work.Frames.Statistics;
        _session.Content = Ui.Text(_work.Measuring ? "Messung beenden" : "Messung starten");
        _title.Text = _work.Target?.Name ?? Ui.Text(_work.CaptureLabel);
        _capture.Visibility = _work.Target?.Name is null ? Visibility.Collapsed : Visibility.Visible;
        _capture.Text = Ui.Text(_work.CaptureLabel);
        _capture.ToolTip = _capture.Text;
        foreach (var (button, metric) in _metricButtons)
            IslandParts.Select(button, metric == _metric);
        _details.Text = Known(Numeric(_work.Fps, " FPS"), Numeric(_work.FrameMilliseconds, " ms"), "1% Low " + Numeric(frames?.LowOnePercent));
        _details.Visibility = _details.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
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
        bool measured = values.Any(value => value is not null);
        _graphTitle.Text = measured ? $"{metricLabel}    0 – {max:0.#} {unit}" : Ui.Format("{0}: noch keine Messwerte", metricLabel);
        _plot.Visibility = measured ? Visibility.Visible : Visibility.Collapsed;
        _plot.Set(values, max);

        string graphics = Known($"VRAM {Bytes(gpu?.DedicatedUsage)} / {Bytes(gpu?.DedicatedTotal)}", $"{Ui.Text("Temperatur")} {Numeric(gpu?.Temperature, " °C")}");
        _memory.Text = (Known($"CPU {Percent(latest?.Cpu.Usage)}", $"GPU {Percent(gpu?.Busy)}", $"RAM {Bytes(latest?.Ram?.Used)} / {Bytes(latest?.Ram?.Total)}")
            + (graphics.Length > 0 ? "\n" + graphics : "")).Trim();
        _memory.Visibility = _memory.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _sensor.Text = gpu is null ? Ui.Text("Keine GPU-Messquelle verfügbar") :
            Known(gpu.Name, $"3D {Percent(gpu.ThreeD)}", $"{Ui.Text("Gemeinsam")} {Bytes(gpu.SharedUsage)}");
        _preferred.IsEnabled = _work.Target is not null;
        _preferred.Content = Ui.Text(_work.Target is { } target && _work.Options.Preferred.Contains(target.Name, StringComparer.OrdinalIgnoreCase)
            ? "Nicht mehr als Spiel merken" : "Als Spiel merken");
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
        foreach (var label in Labels(_root))
            if (label.Tag is int baseline) label.FontSize = baseline * percent / 100d;
        FontSize = 12 * percent / 100d;
        UpdateHeight(notify: false);

        static IEnumerable<TextBlock> Labels(DependencyObject root)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
                if (child is TextBlock label) yield return label;
                else foreach (var nested in Labels(child)) yield return nested;
        }
    }

    internal int MeasuredHeight(int width)
    {
        _width = width;
        return PreferredHeight = IslandParts.Height(_root, width, 150, 425);
    }

    private void UpdateHeight(bool notify = true)
    {
        var height = IslandParts.Height(_root, _width, 150, 425);
        if (height == PreferredHeight) return;
        PreferredHeight = height;
        if (notify) LayoutChanged?.Invoke();
    }

    // Only what was measured is shown, never a row of dashes.
    private static string Known(params string[] parts) => string.Join("    ·    ", parts.Where(part => !part.Contains('—')));

    internal static string Percent(double? value) => Numeric(value, " %");
    internal static string Bytes(ulong? bytes) => bytes is ulong b ? $"{b / 1073741824d:N1} GiB" : "—";
    internal static string Numeric(double? value, string unit = "") => value is double d ? $"{d:0}{unit}" : "—";

    public void Dispose() => _work.Changed -= Refresh;

    internal sealed class Plot : FrameworkElement
    {
        private double?[] _values = [];
        private double _max;
        public Plot() { Height = 56; Margin = new Thickness(0, 0, 0, 4); }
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
