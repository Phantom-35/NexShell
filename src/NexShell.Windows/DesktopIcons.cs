using System.Runtime.InteropServices;
using NexShell.Core;

namespace NexShell.Windows;

/// <summary>
/// Explorer remembers one arrangement of the desktop icons per division of the displays. As soon as the Dock reserves
/// space on another display, it pulls out a different one: other spacing, sometimes even another display.
/// This notes where the icons are before such a change and puts them back afterwards, through the documented folder view.
/// </summary>
public static class DesktopIcons
{
    private static int _run;

    /// <summary>Returns once the places are noted. Watches the following seconds in the background.</summary>
    public static void KeepPlaces()
    {
        int run = Interlocked.Increment(ref _run);
        var noted = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            try { Watch(run, noted); }
            catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException or UnauthorizedAccessException) { }
            finally { noted.Set(); }
        }) { IsBackground = true, Name = "NexShell desktop icons" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        // Explorer may be busy. The setting must not wait for it.
        noted.Wait(400);
    }

    private static void Watch(int run, ManualResetEventSlim noted)
    {
        using var places = Read();
        var before = Areas();
        noted.Set();
        if (places is null) return;
        var known = before;
        int restored = 0;
        long until = NativeWindows.ElapsedMilliseconds + 5000, settled = long.MaxValue;
        while (NativeWindows.ElapsedMilliseconds < until && run == Volatile.Read(ref _run))
        {
            Thread.Sleep(50);
            var now = Areas();
            if (!now.SequenceEqual(known))
            {
                known = now;
                // Explorer moves the icons a moment after the space changed.
                settled = NativeWindows.ElapsedMilliseconds + 80;
                until = settled + 2000;
            }
            if (NativeWindows.ElapsedMilliseconds < settled) continue;
            // A display that came, went or changed its size has its own arrangement.
            if (!known.Select(item => item.Bounds).SequenceEqual(before.Select(item => item.Bounds))) return;
            // An icon behind the Dock would be worse than one at another place.
            places.Aim(before.Zip(known, (old, now) => (old.Bounds ?? old.Work, old.Work.Y, now.Work.Y)).ToArray());
            if (!TaskbarIntegration.IconsFit(places.Points, known.Select(item => item.Work), places.Spacing)) return;
            if (!places.Moved() || NativeWindows.PointerButtonDown) continue;
            places.Restore();
            // Explorer may answer once more. After that its own grid wins.
            if (++restored == 3) return;
            settled = NativeWindows.ElapsedMilliseconds + 300;
        }
    }

    private static (PixelRect? Bounds, PixelRect Work)[] Areas() =>
        NativeWindows.GetDisplays().Select(display => (display.Bounds, display.WorkArea)).ToArray();

    private static Places? Read()
    {
        if (View() is not { } view) return null;
        // With automatic arrangement Explorer decides alone.
        if (view.GetAutoArrange() == 0 || view.ItemCount(2, out int count) != 0 || count is <= 0 or > 2000) return null;
        var places = new Places(view, ListOf(view));
        for (int index = 0; index < count; index++)
        {
            if (view.Item(index, out nint item) != 0 || item == 0) continue;
            if (view.GetItemPosition(item, out var point) == 0) places.Add(item, point);
            else Marshal.FreeCoTaskMem(item);
        }
        return places;
    }

    private static IFolderView? View()
    {
        if (Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")) is not { } type ||
            Activator.CreateInstance(type) is not IShellWindows windows) return null;
        object location = 0, root = null!;
        // SWC_DESKTOP, SWFO_NEEDDISPATCH
        if (windows.FindWindowSW(ref location, ref root, 8, out _, 1, out var desktop) != 0 || desktop is not IServiceProvider services) return null;
        var service = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
        var wanted = typeof(IShellBrowser).GUID;
        if (services.QueryService(ref service, ref wanted, out var browser) != 0 || browser is not IShellBrowser shell) return null;
        return shell.QueryActiveShellView(out var view) == 0 ? view as IFolderView : null;
    }

    private static nint ListOf(IFolderView view) =>
        view is IShellView frame && frame.GetWindow(out nint window) == 0 ? FindWindowExW(window, 0, "SysListView32", null) : 0;

    // LVM_GETITEMSPACING and LVM_SETICONSPACING carry both distances in one number, so they work across processes.
    private static nint SpacingOf(nint list) =>
        list != 0 && SendMessageTimeoutW(list, 0x1033, 0, 0, 2, 500, out nint value) != 0 ? value : 0;

    private sealed class Places(IFolderView view, nint list) : IDisposable
    {
        private readonly nint _spacing = SpacingOf(list);
        private readonly List<nint> _items = [];
        private readonly List<Point> _noted = [];
        private Point[] _points = [];

        public int Spacing => _spacing == 0 ? 100 : (int)(_spacing >> 16) & 0xFFFF;
        public IEnumerable<(int X, int Y)> Points => _points.Select(point => (point.X, point.Y));
        public void Add(nint item, Point point) { _items.Add(item); _noted.Add(point); }
        public void Aim((PixelRect Bounds, int Before, int Now)[] displays) => _points = _noted.Select(point =>
        {
            var (x, y) = TaskbarIntegration.IconPlace((point.X, point.Y), displays);
            return new Point { X = x, Y = y };
        }).ToArray();


        public bool Moved()
        {
            if (_spacing != 0 && SpacingOf(list) is var now && now != 0 && now != _spacing) return true;
            for (int index = 0; index < _items.Count; index++)
                if (view.GetItemPosition(_items[index], out var point) == 0 && (point.X != _points[index].X || point.Y != _points[index].Y)) return true;
            return false;
        }

        public void Restore()
        {
            // Explorer stretches its grid to the free space. The icons would land on other rows.
            if (_spacing != 0) _ = SendMessageTimeoutW(list, 0x1035, 0, _spacing, 2, 500, out _);
            // SVSI_POSITIONITEM moves without touching the selection.
            _ = view.SelectAndPositionItems(_items.Count, _items.ToArray(), _points, 0x80);
        }

        public void Dispose()
        {
            foreach (nint item in _items) Marshal.FreeCoTaskMem(item);
            _items.Clear();
        }
    }

    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }

    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IShellWindows
    {
        void Count(); void Item(); void NewEnum(); void Register(); void RegisterPending(); void Revoke(); void OnNavigate(); void OnActivated();
        [PreserveSig] int FindWindowSW(ref object location, ref object root, int kind, out int window, int options,
            [MarshalAs(UnmanagedType.IDispatch)] out object? dispatch);
    }

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IServiceProvider
    {
        [PreserveSig] int QueryService(ref Guid service, ref Guid wanted, [MarshalAs(UnmanagedType.IUnknown)] out object? found);
    }

    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellBrowser
    {
        void GetWindow(); void ContextSensitiveHelp(); void InsertMenus(); void SetMenu(); void RemoveMenus(); void SetStatusText();
        void EnableModeless(); void TranslateAccelerator(); void BrowseObject(); void GetViewStateStream(); void GetControlWindow(); void SendControlMessage();
        [PreserveSig] int QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object? view);
    }

    [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellView { [PreserveSig] int GetWindow(out nint window); }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindowExW(nint parent, nint after, string type, string? title);
    [DllImport("user32.dll")] private static extern nint SendMessageTimeoutW(nint window, uint message, nint wparam, nint lparam, uint flags, uint timeout, out nint result);

    [ComImport, Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFolderView
    {
        void GetCurrentViewMode(); void SetCurrentViewMode(); void GetFolder();
        [PreserveSig] int Item(int index, out nint item);
        [PreserveSig] int ItemCount(uint flags, out int count);
        void Items(); void GetSelectionMarkedItem(); void GetFocusedItem();
        [PreserveSig] int GetItemPosition(nint item, out Point point);
        void GetSpacing(); void GetDefaultSpacing();
        [PreserveSig] int GetAutoArrange();
        void SelectItem();
        [PreserveSig] int SelectAndPositionItems(int count, [MarshalAs(UnmanagedType.LPArray)] nint[] items, [MarshalAs(UnmanagedType.LPArray)] Point[] points, uint flags);
    }
}
