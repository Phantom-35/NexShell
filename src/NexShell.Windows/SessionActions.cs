using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace NexShell.Windows;

public enum SessionAction { Lock, SignOut, Sleep, Hibernate, ShutDown, Restart }

public static class SessionActions
{
    public static string DisplayName
    {
        get
        {
            var name = new StringBuilder(512);
            int length = name.Capacity;
            return GetUserNameExW(3, name, ref length) && name.Length > 0 ? name.ToString() : Environment.UserName;
        }
    }

    public static bool Available(SessionAction action) => action switch
    {
        SessionAction.Lock or SessionAction.SignOut => true,
        SessionAction.Sleep => GetPwrCapabilities(out var caps) && (caps.S1 || caps.S2 || caps.S3 || caps.LowPowerIdle),
        SessionAction.Hibernate => GetPwrCapabilities(out var caps) && caps.S4 && caps.HiberFilePresent && caps.HiberFileType == 2,
        SessionAction.ShutDown or SessionAction.Restart => true,
        _ => false
    };

    public static bool Execute(SessionAction action)
    {
        if (!Available(action)) return false;
        return action switch
        {
            SessionAction.Lock => LockWorkStation(),
            SessionAction.SignOut => ExitWindowsEx(0, PlannedApplication),
            SessionAction.Sleep => WithShutdownPrivilege(() => SetSuspendState(0, 0, 0) != 0),
            SessionAction.Hibernate => WithShutdownPrivilege(() => SetSuspendState(1, 0, 0) != 0),
            SessionAction.ShutDown => WithShutdownPrivilege(() => ExitWindowsEx(0x00000008, PlannedApplication)),
            SessionAction.Restart => WithShutdownPrivilege(() => ExitWindowsEx(0x00000002, PlannedApplication)),
            _ => false
        };
    }

    private const uint PlannedApplication = 0x80040000;
    private const uint TokenQueryAndAdjust = 0x0028;

    private static bool WithShutdownPrivilege(Func<bool> action)
    {
        if (!LookupPrivilegeValueW(null, "SeShutdownPrivilege", out var id) ||
            !OpenProcessToken(GetCurrentProcess(), TokenQueryAndAdjust, out var token))
            return false;
        using (token)
        {
            var requested = new TokenPrivileges(1, id, 2);
            if (!AdjustAndRead(token, false, ref requested, Marshal.SizeOf<TokenPrivileges>(), out var old, out _) ||
                Marshal.GetLastPInvokeError() != 0)
                return false;
            try { return action(); }
            finally { _ = Adjust(token, false, ref old, 0, 0, 0); }
        }
    }

    // SYSTEM_POWER_CAPABILITIES includes 24 bytes of battery scales and fixed-width
    // SYSTEM_POWER_STATE fields. These offsets are the BOOLEAN members in winnt.h.
    [StructLayout(LayoutKind.Explicit, Size = 76)]
    private struct PowerCapabilities
    {
        [FieldOffset(3)] [MarshalAs(UnmanagedType.U1)] public bool S1;
        [FieldOffset(4)] [MarshalAs(UnmanagedType.U1)] public bool S2;
        [FieldOffset(5)] [MarshalAs(UnmanagedType.U1)] public bool S3;
        [FieldOffset(6)] [MarshalAs(UnmanagedType.U1)] public bool S4;
        [FieldOffset(8)] [MarshalAs(UnmanagedType.U1)] public bool HiberFilePresent;
        [FieldOffset(20)] [MarshalAs(UnmanagedType.U1)] public bool LowPowerIdle;
        [FieldOffset(22)] public byte HiberFileType;
    }

    [StructLayout(LayoutKind.Sequential)] private readonly record struct Luid(uint Low, int High);
    [StructLayout(LayoutKind.Sequential)] private readonly record struct TokenPrivileges(uint Count, Luid Id, uint Attributes);

    [DllImport("secur32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool GetUserNameExW(int format, StringBuilder name, ref int length);
    [DllImport("powrprof.dll")] [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool GetPwrCapabilities(out PowerCapabilities capabilities);
    [DllImport("powrprof.dll")] private static extern byte SetSuspendState(byte hibernate, byte force, byte disableWakeEvents);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool LockWorkStation();
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ExitWindowsEx(uint flags, uint reason);
    [DllImport("kernel32.dll")] private static extern nint GetCurrentProcess();
    [DllImport("advapi32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenProcessToken(nint process, uint access, out SafeAccessTokenHandle token);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LookupPrivilegeValueW(string? system, string name, out Luid luid);
    [DllImport("advapi32.dll", EntryPoint = "AdjustTokenPrivileges", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AdjustAndRead(SafeAccessTokenHandle token, bool disableAll, ref TokenPrivileges state,
        int bufferLength, out TokenPrivileges previous, out int returnedLength);
    [DllImport("advapi32.dll", EntryPoint = "AdjustTokenPrivileges")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Adjust(SafeAccessTokenHandle token, bool disableAll, ref TokenPrivileges state,
        int bufferLength, nint previous, nint returnedLength);
}
