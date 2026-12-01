using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal sealed class DockPreview : IDisposable
{
    private readonly Window _window;
    private readonly DispatcherTimer _timeout = new() { Interval = TimeSpan.FromSeconds(4) };
    private WindowThumbnail? _thumbnail;

    private DockPreview()
    {
        _window = new Window
        {
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
            ShowActivated = false, Topmost = true, Title = "NexShell Fenstervorschau", Width = 320, Height = 185
        };
        _window.SetResourceReference(Window.BackgroundProperty, "Overlay");
        _window.SourceInitialized += (_, _) => NativeWindows.SetPassive(new WindowInteropHelper(_window).Handle);
        _window.Closed += (_, _) => Release();
        _timeout.Tick += (_, _) => Dispose();
    }

    public nint Source { get; private set; }

    public static DockPreview? Open(TrackedWindow source, FrameworkElement anchor, Display display)
    {
        var preview = new DockPreview { Source = source.Handle };
        try
        {
            nint hwnd = new WindowInteropHelper(preview._window).EnsureHandle();
            var dpi = VisualTreeHelper.GetDpi(anchor);
            var point = anchor.PointToScreen(new Point(anchor.ActualWidth / 2, 0));
            var area = display.WorkArea;
            int width = Math.Min((int)(320 * dpi.DpiScaleX), area.Width);
            int height = Math.Min((int)(185 * dpi.DpiScaleY), area.Height);
            int x = Math.Clamp((int)point.X - width / 2, area.X, area.X + area.Width - width);
            int y = Math.Clamp((int)point.Y - height - 12, area.Y, area.Y + area.Height - height);
            preview._window.Show();
            NativeWindows.SetBounds(hwnd, new(x, y, width, height));
            preview._thumbnail = WindowThumbnail.Show(hwnd, source, width, height);
            if (preview._thumbnail is not null)
            {
                preview._timeout.Start();
                return preview;
            }
        }
        catch (System.ComponentModel.Win32Exception) { }
        preview.Dispose();
        return null;
    }

    public void Dispose()
    {
        if (_thumbnail is not null || _window.IsVisible)
        {
            Release();
            _window.Close();
        }
        else if (new WindowInteropHelper(_window).Handle != 0)
            _window.Close();
    }

    private void Release()
    {
        _timeout.Stop();
        _thumbnail?.Dispose();
        _thumbnail = null;
    }
}
