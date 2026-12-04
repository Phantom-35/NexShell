using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NexShell.Desktop;

// The device, rather than a click, owns IsChecked. The Click still issues a
// request through the usual mouse, keyboard and accessibility paths.
public sealed class ReportedSwitch : CheckBox
{
    private TranslateTransform? _thumbOffset;

    protected override void OnToggle() => RaiseEvent(new RoutedEventArgs(RequestedEvent));

    public static readonly RoutedEvent RequestedEvent = EventManager.RegisterRoutedEvent(
        nameof(Requested), RoutingStrategy.Direct, typeof(RoutedEventHandler), typeof(ReportedSwitch));
    public event RoutedEventHandler Requested
    {
        add => AddHandler(RequestedEvent, value);
        remove => RemoveHandler(RequestedEvent, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _thumbOffset = null;
        if (GetTemplateChild("Thumb") is FrameworkElement thumb)
            thumb.RenderTransform = _thumbOffset = new TranslateTransform();
        MoveThumb(false);
    }

    protected override void OnChecked(RoutedEventArgs e) { base.OnChecked(e); MoveThumb(true); }
    protected override void OnUnchecked(RoutedEventArgs e) { base.OnUnchecked(e); MoveThumb(true); }
    protected override void OnIndeterminate(RoutedEventArgs e) { base.OnIndeterminate(e); MoveThumb(true); }

    private void MoveThumb(bool animate)
    {
        if (_thumbOffset is not { } offset) return;
        double from = offset.X;
        double to = IsChecked switch { true => 18, false => 0, null => 9 };
        offset.BeginAnimation(TranslateTransform.XProperty, null);
        offset.X = to;
        if (animate && Equals(TryFindResource("InterfaceMotion"), "animate") && Math.Abs(from - to) > .01)
            offset.BeginAnimation(TranslateTransform.XProperty, Motion.Curve(from, to, 155));
    }
}
