using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using NexShell.Core;

namespace NexShell.Windows;

/// <summary>Where minimized windows land on one display.</summary>
public sealed record DockLanding(PixelRect Display, PixelRect Next, IReadOnlyDictionary<nint, PixelRect> Tiles);

/// <summary>
/// Pulls a window into the Dock and back. Windows itself draws the live picture in slices (DWM thumbnails), so
/// NexShell never reads a pixel of another program. Whenever something is missing the window is minimized normally.
/// </summary>
public static class WindowSuction
{
    // Windows composes about 110 slices within one refresh. Beyond that whole frames get lost.
    private const int Slices = 104, CoverSlices = 2;
    private sealed record Rest(uint Process, PixelRect Normal, bool Maximized, PixelRect Bounds);
    private sealed record Job(nint Window, bool Restore);
    private sealed record Layer(nint[] Links, int Width, int Height, double Left, double Top, double Right, double Bottom);

    private static readonly BlockingCollection<Job> Jobs = [];
    private static readonly ConcurrentDictionary<nint, byte> Running = new();
    private static readonly ConcurrentDictionary<nint, Rest> Rests = new();
    private static readonly Lock Gate = new();
    private static Thread? _worker;
    private static volatile DockLanding[] _landings = [];

    /// <summary>Length of the whole movement. Zero turns it off.</summary>
    public static volatile int Duration;
    /// <summary>Own windows on top of a foreign one, so that they travel along.</summary>
    public static ConcurrentDictionary<nint, (nint Window, PixelRect Area)[]> Covers { get; } = new();
    /// <summary>The Dock answers here as soon as its own small picture stands where the movement ended.</summary>
    public static void Settled(nint window) { if (window == _landing) Landed.Set(); }
    private static readonly ManualResetEventSlim Landed = new();
    private static volatile nint _landing;

    /// <summary>Raised on the worker thread when a window has arrived.</summary>
    public static event Action<nint>? Finished;
    public static event Action<double[]>? Measured;
    /// <summary>Raised on the worker thread when a window did not come back.</summary>
    public static event Action? Refused;

    public static void SetLandings(DockLanding[] landings) => _landings = landings;
    public static bool Busy(nint window) => Running.ContainsKey(window);

    public static bool Minimize(nint window) => IsIconic(window) || Enqueue(window, false) || ShowWindowAsync(window, 6);

    /// <summary>False when the caller has to bring the window back itself.</summary>
    public static bool Restore(nint window) => IsIconic(window) && Enqueue(window, true);

    private static bool Enqueue(nint window, bool restore)
    {
        if (Duration <= 0 || _landings.Length == 0 || IsHungAppWindow(window) ||
            GetWindowDisplayAffinity(window, out uint affinity) && affinity != 0) return false;
        if (!Running.TryAdd(window, 0)) return true; // The movement that runs already answers this request.
        lock (Gate)
        {
            if (_worker is null)
            {
                _worker = new Thread(Work) { IsBackground = true, Name = "NexShell suction", Priority = ThreadPriority.AboveNormal };
                _worker.SetApartmentState(ApartmentState.STA);
                _worker.Start();
            }
        }
        Jobs.Add(new(window, restore));
        return true;
    }

    private static void Work()
    {
        foreach (var job in Jobs.GetConsumingEnumerable())
        {
            bool done = false;
            try { done = Move(job); }
            catch (Exception ex) when (ex is ExternalException or InvalidOperationException or ArgumentException or OverflowException)
            { Trace.TraceWarning("NexShell suction skipped ({0:X8})", ex.HResult); }
            if (!done)
            {
                if (!job.Restore) ShowWindowAsync(job.Window, 6);
                else
                {
                    ShowWindowAsync(job.Window, 9);
                    _ = SetForegroundWindow(job.Window);
                    // Windows ignores both for programs with administrator rights. Never leave such a window behind in silence.
                    if (!Wait(() => !IsIconic(job.Window), 500))
                    {
                        SwitchToThisWindow(job.Window, true);
                        if (!Wait(() => !IsIconic(job.Window), 500) && IsWindow(job.Window)) Refused?.Invoke();
                    }
                }
            }
            if (Running.TryRemove(job.Window, out _)) Finished?.Invoke(job.Window);
        }
    }

