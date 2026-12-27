using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace NexShell.Desktop;

/// <summary>
/// Wakes the renderer with every picture of the display while a shape moves. On its own WPF waits on a coarse
/// Windows timer and hands over every second or third picture only.
/// </summary>
internal sealed class FramePulse(UIElement target)
{
    private long _until;
    private int _running, _waiting;

    public void Run(double milliseconds)
    {
        if (milliseconds <= 0) return;
        Interlocked.Exchange(ref _until, Environment.TickCount64 + (long)milliseconds + 60);
        if (Interlocked.Exchange(ref _running, 1) == 1) return;
        new Thread(Beat) { IsBackground = true, Name = "NexShell frame pulse", Priority = ThreadPriority.AboveNormal }.Start();
    }

    private void Beat()
    {
        while (Environment.TickCount64 < Interlocked.Read(ref _until) && !target.Dispatcher.HasShutdownStarted)
        {
            if (DwmFlush() != 0) Thread.Sleep(8);
            // A busy interface gets one request, not a queue of them.
            if (Interlocked.Exchange(ref _waiting, 1) == 0)
                target.Dispatcher.BeginInvoke(DispatcherPriority.Render, () => { Interlocked.Exchange(ref _waiting, 0); target.InvalidateVisual(); });
        }
        Interlocked.Exchange(ref _running, 0);
    }

    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
}
