using NexShell.Core;

internal static class GamingTests
{
    internal static void Options()
    {
        var incoming = new GamingOptions { Auto = GamingAuto.Preferred, Gaming = true,
            Preferred = ["Game.exe", "game.exe", "C:\\Game.exe"], IntervalMilliseconds = -20, HistoryPoints = 500,
            Compact = GamingMetric.Fps | GamingMetric.Gpu | GamingMetric.Vram | GamingMetric.Cpu, CaptureTool = @"\\host\folder\capture.exe" };
        var settings = (new AppSettings { Gaming = incoming }).Normalize();
        Check(settings.Gaming is { IntervalMilliseconds: 750, HistoryPoints: 180, CaptureTool: null }, "Normalize source and bounds");
        Check(settings.Gaming.Compact == (GamingMetric.Fps | GamingMetric.Gpu | GamingMetric.Vram), "Limit to three metrics");
        Check(settings.Gaming.Preferred.SequenceEqual(["Game.exe"]), "Executable basename only");
        Check(!new GamingOptions().IsGaming(false, new(5, "Game.exe", true)), "Ready by default, starts nothing by itself");
        Check(settings.Gaming.IsGaming(false, new(5, "game.exe", false)), "Configured foreground game");
        Check(!settings.Gaming.IsGaming(false, new(5, "other.exe", true)), "Preferred mode excludes other fullscreen apps");
        Check((settings.Gaming with { Auto = GamingAuto.Fullscreen }).IsGaming(false, new(5, "other.exe", true)), "Fullscreen mode uses geometry");
        using var buffer = new MemoryStream();
        ProfileFiles.Export(buffer, AppearanceProfile.Capture("Test", settings));
        Check(!System.Text.Encoding.UTF8.GetString(buffer.ToArray()).Contains("Game.exe", StringComparison.Ordinal), "Avoid target names in profile");
    }

    internal static void Hardware()
    {
        Check(new RamSample(32, 8).Usage == 75 && new RamSample(32, 8).Used == 24, "Physical RAM");
        Check(new RamSample(32, 99).Usage is null && new RamSample(0, 0).Usage is null, "Invalid RAM sample");
        var integrated = new GpuSample("a", "Integrated fixture", 0, 16, 1, 8, 24, 20);
        var discrete = new GpuSample("b", "Discrete fixture", 8, 16, 4, 2, null, null);
        Check(integrated.DedicatedPercent is null && discrete.DedicatedPercent == 50, "Shared is not counted as VRAM");
        Check((discrete with { DedicatedUsage = null }).DedicatedPercent is null, "Missing value remains missing");
        Check(HardwareSample.ChooseGpu([integrated, discrete], "b") == discrete, "Explicit adapter");
        Check(HardwareSample.ChooseGpu([discrete, integrated], "removed") == integrated, "Fallback chooses active GPU");
    }

    internal static void Rows()
    {
        var reader = new PresentRows(72);
        Check(!reader.Read("fixture.exe,72,0x21,1.52,16.7", out _), "Require compatible heading");
        Check(!reader.Read("Application,ProcessID,SwapChainAddress,TimeInSeconds,msBetweenPresents", out _), "Read heading");
        Check(reader.Read("\"test, app.exe\",72,0x21,1.52,16.7", out var frame)
            && frame == new FrameRecord("0x21", 1.52, 16.7), "Parse a real-schema row");
        Check(!reader.Read("test,73,0x21,1.6,1", out _), "Other process filtered");
        Check(!reader.Read("test,72,0x21,1.6,1300", out _), "Long gaps excluded");
        Check(!reader.Read("test,72,0x21,1.8,NaN", out _), "Invalid non-finite value");
        Check(!reader.Read("test,72,0x21,Infinity,16", out _), "Invalid timestamp");
        if (Environment.GetEnvironmentVariable("NEXSHELL_PRESENTMON_FIXTURE") is { } path)
        {
            string[] fixture = File.ReadAllLines(path);
            int pid = fixture.Skip(1).Select(line => line.Split(',')[1]).GroupBy(value => value).OrderByDescending(group => group.Count())
                .Select(group => int.Parse(group.Key, System.Globalization.CultureInfo.InvariantCulture)).First();
            var upstream = new PresentRows(pid);
            var samples = new List<double>();
            foreach (var line in fixture)
                if (upstream.Read(line, out var item)) samples.Add(item.Milliseconds);
            Check(FrameStatistics.Calculate(samples) is not null, "Confirm analysis of the official recorded legacy-format CSV");
            Console.WriteLine($"Official PresentMon CSV replay: {samples.Count} measured intervals.");
        }
    }

