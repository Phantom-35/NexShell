using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using NexShell.Core;

namespace NexShell.Desktop;

/// <summary>Live values in one row. A click on a value draws its course below.</summary>
internal sealed class GamingPanel : UserControl, IDisposable, IIslandPage
{
    private sealed record Reading(GamingMetric? Metric, string Label, Button Cell, TextBlock Value, TextBlock Name);

    private readonly GamingWorkspace _work;
    private readonly StackPanel _root = new() { Margin = IslandParts.Insets };
    private readonly UniformGrid _values = new() { Rows = 1, Margin = new Thickness(-10, 2, -10, 10) };
    private readonly List<Reading> _readings = [];
    private readonly Plot _plot = new();
    private readonly TextBlock _scale = IslandParts.Muted(""), _source = IslandParts.Muted("", 13), _summary = IslandParts.Muted("", 13), _hardware = IslandParts.Muted("", 13);
    private readonly Button _session, _preferred, _more;
    private readonly WrapPanel _adapters = new() { Margin = new Thickness(0, 8, 0, 0) };
    private GamingMetric? _metric = GamingMetric.Cpu;
    private string? _gpuSet;
    private bool _details;
    private int _width = 500, _height;
    public event Action? LayoutChanged;
    public string? Detail => null;
    public UIElement? Actions => null;
    private readonly Action _back;
    public void Up() => _back();

