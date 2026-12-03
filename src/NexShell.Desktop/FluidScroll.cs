using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace NexShell.Desktop;

internal sealed class FluidScroll(ListBox list)
{
    private ScrollViewer? _viewer;
    private double _from;
    private double _to;
    private int _direction;
    private long _start;
    private bool _moving;
    private bool _pending;

    public bool Animate { get; set; }

    public void Attach()
    {
        list.PreviewMouseWheel += Wheel;
        list.PreviewMouseDown += Interrupt;
        list.PreviewKeyDown += Interrupt;
        list.Unloaded += (_, _) => { Stop(); _viewer = null; };
    }

    public void Reset(bool toTop)
    {
        Stop();
        if (toTop) FindViewer()?.ScrollToTop();
    }

    private void Interrupt(object sender, RoutedEventArgs e) => Stop();

    private ScrollViewer? FindViewer()
    {
        if (_viewer is not null) return _viewer;
        list.ApplyTemplate();
        return _viewer = Find(list);

        static ScrollViewer? Find(DependencyObject root)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is ScrollViewer viewer) return viewer;
                if (Find(child) is { } nested) return nested;
            }
            return null;
        }
    }

    private void Wheel(object sender, MouseWheelEventArgs e)
    {
        var viewer = FindViewer();
        int lines = SystemParameters.WheelScrollLines;
        if (viewer is null || viewer.ScrollableHeight <= 0 || lines == 0 || e.Delta == 0) return;
        double step = lines < 0 ? viewer.ViewportHeight : Math.Min(viewer.ViewportHeight, 27d * lines);
        double position = _pending ? _to : viewer.VerticalOffset;
        int direction = Math.Sign(e.Delta);
        bool smooth = Animate && SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast && e.Delta % 120 == 0;
        double origin = _moving && direction == _direction ? _to : position;
        double goal = Math.Clamp(origin - step * e.Delta / 120, 0, viewer.ScrollableHeight);
        if (goal == position && !_moving && !_pending) return;
        e.Handled = true;
        if (!smooth)
        {
            Stop();
            _to = goal;
            viewer.ScrollToVerticalOffset(goal);
            _pending = true;
            list.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => _pending = false);
            return;
        }
        _from = position;
        _direction = direction;
        _to = goal;
        _start = Stopwatch.GetTimestamp();
        if (!_moving)
        {
            _moving = true;
            CompositionTarget.Rendering += Step;
        }
    }

    private void Step(object? sender, EventArgs e)
    {
        if (_viewer is not { IsVisible: true } viewer) { Stop(); return; }
        double progress = Math.Min(1, Stopwatch.GetElapsedTime(_start).TotalMilliseconds / 125);
        viewer.ScrollToVerticalOffset(_from + (_to - _from) * (1 - Math.Pow(1 - progress, 3)));
        if (progress >= 1) Stop();
    }

    private void Stop()
    {
        _pending = false;
        if (!_moving) return;
        _moving = false;
        CompositionTarget.Rendering -= Step;
    }
}
