using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace NexShell.Desktop;

/// <summary>
/// Marks running playback with one calm wave. It reads the reported playback state only and makes no
/// claim about the sound; paused playback leaves four resting dots.
/// </summary>
public sealed class IslandBars : FrameworkElement
{
    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(
        nameof(Brush), typeof(Brush), typeof(IslandBars), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));
    private static readonly double[] Tall = [.62, 1, .78, .5];
    private readonly ScaleTransform[] _bars = [.. Tall.Select(_ => new ScaleTransform())];
    private bool _playing, _motion, _running;

    public IslandBars()
    {
        IsHitTestVisible = false;
        IsVisibleChanged += (_, _) => Run();
    }

    public Brush Brush { get => (Brush)GetValue(BrushProperty); set => SetValue(BrushProperty, value); }

    public void Set(bool playing, bool motion)
    {
        if ((_playing, _motion) == (playing, motion)) return;
        (_playing, _motion) = (playing, motion);
        Run();
    }

    private double Rest(int bar) => _playing ? Tall[bar] : Math.Min(1, Thickness / Math.Max(1, Height));
    private double Thickness => Width / 7 * 1.15;

    private void Run()
    {
        bool run = _playing && _motion && IsVisible;
        if (run && _running) return;
        for (int i = 0; i < _bars.Length; i++)
        {
            double from = _bars[i].ScaleY, rest = Rest(i);
            _bars[i].ScaleY = rest;
            DoubleAnimation? animation = null;
            if (run)
                animation = new DoubleAnimation(rest, rest * .38, TimeSpan.FromMilliseconds(620))
                {
                    AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromMilliseconds(-155 * i),
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
            else if (_motion && IsVisible && Math.Abs(from - rest) > .01) animation = Motion.Curve(from, rest, 220);
            // A slow wave stays smooth at half the usual rate and keeps the Island cheap during hours of music.
            if (animation is not null) Timeline.SetDesiredFrameRate(animation, 30);
            _bars[i].BeginAnimation(ScaleTransform.ScaleYProperty, animation);
        }
        _running = run;
    }

    protected override void OnRender(DrawingContext draw)
    {
        double width = Thickness, gap = (ActualWidth - 4 * width) / 3;
        for (int i = 0; i < _bars.Length; i++)
        {
            _bars[i].CenterY = ActualHeight / 2;
            draw.PushTransform(_bars[i]);
            draw.DrawRoundedRectangle(Brush, null, new Rect(i * (width + gap), 0, width, ActualHeight), width / 2, width / 2);
            draw.Pop();
        }
    }
}

/// <summary>Elapsed share of the focus timer. A paused timer shows two bars inside the ring.</summary>
public sealed class IslandRing : FrameworkElement
{
    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(
        nameof(Brush), typeof(Brush), typeof(IslandRing), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(
        nameof(Track), typeof(Brush), typeof(IslandRing), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    private double _value;
    private bool _paused;

    public Brush Brush { get => (Brush)GetValue(BrushProperty); set => SetValue(BrushProperty, value); }
    public Brush? Track { get => (Brush?)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public double Stroke { get; set; } = 2.5;

    public void Set(double value, bool paused)
    {
        value = Math.Clamp(value, 0, 1);
        if (Math.Abs(_value - value) < .0005 && _paused == paused) return;
        (_value, _paused) = (value, paused);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext draw)
    {
        double size = Math.Min(ActualWidth, ActualHeight), radius = (size - Stroke) / 2;
        if (radius <= 0) return;
        var middle = new Point(ActualWidth / 2, ActualHeight / 2);
        draw.DrawEllipse(null, new Pen(Track, Stroke), middle, radius, radius);
        var pen = new Pen(Brush, Stroke) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        double left = 1 - _value;
        if (left > .999) draw.DrawEllipse(null, pen, middle, radius, radius);
        else if (left > .001)
        {
            // The remaining time shrinks clockwise toward twelve o'clock.
            double angle = _value * 2 * Math.PI;
            var arc = new StreamGeometry();
            using (var path = arc.Open())
            {
                path.BeginFigure(new Point(middle.X + radius * Math.Sin(angle), middle.Y - radius * Math.Cos(angle)), false, false);
                path.ArcTo(new Point(middle.X, middle.Y - radius), new Size(radius, radius), 0, left > .5, SweepDirection.Clockwise, true, true);
            }
            draw.DrawGeometry(null, pen, arc);
        }
        if (!_paused || size > 30) return;
        double bar = size * .11, tall = size * .32;
        draw.DrawRectangle(Brush, null, new Rect(middle.X - bar * 1.5, middle.Y - tall / 2, bar, tall));
        draw.DrawRectangle(Brush, null, new Rect(middle.X + bar * .5, middle.Y - tall / 2, bar, tall));
    }
}
