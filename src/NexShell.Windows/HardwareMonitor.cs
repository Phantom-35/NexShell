using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using NexShell.Core;

namespace NexShell.Windows;

public sealed class HardwareMonitor : IDisposable
{
    private readonly PdhCounters _counts = new();
    private readonly string? _cpuName = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) as string;
    private (ulong Total, ulong Idle)? _cpu;
    private (int Pid, TimeSpan Time, long Stamp)? _process;
    private Adapter[] _adapters = [];
    private long _topologyAt;
    private long _vendorAt;
    private Vendor[] _vendor = [];

    public async Task<HardwareSample> Read(int pid, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        long now = Environment.TickCount64;
        if (_topologyAt == 0 || now - _topologyAt >= 15_000)
        {
            _adapters = Adapters();
            _topologyAt = now;
        }
        var ram = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        var memory = GlobalMemoryStatusEx(ref ram) && ram.TotalPhysical >= ram.AvailablePhysical && ram.TotalPhysical > 0
            ? new RamSample(ram.TotalPhysical, ram.AvailablePhysical) : null;
        var cpu = Cpu();
        var (processCpu, processRam) = ProcessSample(pid);
        _counts.Collect();
        double[] cores = _counts.Read("cores").Where(row => row.Key != "_Total" && int.TryParse(row.Key, out _)).OrderBy(row => int.Parse(row.Key, CultureInfo.InvariantCulture))
            .Select(row => Math.Clamp(row.Value, 0, 100)).Take(128).ToArray();
        var load = _counts.Read("gpu");
        var dedicated = _counts.Read("vram");
        var shared = _counts.Read("shared");
        if ((_vendorAt == 0 || now - _vendorAt >= 5000) && _adapters.Any(a => a.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)))
        {
            _vendorAt = now;
            _vendor = await ReadNvidia(token).ConfigureAwait(false);
        }
        token.ThrowIfCancellationRequested();
        var gpus = _adapters.Select(a =>
        {
            var engines = load.Where(row => row.Key.Contains(a.Id, StringComparison.OrdinalIgnoreCase))
                .Select(row => (Key: EngineKey(row.Key), row.Value)).Where(row => row.Key is not null)
                .GroupBy(row => row.Key!, StringComparer.OrdinalIgnoreCase)
                .Select(group => (group.Key, Usage: Math.Clamp(group.Sum(row => row.Value), 0, 100))).ToArray();
            double? busy = engines.Length == 0 ? null : engines.Max(e => e.Usage);
            var engines3D = engines.Where(e => e.Key.EndsWith("_3D", StringComparison.OrdinalIgnoreCase)).ToArray();
            Vendor? vendor = _adapters.Count(other => other.Name == a.Name) == 1
                ? _vendor.LastOrDefault(v => v.Name == a.Name) : null;
            return new GpuSample(a.Id, a.Name, a.Dedicated, a.Shared, Memory(dedicated, a.Id), Memory(shared, a.Id), busy,
                engines3D.Length != 0 ? engines3D.Max(e => e.Usage) : null, vendor?.Temperature, vendor?.Clock, vendor?.Power, vendor?.Fan);
        }).ToArray();
        return new(new(_cpuName?.Trim(), cpu, cores, processCpu, processRam), memory, gpus);
    }

    private static string? EngineKey(string instance)
    {
        int physical = instance.IndexOf("_phys_", StringComparison.Ordinal);
        int type = instance.IndexOf("_engtype_", StringComparison.Ordinal);
        return physical < 0 || type < physical ? null : instance[physical..].Replace("_engtype_", "_", StringComparison.Ordinal).Split('#')[0];
    }

    private static ulong? Memory(IReadOnlyDictionary<string, double> readings, string id)
    {
        var values = readings.Where(row => row.Key.StartsWith(id, StringComparison.OrdinalIgnoreCase) && row.Value >= 0 && row.Value < long.MaxValue)
            .Select(row => row.Value).ToArray();
        return values.Length == 0 ? null : (ulong)values.Max(); // exact LUID, a representative adapter instance
    }

    private double? Cpu()
    {
        if (!GetSystemTimes(out ulong idle, out ulong kernel, out ulong user)) return null;
        var previous = _cpu;
        _cpu = (kernel + user, idle);
        if (previous is not { } last || kernel + user <= last.Total || idle < last.Idle) return null;
        return Math.Clamp(100d * (1 - (idle - last.Idle) / (double)(kernel + user - last.Total)), 0, 100);
    }

    private (double? Cpu, ulong? Ram) ProcessSample(int pid)
    {
        if (pid <= 0) { _process = null; return (null, null); }
        try
        {
            using var process = Process.GetProcessById(pid);
            var time = process.TotalProcessorTime;
            long stamp = Stopwatch.GetTimestamp();
            double? cpu = _process is { } last && last.Pid == pid && time >= last.Time && stamp > last.Stamp
                ? Math.Clamp((time - last.Time).TotalSeconds / Stopwatch.GetElapsedTime(last.Stamp, stamp).TotalSeconds / Environment.ProcessorCount * 100, 0, 100)
                : null;
            _process = (pid, time, stamp);
            return (cpu, (ulong)Math.Max(0, process.WorkingSet64));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception)
        { _process = null; return (null, null); }
    }

    private sealed record Vendor(string Name, double? Temperature, double? Clock, double? Power, double? Fan);

    private static async Task<Vendor[]> ReadNvidia(CancellationToken token)
    {
        string path = Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe");
        if (!File.Exists(path)) return [];
        using var tool = new Process { StartInfo = new ProcessStartInfo(path, "--query-gpu=name,temperature.gpu,clocks.current.graphics,power.draw,fan.speed --format=csv,noheader,nounits")
        { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true } };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        try
        {
            if (!tool.Start()) return [];
            var stdout = tool.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = tool.StandardError.ReadToEndAsync(timeout.Token);
            string report = await stdout.ConfigureAwait(false);
            _ = await error.ConfigureAwait(false);
            await tool.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            if (tool.ExitCode != 0 || report.Length > 16384) return [];
            return report.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(16)
                .Select(row => row.Split(',', StringSplitOptions.TrimEntries)).Where(values => values.Length == 5).Select(values =>
                    new Vendor(values[0], Number(values[1], -10, 160), Number(values[2], 0, 20000), Number(values[3], 0, 2000), Number(values[4], 0, 100))).ToArray();
        }
        catch (OperationCanceledException) { token.ThrowIfCancellationRequested(); return []; }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception) { return []; }
        finally
        {
            try { if (!tool.HasExited) tool.Kill(); } catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        }

        static double? Number(string value, double min, double max) =>
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double result)
            && double.IsFinite(result) && result >= min && result <= max ? result : null;
    }

    private sealed record Adapter(string Id, string Name, ulong Dedicated, ulong Shared);

    private static Adapter[] Adapters()
    {
        var id = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); // IDXGIFactory1
        if (CreateDXGIFactory1(ref id, out nint factory) < 0 || factory == 0) return [];
        try
        {
            var list = new List<Adapter>();
            var enumerate = Method<EnumAdapters>(factory, 12);
            for (uint index = 0; index < 16 && enumerate(factory, index, out nint adapter) >= 0 && adapter != 0; index++)
            {
                try
                {
                    if (Method<ReadDescription>(adapter, 10)(adapter, out var desc) >= 0 && (desc.Flags & 2) == 0)
                        list.Add(new($"luid_0x{unchecked((uint)desc.High):x8}_0x{desc.Low:x8}", desc.Description.TrimEnd('\0'), desc.Dedicated, desc.Shared));
                }
                finally { Marshal.Release(adapter); }
            }
            return list.ToArray();
        }
        finally { Marshal.Release(factory); }

        static T Method<T>(nint obj, int slot) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), slot * IntPtr.Size));
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int EnumAdapters(nint self, uint index, out nint adapter);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int ReadDescription(nint self, out AdapterDesc desc);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct AdapterDesc
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint VendorId, DeviceId, SubSystemId, Revision;
        public nuint Dedicated, DedicatedSystem, Shared;
        public uint Low;
        public int High;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, Usage;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, ExtendedVirtual;
    }

    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("dxgi.dll")] private static extern int CreateDXGIFactory1(ref Guid guid, out nint factory);

    public void Dispose() => _counts.Dispose();
}

