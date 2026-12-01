using System.Runtime.InteropServices;
using NexShell.Core;

namespace NexShell.Windows;

public sealed class SystemPower : IDisposable
{
    private static readonly Guid PowerSource = new("5D3E9A59-E9D5-4B00-A6BD-FF34FF516548");
    private static readonly Guid BatteryPercentage = new("A7AD8041-B45A-4CAE-87A3-EECBB468A9E1");
    private readonly nint _source;
    private readonly nint _percentage;

    public SystemPower(nint window)
    {
        _source = RegisterPowerSettingNotification(window, in PowerSource, 0);
        _percentage = RegisterPowerSettingNotification(window, in BatteryPercentage, 0);
    }

    public static BatteryStatus? Read()
    {
        if (!GetSystemPowerStatus(out var state) || state.BatteryFlag == 255 || (state.BatteryFlag & 128) != 0)
            return null;
        return new(state.BatteryPercent <= 100 ? state.BatteryPercent : null,
            state.AcLineStatus == 255 ? null : state.AcLineStatus != 0,
            (state.BatteryFlag & 8) != 0,
            state.BatteryLifeTime != uint.MaxValue && state.AcLineStatus == 0
                ? TimeSpan.FromSeconds(state.BatteryLifeTime) : null);
    }

    public static bool IsPowerUpdate(int message, nint parameter) => message == 0x0218
        && (long)parameter is 0x000A or 0x8013;

    public void Dispose()
    {
        if (_source != 0) UnregisterPowerSettingNotification(_source);
        if (_percentage != 0) UnregisterPowerSettingNotification(_percentage);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeStatus
    {
        public byte AcLineStatus, BatteryFlag, BatteryPercent, SystemStatus;
        public uint BatteryLifeTime, BatteryFullLifeTime;
    }
    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out NativeStatus state);
    [DllImport("user32.dll")] private static extern nint RegisterPowerSettingNotification(nint window, in Guid setting, uint flags);
    [DllImport("user32.dll")] private static extern bool UnregisterPowerSettingNotification(nint handle);
}
