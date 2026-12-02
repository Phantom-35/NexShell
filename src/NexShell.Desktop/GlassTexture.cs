using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal static class GlassTexture
{
    private sealed record Source(int Width, int Height, byte[] Pixels);
    private static readonly Lock Gate = new();
    private static Lazy<Task<Source?>> _wallpaper = NewSource();
    public static int Revision { get; private set; }

    public static void RefreshWallpaper()
    {
        lock (Gate)
        {
            _wallpaper = NewSource();
            Revision++;
        }
    }

    private static Lazy<Task<Source?>> NewSource() => new(() => Task.Run(LoadWallpaper));

    public static async Task<BitmapSource> Build(Color tint, PixelRect screen, PixelRect area, int radius,
        int opacity, CancellationToken token)
    {
        Task<Source?> source;
        lock (Gate) source = _wallpaper.Value;
        var image = await source.WaitAsync(token).ConfigureAwait(false);
        return await Task.Run(() => Sample(image, tint, screen, area, radius, opacity, token), token).ConfigureAwait(false);
    }

    private static Source? LoadWallpaper()
    {
        try
        {
            string? path = Environment.GetEnvironmentVariable("NEXSHELL_PREVIEW_WALLPAPER") ?? DesktopWallpaper.Path();
            if (string.IsNullOrEmpty(path) || !ShelfFiles.LocalDrive(path))
                return null;
            var file = new FileInfo(path);
            if (!file.Exists || file.Length is < 24 or > 32 * 1024 * 1024 || file.Attributes.HasFlag(FileAttributes.ReparsePoint))
                return null;

            for (string? folder = file.DirectoryName; folder is { Length: > 3 }; folder = Path.GetDirectoryName(folder))
                if (File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint))
                    return null;

            using var stream = File.OpenRead(path);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = stream;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 640;
            bitmap.EndInit();
            if (bitmap.PixelWidth > 640 || bitmap.PixelHeight > 1280)
                return null;

            var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
            var pixels = new byte[converted.PixelWidth * converted.PixelHeight * 4];
            converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);
            return new(converted.PixelWidth, converted.PixelHeight, pixels);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException
            or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }

    private static BitmapSource Sample(Source? image, Color tint, PixelRect screen, PixelRect area,
        int radius, int opacity, CancellationToken token)
    {
        const int maxPixels = 360;
        double resolution = Math.Min(.82, maxPixels / (double)Math.Max(area.Width, area.Height));
        int width = Math.Clamp((int)(area.Width * resolution), 2, maxPixels);
        int height = Math.Clamp((int)(area.Height * resolution), 2, maxPixels);
        var pixels = new byte[width * height * 4];
        bool dark = Theme.Readable(tint) == Colors.White;
        double fit = image is null ? 1 : Math.Max(screen.Width / (double)image.Width, screen.Height / (double)image.Height);
        double screenX = screen.X + (screen.Width - fit * (image?.Width ?? 0)) / 2;
        double screenY = screen.Y + (screen.Height - fit * (image?.Height ?? 0)) / 2;
        for (int row = 0; row < height; row++)
        {
            token.ThrowIfCancellationRequested();
            double y = (row + .5) * area.Height / height;
            for (int column = 0; column < width; column++)
            {
                double x = (column + .5) * area.Width / width;
                var (dx, dy, rim, light) = GlassOptics.Bevel(x, y, area.Width, area.Height, radius);
                double sx = (area.X + x + dx - screenX) / fit;
                double sy = (area.Y + y + dy - screenY) / fit;
                double transmission = image is null ? 0 : (dark ? .12 : .23) + .24 * rim;
                double highlight = Math.Max(0, light) * (dark ? 60 : 38) + rim * 11;
                double contact = Math.Min(0, light) * (dark ? 15 : 39);
                double alpha = Math.Clamp(opacity + rim * 9, 78, 100) / 100;
                int index = (row * width + column) * 4;
                pixels[index] = Channel(tint.B, 0, .35 * rim);
                pixels[index + 1] = Channel(tint.G, 1, 0);
                pixels[index + 2] = Channel(tint.R, 2, -.35 * rim);
                pixels[index + 3] = (byte)Math.Round(alpha * 255);

                byte Channel(byte shade, int channel, double dispersion)
                {
                    if (image is null) return (byte)(Math.Clamp(shade + highlight + contact, 0, 255) * alpha);
                    double through = (2 * Read(image, sx + dispersion, sy, channel)
                        + Read(image, sx - 1.15, sy - .85, channel) + Read(image, sx + 1.15, sy + .85, channel)) / 4;
                    return (byte)(Math.Clamp(shade * (1 - transmission) + through * transmission + highlight + contact, 0, 255) * alpha);
                }
            }
        }
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, width * 4);
        bitmap.Freeze();
        return bitmap;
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
