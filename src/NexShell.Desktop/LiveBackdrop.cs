using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Windows.System;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WinRT;

namespace NexShell.Desktop;

// The compositor owns the blurred scene. The layer below the WPF HWND does
// not present a texture to NexShell and never participates in input/focus.
internal sealed class LiveBackdrop(Border surface, Window owner, Action<bool> changed) : IDisposable
{
    private HwndSource? _host;
    private DesktopWindowTarget? _target;
    private SpriteVisual? _visual;
    private CompositionRoundedRectangleGeometry? _geometry;
    private CompositionGeometricClip? _clip;
    private CompositionBackdropBrush? _brush;
    private (int X, int Y, int Width, int Height, float Radius)? _bounds;
    private bool _visible;
    private bool _active;
    private bool _tracking;
    private bool _failed;
    private bool _stopping;
    private bool _scheduled;
    private int _radius;
    private static readonly global::Windows.UI.ViewManagement.UISettings Effects = new();

    public void Request(bool enabled, int radius)
    {
        bool radiusChanged = _radius != radius;
        _radius = radius;
        if (!enabled || !Effects.AdvancedEffectsEnabled)
        {
            Stop();
            return;
        }
        if (_stopping || _failed) return;
        if (_tracking)
        {
            if (radiusChanged) Schedule();
            return;
        }
        _tracking = true;
        surface.LayoutUpdated += LayoutUpdated;
        surface.IsVisibleChanged += VisibilityChanged;
        owner.Activated += OwnerChanged;
        owner.Deactivated += OwnerChanged;
        owner.LocationChanged += OwnerMoved;
        owner.DpiChanged += OwnerDpiChanged;
        owner.Closed += OwnerClosed;
        Schedule();
    }

