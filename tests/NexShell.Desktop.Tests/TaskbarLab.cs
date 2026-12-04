#if NEXSHELL_TASKBAR_LAB
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows.Interop;
using NexShell.Core;
using NexShell.Windows;

internal static class TaskbarLab
{
    private const string StopName = @"Local\NexShell.TaskbarLab.Restore";
    private const string OwnerName = @"Local\NexShell.TaskbarLab.Operator";
    private static string Journal => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NexShell-TaskbarLab", $"restore-{Process.GetCurrentProcess().SessionId}.json");
    private sealed record JournalWindow(long Handle, uint Pid, long Started)
    {
        public TaskbarIdentity Identity => new((nint)Handle, Pid, Started);
    }

    public static int Run(string[] args)
    {
        if (args is ["--taskbar-lab-restore"])
        {
            if (EventWaitHandle.TryOpenExisting(StopName, out var signal))
                using (signal) return signal.Set() ? 0 : 1;
            using var owner = new Mutex(true, OwnerName, out bool newOwner);
            if (!newOwner) return 2;
            try { return RestoreJournal() ? 0 : 3; }
            finally { owner.ReleaseMutex(); }
        }
        if (args is not ["--taskbar-lab-guard", var pid] || !int.TryParse(pid, out int parentId))
            return 2;

        using var parent = Process.GetProcessById(parentId);
        if (parent.SessionId != Process.GetCurrentProcess().SessionId ||
            !string.Equals(parent.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
            return 2;
        using var stop = new EventWaitHandle(false, EventResetMode.ManualReset, StopName, out bool created);
        if (!created) return 2;

        var display = NativeWindows.GetDisplays().SingleOrDefault();
        if (display is null) return 2;
        var visibility = new ExplorerVisibility();
        var lease = new TaskbarLease(visibility);
        var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        var frames = new System.Windows.Threading.DispatcherFrame();
        var heartbeat = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        var deadline = Stopwatch.StartNew();
        heartbeat.Tick += (_, _) =>
        {
            if (parent.HasExited || stop.WaitOne(0) || deadline.Elapsed >= TimeSpan.FromSeconds(60) ||
                !lease.StillOwned() || NativeWindows.GetDisplays() is not [{ } current] || current.Id != display.Id)
                frames.Continue = false;
        };
        int result = 2;
        try
        {
            if (lease.TryAcquire(() => BottomAppBar.TryRegister(display.WorkArea, 74), Checkpoint))
            {
                Console.WriteLine("Taskbar lab active. Press Enter in the parent console or use --taskbar-lab-restore.");
                heartbeat.Start();
                System.Windows.Threading.Dispatcher.PushFrame(frames);
                result = 0;
            }
        }
        finally
        {
            heartbeat.Stop();
            try { result = Recover(lease, result); }
            finally { dispatcher.InvokeShutdown(); }
        }
        return result;
    }

    private static int Recover(TaskbarLease lease, int result)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            if (lease.Restore())
            {
                if (File.Exists(Journal)) File.Delete(Journal);
                return result;
            }
            Thread.Sleep(125);
        }
        Console.Error.WriteLine("CRITICAL: taskbar restoration was not confirmed.");
        return 3;
    }

    internal static int Start()
    {
        using var owner = new Mutex(true, OwnerName, out bool newOwner);
        if (!newOwner) return 2;
        try { return StartGuard(); }
        finally { owner.ReleaseMutex(); }
    }

    private static int StartGuard()
    {
        if (EventWaitHandle.TryOpenExisting(StopName, out var existing)) { existing.Dispose(); return 2; }
        if (!RestoreJournal()) return 3;
        using var guard = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--taskbar-lab-guard {Environment.ProcessId}")
            { UseShellExecute = false })!;
        Console.WriteLine("Isolated taskbar test, maximum 60 seconds. Press Enter to restore the shell.");
        _ = Task.Run(() =>
        {
            Console.ReadLine();
            if (EventWaitHandle.TryOpenExisting(StopName, out var stop)) using (stop) _ = stop.Set();
        });
        guard.WaitForExit();
        if (!RestoreJournal()) return 3;
        return guard.ExitCode;
    }

    private static void Checkpoint(TaskbarIdentity[] targets)
    {
        string path = Journal;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + ".tmp";
        var records = targets.Select(item => new JournalWindow(item.Window, item.ProcessId, item.ProcessStart)).ToArray();
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, records);
            stream.Flush(flushToDisk: true);
        }
        File.Move(temporary, path, overwrite: true);
    }

    private static bool RestoreJournal()
    {
        string path = Journal;
        if (!File.Exists(path)) return true;
        try
        {
            if (new FileInfo(path).Length is <= 0 or > 8192) return false;
            var targets = JsonSerializer.Deserialize<JournalWindow[]>(File.ReadAllText(path));
            if (targets is not { Length: > 0 and <= 16 } ||
                targets.Any(item => item is null || item.Handle == 0 || item.Pid == 0 || item.Started <= 0)) return false;
            var windows = new ExplorerVisibility();
            for (int attempt = 0; attempt < 20; attempt++)
            {
                if (targets.All(item => TaskbarLease.RestoreWindow(windows, item.Identity)))
                {
                    File.Delete(path);
                    return true;
                }
                Thread.Sleep(125);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Console.Error.WriteLine("The recovery journal could not be restored.");
        }
        return false;
    }

    private sealed class ExplorerVisibility : ITaskbarVisibility
    {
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
            return shellProcess == target.ProcessId && Identify(target.Window) == target && IsTray(target.Window)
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
        private readonly uint _callback = RegisterWindowMessageW("NexShell.TaskbarLab.AppBar");

        private BottomAppBar()
        {
            _source = new HwndSource(new HwndSourceParameters("NexShell QA AppBar")
            {
                Width = 2, Height = 2, WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x08000080
            });
        }

        public static BottomAppBar? TryRegister(PixelRect area, int height)
        {
            var bar = new BottomAppBar();
            var monitor = NativeWindows.MonitorBounds(bar._source.Handle);
            if (monitor.Width <= 0 || area.X < monitor.X || area.Y < monitor.Y ||
                area.X + area.Width > monitor.X + monitor.Width || area.Y + area.Height > monitor.Y + monitor.Height)
            {
                bar.Dispose();
                return null;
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
            if (data.Bottom - data.Top < height || data.Right <= data.Left) { bar.Dispose(); return null; }
            var slot = TaskbarIntegration.ReserveBottom(new(data.Left, data.Top, data.Right - data.Left, data.Bottom - data.Top), height);
            data.Top = slot.Y;
            if (SHAppBarMessage(3, ref data) == 0) { bar.Dispose(); return null; }
            try { NativeWindows.SetBounds(bar._source.Handle, new(data.Left, data.Top, data.Right - data.Left, data.Bottom - data.Top)); }
            catch (System.ComponentModel.Win32Exception) { bar.Dispose(); return null; }
            return bar;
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
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint window, int command);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(nint window, StringBuilder name, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessageW(string message);
    [DllImport("shell32.dll")] private static extern nuint SHAppBarMessage(uint message, ref AppBarData data);
}
#endif
