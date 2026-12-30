using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>Attached USB drives with free space, a way into the folder and safe removal.</summary>
internal sealed class DockDevices : UserControl
{
    private readonly StackPanel _content = new();
    private readonly double _motion;
    private readonly Action<string> _opened;
    private readonly HashSet<string> _busy = [];
    private RemovableDevice[] _devices = [];
    private string _message = "";

    public DockDevices(RemovableDevice[] devices, double motion, Action<string> opened)
    {
        (_motion, _opened) = (motion, opened);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = _content;
        Update(devices);
    }

    public void Update(RemovableDevice[] devices)
    {
        _devices = devices;
        Paint();
    }

    private void Paint()
    {
        _content.Children.Clear();
        var title = GlassParts.Text(Ui.Text("Geräte"), 14, strong: true);
        title.Margin = new Thickness(8, 2, 8, 8);
        _content.Children.Add(title);
        foreach (var device in _devices) _content.Children.Add(Row(device));
        var message = _devices.Length == 0 && _message.Length == 0 ? Ui.Text("Kein Gerät angeschlossen.") : _message;
        if (message.Length > 0) _content.Children.Add(GlassParts.State(message, false, 0));
    }

    private FrameworkElement Row(RemovableDevice device)
    {
        string drives = string.Join(", ", device.Drives);
        string space = device.Total > 0 ? Ui.Format("{0} · {1} von {2} frei", drives, Size(device.Free), Size(device.Total)) : drives;
        if (_busy.Contains(device.Id)) return GlassParts.State(Ui.Format("{0} wird ausgeworfen …", device.Name), true, _motion);
        var row = new DockPanel { Height = 52 };
        var eject = GlassParts.Round(Ui.Format("{0} auswerfen", device.Name), "PartEject", () => _ = Eject(device), 36, 17);
        DockPanel.SetDock(eject, System.Windows.Controls.Dock.Right);
        row.Children.Add(eject);
        var open = GlassParts.Button("PartRow", Ui.Format("{0} öffnen", device.Name), () => Open(device.Drives[0]));
        open.Margin = new Thickness(0, 0, 6, 0);
        open.Content = GlassParts.Line(GlassParts.Icon("PartUsb", 20), GlassParts.Text(device.Name), GlassParts.Text(space, 12, "Muted"));
        row.Children.Add(open);
        return row;
    }

    private void Open(string drive)
    {
        try
        {
            using var launch = Process.Start(new ProcessStartInfo(LocalProgram.Explorer, drive + "\\") { UseShellExecute = true });
            _opened(drive);
        }
        catch (System.ComponentModel.Win32Exception) { Say("Das Laufwerk konnte nicht geöffnet werden."); }
    }

    private async Task Eject(RemovableDevice device)
    {
        if (!_busy.Add(device.Id)) return;
        _message = "";
        Paint();
        var result = await Task.Run(() => RemovableDevices.Eject(device.Id));
        _busy.Remove(device.Id);
        if (result == EjectResult.Done) _devices = _devices.Where(item => item.Id != device.Id).ToArray();
        _message = result switch
        {
            EjectResult.Done => Ui.Format("{0} kann jetzt entfernt werden.", device.Name),
            EjectResult.InUse => Ui.Format("{0} wird noch benutzt. Schließe offene Dateien und versuche es erneut.", device.Name),
            EjectResult.Gone => Ui.Format("{0} ist nicht mehr angeschlossen.", device.Name),
            _ => Ui.Format("Windows konnte {0} nicht auswerfen.", device.Name)
        };
        Paint();
        if (_content.Children[^1] is FrameworkElement notice) AutomationProperties.SetLiveSetting(notice, AutomationLiveSetting.Assertive);
    }

    private void Say(string text)
    {
        _message = Ui.Text(text);
        Paint();
    }

    internal static string Size(long bytes) => bytes >= 1_000_000_000_000
        ? (bytes / 1_099_511_627_776d).ToString("0.0", CultureInfo.CurrentCulture) + " TB"
        : bytes >= 1_073_741_824 ? (bytes / 1_073_741_824d).ToString("0", CultureInfo.CurrentCulture) + " GB"
        : (bytes / 1_048_576d).ToString("0", CultureInfo.CurrentCulture) + " MB";
}
