using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NexShell.Desktop;

/// <summary>A decoded cover, its leading colour and a soft colour field for each theme.</summary>
internal sealed record IslandCover(ImageBrush Image, Color? Tone, ImageBrush GlowDark, ImageBrush GlowLight)
{
    private const int Field = 40;

    public static IslandCover? Decode(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.OnDemand).Frames[0];
        int width = frame.PixelWidth, height = frame.PixelHeight;
        if (width is < 1 or > 8192 || height is < 1 or > 8192) return null;
        stream.Position = 0;
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        if (width >= height) bitmap.DecodePixelWidth = Math.Min(width, 360);
        else bitmap.DecodePixelHeight = Math.Min(height, 360);
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        var colors = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
        int stride = colors.PixelWidth * 4;
        var pixels = new byte[stride * colors.PixelHeight];
        colors.CopyPixels(pixels, stride, 0);
        var field = Blur(Shrink(pixels, colors.PixelWidth, colors.PixelHeight));
        return new(Brush(bitmap), Leading(pixels), Brush(Paint(field, light: false)), Brush(Paint(field, light: true)));
    }

    private static ImageBrush Brush(BitmapSource source)
    {
        var brush = new ImageBrush(source) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        return brush;
    }

    // An average turns a colourful cover grey. The strongest hue is what people remember of it.
    private static Color? Leading(byte[] pixels)
    {
        const int bins = 24;
        var sums = new double[bins, 4];
        int counted = 0;
        for (int i = 0; i < pixels.Length; i += 16)
        {
            if (pixels[i + 3] < 128) continue;
            counted++;
            double b = pixels[i] / 255d, g = pixels[i + 1] / 255d, r = pixels[i + 2] / 255d;
            double max = Math.Max(r, Math.Max(g, b)), chroma = max - Math.Min(r, Math.Min(g, b));
            if (chroma < .12) continue;
            double hue = max == r ? (g - b) / chroma : max == g ? 2 + (b - r) / chroma : 4 + (r - g) / chroma;
            int bin = (int)((hue + 6) % 6 / 6 * bins) % bins;
            double weight = chroma * chroma * max;
            sums[bin, 0] += r * weight; sums[bin, 1] += g * weight; sums[bin, 2] += b * weight; sums[bin, 3] += weight;
        }
        double Near(int bin, int part) => sums[(bin + bins - 1) % bins, part] + sums[bin, part] + sums[(bin + 1) % bins, part];
        int best = Enumerable.Range(0, bins).MaxBy(bin => Near(bin, 3));
        double total = Near(best, 3);
        if (counted == 0 || total / counted < .002) return null;
        return Color.FromRgb(Byte(Near(best, 0) / total), Byte(Near(best, 1) / total), Byte(Near(best, 2) / total));
    }

    private static double[] Shrink(byte[] pixels, int width, int height)
    {
        var field = new double[Field * Field * 3];
        for (int y = 0; y < Field; y++)
            for (int x = 0; x < Field; x++)
            {
                int left = x * width / Field, right = Math.Max(left + 1, (x + 1) * width / Field);
                int top = y * height / Field, bottom = Math.Max(top + 1, (y + 1) * height / Field);
                double r = 0, g = 0, b = 0;
                for (int row = top; row < bottom; row++)
                    for (int column = left; column < right; column++)
                    {
                        int at = (row * width + column) * 4;
                        b += Linear(pixels[at]); g += Linear(pixels[at + 1]); r += Linear(pixels[at + 2]);
                    }
                double count = (right - left) * (bottom - top);
                int target = (y * Field + x) * 3;
                field[target] = r / count; field[target + 1] = g / count; field[target + 2] = b / count;
            }
        return field;
    }

    // Three box passes are close to a Gaussian and leave no edge of the picture visible.
    private static double[] Blur(double[] source)
    {
        const int radius = 5;
        for (int pass = 0; pass < 6; pass++)
        {
            var next = new double[source.Length];
            bool across = pass % 2 == 0;
            for (int y = 0; y < Field; y++)
                for (int x = 0; x < Field; x++)
                    for (int part = 0; part < 3; part++)
                    {
                        double sum = 0;
                        for (int step = -radius; step <= radius; step++)
                        {
                            int column = across ? Math.Clamp(x + step, 0, Field - 1) : x, row = across ? y : Math.Clamp(y + step, 0, Field - 1);
                            sum += source[(row * Field + column) * 3 + part];
                        }
                        next[(y * Field + x) * 3 + part] = sum / (2 * radius + 1);
                    }
            source = next;
        }
        return source;
    }

    // The luminance is bounded in linear light, so text keeps its contrast on every cover.
    private static BitmapSource Paint(double[] field, bool light)
    {
        var pixels = new byte[Field * Field * 4];
        for (int i = 0; i < Field * Field; i++)
        {
            double r = field[i * 3], g = field[i * 3 + 1], b = field[i * 3 + 2];
            double gray = Luminance(r, g, b);
            (r, g, b) = (Vivid(r), Vivid(g), Vivid(b));
            double level = Luminance(r, g, b);
            if (light)
            {
                double mix = Math.Max(.34, level >= IslandPalette.GlowLight ? 0 : (IslandPalette.GlowLight - level) / (1 - level));
                (r, g, b) = (r + (1 - r) * mix, g + (1 - g) * mix, b + (1 - b) * mix);
            }
            else if (level > IslandPalette.GlowDark)
            {
                double scale = IslandPalette.GlowDark / level;
                (r, g, b) = (r * scale, g * scale, b * scale);
            }
            pixels[i * 4] = Gamma(b); pixels[i * 4 + 1] = Gamma(g); pixels[i * 4 + 2] = Gamma(r); pixels[i * 4 + 3] = 255;

            double Vivid(double value) => Math.Clamp(gray + (value - gray) * (light ? 1.8 : 1.35), 0, 1);
        }
        var bitmap = BitmapSource.Create(Field, Field, 96, 96, PixelFormats.Bgr32, null, pixels, Field * 4);
        bitmap.Freeze();
        return bitmap;
    }

    private static double Luminance(double r, double g, double b) => .2126 * r + .7152 * g + .0722 * b;
    private static double Linear(byte value) => value / 255d is var s && s <= .04045 ? s / 12.92 : Math.Pow((s + .055) / 1.055, 2.4);
    private static byte Gamma(double value) => Byte(value <= .0031308 ? value * 12.92 : 1.055 * Math.Pow(value, 1 / 2.4) - .055);
    private static byte Byte(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);
}
