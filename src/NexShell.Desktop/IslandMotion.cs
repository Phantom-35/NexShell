using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace NexShell.Desktop;

/// <summary>A damped spring over a fixed duration. It settles exactly on its target.</summary>
internal sealed class IslandSpring(double damping, double speed) : IEasingFunction
{
    public static readonly IslandSpring Open = new(.75, 9.6), Close = new(.92, 8.5);
    // Rise with the width, with almost no vertical overshoot at the lower edge.
    public static readonly IslandSpring Height = new(.94, 10.5);

    public double Ease(double time)
    {
        double value = At(time), rest = At(1);
        return value + (1 - rest) * time;
    }

    private double At(double time)
    {
        double swing = speed * Math.Sqrt(1 - damping * damping);
        return 1 - Math.Exp(-damping * speed * time) * (Math.Cos(swing * time) + damping * speed / swing * Math.Sin(swing * time));
    }
}

internal static class IslandMotion
{
    public const double Open = 400, Close = 280, Change = 300;

    /// <summary>
    /// Bounds in a frame that does not move against the target. Open content rests around the middle of the
    /// window, compact content travels with the left edge of the Island.
    /// </summary>
    public static Rect? Bounds(FrameworkElement element, FrameworkElement frame, bool centered)
    {
        if (!element.IsVisible || element.ActualHeight < 1 || !element.IsDescendantOf(frame)) return null;
        var bounds = element.TransformToAncestor(frame).TransformBounds(new Rect(element.RenderSize));
        if (centered) bounds.Offset(-frame.ActualWidth / 2, 0);
        return bounds;
    }

    /// <summary>Carries an element from where its counterpart was a moment ago to its own place.</summary>
    public static void Fly(FrameworkElement element, Rect from, FrameworkElement frame, bool centered, double milliseconds, IEasingFunction spring)
    {
        element.RenderTransform = Transform.Identity;
        if (milliseconds <= 0 || Bounds(element, frame, centered) is not { } to) return;
        var scale = new ScaleTransform();
        var move = new TranslateTransform();
        element.RenderTransformOrigin = new Point();
        element.RenderTransform = new TransformGroup { Children = { scale, move } };
        double ratio = from.Height / to.Height;
        Run(scale, ScaleTransform.ScaleXProperty, ratio, 1);
        Run(scale, ScaleTransform.ScaleYProperty, ratio, 1);
        Run(move, TranslateTransform.XProperty, from.X - to.X, 0);
        Run(move, TranslateTransform.YProperty, from.Y - to.Y, 0);

        void Run(Animatable target, DependencyProperty property, double start, double end) =>
            target.BeginAnimation(property, new DoubleAnimation(start, end, TimeSpan.FromMilliseconds(milliseconds))
                { EasingFunction = spring, FillBehavior = FillBehavior.Stop });
    }

    /// <summary>Lets content arrive shortly after the shape has made room for it.</summary>
    public static void Reveal(UIElement element, double delay, double milliseconds, double rise)
    {
        element.BeginAnimation(UIElement.OpacityProperty, null);
        if (milliseconds <= 0) return;
        element.BeginAnimation(UIElement.OpacityProperty, Late(0, 1));
        if (rise == 0) return;
        var move = new TranslateTransform();
        element.RenderTransform = move;
        move.BeginAnimation(TranslateTransform.YProperty, Late(rise, 0));

        DoubleAnimationUsingKeyFrames Late(double from, double to) => new()
        {
            FillBehavior = FillBehavior.Stop,
            KeyFrames =
            [
                new DiscreteDoubleKeyFrame(from, TimeSpan.Zero),
                new DiscreteDoubleKeyFrame(from, TimeSpan.FromMilliseconds(delay)),
                new EasingDoubleKeyFrame(to, TimeSpan.FromMilliseconds(delay + milliseconds), new CubicEase { EasingMode = EasingMode.EaseOut })
            ]
        };
    }
}

/// <summary>Gives its content a short, physical press without moving the hit target.</summary>
public sealed class IslandPress : Decorator
{
    public static readonly DependencyProperty PressedProperty = DependencyProperty.Register(
        nameof(Pressed), typeof(bool), typeof(IslandPress), new PropertyMetadata(false, (target, _) => ((IslandPress)target).Paint()));
    public static readonly DependencyProperty MotionModeProperty = DependencyProperty.Register(
        nameof(MotionMode), typeof(string), typeof(IslandPress), new PropertyMetadata("static"));
    private readonly ScaleTransform _scale = new();

    public IslandPress()
    {
        RenderTransformOrigin = new Point(.5, .5);
        RenderTransform = _scale;
    }

    public bool Pressed { get => (bool)GetValue(PressedProperty); set => SetValue(PressedProperty, value); }
    public string MotionMode { get => (string)GetValue(MotionModeProperty); set => SetValue(MotionModeProperty, value); }
    public double Depth { get; set; } = .965;

    private void Paint()
    {
        if (MotionMode != "animate") return;
        double from = _scale.ScaleX, to = Pressed ? Depth : 1;
        // Released at the current size: a quick click still shows a full, soft return.
        if (!Pressed) from = Math.Min(from, 1 - (1 - Depth) * .6);
        var animation = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(Pressed ? 90 : 320))
            { EasingFunction = Pressed ? new CubicEase { EasingMode = EasingMode.EaseOut } : IslandSpring.Open };
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }
}

/// <summary>
/// Gives its child the size it wants and keeps it centred. A regular panel would cut the content while
/// the Island is still growing, including the clock on its way out of the header.
/// </summary>
public sealed class IslandStage : Panel
{
    protected override Size MeasureOverride(Size available)
    {
        foreach (UIElement child in InternalChildren) child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return new Size();
    }

    protected override Size ArrangeOverride(Size final)
    {
        foreach (UIElement child in InternalChildren)
            child.Arrange(new Rect(new Point(Math.Round((final.Width - child.DesiredSize.Width) / 2), 0), child.DesiredSize));
        // Only the lower edge cuts: the actions below never lie across the content, while clock and cover may still fly in from above.
        Clip = new RectangleGeometry(new Rect(-1000, -1000, final.Width + 2000, final.Height + 1000));
        return final;
    }
}