    private static bool Move(Job job)
    {
        nint window = job.Window;
        if (IsIconic(window) != job.Restore || Origin(window, job.Restore) is not { } bounds || Aim(window, bounds) is not { } aim) return false;
        // The stage only covers the way between window and Dock.
        int left = Math.Min(bounds.X, aim.X), top = Math.Min(bounds.Y, aim.Y);
        int right = Math.Max(bounds.X + bounds.Width, aim.X + aim.Width) + 80, bottom = Math.Max(bounds.Y + bounds.Height, aim.Y + aim.Height) + 8;
        left -= 80;
        double length = Duration;
        // Topmost, passive, not in the taskbar. The black surface is transparent glass.
        nint stage = CreateWindowExW(0x08000000 | 0x80000 | 0x80 | 0x20 | 8, Stage(), "", 0x80000000, left, top, right - left, bottom - top, 0, 0, GetModuleHandleW(null), 0);
        if (stage == 0) return false;
        var layers = new List<Layer>();
        bool still = false;
        try
        {
            var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            _ = SetLayeredWindowAttributes(stage, 0, 255, 2);
            _ = DwmExtendFrameIntoClientArea(stage, in margins);
            if (Attach(stage, window, Slices, 0, 0, 1, 1) is not { } main) return false;
            layers.Add(main);
            // A window that was never drawn only offers its small title stub.
            if (main.Height < 60 || main.Width < 100) return false;
            if (Covers.TryGetValue(window, out var covers))
                foreach (var (cover, area) in covers)
                    if (Attach(stage, cover, CoverSlices, (area.X - bounds.X) / (double)bounds.Width, (area.Y - bounds.Y) / (double)bounds.Height,
                            (area.X + area.Width - bounds.X) / (double)bounds.Width, (area.Y + area.Height - bounds.Y) / (double)bounds.Height) is { } piece)
                        layers.Add(piece);

            still = Still(window, true);
            if (!still) return false; // Administrator rights or already gone.
            Draw(layers, bounds, aim, job.Restore ? 1 : 0, left, top);
            ShowWindow(stage, 4);
            _ = UpdateWindow(stage);
            // The picture has to stand before the window below it goes.
            _ = DwmFlush();
            if (!job.Restore)
            {
                Remember(window, bounds);
                ShowWindowAsync(window, 6);
                if (!Wait(() => IsIconic(window), 260)) return true; // The program refused, for example because of a dialog.
            }

            var frames = new List<double>();
            Tick();
            var clock = Stopwatch.StartNew();
            double last = 0;
            while (clock.Elapsed.TotalMilliseconds < length)
            {
                double progress = clock.Elapsed.TotalMilliseconds / length;
                Draw(layers, bounds, Aim(window, bounds) ?? aim, job.Restore ? 1 - progress : progress, left, top);
                Tick();
                Answer();
                double now = clock.Elapsed.TotalMilliseconds;
                frames.Add(now - last);
                last = now;
            }
            Draw(layers, bounds, Aim(window, bounds) ?? aim, job.Restore ? 0 : 1, left, top);
            _ = DwmFlush();
            if (job.Restore)
            {
                ShowWindowAsync(window, 9);
                Wait(() => !IsIconic(window), 400);
                _ = SetForegroundWindow(window);
                // The own buttons need a moment to get back into place below the picture.
                if (layers.Count > 1) Wait(() => false, 70);
                _ = DwmFlush();
                _ = DwmFlush();
            }
            else
            {
                // The travelling picture stays until the Dock shows its own one. Otherwise the place is empty for a moment.
                Landed.Reset();
                _landing = window;
                Running.TryRemove(window, out _);
                Finished?.Invoke(window);
                Wait(() => Landed.IsSet, 180);
                _landing = 0;
                Tick();
                Tick();
            }
            Measured?.Invoke([.. frames]);
            return true;
        }
        finally
        {
            if (still) Still(window, false);
            foreach (var link in layers.SelectMany(layer => layer.Links)) _ = DwmUnregisterThumbnail(link);
            DestroyWindow(stage);
        }
    }

    // All slices have to change within one refresh, right after Windows has begun it. DwmFlush returns at a random
    // moment, which tore the title bar off the rest of the window.
    private static void Tick()
    {
        if (DCompositionWaitForCompositorClock(0, 0, 50) != 0) _ = DwmFlush();
    }

    private static readonly WindowProcedure Plain = (window, message, first, second) => DefWindowProcW(window, message, first, second);
    private static bool _registered;
    private static string Stage()
    {
        const string name = "NexShell.Suction";
        if (_registered) return name;
        var type = new WindowClass { Size = Marshal.SizeOf<WindowClass>(), Procedure = Marshal.GetFunctionPointerForDelegate(Plain),
            Instance = GetModuleHandleW(null), Background = GetStockObject(4), Name = name };
        _registered = RegisterClassExW(in type) != 0;
        return name;
    }

