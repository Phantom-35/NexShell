namespace NexShell.Core;

public readonly record struct DockPreviewPlacement(PixelRect Bounds, int Count)
{
    public static DockPreviewPlacement Fit(PixelRect workArea, int anchorX, int dockTop, double scale, int windowCount)
    {
        int edge = Math.Max(1, (int)Math.Round(8 * scale));
        int tile = Math.Max(1, (int)Math.Round(182 * scale));
        int count = Math.Min(Math.Min(windowCount, 5), (workArea.Width - 2 * edge) / tile);
        int height = (int)Math.Round(158 * scale);
        int bottom = Math.Min(dockTop - edge, workArea.Y + workArea.Height);
        if (count < 1 || bottom - height < workArea.Y) return default;
        int width = count * tile + 2 * edge;
        int left = Math.Clamp(anchorX - width / 2, workArea.X, workArea.X + workArea.Width - width);
        return new(new PixelRect(left, bottom - height, width, height), count);
    }

    public static PixelRect Letterbox(PixelRect area, int width, int height)
    {
        if (area.Width <= 0 || area.Height <= 0 || width <= 0 || height <= 0) return default;
        double scale = Math.Min((double)area.Width / width, (double)area.Height / height);
        int w = Math.Clamp((int)(width * scale), 1, area.Width);
        int h = Math.Clamp((int)(height * scale), 1, area.Height);
        return new(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
    }
}
