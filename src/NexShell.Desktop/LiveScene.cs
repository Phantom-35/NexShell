using System.Runtime.InteropServices;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.System.Power;
using Windows.UI.Composition;
using WinRT;

namespace NexShell.Desktop;

/// <summary>
/// What really lies below the glass, for the live lens. Only the windows below a visible glass shape are captured,
/// never the whole screen. The pictures stay on the graphics card; a few lines are read back for the brightness and the colour below the text.
/// Nothing is saved, logged or sent. Windows only delivers a new picture when a window has changed.
/// </summary>
internal static class LiveScene
{
    /// <summary>One glass shape with the scene below it.</summary>
    internal sealed class View(PixelRect area, CompositionDrawingSurface surface) : LiquidLens.Scene(area, surface, [], 0, 0)
    {
        public PixelRect Region { get; set; }
        /// <summary>The visible glass itself, and what of it the last measurement saw.</summary>
        public PixelRect Shape { get; set; }
        public PixelRect Measured { get; set; }
        public bool Stale { get; set; }
        public List<(nint Window, PixelRect Place)> Layers { get; set; } = [];
        public bool Ready { get; set; }
        /// <summary>True while a program lies below, not only the desktop.</summary>
        public bool Program { get; set; }
        public int Version { get; private set; }
        public long Sampled { get; set; }
        public nint Staging { get; set; }
        public (int Width, int Height) StagingSize { get; set; }
        /// <summary>The colours of the last measurement, a few hundred points that never leave this process.</summary>
        public (byte[] Colours, int Columns, int Rows, PixelRect Area)? Points { get; private set; }
        public override (byte[] Colours, int Columns, int Rows, PixelRect Area)? Coarse => Points;
        public Action<LiquidLens.Scene>? PrepareOpening { get; set; }
        public void SetPoints(byte[] colours, int columns)
        {
            if (Points is { } old && old.Area == Measured && old.Columns == columns && colours.AsSpan().SequenceEqual(old.Colours)) return;
            Points = (colours, columns, Rows, Measured);
            InvalidateBlur();
            // The background can change without crossing the brightness threshold for a UI refresh.
            PrepareOpening?.Invoke(this);
        }
        public bool Reading { get; set; }
        private (double Dark, double Bright) _light = (0, 1);
        private (double Red, double Green, double Blue) _tone = (.5, .5, .5);

        public override (double Dark, double Bright) Light(double x, double y, double width, double height) => _light;
        public override (double Red, double Green, double Blue)? Tone(double x, double y, double width, double height, double reach) => _tone;

        /// <summary>Small changes keep the brightness, so a video does not make the glass flicker.</summary>
        public void Lit(double dark, double bright, (double Red, double Green, double Blue) tone)
        {
            if (Version > 0 && Math.Abs(dark - _light.Dark) < .06 && Math.Abs(bright - _light.Bright) < .06 &&
                Math.Abs(tone.Red - _tone.Red) < .06 && Math.Abs(tone.Green - _tone.Green) < .06 && Math.Abs(tone.Blue - _tone.Blue) < .06) return;
            (_light, _tone) = ((dark, bright), tone);
            Version++;
        }

        /// <summary>True once its shape let go of it.</summary>
        public bool Gone { get; private set; }

        public override void Dispose()
        {
            Gone = true;
            PrepareOpening = null;
            Points = null;
            InvalidateBlur();
            if (Staging != 0) _ = Marshal.Release(Staging);
            Staging = 0;
        }
    }

    /// <summary>One captured window with its latest picture.</summary>
    private sealed class Source : IDisposable
    {
        private readonly Direct3D11CaptureFramePool _pool;
        private readonly GraphicsCaptureSession _session;
        private readonly GraphicsCaptureItem _item;
        private readonly IDirect3DDevice _device;
        private readonly Action<Source> _changed;
        private Direct3D11CaptureFrame? _frame;
        private global::Windows.Graphics.SizeInt32 _size;

