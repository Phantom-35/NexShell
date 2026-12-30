using System.Runtime.InteropServices;
using NexShell.Core;

namespace NexShell.Windows;

public sealed record AudioOutput(string Id, string Name, bool Default);

public sealed class SystemAudio : IDisposable
{
    private static readonly Guid EnumeratorClass = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private readonly bool _capture;
    private readonly IMMDeviceEnumerator _devices;
    private readonly DevicesCallback _deviceCallback;
    private readonly VolumeCallback _volumeCallback;
    private IAudioEndpointVolume? _endpoint;
    private string? _endpointId;
    private bool _disposed;

    public SystemAudio(Action deviceChanged, Action volumeChanged, bool capture = false)
    {
        _capture = capture;
        _deviceCallback = new(deviceChanged, capture ? 1 : 0);
        _volumeCallback = new(volumeChanged);
        _devices = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(EnumeratorClass, true)!)!;
        try { Marshal.ThrowExceptionForHR(_devices.RegisterEndpointNotificationCallback(_deviceCallback)); }
        catch
        {
            Marshal.ReleaseComObject(_devices);
            throw;
        }
    }

    public OutputVolume? Rebind()
    {
        if (_disposed)
            return null;
        if (_devices.GetDefaultAudioEndpoint(_capture ? 1 : 0, 1, out var device) < 0 || device is null)
        {
            ReleaseEndpoint();
            return null;
        }

        try
        {
            if (device.GetId(out string id) < 0)
            {
                ReleaseEndpoint();
                return null;
            }
            if (_endpointId == id && Read() is { } current)
                return current;

            ReleaseEndpoint();
            Guid iid = typeof(IAudioEndpointVolume).GUID;
            if (device.Activate(in iid, 23, 0, out object? activated) < 0 || activated is not IAudioEndpointVolume endpoint)
                return null;
            if (endpoint.RegisterControlChangeNotify(_volumeCallback) < 0)
            {
                Marshal.ReleaseComObject(endpoint);
                return null;
            }
            _endpoint = endpoint;
            _endpointId = id;
            return Read();
        }
        finally { Marshal.ReleaseComObject(device); }
    }

    public OutputVolume? Read()
    {
        var endpoint = _endpoint;
        return endpoint is not null && _endpointId is { } id && endpoint.GetMasterVolumeLevelScalar(out float level) >= 0
            && endpoint.GetMute(out bool muted) >= 0 && float.IsFinite(level)
            ? new(id, (int)Math.Round(Math.Clamp(level, 0, 1) * 100), muted) : null;
    }

    public MicrophoneState CaptureState()
    {
        if (!_capture || _disposed) return MicrophoneState.Unknown;
        if (_endpoint is { } endpoint && endpoint.GetMute(out bool muted) >= 0)
            return muted ? MicrophoneState.Muted : MicrophoneState.Unmuted;
        if (_devices.GetDefaultAudioEndpoint(1, 1, out var device) == unchecked((int)0x80070490))
            return MicrophoneState.NoDevice;
        if (device is not null) Marshal.ReleaseComObject(device);
        return MicrophoneState.Unknown;
    }

    public bool SetVolume(int percent) => !_capture && _endpoint?.SetMasterVolumeLevelScalar(Math.Clamp(percent, 0, 100) / 100f, 0) >= 0;
    public bool SetMuted(bool muted) => _endpoint?.SetMute(muted, 0) >= 0;

    public string? BoundOutputName()
    {
        if (_disposed || _capture || _endpointId is not { } id ||
            _devices.GetDevice(id, out var device) < 0 || device is null) return null;
        try { return NameOf(device); }
        finally { Marshal.ReleaseComObject(device); }
    }

    public AudioOutput[] RenderDevices()
    {
        if (_disposed || _capture || _devices.EnumAudioEndpoints(0, 1, out var devices) < 0 || devices is null) return [];
        try
        {
            if (devices.GetCount(out uint count) < 0) return [];
            var result = new List<AudioOutput>();
            for (uint index = 0; index < Math.Min(count, 64); index++)
            {
                if (devices.Item(index, out var device) < 0 || device is null) continue;
                try
                {
                    if (device.GetId(out string id) >= 0 && NameOf(device) is { Length: > 0 } name)
                        result.Add(new(id, name, StringComparer.OrdinalIgnoreCase.Equals(id, _endpointId)));
                }
                finally { Marshal.ReleaseComObject(device); }
            }
            return result.OrderByDescending(item => item.Default).ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }
        finally { Marshal.ReleaseComObject(devices); }
    }

    private static string? NameOf(IMMDevice device)
    {
        if (device.OpenPropertyStore(0, out var properties) < 0 || properties is null) return null;
        try
        {
            var key = new PropertyKey { Format = new("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Id = 14 };
            int status = properties.GetValue(in key, out var value);
            try { return status >= 0 && value.Kind == 31 ? Marshal.PtrToStringUni(value.Pointer) : null; }
            finally { PropVariantClear(ref value); }
        }
        finally { Marshal.ReleaseComObject(properties); }
    }

    private void ReleaseEndpoint()
    {
        if (_endpoint is { } endpoint)
        {
            endpoint.UnregisterControlChangeNotify(_volumeCallback);
            Marshal.ReleaseComObject(endpoint);
        }
        _endpoint = null;
        _endpointId = null;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        ReleaseEndpoint();
        _devices.UnregisterEndpointNotificationCallback(_deviceCallback);
        Marshal.ReleaseComObject(_devices);
    }

    private sealed class DevicesCallback(Action changed, int endpointFlow) : IMMNotificationClient
    {
        public int OnDeviceStateChanged(string id, uint state) { changed(); return 0; }
        public int OnDeviceAdded(string id) { changed(); return 0; }
        public int OnDeviceRemoved(string id) { changed(); return 0; }
        public int OnDefaultDeviceChanged(int flow, int role, string? id)
        {
            if (flow == endpointFlow && role == 1) changed();
            return 0;
        }
        public int OnPropertyValueChanged(string id, PropertyKey key) => 0;
    }

    private sealed class VolumeCallback(Action changed) : IAudioEndpointVolumeCallback
    {
        public int OnNotify(nint data) { changed(); return 0; }
    }

    [StructLayout(LayoutKind.Sequential)] private struct PropertyKey { public Guid Format; public uint Id; }
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant
    {
        [FieldOffset(0)] public ushort Kind;
        [FieldOffset(8)] public nint Pointer;
    }

    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PropVariant value);

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(in PropertyKey key, out PropVariant value);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice? device);
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, uint mask, out IMMDeviceCollection? devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice? device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient callback);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IMMNotificationClient callback);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(in Guid id, uint context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object? instance);
        [PreserveSig] int OpenPropertyStore(uint access, out IPropertyStore? properties);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMNotificationClient
    {
        [PreserveSig] int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, uint state);
        [PreserveSig] int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string? id);
        [PreserveSig] int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PropertyKey key);
    }

    [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolumeCallback
    {
        [PreserveSig] int OnNotify(nint data);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback callback);
        [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback callback);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float level, nint context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, nint context);
        [PreserveSig] int GetMasterVolumeLevel(out float level);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float level, nint context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, nint context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float level);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, nint context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }
}
