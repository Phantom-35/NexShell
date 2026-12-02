namespace NexShell.Core;

public static class DockMagnification
{
    public static double Scale(double distance, double pitch, double strength)
    {
        if (pitch <= 0 || strength <= 0) return 1;
        double normalized = Math.Abs(distance) / (pitch * 2.45);
        if (normalized >= 1) return 1;
        double falloff = Math.Cos(normalized * Math.PI / 2);
        return 1 + strength * falloff * falloff * falloff;
    }

    public static void Pack(ReadOnlySpan<double> growth, Span<double> offsets)
    {
        double total = 0;
        foreach (double change in growth) total += change;
        double prefix = -total / 2;
        for (int i = 0; i < growth.Length; i++)
        {
            offsets[i] = prefix + growth[i] / 2;
            prefix += growth[i];
        }
    }
}