        public nint Window { get; }
        public nint Texture { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        public long Used { get; set; }
        private long _positionTime = -1;
        private PixelRect? _position;

        // Multiple glass surfaces can share a source. Query its bounds once per tick.
        public PixelRect? Position(long now)
        {
            if (_positionTime != now)
            {
                _position = DesktopScenery.ProgramPlace(Window);
                _positionTime = now;
            }
            return _position;
        }
        public bool Gone { get; private set; }

        public Source(nint window, IDirect3DDevice device, Action<Source> changed)
        {
            (Window, _device, _changed) = (window, device, changed);
            var factory = ActivationFactory.Get("Windows.Graphics.Capture.GraphicsCaptureItem").AsInterface<IItemInterop>();
            var type = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
            Marshal.ThrowExceptionForHR(factory.CreateForWindow(window, in type, out nint item));
            try { _item = GraphicsCaptureItem.FromAbi(item); }
            finally { _ = Marshal.Release(item); }
            _size = _item.Size;
            _pool = Direct3D11CaptureFramePool.Create(device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, _size);
            _session = _pool.CreateCaptureSession(_item);
            _session.IsBorderRequired = false;
            _session.IsCursorCaptureEnabled = false;
            _session.MinUpdateInterval = TimeSpan.FromMilliseconds(32);
            _item.Closed += (_, _) => Gone = true;
            _pool.FrameArrived += Arrived;
            _session.StartCapture();
        }

        private void Arrived(Direct3D11CaptureFramePool pool, object args)
        {
            if (Gone) return;
            Direct3D11CaptureFrame? newest = null;
            while (pool.TryGetNextFrame() is { } next)
            {
                newest?.Dispose();
                newest = next;
            }
            if (newest is null) return;
            Free();
            _frame = newest;
            var access = newest.Surface.As<ISurfaceAccess>();
            var type = new Guid("6F15AAF2-D208-4E89-9AB4-489535D34F9C");
            if (access.GetInterface(in type, out nint texture) < 0) return;
            Texture = texture;
            (Width, Height) = (Math.Min(_size.Width, newest.ContentSize.Width), Math.Min(_size.Height, newest.ContentSize.Height));
            _changed(this);
            if (Gone) return; // Drawing may have reset the device and disposed this frame.
            if (newest.ContentSize != _size && newest.ContentSize is { Width: > 0, Height: > 0 })
            {
                _size = newest.ContentSize;
                pool.Recreate(_device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, _size);
            }
        }

        private void Free()
        {
            if (Texture != 0) _ = Marshal.Release(Texture);
            Texture = 0;
            _frame?.Dispose();
            _frame = null;
        }

        public void Dispose()
        {
            Gone = true;
            _pool.FrameArrived -= Arrived;
            _session.Dispose();
            _pool.Dispose();
            Free();
        }
    }

    private static readonly Dictionary<object, View> Views = [];
    private static readonly Dictionary<nint, Source> Sources = [];
    private static readonly Dictionary<PixelRect, CompositionDrawingSurface> Surfaces = [];
    private static DispatcherTimer? _follow;
    private static IDirect3DDevice? _device;
    private static bool _enabled, _saving;
    private static readonly Patience Trouble = new();
    // Windows that closed or refused at the moment they were asked for. Only the glass above them does without.
    private static readonly Dictionary<nint, long> Refused = [];
    private static DispatcherTimer? _again;
    private static long _checked;

