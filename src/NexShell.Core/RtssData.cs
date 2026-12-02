namespace NexShell.Core;

public enum FpsProvider { Automatic, PresentMon, Rtss }
public static class FpsProviderSelection
{
    public static FpsProvider? Select(FpsProvider preference, bool presentMonReady, bool rtssReady)
    {
        if (preference != FpsProvider.Rtss && presentMonReady) return FpsProvider.PresentMon;
        if (preference != FpsProvider.PresentMon && rtssReady) return FpsProvider.Rtss;
        return null;
    }
}

public readonly record struct RtssSample(double Fps, double? FrameMilliseconds);

public static class RtssData
{
    private const uint Signature = 0x52545353;
    private const int MinimumEntry = 284;
    private const long MaximumMapped = 32 * 1024 * 1024;

    public static RtssSample? Read(Func<long, uint> read, long length, uint pid, uint now)
    {
        if (pid == 0 || length < 20 || read(0) != Signature || (read(4) >> 16) != 2) return null;
        long size = read(8), start = read(12), count = read(16);
        if (size is < MinimumEntry or > 131072 || start < 20 || count is < 1 or > 4096
            || start + size * count > Math.Min(length, MaximumMapped)) return null;
        for (long offset = start; offset < start + size * count; offset += size)
        {
            if (read(offset) != pid) continue;
            uint finish = read(offset + 272);
            uint begin = read(offset + 268), frames = read(offset + 276);
            uint micros = read(offset + 280);
            if (read(offset) != pid || read(offset + 272) != finish || read(0) != Signature) return null;
            uint duration = unchecked(finish - begin);
            if (begin == 0 || duration is < 1 or > 10000 || unchecked(now - finish) > 4000 || frames == 0) return null;
            double fps = frames * 1000d / duration;
            return fps is > 0 and <= 2000 ? new(fps, micros is > 0 and <= 1_000_000 ? micros / 1000d : null) : null;
        }
        return null;
    }
}
