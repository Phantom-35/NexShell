using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using NexShell.Core;

namespace NexShell.Windows;

public sealed class WindowTracker : IDisposable
{
    private static readonly HashSet<string> SystemClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "MultitaskingViewFrame",
        "TaskListThumbnailWnd", "ImmersiveLauncher", "NotifyIconOverflowWindow"
    };
    private static readonly HashSet<string> SystemPrograms = new(StringComparer.OrdinalIgnoreCase)
    {
        "dwm", "SearchHost", "StartMenuExperienceHost", "ShellExperienceHost", "ShellHost",
        "TextInputHost", "LockApp", "LogonUI", "Widgets", "ApplicationFrameHost",
        "NexShell", "sihost", "ctfmon", "TabTip"
    };
    private readonly WinEvent _callback;
    private readonly nint[] _hooks;
    private readonly bool _foregroundOnly;
    private HashSet<nint> _known = [];
    private nint _foregroundCandidate;
    public event Action? Changed;
    public event Action<nint>? GeometryChanged;
    public bool HasHooks => _hooks.All(hook => hook != 0);

    /// <summary>The one window of this program that belongs into the Dock. Its events are not reported, so its owner asks for a new reading.</summary>
    public nint Own { get; set; }

    public WindowTracker(bool foregroundOnly = false)
    {
        _foregroundOnly = foregroundOnly;
        _callback = OnEvent;
        _hooks = foregroundOnly
        ? [Register(0x0003, 0x0003), Register(0x000B, 0x000B), Register(0x0016, 0x0017),
            Register(0x8001, 0x8003), Register(0x800B, 0x800B)]
        :
        [
            Register(0x0003, 0x0003), // Foreground
            Register(0x000B, 0x000B), // Move/size end
            Register(0x0016, 0x0017), // Minimize start/end
            Register(0x8000, 0x8003), // Create, destroy, show, hide
            Register(0x800B, 0x800C), // Bounds, title
            Register(0x8017, 0x8018)  // Cloaked, uncloaked
        ];
    }

    private nint Register(uint first, uint last) => SetWinEventHook(first, last, 0, _callback, 0, 0, 2);

    private void OnEvent(nint hook, uint type, nint hwnd, int objectId, int childId, uint thread, uint time)
    {
        if (objectId != 0 || childId != 0)
            return;
        if (_foregroundOnly)
        {
            if (type <= 0x0017 || hwnd != 0 && (hwnd == _foregroundCandidate || hwnd == GetForegroundWindow()))
                Changed?.Invoke();
            return;
        }
        if (hwnd == 0)
            return;

        if (type is 0x000B or 0x800B)
        {
            if (hwnd == _foregroundCandidate || hwnd == GetForegroundWindow())
                GeometryChanged?.Invoke(hwnd);
            return;
        }

        if (type is 0x0003 or 0x0016 or 0x0017 || _known.Contains(hwnd)
            || type is 0x8002 or 0x800C or 0x8018 && IsWindowVisible(hwnd)
                && (GetAncestor(hwnd, 2) == hwnd || ClassName(hwnd) == "Windows.UI.Core.CoreWindow"))
            Changed?.Invoke();
    }

    public (TrackedWindow[] Windows, PixelRect? Fullscreen) Capture()
    {
        nint foreground = GetForegroundWindow();
        _foregroundCandidate = foreground;
        nint activeRoot = GetAncestor(foreground, 3);
        nint shell = GetShellWindow();
        var result = new List<TrackedWindow>();
        var processes = new Dictionary<uint, (string? Path, string? AppId)>();

        EnumWindows((hwnd, _) =>
        {
            if (hwnd == shell || !IsWindowVisible(hwnd))
                return true;
            GetWindowThreadProcessId(hwnd, out uint pid);
            bool own = pid == (uint)Environment.ProcessId;
            // The title of an own window is a question to its thread. The ones on other threads may be busy, so they go first.
            if (own && hwnd != Own || pid == 0 || GetWindowTextLengthW(hwnd) == 0)
                return true;

            long style = GetWindowLongPtrW(hwnd, -20);
            bool taskbarWindow = (style & 0x00040000) != 0;
            if ((style & 0x08000080) != 0 || !taskbarWindow && GetWindow(hwnd, 4) != 0
                || DwmGetWindowAttribute(hwnd, 14, out int cloaked, sizeof(int)) >= 0 && cloaked != 0)
                return true;

            string type = ClassName(hwnd);
            if (SystemClasses.Contains(type))
                return true;
            if (!processes.TryGetValue(pid, out var process))
                processes[pid] = process = ReadProcess(pid);
            var (path, appId) = process;
            if (type == "ApplicationFrameWindow")
            {
                (path, appId) = ReadFrameContent(hwnd, pid);
            }
            string executableName = Path.GetFileNameWithoutExtension(path) ?? "";
            if (!own && SystemPrograms.Contains(executableName)
                || executableName.Equals("explorer", StringComparison.OrdinalIgnoreCase) && type is not ("CabinetWClass" or "ExploreWClass"))
                return true;

            appId = ReadWindowAppId(hwnd) ?? appId;
            if (path is null && appId is null)
                return true;
            var text = new StringBuilder(1024);
            _ = GetWindowTextW(hwnd, text, text.Capacity);
            string title = text.ToString().Trim();
            if (title.Length == 0)
                return true;

            result.Add(new(hwnd, pid, title, appId, path,
                executableName.Length == 0 ? title : executableName,
                hwnd == foreground || hwnd == activeRoot, IsIconic(hwnd)));
            return true;
        }, 0);

        _known = result.Select(window => window.Handle).ToHashSet();
        return (result.ToArray(), FullscreenArea(result, foreground));
    }

    private PixelRect? FullscreenArea(List<TrackedWindow> windows, nint foreground)
    {
        var active = windows.FirstOrDefault(window => window.Handle == foreground);
        if (active is null || active.Minimized)
            return Covered(null, foreground);
        return Covered(InspectFullscreen(foreground), foreground);
    }

    // A video on one display stays full screen while the user works on another one.
    private nint _covering;
    private PixelRect? Covered(PixelRect? area, nint foreground)
    {
        if (area is not null) { _covering = foreground; return area; }
        if (_covering == 0 || foreground == 0) return null;
        if (IsWindowVisible(_covering) && !IsIconic(_covering) && InspectFullscreen(_covering) is { } kept && NativeWindows.MonitorBounds(foreground) != kept) return kept;
        _covering = 0;
        return null;
    }

    public PixelRect? CaptureFullscreen()
    {
        nint foreground = GetForegroundWindow();
        _foregroundCandidate = foreground;
        if (!_foregroundOnly)
            return Covered(_known.Contains(foreground) && !IsIconic(foreground) ? InspectFullscreen(foreground) : null, foreground);
        if (foreground == 0 || foreground == GetShellWindow() || !IsWindowVisible(foreground) || IsIconic(foreground)
            || GetWindowTextLengthW(foreground) == 0 || SystemClasses.Contains(ClassName(foreground))
            || (GetWindowLongPtrW(foreground, -20) & 0x08000080) != 0)
            return Covered(null, foreground);
        GetWindowThreadProcessId(foreground, out uint pid);
        return Covered(pid == (uint)Environment.ProcessId ? null : InspectFullscreen(foreground), foreground);
    }

    public GameTarget? CaptureGameTarget(out PixelRect? fullscreen)
    {
        fullscreen = null;
        nint foreground = GetForegroundWindow();
        if (foreground == 0 || foreground == GetShellWindow() || !IsWindowVisible(foreground) || IsIconic(foreground)
            || GetWindowTextLengthW(foreground) == 0 || SystemClasses.Contains(ClassName(foreground))
            || (GetWindowLongPtrW(foreground, -20) & 0x08000080) != 0) return null;
        GetWindowThreadProcessId(foreground, out uint pid);
        if (pid == 0 || pid == (uint)Environment.ProcessId) return null;
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById((int)pid);
            string name = process.ProcessName;
            if (string.IsNullOrWhiteSpace(name) || SystemPrograms.Contains(name) || name.Equals("explorer", StringComparison.OrdinalIgnoreCase))
                return null;
            fullscreen = InspectFullscreen(foreground);
            bool covers = fullscreen is not null;
            fullscreen = Covered(fullscreen, foreground);
            return new((int)pid, name + ".exe", covers);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception)
        { return null; }
    }

    private static PixelRect? InspectFullscreen(nint foreground)
    {
        if (DwmGetWindowAttribute(foreground, 9, out Rect bounds, Marshal.SizeOf<Rect>()) < 0
            && !GetWindowRect(foreground, out bounds))
            return null;

        var monitor = NativeWindows.MonitorBounds(foreground);
        bool hasMaximizedFrame = IsZoomed(foreground) && (GetWindowLongPtrW(foreground, -16) & 0x00C00000) == 0x00C00000;
        var rectangle = new PixelRect(bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top);
        return DockModel.CoversMonitor(rectangle, monitor, false, hasMaximizedFrame, true) ? monitor : null;
    }

    public static bool IsCurrent(TrackedWindow window)
    {
        GetWindowThreadProcessId(window.Handle, out uint pid);
        return pid != 0 && pid == window.ProcessId && IsWindowVisible(window.Handle)
            && (DwmGetWindowAttribute(window.Handle, 14, out int cloaked, sizeof(int)) < 0 || cloaked == 0);
    }

    public static bool Activate(TrackedWindow window)
    {
        if (!IsCurrent(window))
            return false;
        if (IsIconic(window.Handle))
            ShowWindowAsync(window.Handle, 9);
        return SetForegroundWindow(window.Handle) || GetForegroundWindow() == window.Handle;
    }

    public static bool Minimize(TrackedWindow window)
    {
        return IsCurrent(window) && (IsIconic(window.Handle) || ShowWindowAsync(window.Handle, 6));
    }

    /// <summary>Restores a minimized window without taking the focus.</summary>
    public static bool RestoreMinimized(TrackedWindow window) =>
        IsCurrent(window) && IsIconic(window.Handle) && ShowWindowAsync(window.Handle, 4);

    public static bool RequestClose(TrackedWindow window)
    {
        if (!IsCurrent(window)) return false;
        if (!IsWindowEnabled(window.Handle)) return ShowDialogOf(window.Handle);
        CaptionWindows.LeaveAtOnce(window.Handle);
        return PostMessageW(window.Handle, 0x0010, 0, 0);
    }

    // A window behind its own dialog cannot be closed. Like with its X, the dialog comes to the front instead.
    private static bool ShowDialogOf(nint window)
    {
        nint dialog = GetLastActivePopup(window);
        return dialog != 0 && (SetForegroundWindow(dialog) || GetForegroundWindow() == dialog);
    }

    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(nint window);
    [DllImport("user32.dll")] private static extern nint GetLastActivePopup(nint window);

    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

    private static string ClassName(nint hwnd)
    {
        var text = new StringBuilder(128);
        GetClassNameW(hwnd, text, text.Capacity);
        return text.ToString();
    }

    private static (string? Path, string? AppId) ReadFrameContent(nint hwnd, uint frameProcess)
    {
        (string? Path, string? AppId) result = default;
        EnumChildWindows(hwnd, (child, _) =>
        {
            if (ClassName(child) != "Windows.UI.Core.CoreWindow")
                return true;
            GetWindowThreadProcessId(child, out uint pid);
            if (pid == 0 || pid == frameProcess)
                return true;
            result = ReadProcess(pid);
            return result.AppId is null;
        }, 0);
        return result.AppId is null ? default : result;
    }

    private static (string? Path, string? AppId) ReadProcess(uint pid)
    {
        using var process = OpenProcess(0x1000, false, pid);
        if (process.IsInvalid)
            return default;

        int length = 1024;
        var buffer = new StringBuilder(length);
        string? path = QueryFullProcessImageNameW(process, 0, buffer, ref length) ? buffer.ToString() : null;
        int idLength = 256;
        var appId = new StringBuilder(idLength);
        return (path, GetApplicationUserModelId(process, ref idLength, appId) == 0 ? appId.ToString() : null);
    }

    private static string? ReadWindowAppId(nint hwnd)
    {
        Guid iid = typeof(IPropertyStore).GUID;
        if (SHGetPropertyStoreForWindow(hwnd, in iid, out var properties) < 0)
            return null;
        try
        {
            var key = new PropertyKey { Format = new Guid("9f4c2855-9f79-4b39-a8d0-e1d42de1d5f3"), Id = 5 };
            int status = properties.GetValue(in key, out var value);
            try { return status >= 0 && value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : null; }
            finally { PropVariantClear(ref value); }
        }
        finally { Marshal.ReleaseComObject(properties); }
    }

    public void Dispose()
    {
        foreach (nint hook in _hooks.Where(handle => handle != 0))
            UnhookWinEvent(hook);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey { public Guid Format; public uint Id; }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public nint Pointer;
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(in PropertyKey key, out PropVariant value);
    }

    private delegate bool EnumCallback(nint hwnd, nint data);
    private delegate void WinEvent(nint hook, uint type, nint hwnd, int objectId, int childId, uint thread, uint timestamp);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumCallback callback, nint parameter);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(nint hwnd, EnumCallback callback, nint parameter);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint GetShellWindow();
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint hwnd, uint flags);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint hwnd, uint command);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(nint hwnd);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint hwnd, int command);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetWindowTextLengthW(nint hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetWindowTextW(nint hwnd, StringBuilder value, int capacity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetClassNameW(nint hwnd, StringBuilder value, int capacity);
    [DllImport("user32.dll")] private static extern long GetWindowLongPtrW(nint hwnd, int index);
    [DllImport("user32.dll")] private static extern nint SetWinEventHook(uint first, uint last, nint module, WinEvent callback,
        uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(nint hook);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint hwnd, uint attribute, out int value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint hwnd, uint attribute, out Rect value, int size);
    [DllImport("kernel32.dll")] private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool QueryFullProcessImageNameW(SafeProcessHandle process, uint flags, StringBuilder path, ref int length);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetApplicationUserModelId(SafeProcessHandle process, ref int length, StringBuilder id);
    [DllImport("shell32.dll")] private static extern int SHGetPropertyStoreForWindow(nint hwnd, in Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IPropertyStore properties);
    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PropVariant value);
}
