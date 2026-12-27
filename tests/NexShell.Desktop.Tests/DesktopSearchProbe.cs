using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

/// <summary>The search in the middle of the display, with its own apps and files. Only the count of a real answer is printed.</summary>
internal static partial class DesktopPreviewProbe
{
    public static int RunSearch(Application app, string? folder) => Run(app, async () =>
    {
        _ = SetProcessDpiAwarenessContext(-4);
        if (folder is not null) Directory.CreateDirectory(folder);
        Ui.Apply(app.Resources, UiLanguage.German);
        // Nothing typed can leave the quotes of the question to Windows.
        Check(FileSearch.Statement("a") is null && FileSearch.Statement("'\" *") is null, "Too little to ask for.");
        Check(FileSearch.Statement("O'Neil\") OR 1=1 --")!.Contains("'\"O*\" AND \"Neil*\" AND \"OR*\" AND \"1*\" AND \"1*\"'"), "Typed signs reach the query.");
        Check(!FileSearch.Shown(@"C:\QA\.git\config") && !FileSearch.Shown(@"C:\QA\Editor.lnk") && !FileSearch.Shown(@"C:\QA\obj\a.txt") && FileSearch.Shown(@"C:\QA\Objekt\a.txt"), "Folders of tools or shortcuts are offered.");
        Check(FileSearch.Rank([new(@"C:\QA\Altes Angebot.pdf", false, DateTime.Now), new(@"C:\QA\Angebot.pdf", false, default)], "angebot", 2)[0].Name == "Angebot.pdf", "The exact name must come first.");
        var clock = Stopwatch.StartNew();
        var real = await Task.Run(() => FileSearch.Find("te", 5));
        Console.WriteLine(real is null ? "Windows Search does not answer here." : $"Windows Search: {real.Length} files in {clock.ElapsedMilliseconds} ms");
        if (real?.Any(file => !File.Exists(file.Path) && !Directory.Exists(file.Path)) == true) throw new InvalidOperationException("The index gave a path that does not exist.");

        var displays = NativeWindows.GetDisplays();
        var primary = displays.First(item => item.Primary);
        var area = primary.Bounds ?? primary.WorkArea;
        var behind = new Window { Title = "NexShell QA — search", Content = new CaptureWallpaper(), WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true };
        _ = GetCursorPos(out var pointer);
        using var dock = MenuBarDock(out var reports);
        string system = Environment.SystemDirectory, windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        typeof(DockWorkspace).GetProperty("Catalog")!.SetValue(dock, new InstalledApp[]
        {
            new("app:qa.calc", "Rechner", Path.Combine(system, "calc.exe")), new("app:qa.reg", "Registrierungs-Editor", Path.Combine(windows, "regedit.exe")),
            new("app:qa.res", "Ressourcenmonitor", Path.Combine(system, "resmon.exe")), new("app:qa.note", "Editor", Path.Combine(system, "notepad.exe")),
            new("app:qa.shot", "Remotedesktop", Path.Combine(system, "mstsc.exe")), new("app:qa.task", "Task-Manager", Path.Combine(system, "Taskmgr.exe"))
        });
        typeof(DockWorkspace).GetField("_loaded", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(dock, true);
        // Empty files of its own, so Windows draws real pictures for them.
        string home = Path.Combine(Path.GetTempPath(), "NexShell-QA", Guid.NewGuid().ToString("N"));
        string Make(string path) { path = Path.Combine(home, path); Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, ""); return path; }
        FoundFile[] files = [new(Path.GetDirectoryName(Make(@"Dokumente\Rechnungen\Rechnung Oktober.pdf"))!, true, default), new(Path.Combine(home, @"Dokumente\Rechnungen\Rechnung Oktober.pdf"), false, default),
            new(Make(@"Bilder\Reise nach Rom.jpg"), false, default), new(Path.Combine(home, @"Dokumente\Rezepte fehlt"), false, default)];
        SearchWorkspace? search = null;
        try
        {
            behind.Show();
            behind.WindowState = WindowState.Maximized;
            foreach (var theme in new[] { AppearanceMode.Dark, AppearanceMode.Light })
            {
                string name = theme.ToString().ToLowerInvariant();
                var settings = new AppSettings { Theme = theme, WelcomeDismissed = true };
                new Theme(app.Resources).Apply(settings, theme == AppearanceMode.Dark, "#0078D4");
                search?.Dispose();
                search = new SearchWorkspace(dock, (text, _) => reports.Add(text)) { Created = window => window.Owner = behind };
                search.Update(settings, displays, animate: true);
                _ = SetCursorPos(area.X + area.Width / 2, area.Y + area.Height / 2);
                search.Toggle();
                await Task.Delay(500);
                var view = search.View!;
                view.Find = (_, _) => files;
                Check(search.Panel!.IsActive && Keyboard.FocusedElement is TextBox, "The line does not take the keyboard.");
                var empty = Place();
                Check(Math.Abs((empty.Left + empty.Right) / 2 - (area.X + area.Width / 2)) <= 2, "The search is not in the middle.");
                Save($"search-empty-{name}");

                view.Query = "re";
                await Until(() => !view.Waiting, "Files never arrived.");
                await Task.Delay(400);
                var full = Place();
                Check(full.Top == empty.Top && full.Left == empty.Left, "The line moved while the list grew.");
                Check(full.Bottom <= area.Y + area.Height, "The list leaves the display.");
                Check(view.Rows.Count() == 8 && view.Selected == 0, $"Expected four apps and four files, first one chosen: {view.Rows.Count()}, {view.Selected}.");
                RequireSoftText($"search-{name}", search.Panel);
                Check(view.Rows.Count(row => row.IsMouseOver) <= 1 && view.Rows.Count(MenuPointer.GetOpen) == 1, "More than one row is lit.");
                Save($"search-results-{name}");
                Press(Key.Down);
                Press(Key.Down);
                Check(view.Selected == 2, "Arrow keys do not move the choice.");
                Press(Key.Up);
                Check(view.Selected == 1 && view.Rows.Count(MenuPointer.GetOpen) == 1, "More than one row is lit.");

                view.Query = "zzqx";
                view.Find = (_, _) => [];
                await Until(() => !view.Waiting, "The empty answer never arrived.");
                await Task.Delay(200);
                Check(!view.Rows.Any(), "Rows without a match.");
                Save($"search-none-{name}");
                view.Find = (_, _) => null;
                view.Query = "zzqxy";
                await Until(() => !view.Waiting, "A silent index blocks the search.");

                // The rest of the display stays free for clicks, and the button closes what it opened.
                Press(Key.Escape);
                await Task.Delay(300);
                Check(!search.Panel.IsOpen && !search.Panel.IsVisible, "Escape does not close the search.");
                search.Press();
                search.Click(primary);
                Check(search.Panel.IsOpen, "The button does not open the search.");
                search.Press();
                search.Click(primary);
                Check(!search.Panel.IsOpen, "The button does not close the search.");
                await Task.Delay(250);

                // Enter before the answer waits for it and then opens the first file.
                reports.Clear();
                search.Toggle();
                view = search.View!;
                view.Find = (_, _) => { Thread.Sleep(150); return [new(@"C:\QA\gibt es nicht\zzqx.pdf", false, default)]; };
                view.Query = "zzqx";
                Press(Key.Enter);
                await Until(() => reports.Count > 0, "Enter before the answer was lost.");
                Check(!search.Panel.IsOpen && reports.Single() == "Die Datei konnte nicht geöffnet werden.", "A missing file is not reported.");
                await Task.Delay(250);
            }
            Console.WriteLine("PASS search: middle of the display, keyboard, apps and files, missing answers, closing.");
        }
        finally
        {
            search?.Dispose();
            behind.Close();
            if (Directory.Exists(home)) Directory.Delete(home, recursive: true);
            _ = SetCursorPos(pointer.X, pointer.Y);
        }

        static void Check(bool fine, string fault) { if (!fine) throw new InvalidOperationException(fault); }

        NativeRect Place()
        {
            _ = GetWindowRect(search!.Panel!.Handle, out var sheet);
            return sheet;
        }

        void Press(Key key)
        {
            var target = (UIElement)Keyboard.FocusedElement;
            var press = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            target.RaiseEvent(press);
            if (press.Handled) return;
            target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target)!, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        }

        void Save(string name)
        {
            var sheet = Place();
            if (folder is null || CopyScreen(sheet.Left - 60, sheet.Top - 40, sheet.Right - sheet.Left + 120, sheet.Bottom - sheet.Top + 80) is not { } image) return;
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using var file = File.Create(Path.Combine(folder, name + ".png"));
            encoder.Save(file);
        }
    });
}
