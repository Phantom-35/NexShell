using System.Windows.Media.Imaging;

namespace NexShell.Desktop;

internal static class Brand
{
    public static readonly Uri IconUri = new("pack://application:,,,/NexShell;component/Assets/NexShell.ico");

    public static System.Drawing.Icon TrayIcon()
    {
        using var stream = System.Windows.Application.GetResourceStream(IconUri).Stream;
        using var icon = new System.Drawing.Icon(stream, 20, 20);
        return (System.Drawing.Icon)icon.Clone();
    }

    public static BitmapFrame WindowIcon() => BitmapFrame.Create(IconUri);
}
