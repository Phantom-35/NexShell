using System.Globalization;

namespace NexShell.Core;

[Flags]
public enum GamingMetric { Fps = 1, Gpu = 2, Vram = 4, Cpu = 8, Ram = 16, Temperature = 32 }
public enum GamingAuto { Off, Preferred, Fullscreen }
public enum GamingPlacement { FollowSettings, VisibleOnTarget, PreferSecondDisplay }

public sealed record GamingOptions
{
    public bool Monitor { get; init; } = true;
    public bool Gaming { get; init; } = true;
    public GamingAuto Auto { get; init; }
    public GamingPlacement Placement { get; init; }
    public bool Warnings { get; init; } = true;
    public GamingMetric Compact { get; init; } = GamingMetric.Fps | GamingMetric.Gpu | GamingMetric.Vram;
    public string[] Preferred { get; init; } = [];
    public FpsProvider FpsSource { get; init; }
    public string? CaptureTool { get; init; }
    public string? Adapter { get; init; }
    public int IntervalMilliseconds { get; init; } = 1000;
    public int HistoryPoints { get; init; } = 90;

    public GamingOptions Normalize()
    {
        const GamingMetric known = GamingMetric.Fps | GamingMetric.Gpu | GamingMetric.Vram | GamingMetric.Cpu | GamingMetric.Ram | GamingMetric.Temperature;
        var compact = (GamingMetric)Enum.GetValues<GamingMetric>().Where(bit => (Compact & known).HasFlag(bit)).Take(3).Aggregate(0, (a, b) => a | (int)b);
        return this with
        {
            Auto = Enum.IsDefined(Auto) ? Auto : GamingAuto.Off,
            Placement = Enum.IsDefined(Placement) ? Placement : GamingPlacement.FollowSettings,
            Compact = compact == 0 ? GamingMetric.Fps | GamingMetric.Gpu | GamingMetric.Vram : compact,
            Preferred = (Preferred ?? []).Where(ValidProcess).Distinct(StringComparer.OrdinalIgnoreCase).Take(20).ToArray(),
            FpsSource = Enum.IsDefined(FpsSource) ? FpsSource : FpsProvider.Automatic,
            CaptureTool = AppSettings.IsExecutablePath(CaptureTool) ? CaptureTool : null,
            Adapter = Adapter is { Length: > 0 and <= 48 } id && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_') ? id : null,
            IntervalMilliseconds = Math.Clamp(IntervalMilliseconds, 750, 3000),
            HistoryPoints = Math.Clamp(HistoryPoints, 30, 180)
        };
    }

    private static bool ValidProcess(string? name) => name is { Length: > 0 and <= 100 }
        && name.All(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' or ' ');

    public bool IsGaming(bool manual, GameTarget? target) => Gaming && (manual || target is { } app && (Auto switch
    {
        GamingAuto.Preferred => Preferred.Contains(app.Name, StringComparer.OrdinalIgnoreCase),
        GamingAuto.Fullscreen => app.Fullscreen,
        _ => false
    }));
}

public readonly record struct GameTarget(int Pid, string Name, bool Fullscreen);

public sealed class GamingAutoGate
{
    private int? _candidate;
    private int? _dismissed;
    public int? Active { get; private set; }
    public long? NextChange { get; private set; }

    public void Observe(int? candidate, long now)
    {
        if (candidate is int pid && _dismissed is int dismissed && dismissed != pid) _dismissed = null;
        if (candidate == _dismissed) candidate = null;
        if (candidate == Active) { _candidate = candidate; NextChange = null; return; }
        if (candidate != _candidate || NextChange is null)
        {
            _candidate = candidate;
            NextChange = now + (candidate is null ? 3500 : 850);
        }
        if (now < NextChange) return;
        Active = candidate;
        NextChange = null;
    }

    public void Dismiss(int? target)
    {
        _dismissed = target ?? Active;
        Reset(keepDismissal: true);
    }

