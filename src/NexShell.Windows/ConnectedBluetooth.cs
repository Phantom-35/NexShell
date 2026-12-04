using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace NexShell.Windows;

public sealed record BluetoothDeviceStatus(string Key, string Name, bool LowEnergy);
public sealed record BluetoothSnapshot(BluetoothDeviceStatus[] Devices, bool Ready);

public sealed class ConnectedBluetooth : IDisposable
{
    private const string Container = "System.Devices.Aep.ContainerId";
    private readonly Action<Action> _post;
    private readonly List<DeviceWatcher> _watchers = [];
    private readonly HashSet<DeviceWatcher> _pending = [];
    private readonly Dictionary<string, BluetoothDeviceStatus> _connected = [];
    private readonly Dictionary<string, DeviceInformation> _information = [];
    private bool _disposed;
    private bool _aborted;

    public event Action<BluetoothSnapshot>? Changed;

    public static async Task<BluetoothDeviceStatus[]> ReadPaired(CancellationToken token)
    {
        var classic = await DeviceInformation.FindAllAsync(BluetoothDevice.GetDeviceSelectorFromPairingState(true),
            [Container], DeviceInformationKind.AssociationEndpoint).AsTask(token);
        var lowEnergy = await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true),
            [Container], DeviceInformationKind.AssociationEndpoint).AsTask(token);
        return classic.Select(info => From(info, false)).Concat(lowEnergy.Select(info => From(info, true)))
            .Where(item => !string.IsNullOrWhiteSpace(item.Name)).DistinctBy(item => item.Key)
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).Take(32).ToArray();
    }

    private static BluetoothDeviceStatus From(DeviceInformation information, bool lowEnergy)
    {
        string key = information.Properties.TryGetValue(Container, out var value) && value is Guid id && id != Guid.Empty
            ? id.ToString() : information.Id;
        return new(key, information.Name, lowEnergy);
    }

    public ConnectedBluetooth(Action<Action> post)
    {
        _post = post;
    }

    public void Start()
    {
        AddWatcher(BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected));
        AddWatcher(BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected));
        try
        {
            foreach (var watcher in _watchers)
                watcher.Start();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void AddWatcher(string selector)
    {
        var watcher = DeviceInformation.CreateWatcher(selector, [Container], DeviceInformationKind.AssociationEndpoint);
        _watchers.Add(watcher);
        _pending.Add(watcher);
        watcher.Added += Added;
        watcher.Updated += Updated;
        watcher.Removed += Removed;
        watcher.EnumerationCompleted += Completed;
        watcher.Stopped += Stopped;
    }

    private void Added(DeviceWatcher watcher, DeviceInformation information) => _post(() =>
    {
        if (!_disposed)
        {
            _information[information.Id] = information;
            Remember(watcher, information);
        }
    });

    private void Updated(DeviceWatcher watcher, DeviceInformationUpdate item) => _post(() =>
    {
        if (!_disposed && _information.TryGetValue(item.Id, out var source))
        {
            source.Update(item);
            Remember(watcher, source);
        }
    });

    private void Removed(DeviceWatcher watcher, DeviceInformationUpdate item) => _post(() =>
    {
        if (!_disposed)
        {
            _information.Remove(item.Id);
            if (_connected.Remove(item.Id)) Publish();
        }
    });

    private void Completed(DeviceWatcher watcher, object _) => _post(() =>
    {
        if (!_disposed)
        {
            _pending.Remove(watcher);
            Publish();
        }
    });

    private void Stopped(DeviceWatcher watcher, object _) => _post(() =>
    {
        if (!_disposed && watcher.Status == DeviceWatcherStatus.Aborted)
        {
            _aborted = true;
            Publish();
        }
    });

    private void Remember(DeviceWatcher watcher, DeviceInformation information)
    {
        if (string.IsNullOrWhiteSpace(information.Name))
            return;
        var status = From(information, watcher == _watchers[1]);
        if (status != _connected.GetValueOrDefault(information.Id))
        {
            _connected[information.Id] = status;
            Publish();
        }
    }

    private void Publish() => Changed?.Invoke(new(
        _connected.Values.DistinctBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToArray(),
        !_aborted && _pending.Count == 0));

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        foreach (var watcher in _watchers)
        {
            watcher.Added -= Added;
            watcher.Updated -= Updated;
            watcher.Removed -= Removed;
            watcher.EnumerationCompleted -= Completed;
            watcher.Stopped -= Stopped;
            if (watcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
                watcher.Stop();
        }
        _connected.Clear();
        _information.Clear();
        _pending.Clear();
    }
}
