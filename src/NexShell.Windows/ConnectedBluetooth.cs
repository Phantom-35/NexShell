using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace NexShell.Windows;

public enum BluetoothDeviceKind { Unknown, Audio, Phone, Keyboard, Mouse, Gamepad }
public sealed record BluetoothDeviceStatus(string Key, string Name, bool LowEnergy, BluetoothDeviceKind Kind = BluetoothDeviceKind.Unknown);
public sealed record BluetoothSnapshot(BluetoothDeviceStatus[] Devices, bool Ready, bool Failed = false);

public sealed class ConnectedBluetooth : IDisposable
{
    private const string Container = "System.Devices.Aep.ContainerId";
    private const string Category = "System.Devices.Aep.Category";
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
        static async Task<DeviceInformationCollection> Find(bool le, CancellationToken token)
        {
            var selector = le ? BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)
                : BluetoothDevice.GetDeviceSelectorFromPairingState(true);
            return await DeviceInformation.FindAllAsync(selector, [Container, Category],
                DeviceInformationKind.AssociationEndpoint).AsTask(token);
        }

        var lists = await Task.WhenAll(Find(false, token), Find(true, token));
        var classic = lists[0];
        var lowEnergy = lists[1];
        return classic.Select(info => From(info, false)).Concat(lowEnergy.Select(info => From(info, true)))
            .Where(item => !string.IsNullOrWhiteSpace(item.Name)).DistinctBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).Take(32).ToArray();
    }

    private static BluetoothDeviceStatus From(DeviceInformation information, bool lowEnergy)
    {
        string key = information.Properties.TryGetValue(Container, out var value) && value is Guid id && id != Guid.Empty
            ? id.ToString() : information.Id;
        var kind = information.Properties.TryGetValue(Category, out value) && value is string[] categories
            ? categories.Select(Classify).FirstOrDefault(candidate => candidate != BluetoothDeviceKind.Unknown)
            : BluetoothDeviceKind.Unknown;
        return new(key, information.Name, lowEnergy, kind);
    }

    private static BluetoothDeviceKind Classify(string value) => value.ToUpperInvariant() switch
    {
        "AUDIO" or "HEADPHONES" or "HEADSET" or "SPEAKER" => BluetoothDeviceKind.Audio,
        "PHONE" or "MOBILEPHONE" => BluetoothDeviceKind.Phone,
        "KEYBOARD" => BluetoothDeviceKind.Keyboard,
        "MOUSE" => BluetoothDeviceKind.Mouse,
        "GAMEPAD" or "GAMECONTROLLER" => BluetoothDeviceKind.Gamepad,
        _ => BluetoothDeviceKind.Unknown
    };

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
        var watcher = DeviceInformation.CreateWatcher(selector, [Container, Category], DeviceInformationKind.AssociationEndpoint);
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
        !_aborted && _pending.Count == 0, _aborted));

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
