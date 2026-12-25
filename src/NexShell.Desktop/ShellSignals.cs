using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace NexShell.Desktop;

/// <summary>Invisible top-level window for messages that Windows only sends to real windows.</summary>
internal sealed class ShellSignals : IDisposable
{
    private readonly HwndSource _source = new(new HwndSourceParameters("NexShell signals")
        { Width = 0, Height = 0, WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x08000080 });
    private readonly DispatcherTimer _settle = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly uint _shell = RegisterWindowMessageW("SHELLHOOK");
    private readonly bool _hooked;

    public event Action? DevicesChanged;
    public event Action<nint>? AttentionRequested;

    public ShellSignals()
    {
        _source.AddHook(Message);
        _hooked = RegisterShellHookWindow(_source.Handle);
        _settle.Tick += (_, _) => { _settle.Stop(); DevicesChanged?.Invoke(); };
    }

    private nint Message(nint window, int message, nint wparam, nint lparam, ref bool handled)
    {
        if (message == 0x0219 && wparam is 0x0007 or 0x8000 or 0x8004) // Nodes changed, arrival, removal
        {
            _settle.Stop();
            _settle.Start();
        }
        else if (message == _shell && wparam == 0x8006) AttentionRequested?.Invoke(lparam); // HSHELL_FLASH
        return 0;
    }

    public void Dispose()
    {
        _settle.Stop();
        if (_hooked) _ = DeregisterShellHookWindow(_source.Handle);
        _source.Dispose();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessageW(string name);
    [DllImport("user32.dll")] private static extern bool RegisterShellHookWindow(nint window);
    [DllImport("user32.dll")] private static extern bool DeregisterShellHookWindow(nint window);
}
