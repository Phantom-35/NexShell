using System.Windows;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>The optional menu bar on every display. It reads windows, devices and status from the Dock workspace.</summary>
internal sealed class MenuBarWorkspace : IDisposable
{
    private readonly DockWorkspace _dock;
    private readonly OutputAudio _audio;
    private readonly Action _openSettings, _openUpdates;
    private readonly Action<string, Exception?> _report;
    private readonly bool _reserve;
    private readonly Dictionary<string, MenuBarWindow> _bars = new(StringComparer.OrdinalIgnoreCase);
    private MenuPanel? _panel;
    private MenuBarWindow? _owner;
    private BarMenu? _open;
    private DockUtilities? _utilities;
    private DockDevices? _devices;
    private AppSettings _settings = new();
    private IReadOnlyList<Display> _displays = [];
    private bool _animate, _peek, _busy, _disposed;
    private DockEntry? _front;
    private MediaItem? _media;
    private bool? _focus;

    internal event Action<MediaAction>? MediaRequested;
    internal event Action? FocusRequested;
    internal Func<SessionAction, bool> Available { get; init; } = SessionActions.Available;
    internal Func<SessionAction, bool> Execute { get; init; } = SessionActions.Execute;
    internal Func<DockEntry[]>? Entries { get; init; }
    internal Func<PixelRect?>? Fullscreen { get; init; }
    internal Action<Window>? Created { get; init; }
    internal string Account { get; init; } = SessionActions.DisplayName;
    internal Func<RecentFile[]> Recent { get; init; } = () => RecentFiles.Read(10);

    public MenuBarWorkspace(DockWorkspace dock, OutputAudio audio, Action openSettings, Action openUpdates,
        Action<string, Exception?> report, bool reserve)
    {
        (_dock, _audio, _openSettings, _openUpdates, _report, _reserve) = (dock, audio, openSettings, openUpdates, report, reserve);
        dock.Rendered += Render;
    }

    /// <summary>True while the bar carries status and clock, so the capsule beside the Dock can go.</summary>
    internal bool Shown => _bars.Count > 0;
    internal IEnumerable<MenuBarWindow> Bars => _bars.Values;
    internal MenuPanel? Panel => _panel;
    internal SearchWorkspace? Search
    {
        get => _search;
        set
        {
            _search = value;
            if (value is not null) value.Changed += open => { foreach (var bar in _bars.Values) bar.MarkSearch(open && _panel?.IsOpen != true && value.Panel?.Shows(bar.Display) == true); };
        }
    }
    private SearchWorkspace? _search;

    // With the bar the Island sits in its middle, at the very top of the display.
    // It hangs from the edge and ends with the bar at every size the user picked, so nothing stands out below it.
    public static AppSettings Island(AppSettings settings) => !settings.MenuBar ? settings : settings with { Customization = settings.Customization with
        { Notch = settings.Customization.Notch with { CompactHeight = (int)(MenuBarWindow.BarHeight * 100 / settings.NotchScale), EdgeGap = 0 } } };

    public static Display? Island(AppSettings settings, Display? display) => settings.MenuBar && display is { Bounds: { } bounds, WorkArea: var work }
        ? display with { WorkArea = work with { Y = bounds.Y, Height = work.Y + work.Height - bounds.Y } } : display;

