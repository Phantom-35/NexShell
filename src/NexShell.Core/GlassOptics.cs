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
        double thickness = Math.Clamp(height * .20, 7, 26);
        double lip = Math.Clamp(1 - depth / thickness, 0, 1);
        if (lip <= 0) return default;
        double rim = lip * lip * (3 - 2 * lip);
        double dx = Distance(x + .5, y, width, height, radius) - Distance(x - .5, y, width, height, radius);
        double dy = Distance(x, y + .5, width, height, radius) - Distance(x, y - .5, width, height, radius);
        // The apparent prism concentrates light inside the rim and softens at its outside edge.
        double curve = rim * (.68 + .40 * Math.Sin(Math.PI * lip));
        double bend = (6 + thickness * 1.05) * curve;
        double grazing = Math.Pow(lip, 4);
        double light = (-dy * .78 - dx * .32) * (.43 * rim + .57 * grazing);
        return (dx * bend, dy * bend, rim, light);
    }

    public static double SurfaceAlpha(int opacity, double rim, double height, double contrastRisk = .5)
    {
        double density = Math.Clamp((height - 44) / 210, 0, 1);
        double weight = Math.Clamp((opacity - 78) / 22d, 0, 1);
        double baseAlpha = .37 + .31 * weight + .13 * density + .20 * Math.Clamp(contrastRisk, 0, 1);
        // The rim carries the displaced image. The center lets more of the desktop through.
        return Math.Clamp(baseAlpha + (.94 - baseAlpha) * rim, 0, .97);
    }
}
