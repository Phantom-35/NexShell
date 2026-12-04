using System.ComponentModel;
using System.Windows.Input;

namespace NexShell.Desktop;

public sealed class FocusCue : INotifyPropertyChanged
{
    [ThreadStatic] private static FocusCue? _current;
    public static FocusCue Current => _current ??= new();

    private bool _keyboard;
    public bool Keyboard => _keyboard;
    public event PropertyChangedEventHandler? PropertyChanged;

    private FocusCue() => InputManager.Current.PreProcessInput += BeforeInput;

    private void BeforeInput(object sender, PreProcessInputEventArgs e)
    {
        var input = e.StagingItem.Input;
        switch (input)
        {
            case MouseButtonEventArgs { ButtonState: MouseButtonState.Pressed }:
            case TouchEventArgs { RoutedEvent: var touch } when touch == System.Windows.UIElement.PreviewTouchDownEvent:
            case StylusDownEventArgs:
                ShowForKeyboard(false);
                break;
            case KeyEventArgs key when key.RoutedEvent == System.Windows.Input.Keyboard.PreviewKeyDownEvent &&
                key.Key is Key.Tab or Key.Left or Key.Up or Key.Right or Key.Down or Key.Home or Key.End or
                Key.PageUp or Key.PageDown or Key.Enter or Key.Space or Key.Escape or Key.F10 or Key.Apps or Key.System:
                ShowForKeyboard(true);
                break;
        }
    }

    internal void ShowForKeyboard(bool keyboard)
    {
        if (_keyboard == keyboard) return;
        _keyboard = keyboard;
        PropertyChanged?.Invoke(this, new(nameof(Keyboard)));
    }
}
