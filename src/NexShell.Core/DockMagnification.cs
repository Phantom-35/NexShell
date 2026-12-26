namespace NexShell.Core;

/// <summary>
/// Stretches the Dock like a rubber band around the pointer. The bar grows by the same amount on both sides wherever
/// the pointer is, so its ends stand still while the pointer moves along it.
/// </summary>
public static class DockMagnification
{
    // Half the width of the stretched part, counted in tiles.
    private const double Reach = 2.45;

    // The curve cos³ from its middle to x, as an area. Summed over neighbouring tiles it never jumps.
    private static double Area(double x, double reach)
    {
        double sine = Math.Sin(Math.Clamp(x / reach, -1, 1) * Math.PI / 2);
        return (sine - sine * sine * sine / 3) * reach * 2 / Math.PI;
    }

    /// <summary>How far each end of the bar moves outwards while the pointer is on it.</summary>
    public static double Growth(double pitch, double strength) =>
        pitch <= 0 || strength <= 0 ? 0 : strength * Area(double.MaxValue, pitch * Reach);

    /// <summary>
    /// How far the point x of the resting row moves. The point below the pointer stays in place. Close to an end the
    /// curve reaches beyond the row, and the missing part becomes a little more air between all tiles.
    /// </summary>
    public static double Offset(double x, double pointer, double width, double pitch, double strength)
    {
        if (width <= 0 || pitch <= 0 || strength <= 0) return 0;
        double reach = pitch * Reach, growth = Growth(pitch, strength);
        pointer = Math.Clamp(pointer, 0, width);
        return strength * (Area(x - pointer, reach) + Area(pointer, reach)) - growth + Air(pointer, width, reach, strength, growth) * x;
    }

    /// <summary>Size of the picture on the tile between two points of the resting row.</summary>
    public static double Scale(double from, double to, double pointer, double width, double pitch, double strength)
    {
        if (to <= from || width <= 0 || pitch <= 0 || strength <= 0) return 1;
        double reach = pitch * Reach;
        pointer = Math.Clamp(pointer, 0, width);
        return 1 + strength * (Area(to - pointer, reach) - Area(from - pointer, reach)) / (to - from);
    }

    private static double Air(double pointer, double width, double reach, double strength, double growth) =>
        (2 * growth - strength * (Area(pointer, reach) + Area(width - pointer, reach))) / width;
}
