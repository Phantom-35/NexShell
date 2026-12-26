using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NexShell.Desktop;

internal static class StatusSymbolSheet
{
    private static readonly (StatusSymbol Symbol, int Level)[] Shown =
    [
        (StatusSymbol.Chevron, 0), (StatusSymbol.Stick, 0), (StatusSymbol.Wireless, 0), (StatusSymbol.Wired, 0), (StatusSymbol.Offline, 0),
        (StatusSymbol.Muted, 0), (StatusSymbol.Sound, 1), (StatusSymbol.Sound, 3), (StatusSymbol.Battery, 100), (StatusSymbol.Battery, 62),
        (StatusSymbol.Battery, 12), (StatusSymbol.Charging, 70), (StatusSymbol.Controls, 0), (StatusSymbol.Play, 0), (StatusSymbol.Pause, 0)
    ];

    /// <summary>The upper edge of the battery has to be one clean row at every scale, without a grey one beside it.</summary>
    public static void Check()
    {
        foreach (double scale in new[] { 1, 1.05, 1.25, 1.5, 1.75, 2, 2.5 })
        {
            var row = Row([(StatusSymbol.Battery, 0)], scale, Brushes.White, null);
            int column = row.PixelWidth / 3, line = (int)Math.Max(1, Math.Round(scale));
            var pixels = new byte[row.PixelWidth * row.PixelHeight * 4];
            row.CopyPixels(pixels, row.PixelWidth * 4, 0);
            var alphas = Enumerable.Range(0, row.PixelHeight / 2).Select(y => (int)pixels[(y * row.PixelWidth + column) * 4 + 3]).Where(value => value > 3).ToArray();
            if (alphas.Length != line || alphas.Max() - alphas.Min() > 3)
                throw new InvalidOperationException($"The battery frame is blurred at {scale:P0}: {string.Join(", ", alphas)}.");
        }
        Console.WriteLine("PASS status symbols keep whole pixels at every scale.");
    }

    public static void Save(string file)
    {
        var sheet = new StackPanel();
        foreach (bool dark in new[] { true, false })
            foreach (double scale in new[] { 1, 1.25, 1.5, 2 })
            {
                var row = Row(Shown, scale, dark ? Brushes.White : Brushes.Black, dark ? new SolidColorBrush(Color.FromRgb(34, 52, 96)) : Brushes.Gainsboro);
                double zoom = 4 / scale;
                var image = new Image { Source = row, Width = row.PixelWidth * zoom, Height = row.PixelHeight * zoom, HorizontalAlignment = HorizontalAlignment.Left };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
                sheet.Children.Add(image);
            }
        sheet.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        sheet.Arrange(new Rect(sheet.DesiredSize));
        var bitmap = new RenderTargetBitmap((int)sheet.ActualWidth, (int)sheet.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(sheet);
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } };
        using var stream = File.Create(file);
        encoder.Save(stream);
    }

    private static RenderTargetBitmap Row((StatusSymbol Symbol, int Level)[] symbols, double scale, Brush ink, Brush? ground)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Background = ground };
        double gap = Math.Round(5 * scale) / scale;
        foreach (var (symbol, level) in symbols)
        {
            var glyph = new StatusGlyph { Margin = new Thickness(gap), Foreground = ink };
            glyph.Show(symbol, level);
            glyph.Fit(16, scale);
            row.Children.Add(glyph);
        }
        row.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        row.Arrange(new Rect(row.DesiredSize));
        var bitmap = new RenderTargetBitmap((int)Math.Round(row.ActualWidth * scale), (int)Math.Round(row.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(row);
        return bitmap;
    }
}
