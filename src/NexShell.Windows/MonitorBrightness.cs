using System.Runtime.InteropServices;
using NexShell.Core;

namespace NexShell.Windows;

public sealed record MonitorBrightnessReading(int Percent, Func<int, CancellationToken, Task<bool>> Set);

public static class MonitorBrightness
{
    public static async Task<MonitorBrightnessReading?> Read(Display display, CancellationToken token)
    {
        if (await InternalBrightness.ReadAsync(display.Id, token).ConfigureAwait(false) is { } internalPanel)
            return new(internalPanel.Percent, (value, cancel) => InternalBrightness.WriteAsync(internalPanel, value, cancel));
        return await Task.Run(() => Access<MonitorBrightnessReading>(display, token, (handle, min, current, max) =>
            new((int)Math.Round((current - min) * 100d / (max - min)),
                (value, cancel) => Task.Run(() => Access<object>(display, cancel, (target, lower, _, upper) =>
                    SetMonitorBrightness(target, lower + (uint)Math.Round((upper - lower) * Math.Clamp(value, 0, 100) / 100d))
                        ? new object() : null) is not null, cancel))), token).ConfigureAwait(false);
    }

    private static T? Access<T>(Display display, CancellationToken token, Func<nint, uint, uint, uint, T?> action) where T : class
    {
        token.ThrowIfCancellationRequested();
        if (!NativeWindows.GetDisplays().Any(current => current == display)) return null;
        var area = display.WorkArea;
        var monitor = MonitorFromPoint(new Point { X = area.X + area.Width / 2, Y = area.Y + area.Height / 2 }, 0);
        if (monitor == 0 || !GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out uint count) || count != 1) return null;
        var physical = new PhysicalMonitor[1];
        if (!GetPhysicalMonitorsFromHMONITOR(monitor, count, physical)) return null;
        try
        {
            nint handle = physical[0].Handle;
            if (!GetMonitorCapabilities(handle, out uint capabilities, out _) || (capabilities & 2) == 0 ||
                !GetMonitorBrightness(handle, out uint min, out uint current, out uint max) || max <= min || current < min || current > max)
                return null;
            token.ThrowIfCancellationRequested();
            return action(handle, min, current, max);
        }
        finally { DestroyPhysicalMonitors(count, physical); }
    }

    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PhysicalMonitor
    {
        public nint Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
    }
    [DllImport("user32.dll")] private static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("dxva2.dll")] private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint monitor, out uint count);
    [DllImport("dxva2.dll")] private static extern bool GetPhysicalMonitorsFromHMONITOR(nint monitor, uint count, [Out] PhysicalMonitor[] list);
    [DllImport("dxva2.dll")] private static extern bool DestroyPhysicalMonitors(uint count, [In] PhysicalMonitor[] list);
    [DllImport("dxva2.dll")] private static extern bool GetMonitorCapabilities(nint monitor, out uint capabilities, out uint colorTemperatures);
    [DllImport("dxva2.dll")] private static extern bool GetMonitorBrightness(nint monitor, out uint min, out uint current, out uint max);
    [DllImport("dxva2.dll")] private static extern bool SetMonitorBrightness(nint monitor, uint brightness);
}
