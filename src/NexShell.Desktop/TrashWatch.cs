using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace NexShell.Desktop;

/// <summary>Windows says when something enters or leaves the recycle bin. Asking again and again would wake sleeping drives.</summary>
internal sealed class TrashWatch : IDisposable
{
    private const int Changed = 0x8000 + 41;
    private readonly HwndSource _window = new(new HwndSourceParameters("NexShell recycle bin") { ParentWindow = new nint(-3), WindowStyle = 0 });
    private readonly DispatcherTimer _settle = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly uint _registration;

    public TrashWatch(Action changed)
    {
        _settle.Tick += (_, _) => { _settle.Stop(); changed(); };
        _window.AddHook((nint window, int message, nint first, nint second, ref bool handled) =>
        {
            if (message != Changed) return 0;
            handled = true;
            _settle.Stop();
            _settle.Start();
            return 0;
        });
        var folder = new Guid("B7534046-3ECB-4C18-BE4E-64CD4CB7D6AC");
        if (SHGetKnownFolderIDList(in folder, 0, 0, out nint bin) < 0) return;
        try
        {
            var entry = new Entry { Item = bin, Recursive = 1 };
            // Created, deleted, updated: files and folders. Reported by the file system and by the shell.
            _registration = SHChangeNotifyRegister(_window.Handle, 3, 0x2 | 0x4 | 0x8 | 0x10 | 0x1000 | 0x2000, Changed, 1, in entry);
        }
        finally { Marshal.FreeCoTaskMem(bin); }
    }

    public void Dispose()
    {
        _settle.Stop();
        if (_registration != 0) _ = SHChangeNotifyDeregister(_registration);
        _window.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)] private struct Entry { public nint Item; public int Recursive; }
    [DllImport("shell32.dll")] private static extern int SHGetKnownFolderIDList(in Guid folder, uint flags, nint token, out nint list);
    [DllImport("shell32.dll")] private static extern uint SHChangeNotifyRegister(nint window, int sources, int events, uint message, int count, in Entry entry);
    [DllImport("shell32.dll")] private static extern bool SHChangeNotifyDeregister(uint registration);
}