    public void Reset(bool keepDismissal = false)
    {
        _candidate = Active = null;
        if (!keepDismissal) _dismissed = null;
        NextChange = null;
    }
}

public sealed record CpuSample(string? Model, double? Usage, double[] Cores, double? ProcessUsage, ulong? ProcessWorkingSet);
public sealed record RamSample(ulong Total, ulong Available)
{
    public ulong Used => Total >= Available ? Total - Available : 0;
    public double? Usage => Total != 0 && Available <= Total ? Used * 100d / Total : null;
}

public sealed record GpuSample(string Id, string Name, ulong DedicatedTotal, ulong SharedLimit, ulong? DedicatedUsage,
    ulong? SharedUsage, double? Busy, double? ThreeD, double? Temperature = null, double? ClockMHz = null, double? PowerW = null, double? FanPercent = null)
{
    public double? DedicatedPercent => DedicatedTotal > 0 && DedicatedUsage is ulong u ? u * 100d / DedicatedTotal : null;
}

public sealed record HardwareSample(CpuSample Cpu, RamSample? Ram, GpuSample[] Gpus)
{
    public static GpuSample? ChooseGpu(IReadOnlyList<GpuSample> gpus, string? preferred) =>
        gpus.FirstOrDefault(g => g.Id == preferred)
        ?? gpus.OrderByDescending(g => g.Busy).ThenByDescending(g => g.DedicatedTotal).FirstOrDefault();
}

public sealed class SampleRing<T>(int capacity)
{
    private readonly T[] _items = new T[capacity > 0 ? capacity : throw new ArgumentOutOfRangeException(nameof(capacity))];
    private int _next;
    public int Count { get; private set; }

    public void Add(T value)
    {
        _items[_next] = value;
        _next = (_next + 1) % _items.Length;
        Count = Math.Min(Count + 1, _items.Length);
    }

    public T[] Read()
    {
        var result = new T[Count];
        int start = (_next - Count + _items.Length) % _items.Length;
        int first = Math.Min(Count, _items.Length - start);
        Array.Copy(_items, start, result, 0, first);
        Array.Copy(_items, 0, result, first, Count - first);
        return result;
    }

    public void Clear()
    {
        Array.Clear(_items);
        _next = Count = 0;
    }
}

public readonly record struct FrameRecord(string Chain, double Seconds, double Milliseconds);
public sealed record FrameStatistics(int Count, double AverageFps, double LastMilliseconds, double? LowOnePercent, double MaxMilliseconds)
{
    public static bool Valid(double ms) => double.IsFinite(ms) && ms > 0 && ms <= 1000;

    public static FrameStatistics? Calculate(IReadOnlyList<double> values)
    {
        var durations = values.Where(Valid).ToArray();
        if (durations.Length < 10) return null;
        double? low = durations.Length < 100 ? null : 1000 / durations.OrderDescending().Take((int)Math.Ceiling(durations.Length * .01)).Average();
        return new(durations.Length, 1000 / durations.Average(), durations[^1], low, durations.Max());
    }
}

public sealed class PresentRows(int processId)
{
    private int _pid, _chain, _time, _duration;
    private bool _ready;

