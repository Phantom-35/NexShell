using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

// Support for the settings captures: a synthetic scene behind the window, and a copy of the composed screen.
internal static partial class DesktopPreviewProbe
{
    public static Window SettingsBackdrop(Window front)
    {
        var behind = new Window
        {
            Title = "NexShell QA — synthetic wallpaper", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false, ShowActivated = false, Topmost = true, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = 0, Top = 0, Content = new CaptureWallpaper()
        };
        behind.Show();
        behind.WindowState = WindowState.Maximized;
        front.WindowState = WindowState.Normal;
        front.Left = SystemParameters.WorkArea.Left + 80;
        front.Top = SystemParameters.WorkArea.Top + 40;
        return behind;
    }

    public static void SaveScreen(Window window, string path)
    {
        RequireSoftText(Path.GetFileName(path), window);
        if (!GetWindowRect(new WindowInteropHelper(window).Handle, out var bounds)) return;
        if (CopyScreen(bounds.Left - 24, bounds.Top - 24, bounds.Right - bounds.Left + 48, bounds.Bottom - bounds.Top + 48) is not { } image || IsBlack(image))
        {
            Console.Error.WriteLine($"The screen could not be copied for {Path.GetFileName(path)}.");
            return;
        }
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using var output = File.Create(path);
        png.Save(output);
    }
}
