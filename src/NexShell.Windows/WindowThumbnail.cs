using System.Runtime.InteropServices;
using NexShell.Core;

namespace NexShell.Windows;

public sealed class WindowThumbnail : IDisposable
{
    private nint _handle;
    private PixelRect? _shown;
    private WindowThumbnail(nint handle) => _handle = handle;
    public int Width { get; private init; }
    public int Height { get; private init; }

    /// <summary>The last picture of a minimized window. Null when Windows only kept its small title stub.</summary>
    public static WindowThumbnail? Rest(nint destination, TrackedWindow source)
    {
        if (!WindowTracker.IsCurrent(source) || GetWindowDisplayAffinity(source.Handle, out uint affinity) && affinity != 0 ||
            DwmRegisterThumbnail(destination, source.Handle, out nint handle) < 0) return null;
        if (DwmQueryThumbnailSourceSize(handle, out Size native) >= 0 && native.Width >= 100 && native.Height >= 60)
            return new(handle) { Width = native.Width, Height = native.Height };
        _ = DwmUnregisterThumbnail(handle);
        return null;
    }

    public void Move(PixelRect area)
    {
        var fitted = DockPreviewPlacement.Letterbox(area, Width, Height);
        if (_handle == 0 || fitted == _shown || fitted.Width <= 0) return;
        _shown = fitted;
        _ = DwmUpdateThumbnailProperties(_handle, new ThumbnailProperties
        {
            Flags = 1 | 4 | 8, Opacity = 255, Visible = true,
            Destination = new(fitted.X, fitted.Y, fitted.X + fitted.Width, fitted.Y + fitted.Height)
        });
    }

    public void Hide()
    {
        if (_handle == 0 || _shown is null) return;
        _shown = null;
        _ = DwmUpdateThumbnailProperties(_handle, new ThumbnailProperties { Flags = 8 });
    }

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
    [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct ThumbnailProperties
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