    public bool Read(string line, out FrameRecord frame)
    {
        frame = default;
        if (line.Length is 0 or > 4096) return false;
        var columns = Csv(line);
        static int Column(string[] fields, string name) =>
            Array.FindIndex(fields, field => field.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (Column(columns, "ProcessID") is int pidColumn && pidColumn >= 0)
        {
            _pid = pidColumn;
            _chain = Column(columns, "SwapChainAddress");
            _time = Column(columns, "TimeInSeconds");
            _duration = Column(columns, "MsBetweenPresents");
            _ready = _chain >= 0 && _time >= 0 && _duration >= 0;
            return false;
        }
        if (!_ready || columns.Length <= Math.Max(Math.Max(_pid, _chain), Math.Max(_time, _duration))
            || !int.TryParse(columns[_pid], NumberStyles.Integer, CultureInfo.InvariantCulture, out int pid) || pid != processId
            || columns[_chain] is not { Length: > 0 and <= 24 } chain || !chain.All(char.IsAsciiLetterOrDigit)
            || !double.TryParse(columns[_time], NumberStyles.Float, CultureInfo.InvariantCulture, out double time) || !double.IsFinite(time) || time < 0
            || !double.TryParse(columns[_duration], NumberStyles.Float, CultureInfo.InvariantCulture, out double ms) || !FrameStatistics.Valid(ms))
            return false;
        frame = new(chain, time, ms);
        return true;
    }

    private static string[] Csv(string text)
    {
        // Only the executable-name field can contain quoted CSV text in this capture format.
        if (text[0] != '"') return text.TrimStart('\uFEFF').Split(',');
        int end = 1;
        while ((end = text.IndexOf('"', end)) >= 0)
        {
            if (end + 1 < text.Length && text[end + 1] == ',') return ("," + text[(end + 2)..]).Split(',');
            if (end + 1 >= text.Length || text[end + 1] != '"') break;
            end += 2;
        }
        return [];
    }
}

public sealed record SessionSummary(string? Target, TimeSpan Duration, FrameStatistics? Frames, double? AverageCpu,
    double? AverageGpu, ulong? PeakVram, ulong? PeakRam, double? PeakTemperature);

public sealed class PerformanceSession(string? target, long started)
{
    private readonly int[] _frameBins = new int[4001];
    private long _frames;
    private double _frameSum, _frameMax, _last, _cpu, _gpu;
    private int _cpus, _gpus;
    private ulong? _vram, _ram;
    private double? _temperature;

    public void Frame(double ms)
    {
        if (!FrameStatistics.Valid(ms)) return;
        _frames++;
        _frameSum += ms;
        _frameMax = Math.Max(ms, _frameMax);
        _last = ms;
        _frameBins[(int)Math.Ceiling(ms * 4)]++;
    }

    public void Sample(HardwareSample sample, GpuSample? gpu)
    {
        if (sample.Cpu.Usage is double cpu) { _cpu += cpu; _cpus++; }
        if (gpu?.Busy is double usage) { _gpu += usage; _gpus++; }
        if (sample.Ram is { } ram) _ram = Math.Max(_ram ?? 0, ram.Used);
        if (gpu?.DedicatedUsage is ulong vram) _vram = Math.Max(_vram ?? 0, vram);
        if (gpu?.Temperature is double temperature) _temperature = _temperature is double x ? Math.Max(x, temperature) : temperature;
    }

    public SessionSummary Finish(long now)
    {
        FrameStatistics? stats = _frames < 10 ? null : new((int)Math.Min(int.MaxValue, _frames),
            1000 * _frames / _frameSum, _last, _frames < 100 ? null : Low(), _frameMax);
        return new(target, TimeSpan.FromMilliseconds(Math.Max(0, now - started)), stats, _cpus == 0 ? null : _cpu / _cpus,
            _gpus == 0 ? null : _gpu / _gpus, _vram, _ram, _temperature);
    }

    private double Low()
    {
        long count = (long)Math.Ceiling(_frames * .01), remaining = count;
        double sum = 0;
        for (int i = _frameBins.Length - 1; i > 0 && remaining > 0; i--)
        {
            int take = (int)Math.Min(remaining, _frameBins[i]);
            remaining -= take;
            sum += i * .25 * take;
        }
        return 1000 * count / sum;
    }
}

public sealed class PerformanceWarning
{
    private readonly Pressure _ram = new();
    private readonly Pressure _vram = new();

    public string? Check(long now, double? ram, double? vram)
    {
        bool memory = _ram.Update(now, ram, 95, 89);
        bool graphics = _vram.Update(now, vram, 96, 89);
        return memory ? "Arbeitsspeicher knapp" : graphics ? "Dedizierter Grafikspeicher knapp" : null;
    }

    private sealed class Pressure
    {
        private long? _since, _last;
        private bool _armed = true;

        public bool Update(long now, double? value, double threshold, double clear)
        {
            if (value is not double observed || !double.IsFinite(observed) || observed < threshold)
            {
                _since = null;
                if (value is double measured && measured < clear) _armed = true;
                return false;
            }
            _since ??= now;
            if (!_armed || now - _since < 8000 || _last is long last && now - last < 90000) return false;
            _armed = false;
            _last = now;
            return true;
        }
    }
}
