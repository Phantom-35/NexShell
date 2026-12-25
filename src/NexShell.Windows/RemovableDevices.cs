using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace NexShell.Windows;

public sealed record RemovableDevice(string Id, string Name, string[] Drives, long Free, long Total);
public enum EjectResult { Done, InUse, Gone, Failed }

/// <summary>Drives that Windows itself offers under "Safely remove hardware".</summary>
public static class RemovableDevices
{
    private static readonly Guid DiskInterface = new("53f56307-b6bf-11d0-94f2-00a0c91efb8b");

    public static RemovableDevice[] Read()
    {
        var drives = Drives();
        if (drives.Count == 0) return [];
        var found = new Dictionary<string, RemovableDevice>(StringComparer.OrdinalIgnoreCase);
        nint set = SetupDiGetClassDevsW(in DiskInterface, null, 0, 0x12); // Present, device interface
        if (set == -1) return [];
        try
        {
            for (uint index = 0; ; index++)
            {
                var item = new InterfaceData { Size = Marshal.SizeOf<InterfaceData>() };
                if (!SetupDiEnumDeviceInterfaces(set, 0, in DiskInterface, index, ref item)) break;
                var info = new DeviceInfo { Size = Marshal.SizeOf<DeviceInfo>() };
                if (Path(set, ref item, ref info) is not { } path || Number(path) is not uint number) continue;
                var letters = drives.Where(drive => drive.Number == number).ToArray();
                if (letters.Length == 0 || Removable(info.Instance) is not uint device || InstanceId(device) is not { } id) continue;

                string? label = letters.Select(drive => drive.Label).FirstOrDefault(text => text.Length > 0);
                var device0 = new RemovableDevice(id, label ?? FriendlyName(set, ref info) ?? "USB",
                    letters.Select(drive => drive.Root[..2]).ToArray(), letters.Sum(drive => drive.Free), letters.Sum(drive => drive.Total));
                // One reader or enclosure can hold several disks. It can only be removed as a whole.
                found[id] = found.TryGetValue(id, out var other)
                    ? other with { Drives = [.. other.Drives, .. device0.Drives], Free = other.Free + device0.Free, Total = other.Total + device0.Total }
                    : device0;
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return found.Values.OrderBy(device => device.Drives[0], StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <summary>Windows flushes the drive and refuses while a file on it is still open.</summary>
    public static EjectResult Eject(string id)
    {
        if (CM_Locate_DevNodeW(out uint device, id, 0) != 0) return EjectResult.Gone;
        var reason = new StringBuilder(260);
        for (int attempt = 0; ; attempt++)
        {
            int result = CM_Request_Device_EjectW(device, out int veto, reason, reason.Capacity, 0);
            if (result == 0 && veto == 0) return EjectResult.Done;
            if (result != 0x17 && result != 0) return EjectResult.Failed;
            if (attempt == 2) return EjectResult.InUse;
            Thread.Sleep(350);
        }
    }

    private static List<(uint Number, string Root, string Label, long Free, long Total)> Drives()
    {
        var result = new List<(uint, string, string, long, long)>();
        string system = System.IO.Path.GetPathRoot(Environment.SystemDirectory) ?? "";
        foreach (var drive in DriveInfo.GetDrives())
        {
            if (drive.DriveType is not (DriveType.Removable or DriveType.Fixed) || drive.Name.Equals(system, StringComparison.OrdinalIgnoreCase) ||
                Number(@"\\.\" + drive.Name[..2]) is not uint number) continue;
            try { result.Add((number, drive.Name, drive.VolumeLabel, drive.TotalFreeSpace, drive.TotalSize)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Empty card reader slots stay hidden. A locked drive can still be removed.
                if (ex is UnauthorizedAccessException) result.Add((number, drive.Name, "", 0, 0));
            }
        }
        return result;
    }

    // The disk itself is internal to its enclosure. Windows marks the parent that can be pulled out.
    private static uint? Removable(uint disk)
    {
        uint current = disk;
        for (int level = 0; level < 3 && CM_Get_Parent(out uint parent, current, 0) == 0; level++)
        {
            int size = 4;
            if (CM_Get_DevNode_Registry_PropertyW(parent, 0x10, 0, out int capabilities, ref size, 0) == 0 && (capabilities & 4) != 0)
                return parent;
            current = parent;
        }
        return null;
    }

    private static uint? Number(string path)
    {
        using var file = CreateFileW(path, 0, 3, 0, 3, 0, 0);
        return !file.IsInvalid && DeviceIoControl(file, 0x2D1080, 0, 0, out StorageNumber number, Marshal.SizeOf<StorageNumber>(), out _, 0)
            ? number.Number : null;
    }

    private static string? InstanceId(uint device)
    {
        var id = new StringBuilder(400);
        return CM_Get_Device_IDW(device, id, id.Capacity, 0) == 0 ? id.ToString() : null;
    }

    private static string? Path(nint set, ref InterfaceData item, ref DeviceInfo info)
    {
        _ = SetupDiGetDeviceInterfaceDetailW(set, ref item, 0, 0, out int size, ref info);
        if (size is < 8 or > 4096) return null;
        nint buffer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.WriteInt32(buffer, 8);
            return SetupDiGetDeviceInterfaceDetailW(set, ref item, buffer, size, out _, ref info) ? Marshal.PtrToStringUni(buffer + 4) : null;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    private static string? FriendlyName(nint set, ref DeviceInfo info)
    {
        var name = new StringBuilder(256);
        return SetupDiGetDeviceRegistryPropertyW(set, ref info, 0xC, out _, name, name.Capacity * 2, out _)
            ? name.ToString().Replace(" USB Device", "", StringComparison.OrdinalIgnoreCase).Trim() : null;
    }

    [StructLayout(LayoutKind.Sequential)] private struct InterfaceData { public int Size; public Guid Class; public uint Flags; public nint Reserved; }
    [StructLayout(LayoutKind.Sequential)] private struct DeviceInfo { public int Size; public Guid Class; public uint Instance; public nint Reserved; }
    [StructLayout(LayoutKind.Sequential)] private struct StorageNumber { public uint Type, Number, Partition; }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint SetupDiGetClassDevsW(in Guid type, string? enumerator, nint parent, uint flags);
    [DllImport("setupapi.dll")] private static extern bool SetupDiEnumDeviceInterfaces(nint set, nint device, in Guid type, uint index, ref InterfaceData data);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] private static extern bool SetupDiGetDeviceInterfaceDetailW(nint set, ref InterfaceData item, nint detail, int size, out int needed, ref DeviceInfo info);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] private static extern bool SetupDiGetDeviceRegistryPropertyW(nint set, ref DeviceInfo info, uint property, out uint type, StringBuilder value, int size, out int needed);
    [DllImport("setupapi.dll")] private static extern bool SetupDiDestroyDeviceInfoList(nint set);
    [DllImport("cfgmgr32.dll")] private static extern int CM_Get_Parent(out uint parent, uint device, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Get_Device_IDW(uint device, StringBuilder id, int size, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Locate_DevNodeW(out uint device, string id, uint flags);
    [DllImport("cfgmgr32.dll")] private static extern int CM_Get_DevNode_Registry_PropertyW(uint device, uint property, nint type, out int value, ref int size, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Request_Device_EjectW(uint device, out int veto, StringBuilder name, int size, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern SafeFileHandle CreateFileW(string path, uint access, uint share, nint security, uint creation, uint flags, nint template);
    [DllImport("kernel32.dll")] private static extern bool DeviceIoControl(SafeFileHandle file, uint code, nint input, int inputSize, out StorageNumber output, int outputSize, out int returned, nint overlapped);
}
