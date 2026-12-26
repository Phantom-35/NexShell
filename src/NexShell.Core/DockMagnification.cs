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

    /// <summary>
    /// Moves grown tiles apart around the pointer and returns how far the bar grows to the left and to the right.
    /// The point below the pointer does not move.
    /// </summary>
    public static (double Left, double Right) Part(ReadOnlySpan<double> centres, ReadOnlySpan<double> widths, ReadOnlySpan<double> growth,
        double pointer, Span<double> moves)
    {
        double before = 0, total = 0;
        for (int i = 0; i < growth.Length; i++)
        {
            double share = widths[i] <= 0 ? 0 : Math.Clamp((pointer - centres[i]) / widths[i] + .5, 0, 1);
            before += growth[i] * share;
            moves[i] = total + growth[i] / 2;
            total += growth[i];
        }
        for (int i = 0; i < moves.Length; i++) moves[i] -= before;
        return (before, total - before);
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
