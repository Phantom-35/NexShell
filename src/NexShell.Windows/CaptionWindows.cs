using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using NexShell.Core;

namespace NexShell.Windows;

/// <summary>What the own window buttons need to know about a window of another program.</summary>
public readonly record struct CaptionPlace(PixelRect Bounds, PixelRect Display, bool Maximized, double Scale);
public readonly record struct CaptionShape(CaptionKind Kind, int StripWidth, int Height, bool Dark, bool CanMaximize, int StripTop = 0, int StripHeight = 0, bool Inner = false);

/// <summary>
/// Reads windows and sends the same requests as their own buttons. It never changes styles, owners or processes
/// of other programs. Only a window in full screen gets another size, and its title bar leads back without NexShell.
/// </summary>
public sealed class CaptionWindows : IDisposable
{
    private static readonly ConcurrentDictionary<nint, Filled> Filling = new();
    private sealed record Filled(long Since, PixelRect Before, bool Maximized);
    private static readonly HashSet<string> Skipped = new(StringComparer.Ordinal)
        { "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Progman", "WorkerW", "XamlExplorerHostIslandWindow", "Windows.UI.Core.CoreWindow" };
    private readonly WinEvent _callback;
    private readonly nint[] _hooks;

    /// <summary>A window moved or changed its size.</summary>
    public event Action<nint>? Moved;
    /// <summary>The order or the set of windows changed.</summary>
    public event Action<nint, bool>? Changed;

    public CaptionWindows()
    {
        _callback = OnEvent;
        _hooks =
        [
            SetWinEventHook(0x0003, 0x0003, 0, _callback, 0, 0, 0), // foreground
            SetWinEventHook(0x0016, 0x0017, 0, _callback, 0, 0, 0), // minimize
            SetWinEventHook(0x8001, 0x8004, 0, _callback, 0, 0, 0), // destroy, show, hide, reorder
            SetWinEventHook(0x800B, 0x800C, 0, _callback, 0, 0, 0), // location, title
            SetWinEventHook(0x8017, 0x8018, 0, _callback, 0, 0, 0)  // cloaked
        ];
    }

    public bool HasHooks => _hooks.All(hook => hook != 0);

    private void OnEvent(nint hook, uint type, nint window, int objectId, int childId, uint thread, uint time)
    {
        if (type == 0x8004) { Changed?.Invoke(0, false); return; }
        if (window == 0 || objectId != 0 || childId != 0) return;
        if (type == 0x800B) Moved?.Invoke(window);
        else if (type == 0x0003 || GetAncestor(window, 2) == window || type == 0x8001)
            // A window that just appeared or came back gets its buttons at once.
            Changed?.Invoke(window, type == 0x0003 || type is 0x8002 or 0x8018 or 0x0017 && IsCandidate(window));
    }

    /// <summary>Windows with the usual three buttons, topmost first.</summary>
    public static nint[] Candidates()
    {
        var found = new List<nint>();
        _ = EnumWindows((window, _) =>
        {
            if (found.Count < 48 && IsCandidate(window)) found.Add(window);
            return true;
        }, 0);
        return found.ToArray();
    }

    public static bool IsCandidate(nint window)
    {
        const long caption = 0x00C00000, systemMenu = 0x00080000, minimizeBox = 0x00020000, child = 0x40000000;
        if (!IsWindowVisible(window) || IsIconic(window)) return false;
        long style = GetWindowLongPtrW(window, -16), extended = GetWindowLongPtrW(window, -20);
        if ((style & child) != 0 || (style & caption) != caption || (style & (systemMenu | minimizeBox)) != (systemMenu | minimizeBox) ||
            (extended & 0x08000080) != 0) return false;
        if (DwmGetWindowAttribute(window, 14, out int cloaked, sizeof(int)) >= 0 && cloaked != 0) return false;
        var name = new StringBuilder(64);
        _ = GetClassNameW(window, name, name.Capacity);
        return !Skipped.Contains(name.ToString());
    }

