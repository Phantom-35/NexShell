using System.Runtime.InteropServices;
using NexShell.Core;

namespace NexShell.Windows;

public sealed class WindowThumbnail : IDisposable
{
    private nint _handle;

    private WindowThumbnail(nint handle) => _handle = handle;

    public static WindowThumbnail? Show(nint destination, TrackedWindow source, int width, int height)
    {
        if (!WindowTracker.IsCurrent(source) || source.Minimized
            || DwmRegisterThumbnail(destination, source.Handle, out nint handle) < 0)
            return null;

        var thumbnail = new WindowThumbnail(handle);
        if (DwmQueryThumbnailSourceSize(handle, out Size native) < 0 || native.Width < 1 || native.Height < 1)
        {
            thumbnail.Dispose();
            return null;
        }

        double scale = Math.Min((double)width / native.Width, (double)height / native.Height);
        int scaledWidth = Math.Clamp((int)(scale * native.Width), 1, width);
        int scaledHeight = Math.Clamp((int)(scale * native.Height), 1, height);
        int x = (width - scaledWidth) / 2;
        int y = (height - scaledHeight) / 2;
        var properties = new ThumbnailProperties
        {
            Flags = 1 | 4 | 8,
            Destination = new Rect { Left = x, Top = y, Right = x + scaledWidth, Bottom = y + scaledHeight },
            Opacity = 255,
            Visible = true
        };
        if (DwmUpdateThumbnailProperties(handle, in properties) >= 0)
            return thumbnail;

        thumbnail.Dispose();
        return null;
    }

    public void Dispose()
    {
        if (_handle == 0)
            return;
        DwmUnregisterThumbnail(_handle);
        _handle = 0;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct Size { public int Width, Height; }

    [StructLayout(LayoutKind.Sequential)]
    private struct ThumbnailProperties
    {
        public uint Flags;
        public Rect Destination;
        public Rect Source;
        public byte Opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool Visible;
        [MarshalAs(UnmanagedType.Bool)] public bool SourceOnly;
    }

    [DllImport("dwmapi.dll")] private static extern int DwmRegisterThumbnail(nint destination, nint source, out nint thumbnail);
    [DllImport("dwmapi.dll")] private static extern int DwmUnregisterThumbnail(nint thumbnail);
    [DllImport("dwmapi.dll")] private static extern int DwmQueryThumbnailSourceSize(nint thumbnail, out Size size);
    [DllImport("dwmapi.dll")] private static extern int DwmUpdateThumbnailProperties(nint thumbnail, in ThumbnailProperties data);
}
