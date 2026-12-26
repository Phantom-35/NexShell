using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace NexShell.Desktop;

// Wheel smoothing is shared by the UI. WPF keeps ownership of touch panning,
// the scrollbar and keyboard navigation.
internal static class FluidScroll
{
    private static ScrollViewer? _moving;
    private static double _from, _to;
    private static int _direction;
    private static long _started;
    private static bool _pending;
    private static bool _attached;

    public static bool Animate { get; set; }
    public static void Register()
    {
        if (_attached) return;
        _attached = true;
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewMouseWheelEvent, new MouseWheelEventHandler(Wheel));
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewMouseDownEvent, new MouseButtonEventHandler(Interrupt));
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewKeyDownEvent, new KeyEventHandler(Interrupt));
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewTouchDownEvent, new EventHandler<TouchEventArgs>(Interrupt));
    }

    private static void Interrupt(object? sender, RoutedEventArgs e) => Stop();

    private static void Wheel(object sender, MouseWheelEventArgs e)
    {
        int lines = SystemParameters.WheelScrollLines;
        if (lines == 0 || e.Delta == 0) return;
        int direction = Math.Sign(e.Delta);
        for (var element = e.OriginalSource as DependencyObject; element is not null;
            element = element is Visual or Visual3D ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element))
        {
            if (element is not ScrollViewer { IsVisible: true, ScrollableHeight: > 0 } viewer) continue;
            bool current = ReferenceEquals(viewer, _moving);
            double origin = current && (_pending || _direction == direction) ? _to : viewer.VerticalOffset;
            bool logical = viewer.CanContentScroll && viewer.ViewportHeight < 25 &&
                viewer.TemplatedParent is ItemsControl items && VirtualizingPanel.GetScrollUnit(items) == ScrollUnit.Item;
            double step = lines < 0 ? viewer.ViewportHeight
                : Math.Min(viewer.ViewportHeight, logical ? lines : 27d * lines);
            double goal = Math.Clamp(origin - step * e.Delta / 120, 0, viewer.ScrollableHeight);
            if (Math.Abs(goal - origin) < .001) continue;
            bool smooth = !logical && Animate && SystemParameters.ClientAreaAnimation &&
                !SystemParameters.HighContrast && e.Delta % 120 == 0;
            e.Handled = true;
            bool pending = current && _pending;
            Stop();
            _moving = viewer;
            viewer.Unloaded += ViewerUnloaded;
            _from = pending ? origin : viewer.VerticalOffset;
            _to = goal;
            _direction = direction;
            if (smooth)
            {
                _started = Stopwatch.GetTimestamp();
                CompositionTarget.Rendering += Step;
            }
            else
            {
                _pending = true;
                viewer.ScrollToVerticalOffset(goal);
                viewer.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () =>
                {
                    if (ReferenceEquals(_moving, viewer) && _pending && _to == goal) Stop();
                });
            }
            return;
        }
    }

    private static void Step(object? sender, EventArgs e)
    {
        if (_moving is not { IsVisible: true } viewer) { Stop(); return; }
        double progress = Math.Min(1, Stopwatch.GetElapsedTime(_started).TotalMilliseconds / 125);
        viewer.ScrollToVerticalOffset(_from + (_to - _from) * (1 - Math.Pow(1 - progress, 3)));
        if (progress >= 1) Stop();
    }

    /// <summary>Moves to a place the way the wheel does.</summary>
    public static void To(ScrollViewer viewer, double offset)
    {
        Stop();
        offset = Math.Clamp(offset, 0, viewer.ScrollableHeight);
        if (!Animate || !SystemParameters.ClientAreaAnimation || SystemParameters.HighContrast) { viewer.ScrollToVerticalOffset(offset); return; }
        _moving = viewer;
        viewer.Unloaded += ViewerUnloaded;
        (_from, _to, _direction, _started) = (viewer.VerticalOffset, offset, 0, Stopwatch.GetTimestamp());
        CompositionTarget.Rendering += Step;
    }

    public static void Reset(ItemsControl list, bool toTop)
    {
        Stop();
        if (toTop) Viewer(list)?.ScrollToTop();
    }

    public static ScrollViewer? Viewer(ItemsControl list)
    {
        list.ApplyTemplate();
        return Find(list);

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

    private static void ViewerUnloaded(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(sender, _moving)) Stop();
    }

    private static void Stop()
    {
        if (_moving is null) return;
        _moving.Unloaded -= ViewerUnloaded;
        _moving = null;
        _pending = false;
        CompositionTarget.Rendering -= Step;
    }
}