    public GamingPanel(GamingWorkspace work, Action back)
    {
        (_work, _back) = (work, back);
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _root, Focusable = false };
        _root.Children.Add(_values);
        foreach (var (metric, label) in new (GamingMetric?, string)[]
        {
            (GamingMetric.Fps, "FPS"), (null, "Frametime"), (GamingMetric.Cpu, "CPU"), (GamingMetric.Gpu, "GPU"),
            (GamingMetric.Ram, "RAM"), (GamingMetric.Vram, "VRAM"), (GamingMetric.Temperature, "Temperatur")
        })
        {
            var value = new SoftText { FontSize = 22, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.NoWrap };
            value.SetResourceReference(TextBlock.FontFamilyProperty, "DisplayFont");
            value.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
            var name = IslandParts.Muted(Ui.Text(label));
            name.TextWrapping = TextWrapping.NoWrap;
            var stack = new StackPanel();
            stack.Children.Add(value);
            stack.Children.Add(name);
            var cell = new Button { Content = stack, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(10, 4, 4, 4), Height = 58 };
            cell.SetResourceReference(StyleProperty, "TextAction");
            cell.Click += (_, _) => { _metric = metric; Refresh(); };
            _values.Children.Add(cell);
            _readings.Add(new(metric, Ui.Text(label), cell, value, name));
        }
        AutomationProperties.SetName(_plot, Ui.Text("Performance-Verlauf"));
        _root.Children.Add(_plot);
        var below = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        _source.TextWrapping = _scale.TextWrapping = TextWrapping.NoWrap;
        _source.TextTrimming = TextTrimming.CharacterEllipsis;
        DockPanel.SetDock(_scale, Dock.Right);
        below.Children.Add(_scale);
        below.Children.Add(_source);
        _root.Children.Add(below);
        var actions = IslandParts.Actions(_root, 14);
        _session = IslandParts.Chip(actions, Ui.Text("Messung starten"), work.ToggleSession);
        _preferred = IslandParts.Chip(actions, Ui.Text("Als Spiel merken"), work.TogglePreferred);
        _more = IslandParts.Chip(actions, Ui.Text("Hardware-Details"), () => { _details = !_details; Refresh(); });
        foreach (var text in new[] { _summary, _hardware })
        {
            text.Margin = new Thickness(0, 8, 0, 0);
            text.LineHeight = 20;
            _root.Children.Add(text);
        }
        _root.Children.Add(_adapters);
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; back(); } };
        _work.Changed += Refresh;
        Refresh();
    }

    private static void Say(Button chip, string text)
    {
        if (chip.Content is SoftText label) label.Text = text;
        AutomationProperties.SetName(chip, text);
    }

    private void Refresh()
    {
        var latest = _work.Latest;
        var gpu = _work.Gpu;
        foreach (var reading in _readings)
        {
            string value = reading.Metric switch
            {
                GamingMetric.Fps => Numeric(_work.Fps), null => Numeric(_work.FrameMilliseconds, " ms"), GamingMetric.Cpu => Percent(latest?.Cpu.Usage),
                GamingMetric.Gpu => Percent(gpu?.Busy), GamingMetric.Ram => Percent(latest?.Ram?.Usage), GamingMetric.Vram => Percent(gpu?.DedicatedPercent),
                _ => Numeric(gpu?.Temperature, " °C")
            };
            // Only what was measured is shown. The processor is always there.
            // Before the first measurement every value keeps its place, so none jumps in later.
            bool known = !value.Contains('—') || reading.Metric == GamingMetric.Cpu ||
                latest is null && reading.Metric is (GamingMetric.Gpu or GamingMetric.Ram or GamingMetric.Vram or GamingMetric.Temperature);
            reading.Cell.Visibility = known ? Visibility.Visible : Visibility.Collapsed;
            if (!known && _metric == reading.Metric) _metric = GamingMetric.Cpu;
            reading.Value.Text = value;
            AutomationProperties.SetName(reading.Cell, $"{reading.Label} {value}");
        }
        foreach (var reading in _readings)
        {
            bool chosen = reading.Metric == _metric;
            reading.Name.SetResourceReference(TextBlock.ForegroundProperty, chosen ? "Accent" : "Muted");
            AutomationProperties.SetItemStatus(reading.Cell, chosen ? Ui.Text("aktiv") : "");
        }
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
        double top = values.OfType<double>().DefaultIfEmpty().Max();
        double max = percent ? 100 : _metric == GamingMetric.Temperature ? Math.Max(100, top) : _metric == GamingMetric.Fps ? Math.Max(60, top) : Math.Max(33.3, top);
        _plot.Set(values, max);
        _scale.Text = Ui.Format("bis {0}", $"{max:0}" + (percent ? " %" : _metric == GamingMetric.Temperature ? " °C" : _metric == GamingMetric.Fps ? " FPS" : " ms"));
        _source.Text = _work.Target?.Name ?? (_work.Measuring || _work.Fps is not null ? Ui.Text(_work.CaptureLabel) : gpu?.Name ?? latest?.Cpu.Model ?? "");
        _source.ToolTip = Ui.Text(_work.CaptureLabel);

        Say(_session, Ui.Text(_work.Measuring ? "Messung beenden" : "Messung starten"));
        IslandParts.Choose(_session, _work.Measuring);
        _preferred.Visibility = _work.Target is null ? Visibility.Collapsed : Visibility.Visible;
        Say(_preferred, Ui.Text(_work.Target is { } target && _work.Options.Preferred.Contains(target.Name, StringComparer.OrdinalIgnoreCase) ? "Nicht mehr als Spiel merken" : "Als Spiel merken"));
        IslandParts.Choose(_more, _details);

        _summary.Text = _work.Measuring || _work.Summary is not { } s ? "" : string.Join("\n", new[]
        {
            Ui.Format("Letzte Messung: {0}, {1} s", s.Target ?? Ui.Text("System"), s.Duration.TotalSeconds.ToString("0")),
            s.Frames is { } f ? Known($"Ø {Numeric(f.AverageFps, " FPS")}", $"1% Low {Numeric(f.LowOnePercent)}", $"Max {Numeric(f.MaxMilliseconds, " ms")}") : null,
            Known($"Ø CPU {Percent(s.AverageCpu)}", $"Ø GPU {Percent(s.AverageGpu)}", $"RAM {Bytes(s.PeakRam)}", $"VRAM {Bytes(s.PeakVram)}", Numeric(s.PeakTemperature, " °C"))
        }.Where(line => !string.IsNullOrEmpty(line)));
        _summary.Visibility = _summary.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _hardware.Visibility = _adapters.Visibility = _details ? Visibility.Visible : Visibility.Collapsed;
        if (_details) _hardware.Text = string.Join("\n", new[]
        {
            Known(latest?.Cpu.Model ?? "CPU", $"{(latest?.Cpu.Cores.Length is > 0 ? latest.Cpu.Cores.Length.ToString() : "—")} {Ui.Text("Logische Kerne")}"),
            Known(gpu?.Name ?? Ui.Text("Keine GPU-Messquelle verfügbar"), Numeric(gpu?.ClockMHz, " MHz"), Numeric(gpu?.PowerW, " W"), $"{Ui.Text("Lüfter")} {Numeric(gpu?.FanPercent, " %")}"),
            Known($"RAM {Bytes(latest?.Ram?.Used)} / {Bytes(latest?.Ram?.Total)}", $"VRAM {Bytes(gpu?.DedicatedUsage)} / {Bytes(gpu?.DedicatedTotal)}", $"{Ui.Text("Gemeinsam")} {Bytes(gpu?.SharedUsage)}"),
            latest?.Cpu.ProcessUsage is null ? null : Known($"{Ui.Text("Aktive Anwendung")} CPU {Percent(latest?.Cpu.ProcessUsage)}", $"RAM {Bytes(latest?.Cpu.ProcessWorkingSet)}")
        }.Where(line => !string.IsNullOrEmpty(line)));
        var gpus = latest?.Gpus ?? [];
        string key = string.Join('|', gpus.Select(item => item.Id)) + ":" + _work.Options.Adapter;
        if (_gpuSet != key)
        {
            _gpuSet = key;
            _adapters.Children.Clear();
            if (gpus.Length > 1)
            {
                IslandParts.Choose(IslandParts.Chip(_adapters, Ui.Text("GPU automatisch"), () => _work.SetAdapter(null)), _work.Options.Adapter is null);
                foreach (var item in gpus) IslandParts.Choose(IslandParts.Chip(_adapters, item.Name, () => _work.SetAdapter(item.Id)), item.Id == _work.Options.Adapter);
            }
        }
        int height = MeasuredHeight(_width);
        if (height == _height) return;
        _height = height;
        LayoutChanged?.Invoke();
    }

    public int MeasuredHeight(int width)
    {
        _width = width;
        return IslandParts.Height(_root, width, 150, IslandParts.Tallest);
    }

    // Only what was measured is shown, never a row of dashes.
    private static string Known(params string[] parts) => string.Join("   ", parts.Where(part => !part.Contains('—')));

    internal static string Percent(double? value) => Numeric(value, " %");
    internal static string Bytes(ulong? bytes) => bytes is ulong b ? $"{b / 1073741824d:N1} GiB" : "—";
    internal static string Numeric(double? value, string unit = "") => value is double d ? $"{d:0}{unit}" : "—";

    public void Dispose() => _work.Changed -= Refresh;

    internal sealed class Plot : FrameworkElement
    {
        private double?[] _values = [];
        private double _max;
        public Plot() => Height = 96;
        public void Set(double?[] values, double max) { (_values, _max) = (values, max); InvalidateVisual(); }

        protected override void OnRender(DrawingContext dc)
        {
            var accent = TryFindResource("Accent") as Brush ?? Brushes.Silver;
            var line = new Pen(TryFindResource("IslandTrack") as Brush ?? Brushes.Gray, 1);
            foreach (double part in new[] { 0, .5, 1 }) dc.DrawLine(line, new Point(0, Math.Round(part * (ActualHeight - 1)) + .5), new Point(ActualWidth, Math.Round(part * (ActualHeight - 1)) + .5));
            if (_values.Length < 2 || _max <= 0) return;
            var fill = accent.Clone();
            fill.Opacity = .16;
            var pen = new Pen(accent, 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            var run = new List<Point>();
            for (int i = 0; i <= _values.Length; i++)
            {
                if (i < _values.Length && _values[i] is double value)
                {
                    run.Add(new Point(i * ActualWidth / (_values.Length - 1), (ActualHeight - 2) * (1 - Math.Clamp(value / _max, 0, 1)) + 1));
                    continue;
                }
                if (run.Count > 1)
                {
                    var area = new StreamGeometry();
                    using (var path = area.Open())
                    {
                        path.BeginFigure(new Point(run[0].X, ActualHeight), true, true);
                        path.PolyLineTo(run, false, false);
                        path.LineTo(new Point(run[^1].X, ActualHeight), false, false);
                    }
                    dc.DrawGeometry(fill, null, area);
                    var course = new StreamGeometry();
                    using (var path = course.Open()) { path.BeginFigure(run[0], false, false); path.PolyLineTo(run, true, true); }
                    dc.DrawGeometry(null, pen, course);
                }
                run.Clear();
            }
        }
    }
}
