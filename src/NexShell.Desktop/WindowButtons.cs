using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

public sealed record CoveredProgram(string Key, string Name);

/// <summary>
/// Three coloured buttons instead of the Windows ones. They are small own windows on top of the original strip and
/// run on their own thread, so a busy NexShell never makes them lag behind.
/// </summary>
internal sealed class WindowButtons : IDisposable
{
    private sealed class Frame(nint window, uint process) : IDisposable
    {
        public nint Window { get; } = window;
        public uint Process { get; } = process;
        public CaptionPlace Place;
        public CaptionShape Shape;
        public CaptionPiece? Bar, Dots, Strip;
        public long NextLook;
        public int Looks;
        public long Since = Environment.TickCount64;
        public bool Guessed, Sure;
        public bool Parked, Full;
        public IEnumerable<CaptionPiece> Pieces => new[] { Bar, Strip, Dots }.OfType<CaptionPiece>();
        public void Dispose() { foreach (var piece in Pieces) piece.Dispose(); Bar = Dots = Strip = null; }
    }

    private readonly Thread _thread;
    private readonly ManualResetEventSlim _started = new();
    private readonly Dictionary<nint, Frame> _frames = [];
    private readonly Dictionary<uint, CoveredProgram?> _programs = [];
    // The next window of a program has its buttons at the same place. It gets the own ones at once and is asked afterwards.
    private readonly Dictionary<(string Program, string Kind, double Scale, bool Maximized), CaptionShape> _learned = [];
    // Two equal answers. Explorer lights up its X for a moment with every question, so it is not asked again after that.
    private readonly HashSet<(string Program, string Kind, double Scale, bool Maximized)> _sure = [];
    private Dispatcher? _dispatcher;
    private DispatcherTimer? _scan;
    private DispatcherTimer? _recheck;
    private DispatcherTimer? _soon;
    private CaptionWindows? _windows;
    private ArrangeMenu? _menu;
    private HashSet<string> _excluded;
    private volatile CoveredProgram[] _seen = [];

    public WindowButtons(IEnumerable<string> excluded)
    {
        _excluded = new(excluded, StringComparer.OrdinalIgnoreCase);
        _thread = new Thread(Run) { IsBackground = true, Name = "NexShell window buttons", Priority = ThreadPriority.AboveNormal };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        _started.Wait(TimeSpan.FromSeconds(5));
    }

    /// <summary>Programs with a covered or excluded window since the start. Names only, no titles.</summary>
    public CoveredProgram[] Programs => _seen;
    public bool Failed { get; private set; }
    internal string? Fault { get; private set; }
    public event Action? ProgramsChanged;

    private T? Ask<T>(Func<T> read) => Failed || _dispatcher is not { HasShutdownStarted: false } dispatcher ? default : dispatcher.Invoke(read);

    internal int Count(CaptionKind kind) => Ask(() => _frames.Values.Count(frame => !frame.Parked && frame.Shape.Kind == kind));
    internal (CaptionShape Shape, PixelRect Dots, nint[] Windows)? Find(nint window) => Ask(() =>
        _frames.TryGetValue(window, out var frame) && !frame.Parked && frame.Dots is { } dots
            ? ((CaptionShape, PixelRect, nint[])?)(frame.Shape, dots.Area, frame.Pieces.Select(piece => piece.Handle).ToArray()) : null);

    internal void Press(nint window, CaptionButton button) => _dispatcher?.Invoke(() => { if (_frames.TryGetValue(window, out var frame)) Act(frame, button); });
    internal PixelRect? ShowMenu(nint window) => Ask(() =>
    {
        if (!_frames.TryGetValue(window, out var frame)) return (PixelRect?)null;
        ((CaptionDots?)frame.Dots?.Content)?.ShowSymbols();
        OpenMenu(frame);
        return _menu?.Area;
    });

    public void Exclude(IEnumerable<string> names)
    {
        var next = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
        _dispatcher?.BeginInvoke(() => { _excluded = next; Scan(); });
    }

