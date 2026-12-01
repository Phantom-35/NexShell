
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NexShell.Core;

namespace NexShell.Desktop;

internal sealed record ShelfFile(string Path, bool Available, bool Folder, long? Bytes, ImageSource? Image)
{
    public string Name => System.IO.Path.GetFileName(Path);
}

internal static class ShelfFiles
{
    public static bool LocalDrive(string path)
    {
        if (!ShelfModel.Valid(path))
            return false;
        try { return new DriveInfo(path[..3]).DriveType is DriveType.Fixed or DriveType.Removable or DriveType.Ram; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    public static ShelfFile Inspect(string path, bool previews, CancellationToken token)
    {
        ShelfFile missing = new(path, false, false, null, null);
        try
        {
            if (!LocalDrive(path))
                return missing;
            for (string? part = path; part is { Length: > 3 }; part = Path.GetDirectoryName(part))
            {
                token.ThrowIfCancellationRequested();
                if (File.GetAttributes(part).HasFlag(FileAttributes.ReparsePoint))
                    return missing;
            }
            if (File.GetAttributes(path).HasFlag(FileAttributes.Directory))
                return new(path, true, true, null, null);

            long bytes = new FileInfo(path).Length;
            var file = new ShelfFile(path, true, false, bytes, null);
            if (!previews || bytes is < 24 or > 4 * 1024 * 1024)
                return file;
            // Keep the preview path restricted to regular PNG and JPEG files with bounded dimensions.
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension is not (".png" or ".jpg" or ".jpeg"))
                return file;
            token.ThrowIfCancellationRequested();
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan);
                if (stream.Length is < 24 or > 4 * 1024 * 1024 || !ImageDimensionsAllowed(stream, extension))
                    return file;
                stream.Position = 0;
                var image = new BitmapImage();
                image.BeginInit();
                image.StreamSource = stream;
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 72;
                image.EndInit();
                image.Freeze();
                return file with { Image = image };
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or
                InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException) { return file; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return missing; }
    }

    private static bool ImageDimensionsAllowed(Stream stream, string extension)
    {
        if (extension == ".png")
        {
            Span<byte> header = stackalloc byte[24];
            stream.ReadExactly(header);
            return header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
                && header.Slice(12, 4).SequenceEqual("IHDR"u8)
                && Dimensions(BinaryPrimitives.ReadInt32BigEndian(header[16..]), BinaryPrimitives.ReadInt32BigEndian(header[20..]));
        }
        if (stream.ReadByte() != 0xff || stream.ReadByte() != 0xd8)
            return false;
        Span<byte> size = stackalloc byte[2];
        Span<byte> frame = stackalloc byte[5];
        while (stream.Position < Math.Min(stream.Length, 256 * 1024) && stream.ReadByte() == 0xff)
        {
            int marker;
            do { marker = stream.ReadByte(); } while (marker == 0xff);
            if (marker is < 0xc0 or 0xda or 0xd9)
                return false;
            stream.ReadExactly(size);
            int length = BinaryPrimitives.ReadUInt16BigEndian(size);
            if (length < 2)
                return false;
            if (marker is 0xc0 or 0xc1 or 0xc2)
            {
                if (length < 7)
                    return false;
                stream.ReadExactly(frame);
                return Dimensions(BinaryPrimitives.ReadUInt16BigEndian(frame[3..]), BinaryPrimitives.ReadUInt16BigEndian(frame[1..]));
            }
            stream.Seek(length - 2, SeekOrigin.Current);
        }
        return false;
    }

    private static bool Dimensions(int width, int height) =>
        width is >= 1 and <= 4096 && height is >= 1 and <= 4096 && (long)width * height <= 8_000_000;

    public static void ShowLocation(ShelfFile file)
    {
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        string folder = file.Folder ? file.Path : Path.GetDirectoryName(file.Path)!;
        using var process = Process.Start(new ProcessStartInfo(explorer) { ArgumentList = { folder }, UseShellExecute = false });
    }

    public static BitmapSource ClipboardPreview(byte[] data)
    {
        var header = data.AsSpan();
        int width = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
        int signedHeight = BinaryPrimitives.ReadInt32LittleEndian(header[8..]);
        int height = Math.Abs(signedHeight);
        int bpp = BinaryPrimitives.ReadUInt16LittleEndian(header[14..]);
        int stride = (width * bpp + 31) / 32 * 4;
        // Downsample during copy to avoid a second full decoded bitmap per history entry.
        int divisor = (Math.Max(width, height) + 99) / 100;
        int w = (width + divisor - 1) / divisor, h = (height + divisor - 1) / divisor;
        var thumb = new byte[w * h * 3];
        for (int y = 0; y < h; y++)
        {
            int source = signedHeight > 0 ? height - 1 - y * divisor : y * divisor;
            for (int x = 0; x < w; x++)
                header.Slice(40 + source * stride + x * divisor * (bpp / 8), 3).CopyTo(thumb.AsSpan((y * w + x) * 3));
        }
        var image = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr24, null, thumb, w * 3);
        image.Freeze();
        return image;
    }
}