    private static Layer? Attach(nint stage, nint source, int count, double left, double top, double right, double bottom)
    {
        var links = new nint[count];
        for (int i = 0; i < count; i++)
            if (DwmRegisterThumbnail(stage, source, out links[i]) < 0)
            {
                foreach (nint link in links.Take(i)) _ = DwmUnregisterThumbnail(link);
                return null;
            }
        return DwmQueryThumbnailSourceSize(links[0], out var size) < 0 ? null : new(links, size.Width, size.Height, left, top, right, bottom);
    }

    private static void Draw(List<Layer> layers, PixelRect bounds, PixelRect aim, double progress, int left, int top)
    {
        Span<SuctionStrip> strips = stackalloc SuctionStrip[Slices];
        // Should Windows compose in the middle of it, the slices that hardly move are the ones left behind:
        // at first the upper edge rests, later the lower one.
        bool upwards = progress < .4;
        for (int l = layers.Count - 1; l >= 0; l--)
        {
            var layer = layers[l];
            var part = strips[..layer.Links.Length];
            SuctionModel.Slice(bounds, aim, progress, part, layer.Left, layer.Top, layer.Right, layer.Bottom);
            for (int n = 0; n < part.Length; n++)
            {
                int i = upwards ? part.Length - 1 - n : n;
                var (from, to, area) = part[i];
                int y0 = (int)Math.Round(from * layer.Height), y1 = Math.Clamp((int)Math.Round(to * layer.Height), y0 + 1, Math.Max(y0 + 1, layer.Height));
                _ = DwmUpdateThumbnailProperties(layer.Links[i], new Properties
                {
                    Flags = 1 | 2 | 4 | 8, Opacity = 255, Visible = 1,
                    Source = new() { Left = 0, Top = y0, Right = layer.Width, Bottom = y1 },
                    Destination = new() { Left = area.X - left, Top = area.Y - top, Right = area.X + area.Width - left, Bottom = area.Y + area.Height - top }
                });
            }
        }
    }

    private static PixelRect? Aim(nint window, PixelRect bounds)
    {
        var landings = _landings;
        int x = bounds.X + bounds.Width / 2, y = bounds.Y + bounds.Height / 2;
        var next = landings.FirstOrDefault(item => x >= item.Display.X && x < item.Display.X + item.Display.Width &&
            y >= item.Display.Y && y < item.Display.Y + item.Display.Height);
        // Several Docks can hold a tile for the same window. The one on its own display comes first.
        if (next is not null && next.Tiles.TryGetValue(window, out var near)) return DockPreviewPlacement.Letterbox(near, bounds.Width, bounds.Height);
        if (next is null)
            foreach (var landing in landings)
                if (landing.Tiles.TryGetValue(window, out var tile)) return DockPreviewPlacement.Letterbox(tile, bounds.Width, bounds.Height);
        next ??= landings.FirstOrDefault();
        return next is null ? null : DockPreviewPlacement.Letterbox(next.Next, bounds.Width, bounds.Height);
    }

    // The visible frame. For a minimized window it is the place it comes back to.
    private static PixelRect? Origin(nint window, bool restore)
    {
        if (!restore)
        {
            if (DwmGetWindowAttribute(window, 9, out Rect frame, Marshal.SizeOf<Rect>()) < 0) return null;
            var bounds = Pixels(frame);
            if (IsZoomed(window) && Monitor(window) is { } display) bounds = Intersect(bounds, Pixels(display.Work));
            return bounds.Width < 100 || bounds.Height < 60 ? null : bounds;
        }
        var placement = new Placement { Size = Marshal.SizeOf<Placement>() };
        if (!GetWindowPlacement(window, ref placement)) return null;
        bool maximized = (placement.Flags & 2) != 0;
        var normal = Pixels(placement.Normal);
        _ = GetWindowThreadProcessId(window, out uint process);
        if (Rests.TryGetValue(window, out var rest) && rest.Process == process && rest.Normal == normal && rest.Maximized == maximized) return rest.Bounds;
        if (Monitor(window) is not { } home) return null;
        if (maximized) return Pixels(home.Work);
        // Placement counts from the work area. The invisible grip is 7 pixels wide at 100 %.
        int grip = (int)Math.Round(7 * GetDpiForWindow(window) / 96d);
        return new(normal.X + home.Work.Left - home.Bounds.Left + grip, normal.Y + home.Work.Top - home.Bounds.Top, normal.Width - 2 * grip, normal.Height - grip);
    }

