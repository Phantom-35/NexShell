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
    internal static string Journal => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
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
        if (args is not ["--taskbar-guard", var pid, var token] ||
            !int.TryParse(pid, out int parentId) || !Guid.TryParseExact(token, "N", out _)) return Refused;

        try
        {
            using var parent = Process.GetProcessById(parentId);
            if (parent.SessionId != Process.GetCurrentProcess().SessionId ||
                !string.Equals(parent.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) return Refused;
            using var mutex = new Mutex(false, GuardMutex);
            // A previous guard may still be giving the taskbar back.
            try { if (!mutex.WaitOne(TimeSpan.FromSeconds(5))) return Refused; }
            catch (AbandonedMutexException) { }
            try { return Watch(parent, token); }
            finally { mutex.ReleaseMutex(); }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or
                                   ArgumentException or WaitHandleCannotBeOpenedException or System.ComponentModel.Win32Exception)
        {
            return 3;
        }
    }

    internal const int Refused = 2;
    /// <summary>The user asked for the Windows taskbar through the emergency shortcut or --restore-taskbar.</summary>
    internal const int UserRestored = 6;

    // Holds the replacement until the app ends or asks for the taskbar. Explorer restarts, display changes,
    // lock and standby only make it apply the same state again.
    private static int Watch(Process parent, string token)
    {
        using var stop = EventWaitHandle.OpenExisting(Signal(token, "stop"));
        using var ready = EventWaitHandle.OpenExisting(Signal(token, "ready"));
        using var emergency = new EventWaitHandle(false, EventResetMode.ManualReset, EmergencyStop);
        emergency.Reset();
        if (!RestoreJournal()) return 4;
        ReleaseEndedSessions();
        using var setupGuard = new Mutex(false, "NexShell.Taskbar.SetupGuard");

        var windows = new ExplorerVisibility();
        var hidden = new List<TaskbarIdentity>();
        var bars = new Dictionary<PixelRect, BottomAppBar>();
        bool restoreAutoHideOff = false;
        uint shell = 0;
        long nextReservation = 0, began = NativeWindows.ElapsedMilliseconds;
        int result = 0;
        var frame = new DispatcherFrame();
        var pulse = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(60) };
        using var hotkey = new EmergencyHotkey(() => emergency.Set());
        pulse.Tick += (_, _) =>
        {
            try { Hold(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { result = 3; frame.Continue = false; }
        };
        try
        {
            pulse.Start();
            Hold();
            Dispatcher.PushFrame(frame);
        }
        finally
        {
            pulse.Stop();
            foreach (var bar in bars.Values) bar.Dispose();
            if (!RestoreJournal()) result = 4;
            Dispatcher.CurrentDispatcher.InvokeShutdown();
        }
        return result;

        void Hold()
        {
            if (emergency.WaitOne(0)) { result = UserRestored; frame.Continue = false; return; }
            if (parent.HasExited || stop.WaitOne(0)) { frame.Continue = false; return; }
            if (!windows.AnyVisible() && ready.WaitOne(0) && NativeWindows.ElapsedMilliseconds < nextReservation) return;

            // Explorer is still starting or restarting.
            var surfaces = windows.Snapshot();
            if (surfaces.Length == 0 || WindowsTaskbar.AutoHide is not bool autoHide) return;
            if (shell != surfaces[0].Identity.ProcessId)
            {
                // A new Explorer knows neither the old bars nor the old windows.
                foreach (var bar in bars.Values) bar.Dispose();
                bars.Clear();
                hidden.Clear();
                shell = surfaces[0].Identity.ProcessId;
            }

            var visible = surfaces.Where(item => item.Visible).Select(item => item.Identity).ToArray();
            if (!autoHide || visible.Except(hidden).Any())
            {
                // Every taskbar counts, also one that Explorer hides for a moment. Otherwise nobody would bring it back.
                hidden = hidden.Union(surfaces.Select(item => item.Identity)).TakeLast(16).ToList();
                restoreAutoHideOff |= !autoHide;
                // The way back is on disk before anything changes.
                Checkpoint(hidden.ToArray(), restoreAutoHideOff);
            }
            // Auto-hide makes Windows release the space. Hiding the window alone would leave a gap.
            // The guard starts together with the app. Until the Dock stands, the taskbar stays.
            if (!ready.WaitOne(0) && NativeWindows.ElapsedMilliseconds - began < 5000 && DockSpace.Read((uint)parent.Id).Length == 0) return;
            if (!autoHide && !WindowsTaskbar.SetAutoHide(true)) return;
            bool clear = true;
            foreach (var item in visible) clear &= windows.SetVisibility(item, false);
            Reserve();
            if (!clear) return;
            ready.Set();
            pulse.Interval = TimeSpan.FromMilliseconds(150);
        }

        void Reserve()
        {
            nextReservation = NativeWindows.ElapsedMilliseconds + 600;
            var wanted = DockSpace.Read((uint)parent.Id).Where(item => item.Height is 0 or >= 24 && item.Height <= Math.Max(260, item.Monitor.Height / 4))
                .GroupBy(item => item.Monitor).ToDictionary(group => group.Key, group => group.Max(item => item.Height));
            foreach (var (monitor, bar) in bars.ToArray())
            {
                if (wanted.TryGetValue(monitor, out int height) && height == bar.Height) continue;
                bar.Dispose();
                bars.Remove(monitor);
            }
            foreach (var (monitor, height) in wanted)
            {
                if (height == 0) continue;
                if (bars.TryGetValue(monitor, out var placed)) placed.Keep();
                else if (BottomAppBar.TryRegister(monitor, height) is { } bar) bars.Add(monitor, bar);
            }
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
            if (file.Attributes.HasFlag(FileAttributes.ReparsePoint) || !SafeDirectory(file.Directory!)) return false;
            string text = file.Length > 8192 ? "" : File.ReadAllText(path);
            if (ReadRecord(text) is not { } record) return RestoreWithoutRecord(path, text);
            var targets = record.Windows;
            var windows = new ExplorerVisibility();
            if (record.RestoreAutoHideOff && WindowsTaskbar.AutoHide == true) _ = WindowsTaskbar.SetAutoHide(false);
            // A request to hide may still wait in a busy Explorer, so the result has to hold twice in a row.
            for (int attempt = 0, steady = 0; attempt < 14; attempt++)
            {
                bool restored = true;
                foreach (var item in targets) restored &= TaskbarLease.RestoreWindow(windows, item.ToIdentity());
                steady = restored && (!record.RestoreAutoHideOff || WindowsTaskbar.AutoHide == false) ? steady + 1 : 0;
                if (steady >= 3)
                {
                    File.Delete(path);
                    return true;
                }
                Thread.Sleep(100);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning("NexShell taskbar recovery unavailable ({0:X8})", ex.HResult);
        }
        return false;
    }

    private static RecoveryRecord? ReadRecord(string text)
    {
        try
        {
            using var json = JsonDocument.Parse(text);
            var record = json.RootElement.ValueKind == JsonValueKind.Array
                ? new RecoveryRecord(json.RootElement.Deserialize<JournalWindow[]>() ?? [], false)
                : json.RootElement.Deserialize<RecoveryRecord>();
            return record?.Windows is { Length: > 0 and <= 16 } targets &&
                targets.All(item => item is not null && item.Handle != 0 && item.Pid != 0 && item.Started > 0) ? record : null;
        }
        catch (JsonException) { return null; }
    }

    // The record is damaged, for example after a power cut. It cannot say which taskbars were hidden, so all of them
    // come back. Only then it goes aside. Otherwise it would block the replacement for good.
    private static bool RestoreWithoutRecord(string path, string text)
    {
        var windows = new ExplorerVisibility();
        bool found = false;
        for (int attempt = 0, steady = 0; attempt < 14; attempt++)
        {
            var bars = windows.Snapshot();
            // Windows itself only slides an auto-hidden taskbar away. A hidden one was the replacement, and with it the auto-hide.
            found |= bars.Any(item => !item.Visible);
            bool release = text.Contains("\"RestoreAutoHideOff\":true", StringComparison.Ordinal) ||
                found && !text.Contains("\"RestoreAutoHideOff\":false", StringComparison.Ordinal);
            if (release && WindowsTaskbar.AutoHide == true) _ = WindowsTaskbar.SetAutoHide(false);
            bool restored = bars.Length > 0;
            foreach (var item in bars) restored &= TaskbarLease.RestoreWindow(windows, item.Identity);
            steady = restored && (!release || WindowsTaskbar.AutoHide == false) ? steady + 1 : 0;
            if (steady >= 3)
            {
                File.Move(path, path + ".broken", overwrite: true);
                return true;
            }
            Thread.Sleep(100);
        }
        return false;
    }

    // Sign-out can end the guard before the taskbar is back. The next sign-in has another number, and the auto-hide
    // of the old one would look like the choice of the user from then on.
    private static void ReleaseEndedSessions()
    {
        try
        {
            var folder = new DirectoryInfo(Path.GetDirectoryName(Journal)!);
            if (!folder.Exists || !SafeDirectory(folder)) return;
            var running = Process.GetProcesses().Select(process => { using (process) return process.SessionId; }).ToHashSet();
            foreach (var file in folder.EnumerateFiles("taskbar-*.json").Take(16))
            {
                if (!int.TryParse(Path.GetFileNameWithoutExtension(file.Name)[8..], out int session) || running.Contains(session) ||
                    file.Length is <= 0 or > 8192 || file.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
                if (ReadRecord(File.ReadAllText(file.FullName)) is not { } record)
                {
                    file.MoveTo(file.FullName + ".broken", overwrite: true);
                    continue;
                }
                if (record.RestoreAutoHideOff && WindowsTaskbar.AutoHide != false && !WindowsTaskbar.SetAutoHide(false)) continue;
                file.Delete();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceWarning("NexShell old taskbar state unavailable ({0:X8})", ex.HResult);
        }
    }

    private static bool SafeDirectory(DirectoryInfo directory) =>
        !directory.Attributes.HasFlag(FileAttributes.ReparsePoint) &&
        directory.Parent is { } parent && !parent.Attributes.HasFlag(FileAttributes.ReparsePoint);

    private sealed class ExplorerVisibility : ITaskbarVisibility
    {
        /// <summary>Cheap check for the pulse. It does not open any process.</summary>
        public bool AnyVisible()
        {
            foreach (var type in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
                for (nint window = FindWindowExW(0, 0, type, null); window != 0; window = FindWindowExW(0, window, type, null))
                    if (IsWindowVisible(window)) return true;
            return false;
        }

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
                if (IsTray(window) && Identify(window) is { } identity && identity.ProcessId == shellProcess)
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

    private sealed class EmergencyHotkey : IDisposable
    {
        private readonly HwndSource _source;
        private readonly bool _registered;

        public EmergencyHotkey(Action pressed)
        {
            _source = new HwndSource(new HwndSourceParameters("NexShell taskbar recovery") { ParentWindow = -3 });
            _source.AddHook((nint _, int message, nint id, nint _, ref bool handled) =>
            {
                if (message == 0x0312 && id == 1) { handled = true; pressed(); }
                return 0;
            });
            _registered = RegisterHotKey(_source.Handle, 1, 0x4007, 0x7B); // Ctrl+Alt+Shift+F12
        }

        public void Dispose()
        {
            if (_registered) _ = UnregisterHotKey(_source.Handle, 1);
            _source.Dispose();
        }
    }

    // Reserves the work area below maximized windows. The visible Dock belongs to the app.
    private sealed class BottomAppBar : IDisposable
    {
        private readonly HwndSource _source;
        private readonly PixelRect _monitor;
        private readonly uint _callback = RegisterWindowMessageW("NexShell.Taskbar.AppBar");
        private bool _registered;
        private bool _moved;

        private BottomAppBar(PixelRect monitor, int height)
        {
            (_monitor, Height) = (monitor, height);
            _source = new HwndSource(new HwndSourceParameters("NexShell AppBar")
            {
                PositionX = monitor.X + 1, PositionY = monitor.Y + 1, Width = 2, Height = 2, WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x08000080
            });
            _source.AddHook(Message);
        }

        public int Height { get; }

        public static BottomAppBar? TryRegister(PixelRect monitor, int height)
        {
            var bar = new BottomAppBar(monitor, height);
            var data = bar.Info();
            data.Callback = bar._callback;
            bar._registered = data.Callback != 0 && SHAppBarMessage(0, ref data) != 0;
            if (bar._registered && bar.Place()) return bar;
            bar.Dispose();
            return null;
        }

        /// <summary>Asks again after another bar or the display changed.</summary>
        public void Keep()
        {
            if (!_moved) return;
            _moved = !Place();
        }

        private bool Place()
        {
            var data = Info();
            data.Edge = 3;
            data.Left = _monitor.X;
            data.Top = _monitor.Y;
            data.Right = _monitor.X + _monitor.Width;
            data.Bottom = _monitor.Y + _monitor.Height;
            _ = SHAppBarMessage(2, ref data);
            // The Windows taskbar still holds the edge for a moment after auto-hide was set.
            if (data.Bottom != _monitor.Y + _monitor.Height || data.Bottom - data.Top < Height || data.Right <= data.Left) return false;
            data.Top = TaskbarIntegration.ReserveBottom(new(data.Left, data.Top, data.Right - data.Left, data.Bottom - data.Top), Height).Y;
            if (SHAppBarMessage(3, ref data) == 0 || data.Bottom - data.Top != Height) return false;
            try { NativeWindows.SetBounds(_source.Handle, new(data.Left, data.Top, data.Right - data.Left, Height)); }
            catch (System.ComponentModel.Win32Exception) { return false; }
            return true;
        }

        private nint Message(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
        {
            if (message == _callback && wparam == 1) _moved = true; // ABN_POSCHANGED
            return 0;
        }
        private AppBarData Info() => new() { Size = (uint)Marshal.SizeOf<AppBarData>(), Window = _source.Handle };
        public void Dispose()
        {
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
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowVisitor visitor, nint parameter);
    [DllImport("user32.dll")] private static extern nint GetShellWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindowExW(nint parent, nint after, string className, string? title);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint window, int command);
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(nint window, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(nint window, StringBuilder name, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessageW(string message);
    [DllImport("shell32.dll")] private static extern nuint SHAppBarMessage(uint message, ref AppBarData data);
}