internal sealed class PdhCounters : IDisposable
{
    private nint _query;
    private readonly Dictionary<string, nint> _counters = [];
    private bool _ready;

    public PdhCounters()
    {
        if (PdhOpenQueryW(null, 0, out _query) != 0) return;
        Add("cores", @"\Processor(*)\% Processor Time");
        Add("gpu", @"\GPU Engine(*)\Utilization Percentage");
        Add("vram", @"\GPU Adapter Memory(*)\Dedicated Usage");
        Add("shared", @"\GPU Adapter Memory(*)\Shared Usage");
        Collect();
    }

    private void Add(string name, string path)
    {
        if (PdhAddEnglishCounterW(_query, path, 0, out nint counter) == 0) _counters.Add(name, counter);
    }

    public void Collect() => _ready = _query != 0 && PdhCollectQueryData(_query) == 0;

    public IReadOnlyDictionary<string, double> Read(string name)
    {
        const uint format = 0x00000200 | 0x00008000;
        var rows = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (!_ready || !_counters.TryGetValue(name, out nint counter)) return rows;
        uint bytes = 0;
        if (PdhGetFormattedCounterArrayW(counter, format, ref bytes, out _, 0) != 0x800007d2 || bytes is < 24 or > 2_000_000) return rows;
        nint buffer = Marshal.AllocHGlobal((int)bytes);
        try
        {
            if (PdhGetFormattedCounterArrayW(counter, format, ref bytes, out uint count, buffer) != 0) return rows;
            int entryLength = Marshal.SizeOf<Formatted>();
            for (int i = 0; i < count && (long)(i + 1) * entryLength <= bytes; i++)
            {
                var value = Marshal.PtrToStructure<Formatted>(buffer + i * entryLength);
                if (value.Status <= 1 && double.IsFinite(value.Value) && Marshal.PtrToStringUni(value.Name) is { } key)
                    rows[key] = value.Value;
            }
        }
        finally { Marshal.FreeHGlobal(buffer); }

        return rows;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Formatted { public nint Name; public uint Status; public double Value; }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint PdhOpenQueryW(string? source, nuint user, out nint query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint PdhAddEnglishCounterW(nint query, string path, nuint user, out nint counter);
    [DllImport("pdh.dll")] private static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll", ExactSpelling = true)]
    private static extern uint PdhGetFormattedCounterArrayW(nint counter, uint format, ref uint bytes, out uint count, nint data);
    [DllImport("pdh.dll")] private static extern uint PdhCloseQuery(nint query);

    public void Dispose()
    {
        if (_query != 0) PdhCloseQuery(_query);
        _query = 0;
    }
}