    private static void Remember(nint window, PixelRect bounds)
    {
        var placement = new Placement { Size = Marshal.SizeOf<Placement>() };
        if (!GetWindowPlacement(window, ref placement)) return;
        foreach (nint gone in Rests.Keys.Where(item => !IsWindow(item))) Rests.TryRemove(gone, out _);
        _ = GetWindowThreadProcessId(window, out uint process);
        Rests[window] = new(process, Pixels(placement.Normal), IsZoomed(window), bounds);
    }

    // The own animation of Windows would run at the same time. This documented option only concerns this window.
    private static bool Still(nint window, bool still)
    {
        int value = still ? 1 : 0;
        return DwmSetWindowAttribute(window, 3, in value, sizeof(int)) >= 0;
    }

    private static bool Wait(Func<bool> done, int milliseconds)
    {
        var clock = Stopwatch.StartNew();
        while (!done())
        {
            if (clock.ElapsedMilliseconds > milliseconds) return false;
            Answer();
            Thread.Sleep(4);
        }
        return true;
    }

    // Other threads of NexShell ask every window for its title or place. Without an answer the Dock would stand still.
    private static void Answer()
    {
        while (PeekMessageW(out var message, 0, 0, 0, 1)) DispatchMessageW(in message);
    }

    private static MonitorInfo? Monitor(nint window)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfoW(MonitorFromWindow(window, 2), ref info) ? info : null;
    }

    private static PixelRect Pixels(Rect rect) => new(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    private static PixelRect Intersect(PixelRect a, PixelRect b)
    {
        int x = Math.Max(a.X, b.X), y = Math.Max(a.Y, b.Y);
        return new(x, y, Math.Min(a.X + a.Width, b.X + b.Width) - x, Math.Min(a.Y + a.Height, b.Y + b.Height) - y);
    }

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct Extent { public int Width, Height; }
    [StructLayout(LayoutKind.Sequential)] private struct Margins { public int Left, Right, Top, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int Size; public Rect Bounds, Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] private struct Placement { public int Size; public uint Flags; public int Show, MinX, MinY, MaxX, MaxY; public Rect Normal; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct Properties { public uint Flags; public Rect Destination, Source; public byte Opacity; public int Visible, ClientOnly; }

    [StructLayout(LayoutKind.Sequential)] private struct Message { public nint Window; public uint Kind; public nint First, Second; public uint Time; public int X, Y; public uint Private; }
    [DllImport("user32.dll")] private static extern bool PeekMessageW(out Message message, nint window, uint first, uint last, uint remove);
    [DllImport("user32.dll")] private static extern nint DispatchMessageW(in Message message);
    private delegate nint WindowProcedure(nint window, uint message, nint first, nint second);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct WindowClass
    {
        public int Size; public uint Style; public nint Procedure; public int Extra, WindowExtra; public nint Instance, Icon, Cursor, Background;
        public string? Menu; public string Name; public nint SmallIcon;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassExW(in WindowClass type);
    [DllImport("user32.dll")] private static extern nint DefWindowProcW(nint window, uint message, nint first, nint second);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(nint window, uint key, byte alpha, uint flags);
    [DllImport("gdi32.dll")] private static extern nint GetStockObject(int item);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("dwmapi.dll")] private static extern int DwmRegisterThumbnail(nint destination, nint source, out nint thumbnail);
    [DllImport("dwmapi.dll")] private static extern int DwmUnregisterThumbnail(nint thumbnail);
    [DllImport("dwmapi.dll")] private static extern int DwmUpdateThumbnailProperties(nint thumbnail, in Properties data);
    [DllImport("dwmapi.dll")] private static extern int DwmQueryThumbnailSourceSize(nint thumbnail, out Extent size);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
    [DllImport("dcomp.dll")] private static extern uint DCompositionWaitForCompositorClock(uint count, nint handles, uint timeout);
    [DllImport("dwmapi.dll")] private static extern int DwmExtendFrameIntoClientArea(nint window, in Margins margins);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, uint attribute, in int value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, uint attribute, out Rect value, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateWindowExW(uint extended, string type, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint data);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(nint window);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint window, int command);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindow(nint window);
    [DllImport("user32.dll")] private static extern void SwitchToThisWindow(nint window, bool altTab);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")] private static extern bool IsHungAppWindow(nint window);
    [DllImport("user32.dll")] private static extern bool GetWindowDisplayAffinity(nint window, out uint affinity);
    [DllImport("user32.dll")] private static extern bool GetWindowPlacement(nint window, ref Placement placement);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
}
