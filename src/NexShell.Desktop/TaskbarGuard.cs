using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows.Interop;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

// Independent companion mode. The normal app owns the visible Dock.
internal static class TaskbarGuard
{
    internal const string EmergencyStop = @"Local\NexShell.Taskbar.Stop";
    private const string GuardMutex = @"Local\NexShell.Taskbar.Guard";
    private static string Journal => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NexShell", "Recovery", $"taskbar-{Process.GetCurrentProcess().SessionId}.json");

    private sealed record JournalWindow(long Handle, uint Pid, long Started)
    {
        public TaskbarIdentity ToIdentity() => new((nint)Handle, Pid, Started);
    }
    private sealed record RecoveryRecord(JournalWindow[] Windows, bool RestoreAutoHideOff);

    internal static string Signal(string token, string purpose) => $@"Local\NexShell.Taskbar.{token}.{purpose}";

    internal static int Run(string[] args)
    {
        if (args is ["--restore-taskbar"]) return RestoreManually() ? 0 : 1;
        if (args is not ["--taskbar-guard", var pid, var token, var hwnd, var pixels] ||
            !int.TryParse(pid, out int parentId) || !Guid.TryParseExact(token, "N", out _) ||
            !long.TryParse(hwnd, out long dockHandle) || !int.TryParse(pixels, out int height) || height != 0 && (height is < 24 or > 240))
            return 2;

        try
        {
            using var parent = Process.GetProcessById(parentId);
            if (parent.SessionId != Process.GetCurrentProcess().SessionId ||
                !string.Equals(parent.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase) ||
                GetWindowThreadProcessId((nint)dockHandle, out uint windowPid) == 0 || windowPid != parentId)
                return 2;
            using var mutex = new Mutex(true, GuardMutex, out bool created);
            if (!created) return 2;
            try { return Watch(parent, token, (nint)dockHandle, height); }
            finally { mutex.ReleaseMutex(); }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or
                                   ArgumentException or WaitHandleCannotBeOpenedException or System.ComponentModel.Win32Exception)
        {
            return 3;
        }
    }

