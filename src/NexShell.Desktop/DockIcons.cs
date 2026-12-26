using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NexShell.Windows;

namespace NexShell.Desktop;

internal sealed class DockIcons(ShellApps shell)
{
    private readonly Dictionary<string, Task<ImageSource?>> _images = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<string> _order = new();

    public Task<ImageSource?> Get(string key, string? executable)
    {
        if (_images.TryGetValue(key, out var cached))
            return cached;
        if (_images.Count >= 256)
            _images.Remove(_order.Dequeue());
        var task = Load(key, executable);
        _images.Add(key, task);
        _order.Enqueue(key);
        return task;
    }

    /// <summary>All programs on the same rounded tile. A change empties the store.</summary>
    public bool Even
    {
        get => _even;
        set
        {
            if (_even == value) return;
            _even = value;
            Clear();
        }
    }
    private bool _even = true;

    public void Clear()
    {
        _images.Clear();
        _order.Clear();
    }

    private async Task<ImageSource?> Load(string key, string? executable)
    {
        try
        {
            var bytes = await shell.IconAsync(key, executable);
            if (bytes is null)
                return null;
            using var png = new MemoryStream(bytes, writable: false);
            var icon = new BitmapImage();
            icon.BeginInit();
            icon.CacheOption = BitmapCacheOption.OnLoad;
            icon.StreamSource = png;
            icon.EndInit();
            icon.Freeze();
            var plain = WithoutFrame(icon);
            return _even ? AppTile.Create(plain) : plain;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    // Programs that only bring a small icon get it from Windows in the middle of an empty box with a thin outline.
    // Only the icon itself is shown, so it reaches the size of its neighbours.
    internal static BitmapSource WithoutFrame(BitmapSource icon)
    {
        int width = icon.PixelWidth, height = icon.PixelHeight;
        if (width < 64 || height != width) return icon;
        var source = icon.Format == PixelFormats.Bgra32 ? icon : new FormatConvertedBitmap(icon, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[width * height * 4];
        source.CopyPixels(pixels, width * 4, 0);
        const int outline = 4;
        int left = width, top = height, right = -1, bottom = -1;
        for (int y = outline; y < height - outline; y++)
            for (int x = outline; x < width - outline; x++)
                if (pixels[(y * width + x) * 4 + 3] > 8)
                    (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
        if (right < 0) return icon;
        int size = Math.Max(right - left, bottom - top) + 1;
        if (size > width * .55) return icon;
        // Centered on the content, with a hair of air around it.
        size = Math.Min(width, size + 2);
        int startX = Math.Clamp((left + right + 1 - size) / 2, 0, width - size), startY = Math.Clamp((top + bottom + 1 - size) / 2, 0, height - size);
        var cropped = new CroppedBitmap(source, new System.Windows.Int32Rect(startX, startY, size, size));
        cropped.Freeze();
        return cropped;
    }
}
