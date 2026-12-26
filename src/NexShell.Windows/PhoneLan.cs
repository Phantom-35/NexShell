using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using NexShell.Core;

namespace NexShell.Windows;

public sealed record PhoneLan(Guid Adapter, string Name, IPAddress Address, int Prefix)
{
    public bool Includes(IPAddress remote)
    {
        if (!PhoneOptions.PrivateIPv4(remote)) return false;
        uint mask = uint.MaxValue << (32 - Prefix);
        return (Read(Address) & mask) == (Read(remote) & mask);

        static uint Read(IPAddress ip) => System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(ip.GetAddressBytes());
    }
}

public static class PhoneNetworks
{
    private static readonly Guid ClassId = new("DCB00C01-570F-4A9B-8D69-199FDBA5723B");
    private static readonly string[] Excluded = ["virtual", "hyper-v", "vmware", "virtualbox", "vpn", "wireguard", "tailscale", "tap-", "loopback", "wintun"];

    public static PhoneLan[] Eligible() => Find(marked: true);

    /// <summary>
    /// The network with the router, whatever Windows calls it. Windows 11 marks a new home network as public by default,
    /// so the mark says little about it.
    /// </summary>
    public static PhoneLan? Home() => Find(marked: false).FirstOrDefault();

    private static PhoneLan[] Find(bool marked)
    {
        try
        {
            var profiles = marked ? PrivateAdapters() : null;
            return NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up
                && n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211
                && Guid.TryParse(n.Id, out var id) && (profiles is null ? Routed(n) : profiles.Contains(id))
                && !Excluded.Any(word => n.Description.Contains(word, StringComparison.OrdinalIgnoreCase)))
                .SelectMany(n => n.GetIPProperties().UnicastAddresses.Where(a => PhoneOptions.PrivateIPv4(a.Address) && a.PrefixLength is >= 8 and <= 30)
                    .Select(a => new PhoneLan(Guid.Parse(n.Id), n.Name, a.Address, a.PrefixLength))).ToArray();
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or NetworkInformationException or UnauthorizedAccessException) { return []; }
    }

    private static bool Routed(NetworkInterface adapter) => adapter.GetIPProperties().GatewayAddresses
        .Any(g => g.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));

    private static HashSet<Guid> PrivateAdapters()
    {
        var privateAdapters = new HashSet<Guid>();
        var otherAdapters = new HashSet<Guid>();
        var manager = (IManager)Activator.CreateInstance(Type.GetTypeFromCLSID(ClassId)!)!;
        try
        {
            var list = manager.GetNetworkConnections();
            try
            {
                for (int i = 0; i < 128 && list.Next(1, out var connection, out uint fetched) == 0 && fetched == 1; i++)
                {
                    try
                    {
                        if (connection.GetConnectivity() == 0) continue;
                        var network = connection.GetNetwork();
                        try
                        {
                            var id = connection.GetAdapterId();
                            if (network.GetCategory() == 1) privateAdapters.Add(id);
                            else otherAdapters.Add(id);
                        }
                        finally { Marshal.ReleaseComObject(network); }
                    }
                    finally { Marshal.ReleaseComObject(connection); }
                }
            }
            finally { Marshal.ReleaseComObject(list); }
        }
        finally { Marshal.ReleaseComObject(manager); }
        privateAdapters.ExceptWith(otherAdapters);
        return privateAdapters;
    }

    // The unused entries preserve the documented IDispatch interface slot order.
    [ComImport, Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IManager
    {
        void GetNetworks();
        void GetNetwork();
        IConnections GetNetworkConnections();
    }

    [ComImport, Guid("DCB00006-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IConnections
    {
        void NewEnum();
        [PreserveSig] int Next(uint count, out IConnection connection, out uint fetched);
    }

    [ComImport, Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IConnection
    {
        INetwork GetNetwork();
        void IsConnectedToInternet();
        void IsConnected();
        int GetConnectivity();
        void GetConnectionId();
        Guid GetAdapterId();
    }

    [ComImport, Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetwork
    {
        void GetName();
        void SetName();
        void GetDescription();
        void SetDescription();
        void GetNetworkId();
        void GetDomainType();
        void GetNetworkConnections();
        void GetTimeCreatedAndConnected();
        void IsConnectedToInternet();
        void IsConnected();
        void GetConnectivity();
        int GetCategory();
    }
}
