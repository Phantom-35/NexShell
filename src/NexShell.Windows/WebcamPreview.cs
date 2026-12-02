using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Devices.Enumeration;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;
using Windows.Storage.Streams;

namespace NexShell.Windows;

public sealed record CameraDevice(string Id, string Name);
public sealed record CameraImage(byte[] Pixels, int Width, int Height);

public sealed class WebcamPreview : IAsyncDisposable
{
    private MediaCapture? _capture;
    private MediaFrameReader? _reader;
    private byte[]? _pixels;
    private int _failed;
    public bool Failed => Volatile.Read(ref _failed) != 0;

    public static async Task<CameraDevice[]> List(CancellationToken token)
    {
        var devices = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture).AsTask(token);
        return devices.Take(24).Select(x => new CameraDevice(x.Id, x.Name)).ToArray();
    }

    public async Task Start(string id, CancellationToken token)
    {
        _capture = new MediaCapture();
        _capture.Failed += OnFailed;
        await _capture.InitializeAsync(new MediaCaptureInitializationSettings
        {
            VideoDeviceId = id,
            StreamingCaptureMode = StreamingCaptureMode.Video,
            SharingMode = MediaCaptureSharingMode.SharedReadOnly,
            MemoryPreference = MediaCaptureMemoryPreference.Cpu
        }).AsTask(token);
        var source = _capture.FrameSources.Values.Where(s => s.Info.SourceKind == MediaFrameSourceKind.Color)
            .OrderByDescending(s => s.Info.MediaStreamType == MediaStreamType.VideoPreview).FirstOrDefault()
            ?? throw new InvalidOperationException("No color frame source.");
        var format = source.CurrentFormat.VideoFormat;
        double scale = Math.Min(1, Math.Min(480d / Math.Max(1, format.Width), 300d / Math.Max(1, format.Height)));
        _reader = await _capture.CreateFrameReaderAsync(source, MediaEncodingSubtypes.Bgra8,
            new BitmapSize { Width = (uint)Math.Max(2, (int)(format.Width * scale) & ~1), Height = (uint)Math.Max(2, (int)(format.Height * scale) & ~1) }).AsTask(token);
        _reader.AcquisitionMode = MediaFrameReaderAcquisitionMode.Realtime;
        if (await _reader.StartAsync().AsTask(token) != MediaFrameReaderStartStatus.Success)
            throw new InvalidOperationException("Camera unavailable.");
    }

    public CameraImage? Read()
    {
        using var frame = _reader?.TryAcquireLatestFrame();
        using var bitmap = frame?.VideoMediaFrame?.SoftwareBitmap;
        if (bitmap is null || bitmap.PixelWidth is <= 0 or > 960 || bitmap.PixelHeight is <= 0 or > 540
            || bitmap.BitmapPixelFormat != BitmapPixelFormat.Bgra8) return null;
        int size = bitmap.PixelWidth * bitmap.PixelHeight * 4;
        if (_pixels is null || _pixels.Length != size) _pixels = new byte[size];
        var pixels = _pixels;
        IBuffer buffer = pixels.AsBuffer();
        bitmap.CopyToBuffer(buffer);
        return new(pixels, bitmap.PixelWidth, bitmap.PixelHeight);
    }

    private void OnFailed(MediaCapture sender, MediaCaptureFailedEventArgs args) => Interlocked.Exchange(ref _failed, 1);

    public async ValueTask DisposeAsync()
    {
        if (_pixels is { } pixels) Array.Clear(pixels);
        _pixels = null;
        if (_reader is { } reader)
        {
            _reader = null;
            try { await reader.StopAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2)); }
            catch (Exception ex) when (ex is TimeoutException or System.Runtime.InteropServices.COMException or InvalidOperationException) { }
            finally { reader.Dispose(); }
        }
        if (_capture is { } capture)
        {
            _capture = null;
            capture.Failed -= OnFailed;
            capture.Dispose();
        }
    }
}
