namespace NexShell.Windows;

public sealed class TrayControl : IDisposable
{
    private readonly Icon _icon;
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _notch;
    private readonly ToolStripMenuItem _dock;
    private bool _german = true;

    public TrayControl(Icon icon, Action showSettings, Action toggleNotch, Action toggleDock, Action exit, Action openLibrary)
    {
        _icon = icon;
        _menu = new ContextMenuStrip();
        _menu.Items.Add("Einstellungen öffnen", null, (_, _) => showSettings());
        _menu.Items.Add("App-Suche öffnen", null, (_, _) => openLibrary());
        _menu.Items.Add(new ToolStripSeparator());
        _notch = new ToolStripMenuItem("Dynamic Notch", null, (_, _) => toggleNotch()) { CheckOnClick = false };
        _dock = new ToolStripMenuItem("Smart Dock", null, (_, _) => toggleDock()) { CheckOnClick = false };
        _menu.Items.AddRange([_notch, _dock]);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("NexShell beenden", null, (_, _) => exit());
        _tray = new NotifyIcon { Text = "NexShell", Icon = _icon, ContextMenuStrip = _menu, Visible = true };
        _tray.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                showSettings();
        };
    }

    public void Update(bool notch, bool dock)
    {
        _notch.Checked = notch;
        _dock.Checked = dock;
    }

    public void SetLanguage(bool german)
    {
        if (_german == german)
            return;
        _german = german;
        _menu.Items[0].Text = german ? "Einstellungen öffnen" : "Open settings";
        _menu.Items[1].Text = german ? "App-Suche öffnen" : "Open app search";
        _menu.Items[6].Text = german ? "NexShell beenden" : "Exit NexShell";
    }

    public void Dispose()
    {
        _tray.Visible = false;
        _tray.Dispose();
        _menu.Dispose();
        _icon.Dispose();
    }

}
