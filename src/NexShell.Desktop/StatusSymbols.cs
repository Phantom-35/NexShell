using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>Network, sound and battery in the symbols of Windows 11 itself. Shared by the capsule beside the Dock and the menu bar.</summary>
internal static class StatusSymbols
{
    public const string Chevron = "\uE70E", Usb = "\uE88E";
    // Part of Windows 11 and drawn for a 16 pixel grid.
    private static readonly FontFamily Symbols = new("Segoe Fluent Icons");
    private const string Wireless = "\uE701", Wired = "\uE839", Offline = "\uF384", Muted = "\uE74F", Fallback = "\uE713";
    private static readonly string[] Loudness = ["\uE992", "\uE993", "\uE994", "\uE995"];

    public static TextBlock Create(string glyph)
    {
        var symbol = new TextBlock
        {
            Text = glyph, FontFamily = Symbols, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        symbol.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        return symbol;
    }

    /// <summary>The next size of the symbol grid in real pixels, whatever scale is set.</summary>
    public static double Size(double wanted, double scale) =>
        new[] { 12, 16, 20, 24, 32, 40, 48 }.MinBy(step => Math.Abs(step - wanted * scale)) / scale;

    // Shows only what Windows reported. An unknown value has no symbol.
    public static string Paint(StackPanel host, SystemStatus? status, double size)
    {
        var symbols = new List<string>();
        var words = new List<string> { Ui.Text("Schnellsteuerung") };
        switch (status?.Network)
        {
            case NetworkKind.Wireless: symbols.Add(Wireless); words.Add(Ui.Text("WLAN")); break;
            case NetworkKind.Wired: symbols.Add(Wired); words.Add(Ui.Text("Netzwerkkabel")); break;
            case NetworkKind.Offline: symbols.Add(Offline); words.Add(Ui.Text("Kein Internet")); break;
        }
        if (status?.Volume is { } volume)
        {
            symbols.Add(volume.Muted ? Muted : Loudness[volume.Percent == 0 ? 0 : Math.Min(3, 1 + volume.Percent / 34)]);
            words.Add(volume.Muted ? Ui.Text("Stumm") : Ui.Format("Lautstärke {0} %", volume.Percent));
        }
        if (status?.Battery is { } battery)
        {
            int step = Math.Clamp((battery.Percent ?? 100) / 10, 0, 10);
            symbols.Add(battery.Charging ? step == 10 ? "\uEA93" : ((char)(0xE85A + step)).ToString() : step == 10 ? "\uE83F" : ((char)(0xE850 + step)).ToString());
            if (battery.Percent is int level) words.Add(Ui.Format("Akku {0} %", level));
        }
        if (symbols.Count == 0) symbols.Add(Fallback);
        while (host.Children.Count > symbols.Count) host.Children.RemoveAt(symbols.Count);
        for (int index = 0; index < symbols.Count; index++)
        {
            if (index == host.Children.Count) host.Children.Add(Create(""));
            var symbol = (TextBlock)host.Children[index];
            symbol.Text = symbols[index];
            symbol.FontSize = size;
            symbol.Margin = new Thickness(index == 0 ? 0 : 10, 0, 0, 0);
        }
        return string.Join(" · ", words);
    }
}
