using System.Runtime.InteropServices;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;
using Windows.Networking.Connectivity;

namespace NexShell.Desktop;

internal enum NetworkKind { Unknown, Offline, Wireless, Wired }

/// <summary>What Windows reports for the status area of the Dock: network, volume and battery.</summary>
internal sealed class SystemStatus : IDisposable
{
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly DispatcherTimer _power = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(30) };
    private readonly OutputAudio.Lease? _audio;
    private bool _disposed;

    public event Action? Changed;
    public OutputVolume? Volume { get; private set; }
    public NetworkKind Network { get; private set; }
    public BatteryStatus? Battery { get; private set; }

    public SystemStatus(OutputAudio audio)
    {
        try { _audio = audio.Attach(() => Post(() => ReadVolume(true)), () => Post(() => ReadVolume(false))); }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException) { }
        ReadVolume(false);
        Battery = SystemPower.Read();
        _power.Tick += (_, _) =>
        {
            if (Battery == (Battery = SystemPower.Read())) return;
            Changed?.Invoke();
        };
        if (Battery is not null) _power.Start();
        NetworkInformation.NetworkStatusChanged += NetworkChanged;
        NetworkChanged(this);
    }

    /// <summary>One wheel notch on the status area.</summary>
    public void Step(int direction)
    {
        if (Volume is not { } volume) return;
        if (volume.Muted && direction > 0) _audio?.SetMuted(false);
        _audio?.SetVolume(Math.Clamp(volume.Percent + direction * 2, 0, 100));
        ReadVolume(false);
    }

    private void ReadVolume(bool rebind)
    {
        try { Volume = (rebind ? null : _audio?.Read()) ?? _audio?.Rebind(); }
        catch (Exception ex) when (ex is COMException or InvalidCastException) { Volume = null; }
        Changed?.Invoke();
    }

    private void NetworkChanged(object sender) => _ = Task.Run(() =>
    {
        var kind = NetworkKind.Unknown;
        try
        {
            var profile = NetworkInformation.GetInternetConnectionProfile();
            kind = profile is null || profile.GetNetworkConnectivityLevel() == NetworkConnectivityLevel.None ? NetworkKind.Offline
                : profile.IsWlanConnectionProfile ? NetworkKind.Wireless : NetworkKind.Wired;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or InvalidOperationException) { }
        Post(() =>
        {
            if (Network == kind) return;
            Network = kind;
            Changed?.Invoke();
        });
    });

    private void Post(Action action)
    {
        if (!_dispatcher.HasShutdownStarted) _dispatcher.BeginInvoke(() => { if (!_disposed) action(); });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _power.Stop();
        NetworkInformation.NetworkStatusChanged -= NetworkChanged;
        _audio?.Dispose();
    }
}
