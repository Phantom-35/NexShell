using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using NexShell.Desktop;

internal static partial class DesktopPreviewProbe
{
    public static int RunFocus(Application app) => Run(app, async () =>
    {
        var launcher = new AppLibrary(_ => false, _ => false);
        var window = new Window
        {
            Width = 480, Height = 380, Topmost = true, Content = launcher,
            Title = "NexShell QA — focus", ShowInTaskbar = false
        };
        if (!GetCursorPos(out var cursor)) throw new InvalidOperationException("Interactive desktop unavailable.");
        try
        {
            window.Show();
            window.Activate();
            var power = (Button)launcher.FindName("PowerButton");
            var query = (TextBox)launcher.FindName("Query");
            var box = (Border)power.Template.FindName("Hit", power);
            await Task.Delay(180);
            if (WindowFromPoint(PointAt(power)) != new WindowInteropHelper(window).Handle)
                throw new InvalidOperationException("Neutral focus fixture is covered.");
            query.Focus();
            FocusCue.Current.ShowForKeyboard(false);
            keybd_event(0x10, 0, 0, 0);
            keybd_event(0x09, 0, 0, 0);
            keybd_event(0x09, 0, 2, 0);
            keybd_event(0x10, 0, 2, 0);
            await Until(() => FocusCue.Current.Keyboard && !query.IsKeyboardFocused, "Tab was not classed as keyboard navigation.");
            power.Focus();
            await Until(() => power.IsKeyboardFocused && Ring(), "Keyboard focus did not produce the themed focus outline.");

            var location = PointAt(power);
            _ = SetCursorPos(location.X, location.Y);
            mouse_event(0x0002, 0, 0, 0, 0);
            mouse_event(0x0004, 0, 0, 0, 0);
            await Until(() => !FocusCue.Current.Keyboard, "Mouse click was not classed as pointer input.");
            var elsewhere = PointAt(query);
            _ = SetCursorPos(elsewhere.X, elsewhere.Y);
            await Until(() => !power.IsMouseOver && !Ring(), "Click left a focus outline after moving the pointer away.");
            if (!power.IsKeyboardFocused)
                throw new InvalidOperationException("The product removed functional keyboard focus after a click.");
            Console.WriteLine("PASS real Tab and pointer click on Power: keyboard-only border and unchanged functional focus.");
            bool Ring() => box.BorderBrush is SolidColorBrush brush && brush.Color.A != 0;
        }
        finally
        {
            window.Close();
            SetCursorPos(cursor.X, cursor.Y);
        }

        static NativePoint PointAt(FrameworkElement element)
        {
            var point = element.PointToScreen(new Point(element.ActualWidth / 2, element.ActualHeight / 2));
            return new((int)point.X, (int)point.Y);
        }
    });

    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, nuint extra);
}
