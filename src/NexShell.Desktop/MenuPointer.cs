using System.Windows;
using System.Windows.Input;

namespace NexShell.Desktop;

/// <summary>Real pointer movement over a menu row takes the lead back from the keyboard. A row sliding under a resting pointer does not.</summary>
public static class MenuPointer
{
    [ThreadStatic] private static Point? _last;

    public static readonly DependencyProperty LeadsProperty = DependencyProperty.RegisterAttached("Leads", typeof(bool), typeof(MenuPointer),
        new PropertyMetadata(false, (target, e) =>
        {
            if (target is not UIElement row) return;
            row.MouseMove -= Moved;
            if ((bool)e.NewValue) row.MouseMove += Moved;
        }));

    public static bool GetLeads(DependencyObject row) => (bool)row.GetValue(LeadsProperty);
    public static void SetLeads(DependencyObject row, bool value) => row.SetValue(LeadsProperty, value);

    private static void Moved(object sender, MouseEventArgs e)
    {
        if (sender is not UIElement row || PresentationSource.FromVisual(row) is null) return;
        var point = row.PointToScreen(e.GetPosition(row));
        if (_last == point) return;
        _last = point;
        FocusCue.Current.ShowForKeyboard(false);
        // Arrow keys continue from the row under the pointer.
        if (row.Focusable && Window.GetWindow(row)?.IsActive == true) row.Focus();
    }
}
