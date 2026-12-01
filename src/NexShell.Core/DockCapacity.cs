namespace NexShell.Core;

public static class DockCapacity
{
    public static int Fit(double available, int apps, int slot, int reserved)
    {
        if (apps == 0)
            return 0;
        const int maximum = 20;
        var limit = Math.Clamp((int)Math.Floor((available - reserved) / slot), 1, maximum);
        return apps <= limit ? apps : Math.Max(1, limit - 1); // One button opens the full list.
    }
}
