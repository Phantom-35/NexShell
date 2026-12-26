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
internal sealed class LiveBackdrop(Border surface, Window owner, Action<bool> changed, GlassBody? body = null, bool moving = false) : IDisposable
{
    private HwndSource? _host;
    private DesktopWindowTarget? _target;
    private ContainerVisual? _root;
    private CompositionBackdropBrush? _brush;
    private readonly List<Lens> _lenses = [];
    private bool _light;
    private bool _toned;
    private (int X, int Y, int Width, int Height, float Radius)? _bounds;
    private (int X, int Y, int Width, int Height) _hostBounds;
    private readonly Queue<(int Due, Vector3 Offset, Vector2 Size, float Radius)> _following = [];
    private int _frame;
    private bool _visible;
    private bool _active;
    private bool _tracking;
    private bool _failed;
    private bool _stopping;
    private bool _scheduled;
    private int _radius;

    // Nested rounded shapes. Light and color gather toward the rim like in a thick
    // glass edge. Windows rejects any transform of a backdrop brush, so the rim
    // cannot bend the scene geometrically.
    private static readonly (float Inset, float Glow, float Saturation)[] Profile =
        [(0, .085f, 1.75f), (1, .055f, 1.7f), (2.5f, .03f, 1.65f), (4, .012f, 1.6f), (6, 0, 1.55f)];

    private sealed record Lens(SpriteVisual Visual, CompositionRoundedRectangleGeometry Geometry, CompositionGeometricClip Clip,
        (float Inset, float Glow, float Saturation) Step)
    {
        public CompositionEffectBrush? Brush { get; set; }
    }

    private static readonly global::Windows.UI.ViewManagement.UISettings Effects = new();

