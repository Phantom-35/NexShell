using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace NexShell.Windows;

public sealed record WirelessNetwork(Guid Adapter, string Name, string? Profile, int Signal, bool Secured, bool Connected, bool Connectable);

public static class WirelessNetworks
{
    public static WirelessNetwork[] Read(CancellationToken token) => WithClient(handle =>
    {
        var result = new List<WirelessNetwork>();
        foreach (var adapter in ReadAdapters(handle))
        {
            token.ThrowIfCancellationRequested();
            uint status = WlanGetAvailableNetworkList(handle, in adapter, 0, 0, out nint list);
            if (status == 5) throw new UnauthorizedAccessException();
            Check(status);
            try
            {
                int count = Math.Clamp(Marshal.ReadInt32(list), 0, 256);
                int size = Marshal.SizeOf<AvailableNetwork>();
                for (int i = 0; i < count; i++)
                {
                    var item = Marshal.PtrToStructure<AvailableNetwork>(list + 8 + size * i);
                    string name = Encoding.UTF8.GetString(item.Ssid, 0, (int)Math.Min(item.SsidLength, 32));
                    name = new(name.Where(c => !char.IsControl(c) && char.GetUnicodeCategory(c) !=
                        System.Globalization.UnicodeCategory.Format).ToArray());
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    result.Add(new(adapter, name, (item.Flags & 2) != 0 && item.Profile.Length > 0 ? item.Profile : null,
                        (int)Math.Min(item.Signal, 100), item.Secured != 0, (item.Flags & 1) != 0, item.Connectable != 0));
                }
            }
            finally { WlanFreeMemory(list); }
        }
        return result.OrderByDescending(row => row.Connected).ThenByDescending(row => row.Signal)
            .ThenBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase).Take(48).ToArray();
    });

    public static void Refresh(CancellationToken token) => WithClient(handle =>
    {
        foreach (var adapter in ReadAdapters(handle))
        {
            token.ThrowIfCancellationRequested();
            uint status = WlanScan(handle, in adapter, 0, 0, 0);
            if (status == 5) throw new UnauthorizedAccessException();
            Check(status);
        }
        return true;
    });

    public static void Change(WirelessNetwork network, CancellationToken token) => WithClient(handle =>
    {
        token.ThrowIfCancellationRequested();
        Guid adapter = network.Adapter;
        if (network.Connected) { Check(WlanDisconnect(handle, in adapter, 0)); return true; }
        if (!network.Connectable || string.IsNullOrEmpty(network.Profile))
            throw new InvalidOperationException();
        var parameters = new ConnectionParameters { Profile = network.Profile, BssType = 3 };
        Check(WlanConnect(handle, in adapter, ref parameters, 0));
        return true;
    });

    private static Guid[] ReadAdapters(nint handle)
    {
        Check(WlanEnumInterfaces(handle, 0, out var list));
        try
        {
            int count = Math.Clamp(Marshal.ReadInt32(list), 0, 16);
            // GUID, WCHAR description[256], DWORD interface state.
            return Enumerable.Range(0, count).Select(i => Marshal.PtrToStructure<Guid>(list + 8 + i * 532)).ToArray();
        }
        finally { WlanFreeMemory(list); }
    }

    private static T WithClient<T>(Func<nint, T> action)
    {
        Check(WlanOpenHandle(2, 0, out _, out var handle));
        try { return action(handle); }
        finally { WlanCloseHandle(handle, 0); }
    }

    private static void Check(uint status)
    {
        if (status != 0) throw new Win32Exception((int)status);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct AvailableNetwork
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Profile;
        public uint SsidLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] Ssid;
        public uint BssType, BssidCount, Connectable, Reason, PhyCount;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public uint[] Phys;
        public uint MorePhys, Signal, Secured, Auth, Cipher, Flags, Reserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ConnectionParameters
    {
        public uint Mode;
        [MarshalAs(UnmanagedType.LPWStr)] public string Profile;
        public nint Ssid, Bssids;
        public uint BssType, Flags;
    }

    [DllImport("wlanapi.dll")] private static extern uint WlanOpenHandle(uint version, nint reserved, out uint negotiated, out nint handle);
    [DllImport("wlanapi.dll")] private static extern uint WlanCloseHandle(nint handle, nint reserved);
    [DllImport("wlanapi.dll")] private static extern uint WlanEnumInterfaces(nint handle, nint reserved, out nint list);
    [DllImport("wlanapi.dll")] private static extern uint WlanGetAvailableNetworkList(nint handle, in Guid adapter, uint flags, nint reserved, out nint list);
    [DllImport("wlanapi.dll")] private static extern uint WlanScan(nint handle, in Guid adapter, nint ssid, nint data, nint reserved);
    [DllImport("wlanapi.dll")] private static extern uint WlanConnect(nint handle, in Guid adapter, ref ConnectionParameters parameters, nint reserved);
    [DllImport("wlanapi.dll")] private static extern uint WlanDisconnect(nint handle, in Guid adapter, nint reserved);
    [DllImport("wlanapi.dll")] private static extern void WlanFreeMemory(nint address);
}
