using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>Brings Dock and Island back at the edge while a window fills the display through the green button.</summary>
internal sealed class EdgePeek : IDisposable
{
    private readonly DispatcherTimer _watch = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(80) };
    private readonly Action<bool> _dock, _island;
    private bool _below, _above;
    private int _awayBelow, _awayAbove;

    public EdgePeek(Action<bool> dock, Action<bool> island)
    {
        (_dock, _island) = (dock, island);
        _watch.Tick += (_, _) => Look();
        _watch.Start();
    }

    private void Look()
    {
        nint front = NativeWindows.ForegroundWindow;
        bool own = front != 0 && CaptionWindows.ProcessOf(front) == (uint)Environment.ProcessId;
        if (NativeWindows.PointerPosition is not { } point || !own && !CaptionWindows.Fills(front)) { Set(false, false); return; }
        if (own && !_below && !_above) return;
        var display = NativeWindows.MonitorBounds(front);
        Set(Keep(_below, CaptionModel.AtEdge(display, point, bottom: true, _below), ref _awayBelow),
            Keep(_above, CaptionModel.AtEdge(display, point, bottom: false, _above), ref _awayAbove));
    }

    // A short grace period, so that crossing a gap does not close anything.
    private static bool Keep(bool shown, bool near, ref int away)
    {
        away = near ? 0 : away + 1;
        return near || shown && (away < 6 || NativeWindows.PointerButtonDown || NativeWindows.PointerOnOverlay);
    }

    private void Set(bool below, bool above)
    {
        if (_below != below) { _below = below; _dock(below); }
        if (_above != above) { _above = above; _island(above); }
    }

    public void Dispose() { _watch.Stop(); Set(false, false); }
}
