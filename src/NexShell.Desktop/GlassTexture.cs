using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal static class GlassTexture
{
    private sealed record Source(int Width, int Height, int OriginalWidth, int OriginalHeight, byte[] Pixels);
    private static readonly Lock Gate = new();
    private sealed class WallpaperCache
    {
        public readonly Lazy<Task<WallpaperSnapshot>> Catalog = new(() => Task.Run(DesktopWallpaper.Read));
        public readonly Dictionary<string, Task<Source?>> Images = new(StringComparer.OrdinalIgnoreCase);
    }
    private static WallpaperCache _wallpaper = new();
    public static int Revision { get; private set; }

    public static void RefreshWallpaper()
    {
        lock (Gate)
        {
            _wallpaper = new();
            Revision++;
        }
    }

    public static async Task<BitmapSource> Build(Color tint, PixelRect screen, PixelRect area, int radius,
        int opacity, CancellationToken token)
    {
        WallpaperCache cache;
        lock (Gate) cache = _wallpaper;
        var catalog = await cache.Catalog.Value.WaitAsync(token).ConfigureAwait(false);
        var monitor = catalog.Monitors.FirstOrDefault(item => OverlayPlacement.ContainsCenter(item.Bounds, screen));
        var physical = monitor?.Bounds ?? screen;
        string? path = monitor is null ? catalog.Fallback : monitor.Path;
        if (catalog.Layout == WallpaperLayout.Span && catalog.Monitors.Length > 0)
        {
            var displays = catalog.Monitors.Select(item => item.Bounds).ToArray();
            int left = displays.Min(item => item.X), top = displays.Min(item => item.Y);
            physical = new(left, top, displays.Max(item => item.X + item.Width) - left, displays.Max(item => item.Y + item.Height) - top);
        }
        Source? image = null;
        if (!string.IsNullOrEmpty(path))
        {
            Task<Source?> load;
            lock (Gate)
            {
                if (!cache.Images.TryGetValue(path, out load!))
                {
                    if (cache.Images.Count == 4) cache.Images.Remove(cache.Images.Keys.First());
                    cache.Images[path] = load = Task.Run(() => LoadWallpaper(path));
                }
            }
            image = await load.WaitAsync(token).ConfigureAwait(false);
        }
        return await Task.Run(() => Sample(image, tint, physical, area, catalog.Layout, radius, opacity, token), token).ConfigureAwait(false);
    }

    private static Source? LoadWallpaper(string path)
    {
        try
        {
            if (!ShelfFiles.LocalDrive(path))
                return null;
            var file = new FileInfo(path);
            if (!file.Exists || file.Length is < 24 or > 32 * 1024 * 1024 || file.Attributes.HasFlag(FileAttributes.ReparsePoint))
                return null;

            for (string? folder = file.DirectoryName; folder is { Length: > 3 }; folder = Path.GetDirectoryName(folder))
                if (File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint))
                    return null;

            using var stream = File.OpenRead(path);
            var metadata = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
            int originalWidth = metadata.PixelWidth, originalHeight = metadata.PixelHeight;
            if (originalWidth is <= 0 or > 32768 || originalHeight is <= 0 or > 32768) return null;
            stream.Position = 0;
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = stream;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = Math.Min(640, Math.Max(1, (int)Math.Floor(1280d * originalWidth / originalHeight)));
            bitmap.EndInit();
            if (bitmap.PixelWidth > 640 || bitmap.PixelHeight > 1280)
                return null;

            var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
            var pixels = new byte[converted.PixelWidth * converted.PixelHeight * 4];
            converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);
            return new(converted.PixelWidth, converted.PixelHeight, originalWidth, originalHeight, pixels);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException
            or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }

    private static BitmapSource Sample(Source? image, Color tint, PixelRect screen, PixelRect area,
        WallpaperLayout layout, int radius, int opacity, CancellationToken token)
    {
        const int maxPixels = 360;
        double resolution = Math.Min(.82, maxPixels / (double)Math.Max(area.Width, area.Height));
        int width = Math.Clamp((int)(area.Width * resolution), 2, maxPixels);
        int height = Math.Clamp((int)(area.Height * resolution), 2, maxPixels);
        var pixels = new byte[width * height * 4];
        bool dark = Theme.Readable(tint) == Colors.White;
        double iw = image?.OriginalWidth ?? 1, ih = image?.OriginalHeight ?? 1;
        double ratioX = screen.Width / iw, ratioY = screen.Height / ih;
        double scale = layout switch
        {
            WallpaperLayout.Fit => Math.Min(ratioX, ratioY),
            WallpaperLayout.Center or WallpaperLayout.Tile => 1,
            _ => Math.Max(ratioX, ratioY)
        };
        double drawnWidth = layout == WallpaperLayout.Stretch ? screen.Width : iw * scale;
        double drawnHeight = layout == WallpaperLayout.Stretch ? screen.Height : ih * scale;
        double screenX = screen.X + (layout == WallpaperLayout.Tile ? 0 : (screen.Width - drawnWidth) / 2);
        double screenY = screen.Y + (layout == WallpaperLayout.Tile ? 0 : (screen.Height - drawnHeight) / 2);
        for (int row = 0; row < height; row++)
        {
            token.ThrowIfCancellationRequested();
            double y = (row + .5) * area.Height / height;
            for (int column = 0; column < width; column++)
            {
                double x = (column + .5) * area.Width / width;
                var (dx, dy, rim, light) = GlassOptics.Bevel(x, y, area.Width, area.Height, radius);
                double u = (area.X + x + dx - screenX) / drawnWidth;
                double v = (area.Y + y + dy - screenY) / drawnHeight;
                if (layout == WallpaperLayout.Tile) { u -= Math.Floor(u); v -= Math.Floor(v); }
                bool hasTexture = image is not null && (layout is not (WallpaperLayout.Fit or WallpaperLayout.Center)
                    || u is >= 0 and <= 1 && v is >= 0 and <= 1);
                double sx = u * (image?.Width ?? 1);
                double sy = v * (image?.Height ?? 1);
                double blue = 0, green = 0, red = 0;
                if (hasTexture && image is not null)
                {
                    blue = Refract(image, sx, sy, dx, dy, drawnWidth, drawnHeight, 0, .07);
                    green = Refract(image, sx, sy, dx, dy, drawnWidth, drawnHeight, 1, 0);
                    red = Refract(image, sx, sy, dx, dy, drawnWidth, drawnHeight, 2, -.07);
                }
                double lightness = (red * .21 + green * .72 + blue * .07) / 255;
                double risk = !hasTexture ? .96 : dark ? lightness : 1 - lightness;
                double alpha = GlassOptics.SurfaceAlpha(opacity, rim, area.Height, risk);
                double highlight = Math.Max(0, light) * (dark ? 108 : 62);
                double contact = Math.Min(0, light) * (dark ? 36 : 47);
                double transmission = hasTexture ? .64 + .28 * rim : 0;
                int index = (row * width + column) * 4;
                pixels[index] = Channel(tint.B, blue, 3);
                pixels[index + 1] = Channel(tint.G, green, 0);
                pixels[index + 2] = Channel(tint.R, red, -2);
                pixels[index + 3] = (byte)Math.Round(alpha * 255);

                byte Channel(byte shade, double source, int spectral)
                {
                    // Modulate exposure while preserving the relationships between color channels.
                    double exposed = dark ? source * (.43 + .35 * rim) : 255 - (255 - source) * (.39 + .30 * rim);
                    double value = shade * (1 - transmission) + exposed * transmission;
                    return (byte)(Math.Clamp(value + highlight + contact + spectral * rim, 0, 255) * alpha);
                }
            }
        }
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    private static double Refract(Source image, double x, double y, double dx, double dy,
        double width, double height, int channel, double dispersion)
    {
        double driftX = dispersion * dx * image.Width / width;
        double driftY = dispersion * dy * image.Height / height;
        return .84 * Read(image, x + driftX, y + driftY, channel)
            + .08 * Read(image, x - .85, y - .61, channel) + .08 * Read(image, x + .85, y + .61, channel);
    }

    private static double Read(Source source, double x, double y, int channel)
    {
        x = Math.Clamp(x, 0, source.Width - 1);
        y = Math.Clamp(y, 0, source.Height - 1);
        int left = (int)x, top = (int)y;
        int right = Math.Min(left + 1, source.Width - 1), bottom = Math.Min(top + 1, source.Height - 1);
        double fadeX = x - left, fadeY = y - top;
        double upper = source.Pixels[(top * source.Width + left) * 4 + channel] * (1 - fadeX)
            + source.Pixels[(top * source.Width + right) * 4 + channel] * fadeX;
        double lower = source.Pixels[(bottom * source.Width + left) * 4 + channel] * (1 - fadeX)
            + source.Pixels[(bottom * source.Width + right) * 4 + channel] * fadeX;
        return upper * (1 - fadeY) + lower * fadeY;
    }
}
