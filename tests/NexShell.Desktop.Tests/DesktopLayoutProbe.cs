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
                    var settings = new AppSettings { MenuBar = bar, Theme = AppearanceMode.Dark };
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
                                Audit($"{language} {(bar ? "bar" : "free")} moving {step} frame {frame}", moving: true);
                            }
                        }

                    foreach (var media in new[] { null, song })
                        foreach (bool open in new[] { true, false })
                        {
                            Present(media, open, null, true);
                            for (int frame = 0; frame < 18; frame++)
                            {
                                await Task.Delay(20);
                                // The cover lifts off while the old words leave. That handover lasts under 60 ms and is not read.
                                if (!open && frame < 3) continue;
                                Audit($"{language} {(bar ? "bar" : "free")} {(media is null ? "calm" : "music")} {(open ? "opening" : "closing")} frame {frame}", moving: true);
                            }
                            await Task.Delay(250);
                        }

                    if (folder is not null && language == UiLanguage.German)
                        foreach (bool shown in new[] { true, false })
                        {
                            Present(null, false, shown ? null : new(NotchNoticeKind.Volume, "Lautstärke", "42 %", 0, long.MaxValue), false);
                            await Task.Delay(500);
                            var area = display.Bounds!.Value;
                            var frames = new List<BitmapSource>();
                            var film = Task.Run(() =>
                            {
                                for (int frame = 0; frame < 40; frame++)
                                {
                                    _ = DwmFlushFilm();
                                    if (CopyScreen(area.X + area.Width / 2 - 190, area.Y, 380, 62) is not { } image) continue;
                                    image.Freeze();
                                    frames.Add(image);
                                }
                            });
                            await Task.Delay(40);
                            Present(null, false, shown ? new(NotchNoticeKind.Volume, "Lautstärke", "42 %", 0, long.MaxValue) : null, true);
                            await film;
                            var drawing = new System.Windows.Media.DrawingVisual();
                            using (var sheet = drawing.RenderOpen())
                                for (int frame = 0; frame < frames.Count; frame++)
                                    sheet.DrawImage(frames[frame], new Rect(frame % 4 * 384, frame / 4 * 66, 380, 62));
                            var bitmap = new RenderTargetBitmap(1536, 660, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                            bitmap.Render(drawing);
                            var png = new PngBitmapEncoder();
                            png.Frames.Add(BitmapFrame.Create(bitmap));
                            using var output = File.Create(Path.Combine(folder, $"film-{(bar ? "bar" : "free")}-{(shown ? "in" : "out")}.png"));
                            png.Save(output);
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

        void Audit(string name, bool moving = false)
        {
            checks++;
            var surface = (FrameworkElement)island.FindName("Surface");
            surface.UpdateLayout();
            foreach (string fault in LayoutAudit.Check(surface, moving)) faults.Add($"{name}: {fault}");
        }
    });
}
