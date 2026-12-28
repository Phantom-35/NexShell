using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;
using Windows.Graphics.DirectX;
using Windows.UI.Composition;
using WinRT;

namespace NexShell.Desktop;

/// <summary>
/// The picture that Liquid Glass bends. Windows only hands out a heavily blurred live backdrop and refuses to move it,
/// so real refraction needs its own source: the wallpaper file of the display, on the graphics card. The screen is never read.
/// Where a program window lies below the glass, the live backdrop takes over again.
/// </summary>
internal static class LiquidLens
{
    /// <summary>One display with its wallpaper.</summary>
    internal sealed class Scene(PixelRect area, CompositionDrawingSurface surface, byte[] light, int columns, int rows) : IDisposable
    {
        public PixelRect Area { get; } = area;
        public CompositionDrawingSurface Surface { get; } = surface;

        /// <summary>The darkest and the brightest part of the picture behind a shape, without single outliers.</summary>
        public (double Dark, double Bright) Light(double x, double y, double width, double height)
        {
            int left = Cell(x, Area.X, Area.Width, columns), right = Cell(x + width, Area.X, Area.Width, columns);
            int top = Cell(y, Area.Y, Area.Height, rows), bottom = Cell(y + height, Area.Y, Area.Height, rows);
            var values = new List<byte>((right - left + 1) * (bottom - top + 1));
            for (int row = top; row <= bottom; row++)
                for (int column = left; column <= right; column++) values.Add(light[row * columns + column]);
            values.Sort();
            return (values[values.Count / 20] / 255d, values[values.Count - 1 - values.Count / 20] / 255d);

            static int Cell(double at, int start, int size, int count) => Math.Clamp((int)((at - start) / size * count), 0, count - 1);
        }

        public void Dispose() => Surface.Dispose();
    }

    private static bool _enabled = true;
    private static List<Scene> _scenes = [];
    private static readonly List<Action> Clients = [];
    private static DispatcherTimer? _watch;
    private static CompositionGraphicsDevice? _graphics;
    private static nint _device, _context;
    private static string _known = "";
    private static bool _loading, _refused;
    private static long _looked;
    private static List<PixelRect> _windows = [];

