using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

// Every message the Island can show, free and inside the menu bar, in both languages, resting and while the shape still moves.
internal static partial class DesktopPreviewProbe
{
    public static int RunLayout(Application app, string? folder) => Run(app, async () =>
    {
        _ = SetProcessDpiAwarenessContext(-4);
        if (folder is not null) Directory.CreateDirectory(folder);
        var display = NativeWindows.GetDisplays().First(item => item.Primary);
        var behind = new Window { Title = "NexShell QA — layout", Content = new CaptureWallpaper(), WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true };
        var island = new NotchWindow();
        string profile = Path.Combine(Path.GetTempPath(), "NexShell-QA", Guid.NewGuid().ToString("N"));
        using var gaming = new GamingWorkspace(island.Dispatcher, _ => { });
        using var privacy = new PrivacyWorkspace(island.Dispatcher, profile);
        using var widgets = new WidgetWorkspace(profile, _ => { }, (_, _) => { });
        using var productivity = new ProductivityWorkspace(profile, (_, _) => { });
        var faults = new List<string>();
        int checks = 0;
        try
        {
            behind.Show();
            behind.WindowState = WindowState.Maximized;
            island.Owner = behind;
            foreach (var language in new[] { UiLanguage.German, UiLanguage.English })
                foreach (bool bar in new[] { true, false })
                {
                    Ui.Apply(app.Resources, language);
                    var settings = new AppSettings { MenuBar = bar, Theme = AppearanceMode.Dark, Language = language };
                    new Theme(app.Resources).Apply(settings, true, "#0078D4");
                    if (MenuBarWorkspace.Island(settings) is { } fitted) settings = fitted;
                    var song = new MediaItem(1, "qa", "Abendlicht über dem stillen Wasser", "NexShell QA", null, null, Playback.Playing,
                        MediaControls.Play | MediaControls.Pause | MediaControls.Previous | MediaControls.Next, null);
                    var messages = new List<(NotchNoticeKind Kind, string Label, string Detail)>
                    {
                        (NotchNoticeKind.Volume, "Lautstärke", "4 %"), (NotchNoticeKind.Volume, "Lautstärke", "42 %"), (NotchNoticeKind.Volume, "Lautstärke", "100 %"),
                        (NotchNoticeKind.Volume, "Lautstärke", "Stumm"), (NotchNoticeKind.CriticalBattery, "Akku fast leer", "5 %"),
                        (NotchNoticeKind.LowBattery, "Niedriger Akkustand", "18 %"), (NotchNoticeKind.Power, "Netzteil verbunden", "64 %"),
                        (NotchNoticeKind.Bluetooth, "Bluetooth verbunden", "Kopfhörer im Wohnzimmer"), (NotchNoticeKind.Bluetooth, "Bluetooth getrennt", "Maus"),
                        (NotchNoticeKind.Clipboard, "Bild kopiert", ""), (NotchNoticeKind.Phone, "Phone Connect", Ui.Text("Verbindungsanfrage")),
                        (NotchNoticeKind.Download, "Fertig geladen", "Rechnung Januar mit allen Anlagen und Belegen.pdf"),
                        (NotchNoticeKind.Reminder, "Termin", "15:00"), (NotchNoticeKind.Reminder, "Zahnarzt mit einem wirklich langen Namen und Adresse", "in 10 Minuten"),
                        (NotchNoticeKind.Focus, "Timer beendet", "Pizza"), (NotchNoticeKind.Shelf, "Dateiablage", "3 Dateien hinzugefügt")
                    };
                    int? width = null;
                    foreach (var media in new[] { null, song })
                        foreach (bool open in new[] { false, true })
                        {
                            Present(media, open, null, false);
                            await Task.Delay(120);
                            foreach (var message in messages)
                            {
                                Present(media, open, new(message.Kind, message.Label, message.Detail, 0, long.MaxValue), false);
                                await Task.Delay(60);
                                string name = $"{language} {(bar ? "bar" : "free")} {(media is null ? "calm" : "music")} {(open ? "open" : "small")} {message.Label} {message.Detail}";
                                Audit(name);
                                var surface = (FrameworkElement)island.FindName("Surface");
                                if (!open && message.Kind == NotchNoticeKind.Volume)
                                {
                                    if (width is { } last && Math.Abs(last - surface.ActualWidth) > 1) faults.Add($"{name}: the shape jumps from {last} to {surface.ActualWidth:0}.");
                                    width = (int)surface.ActualWidth;
                                }
                                if (folder is not null && !open && media is null)
                                {
                                    var area = display.Bounds!.Value;
                                    if (CopyScreen(area.X + area.Width / 2 - 260, area.Y, 520, 64) is { } image)
                                    {
                                        var png = new PngBitmapEncoder();
                                        png.Frames.Add(BitmapFrame.Create(image));
                                        using var output = File.Create(Path.Combine(folder, $"{language}-{(bar ? "bar" : "free")}-{messages.IndexOf(message):00}.png"));
                                        png.Save(output);
                                    }
                                }
                            }
                            width = null;
                        }

                    // The way in and out: nothing may lie across something else while the shape is still growing.
                    foreach (var media in new[] { null, song })
                        for (int step = 0; step < 3; step++)
                        {
                            Present(media, false, step % 2 == 0 ? new(NotchNoticeKind.Volume, "Lautstärke", "42 %", 0, long.MaxValue) : null, true);
                            for (int frame = 0; frame < 12; frame++)
                            {
                                await Task.Delay(25);
                                Audit($"{language} {(bar ? "bar" : "free")} moving {step} frame {frame}");
                            }
                        }

                    void Present(MediaItem? media, bool open, NotchNotice? notice, bool animate)
                    {
                        island.Update(bar ? MenuBarWorkspace.Island(settings, display)! : display, settings, animate, new(open, false, media, notice), [], _ => "NexShell QA",
                            null, null, null, null, gaming, privacy, widgets, productivity, null);
                        if (open) HoldOpen(island);
                    }
                }
        }
        finally
        {
            island.Close();
            behind.Close();
            if (Directory.Exists(profile)) Directory.Delete(profile, true);
        }
        foreach (string fault in faults.Distinct()) Console.WriteLine(fault);
        if (faults.Count > 0) throw new InvalidOperationException($"{faults.Count} layout faults in {checks} states.");
        Console.WriteLine($"PASS {checks} Island states without overlapping or cut text.");

        void Audit(string name)
        {
            checks++;
            var surface = (FrameworkElement)island.FindName("Surface");
            surface.UpdateLayout();
            foreach (string fault in LayoutAudit.Check(surface)) faults.Add($"{name}: {fault}");
        }
    });
}