    internal static void Frames()
    {
        Check(FrameStatistics.Calculate([16, 17, -1, double.NaN]) is null, "Insufficient samples");
        var basic = FrameStatistics.Calculate(Enumerable.Repeat(20d, 15).ToArray())!;
        Check(basic.AverageFps == 50 && basic.LastMilliseconds == 20 && basic.LowOnePercent is null, "Basic frequency and no early percentile");
        var measurements = Enumerable.Repeat(10d, 198).Concat([50d, 100d]).ToArray();
        var results = FrameStatistics.Calculate(measurements)!;
        Check(Math.Abs(results.AverageFps - (200_000d / 2130)) < 0.00001
            && results.MaxMilliseconds == 100 && Math.Abs(results.LowOnePercent!.Value - 1000d/75) < 0.00001, "Slowest one percent of durations");
    }

    internal static void Session()
    {
        var ring = new SampleRing<int>(3);
        foreach (var n in Enumerable.Range(1, 5)) ring.Add(n);
        Check(ring.Read().SequenceEqual([3,4,5]), "Ring retains only newest samples in order");
        ring.Clear();
        Check(ring.Read().Length == 0, "Ring reset");
        var session = new PerformanceSession("Fixture", 100);
        for (int i = 0; i < 120; i++) session.Frame(i < 118 ? 20 : 100);
        session.Sample(new(new(null, 42, [], null, null), new(32, 8), []), new("a","GPU",8,16,6,2,70,69,65));
        var end = session.Finish(5100);
        Check(end is { Target: "Fixture", AverageCpu: 42, AverageGpu: 70, PeakVram: 6, PeakRam: 24, PeakTemperature: 65 }
            && end.Duration == TimeSpan.FromSeconds(5) && end.Frames?.LowOnePercent == 10, "Aggregate without retaining an unbounded frame list");
        var warning = new PerformanceWarning();
        Check(warning.Check(0, 95, null) is null && warning.Check(7999, 96, null) is null, "Sustained pressure only");
        Check(warning.Check(8000, 96, null) is not null && warning.Check(20_000, null, null) is null, "Missing source not a warning");
        Check(warning.Check(21_000, 88, null) is null && warning.Check(25_000, 98, null) is null && warning.Check(33_000, 98, null) is null, "Cooldown");
        Check(warning.Check(99_000, 98, null) is not null, "Recovered pressure can warn again after cooldown");
    }

    internal static void Priority()
    {
        var state = new NotchState();
        state.Notify(NotchNoticeKind.Performance, "RAM", "", 0, 10_000);
        state.Notify(NotchNoticeKind.Phone, "Phone", "", 100, 1000);
        Check(state.Present(200, true).Notice?.Kind == NotchNoticeKind.Phone, "Pairing request wins");
        state.FileDrag = true;
        Check(state.Present(200, true).Notice is null, "File drop retains control");
        state.FileDrag = false;
        Check(state.Present(2000, true).Notice?.Kind == NotchNoticeKind.Performance, "Restore current active notice");
        state.Expanded = true;
        Check(state.Present(2000, true).Notice is null, "No performance alert in a pinned editor");
    }

    private static void Check(bool success, string scenario) { if (!success) throw new InvalidOperationException(scenario); }
}
