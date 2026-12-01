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
            return icon;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }
}