    public static CaptionPlace? Place(nint window)
    {
        if (DwmGetWindowAttribute(window, 9, out Rect frame, Marshal.SizeOf<Rect>()) < 0 && !GetWindowRect(window, out frame)) return null;
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(MonitorFromWindow(window, 2), ref info)) return null;
        bool maximized = IsZoomed(window);
        if (maximized || Filling.ContainsKey(window))
        {
            frame.Left = Math.Max(frame.Left, info.Bounds.Left);
            frame.Top = Math.Max(frame.Top, info.Bounds.Top);
            frame.Right = Math.Min(frame.Right, info.Bounds.Right);
            frame.Bottom = Math.Min(frame.Bottom, info.Bounds.Bottom);
        }
        if (frame.Right - frame.Left < 160 || frame.Bottom - frame.Top < 60) return null;
        uint dpi = GetDpiForWindow(window);
        return new(ToPixels(frame), ToPixels(info.Bounds), maximized, dpi == 0 ? 1 : dpi / 96d);
    }

    /// <summary>
    /// Asks the window where its buttons are, the same question Windows asks on every mouse move. Programs with
    /// administrator rights do not answer and keep their own buttons. Null means no answer, not "no buttons".
    /// </summary>
    public static CaptionShape? Inspect(nint window, CaptionPlace place)
    {
        nint asked = 0;
        try { return Inspect(window, place, ref asked); }
        // Explorer takes the question for a pointer and lights up its X in red. This tells it that nobody is there.
        finally { if (asked != 0) _ = SendMessageTimeoutW(asked, 0x02A2, 0, 0, 2, 60, out _); } // WM_NCMOUSELEAVE
    }

    private static CaptionShape? Inspect(nint window, CaptionPlace place, ref nint asked)
    {
        bool dark = IsDark(window), canMaximize = CanMaximize(window);
        int step = Math.Max(2, (int)Math.Round(4 * place.Scale));
        int y = place.Bounds.Y + (int)Math.Round(14 * place.Scale);
        int right = place.Bounds.X + place.Bounds.Width;
        // One slow program must not hold up the buttons of all others. It is asked again later.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        const int Patience = 250;
        var hits = new List<int>();
        for (int offset = step / 2; offset < 230 * place.Scale; offset += step)
        {
            if (clock.ElapsedMilliseconds > Patience || Hit(window, right - offset, y, ref asked) is not int hit) return null;
            hits.Add(hit);
            // The strip ended.
            if (hits.Count > 5 && hits[^1] is not (8 or 9 or 20) && hits.Contains(8)) break;
        }
        int strip = CaptionModel.StripWidth(hits, step);
        // The classic answer is narrower than the strip Windows draws.
        if (strip > 0 && DwmGetWindowAttribute(window, 5, out Rect drawn, Marshal.SizeOf<Rect>()) >= 0 && GetWindowRect(window, out var outer) &&
            drawn.Right - drawn.Left > 60 * place.Scale)
        {
            int width = right - outer.Left - drawn.Left;
            if (width > strip && width < 230 * place.Scale) strip = width;
        }
        var client = new Point();
        int height = ClientToScreen(window, ref client) ? client.Y - place.Bounds.Y : 0;
        var kind = CaptionModel.Classify(strip, height, place.Scale);
        (int Top, int Height) rows = default;
        if (kind == CaptionKind.Corner)
        {
            // Spotify and Office draw higher strips than Windows. The symbols sit in their middle.
            int close = right - Math.Max(step, strip / 6);
            var column = new List<int>();
            for (int offset = step / 2; offset < 84 * place.Scale; offset += step)
            {
                if (clock.ElapsedMilliseconds > Patience || Hit(window, close, place.Bounds.Y + offset, ref asked) is not int hit) return null;
                column.Add(hit);
                if (hit != CaptionModel.Close && column.Contains(CaptionModel.Close)) break;
            }
            rows = CaptionModel.StripHeight(column, step);
        }
        return new CaptionShape(kind, strip, height, dark, canMaximize, rows.Top, rows.Height, asked != 0);
    }

    private static int? Hit(nint window, int x, int y, ref nint asked)
    {
        nint position = (nint)(((y & 0xFFFF) << 16) | (x & 0xFFFF));
        // SMTO_ABORTIFHUNG: a busy program costs at most this moment and is asked again later.
        if (SendMessageTimeoutW(window, 0x0084, 0, position, 2, 60, out nint result) == 0) return null;
        // Explorer and newer Windows apps draw the strip in a child window. Office calls the whole strip a title bar.
        if (result is not (1 or 2)) return (int)result;
        nint outer = result;
        nint inner = window;
        for (int depth = 0; depth < 6; depth++)
        {
            var point = new Point { X = x, Y = y };
            if (!ScreenToClient(inner, ref point)) break;
            nint next = ChildWindowFromPointEx(inner, point, 1); // CWP_SKIPINVISIBLE
            if (next == 0 || next == inner) break;
            inner = next;
            if (SendMessageTimeoutW(inner, 0x0084, 0, position, 2, 60, out result) == 0) return null;
            if (result is not (8 or 9 or 20)) continue;
            asked = inner;
            return (int)result;
        }
        return (int)outer;
    }

    public static bool IsDark(nint window) => DwmGetWindowAttribute(window, 20, out int value, sizeof(int)) >= 0 && value != 0;
    public static bool CanMaximize(nint window) => (GetWindowLongPtrW(window, -16) & 0x00010000) != 0;
    /// <summary>The class name. Windows of one program with the same class look alike.</summary>
    public static string Kind(nint window)
    {
        var name = new StringBuilder(96);
        _ = GetClassNameW(window, name, name.Capacity);
        return name.ToString();
    }

    public static uint ProcessOf(nint window)
    {
        _ = GetWindowThreadProcessId(window, out uint pid);
        return pid;
    }

    public static bool IsForeground(nint window)
    {
        nint front = GetForegroundWindow();
        return front == window || GetAncestor(front, 3) == window;
    }

    public static string Title(nint window)
    {
        var text = new StringBuilder(256);
        _ = GetWindowTextW(window, text, text.Capacity);
        return text.ToString();
    }

    public static void Close(nint window)
    {
        LeaveAtOnce(window);
        PostMessageW(window, 0x0112, 0xF060, 0); // SC_CLOSE, like the original button
    }

    /// <summary>
    /// Windows fades a closed window out for a moment, with its own buttons because the coloured ones are already gone.
    /// A covered window therefore goes without that fading. It gets it back if the program stays open.
    /// </summary>
    internal static void LeaveAtOnce(nint window)
    {
        uint process = ProcessOf(window);
        if (process == 0 || !WindowSuction.Covers.ContainsKey(window)) return;
        SetFading(window, false);
        _ = Task.Delay(2500).ContinueWith(_ => { if (ProcessOf(window) == process) SetFading(window, true); }, TaskScheduler.Default);
    }

    private static void SetFading(nint window, bool on)
    {
        int off = on ? 0 : 1;
        _ = DwmSetWindowAttribute(window, 3, ref off, sizeof(int)); // DWMWA_TRANSITIONS_FORCEDISABLED
    }
    public static bool IsMinimized(nint window) => IsIconic(window);
    public static void ToggleMaximize(nint window) => ShowWindowAsync(window, IsZoomed(window) ? 9 : 3);

    /// <summary>
    /// Moves the window with the pointer. The grip is measured from the upper right corner, so a maximized window
    /// that shrinks first still hangs at the pointer.
    /// </summary>
    public static void DragTo(nint window, int pointer, double share, int top)
    {
        if (IsZoomed(window) || !GetWindowRect(window, out var outer) ||
            DwmGetWindowAttribute(window, 9, out Rect frame, Marshal.SizeOf<Rect>()) < 0) return;
        int left = pointer - (int)Math.Round(share * (frame.Right - frame.Left));
        // Never under a bar at the upper edge, there nobody could take hold of it again.
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (GetMonitorInfoW(MonitorFromRect(new Rect { Left = pointer, Top = top, Right = pointer + 1, Bottom = top + 1 }, 2), ref info))
            top = Math.Max(top, info.Work.Top);
        SetWindowPos(window, 0, outer.Left + left - frame.Left, outer.Top + top - frame.Top, 0, 0, 0x4015);
    }

    public static void BeginDrag(nint window)
    {
        _ = SetForegroundWindow(window);
        Unfill(window, dragging: true);
        if (IsZoomed(window)) ShowWindowAsync(window, 9);
    }

    public static async Task Arrange(nint window, WindowSpot spot)
    {
        Leave(window);
        if (IsZoomed(window))
        {
            ShowWindowAsync(window, 9);
            for (int i = 0; i < 20 && IsZoomed(window); i++) await Task.Delay(20).ConfigureAwait(false);
        }
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (IsZoomed(window) || !GetMonitorInfoW(MonitorFromWindow(window, 2), ref info) || !GetWindowRect(window, out var outer) ||
            DwmGetWindowAttribute(window, 9, out Rect frame, Marshal.SizeOf<Rect>()) < 0) return;
        var target = CaptionModel.Arrange(ToPixels(info.Work), spot);
        // The visible frame fills the spot. Windows keeps an invisible grip around it.
        SetWindowPos(window, 0, target.X - (frame.Left - outer.Left), target.Y - (frame.Top - outer.Top),
            target.Width + frame.Left - outer.Left + outer.Right - frame.Right,
            target.Height + frame.Top - outer.Top + outer.Bottom - frame.Bottom, 0x4014);
    }

    /// <summary>True while a window covers its display after <see cref="Fill"/>.</summary>
    public static bool Fills(nint window) => Filling.ContainsKey(window) && IsWindowVisible(window) && !IsIconic(window) && !IsZoomed(window) &&
        Place(window) is { } place && DockModel.CoversMonitor(place.Bounds, place.Display, false, false, true);

    public static bool Leave(nint window)
    {
        if (!Filling.TryRemove(window, out _)) return false;
        SetEdge(window, true);
        return true;
    }

    // Round corners and the thin frame would let the desktop shine through at the edges of the display.
    // Both are documented options of the window manager for this one window. Windows drops them with the window.
    private static void SetEdge(nint window, bool normal)
    {
        int corners = normal ? 0 : 1, border = normal ? -1 : -2;
        _ = DwmSetWindowAttribute(window, 33, ref corners, sizeof(int));
        _ = DwmSetWindowAttribute(window, 34, ref border, sizeof(int));
    }

    /// <summary>Forgets windows that Windows or the user brought to another size.</summary>
    public static void Settle(nint window)
    {
        // Events of the step before still arrive while the window grows. A minimized window keeps its state.
        if (Filling.TryGetValue(window, out var kept) && Environment.TickCount64 - kept.Since > 900 && !IsIconic(window) && !Fills(window)) Leave(window);
    }

    /// <summary>
    /// Lets the window cover the whole display. Windows keeps maximized windows inside the work area, so this is a
    /// normal window in the size of the display. Its title bar stays, and with it the way back without NexShell.
    /// </summary>
    public static async Task Fill(nint window)
    {
        bool maximized = IsZoomed(window);
        if (maximized)
        {
            ShowWindowAsync(window, 9);
            for (int i = 0; i < 25 && IsZoomed(window); i++) await Task.Delay(20).ConfigureAwait(false);
            await Task.Delay(40).ConfigureAwait(false);
        }
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (IsZoomed(window) || !GetMonitorInfoW(MonitorFromWindow(window, 2), ref info) || !GetWindowRect(window, out var outer) ||
            DwmGetWindowAttribute(window, 9, out Rect frame, Marshal.SizeOf<Rect>()) < 0) return;
        Filling[window] = new(Environment.TickCount64, ToPixels(outer), maximized);
        SetEdge(window, false);
        var target = CaptionModel.FillDisplay(ToPixels(outer), ToPixels(frame), ToPixels(info.Bounds));
        SetWindowPos(window, 0, target.X, target.Y, target.Width, target.Height, 0x4014);
        for (int i = 0; i < 25 && !Fills(window); i++) await Task.Delay(20).ConfigureAwait(false);
        if (!Fills(window)) Unfill(window);
    }

    /// <summary>Back to the size before. While dragging, the window keeps its normal size.</summary>
    public static void Unfill(nint window, bool dragging = false)
    {
        if (!Filling.TryRemove(window, out var kept)) return;
        SetEdge(window, true);
        var area = kept.Before;
        // Its display may be gone by now. Then the window goes to the middle of the one it is on.
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (MonitorFromRect(new Rect { Left = area.X, Top = area.Y, Right = area.X + area.Width, Bottom = area.Y + area.Height }, 0) == 0 &&
            GetMonitorInfoW(MonitorFromWindow(window, 2), ref info))
        {
            var room = ToPixels(info.Work);
            int width = Math.Min(area.Width, room.Width), height = Math.Min(area.Height, room.Height);
            area = new(room.X + (room.Width - width) / 2, room.Y + (room.Height - height) / 2, width, height);
        }
        SetWindowPos(window, 0, area.X, area.Y, area.Width, area.Height, 0x4014);
        if (kept.Maximized && !dragging) ShowWindowAsync(window, 3);
    }

    /// <summary>Gives every filled window its size back when the buttons are turned off or NexShell ends.</summary>
    public static void UnfillAll()
    {
        foreach (nint window in Filling.Keys) if (Fills(window)) Unfill(window); else Leave(window);
    }

    /// <summary>Places own windows directly above their target, the last one on top, without taking the focus.</summary>
    public static void StackAbove(nint target, IReadOnlyList<nint> own)
    {
        nint above = GetWindow(target, 3);
        int matched = 0;
        for (nint current = above; matched < own.Count && current == own[matched]; current = GetWindow(current, 3)) matched++;
        if (matched == own.Count) return;
        while (above != 0 && own.Contains(above)) above = GetWindow(above, 3);
        bool targetTop = IsTopmost(target);
        nint after = above != 0 && IsTopmost(above) == targetTop ? above : targetTop ? -1 : -2;
        foreach (nint window in own) SetWindowPos(window, after, 0, 0, 0, 0, 0x0213);
    }

    private static bool IsTopmost(nint window) => (GetWindowLongPtrW(window, -20) & 8) != 0;

    public static void Move(nint window, PixelRect area, bool sameSize) =>
        SetWindowPos(window, 0, area.X, area.Y, area.Width, area.Height, sameSize ? 0x0215u : 0x0214u);

    public static void Show(nint window, bool visible) => ShowWindow(window, visible ? 4 : 0);

    public static void LetClicksThrough(nint window) =>
        SetWindowLongPtrW(window, -20, (nint)(GetWindowLongPtrW(window, -20) | 0x20));

    public void Dispose()
    {
        foreach (nint hook in _hooks.Where(hook => hook != 0)) UnhookWinEvent(hook);
        GC.KeepAlive(_callback);
    }

    private static PixelRect ToPixels(Rect rect) => new(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int Size; public Rect Bounds, Work; public uint Flags; }
    private delegate bool EnumCallback(nint window, nint data);
    private delegate void WinEvent(nint hook, uint type, nint window, int objectId, int childId, uint thread, uint time);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumCallback callback, nint data);
    [DllImport("user32.dll")] private static extern nint SetWinEventHook(uint first, uint last, nint module, WinEvent callback, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint window, uint command);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(nint window, ref Point point);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(nint window, ref Point point);
    [DllImport("user32.dll")] private static extern nint ChildWindowFromPointEx(nint window, Point point, uint flags);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll")] private static extern nint MonitorFromRect(in Rect area, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern long GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll")] private static extern nint SetWindowLongPtrW(nint window, int index, nint value);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(nint window, StringBuilder name, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(nint window, StringBuilder text, int size);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint window, int command);
    [DllImport("user32.dll")] private static extern bool PostMessageW(nint window, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern nint SendMessageTimeoutW(nint window, uint message, nint wParam, nint lParam, uint flags, uint timeout, out nint result);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, uint attribute, ref int value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, uint attribute, out int value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, uint attribute, out Rect value, int size);
}