    private static int Watch(Process parent, string token, nint dock, int height)
    {
        using var stop = EventWaitHandle.OpenExisting(Signal(token, "stop"));
        using var ready = EventWaitHandle.OpenExisting(Signal(token, "ready"));
        using var keep = EventWaitHandle.OpenExisting(Signal(token, "keep"));
        using var emergency = new EventWaitHandle(false, EventResetMode.ManualReset, EmergencyStop, out bool fresh);
        if (!fresh || stop.WaitOne(0) || !RestoreJournal()) return 2;
        using var setupGuard = new Mutex(false, "NexShell.Taskbar.SetupGuard");

        PixelRect monitor = NativeWindows.MonitorBounds(dock);
        var screens = NativeWindows.GetDisplays();
        var original = FindDisplay();
        var targets = new ExplorerVisibility(monitor);
        if (original is null || monitor.Height == 0 || !IsWindowVisible(dock)) return 2;
        var snapshots = targets.Snapshot();
        if (snapshots.Length == 0 || WindowsTaskbar.AutoHide is not bool originalAutoHide) return 5;
        var trayWindows = snapshots.Select(item => item.Identity).ToHashSet();
        bool needsAutoHide = !TaskbarIntegration.CanReserveBottom(monitor, original.WorkArea, height);
        if (needsAutoHide && (originalAutoHide || !snapshots.Any(item => item.Visible &&
            targets.OwnsBottomReservation(item.Identity, monitor, original.WorkArea)))) return 5;

        var dispatcher = Dispatcher.CurrentDispatcher;
        var frame = new DispatcherFrame();
        var pulse = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
        var lease = new TaskbarLease(targets);
        BottomAppBar? bar = null;
        long expires = NativeWindows.ElapsedMilliseconds + 25000;
        long? mismatchSince = null;
        bool rehideUsed = false;
        using var signals = new DesktopSignals();
        signals.SessionLocked += End;
        signals.Suspending += End;
        int result = 2;
        pulse.Tick += (_, _) => Review();
        void Review()
        {
            var current = FindDisplay();
            if (parent.HasExited || stop.WaitOne(0) || emergency.WaitOne(0) ||
                !keep.WaitOne(0) && NativeWindows.ElapsedMilliseconds >= expires ||
                NativeWindows.MonitorBounds(dock) != monitor || current is null || current.Id != original.Id ||
                WindowsTaskbar.AutoHide != (originalAutoHide || needsAutoHide))
            {
                frame.Continue = false;
                return;
            }
            var surfaces = targets.Snapshot();
            if (!trayWindows.SetEquals(surfaces.Select(item => item.Identity)))
            {
                frame.Continue = false;
                return;
            }
            var revealed = surfaces.Where(item => item.Visible && !targets.IsAtRevealEdge(item.Identity, monitor)).ToArray();
            bool reservationGood = current.WorkArea.Y + current.WorkArea.Height == bar?.Top;
            if (revealed.Length == 0 && reservationGood) { mismatchSince = null; return; }
            long now = NativeWindows.ElapsedMilliseconds;
            mismatchSince ??= now;
            // Shell positioning and auto-hide animations can briefly disagree.
            bool canRehide = !rehideUsed && revealed.Length > 0 &&
                revealed.All(item => !NativeWindows.BelongsToWindow(NativeWindows.ForegroundWindow, item.Identity.Window));
            var response = TaskbarIntegration.ReviewMismatch(now - mismatchSince.Value, reservationGood, canRehide);
            if (response == TaskbarResponse.RehideOnce)
            {
                rehideUsed = true;
                foreach (var item in revealed)
                    if (!targets.SetVisibility(item.Identity, false)) { frame.Continue = false; return; }
                mismatchSince = null;
                return;
            }
            if (response == TaskbarResponse.Restore) frame.Continue = false;
        }

        try
        {
            if (needsAutoHide)
            {
                Checkpoint(snapshots.Where(item => item.Visible).Select(item => item.Identity).ToArray(), restoreAutoHideOff: true);
                if (!WindowsTaskbar.SetAutoHide(true)) return 5;
                for (int attempt = 0; attempt < 30 && !Stopping(); attempt++)
                {
                    if (WindowsTaskbar.AutoHide == true && FindDisplay() is { } offered &&
                        TaskbarIntegration.CanReserveBottom(monitor, offered.WorkArea, height)) break;
                    Thread.Sleep(40);
                }
                if (Stopping() || WindowsTaskbar.AutoHide != true || FindDisplay() is not { } available ||
                    !TaskbarIntegration.CanReserveBottom(monitor, available.WorkArea, height)) return 5;
            }
            if (!Stopping() && lease.TryAcquire(() => bar = BottomAppBar.TryRegister(monitor, height),
                changed => Checkpoint(snapshots.Where(item => item.Visible).Select(item => item.Identity)
                    .Concat(changed).Distinct().ToArray(), needsAutoHide), allowAlreadyHidden: true))
            {
                for (int attempt = 0; attempt < 12 && !stop.WaitOne(0); attempt++)
                {
                    if (FindDisplay() is { } placed && placed.WorkArea.Y + placed.WorkArea.Height == bar!.Top &&
                        StillReplaced())
                    {
                        expires = NativeWindows.ElapsedMilliseconds + 25000;
                        bar.PositionChanged += () => dispatcher.BeginInvoke(DispatcherPriority.Background, Review);
                        ready.Set();
                        pulse.Start();
                        Dispatcher.PushFrame(frame);
                        result = 0;
                        break;
                    }
                    Thread.Sleep(40);
                }
            }
        }
        finally
        {
            pulse.Stop();
            try
            {
                _ = lease.Restore();
                if (!RestoreJournal()) result = 4;
                else if (bar is not null)
                {
                    for (int attempt = 0; attempt < 12; attempt++)
                    {
                        if (FindDisplay()?.WorkArea == original.WorkArea) break;
                        if (attempt == 11) result = 4;
                        else Thread.Sleep(40);
                    }
                }
            }
            finally { dispatcher.InvokeShutdown(); }
        }
        return result;

        Display? FindDisplay()
        {
            var current = NativeWindows.GetDisplays();
            if (!screens.Select(item => item.Id).SequenceEqual(current.Select(item => item.Id))) return null;
            return current.FirstOrDefault(item =>
                item.WorkArea.X >= monitor.X && item.WorkArea.Y >= monitor.Y &&
                item.WorkArea.X + item.WorkArea.Width <= monitor.X + monitor.Width &&
                item.WorkArea.Y + item.WorkArea.Height <= monitor.Y + monitor.Height);
        }
        void End() => dispatcher.BeginInvoke(() => frame.Continue = false);
        bool Stopping() => parent.HasExited || stop.WaitOne(0) || emergency.WaitOne(0);

        bool StillReplaced()
        {
            var current = targets.Snapshot();
            return trayWindows.SetEquals(current.Select(item => item.Identity)) &&
                current.All(item => !item.Visible || (originalAutoHide || needsAutoHide) && targets.IsAtRevealEdge(item.Identity, monitor));
        }
    }

