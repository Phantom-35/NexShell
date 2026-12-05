using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using NexShell.Desktop;
using NexShell.Windows;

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
            var search = PointAt(query);
            _ = SetCursorPos(search.X, search.Y);
            mouse_event(0x0002, 0, 0, 0, 0);
            mouse_event(0x0004, 0, 0, 0, 0);
            await Until(() => window.IsActive && query.IsKeyboardFocused &&
                NativeWindows.ForegroundWindow == new WindowInteropHelper(window).Handle,
                "The focus fixture did not receive foreground and search focus.");
            FocusCue.Current.ShowForKeyboard(false);
            KeyboardInput[] keys = [KeyStroke(0x10, 0), KeyStroke(0x09, 0), KeyStroke(0x09, 2), KeyStroke(0x10, 2)];
            if (SendInput((uint)keys.Length, keys, Marshal.SizeOf<KeyboardInput>()) != keys.Length)
                throw new InvalidOperationException($"Windows rejected the keyboard probe ({Marshal.GetLastPInvokeError()}).");
            await Until(() => FocusCue.Current.Keyboard && !query.IsKeyboardFocused,
                "Tab did not move focus with the keyboard cue enabled.");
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

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct KeyboardInput
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort VirtualKey;
        [FieldOffset(12)] public uint Flags;
    }

    private static KeyboardInput KeyStroke(ushort key, uint flags) => new() { Type = 1, VirtualKey = key, Flags = flags };

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, KeyboardInput[] events, int size);
}
