namespace NexShell.Core;

public static class GlassOptics
{
    // Signed distance to a rounded rectangle. The inward depth controls the virtual bevel.
    public static double Distance(double x, double y, double width, double height, double radius)
    {
        radius = Math.Clamp(radius, 0, Math.Min(width, height) / 2);
        double dx = Math.Abs(x - width / 2) - width / 2 + radius;
        double dy = Math.Abs(y - height / 2) - height / 2 + radius;
        double ox = Math.Max(dx, 0), oy = Math.Max(dy, 0);
        return Math.Sqrt(ox * ox + oy * oy) + Math.Min(0, Math.Max(dx, dy)) - radius;
    }

    public static (double X, double Y, double Rim, double Light) Bevel(double x, double y, double width, double height, double radius)
    {
        double depth = Math.Max(0, -Distance(x, y, width, height, radius));
        double rim = Math.Exp(-depth / 7);
        double dx = Distance(x + .5, y, width, height, radius) - Distance(x - .5, y, width, height, radius);
        double dy = Distance(x, y + .5, width, height, radius) - Distance(x, y - .5, width, height, radius);
        double bend = 19 * rim * (1 - .22 * rim);
        return (dx * bend, dy * bend, rim, (-dy * .76 - dx * .31) * rim);
    }
}
