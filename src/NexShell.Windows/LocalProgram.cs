using System.Diagnostics;
using NexShell.Core;

namespace NexShell.Windows;

public static class LocalProgram
{
    public static string Explorer => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

    public static bool IsAvailable(string path)
    {
        return AppSettings.IsExecutablePath(path)
            && new DriveInfo(path[..3]).DriveType is DriveType.Fixed or DriveType.Removable or DriveType.Ram
            && File.Exists(path);
    }

    public static void Launch(string path)
    {
        if (!IsAvailable(path))
            throw new FileNotFoundException("Die ausgewählte lokale App ist nicht verfügbar.");

        using var process = Process.Start(new ProcessStartInfo(path)
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(path)!
        });
    }

    public static MemoryStream? ReadIcon(string path)
    {
        if (!IsAvailable(path))
            return null;
        using var icon = Icon.ExtractAssociatedIcon(path);
        if (icon is null)
            return null;
        using var bitmap = icon.ToBitmap();
        var image = new MemoryStream();
        try
        {
            bitmap.Save(image, System.Drawing.Imaging.ImageFormat.Png);
            image.Position = 0;
            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }
}
