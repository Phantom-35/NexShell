using System.Runtime.InteropServices;
using System.Windows.Interop;
using NexShell.Core;

namespace NexShell.Desktop;

internal enum HotkeyStatus { Unassigned, Disabled, Registered, Conflict, Unavailable }

internal sealed class Hotkeys(Action<ShortcutAction> invoke) : IDisposable
{
    private const int Message = 0x0312;
    private const uint NoRepeat = 0x4000;
    private readonly Dictionary<ShortcutAction, Shortcut> _registered = [];
    private readonly Dictionary<ShortcutAction, HotkeyStatus> _states = [];
    private HwndSource? _source;
    private (Shortcut Shortcut, bool Enabled)[] _previous = [];

    public IReadOnlyDictionary<ShortcutAction, HotkeyStatus> States => _states;

    public void Update(AppSettings settings, bool retry = false, bool fullscreen = false)
    {
        var wanted = settings.Shortcuts.Select(shortcut => (Shortcut: shortcut, Enabled: Enabled(shortcut.Action, settings) &&
            // Alt and Space belong to a game while it covers the display.
            !(fullscreen && shortcut.Action == ShortcutAction.Find))).ToArray();
        if (!retry && wanted.SequenceEqual(_previous))
            return;

        _previous = wanted;
        var active = wanted.Where(item => item.Enabled).Select(item => item.Shortcut).ToArray();
        var conflicts = active.GroupBy(item => (item.Modifiers, item.Key)).Where(group => group.Count() > 1)
            .SelectMany(group => group).Select(item => item.Action).ToHashSet();
        foreach (var (action, current) in _registered.ToArray())
        {
            if (!active.Contains(current) || conflicts.Contains(action))
            {
                UnregisterHotKey(_source!.Handle, Id(action));
                _registered.Remove(action);
            }
        }

        _states.Clear();
        foreach (var action in Enum.GetValues<ShortcutAction>())
            _states[action] = HotkeyStatus.Unassigned;

        foreach (var (shortcut, enabled) in wanted)
        {
            var action = shortcut.Action;
            if (!enabled)
                _states[action] = HotkeyStatus.Disabled;
            else if (conflicts.Contains(action))
                _states[action] = HotkeyStatus.Conflict;
            else if (_registered.ContainsKey(action))
                _states[action] = HotkeyStatus.Registered;
            else if (RegisterHotKey(Handle(), Id(action), (uint)shortcut.Modifiers | NoRepeat, (uint)shortcut.Key))
            {
                _registered.Add(action, shortcut);
                _states[action] = HotkeyStatus.Registered;
            }
            else
                _states[action] = Marshal.GetLastPInvokeError() == 1409 ? HotkeyStatus.Conflict : HotkeyStatus.Unavailable;
        }
        if (_registered.Count == 0)
            CloseSource();
    }

    private nint Handle()
    {
        if (_source is null)
        {
            _source = new HwndSource(new HwndSourceParameters("NexShell Hotkeys") { ParentWindow = -3 });
            _source.AddHook(OnMessage);
        }
        return _source.Handle;
    }

    private nint OnMessage(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
    {
        if (message != Message)
            return 0;
        var action = (ShortcutAction)((int)wparam - 1);
        if (_registered.ContainsKey(action))
        {
            handled = true;
            invoke(action);
        }
        return 0;
    }

    private static bool Enabled(ShortcutAction action, AppSettings settings) => settings.GlobalShortcuts && action switch
    {
        ShortcutAction.Notch => settings.ShowNotch,
        ShortcutAction.PlayPause or ShortcutAction.Next or ShortcutAction.Previous => settings.ShowNotch && settings.NotchMedia,
        ShortcutAction.Shelf => settings.ShowNotch && settings.Productivity.Shelf,
        ShortcutAction.Clipboard => settings.ShowNotch && settings.Productivity.Clipboard,
        ShortcutAction.Notes or ShortcutAction.NewNote => settings.ShowNotch && settings.Productivity.Notes,
        ShortcutAction.Tasks => settings.ShowNotch && settings.Productivity.Tasks,
        ShortcutAction.Performance or ShortcutAction.Measure => settings.ShowNotch && (settings.Gaming.Monitor || settings.Gaming.Gaming),
        ShortcutAction.Microphone => settings.Privacy.Microphone,
        ShortcutAction.Gaming => settings.ShowNotch && settings.Gaming.Gaming,
        ShortcutAction.Widgets => settings.ShowNotch && settings.Widgets.Shows(WidgetView.Overview),
        ShortcutAction.WidgetCalendar => settings.ShowNotch && settings.Widgets.Shows(WidgetView.Calendar),
        ShortcutAction.WidgetFocus or ShortcutAction.ToggleFocus => settings.ShowNotch && settings.Widgets.Shows(WidgetView.Focus),
        _ => true
    };

    private static int Id(ShortcutAction action) => (int)action + 1;

    private void CloseSource()
    {
        if (_source is null)
            return;
        _source.RemoveHook(OnMessage);
        _source.Dispose();
        _source = null;
    }

    public void Dispose()
    {
        if (_source is not null)
        {
            foreach (var action in _registered.Keys)
                UnregisterHotKey(_source.Handle, Id(action));
        }
        _registered.Clear();
        CloseSource();
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint window, int id);
}
