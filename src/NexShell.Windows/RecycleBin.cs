using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NexShell.Windows;

/// <summary>The recycle bin of Windows. Emptying always shows the question of Windows itself.</summary>
public static class RecycleBin
{
    /// <summary>Null when Windows does not answer. A sleeping drive can make this slow, so never ask on the UI thread.</summary>
    public static bool? HasItems()
    {
        var info = new Info { Size = Marshal.SizeOf<Info>() };
        return SHQueryRecycleBinW(null, ref info) >= 0 ? info.Items > 0 : null;
    }

    public static bool Open()
    {
        try
        {
            using var shell = Process.Start(new ProcessStartInfo(LocalProgram.Explorer, "shell:RecycleBinFolder") { UseShellExecute = true });
            return true;
        }
        catch (Win32Exception) { return false; }
    }

    public static void AskToEmpty(nint owner) => _ = SHEmptyRecycleBinW(owner, null, 0);

    [StructLayout(LayoutKind.Sequential)] private struct Info { public int Size; public long Bytes, Items; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHQueryRecycleBinW(string? root, ref Info info);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHEmptyRecycleBinW(nint owner, string? root, uint flags);
}