    public static bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            Tell();
        }
    }

    /// <summary>Calls back whenever the wallpaper or the windows above it have changed.</summary>
    public static void Join(Action changed)
    {
        Clients.Add(changed);
        if (_watch is null)
        {
            _watch = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(160) };
            _watch.Tick += (_, _) => Look();
        }
        _watch.Start();
        Look();
    }

    public static void Leave(Action changed)
    {
        Clients.Remove(changed);
        if (Clients.Count == 0) _watch?.Stop();
    }

    private static void Tell()
    {
        foreach (var client in Clients.ToArray()) client();
    }

    /// <summary>The wallpaper behind a shape, or null while anything else can be seen there.</summary>
    public static Scene? Behind(PixelRect shape)
    {
        return _windows.Any(window => Overlaps(window, shape)) ? null : At(shape);
    }

    /// <summary>The wallpaper of the display, no matter what lies in front of it.</summary>
    public static Scene? At(PixelRect shape)
    {
        if (!_enabled || _refused) return null;
        int x = shape.X + shape.Width / 2, y = shape.Y + shape.Height / 2;
        return _scenes.FirstOrDefault(scene => x >= scene.Area.X && x < scene.Area.X + scene.Area.Width &&
            y >= scene.Area.Y && y < scene.Area.Y + scene.Area.Height);
    }

    private static bool Overlaps(PixelRect a, PixelRect b) =>
        a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;

    private static void Look()
    {
        if (!_enabled || _refused) return;
        var windows = DesktopScenery.Windows();
        bool moved = !windows.SequenceEqual(_windows);
        _windows = windows;
        if (!_loading && Environment.TickCount64 - _looked > 2000)
        {
            _looked = Environment.TickCount64;
            Load();
        }
        if (moved) Tell();
    }

    private static async void Load()
    {
        _loading = true;
        try
        {
            var walls = await Task.Run(DesktopScenery.Wallpapers);
            string key = string.Join('|', walls);
            bool lost = _device != 0 && Removed(_device) != 0;
            if (key == _known && !lost) return;
            var pictures = await Paint(walls);
            if (lost) Drop();
            var scenes = pictures.Select(Upload).ToList();
            var old = _scenes;
            (_scenes, _known) = (scenes, key);
            Tell();
            foreach (var scene in old) scene.Dispose();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException or NotSupportedException or
            System.IO.IOException or UnauthorizedAccessException or InvalidCastException or OutOfMemoryException)
        {
            // The live backdrop stays. A file may only be in use while Windows changes the wallpaper.
            System.Diagnostics.Trace.TraceWarning("NexShell liquid lens failed ({0:X8}).", ex.HResult);
            if (++_failures > 5) _refused = true;
        }
        finally { _loading = false; }
    }
    private static int _failures;

    private static void Drop()
    {
        _graphics?.Dispose();
        _graphics = null;
        if (_context != 0) _ = Marshal.Release(_context);
        if (_device != 0) _ = Marshal.Release(_device);
        (_context, _device) = (0, 0);
    }

    private sealed record Picture(PixelRect Area, byte[] Pixels, byte[] Light, int Columns, int Rows);

    // WPF drawings need a single-threaded apartment.
    private static Task<Picture[]> Paint(DesktopWallpaper[] walls)
    {
        var done = new TaskCompletionSource<Picture[]>();
        var thread = new Thread(() =>
        {
            try { done.SetResult([.. walls.Select(Paint)]); }
            catch (Exception ex) { done.SetException(ex); }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        }) { IsBackground = true, Name = "NexShell wallpaper", Priority = ThreadPriority.BelowNormal };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }

    private static Picture Paint(DesktopWallpaper wall)
    {
        int width = wall.Area.Width, height = wall.Area.Height;
        var drawing = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(drawing, BitmapScalingMode.HighQuality);
        using (var context = drawing.RenderOpen())
        {
            context.DrawRectangle(new SolidColorBrush(Color.FromRgb((byte)wall.Background, (byte)(wall.Background >> 8), (byte)(wall.Background >> 16))),
                null, new Rect(0, 0, width, height));
            if (wall.File.Length > 0)
            {
                using var file = System.IO.File.Open(wall.File, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete);
                var picture = BitmapDecoder.Create(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
                foreach (var place in WallpaperPlacement.Place(wall.Fit, picture.PixelWidth, picture.PixelHeight, wall.Area, wall.Desktop))
                    context.DrawImage(picture, new Rect(place.X, place.Y, place.Width, place.Height));
            }
        }
        var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        target.Render(drawing);
        var pixels = new byte[width * height * 4];
        target.CopyPixels(pixels, width * 4, 0);

        const int cell = 12;
        int columns = (width + cell - 1) / cell, rows = (height + cell - 1) / cell;
        var light = new byte[columns * rows];
        for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
            {
                double sum = 0;
                int count = 0;
                for (int y = row * cell; y < Math.Min(height, (row + 1) * cell); y += 3)
                    for (int x = column * cell; x < Math.Min(width, (column + 1) * cell); x += 3, count++)
                    {
                        int at = (y * width + x) * 4;
                        sum += .0722 * pixels[at] + .7152 * pixels[at + 1] + .2126 * pixels[at + 2];
                    }
                light[row * columns + column] = (byte)(sum / Math.Max(1, count));
            }
        return new(wall.Area, pixels, light, columns, rows);
    }

    private static unsafe Scene Upload(Picture picture)
    {
        var compositor = LiveBackdropRuntime.Get(Dispatcher.CurrentDispatcher);
        if (_graphics is null)
        {
            // 0x20: the compositor needs BGRA. The second try is the software device of Windows.
            if (D3D11CreateDevice(0, 1, 0, 0x20, 0, 0, 7, out _device, 0, out _context) < 0)
                Marshal.ThrowExceptionForHR(D3D11CreateDevice(0, 5, 0, 0x20, 0, 0, 7, out _device, 0, out _context));
            Marshal.ThrowExceptionForHR(compositor.As<ICompositorInterop>().CreateGraphicsDevice(_device, out nint graphics));
            try { _graphics = MarshalInterface<CompositionGraphicsDevice>.FromAbi(graphics); }
            finally { _ = Marshal.Release(graphics); }
        }
        var surface = _graphics.CreateDrawingSurface(new(picture.Area.Width, picture.Area.Height), DirectXPixelFormat.B8G8R8A8UIntNormalized, DirectXAlphaMode.Premultiplied);
        try
        {
            var drawing = surface.As<IDrawingSurfaceInterop>();
            var texture = new Guid("6F15AAF2-D208-4E89-9AB4-489535D34F9C");
            Marshal.ThrowExceptionForHR(drawing.BeginDraw(0, in texture, out nint target, out var offset));
            try
            {
                var box = stackalloc uint[] { (uint)offset.X, (uint)offset.Y, 0, (uint)(offset.X + picture.Area.Width), (uint)(offset.Y + picture.Area.Height), 1 };
                fixed (byte* pixels = picture.Pixels)
                {
                    // ID3D11DeviceContext::UpdateSubresource
                    var update = (delegate* unmanaged<nint, nint, uint, uint*, void*, uint, uint, void>)(*(void***)_context)[48];
                    update(_context, target, 0, box, pixels, (uint)picture.Area.Width * 4, 0);
                }
            }
            finally
            {
                _ = Marshal.Release(target);
                Marshal.ThrowExceptionForHR(drawing.EndDraw());
            }
            return new(picture.Area, surface, picture.Light, picture.Columns, picture.Rows);
        }
        catch { surface.Dispose(); throw; }
    }

    // ID3D11Device::GetDeviceRemovedReason, for example after a new graphics driver.
    private static unsafe int Removed(nint device) => ((delegate* unmanaged<nint, int>)(*(void***)device)[39])(device);

    [DllImport("d3d11.dll")] private static extern int D3D11CreateDevice(nint adapter, int driver, nint software, uint flags, nint levels, uint count, uint version,
        out nint device, nint level, out nint context);

    [StructLayout(LayoutKind.Sequential)] private struct Spot { public int X, Y; }

    [ComImport, Guid("25297D5C-3AD4-4C9C-B5CF-E36A38512330"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICompositorInterop
    {
        [PreserveSig] int CreateCompositionSurfaceForHandle(nint chain, out nint surface);
        [PreserveSig] int CreateCompositionSurfaceForSwapChain(nint chain, out nint surface);
        [PreserveSig] int CreateGraphicsDevice(nint device, out nint graphics);
    }

    [ComImport, Guid("FD04E6E3-FE0C-4C3C-AB19-A07601A576EE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDrawingSurfaceInterop
    {
        [PreserveSig] int BeginDraw(nint area, in Guid type, out nint target, out Spot offset);
        [PreserveSig] int EndDraw();
    }
}
