using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

// The dispatcher owns leases. Core Audio callbacks only notify consumers, which dispatch their own work.
internal sealed class OutputAudio
{
    private SystemAudio? _audio;
    private event Action? DeviceChanged;
    private event Action? VolumeChanged;

    public Lease Attach(Action devices, Action volume)
    {
        _audio ??= new(() => DeviceChanged?.Invoke(), () => VolumeChanged?.Invoke());
        DeviceChanged += devices;
        VolumeChanged += volume;
        return new(this, devices, volume);
    }

    internal sealed class Lease(OutputAudio owner, Action devices, Action volume) : IDisposable
    {
        private bool _disposed;
        private SystemAudio? Audio => _disposed ? null : owner._audio;
        public OutputVolume? Read() => Audio?.Read();
        public OutputVolume? Rebind() => Audio?.Rebind();
        public string? BoundOutputName() => Audio?.BoundOutputName();
        public AudioOutput[] RenderDevices() => Audio?.RenderDevices() ?? [];
        public bool SetVolume(int value) => Audio?.SetVolume(value) == true;
        public bool SetMuted(bool value) => Audio?.SetMuted(value) == true;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            owner.DeviceChanged -= devices;
            owner.VolumeChanged -= volume;
            if (owner.DeviceChanged is not null) return;
            owner._audio?.Dispose();
            owner._audio = null;
        }
    }
}