    public void Request(bool enabled, int radius, bool light)
    {
        bool radiusChanged = _radius != radius;
        _radius = radius;
        if (_light != light)
        {
            _light = light;
            _toned = false;
            _bounds = null;
            radiusChanged = true;
        }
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
            Attach(foreground);
            if (body is not null || moving) { Contain(foreground, bounds); return; }
            if (_bounds == bounds && _visible) return;
            if (_host is null) CreateLayer();

            var size = new Vector2(width, height);
            Shape(size, radius);
            if (!SetWindowPos(_host!.Handle, foreground, bounds.Item1, bounds.Item2, width, height, NoActivateShow))
                throw new System.ComponentModel.Win32Exception();
            _bounds = bounds;
            _visible = true;
            SetActive(true);
        }
        catch (Exception ex) when (CanFallback(ex)) { HandleFailure(ex); }
    }

    // A surface with its own body changes its shape in motion. The compositor follows a resized window
    // many frames late, so the native window covers the owner and only the shape inside it moves.
    private void Contain(nint foreground, (int X, int Y, int Width, int Height, float Radius) bounds)
    {
        if (!GetWindowRect(foreground, out var window)) throw new System.ComponentModel.Win32Exception();
        var host = (window.Left, window.Top, window.Right - window.Left, window.Bottom - window.Top);
        if (_bounds == bounds && _hostBounds == host && _visible) return;
        if (_host is null) CreateLayer();
        var offset = new Vector3(bounds.X - window.Left, bounds.Y - window.Top, 0);
        var size = new Vector2(bounds.Width, bounds.Height);
        if (!_visible || _hostBounds != host || _bounds is null)
        {
            StopFollowing();
            Shape(size, bounds.Radius);
            _root!.Offset = offset;
            if (!SetWindowPos(_host!.Handle, foreground, window.Left, window.Top, host.Item3, host.Item4, NoActivateShow))
                throw new System.ComponentModel.Win32Exception();
        }
        else
        {
            if (_following.Count == 0) System.Windows.Media.CompositionTarget.Rendering += Follow;
            int lag = _bounds is { } last && last.Height > bounds.Height ? ShrinkingLag : GrowingLag;
            _following.Enqueue((_frame + lag, offset, size, bounds.Radius));
        }
        _hostBounds = host;
        _bounds = bounds;
        _visible = true;
        SetActive(true);
    }

    // WPF shows a layout pass about two or three frames later than the compositor shows its shape, and it varies.
    // The glass therefore always takes the smaller side: a narrow edge without blur goes unnoticed, glass
    // outside the body looks like a second window.
    private const int GrowingLag = 4, ShrinkingLag = 2;

    private void Follow(object? sender, EventArgs e)
    {
        _frame++;
        try
        {
            while (_following.TryPeek(out var next) && next.Due <= _frame)
            {
                _following.Dequeue();
                Shape(next.Size, next.Radius);
                _root!.Offset = next.Offset;
            }
            if (_following.Count == 0) StopFollowing();
        }
        catch (Exception ex) when (CanFallback(ex)) { HandleFailure(ex); }
    }

    private void StopFollowing()
    {
        System.Windows.Media.CompositionTarget.Rendering -= Follow;
        _following.Clear();
    }

    private void Shape(Vector2 size, float radius)
    {
        var compositor = LiveBackdropRuntime.Get(surface.Dispatcher);
        float scale = (float)(size.X / Math.Max(1, surface.ActualWidth));
        // Thin shapes such as hints and the compact Island keep a proportional rim.
        float depth = Math.Min(1, Math.Min(size.X, size.Y) / (64 * scale)) * scale;
        _root!.Size = size;
        foreach (var lens in _lenses)
        {
            float inset = lens.Step.Inset * depth;
            var inner = new Vector2(Math.Max(1, size.X - inset * 2), Math.Max(1, size.Y - inset * 2));
            lens.Visual.Offset = new Vector3(inset, inset, 0);
            lens.Visual.Size = lens.Geometry.Size = inner;
            lens.Geometry.CornerRadius = new Vector2(Math.Max(0, radius - inset));
            if (_toned) continue;
            var previous = lens.Brush;
            lens.Visual.Brush = lens.Brush = GlassEffect.Create(compositor, _brush!, _light, lens.Step.Glow, lens.Step.Saturation, body?.Range(_light));
            previous?.Dispose();
        }
        _toned = true;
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
        _brush = compositor.CreateHostBackdropBrush();
        _root = compositor.CreateContainerVisual();
        foreach (var step in body?.Rim ?? Profile)
        {
            var geometry = compositor.CreateRoundedRectangleGeometry();
            var clip = compositor.CreateGeometricClip(geometry);
            var visual = compositor.CreateSpriteVisual();
            visual.Clip = clip;
            _lenses.Add(new(visual, geometry, clip, step));
            _root.Children.InsertAtTop(visual);
        }
        _toned = false;
        _target.Root = _root;
    }

    // Glass in front of its content blurs every letter. Windows can restack topmost windows at any time,
    // so both windows keep the order themselves.
    private HwndSource? _content;

    private void Attach(nint foreground)
    {
        if (_content?.Handle == foreground) return;
        Detach();
        _content = HwndSource.FromHwnd(foreground);
        _content?.AddHook(ContentMoved);
    }

    private void Detach()
    {
        if (_content is { IsDisposed: false }) _content.RemoveHook(ContentMoved);
        _content = null;
    }

    private nint ContentMoved(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
    {
        if (message == WindowPosChanged && _visible && _host is { IsDisposed: false }
            && (Marshal.PtrToStructure<WindowPosition>(lparam).Flags & NoZOrder) == 0)
            _ = SetWindowPos(_host.Handle, hwnd, 0, 0, 0, 0, KeepPlace);
        return 0;
    }

    private nint Passive(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
    {
        if (message == WindowPosChanging && _content is { IsDisposed: false } content)
        {
            var position = Marshal.PtrToStructure<WindowPosition>(lparam);
            if ((position.Flags & NoZOrder) == 0 && position.After != content.Handle)
                Marshal.StructureToPtr(position with { After = content.Handle }, lparam, false);
        }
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
        StopFollowing();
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
            Detach();
            SetActive(false);
            if (_target is not null) _target.Root = null;
            foreach (var lens in _lenses)
            {
                lens.Visual.Dispose();
                lens.Brush?.Dispose();
                lens.Clip.Dispose();
                lens.Geometry.Dispose();
            }
            _lenses.Clear();
            _root?.Dispose(); _root = null;
            _brush?.Dispose(); _brush = null;
            _target?.Dispose(); _target = null;
            _host?.Dispose(); _host = null;
        }
        finally { _stopping = false; }
    }

    public void Dispose() => Stop();

    private const uint NoActivateShow = 0x0250, KeepPlace = 0x0213, NoZOrder = 0x0004;
    private const int WindowPosChanging = 0x0046, WindowPosChanged = 0x0047;
    [StructLayout(LayoutKind.Sequential)] private record struct WindowPosition(nint Window, nint After, int X, int Y, int Width, int Height, uint Flags);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int value, int size);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint hwnd, nint behind, int x, int y, int width, int height, uint flags);
    [StructLayout(LayoutKind.Sequential)] private readonly record struct WindowRect(int Left, int Top, int Right, int Bottom);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hwnd, out WindowRect rect);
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
