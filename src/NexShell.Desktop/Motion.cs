using System.Windows.Media.Animation;

namespace NexShell.Desktop;

internal static class Motion
{
    public static DoubleAnimation Curve(double from, double to, double milliseconds) =>
        new(from, to, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
}
