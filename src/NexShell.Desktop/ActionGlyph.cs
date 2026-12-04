using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace NexShell.Desktop;

public sealed class ActionGlyph : ContentPresenter
{
    public static readonly DependencyProperty HoveredProperty = DependencyProperty.Register(
        nameof(Hovered), typeof(bool), typeof(ActionGlyph), new PropertyMetadata(false, StateChanged));
    public static readonly DependencyProperty PressedProperty = DependencyProperty.Register(
        nameof(Pressed), typeof(bool), typeof(ActionGlyph), new PropertyMetadata(false, StateChanged));
    public static readonly DependencyProperty MotionModeProperty = DependencyProperty.Register(
        nameof(MotionMode), typeof(string), typeof(ActionGlyph), new PropertyMetadata("static", StateChanged));
    private static readonly DropShadowEffect Glow = CreateGlow();
    private readonly ScaleTransform _scale = new(1, 1);
    private bool _wasPressed;

    public ActionGlyph()
    {
        RenderTransformOrigin = new Point(.5, .5);
        RenderTransform = _scale;
        Opacity = .86;
        IsHitTestVisible = false;
    }

    public bool Hovered { get => (bool)GetValue(HoveredProperty); set => SetValue(HoveredProperty, value); }
    public bool Pressed { get => (bool)GetValue(PressedProperty); set => SetValue(PressedProperty, value); }
    public string MotionMode { get => (string)GetValue(MotionModeProperty); set => SetValue(MotionModeProperty, value); }

    private static DropShadowEffect CreateGlow()
    {
        var glow = new DropShadowEffect { Color = Colors.White, BlurRadius = 11, ShadowDepth = 0, Opacity = .48,
            RenderingBias = RenderingBias.Performance };
        glow.Freeze();
        return glow;
    }

    private static void StateChanged(DependencyObject target, DependencyPropertyChangedEventArgs _) =>
        ((ActionGlyph)target).Paint();

    private void Paint()
    {
        bool animate = MotionMode == "animate" && !SystemParameters.HighContrast;
        bool highlight = Hovered && !Pressed;
        double scale = Pressed ? .89 : highlight ? 1.095 : 1;
        double duration = !animate ? 0 : Pressed ? 72 : 145;
        bool release = _wasPressed && !Pressed;
        _wasPressed = Pressed;
        SetScale(ScaleTransform.ScaleXProperty, animate ? scale : 1, duration, release);
        SetScale(ScaleTransform.ScaleYProperty, animate ? scale : 1, duration, release);
        Set(this, OpacityProperty, Pressed ? .67 : highlight ? 1 : .86, duration);
        Effect = highlight && !SystemParameters.HighContrast ? Glow : null;
    }

    private void SetScale(DependencyProperty property, double value, double milliseconds, bool release)
    {
        double from = (double)_scale.GetValue(property);
        _scale.BeginAnimation(property, null);
        _scale.SetValue(property, value);
        if (milliseconds <= 0 || Math.Abs(from - value) <= .001) return;
        var transition = Motion.Curve(from, value, milliseconds);
        if (release) transition.EasingFunction = new BackEase { Amplitude = .45, EasingMode = EasingMode.EaseOut };
        _scale.BeginAnimation(property, transition);
    }

    private static void Set(UIElement target, DependencyProperty property, double value, double milliseconds)
    {
        double from = (double)target.GetValue(property);
        target.BeginAnimation(property, null);
        target.SetValue(property, value);
        if (milliseconds > 0 && Math.Abs(from - value) > .001)
            target.BeginAnimation(property, Motion.Curve(from, value, milliseconds));
    }
}
