using System.ComponentModel;
using System.Runtime.InteropServices;

namespace NexShell.Windows;

/// <summary>
/// A bare window that only carries composition visuals. WPF would take the layered style away again, which
/// <see cref="LetClicksThrough"/> needs.
/// </summary>
public sealed class PassiveWindow : IDisposable
{
    // No activate, no redirection bitmap, tool, transparent, topmost.
    private const uint Style = 0x08000000 | 0x00200000 | 0x80 | 0x20 | 8, Layered = 0x00080000;
    private const string Class = "NexShell.Passive";
    private delegate nint Procedure(nint window, uint message, nint first, nint second);
    // Kept for the whole process, because Windows calls it for every window of the class.
    private static readonly Procedure Shared = Receive;
    private static readonly Dictionary<nint, PassiveWindow> Windows = [];
    private static readonly Lock Gate = new();
    private static bool _registered;
    private readonly Action<nint>? _placing;

    /// <param name="placing">Sees WM_WINDOWPOSCHANGING with its data and may change it.</param>
    public PassiveWindow(string title, Action<nint>? placing = null)
    {
        _placing = placing;
        nint instance = GetModuleHandleW(null);
        lock (Gate)
        {
            if (!_registered)
            {
                var type = new WindowClass { Size = Marshal.SizeOf<WindowClass>(), Procedure = Marshal.GetFunctionPointerForDelegate(Shared), Instance = instance, Name = Class };
                if (RegisterClassExW(in type) == 0) throw new Win32Exception();
                _registered = true;
            }
        }
        Handle = CreateWindowExW(Style, Class, title, 0x80000000, 0, 0, 2, 2, 0, 0, instance, 0);
        if (Handle == 0) throw new Win32Exception();
        lock (Gate) Windows[Handle] = this;
    }

    private nint _owner;

    /// <summary>Keep a passive layer in the same activation group as its content.</summary>
    public void SetOwner(nint owner)
    {
        if (Handle == 0 || _owner == owner) return;
        const int OwnerIndex = -8; // GWLP_HWNDPARENT for a top-level window
        Marshal.SetLastPInvokeError(0);
        if (SetWindowLongPtrW(Handle, OwnerIndex, owner) != 0 || Marshal.GetLastPInvokeError() == 0)
            _owner = owner;
    }

    private bool _through;

    /// <summary>
    /// Clicks reach other programs below only while a window is layered and transparent at once. HTTRANSPARENT ends at
    /// the own thread. Needed as soon as the window is larger than what it shows. A layered window now and then shows
    /// its picture one frame later, so a window that fits its picture does without.
    /// </summary>
    public void LetClicksThrough(bool through)
    {
        if (_through == through || Handle == 0) return;
        _ = SetWindowLongPtrW(Handle, -20, (nint)(through ? Style | Layered : Style));
        if (through && !SetLayeredWindowAttributes(Handle, 0, 255, 2)) throw new Win32Exception();
        _through = through;
    }

    public nint Handle { get; private set; }
    public bool IsDisposed => Handle == 0;

    private static nint Receive(nint window, uint message, nint first, nint second)
    {
        if (message == 0x0084) return -1; // WM_NCHITTEST: HTTRANSPARENT
        if (message == 0x0021) return 3; // WM_MOUSEACTIVATE: MA_NOACTIVATE
        PassiveWindow? owner;
        lock (Gate)
        {
            _ = Windows.TryGetValue(window, out owner);
            if (message == 0x0082) _ = Windows.Remove(window); // WM_NCDESTROY
        }
        if (message == 0x0046) owner?._placing?.Invoke(second); // WM_WINDOWPOSCHANGING
        if (message == 0x0082 && owner is not null) owner.Handle = 0;
        return DefWindowProcW(window, message, first, second);
    }

    public void Dispose()
    {
        if (Handle != 0) _ = DestroyWindow(Handle);
        Handle = 0;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct WindowClass
    {
        public int Size; public uint Style; public nint Procedure; public int Extra, WindowExtra; public nint Instance, Icon, Cursor, Background;
        public string? Menu; public string Name; public nint SmallIcon;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClassExW(in WindowClass type);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint CreateWindowExW(uint extended, string type, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint data);
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetWindowLongPtrW(nint window, int index, nint value);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetLayeredWindowAttributes(nint window, uint key, byte alpha, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint DefWindowProcW(nint window, uint message, nint first, nint second);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint window);
}
