using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace NexShell.Windows;

internal static class ShellIconBitmap
{
    public static byte[]? Encode(nint bitmap)
    {
        if (GetObject(bitmap, Marshal.SizeOf<BitmapObject>(), out var source) == 0 ||
            source.BitsPerPixel != 32 || source.Width is < 1 or > 256 || source.Height is < 1 or > 256)
            return null;

        int stride = source.Width * 4;
        var pixels = new byte[stride * source.Height];
        var format = new BitmapInfo
        {
            Size = 40, Width = source.Width, Height = -source.Height, Planes = 1, BitsPerPixel = 32
        };
        var dc = CreateCompatibleDC(0);
        if (dc == 0) return null;
        try
        {
            if (GetDIBits(dc, bitmap, 0, (uint)source.Height, pixels, ref format, 0) != source.Height)
                return null;
        }
        finally { DeleteDC(dc); }

        // A missing alpha channel is ambiguous. Use the normal icon fallback rather than guessing from RGB.
        bool hasAlpha = false;
        for (int i = 3; i < pixels.Length; i += 4)
            hasAlpha |= pixels[i] != 0;
        if (!hasAlpha) return null;

        using var image = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppPArgb);
        var data = image.LockBits(new Rectangle(0, 0, source.Width, source.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try
        {
            for (int row = 0; row < source.Height; row++)
                Marshal.Copy(pixels, row * stride, data.Scan0 + row * data.Stride, stride);
        }
        finally { image.UnlockBits(data); }
        using var stream = new MemoryStream();
        image.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapObject
    {
        public int Type, Width, Height, WidthBytes;
        public ushort Planes, BitsPerPixel;
        public nint Bits;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, BitsPerPixel;
        public uint Compression, ImageSize;
        public int XPixelsPerMeter, YPixelsPerMeter;
        public uint ColorsUsed, ImportantColors;
    }

    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] private static extern int GetObject(nint handle, int size, out BitmapObject bitmap);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(nint dc, nint bitmap, uint start, uint lines,
        [Out] byte[] pixels, ref BitmapInfo format, uint usage);
}