    private void OwnerClosed(object? sender, EventArgs e) => Dispose();
    private void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (surface.IsVisible) Schedule();
        else HideLayer();
    }
    private void LayoutUpdated(object? sender, EventArgs e) => Schedule();
    private void OwnerMoved(object? sender, EventArgs e) => Schedule();
    private void OwnerDpiChanged(object sender, DpiChangedEventArgs e) => Schedule();
    private void OwnerChanged(object? sender, EventArgs e)
    {
        _bounds = null;
        Schedule();
    }

    private void Schedule()
    {
        if (_scheduled || !_tracking || surface.Dispatcher.HasShutdownStarted) return;
        _scheduled = true;
        _ = surface.Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
        {
            _scheduled = false;
            if (_tracking) Update();
        });
    }

    public void Prepare()
    {
        if (!_tracking || _host is not null || !owner.IsVisible) return;
        try { CreateLayer(); }
        catch (Exception ex) when (CanFallback(ex)) { HandleFailure(ex); }
    }

    public void Present()
    {
        if (!_tracking || _visible || !surface.IsVisible) return;
        owner.UpdateLayout();
        Update();
    }

    private void Update()
    {
        var foreground = (PresentationSource.FromVisual(surface) as HwndSource)?.Handle ?? 0;
        if (!surface.IsVisible || !owner.IsVisible || foreground == 0 ||
            surface.ActualWidth < 2 || surface.ActualHeight < 2)
        {
            HideLayer();
            return;
        }

        try
        {
            var start = surface.PointToScreen(new Point());
            var end = surface.PointToScreen(new Point(surface.ActualWidth, surface.ActualHeight));
            int width = (int)Math.Round(end.X - start.X) - 2;
            int height = (int)Math.Round(end.Y - start.Y) - 2;
            if (width < 2 || height < 2) { HideLayer(); return; }
            float radius = Math.Clamp((float)(_radius * width / surface.ActualWidth - 1), 0, Math.Min(width, height) / 2f);
            var bounds = ((int)Math.Round(start.X) + 1, (int)Math.Round(start.Y) + 1, width, height, radius);
            if (_bounds == bounds && _visible) return;
            if (_host is null) CreateLayer();

            var size = new Vector2(width, height);
            _visual!.Size = _geometry!.Size = size;
            _geometry.CornerRadius = new Vector2(radius);
            if (!SetWindowPos(_host!.Handle, foreground, bounds.Item1, bounds.Item2, width, height, NoActivateShow))
                throw new System.ComponentModel.Win32Exception();
            _bounds = bounds;
            _visible = true;
            SetActive(true);
        }
        catch (Exception ex) when (CanFallback(ex)) { HandleFailure(ex); }
    }

    private static bool CanFallback(Exception ex) => ex is COMException or InvalidOperationException or NotSupportedException or
        UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception;

    private void HandleFailure(Exception ex)
    {
        System.Diagnostics.Trace.TraceWarning("NexShell live backdrop failed ({0:X8}).", ex.HResult);
        _failed = true;
        Stop();
    }

    private void CreateLayer()
    {
        var compositor = LiveBackdropRuntime.Get(surface.Dispatcher);
        _host = new HwndSource(new HwndSourceParameters("NexShell Live Material")
        {
            Width = 2,
            Height = 2,
            WindowStyle = unchecked((int)0x80000000), // WS_POPUP
            ExtendedWindowStyle = 0x082000a8 // no activate, no redirection bitmap, tool, transparent, topmost
        });
        _host.AddHook(Passive);
        int enabled = 1;
        Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(_host.Handle, 17, ref enabled, sizeof(int)));
        var interop = compositor.As<ICompositorDesktopInterop>();
        Marshal.ThrowExceptionForHR(interop.CreateDesktopWindowTarget(_host.Handle, true, out nint target));
        try { _target = MarshalInterface<DesktopWindowTarget>.FromAbi(target); }
        finally { if (target != 0) _ = Marshal.Release(target); }
        _geometry = compositor.CreateRoundedRectangleGeometry();
        _clip = compositor.CreateGeometricClip(_geometry);
        _brush = compositor.CreateHostBackdropBrush();
        _visual = compositor.CreateSpriteVisual();
        _visual.Clip = _clip;
        _visual.Brush = _brush;
        _target.Root = _visual;
    }

    private static nint Passive(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
    {
        if (message == 0x0084) { handled = true; return -1; } // HTTRANSPARENT
        if (message == 0x0021) { handled = true; return 3; } // MA_NOACTIVATE
        return 0;
    }

    private void SetActive(bool active)
    {
        if (_active == active) return;
        _active = active;
        changed(active);
    }

    private void HideLayer()
    {
        if (_visible && _host is { IsDisposed: false }) _ = ShowWindow(_host.Handle, 0);
        _bounds = null;
        _visible = false;
    }

    private void Stop()
    {
        if (_stopping) return;
        _stopping = true;
        try
        {
            if (_tracking)
            {
                _tracking = false;
                surface.LayoutUpdated -= LayoutUpdated;
                surface.IsVisibleChanged -= VisibilityChanged;
                owner.Activated -= OwnerChanged;
                owner.Deactivated -= OwnerChanged;
                owner.LocationChanged -= OwnerMoved;
                owner.DpiChanged -= OwnerDpiChanged;
                owner.Closed -= OwnerClosed;
            }
            HideLayer();
            SetActive(false);
            if (_target is not null) _target.Root = null;
            _visual?.Dispose(); _visual = null;
            _brush?.Dispose(); _brush = null;
            _clip?.Dispose(); _clip = null;
            _geometry?.Dispose(); _geometry = null;
            _target?.Dispose(); _target = null;
            _host?.Dispose(); _host = null;
        }
        finally { _stopping = false; }
    }

    public void Dispose() => Stop();

    private const uint NoActivateShow = 0x0250;
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int value, int size);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint hwnd, nint behind, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ShowWindow(nint hwnd, int command);

    [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICompositorDesktopInterop
    {
        [PreserveSig] int CreateDesktopWindowTarget(nint hwnd, [MarshalAs(UnmanagedType.Bool)] bool topmost, out nint target);
    }
}

internal sealed class LiveBackdropRuntime
{
    [ThreadStatic] private static LiveBackdropRuntime? _current;
    private readonly DispatcherQueueController? _queue;
    private readonly Compositor _compositor;

    private LiveBackdropRuntime(Dispatcher dispatcher)
    {
        if (DispatcherQueue.GetForCurrentThread() is null)
        {
            Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(new(12, 2, 2), out nint queue));
            try { _queue = MarshalInterface<DispatcherQueueController>.FromAbi(queue); }
            finally { if (queue != 0) _ = Marshal.Release(queue); }
        }
        _compositor = new Compositor();
        dispatcher.ShutdownFinished += (_, _) =>
        {
            _compositor.Dispose();
            if (_queue is not null) _ = _queue.ShutdownQueueAsync();
            _current = null;
        };
    }

    public static Compositor Get(Dispatcher dispatcher) => (_current ??= new(dispatcher))._compositor;

    [StructLayout(LayoutKind.Sequential)] private readonly record struct Options(int Size, int Thread, int Apartment);
    [DllImport("CoreMessaging.dll")] private static extern int CreateDispatcherQueueController(Options options, out nint controller);
}
