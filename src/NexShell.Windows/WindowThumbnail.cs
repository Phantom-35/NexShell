using System.Runtime.InteropServices;
using NexShell.Core;

namespace NexShell.Windows;

public sealed class WindowThumbnail : IDisposable
{
    private nint _handle;
    private WindowThumbnail(nint handle) => _handle = handle;

    public static WindowThumbnail? Show(nint destination, TrackedWindow source, PixelRect area)
    {
        if (source.Minimized || !WindowTracker.IsCurrent(source) ||
            GetWindowDisplayAffinity(source.Handle, out uint affinity) && affinity != 0 ||
            DwmRegisterThumbnail(destination, source.Handle, out nint handle) < 0)
            return null;

        var link = new WindowThumbnail(handle);
        if (DwmQueryThumbnailSourceSize(handle, out Size native) >= 0)
        {
            var fitted = DockPreviewPlacement.Letterbox(area, native.Width, native.Height);
            if (fitted.Width > 0 && DwmUpdateThumbnailProperties(handle, new ThumbnailProperties
                {
                    Flags = 1 | 4 | 8,
                    Destination = new(fitted.X, fitted.Y, fitted.X + fitted.Width, fitted.Y + fitted.Height),
                    Opacity = 255,
                    Visible = true
                }) >= 0)
                return link;
        }
        link.Dispose();
        return null;
    }

    public void Dispose()
    {
        if (_handle == 0) return;
        _ = DwmUnregisterThumbnail(_handle);
        _handle = 0;
    }

    [StructLayout(LayoutKind.Sequential)] private readonly record struct Rect(int Left, int Top, int Right, int Bottom);
    [StructLayout(LayoutKind.Sequential)] private struct Size { public int Width, Height; }
    [StructLayout(LayoutKind.Sequential)] private struct ThumbnailProperties
    {
        public uint Flags;
        public Rect Destination;
        public Rect Source;
        public byte Opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool Visible;
        [MarshalAs(UnmanagedType.Bool)] public bool SourceOnly;
    }
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowDisplayAffinity(nint window, out uint affinity);
    [DllImport("dwmapi.dll")] private static extern int DwmRegisterThumbnail(nint destination, nint source, out nint thumbnail);
    [DllImport("dwmapi.dll")] private static extern int DwmUnregisterThumbnail(nint thumbnail);
    [DllImport("dwmapi.dll")] private static extern int DwmQueryThumbnailSourceSize(nint thumbnail, out Size size);
    [DllImport("dwmapi.dll")] private static extern int DwmUpdateThumbnailProperties(nint thumbnail, in ThumbnailProperties data);
}
