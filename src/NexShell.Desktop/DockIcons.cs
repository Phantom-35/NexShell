using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>
/// Pictures of all programs. The Dock takes them in full size, lists and Start in a smaller one that costs a quarter of the memory.
/// Finished pictures are kept on disk, so Windows draws each of them only once.
/// </summary>
internal sealed class DockIcons(ShellApps shell, string? folder = null)
{
    // Sharp for 64 units at 160 percent.
    private const int SmallSize = 104;
    private const int LargeLimit = 128, SmallLimit = 600;
    private readonly Dictionary<string, Task<ImageSource?>> _large = new(StringComparer.OrdinalIgnoreCase), _small = new(StringComparer.OrdinalIgnoreCase);
    private readonly IconCache? _cache = folder is null ? null : new(Path.Combine(folder, "icons.cache"));
    private Dictionary<string, string> _stamps = new(StringComparer.OrdinalIgnoreCase);
    private static readonly string Build = Environment.OSVersion.Version.ToString();

    public Task<ImageSource?> Get(string key, string? executable) => Picture(_large, LargeLimit, key, executable, 0);
    public Task<ImageSource?> Small(string key, string? executable) => Picture(_small, SmallLimit, key, executable, SmallSize);

    private Task<ImageSource?> Picture(Dictionary<string, Task<ImageSource?>> images, int limit, string key, string? executable, int size)
    {
        if (images.TryGetValue(key, out var known)) return known;
        if (images.Count >= limit) images.Remove(images.Keys.First());
        return images[key] = Load(key, executable, size);
    }

    /// <summary>All programs on the same rounded tile. A change empties the store.</summary>
    public bool Even
    {
        get => _even;
        set
        {
            if (_even == value) return;
            _even = value;
            Forget();
        }
    }
    private bool _even = true;

    /// <summary>Takes over a new catalog. Only pictures whose source has changed are drawn again.</summary>
    public void Know(IEnumerable<InstalledApp> apps)
    {
        var stamps = apps.ToDictionary(app => app.Key, app => app.Stamp, StringComparer.OrdinalIgnoreCase);
        foreach (var images in new[] { _large, _small })
            foreach (string key in images.Keys.ToArray())
                if (_stamps.GetValueOrDefault(key) != stamps.GetValueOrDefault(key) || images[key] is { IsCompleted: true, Result: null }) images.Remove(key);
        _stamps = stamps;
    }

    /// <summary>Draws everything ahead of time, one after another, so a program can still start in between.</summary>
    public async Task Warm(IReadOnlyList<InstalledApp> apps)
    {
        bool even = _even;
        // What is on disk only has to be decoded and may run at once.
        await Task.WhenAll(apps.Where(app => _cache?.Has(CacheKey(app.Key), Stamp(app.Key, app.Executable) ?? "") == true).Select(app => Small(app.Key, app.Executable)));
        foreach (var app in apps)
        {
            if (even != _even) return;
            await Small(app.Key, app.Executable);
        }
        if (_cache is { } cache) await Task.Run(cache.Save);
    }

    /// <summary>For the refresh button: Windows draws everything again.</summary>
    public void Clear()
    {
        Forget();
        _cache?.Clear();
    }

    private void Forget()
    {
        _large.Clear();
        _small.Clear();
    }

    private readonly Dictionary<string, Task<ImageSource?>> _files = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The picture Windows shows for a file. Files of one kind share it, only programs and icons bring their own.</summary>
    public Task<ImageSource?> File(string path, bool folder)
    {
        string kind = Path.GetExtension(path).ToLowerInvariant();
        // These name their picture themselves, even one on a foreign server. Windows would sign in there for it.
        if (!folder && kind is ".url" or ".library-ms" or ".search-ms" or ".searchconnector-ms") return Task.FromResult<ImageSource?>(null);
        if (folder) path = Environment.SystemDirectory;
        string key = folder ? "folder" : kind is "" or ".exe" or ".ico" or ".appref-ms" ? path : kind;
        if (_files.TryGetValue(key, out var known) && known is not { IsCompleted: true, Result: null }) return known;
        if (_files.Count >= 120) _files.Remove(_files.Keys.First());
        return _files[key] = Draw();

        async Task<ImageSource?> Draw() => await shell.FileIconAsync(path) is { } bytes ? await Task.Run(() => Decode(bytes, 72)) : null;
    }

    private string CacheKey(string key) => _even ? key : key + "|plain";

    // Without a known source a picture could never be recognized as outdated, so it is not kept.
    private string? Stamp(string key, string? executable)
    {
        if (_stamps.TryGetValue(key, out var stamp)) return Build + "|" + stamp;
        return executable is null ? null : StartShortcuts.Stamp(new FileInfo(executable)) is { Length: > 0 } file ? Build + "|" + file : null;
    }

    private async Task<ImageSource?> Load(string key, string? executable, int size)
    {
        try
        {
            string cacheKey = CacheKey(key);
            bool even = _even;
            string? stamp = _cache is null ? null : Stamp(key, executable);
            if (_cache is not null && (stamp is not null || _stamps.Count == 0) &&
                await Task.Run(() => _cache.Read(cacheKey, stamp) is { } kept ? Decode(kept, size) : null) is { } ready) return ready;
            if (await shell.IconAsync(key, executable) is not { } bytes) return null;
            // Drawing the tile takes a few milliseconds and must not hold up the interface.
            byte[] png = await shell.Run(() => Encode(even ? AppTile.Create(WithoutFrame(Read(bytes, 0))) : WithoutFrame(Read(bytes, 0))));
            if (stamp is not null) _cache!.Write(cacheKey, stamp, png);
            return await Task.Run(() => Decode(png, size));
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    // A damaged picture counts as missing.
    private static ImageSource? Decode(byte[] bytes, int size)
    {
        try { return Read(bytes, size); }
        catch (Exception ex) when (ex is IOException or NotSupportedException or InvalidOperationException or ArgumentException) { return null; }
    }

    private static BitmapImage Read(byte[] bytes, int size)
    {
        using var png = new MemoryStream(bytes, writable: false);
        var icon = new BitmapImage();
        icon.BeginInit();
        icon.CacheOption = BitmapCacheOption.OnLoad;
        icon.DecodePixelWidth = size;
        icon.StreamSource = png;
        icon.EndInit();
        icon.Freeze();
        return icon;
    }

    private static byte[] Encode(BitmapSource image)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var png = new MemoryStream();
        encoder.Save(png);
        return png.ToArray();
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