    private void Run()
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
        _dispatcher.UnhandledException += (_, e) =>
        {
            // The buttons are an addition. Without them the original ones are simply visible again.
            Trace.TraceWarning("NexShell window buttons stopped ({0:X8})", e.Exception.HResult);
            e.Handled = true;
            Fault = e.Exception.ToString();
            long now = Environment.TickCount64;
            _faults.RemoveAll(time => now - time > 60000);
            _faults.Add(now);
            if (_faults.Count < 4 && _windows is not null)
            {
                // One bad moment must not take the buttons away until the next start.
                CloseMenu();
                Clear();
                return;
            }
            Failed = true;
            Stop();
        };
        try
        {
            _windows = new CaptionWindows();
            _windows.Moved += window => Guard(() => Follow(window));
            _windows.Changed += (window, now) => Guard(() => { if (now || _frames.ContainsKey(window) && !CaptionWindows.IsCandidate(window)) Scan(); else if (_scan is { IsEnabled: false }) _scan.Start(); });
            _scan = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(25) };
            _scan.Tick += (_, _) => Scan();
            _recheck = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(700) };
            _recheck.Tick += (_, _) => Scan();
            _recheck.Start();
            _soon = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(30) };
            _soon.Tick += (_, _) => { _soon.Stop(); Scan(); };
            _dispatcher.BeginInvoke(Scan);
        }
        finally { _started.Set(); }
        Dispatcher.Run();
    }

    // Asking another window lets Windows deliver waiting events in between. A second pass inside the first one
    // would change the same list, so it waits until this one is done.
    private bool _busy;

    // Windows itself calls these. An error must not run through its code, where nothing could catch it.
    private void Guard(Action work)
    {
        try { work(); }
        catch (Exception ex)
        {
            var error = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex);
            _dispatcher?.BeginInvoke(error.Throw);
        }
    }

    private void Alone(Action work)
    {
        if (_busy) { _scan?.Start(); return; }
        _busy = true;
        try { work(); }
        finally { _busy = false; }
    }

    private void Scan() => Alone(ScanWindows);

    private void ScanWindows()
    {
        _scan?.Stop();
        if (_windows is null) return;
        var candidates = CaptionWindows.Candidates();
        foreach (nint gone in _frames.Keys.Except(candidates).ToArray())
        {
            CaptionWindows.Settle(gone);
            if (Park(gone)) continue;
            WindowSuction.Covers.TryRemove(gone, out _);
            _frames.Remove(gone, out var frame);
            if (_menu?.Target == gone) CloseMenu();
            frame!.Dispose();
        }
        foreach (nint window in candidates)
        {
            uint process = CaptionWindows.ProcessOf(window);
            if (process == 0) continue;
            if (_frames.TryGetValue(window, out var known) && known.Process != process) { known.Dispose(); _frames.Remove(window); known = null; }
            var program = Program(process);
            if (program is null || _excluded.Contains(program.Key))
            {
                if (known is not null) { known.Dispose(); _frames.Remove(window); }
                continue;
            }
            if (known is null) _frames.Add(window, known = new Frame(window, process));
            if (known.Parked)
            {
                // Its shape is known. A program that is still waking up is asked afterwards.
                known.Parked = false;
                if (!known.Sure) Soon(known, 200);
            }
            if (Look(known)) Draw(known);
        }
        // From back to front, so that every piece ends up directly above its own window.
        foreach (nint window in candidates.Reverse())
            if (_frames.TryGetValue(window, out var frame) && frame.Dots is not null)
                CaptionWindows.StackAbove(window, frame.Pieces.Select(piece => piece.Handle).ToArray());
    }

    // The pieces of a minimized window wait beside the screens. They belong to its picture on the way back.
    private bool Park(nint window)
    {
        var frame = _frames[window];
        if (!CaptionWindows.IsMinimized(window) || CaptionWindows.ProcessOf(window) != frame.Process || frame.Dots is null ||
            Program(frame.Process) is not { } program || _excluded.Contains(program.Key)) return false;
        if (_menu?.Target == window) CloseMenu();
        if (frame.Parked) return true;
        frame.Parked = true;
        // It comes back as the active window. Its picture on the way already shows the coloured buttons.
        if (!frame.Full) Draw(frame, active: true);
        foreach (var piece in frame.Pieces) piece.Park();
        return true;
    }

    private CoveredProgram? Program(uint process)
    {
        if (_programs.TryGetValue(process, out var known)) return known;
        CoveredProgram? program = null;
        try
        {
            using var item = Process.GetProcessById((int)process);
            string name = item.ProcessName, label = name;
            try { if (item.MainModule?.FileVersionInfo.FileDescription is { Length: > 0 and <= 60 } text) label = text.Trim(); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
            program = new(name, label);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
        if (_programs.Count > 256) _programs.Clear();
        _programs[process] = program;
        return program;
    }

    // The strip only changes with the scale, the state and while a program is still starting.
    private bool Look(Frame frame)
    {
        // Too small for the buttons. They return with the size.
        if (CaptionWindows.Place(frame.Window) is not { } place) { frame.Dispose(); return false; }
        long now = Environment.TickCount64;
        bool changed = place.Scale != frame.Place.Scale || place.Maximized != frame.Place.Maximized;
        frame.Place = place;
        if (frame.Sure && frame.Shape.CanMaximize != CaptionWindows.CanMaximize(frame.Window)) changed = true;
        if (changed) { frame.Looks = 0; frame.NextLook = 0; frame.Sure = false; }
        if (frame.Sure)
        {
            // Only the colour can still change.
            frame.Shape = frame.Shape with { Dark = CaptionWindows.IsDark(frame.Window) };
            return true;
        }
        if (now < frame.NextLook) return true;
        bool first = frame.Looks == 0 && (frame.Shape.Kind == CaptionKind.None || frame.Shape.Inner);
        var key = (Program(frame.Process)?.Key ?? "", CaptionWindows.Kind(frame.Window), place.Scale, place.Maximized);
        if (first && _learned.TryGetValue(key, out var usual) && usual.CanMaximize == CaptionWindows.CanMaximize(frame.Window))
        {
            // Asking a program that is just starting can take long. The buttons are there meanwhile.
            if (frame.Shape.Kind != CaptionKind.None && usual.Kind != frame.Shape.Kind) frame.Dispose();
            frame.Shape = usual with { Dark = CaptionWindows.IsDark(frame.Window) };
            if (frame.Sure = _sure.Contains(key)) return true;
            frame.Guessed = true;
            frame.Looks++;
            Soon(frame, 30);
            return true;
        }
        var answer = CaptionWindows.Inspect(frame.Window, place);
        bool open = answer is not { Kind: not CaptionKind.None };
        long age = now - frame.Since;
        // Most programs answer some moments after their window appears, large ones show an empty one for seconds.
        if (open && age < 3000) Soon(frame, age < 600 ? 30 : 90);
        else frame.NextLook = now + (frame.Looks < 6 ? 600 : open && frame.Looks < 40 ? 1400 : 15000);
        frame.Looks++;
        // A program that is busy for a moment does not answer and keeps what it has.
        if (answer is not { } shape) return true;
        if (open && frame.Guessed && age < 1500) return true;
        frame.Guessed = false;
        if (shape.Kind != CaptionKind.None && key.Item1.Length > 0)
        {
            if (_learned.Count > 256) { _learned.Clear(); _sure.Clear(); }
            frame.Sure = shape.Inner && _learned.TryGetValue(key, out var before) && before with { Dark = shape.Dark } == shape;
            if (frame.Sure) _sure.Add(key); else _sure.Remove(key);
            _learned[key] = shape;
        }
        if (shape.Kind != frame.Shape.Kind) frame.Dispose();
        frame.Shape = shape;
        if (shape.Kind != CaptionKind.None && Program(frame.Process) is { } program && !_seen.Any(item => item.Key == program.Key))
        {
            _seen = [.. _seen, program];
            ProgramsChanged?.Invoke();
        }
        return true;
    }

    private void Soon(Frame frame, int milliseconds)
    {
        frame.NextLook = Environment.TickCount64 + milliseconds;
        if (_soon is { IsEnabled: false }) _soon.Start();
    }

    private void Follow(nint window)
    {
        if (_frames.ContainsKey(window)) Alone(() => FollowWindow(window));
    }

    private void FollowWindow(nint window)
    {
        if (!_frames.TryGetValue(window, out var frame) || frame.Dots is null || frame.Parked) return;
        if (CaptionWindows.Place(window) is not { } place) return;
        var previous = frame.Place;
        bool other = place.Scale != previous.Scale || place.Maximized != previous.Maximized;
        frame.Place = place;
        CaptionWindows.Settle(window);
        // Translation alone requires no title read, DPI reset or content update.
        // Activation and title events still run ScanWindows.
        if (!other && !frame.Full && !CaptionWindows.Fills(window) && previous.Display == place.Display &&
            previous.Bounds.Width == place.Bounds.Width && previous.Bounds.Height == place.Bounds.Height &&
            frame.Dots.Area.Width > 0)
        {
            int dx = place.Bounds.X - previous.Bounds.X, dy = place.Bounds.Y - previous.Bounds.Y;
            if (dx != 0 || dy != 0)
            {
                frame.Bar?.Shift(dx, dy);
                frame.Strip?.Shift(dx, dy);
                frame.Dots.Shift(dx, dy);
                PublishCovers(frame);
            }
        }
        else Draw(frame);
        if (_menu?.Target == window) CloseMenu();
        if (other && _scan is { IsEnabled: false }) _scan.Start();
    }

    private void Draw(Frame frame, bool active = false)
    {
        if (frame.Shape.Kind == CaptionKind.None) return;
        var (bounds, _, maximized, scale) = frame.Place;
        var look = new CaptionLook(frame.Shape.Dark, active || CaptionWindows.IsForeground(frame.Window), scale, frame.Shape.CanMaximize,
            CaptionWindows.Fills(frame.Window));
        // A window in the size of the display or the work area has no frame and no round corners.
        maximized |= look.Full;
        frame.Full = look.Full;
        int line = maximized ? 0 : 1;
        int strip = Math.Min(frame.Shape.StripWidth, bounds.Width - 2 * line);
        // A full window is not moved by accident. Dragging it brings the previous size back.
        int grip = look.Full ? bounds.Width : strip;
        if (frame.Shape.Kind == CaptionKind.Bar)
        {
            int height = frame.Shape.Height - line, dots = (int)Math.Round(CaptionDots.BarWidth * scale);
            string title = CaptionWindows.Title(frame.Window);
            (frame.Bar ??= new CaptionPiece(new CaptionBar(), clicksThrough: true))
                .Update(new(bounds.X + line, bounds.Y + line, bounds.Width - 2 * line, height), look, element => ((CaptionBar)element).Set(look, title, !maximized));
            (frame.Strip ??= Grip(frame, new CaptionStrip()))
                .Update(new(bounds.X + bounds.Width - line - grip, bounds.Y + line, grip, height), look, _ => { });
            (frame.Dots ??= Dots(frame, capsule: false))
                .Update(new(bounds.X + line, bounds.Y + line, dots, height), look, element => ((CaptionDots)element).Set(look, !maximized));
        }
        else
        {
            int height = frame.Shape.StripHeight >= 20 * scale ? frame.Shape.StripHeight - line : (int)Math.Round(32 * scale);
            // The frame line on the right belongs to the X of Windows. Uncovered, it lights up red beside the capsule.
            (frame.Dots ??= Dots(frame, capsule: true))
                .Update(new(bounds.X + bounds.Width - 2 * line - strip, bounds.Y + line + frame.Shape.StripTop, strip + 2 * line, height), look,
                    element => ((CaptionDots)element).Set(look, false, line / scale));
        }
        PublishCovers(frame);
    }

    private static void PublishCovers(Frame frame)
    {
        if (frame.Dots is not { } dots) return;
        WindowSuction.Covers[frame.Window] = frame.Bar is { } bar
            ? [(bar.Handle, bar.Area), (dots.Handle, dots.Area)]
            : [(dots.Handle, dots.Area)];
    }

    private CaptionPiece Dots(Frame frame, bool capsule)
    {
        var dots = new CaptionDots(capsule);
        dots.Pressed += button => Act(frame, button);
        dots.ArrangeRequested += () => OpenMenu(frame);
        return Grip(frame, dots);
    }

    private CaptionPiece Grip(Frame frame, CaptionSurface surface)
    {
        (double Share, int Y)? grip = null;
        surface.DragStarted += point =>
        {
            grip = null;
            if (!Valid(frame)) return;
            var bounds = frame.Place.Bounds;
            // A share of the width, because a full window gets its earlier size back while it is dragged.
            grip = ((point.X - bounds.X) / (double)Math.Max(1, bounds.Width), bounds.Y - point.Y);
            CaptionWindows.BeginDrag(frame.Window);
        };
        surface.DragMoved += point =>
        {
            if (grip is { } held && Valid(frame)) CaptionWindows.DragTo(frame.Window, point.X, held.Share, point.Y + held.Y);
        };
        surface.ZoomRequested += () => { if (Valid(frame) && frame.Shape.CanMaximize) Zoom(frame); };
        return new CaptionPiece(surface);
    }

    // Handles are reused by Windows. Never act on a window that is no longer the drawn one.
    private static bool Valid(Frame frame) => CaptionWindows.ProcessOf(frame.Window) == frame.Process && CaptionWindows.IsCandidate(frame.Window);

    private static void Zoom(Frame frame)
    {
        if (CaptionWindows.Fills(frame.Window)) CaptionWindows.Unfill(frame.Window);
        else CaptionWindows.ToggleMaximize(frame.Window);
    }

    private void Act(Frame frame, CaptionButton button)
    {
        if (!Valid(frame)) return;
        CloseMenu();
        nint window = frame.Window;
        switch (button)
        {
            case CaptionButton.Close: CaptionWindows.Close(window); break;
            case CaptionButton.Minimize: WindowSuction.Minimize(window); break;
            case CaptionButton.Zoom: Zoom(frame); break;
            case CaptionButton.Fill when CaptionWindows.Fills(window): CaptionWindows.Unfill(window); break;
            case CaptionButton.Fill: _ = CaptionWindows.Fill(window); break;
        }
    }

    private void OpenMenu(Frame frame)
    {
        if (!Valid(frame) || !frame.Shape.CanMaximize || frame.Dots is not { } dots) return;
        CloseMenu();
        nint window = frame.Window;
        bool full = CaptionWindows.Fills(window);
        _menu = new ArrangeMenu(window, frame.Shape.Dark, frame.Place, dots, full, spot => { CloseMenu(); if (Valid(frame)) _ = CaptionWindows.Arrange(window, spot); },
            () => { CloseMenu(); if (Valid(frame)) { if (full) CaptionWindows.Unfill(window, dragging: true); CaptionWindows.ToggleMaximize(window); } },
            () => Act(frame, CaptionButton.Fill), CloseMenu);
    }

    private void CloseMenu()
    {
        var menu = _menu;
        _menu = null;
        menu?.Dispose();
    }

    private readonly List<long> _faults = [];

    private void Clear()
    {
        foreach (var frame in _frames.Values.ToArray()) { WindowSuction.Covers.TryRemove(frame.Window, out _); frame.Dispose(); }
        _frames.Clear();
    }

    private void Stop()
    {
        _scan?.Stop();
        _recheck?.Stop();
        _soon?.Stop();
        CloseMenu();
        _windows?.Dispose();
        _windows = null;
        CaptionWindows.UnfillAll();
        Clear();
        _dispatcher?.BeginInvokeShutdown(DispatcherPriority.Send);
    }

    public void Dispose()
    {
        if (_dispatcher is { HasShutdownStarted: false } dispatcher) dispatcher.BeginInvoke(DispatcherPriority.Send, Stop);
        _thread.Join(TimeSpan.FromSeconds(2));
        _started.Dispose();
    }
}
