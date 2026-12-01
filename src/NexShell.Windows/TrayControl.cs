using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace NexShell.Windows;

public sealed class TrayControl : IDisposable
{
    private readonly Icon _icon;
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _notch;
    private readonly ToolStripMenuItem _dock;
    private bool _german = true;

    public TrayControl(Action showSettings, Action toggleNotch, Action toggleDock, Action exit, Action openLibrary)
    {
        _icon = CreateIcon();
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

    private static Icon CreateIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using var pen = new Pen(Color.FromArgb(120, 241, 197), 3) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var fill = new SolidBrush(Color.FromArgb(18, 30, 32));
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.FillEllipse(fill, 1, 1, 30, 30);
        graphics.DrawLines(pen, [new Point(9, 22), new Point(9, 10), new Point(23, 22), new Point(23, 10)]);
        nint handle = bitmap.GetHicon();
        try
        {
            using var borrowed = Icon.FromHandle(handle);
            return (Icon)borrowed.Clone();
        }
        finally { DestroyIcon(handle); }
    }

    [DllImport("user32.dll")] private static extern bool DestroyIcon(nint icon);
}