    public void Update(AppSettings settings, IReadOnlyList<Display> displays, bool animate)
    {
        if (_disposed) return;
        bool moved = !_displays.SequenceEqual(displays);
        (_settings, _displays, _animate) = (settings, displays, animate);
        if (!settings.MenuBar) { Clear(); return; }
        if (moved) _panel?.Dismiss();
        if (_panel is null && !_preparing)
        {
            _preparing = true;
            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                _preparing = false;
                if (_disposed || !_settings.MenuBar || _panel is not null || WindowSuction.Moving) return;
                EnsurePanel();
                var list = new MenuList();
                var actions = Enum.GetValues<SessionAction>().Where(Available).ToArray();
                LogoMenu(list, actions);
                list.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                _ready = (list, Ui.Revision, actions);
            });
        }
        Render();
        _ = KeepClear();
    }

    private void Clear()
    {
        _panel?.Close();
        _panel = null;
        _ready = null;
        foreach (var bar in _bars.Values) bar.Close();
        _bars.Clear();
        _front = null;
        _clearance?.Dispose();
        _clearance = null;
    }

    private TopClearance? _clearance;

    // Windows from before the bar, and those a program opens under it, come down so their title bar can be reached.
    private async Task KeepClear()
    {
        if (!_reserve || _clearance is not null) return;
        var clearance = _clearance = new TopClearance();
        clearance.Appeared += window => _ = Look(window);
        // Windows needs a moment to take over the reserved strip.
        await Task.Delay(600);
        if (_clearance == clearance) TopClearance.ClearAll();

        async Task Look(nint window)
        {
            // Many programs show a window first and put it in its remembered place afterwards.
            foreach (int pause in new[] { 60, 440 })
            {
                await Task.Delay(pause);
                if (_clearance != clearance) return;
                _ = TopClearance.Clear(window);
            }
        }
    }

    public void SetMedia(MediaItem? media)
    {
        _media = media;
        _utilities?.SetMedia(media);
    }

    public void SetFocusMode(bool? active)
    {
        _focus = active;
        _utilities?.SetFocus(active);
    }

    /// <summary>Shows the bar over a full-screen window while the pointer is at the upper edge.</summary>
    public void Peek(bool visible)
    {
        if (_peek == visible) return;
        _peek = visible;
        Render();
    }

    public void RefreshClock()
    {
        foreach (var bar in _bars.Values) bar.RefreshClock();
    }

    private void Render()
    {
        if (_disposed || !_settings.MenuBar) return;
        foreach (var id in _bars.Keys.Where(id => !_displays.Any(display => StringComparer.OrdinalIgnoreCase.Equals(display.Id, id))).ToArray())
        {
            _bars.Remove(id, out var gone);
            gone!.Close();
        }
        var entries = Entries?.Invoke() ?? _dock.Entries;
        // An open menu holds the keyboard. The program behind it stays the one the menu is about.
        if (entries.FirstOrDefault(entry => entry.Active) is { } active) _front = active;
        else if (_panel?.IsOpen == true || CaptionWindows.ProcessOf(NativeWindows.ForegroundWindow) == (uint)Environment.ProcessId)
            _front = _front is { } before ? entries.FirstOrDefault(entry => entry.Key == before.Key && entry.Windows.Length > 0) : null;
        else _front = null;

        foreach (var display in _displays)
        {
            if (!_bars.TryGetValue(display.Id, out var bar)) _bars.Add(display.Id, bar = Create());
            if (!_peek && (Fullscreen is { } covered ? covered() : _dock.Fullscreen) is { } area && OverlayPlacement.ContainsCenter(area, display.Bounds ?? display.WorkArea))
            {
                if (_owner == bar) _panel?.Dismiss();
                bar.Suspend();
                continue;
            }
            try
            {
                bar.Update(display, _settings, _dock.Status, _dock.Devices.Length > 0, _dock.ReplacesTaskbar, _front, _reserve, _animate);
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                bar.Suspend();
                _report("Die Menüleiste konnte nicht positioniert werden.", ex);
            }
        }
        _devices?.Update(_dock.Devices);
    }

    private MenuBarWindow Create()
    {
        var bar = new MenuBarWindow();
        Created?.Invoke(bar);
        bar.MenuRequested += menu =>
        {
            if (_owner == bar && _open == menu) _panel?.Dismiss();
            else Show(bar, menu);
        };
        bar.MenuHovered += menu =>
        {
            // An open question stays until it is answered.
            if (_owner == bar && _open is not null && _open != menu && _panel?.Rows is not { Question: true }) Show(bar, menu);
        };
        bar.Dismissed += () => _panel?.Dismiss();
        bar.SearchPressed += () => { _panel?.Dismiss(); Search?.Press(); };
        bar.SearchRequested += () => { if (bar.Display is { } display) Search?.Click(display); };
        bar.TrayRequested += () => _ = OpenTray();
        bar.NotificationsRequested += () => { _panel?.Dismiss(); Accept(ShellActions.OpenNotifications()); };
        return bar;
    }

    private async Task OpenTray()
    {
        _panel?.Dismiss();
        if (!await ShellActions.OpenTray()) _report("Windows hat die ausgeblendeten Symbole gerade nicht geöffnet.", null);
    }

    private void Accept(bool accepted)
    {
        if (!accepted) _report("Windows hat die Aktion gerade nicht angenommen.", null);
    }

    private bool _preparing;
    private (MenuList List, int Revision, SessionAction[] Actions)? _ready;

    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(_panel))]
    private void EnsurePanel()
    {
        if (_panel is null)
        {
            _panel = new MenuPanel { PointerOnBar = () => _owner is { } owner && NativeWindows.PointerOnWindow(owner.Handle) };
            Created?.Invoke(_panel);
            _panel.Stepped += step =>
            {
                if (_owner is { } owner && _open is { } current && owner.Beside(current, step) is var next && next != current) Show(owner, next);
            };
            _panel.Dismissed += () =>
            {
                _owner?.Mark(null);
                (_owner, _open, _utilities, _devices) = (null, null, null, null);
                Render();
            };
        }
    }

    internal void Show(MenuBarWindow bar, BarMenu menu)
    {
        if (bar.Display is not { } display) return;
        EnsurePanel();
        _owner?.Mark(null);
        (_owner, _open, _utilities, _devices) = (bar, menu, null, null);
        double motion = _animate ? Theme.Motion(_settings, 145) : 0;
        FrameworkElement content;
        if (menu == BarMenu.Status)
        {
            _utilities = new DockUtilities(display, _audio, page => Run(() => _dock.OpenPage(page)), () => Run(_openSettings), motion) { Hanging = true };
            _utilities.MediaRequested += action => MediaRequested?.Invoke(action);
            _utilities.FocusRequested += () => FocusRequested?.Invoke();
            _utilities.SetMedia(_media);
            _utilities.SetFocus(_focus);
            content = _utilities;
        }
        else if (menu == BarMenu.Devices)
        {
            _devices = new DockDevices(_dock.Devices, motion, _ => _panel.Dismiss()) { Width = 300 };
            _devices.SizeChanged += (_, _) => _panel.Dispatcher.BeginInvoke(_panel.Fit);
            content = _devices;
        }
        else if (menu == BarMenu.Logo && _ready is { List.Parent: null } ready && ready.Revision == Ui.Revision &&
            Enum.GetValues<SessionAction>().Where(Available).SequenceEqual(ready.Actions))
        {
            content = ready.List;
        }
        else
        {
            if (menu == BarMenu.Logo) _ready = null;
            var list = new MenuList();
            content = list;
            Fill(list, menu);
        }
        bar.Mark(menu);
        _panel.MotionMs = motion;
        _panel.Open(display, _settings, content, bar.Offset(menu), right: menu is BarMenu.Status);
    }

    // The menu closes first, so the program in front has the keyboard again before anything happens to it.
    private void Run(Action action)
    {
        _panel?.Dismiss();
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Input, action);
    }

    private void Fill(MenuList list, BarMenu menu)
    {
        switch (menu)
        {
            case BarMenu.Logo: LogoMenu(list); break;
            case BarMenu.App: AppMenu(list); break;
            case BarMenu.Window: WindowMenu(list); break;
            case BarMenu.Arrange: ArrangeMenu(list); break;
            case BarMenu.Clock:
                list.Row(Ui.Text("Datum und Uhrzeit einstellen"), () => Run(() => _dock.OpenPage(SystemPage.DateTime)));
                list.Row(Ui.Text("Benachrichtigungen einstellen"), () => Run(() => _dock.OpenPage(SystemPage.Notifications)));
                break;
        }
    }

    private void LogoMenu(MenuList list, SessionAction[]? prepared = null)
    {
        list.Row(Ui.Text("Über diesen PC"), () => Run(() => _dock.OpenPage(SystemPage.About)));
        list.Line();
        list.Row(Ui.Text("NexShell-Einstellungen"), () => Run(_openSettings));
        list.Row(Ui.Text("Windows-Einstellungen"), () => Run(() => _dock.OpenPage(SystemPage.Home)), "Win I");
        list.Row(Ui.Text("Nach Updates suchen"), () => Run(_openUpdates));
        list.Line();
        list.More(Ui.Text("Zuletzt benutzt"), RecentPage);
        list.Line();
        list.Row(Ui.Text("Programm sofort beenden …"), () => Page(list, EndPage));
        foreach (var group in new[]
        {
            new[] { SessionAction.Sleep, SessionAction.Hibernate, SessionAction.Restart, SessionAction.ShutDown },
            [SessionAction.Lock, SessionAction.SignOut]
        })
        {
            var actions = group.Where(action => prepared?.Contains(action) ?? Available(action)).ToArray();
            if (actions.Length > 0) list.Line();
            foreach (var action in actions)
            {
                string text = Ui.Text(AppLibrary.Label(action));
                void Go() => Run(() => _ = Perform(action));
                // Everything that closes programs asks first.
                if (action is SessionAction.Restart or SessionAction.ShutDown or SessionAction.SignOut)
                    list.Row(action == SessionAction.SignOut ? Ui.Format("{0} abmelden …", Account) : text + " …", () => Ask(action, text, Go));
                else list.Row(text, Go, action == SessionAction.Lock ? "Win L" : null);
            }
        }
    }

    private void Ask(SessionAction action, string answer, Action run)
    {
        var open = Running().Select(Picture).ToArray();
        Ask(QuestionCard.Build(QuestionCard.Emblem(AppLibrary.Glyph(action)), AppLibrary.Question(action), AppLibrary.Warning(open.Length > 0),
            answer, run, () => _panel?.Dismiss(), CardWidth, open));
    }

    private const double CardWidth = 312;

    // The question leaves the menu behind and stands alone in the middle of the display.
    private void Ask(System.Windows.Controls.StackPanel card)
    {
        if (_panel is null || _owner is not { Display: { } display } bar) return;
        var list = new MenuList();
        list.Ask(card);
        bar.Mark(null);
        _panel.Open(display, _settings, list, -1, right: false);
    }

    private Task<System.Windows.Media.ImageSource?> Picture(DockEntry entry) => _dock.GetIcon(entry.CanLaunch ? entry.Key : entry.Executable ?? entry.Key, entry.Executable);

    /// <summary>Programs with a window, without the File Explorer and NexShell itself.</summary>
    private DockEntry[] Running() => (Entries?.Invoke() ?? _dock.Entries).Where(entry => entry.Windows.Length > 0 && entry.Key != LocalProgram.Explorer
        && (_dock.OwnWindow == 0 || entry.Windows.All(window => window.Handle != _dock.OwnWindow))).ToArray();

    private void Home(MenuList list)
    {
        list.Children.Clear();
        list.MinWidth = 220;
        LogoMenu(list);
        Settle(list);
    }

    private async Task Perform(SessionAction action)
    {
        if (_busy) return;
        _busy = true;
        bool accepted;
        try { accepted = await Task.Run(() => Execute(action)); }
        catch (System.ComponentModel.Win32Exception) { accepted = false; }
        finally { _busy = false; }
        if (!accepted && !_disposed) _report("Windows hat die Energieaktion nicht angenommen.", null);
    }

    /// <summary>Another page inside the open menu, with the way back on top.</summary>
    private void Page(MenuList list, Action<MenuList> fill)
    {
        if (_ready?.List == list) _ready = null;
        list.Children.Clear();
        list.Row("‹  " + Ui.Text("Zurück"), () => Home(list));
        list.Line();
        fill(list);
        Settle(list);
    }

    private void Settle(MenuList list)
    {
        _panel?.Fit();
        list.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.First));
    }

    private void RecentPage(MenuList list)
    {
        var files = Recent();
        if (files.Length == 0) list.Note(Ui.Text("Windows hat keine zuletzt benutzten Dateien gemeldet."));
        foreach (var file in files)
            list.Row(file.Name, () => Run(() =>
            {
                if (!RecentFiles.Open(file)) _report("Die Datei konnte nicht geöffnet werden.", null);
            }));
    }

    private void EndPage(MenuList list)
    {
        var running = Running();
        if (running.Length == 0) list.Note(Ui.Text("Gerade läuft kein Programm mit Fenster."));
        foreach (var entry in running) list.Row(entry.Name, () => ConfirmEnd(entry));
    }

    private void ConfirmEnd(DockEntry entry)
    {
        Ask(QuestionCard.Build(QuestionCard.Emblem(Picture(entry)), Ui.Format("„{0}“ sofort beenden?", entry.Name), Ui.Text("Nicht gespeicherte Arbeit in diesem Programm geht verloren."), Ui.Text("Sofort beenden"), () => Run(() =>
        {
            bool ended = true;
            foreach (uint process in entry.Windows.Where(WindowTracker.IsCurrent).Select(window => window.ProcessId).Distinct().ToArray())
                ended &= RunningPrograms.End(process);
            if (!ended) _report("Windows erlaubt das sofortige Beenden dieses Programms nicht.", null);
        }), () => _panel?.Dismiss(), CardWidth));
    }

    private void AppMenu(MenuList list)
    {
        if (_front is not { } front)
        {
            list.Row(Ui.Text("Neues Fenster"), () => Run(() => _ = _dock.Launch(LocalProgram.Explorer)));
            return;
        }
        if (front.CanLaunch)
        {
            list.Row(Ui.Text("Neues Fenster"), () => Run(() => _ = _dock.Launch(front.Key)));
            list.Line();
        }
        list.Row(Ui.Text("Ausblenden"), () => Run(() =>
        {
            foreach (var window in front.Windows.Where(window => !window.Minimized)) _dock.UseWindow(window, minimize: true);
        }));
        list.Row(Ui.Text("Andere ausblenden"), () => Run(() => _ = _dock.MinimizeExcept([front.Key])));
        list.Line();
        list.Row(Ui.Format("{0} schließen", front.Name), () => Run(() =>
        {
            foreach (var window in front.Windows) _dock.CloseWindow(window);
        }));
    }

    private TrackedWindow? Target => _front?.Windows is { Length: > 0 } windows ? windows.FirstOrDefault(window => window.Active) ?? windows.FirstOrDefault(window => !window.Minimized) ?? windows[0] : null;

    private void WindowMenu(MenuList list)
    {
        if (_front is not { } front || Target is not { } target) return;
        list.Row(Ui.Text("Minimieren"), () => Run(() => _dock.UseWindow(target, minimize: true)), enabled: !target.Minimized);
        bool maximized = CaptionWindows.Place(target.Handle)?.Maximized == true;
        list.Row(Ui.Text(maximized ? "Vorherige Größe" : "Maximieren"), () => Run(() =>
        {
            if (WindowTracker.IsCurrent(target)) CaptionWindows.ToggleMaximize(target.Handle);
        }));
        // Only the coloured buttons bring Dock and bar back at the edge.
        if (_settings.WindowButtons)
            list.Row(Ui.Text(CaptionWindows.Fills(target.Handle) ? "Vollbild beenden" : "Vollbild"), () => Run(() =>
            {
                if (!WindowTracker.IsCurrent(target)) return;
                if (CaptionWindows.Fills(target.Handle)) CaptionWindows.Unfill(target.Handle);
                else _ = CaptionWindows.Fill(target.Handle);
            }));
        list.Row(Ui.Text("Fenster schließen"), () => Run(() => _dock.CloseWindow(target)));
        if (front.Windows.Length < 2) return;
        list.Line();
        foreach (var window in front.Windows.Take(12))
            list.Row(window.Title, () => Run(() => _dock.UseWindow(window, minimize: false)),
                window.Handle == target.Handle ? Ui.Text("aktiv") : window.Minimized ? Ui.Text("minimiert") : null);
    }

    private void ArrangeMenu(MenuList list)
    {
        if (Target is not { } target) return;
        void Spot(string text, WindowSpot spot) => list.Row(Ui.Text(text), () => Run(() =>
        {
            if (WindowTracker.IsCurrent(target)) _ = CaptionWindows.Arrange(target.Handle, spot);
        }));
        Spot("Linke Hälfte", WindowSpot.Left);
        Spot("Rechte Hälfte", WindowSpot.Right);
        Spot("Obere Hälfte", WindowSpot.Top);
        Spot("Untere Hälfte", WindowSpot.Bottom);
        list.Line();
        Spot("Viertel oben links", WindowSpot.TopLeft);
        Spot("Viertel oben rechts", WindowSpot.TopRight);
        Spot("Viertel unten links", WindowSpot.BottomLeft);
        Spot("Viertel unten rechts", WindowSpot.BottomRight);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _dock.Rendered -= Render;
        Clear();
        _disposed = true;
    }
}