    /// <summary>On since 0.36.0. Turned off in the settings, NexShell captures nothing.</summary>
    public static bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            Trouble.Forget();
            Refused.Clear();
            if (!value) Reset();
            LiquidLens.Refresh();
        }
    }

    private static bool Supported { get; } = GraphicsCaptureSession.IsSupported() &&
        global::Windows.Foundation.Metadata.ApiInformation.IsPropertyPresent("Windows.Graphics.Capture.GraphicsCaptureSession", "IsBorderRequired") &&
        global::Windows.Foundation.Metadata.ApiInformation.IsPropertyPresent("Windows.Graphics.Capture.GraphicsCaptureSession", "MinUpdateInterval");

    /// <summary>The live scene below a shape, or null while it is not there. The caller then shows the wallpaper.</summary>
    public static View? Want(object owner, PixelRect place)
    {
        if (!_enabled || !Supported || !Trouble.Ready(Environment.TickCount64) || Saving()) { Release(owner); return null; }
        if (LiquidLens.Display(place) is not { } display || Clip(place, display) is not { } visible) { Release(owner); return null; }
        try
        {
            Views.TryGetValue(owner, out var view);
            var region = view is not null && view.Area == display ? view.Region : default;
            if (!Contains(region, visible) || region.Width * (long)region.Height > 3L * (visible.Width + 160) * (visible.Height + 160))
                region = Clip(new(visible.X - 48, visible.Y - 48, visible.Width + 96, visible.Height + 96), display)!.Value;
            // Only retry with the visible rectangle if the margin itself cannot be captured.
            var layers = Layers(region, out bool program);
            if (layers is null && region != visible)
            {
                region = visible;
                layers = Layers(region, out program);
            }
            if (layers is null) { Release(owner); return null; }
            if (view is null || view.Area != display)
            {
                view?.Dispose();
                Views[owner] = view = new(display, Surface(display));
            }
            bool changed = region != view.Region || !view.Layers.SequenceEqual(layers);
            view.Shape = visible;
            view.Region = region;
            view.Layers = layers;
            view.Program = program;
            foreach (var layer in layers)
            {
                if (Sources.TryGetValue(layer.Window, out var known) && known.Gone) { known.Dispose(); Sources.Remove(layer.Window); }
                if (!Sources.ContainsKey(layer.Window) && !Open(layer.Window)) { Release(owner); return null; }
            }
            if (changed) Draw(view);
            _follow ??= Timer();
            _follow.Start();
            return view.Ready ? view : null;
        }
        catch (Exception ex) when (CanFail(ex)) { Fail(ex); return null; }
    }

    /// <summary>True while the first picture for a shape is still on its way.</summary>
    public static bool Awaits(object owner) => Views.TryGetValue(owner, out var view) && !view.Ready;

    internal static bool OpeningPrepared => Views.Values.Any(view => view.PrepareOpening is not null && view.Prepared);

    private static bool Open(nint window)
    {
        // A broken device concerns everything, one window only itself.
        var device = Device();
        try { Sources[window] = new(window, device, Arrived); return true; }
        catch (Exception ex) when (CanFail(ex) && !LiquidLens.Lost)
        {
            Refused[window] = Environment.TickCount64 + 2000;
            _follow ??= Timer();
            _follow.Start();
            return false;
        }
    }

    public static void Release(object owner)
    {
        if (Views.Remove(owner, out var view)) view.Dispose();
    }

    /// <summary>Lets go of everything, for example after the graphics driver was restarted.</summary>
    public static void Reset()
    {
        _follow?.Stop();
        foreach (var view in Views.Values) view.Dispose();
        Views.Clear();
        foreach (var source in Sources.Values) source.Dispose();
        Sources.Clear();
        foreach (var surface in Surfaces.Values) surface.Dispose();
        Surfaces.Clear();
        _device?.Dispose();
        _device = null;
    }

    private static bool Saving()
    {
        if (Environment.TickCount64 - _checked < 3000) return _saving;
        _checked = Environment.TickCount64;
        return _saving = PowerManager.EnergySaverStatus == EnergySaverStatus.On;
    }

    private static DispatcherTimer Timer()
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40) };
        timer.Tick += (_, _) => Follow();
        return timer;
    }

    // A moved window does not send a new picture. Its place is cheap to ask for.
    private static void Follow()
    {
        try
        {
            long now = Environment.TickCount64;
            nint desktop = DesktopScenery.Desktop();
            var moved = false;
            foreach (var view in Views.Values.ToArray())
            {
                if (view.Gone) continue;
                foreach (var layer in view.Layers)
                {
                    if (!Sources.TryGetValue(layer.Window, out var source)) { moved = true; continue; }
                    source.Used = now;
                    if (!moved && layer.Window != desktop && source.Position(now) != layer.Place) moved = true;
                }
                if (view.Reading && view.Staging != 0) Read(view, false);
                // The last picture of a page that then stands still counts as well.
                else if (view.Ready && (view.Stale || view.Shape != view.Measured) && now - view.Sampled > 160 && Complete(view)) Sample(view);
            }
            foreach (var source in Sources.Values.Where(source => source.Gone || now - source.Used > 1500).ToArray())
            {
                Sources.Remove(source.Window);
                source.Dispose();
            }
            foreach (var (window, until) in Refused.ToArray())
                if (now > until) moved |= Refused.Remove(window);
            if (moved) LiquidLens.Refresh();
            if (Views.Count == 0 && Sources.Count == 0 && Refused.Count == 0) _follow?.Stop();
        }
        catch (Exception ex) when (CanFail(ex)) { Fail(ex); }
    }

    private static void Arrived(Source source)
    {
        try
        {
            bool tell = false;
            // Drawing can synchronously notify clients and change the collection.
            foreach (var view in Views.Values.ToArray())
            {
                if (view.Gone || !UsesSource(view)) continue;
                bool ready = view.Ready;
                Draw(view);
                tell |= ready != view.Ready;
            }
            if (tell) LiquidLens.Tell();

            bool UsesSource(View view)
            {
                foreach (var layer in view.Layers)
                    if (layer.Window == source.Window) return true;
                return false;
            }
        }
        catch (Exception ex) when (CanFail(ex)) { Fail(ex); }
    }

    private static bool CanFail(Exception ex) => ex is COMException or InvalidOperationException or ArgumentException or
        InvalidCastException or NotSupportedException or UnauthorizedAccessException;

    private static void Fail(Exception ex)
    {
        int wait = Trouble.Failed(Environment.TickCount64);
        System.Diagnostics.Trace.TraceWarning("NexShell live lens failed ({0:X8}).", ex.HResult);
        Reset();
        // Every shape still shows a picture that is gone now, and nothing else may move for a while.
        _again?.Stop();
        _again = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(wait) };
        _again.Tick += (_, _) => { _again?.Stop(); LiquidLens.Refresh(); };
        _again.Start();
        _ = Dispatcher.CurrentDispatcher.BeginInvoke(LiquidLens.Tell);
    }

    // From the top down until something covers the whole region, then turned around for drawing.
    private static List<(nint Window, PixelRect Place)>? Layers(PixelRect region, out bool program)
    {
        program = false;
        var layers = new List<(nint Window, PixelRect Place)>();
        foreach (var window in LiquidLens.Windows)
        {
            if (Clip(window.Area, region) is null) continue;
            // Windows that forbid pictures of themselves stay unread.
            if (DesktopScenery.Protected(window.Handle) || layers.Count == 6 || Refused.ContainsKey(window.Handle)) return null;
            program = true;
            layers.Add((window.Handle, window.Area));
            if (Contains(window.Area, region)) { layers.Reverse(); return layers; }
        }
        nint desktop = DesktopScenery.Desktop();
        if (desktop == 0 || DesktopScenery.Place(desktop) is not { } all) return null;
        layers.Add((desktop, all));
        layers.Reverse();
        return layers;
    }

    private static PixelRect? Clip(PixelRect a, PixelRect b)
    {
        int left = Math.Max(a.X, b.X), top = Math.Max(a.Y, b.Y);
        int right = Math.Min(a.X + a.Width, b.X + b.Width), bottom = Math.Min(a.Y + a.Height, b.Y + b.Height);
        return right > left && bottom > top ? new(left, top, right - left, bottom - top) : null;
    }

    private static bool Contains(PixelRect outer, PixelRect inner) => inner.X >= outer.X && inner.Y >= outer.Y &&
        inner.X + inner.Width <= outer.X + outer.Width && inner.Y + inner.Height <= outer.Y + outer.Height;

    private static IDirect3DDevice Device()
    {
        if (_device is not null) return _device;
        var type = new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(LiquidLens.Graphics().Device, in type, out nint dxgi));
        try
        {
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out nint device));
            try { return _device = MarshalInterface<IDirect3DDevice>.FromAbi(device); }
            finally { _ = Marshal.Release(device); }
        }
        finally { _ = Marshal.Release(dxgi); }
    }

    private static CompositionDrawingSurface Surface(PixelRect display)
    {
        if (Surfaces.TryGetValue(display, out var known)) return known;
        var surface = LiquidLens.Graphics().Composition.CreateDrawingSurface(new(display.Width, display.Height),
            DirectXPixelFormat.B8G8R8A8UIntNormalized, DirectXAlphaMode.Premultiplied);
        // The first drawing has to cover the whole surface.
        LiquidLens.Draw(surface, null, (_, _, _) => { });
        return Surfaces[display] = surface;
    }

    private static void Draw(View view)
    {
        if (!Complete(view)) return; // The previous picture stays until every window has sent its first one.
        var region = view.Region;
        LiquidLens.Draw(view.Surface, new(region.X - view.Area.X, region.Y - view.Area.Y, region.Width, region.Height),
            (target, x, y) => Compose(view, target, x, y, region));
        if (!view.Reading && (!view.Ready || Environment.TickCount64 - view.Sampled > 400)) Sample(view);
        else view.Stale = true;
        view.Ready = true;
    }

    private static bool Complete(View view) => view.Layers.TrueForAll(layer => Sources.TryGetValue(layer.Window, out var source) && source.Texture != 0);

    private static void Compose(View view, nint target, int x, int y, PixelRect region)
    {
        foreach (var (window, place) in view.Layers)
        {
            var source = Sources[window];
            // A maximized window is captured with the edge that reaches over the display.
            int left = place.X - Math.Max(0, source.Width - place.Width) / 2, top = place.Y - Math.Max(0, source.Height - place.Height) / 2;
            if (Clip(new(left, top, source.Width, source.Height), region) is not { } part || Clip(part, place) is not { } seen) continue;
            LiquidLens.Copy(source.Texture, new(seen.X - left, seen.Y - top, seen.Width, seen.Height), target, x + seen.X - region.X, y + seen.Y - region.Y);
        }
    }

    // Three lines belong together. A single one can hit the letters of a text and would stand for the paper around them.
    private const int Rows = 72, Together = 3;

    // Thin lines across the glass tell how bright it is. Reading a moment later never makes the graphics card wait.
    private static void Sample(View view)
    {
        var region = view.Shape;
        if (view.Staging == 0 || view.StagingSize != (region.Width, Rows))
        {
            if (view.Staging != 0) _ = Marshal.Release(view.Staging);
            view.Staging = 0; // A failed allocation must not release the old pointer again during Reset.
            view.Staging = LiquidLens.CreateReadable(region.Width, Rows);
            view.StagingSize = (region.Width, Rows);
        }
        for (int row = 0; row < Rows; row++)
            Compose(view, view.Staging, 0, row, new(region.X, region.Y + region.Height * (row * 2 + 1) / (Rows * 2), region.Width, 1));
        view.Sampled = Environment.TickCount64;
        view.Reading = true;
        view.Stale = false;
        view.Measured = region;
        if (!view.Ready) Read(view, true);
    }

    private static void Read(View view, bool wait)
    {
        if (LiquidLens.Read(view.Staging, view.StagingSize.Width, Rows, 7, wait) is not { } read) return;
        int across = read.Light.Length / Rows;
        view.SetPoints(read.Colours, across);
        view.Reading = false;
        int before = view.Version;
        var (dark, bright) = LensModel.Contrast(read.Light, Together * across);
        view.Lit(dark, bright, read.Tone);
        if (view.Ready && before != view.Version) LiquidLens.Tell();
    }

    [DllImport("d3d11.dll")] private static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgi, out nint device);

    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IItemInterop
    {
        [PreserveSig] int CreateForWindow(nint window, in Guid type, out nint item);
        [PreserveSig] int CreateForMonitor(nint monitor, in Guid type, out nint item);
    }

    [ComImport, Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISurfaceAccess
    {
        [PreserveSig] int GetInterface(in Guid type, out nint native);
    }
}
