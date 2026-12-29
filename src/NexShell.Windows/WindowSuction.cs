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
    // Windows draws every slice on its own. With 110 it leaves out every third refresh and with 150 every second one
    // without telling anybody, only a film of the screen shows it. With 64 a refresh rate of 75 Hz holds.
    private const int Slices = 64, Fewest = 32, CoverSlices = 4, MostPictures = 10, Leaving = 90, Drawing = 110;
    private sealed record Rest(uint Process, PixelRect Normal, bool Maximized, PixelRect Bounds);
    /// <summary>One movement. The wish may change until it has ended.</summary>
    private sealed class Job(nint window, bool restore)
    {
        public nint Window { get; } = window;
        public bool Restore { get; set; } = restore;
        public volatile bool Wanted = restore, Begun;
    }
    private sealed record Layer(nint[] Links, int Width, int Height, double Left, double Top, double Right, double Bottom, (int X, int Y) Grip)
    {
        /// <summary>Slices that were visible in the last frame.</summary>
        public int Shown { get; set; }
    }
    private static readonly SuctionModel Model = new();
    private static int _budget = Slices;

    private static readonly BlockingCollection<Job> Jobs = [];
    private static readonly ConcurrentDictionary<nint, Job> Running = new();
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
    /// <summary>The picture of this window is on its way right now. A window that still waits for its turn is not.</summary>
    public static bool Flying(nint window) => _flying == window;
    private static volatile nint _flying;
    /// <summary>A picture is on its way or waits at its end for the Dock.</summary>
    public static bool Moving => _flying != 0 || _landing != 0;
    /// <summary>Raised on the worker thread when the picture of a window leaves its place in the Dock.</summary>
    public static event Action<nint>? Started;

    public static bool Minimize(nint window)
    {
        lock (Gate)
            if (Running.TryGetValue(window, out var job)) { job.Wanted = false; return true; }
        return IsIconic(window) || Enqueue(window, false) || ShowWindowAsync(window, 6);
    }

    /// <summary>Where a window on its way ends up: true on the screen, false in the Dock. Null when it rests.</summary>
    public static bool? Heading(nint window) => Running.TryGetValue(window, out var job) ? job.Wanted : null;

    /// <summary>False when the caller has to bring the window back itself.</summary>
    public static bool Restore(nint window)
    {
        lock (Gate)
            if (Running.TryGetValue(window, out var job))
            {
                job.Wanted = true;
                // Still waiting to be minimized, so it never left the screen. The caller brings it to the front.
                return job.Begun || IsIconic(window);
            }
        return IsIconic(window) && Enqueue(window, true);
    }

    private static bool Enqueue(nint window, bool restore)
    {
        if (Duration <= 0 || _landings.Length == 0 || IsHungAppWindow(window) ||
            GetWindowDisplayAffinity(window, out uint affinity) && affinity != 0) return false;
        var job = new Job(window, restore);
        lock (Gate)
        {
            if (!Running.TryAdd(window, job)) { Running[window].Wanted = restore; return true; }
            if (_worker is null)
            {
                _worker = new Thread(Work) { IsBackground = true, Name = "NexShell suction", Priority = ThreadPriority.AboveNormal };
                _worker.SetApartmentState(ApartmentState.STA);
                _worker.Start();
            }
        }
        Jobs.Add(job);
        return true;
    }

    // Only changes during the final handoff still need a separate trip.
    private static void End(Job job)
    {
        lock (Gate)
        {
            if (!Running.TryGetValue(job.Window, out var current) || !ReferenceEquals(current, job)) return;
            if (job.Wanted == job.Restore || !IsWindow(job.Window)) Running.TryRemove(job.Window, out _);
            else
            {
                var back = new Job(job.Window, job.Wanted);
                Running[job.Window] = back;
                Jobs.Add(back);
            }
        }
        Finished?.Invoke(job.Window);
    }

    private static void Work()
    {
        foreach (var job in Jobs.GetConsumingEnumerable())
        {
            bool done;
            lock (Gate)
            {
                job.Begun = true;
                // Changed its mind while it waited: the window is already where it should be.
                done = job.Wanted != job.Restore;
                if (done) Running.TryRemove(job.Window, out _);
            }
            if (done) { Finished?.Invoke(job.Window); continue; }
            try { done = Move(job); }
            catch (Exception ex) when (ex is ExternalException or InvalidOperationException or ArgumentException or OverflowException)
            { Trace.TraceWarning("NexShell suction skipped ({0:X8})", ex.HResult); }
            if (!done)
            {
                if (!job.Restore)
                {
                    ShowWindowAsync(job.Window, 6);
                    Wait(() => IsIconic(job.Window), 260);
                }
                // Back by other means, for example Alt+Tab. The command would shrink a maximized window.
                else if (IsIconic(job.Window))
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
            _flying = 0;
            End(job);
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
        Stage? front = null, back = null;
        bool still = false;
        try
        {
            front = Stage.Open(window, bounds, new(left, top, right - left, bottom - top));
            if (front is null) return false;
            // Everything slow happens before the window goes. Otherwise its picture stands still for a moment.
            back = Stage.Open(window, bounds, new(left, top, right - left, bottom - top));
            if (back is null) return false;
            still = Still(window, true);
            if (!still) return false; // Administrator rights or already gone.
            var place = new Follower(aim);
            WindowSuction.Draw(front.Layers, bounds, aim, job.Restore ? 1 : 0, left, top);
            front.Show(1);
            // The picture has to stand before the one below it goes.
            _ = DwmFlush();
            _flying = window;
            Started?.Invoke(window);
            if (!job.Restore)
            {
                Remember(window, bounds);
                WaitForEnd();
                ShowWindowAsync(window, 6);
            }
            if (!job.Restore)
            {
                if (!Wait(() => IsIconic(window), 260)) return true; // The program refused, for example because of a dialog.
            }

            var frames = Measured is null ? null : new List<double>(48);
            var clock = Stopwatch.StartNew();
            double last = 0, progress = job.Restore ? 1 : 0, work = 0;
            while (true)
            {
                Tick();
                Answer();
                double now = clock.Elapsed.TotalMilliseconds, elapsed = now - last;
                if (last > 0) Balance(work, elapsed);
                frames?.Add(elapsed);
                last = now;
                // Both directions use the same minimized source and the same two stages.
                bool restore = job.Wanted;
                double step = Math.Min(elapsed, 34) / Math.Max(1, length) * (Jobs.Count > 0 ? 1.7 : 1);
                progress = Math.Clamp(progress + (restore ? -step : step), 0, 1);
                var target = Aim(window, bounds) ?? aim;
                if (progress == (restore ? 0 : 1))
                {
                    job.Restore = restore;
                    Draw(target, progress);
                    break;
                }
                Draw(place.Step(target, elapsed, progress), progress);
                work = clock.Elapsed.TotalMilliseconds - now;
            }
            // Right after a refresh a program has the longest time to draw itself before Windows shows it.
            Tick();
            if (job.Restore)
            {
                // Windows shows the window empty until its program has drawn it again, and the travelling picture is live.
                using var held = Picture.Take(window, bounds);
                if (held is not null) { Tick(); front.Show(0); }
                if (IsIconic(window)) ShowWindowAsync(window, 9);
                Wait(() => !IsIconic(window), 400);
                _ = SetForegroundWindow(window);
                // The program draws itself and the own buttons get back into place below the picture. It goes softly then,
                // because the first drawing of a program is often not its last one.
                Wait(() => false, held is null ? 40 : Drawing);
                for (var fade = Stopwatch.StartNew(); fade.Elapsed.TotalMilliseconds < Leaving;)
                {
                    if (held is null) front.Show(1 - fade.Elapsed.TotalMilliseconds / Leaving);
                    else held.Show(1 - fade.Elapsed.TotalMilliseconds / Leaving);
                    Tick();
                    Answer();
                }
            }
            else
            {
                // The travelling picture stays until the Dock shows its own one. Otherwise the place is empty for a moment.
                Landed.Reset();
                _landing = window;
                _flying = 0;
                End(job);
                double limit = clock.Elapsed.TotalMilliseconds + 180;
                while (!Landed.IsSet && clock.Elapsed.TotalMilliseconds < limit)
                {
                    // The Dock may still make room or follow the pointer.
                    Draw(Aim(window, bounds) ?? aim, 1);
                    Tick();
                    Answer();
                }
                _landing = 0;
                Tick();
            }
            if (frames is not null) Measured?.Invoke([.. frames]);
            return true;
        }
        finally
        {
            if (still) Still(window, false);
            _flying = 0;
            front?.Dispose();
            back?.Dispose();
        }

        // Moving all slices takes half a refresh, and Windows may compose in the middle of it. The new picture is
        // therefore put together where nobody sees it, and then both change places.
        void Draw(PixelRect place, double progress)
        {
            WindowSuction.Draw(back.Layers, bounds, place, progress, left, top);
            back.Show(1);
            front.Show(0);
            (front, back) = (back, front);
        }
    }

    /// <summary>The last picture of a returning window, held in memory for a moment while the program below draws itself again.
    /// The only place that reads the screen, approved by Ben on 27 December 2026. It is never stored, logged or passed on,
    /// and windows that forbid pictures of themselves are left out.</summary>
    private sealed class Picture : IDisposable
    {
        private nint _window, _memory, _bitmap, _before;
        private int _width, _height;

        public static Picture? Take(nint window, PixelRect area)
        {
            if (!GetWindowDisplayAffinity(window, out uint protection) || protection != 0) return null;
            var picture = new Picture { _width = area.Width, _height = area.Height };
            nint screen = GetDC(0);
            try
            {
                picture._memory = CreateCompatibleDC(screen);
                picture._bitmap = CreateCompatibleBitmap(screen, area.Width, area.Height);
                if (picture._memory == 0 || picture._bitmap == 0) { picture.Dispose(); return null; }
                picture._before = SelectObject(picture._memory, picture._bitmap);
                picture._window = CreateWindowExW(0x08000000 | 0x80000 | 0x80 | 0x20 | 8, Class(), "", 0x80000000,
                    area.X, area.Y, area.Width, area.Height, 0, 0, GetModuleHandleW(null), 0);
                if (picture._window == 0 || !BitBlt(picture._memory, 0, 0, area.Width, area.Height, screen, area.X, area.Y, 0x00CC0020) || !picture.Show(1))
                {
                    picture.Dispose();
                    return null;
                }
                ShowWindow(picture._window, 4);
                _ = SetWindowPos(picture._window, -1, 0, 0, 0, 0, 0x0013);
                return picture;
            }
            finally { _ = ReleaseDC(0, screen); }
        }

        public bool Show(double opacity)
        {
            var size = new Spot { X = _width, Y = _height };
            var from = default(Spot);
            var blend = new Blend { Alpha = (byte)Math.Round(255 * Math.Clamp(opacity, 0, 1)) };
            return UpdateLayeredWindow(_window, 0, 0, in size, _memory, in from, 0, in blend, 2);
        }

        public void Dispose()
        {
            if (_window != 0) DestroyWindow(_window);
            if (_before != 0) _ = SelectObject(_memory, _before);
            if (_bitmap != 0) _ = DeleteObject(_bitmap);
            if (_memory != 0) _ = DeleteDC(_memory);
            (_window, _before, _bitmap, _memory) = (0, 0, 0, 0);
        }
    }

    [StructLayout(LayoutKind.Sequential)] private struct Spot { public int X, Y; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct Blend { public byte Operation, Flags, Alpha, Format; }
    [DllImport("user32.dll")] private static extern bool GetWindowDisplayAffinity(nint window, out uint affinity);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint context);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint context);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleBitmap(nint context, int width, int height);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint context, nint item);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint item);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint context);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(nint target, int x, int y, int width, int height, nint source, int fromX, int fromY, uint operation);
    [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(nint window, nint screen, nint place, in Spot size, nint source, in Spot from, uint key, in Blend blend, uint flags);

    /// <summary>A window for the slices: topmost, passive, not in the taskbar. Its black surface is transparent glass.</summary>
    private sealed class Stage : IDisposable
    {
        private readonly nint _window;
        public List<Layer> Layers { get; } = [];

        private Stage(PixelRect area) => _window = CreateWindowExW(0x08000000 | 0x80000 | 0x80 | 0x20 | 8, Class(), "", 0x80000000,
            area.X, area.Y, area.Width, area.Height, 0, 0, GetModuleHandleW(null), 0);

        public static Stage? Open(nint window, PixelRect bounds, PixelRect area)
        {
            var stage = new Stage(area);
            if (stage._window != 0 && stage.Fill(window, bounds)) return stage;
            stage.Dispose();
            return null;
        }

        private bool Fill(nint window, PixelRect bounds)
        {
            var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            Show(0);
            _ = DwmExtendFrameIntoClientArea(_window, in margins);
            if (Attach(_window, window, Slices, 0, 0, 1, 1) is not { } main) return false;
            Layers.Add(main);
            // A window that was never drawn only offers its small title stub.
            if (main.Height < 60 || main.Width < 100) return false;
            if (Covers.TryGetValue(window, out var covers))
                foreach (var (cover, area) in covers)
                {
                    // On a maximized window the buttons begin above the visible part. That piece is left out, not squeezed in.
                    int cut = Math.Clamp(bounds.Y - area.Y, 0, Math.Max(0, area.Height - 1));
                    if (Attach(_window, cover, CoverSlices, (area.X - bounds.X) / (double)bounds.Width, (area.Y + cut - bounds.Y) / (double)bounds.Height,
                            (area.X + area.Width - bounds.X) / (double)bounds.Width, (area.Y + area.Height - bounds.Y) / (double)bounds.Height) is { } piece)
                        Layers.Add(piece.Height > cut ? piece with { Height = piece.Height - cut, Grip = (piece.Grip.X, piece.Grip.Y + cut) } : piece);
                }
            ShowWindow(_window, 4);
            _ = UpdateWindow(_window);
            return true;
        }

        public void Show(double opacity)
        {
            // A preview or menu that opens meanwhile lifts the Dock, and the picture would pass behind it.
            if (opacity > 0) _ = SetWindowPos(_window, -1, 0, 0, 0, 0, 0x0013);
            _ = SetLayeredWindowAttributes(_window, 0, (byte)Math.Round(255 * Math.Clamp(opacity, 0, 1)), 2);
        }

        public void Dispose()
        {
            foreach (var link in Layers.SelectMany(layer => layer.Links)) _ = DwmUnregisterThumbnail(link);
            if (_window != 0) DestroyWindow(_window);
        }
    }

    // DwmFlush returns at a random moment, the clock of the compositor right after a refresh has begun.
    private static void Tick()
    {
        if (DCompositionWaitForCompositorClock(0, 0, 50) != 0) _ = DwmFlush();
    }

    /// <summary>
    /// Waits until just before the next refresh. A program drops its content as soon as it is minimized. Windows keeps the
    /// last picture only if it composes in between. Otherwise a black window flew into the Dock and rested there.
    /// </summary>
    private static void WaitForEnd()
    {
        const double Lead = 4;
        Tick();
        long start = Stopwatch.GetTimestamp();
        Tick();
        double period = Math.Clamp(Stopwatch.GetElapsedTime(start).TotalMilliseconds, 2, 17);
        start = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(start).TotalMilliseconds < period - Lead) Thread.SpinWait(40);
    }

    private static readonly WindowProcedure Plain = (window, message, first, second) => DefWindowProcW(window, message, first, second);
    private static bool _registered;
    private static string Class()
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
        if (DwmQueryThumbnailSourceSize(links[0], out var size) >= 0)
            return new(links, size.Width, size.Height, left, top, right, bottom, WindowGrip.Of(source));
        foreach (var link in links) _ = DwmUnregisterThumbnail(link);
        return null;
    }

    // Half of a refresh belongs to the slices, the rest to Windows and the Dock.
    private static void Balance(double work, double frame)
    {
        if (work <= .2 || frame > 34) return;
        double wanted = _budget * Math.Clamp(Math.Min(frame, 16.7) * .55 / work, .7, 1.1);
        _budget = Math.Clamp((int)wanted, Fewest, Slices);
    }

    private static void Draw(List<Layer> layers, PixelRect bounds, PixelRect aim, double progress, int left, int top)
    {
        Span<SuctionStrip> strips = stackalloc SuctionStrip[Slices];
        var (width, travel) = Model.Pose(bounds, aim, progress);
        foreach (var layer in layers)
        {
            bool main = layer.Links.Length > CoverSlices;
            double share = layer.Right - layer.Left, perPixel = layer.Width / Math.Max(1, width * share);
            // Windows shrinks a picture without a filter, so letters and lines flicker. Several pictures that each look
            // at another place inside a pixel average it, and their steps at the sides lie at different rows. While the
            // sides are slanted most slices are needed there.
            // All pictures share the slices. With too few of them each picture has wide steps and writing appears twice.
            int most = Math.Clamp((int)(_budget * 3 / Math.Max(1, travel)), 1, MostPictures);
            int pictures = !main || travel < 1 && perPixel < 1.05 ? 1 : Math.Clamp((int)Math.Ceiling(perPixel), Math.Min(2, most), most);
            int room = main ? Math.Max(1, _budget / pictures) : layer.Links.Length, used = 0;
            for (int n = 0; n < pictures; n++)
            {
                int count = Model.Slice(strips[..room], n / (double)pictures, n == 0 && pictures > 1, layer.Left, layer.Top, layer.Right, layer.Bottom);
                var (x, y) = SuctionModel.Sample(n, pictures);
                var (x0, x1) = SuctionModel.Shift(0, layer.Width, layer.Width, x, perPixel);
                byte opacity = (byte)Math.Round(255d / (n + 1));
                foreach (var (from, to, area) in strips[..count])
                {
                    int row = (int)Math.Round(from * layer.Height), end = Math.Max(row + 1, (int)Math.Round(to * layer.Height));
                    var (y0, y1) = SuctionModel.Shift(row, end, layer.Height, y, perPixel);
                    _ = DwmUpdateThumbnailProperties(layer.Links[used++], new Properties
                    {
                        Flags = 1 | 2 | 4 | 8, Opacity = opacity, Visible = 1,
                        Source = new() { Left = layer.Grip.X + x0, Top = layer.Grip.Y + y0, Right = layer.Grip.X + x1, Bottom = layer.Grip.Y + y1 },
                        Destination = new() { Left = area.X - left, Top = area.Y - top, Right = area.X + area.Width - left, Bottom = area.Y + area.Height - top }
                    });
                }
            }
            for (int i = used; i < layer.Shown; i++) _ = DwmUpdateThumbnailProperties(layer.Links[i], new Properties { Flags = 8 });
            layer.Shown = used;
        }
    }

    /// <summary>The place in the Dock moves while tiles make room or grow. The picture glides there instead of jumping.</summary>
    private sealed class Follower(PixelRect start)
    {
        private double _x = start.X, _y = start.Y, _width = start.Width, _height = start.Height;
        public PixelRect Step(PixelRect aim, double passed, double progress)
        {
            double part = 1 - Math.Exp(-passed / (4 + 90 * (1 - progress)));
            _x += (aim.X - _x) * part;
            _y += (aim.Y - _y) * part;
            _width += (aim.Width - _width) * part;
            _height += (aim.Height - _height) * part;
            return new((int)Math.Round(_x), (int)Math.Round(_y), (int)Math.Round(_width), (int)Math.Round(_height));
        }
    }

    private static PixelRect? Aim(nint window, PixelRect bounds)
    {
        var landings = _landings;
        int x = bounds.X + bounds.Width / 2, y = bounds.Y + bounds.Height / 2;
        DockLanding? next = null;
        foreach (var item in landings)
            if (x >= item.Display.X && x < item.Display.X + item.Display.Width &&
                y >= item.Display.Y && y < item.Display.Y + item.Display.Height)
            {
                next = item;
                break;
            }
        // Several Docks can hold a tile for the same window. The one on its own display comes first.
        if (next is not null && next.Tiles.TryGetValue(window, out var near)) return Fit(near);
        if (next is null)
            foreach (var landing in landings)
                if (landing.Tiles.TryGetValue(window, out var tile)) return Fit(tile);
        next ??= landings.FirstOrDefault();
        return next is null ? null : Fit(next.Next);

        // The Dock already knows the exact place of its own picture. Only an empty tile is still a square.
        PixelRect Fit(PixelRect place) => place.Width == place.Height ? DockPreviewPlacement.Letterbox(place, bounds.Width, bounds.Height) : place;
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
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(nint window);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint window, int command);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindow(nint window);
    [DllImport("user32.dll")] private static extern void SwitchToThisWindow(nint window, bool altTab);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")] private static extern bool IsHungAppWindow(nint window);
    [DllImport("user32.dll")] private static extern bool GetWindowPlacement(nint window, ref Placement placement);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
}
