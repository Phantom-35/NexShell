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
    internal class Scene(PixelRect area, CompositionDrawingSurface surface, byte[] light, int columns, int rows, byte[]? colours = null) : IDisposable
    {
        public PixelRect Area { get; } = area;
        public CompositionDrawingSurface Surface { get; } = surface;

        /// <summary>The darkest and the brightest part of the picture behind a shape, without single outliers.</summary>
        public virtual (double Dark, double Bright) Light(double x, double y, double width, double height)
        {
            int left = Cell(x, Area.X, Area.Width, columns), right = Cell(x + width, Area.X, Area.Width, columns);
            int top = Cell(y, Area.Y, Area.Height, rows), bottom = Cell(y + height, Area.Y, Area.Height, rows);
            Span<int> counts = stackalloc int[256];
            counts.Clear();
            for (int row = top; row <= bottom; row++)
                for (int column = left; column <= right; column++) counts[light[row * columns + column]]++;
            var (dark, bright) = LensModel.Percentiles(counts, (right - left + 1) * (bottom - top + 1));
            return (dark / 255d, bright / 255d);
        }

        /// <summary>The average colour around a shape, or null while it is not known.</summary>
        public virtual (double Red, double Green, double Blue)? Tone(double x, double y, double width, double height, double reach)
        {
            if (colours is null) return null;
            int left = Cell(x - reach, Area.X, Area.Width, columns), right = Cell(x + width + reach, Area.X, Area.Width, columns);
            int top = Cell(y - reach, Area.Y, Area.Height, rows), bottom = Cell(y + height + reach, Area.Y, Area.Height, rows);
            double red = 0, green = 0, blue = 0, count = (right - left + 1) * (bottom - top + 1) * 255d;
            for (int row = top; row <= bottom; row++)
                for (int column = left; column <= right; column++)
                {
                    int at = (row * columns + column) * 3;
                    (blue, green, red) = (blue + colours[at], green + colours[at + 1], red + colours[at + 2]);
                }
            return (red / count, green / count, blue / count);
        }

        /// <summary>The scene in a few coarse colours, blue first, and the place they cover. Null while nothing is known.</summary>
        public virtual (byte[] Colours, int Columns, int Rows, PixelRect Area)? Coarse => colours is null ? null : (colours, columns, rows, Area);

        /// <summary>
        /// The scene below a part of the screen as the glass shows it: blurred and darkened for the text. WPF can paint it
        /// in the same picture as its content, while the real glass follows a few pictures later.
        /// </summary>
        public System.Windows.Media.Imaging.BitmapSource? Blurred(PixelRect part, PixelRect shape, bool light, double pixelsPerUnit)
        {
            if (Coarse is not { } coarse || part.Width < 1 || part.Height < 1) return null;
            // Three soft passes over cells of this size are as soft as the glass of the open Island, 12 units.
            double cell = 8 * pixelsPerUnit;
            int wide = Math.Max(2, (int)Math.Round(part.Width / cell)), high = Math.Max(2, (int)Math.Round(part.Height / cell));
            var picture = Blur(coarse, part, wide, high);
            var (dark, bright) = Light(shape.X, shape.Y, shape.Width, shape.Height);
            var (gain, lift) = LensModel.Range(dark, bright, light);
            var pixels = new byte[wide * high * 4];
            for (int at = 0; at < wide * high; at++)
            {
                double own = .0722 * picture[at * 3] + .7152 * picture[at * 3 + 1] + .2126 * picture[at * 3 + 2];
                for (int part3 = 0; part3 < 3; part3++)
                    pixels[at * 4 + part3] = (byte)Math.Round(255 * Math.Clamp(Math.Clamp(own + (picture[at * 3 + part3] - own) * 1.25, 0, 1) * gain + lift, 0, 1));
                pixels[at * 4 + 3] = 255;
            }
            var result = BitmapSource.Create(wide, high, 96d * wide * pixelsPerUnit / part.Width, 96d * high * pixelsPerUnit / part.Height, PixelFormats.Bgra32, null, pixels, wide * 4);
            result.Freeze();
            return result;
        }

        // A single blurred grid belongs to the current sample. The final tint still uses the exact opening size.
        private (PixelRect Part, int Width, int Height, double[] Grid)? _blur;
        internal bool Prepared => _blur is not null;

        internal void Prepare(PixelRect part, double scale)
        {
            if (Coarse is not { } coarse || part.Width <= 0 || part.Height <= 0 || scale <= 0) return;
            double cell = 8 * scale;
            Blur(coarse, part, Math.Max(2, (int)Math.Round(part.Width / cell)), Math.Max(2, (int)Math.Round(part.Height / cell)));
        }

        protected void InvalidateBlur() => _blur = null;

        private double[] Blur((byte[] Colours, int Columns, int Rows, PixelRect Area) coarse, PixelRect part, int wide, int high)
        {
            if (_blur is { } cached && cached.Part == part && cached.Width == wide && cached.Height == high)
                return cached.Grid;
            var picture = new double[wide * high * 3];
            for (int y = 0; y < high; y++)
                for (int x = 0; x < wide; x++)
                {
                    double across = Math.Clamp((part.X + (x + .5) * part.Width / wide - coarse.Area.X) / coarse.Area.Width * coarse.Columns - .5, 0, coarse.Columns - 1);
                    double down = Math.Clamp((part.Y + (y + .5) * part.Height / high - coarse.Area.Y) / coarse.Area.Height * coarse.Rows - .5, 0, coarse.Rows - 1);
                    int column = (int)across, row = (int)down, right = Math.Min(column + 1, coarse.Columns - 1), below = Math.Min(row + 1, coarse.Rows - 1);
                    (across, down) = (across - column, down - row);
                    for (int part3 = 0; part3 < 3; part3++)
                    {
                        double At(int c, int r) => coarse.Colours[(r * coarse.Columns + c) * 3 + part3] / 255d;
                        picture[(y * wide + x) * 3 + part3] = (At(column, row) * (1 - across) + At(right, row) * across) * (1 - down) +
                            (At(column, below) * (1 - across) + At(right, below) * across) * down;
                    }
                }
            var next = new double[picture.Length];
            for (int turn = 0; turn < 3; turn++)
            {
                for (int y = 0; y < high; y++)
                    for (int x = 0; x < wide; x++)
                        for (int part3 = 0; part3 < 3; part3++)
                        {
                            double sum = 0;
                            for (int dy = -1; dy <= 1; dy++)
                                for (int dx = -1; dx <= 1; dx++)
                                    sum += picture[(Math.Clamp(y + dy, 0, high - 1) * wide + Math.Clamp(x + dx, 0, wide - 1)) * 3 + part3];
                            next[(y * wide + x) * 3 + part3] = sum / 9;
                        }
                (picture, next) = (next, picture);
            }
            _blur = (part, wide, high, picture);
            return picture;
        }

        private static int Cell(double at, int start, int size, int count) => Math.Clamp((int)((at - start) / size * count), 0, count - 1);

        public virtual void Dispose() => Surface.Dispose();
    }

    private static bool _enabled = true;
    private static List<Scene> _scenes = [];
    private static readonly List<LiveBackdrop> Clients = [];
    private static DispatcherTimer? _watch;
    private static CompositionGraphicsDevice? _graphics;
    private static nint _device, _context;
    private static string _known = "";
    private static bool _loading;
    private static long _looked;
    private static List<SceneryWindow> _windows = [];
    private static List<PixelRect> _displays = [];

    /// <summary>All program windows, the topmost first.</summary>
    public static IReadOnlyList<SceneryWindow> Windows => _windows;

    /// <summary>The display a shape lies on.</summary>
    public static PixelRect? Display(PixelRect shape)
    {
        int x = shape.X + shape.Width / 2, y = shape.Y + shape.Height / 2;
        foreach (var area in _displays)
            if (x >= area.X && x < area.X + area.Width && y >= area.Y && y < area.Y + area.Height) return area;
        return null;
    }

    /// <summary>True once the wallpapers are known, so a missing one is not only late.</summary>
    public static bool Loaded { get; private set; }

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
    public static void Join(LiveBackdrop changed)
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

    public static void Leave(LiveBackdrop changed)
    {
        Clients.Remove(changed);
        if (Clients.Count != 0) return;
        _watch?.Stop();
        CancelPosition();
    }

    private static nint _pendingWindow;

    // Collapse bursts of foreground move notifications into one position read per picture.
    // The full scan still discovers new windows, stacking changes and missed events.
    internal static void QueuePosition(nint window)
    {
        if (window == 0 || !_enabled || !LiveScene.Enabled || Clients.Count == 0) return;
        if (_pendingWindow == 0) System.Windows.Media.CompositionTarget.Rendering += FollowPosition;
        _pendingWindow = window;
    }

    private static void CancelPosition()
    {
        if (_pendingWindow == 0) return;
        System.Windows.Media.CompositionTarget.Rendering -= FollowPosition;
        _pendingWindow = 0;
    }

    private static void FollowPosition(object? sender, EventArgs args)
    {
        var window = _pendingWindow;
        CancelPosition();
        if (!_enabled || !LiveScene.Enabled) return;
        for (int i = 0; i < _windows.Count; i++)
        {
            var known = _windows[i];
            if (known.Handle != window) continue;
            if (DesktopScenery.ProgramPlace(window) is not { } area || known.Area == area) return;
            _windows[i] = known with { Area = area };
            foreach (var client in Clients.ToArray())
                if (client.Intersects(known.Area) || client.Intersects(area)) client.SceneChanged();
            return;
        }
    }

    /// <summary>Looks at the windows right now.</summary>
    public static void Refresh()
    {
        if (_enabled && Clients.Count > 0) _windows = DesktopScenery.Windows();
        Tell();
    }

    public static void Tell()
    {
        foreach (var client in Clients.ToArray()) client.SceneChanged();
    }

    /// <summary>The wallpaper behind a shape, or null while anything else can be seen there.</summary>
    public static Scene? Behind(PixelRect shape)
    {
        return Covered(shape) ? null : At(shape);
    }

    public static bool Covered(PixelRect shape)
    {
        foreach (var window in _windows)
            if (Overlaps(window.Area, shape)) return true;
        return false;
    }

    /// <summary>The wallpaper of the display, no matter what lies in front of it.</summary>
    public static Scene? At(PixelRect shape)
    {
        if (!_enabled) return null;
        int x = shape.X + shape.Width / 2, y = shape.Y + shape.Height / 2;
        foreach (var scene in _scenes)
            if (x >= scene.Area.X && x < scene.Area.X + scene.Area.Width &&
                y >= scene.Area.Y && y < scene.Area.Y + scene.Area.Height) return scene;
        return null;
    }

    internal static bool Overlaps(PixelRect a, PixelRect b) =>
        a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;

    private static void Look()
    {
        if (!_enabled) return;
        var windows = DesktopScenery.Windows();
        bool moved = !windows.SequenceEqual(_windows);
        _windows = windows;
        if (!_loading && Environment.TickCount64 - _looked > 2000 && Environment.TickCount64 > _retry)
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
            _displays = [.. NativeWindows.GetDisplays().Select(display => display.Bounds).OfType<PixelRect>()];
            string key = string.Join('|', walls);
            bool lost = Lost;
            if (key == _known && !lost)
            {
                if (Loaded) return;
                Loaded = true;
                Tell();
                return;
            }
            var pictures = await Paint(walls);
            if (lost) Drop();
            var scenes = pictures.Select(Upload).ToList();
            var old = _scenes;
            (_scenes, _known, Loaded) = (scenes, key, true);
            Tell();
            foreach (var scene in old) scene.Dispose();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException or NotSupportedException or
            System.IO.IOException or UnauthorizedAccessException or InvalidCastException or OutOfMemoryException)
        {
            // The live backdrop stays. A file may only be in use while Windows changes the wallpaper.
            System.Diagnostics.Trace.TraceWarning("NexShell liquid lens failed ({0:X8}).", ex.HResult);
            _retry = Environment.TickCount64 + Trouble.Failed(Environment.TickCount64);
        }
        finally { _loading = false; }
    }
    private static readonly Patience Trouble = new();
    private static long _retry;

    /// <summary>True after the graphics driver was restarted, until the pictures are painted again.</summary>
    public static bool Lost => _device != 0 && Removed(_device) != 0;

    private static void Drop()
    {
        LiveScene.Reset();
        _graphics?.Dispose();
        _graphics = null;
        if (_context != 0) _ = Marshal.Release(_context);
        if (_device != 0) _ = Marshal.Release(_device);
        (_context, _device) = (0, 0);
    }

    private sealed record Picture(PixelRect Area, byte[] Pixels, byte[] Light, byte[] Colours, int Columns, int Rows);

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
        var colours = new byte[columns * rows * 3];
        for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
            {
                double red = 0, green = 0, blue = 0;
                int count = 0;
                for (int y = row * cell; y < Math.Min(height, (row + 1) * cell); y += 3)
                    for (int x = column * cell; x < Math.Min(width, (column + 1) * cell); x += 3, count++)
                    {
                        int at = (y * width + x) * 4;
                        (blue, green, red) = (blue + pixels[at], green + pixels[at + 1], red + pixels[at + 2]);
                    }
                count = Math.Max(1, count);
                int cellAt = row * columns + column;
                light[cellAt] = (byte)((.0722 * blue + .7152 * green + .2126 * red) / count);
                (colours[cellAt * 3], colours[cellAt * 3 + 1], colours[cellAt * 3 + 2]) = ((byte)(blue / count), (byte)(green / count), (byte)(red / count));
            }
        return new(wall.Area, pixels, light, colours, columns, rows);
    }

    /// <summary>The device all glass pictures live on.</summary>
    public static (nint Device, CompositionGraphicsDevice Composition) Graphics()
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
        return (_device, _graphics);
    }

    /// <summary>Draws into a part of a surface. The action gets the texture and the place of the part inside it.</summary>
    public static unsafe void Draw(CompositionDrawingSurface surface, PixelRect? part, Action<nint, int, int> draw)
    {
        var drawing = surface.As<IDrawingSurfaceInterop>();
        var texture = new Guid("6F15AAF2-D208-4E89-9AB4-489535D34F9C");
        var area = stackalloc int[4];
        if (part is { } rect) (area[0], area[1], area[2], area[3]) = (rect.X, rect.Y, rect.X + rect.Width, rect.Y + rect.Height);
        Marshal.ThrowExceptionForHR(drawing.BeginDraw(part is null ? 0 : (nint)area, in texture, out nint target, out var offset));
        try { draw(target, offset.X, offset.Y); }
        finally
        {
            _ = Marshal.Release(target);
            Marshal.ThrowExceptionForHR(drawing.EndDraw());
        }
    }

    /// <summary>Copies a part of one texture into another, on the graphics card.</summary>
    public static unsafe void Copy(nint source, PixelRect part, nint target, int x, int y)
    {
        var box = stackalloc uint[] { (uint)part.X, (uint)part.Y, 0, (uint)(part.X + part.Width), (uint)(part.Y + part.Height), 1 };
        // ID3D11DeviceContext::CopySubresourceRegion
        ((delegate* unmanaged<nint, nint, uint, uint, uint, uint, nint, uint, uint*, void>)(*(void***)_context)[46])
            (_context, target, 0, (uint)x, (uint)y, 0, source, 0, box);
    }

    /// <summary>A small texture the processor may read.</summary>
    public static unsafe nint CreateReadable(int width, int height)
    {
        // D3D11_TEXTURE2D_DESC: B8G8R8A8, D3D11_USAGE_STAGING, D3D11_CPU_ACCESS_READ
        var text = stackalloc uint[] { (uint)width, (uint)height, 1, 1, 87, 1, 0, 3, 0, 0x20000, 0 };
        nint texture = 0;
        Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, uint*, nint, nint*, int>)(*(void***)_device)[5])(_device, text, 0, &texture));
        return texture;
    }

    /// <summary>The brightness of every step-th pixel with their average colour, or null while the graphics card is still busy.</summary>
    public static unsafe (byte[] Light, byte[] Colours, (double Red, double Green, double Blue) Tone)? Read(nint texture, int width, int height, int step, bool wait)
    {
        var mapped = stackalloc nint[2];
        // ID3D11DeviceContext::Map with D3D11_MAP_READ, without waiting unless asked to
        int result = ((delegate* unmanaged<nint, nint, uint, uint, uint, nint*, int>)(*(void***)_context)[14])(_context, texture, 0, 1, wait ? 0 : 0x100000u, mapped);
        if (result == unchecked((int)0x887A000A)) return null;
        Marshal.ThrowExceptionForHR(result);
        try
        {
            int samples = checked(((width + step - 1) / step) * height);
            var values = new byte[samples];
            var colours = new byte[checked(samples * 3)];
            int pitch = (int)(uint)mapped[1], index = 0;
            double red = 0, green = 0, blue = 0;
            for (int row = 0; row < height; row++)
                for (int x = 0; x < width; x += step)
                {
                    byte* pixel = (byte*)mapped[0] + row * pitch + x * 4;
                    (blue, green, red) = (blue + pixel[0], green + pixel[1], red + pixel[2]);
                    colours[index * 3] = pixel[0];
                    colours[index * 3 + 1] = pixel[1];
                    colours[index * 3 + 2] = pixel[2];
                    values[index++] = (byte)(.0722 * pixel[0] + .7152 * pixel[1] + .2126 * pixel[2]);
                }
            double all = 255d * Math.Max(1, samples);
            return (values, colours, (red / all, green / all, blue / all));
        }
        finally
        {
            ((delegate* unmanaged<nint, nint, uint, void>)(*(void***)_context)[15])(_context, texture, 0);
        }
    }

    private static unsafe Scene Upload(Picture picture)
    {
        var surface = Graphics().Composition.CreateDrawingSurface(new(picture.Area.Width, picture.Area.Height), DirectXPixelFormat.B8G8R8A8UIntNormalized, DirectXAlphaMode.Premultiplied);
        try
        {
            Draw(surface, null, (target, x, y) =>
            {
                var box = stackalloc uint[] { (uint)x, (uint)y, 0, (uint)(x + picture.Area.Width), (uint)(y + picture.Area.Height), 1 };
                fixed (byte* pixels = picture.Pixels)
                {
                    // ID3D11DeviceContext::UpdateSubresource
                    var update = (delegate* unmanaged<nint, nint, uint, uint*, void*, uint, uint, void>)(*(void***)_context)[48];
                    update(_context, target, 0, box, pixels, (uint)picture.Area.Width * 4, 0);
                }
            });
            return new(picture.Area, surface, picture.Light, picture.Columns, picture.Rows, picture.Colours);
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