    internal static bool RestoreManually()
    {
        if (EventWaitHandle.TryOpenExisting(EmergencyStop, out var signal))
        {
            using (signal) signal.Set();
        }
        using var mutex = new Mutex(false, GuardMutex);
        bool acquired;
        try { acquired = mutex.WaitOne(TimeSpan.FromSeconds(4)); }
        catch (AbandonedMutexException) { acquired = true; }
        if (!acquired) return false;
        try { return RestoreJournal(); }
        finally { mutex.ReleaseMutex(); }
    }

    private static void Checkpoint(TaskbarIdentity[] targets, bool restoreAutoHideOff)
    {
        var path = Journal;
        var directory = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!SafeDirectory(directory)) throw new IOException("Recovery directory is redirected.");
        string temporary = path + ".tmp";
        var records = targets.Select(item => new JournalWindow(item.Window, item.ProcessId, item.ProcessStart)).ToArray();
        temporary += "-" + Guid.NewGuid().ToString("N");
        using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, new RecoveryRecord(records, restoreAutoHideOff));
            stream.Flush(flushToDisk: true);
        }
        File.Move(temporary, path, overwrite: true);
    }

    private static bool RestoreJournal()
    {
        string path = Journal;
        try
        {
            if (!File.Exists(path)) return true;
            var file = new FileInfo(path);
            if (file.Length is <= 0 or > 8192 || file.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                !SafeDirectory(file.Directory!)) return false;
            using var json = JsonDocument.Parse(File.ReadAllText(path));
            var record = json.RootElement.ValueKind == JsonValueKind.Array
                ? new RecoveryRecord(json.RootElement.Deserialize<JournalWindow[]>() ?? [], false)
                : json.RootElement.Deserialize<RecoveryRecord>();
            if (record?.Windows is not { Length: > 0 and <= 16 } targets ||
                targets.Any(item => item is null || item.Handle == 0 || item.Pid == 0 || item.Started <= 0)) return false;
            var windows = new ExplorerVisibility();
            if (record.RestoreAutoHideOff && WindowsTaskbar.AutoHide == true) _ = WindowsTaskbar.SetAutoHide(false);
            for (int attempt = 0; attempt < 10; attempt++)
            {
                bool restored = true;
                foreach (var item in targets) restored &= TaskbarLease.RestoreWindow(windows, item.ToIdentity());
                if (restored && (!record.RestoreAutoHideOff || WindowsTaskbar.AutoHide == false))
                {
                    File.Delete(path);
                    return true;
                }
                Thread.Sleep(100);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            System.Diagnostics.Trace.TraceWarning("NexShell taskbar recovery unavailable ({0:X8})", ex.HResult);
        }
        return false;
    }

    private static bool SafeDirectory(DirectoryInfo directory) =>
        !directory.Attributes.HasFlag(FileAttributes.ReparsePoint) &&
        directory.Parent is { } parent && !parent.Attributes.HasFlag(FileAttributes.ReparsePoint);

    private sealed class ExplorerVisibility(PixelRect? monitor = null) : ITaskbarVisibility
    {
        public bool OwnsBottomReservation(TaskbarIdentity target, PixelRect bounds, PixelRect work) =>
            GetWindowRect(target.Window, out var rect) && rect.Top == work.Y + work.Height &&
            rect.Bottom >= bounds.Y + bounds.Height && rect.Right - rect.Left >= bounds.Width / 2;
        public bool IsAtRevealEdge(TaskbarIdentity target, PixelRect bounds) =>
            GetWindowRect(target.Window, out var rect) && rect.Top >= bounds.Y + bounds.Height - 2 &&
            rect.Bottom > bounds.Y + bounds.Height;

        private static bool IsTray(nint hwnd)
        {
            var name = new StringBuilder(48);
            return GetClassNameW(hwnd, name, name.Capacity) != 0 &&
                name.ToString() is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
        }

        public TaskbarSurface[] Snapshot()
        {
            GetWindowThreadProcessId(GetShellWindow(), out uint shellProcess);
            if (shellProcess == 0) return [];
            var targets = new List<TaskbarSurface>();
            _ = EnumWindows((window, _) =>
            {
                if (IsTray(window) && Identify(window) is { } identity && identity.ProcessId == shellProcess && (monitor is null || NativeWindows.MonitorBounds(window) == monitor))
                    targets.Add(new(identity, IsWindowVisible(window)));
                return true;
            }, 0);
            return targets.ToArray();
        }

        public bool? CurrentVisibility(TaskbarIdentity target)
        {
            GetWindowThreadProcessId(GetShellWindow(), out uint shellProcess);
            return (shellProcess == 0 || shellProcess == target.ProcessId) && Identify(target.Window) == target && IsTray(target.Window)
                ? IsWindowVisible(target.Window) : null;
        }

        public bool SetVisibility(TaskbarIdentity target, bool visible)
        {
            if (CurrentVisibility(target) is null || !ShowWindowAsync(target.Window, visible ? 4 : 0)) return false;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                if (CurrentVisibility(target) == visible) return true;
                Thread.Sleep(20);
            }
            return false;
        }

        private static TaskbarIdentity? Identify(nint hwnd)
        {
            if (GetWindowThreadProcessId(hwnd, out uint pid) == 0 || pid == 0) return null;
            try
            {
                using var process = Process.GetProcessById((int)pid);
                if (!process.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase)) return null;
                return new(hwnd, pid, process.StartTime.ToUniversalTime().Ticks);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or ArgumentException)
            {
                return null;
            }
        }
    }

    private sealed class BottomAppBar : IDisposable
    {
        private readonly HwndSource _source;
        private bool _registered;
        private bool _emergencyHotkey;
        private readonly uint _callback = RegisterWindowMessageW("NexShell.Taskbar.AppBar");

        private BottomAppBar(PixelRect monitor)
        {
            _source = new HwndSource(new HwndSourceParameters("NexShell AppBar")
            {
                PositionX = monitor.X + 1, PositionY = monitor.Y + 1, Width = 2, Height = 2, WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x08000080
            });
            _source.AddHook(Message);
            _emergencyHotkey = RegisterHotKey(_source.Handle, 1, 0x4007, 0x7B); // Ctrl+Alt+Shift+F12
        }

        public static BottomAppBar? TryRegister(PixelRect monitor, int height)
        {
            var bar = new BottomAppBar(monitor);
            if (height == 0)
            {
                bar.Top = monitor.Y + monitor.Height;
                return bar;
            }
            var data = bar.Info();
            data.Callback = bar._callback;
            const uint register = 0;
            if (data.Callback == 0 || SHAppBarMessage(register, ref data) == 0) { bar.Dispose(); return null; }
            bar._registered = true;
            data.Edge = 3;
            data.Left = monitor.X;
            data.Top = monitor.Y;
            data.Right = monitor.X + monitor.Width;
            data.Bottom = monitor.Y + monitor.Height;
            _ = SHAppBarMessage(2, ref data);
            if (data.Bottom != monitor.Y + monitor.Height) { bar.Dispose(); return null; }
            if (data.Bottom - data.Top < height || data.Right <= data.Left) { bar.Dispose(); return null; }
            var slot = TaskbarIntegration.ReserveBottom(new(data.Left, data.Top, data.Right - data.Left, data.Bottom - data.Top), height);
            data.Top = slot.Y;
            if (SHAppBarMessage(3, ref data) == 0 || data.Bottom != monitor.Y + monitor.Height || data.Bottom - data.Top != height) { bar.Dispose(); return null; }
            try { NativeWindows.SetBounds(bar._source.Handle, new(data.Left, data.Top, data.Right - data.Left, data.Bottom - data.Top)); }
            catch (System.ComponentModel.Win32Exception) { bar.Dispose(); return null; }
            bar.Top = data.Top;
            return bar;
        }

        public int Top { get; private set; }
        public event Action? PositionChanged;
        private nint Message(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
        {
            if (message == _callback && wparam == 1) PositionChanged?.Invoke(); // ABN_POSCHANGED
            if (message == 0x0312 && wparam == 1 && EventWaitHandle.TryOpenExisting(EmergencyStop, out var stop))
            {
                using (stop) stop.Set();
                handled = true;
            }
            return 0;
        }
        private AppBarData Info() => new() { Size = (uint)Marshal.SizeOf<AppBarData>(), Window = _source.Handle };
        public void Dispose()
        {
            PositionChanged = null;
            if (_emergencyHotkey) { _ = UnregisterHotKey(_source.Handle, 1); _emergencyHotkey = false; }
            if (_registered)
            {
                var data = Info();
                _ = SHAppBarMessage(1, ref data);
                _registered = false;
            }
            _source.Dispose();
        }
    }

    [StructLayout(LayoutKind.Sequential)] private struct AppBarData
    {
        public uint Size;
        public nint Window;
        public uint Callback, Edge;
        public int Left, Top, Right, Bottom;
        public nint Parameter;
    }
    private delegate bool WindowVisitor(nint window, nint parameter);
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowVisitor visitor, nint parameter);
    [DllImport("user32.dll")] private static extern nint GetShellWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out NativeRect rect);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint window, int command);
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(nint window, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(nint window, StringBuilder name, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessageW(string message);
    [DllImport("shell32.dll")] private static extern nuint SHAppBarMessage(uint message, ref AppBarData data);
}
