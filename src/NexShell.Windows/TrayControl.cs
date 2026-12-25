namespace NexShell.Windows;

public sealed class TrayControl : IDisposable
{
    private readonly Icon _icon;
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _notch;
    private readonly ToolStripMenuItem _dock;
    private readonly ToolStripMenuItem _taskbar;
    private readonly ToolStripMenuItem _buttons;
    private bool _german = true;

    public TrayControl(Icon icon, Action showSettings, Action toggleNotch, Action toggleDock, Action exit, Action openLibrary, Action toggleTaskbar, Action toggleButtons)
    {
        _icon = icon;
        _menu = new ContextMenuStrip();
        _menu.Items.Add("Einstellungen öffnen", null, (_, _) => showSettings());
        _menu.Items.Add("App-Suche öffnen", null, (_, _) => openLibrary());
        _menu.Items.Add(new ToolStripSeparator());
        _notch = new ToolStripMenuItem("Dynamic Notch", null, (_, _) => toggleNotch()) { CheckOnClick = false };
        _dock = new ToolStripMenuItem("Smart Dock", null, (_, _) => toggleDock()) { CheckOnClick = false };
        _taskbar = new ToolStripMenuItem("Windows-Taskleiste ersetzen", null, (_, _) => toggleTaskbar()) { CheckOnClick = false };
        _buttons = new ToolStripMenuItem("Farbige Fensterknöpfe", null, (_, _) => toggleButtons()) { CheckOnClick = false };
        _menu.Items.AddRange([_notch, _dock, _taskbar, _buttons]);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("NexShell beenden", null, (_, _) => exit());
        _tray = new NotifyIcon { Text = "NexShell", Icon = _icon, ContextMenuStrip = _menu, Visible = true };
        _tray.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                showSettings();
        };
    }

    public void Update(bool notch, bool dock, bool taskbar, bool buttons)
    {
        _notch.Checked = notch;
        _dock.Checked = dock;
        _taskbar.Checked = taskbar;
        _taskbar.Enabled = dock;
        _buttons.Checked = buttons;
    }

    public void SetLanguage(bool german)
    {
        if (_german == german)
            return;
        _german = german;
        _menu.Items[0].Text = german ? "Einstellungen öffnen" : "Open settings";
        _menu.Items[1].Text = german ? "App-Suche öffnen" : "Open app search";
        _taskbar.Text = german ? "Windows-Taskleiste ersetzen" : "Replace the Windows taskbar";
        _buttons.Text = german ? "Farbige Fensterknöpfe" : "Coloured window buttons";
        _menu.Items[8].Text = german ? "NexShell beenden" : "Exit NexShell";
    }

    public void Dispose()
    {
        _tray.Visible = false;
        _tray.Dispose();
        _menu.Dispose();
        _icon.Dispose();
    }

}
