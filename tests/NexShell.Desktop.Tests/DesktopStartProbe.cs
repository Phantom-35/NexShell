using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

// Start with the programs of this PC. Prints counts and times only, never names, so the output can be shared.
internal static partial class DesktopPreviewProbe
{
    internal static int RunStart(Application app, string profile) => Run(app, () => CheckStart(app, Path.GetFullPath(profile)));

    private static async Task CheckStart(Application app, string profile)
    {
        Directory.CreateDirectory(profile);
        var display = NativeWindows.GetDisplays().First(item => item.Primary);
        var settings = new AppSettings { WelcomeDismissed = true, DockHideInFullscreen = false, DockPreviews = false };
        var watch = Stopwatch.StartNew();
        using var dock = new DockWorkspace(profile, new OutputAudio(), () => { }, () => { }, () => { }, updated => settings = updated,
            (message, error) => { if (error is not null) throw new InvalidOperationException(message, error); });
        dock.Update(settings, display, true, true, [display]);
        await Until(() => dock.Catalog.Length > 0, "Windows App catalog was unavailable.", 15000);
        Console.WriteLine($"Catalog: {dock.Catalog.Length} entries after {watch.ElapsedMilliseconds} ms.");
        // Stays in the given folder. It names the programs of this PC and is not meant for sharing.
        var grid = StartCatalog.Arrange(dock.Catalog, []);
        await File.WriteAllLinesAsync(Path.Combine(profile, "start-grid.txt"), grid.Select(item => item.Folder is { } folder
            ? $"[{folder.Name}] " + string.Join(" | ", folder.Apps.Select(app => app.Name + ":" + AppGroups.Of(app))) : item.Name + " :" + AppGroups.Of(item.App!))
            .Concat(dock.Catalog.Where(StartCatalog.IsExtra).Select(app => "- " + app.Name))
            .Concat(dock.Catalog.Where(app => app.Aliases.Length > 0).Select(app => "= " + app.Name)));
        Console.WriteLine($"Grid: {grid.Length} tiles, {grid.Count(item => item.Folder is not null)} folders, {dock.Catalog.Count(StartCatalog.IsExtra)} documents and uninstallers aside, " +
            $"{dock.Catalog.Sum(app => app.Aliases.Length)} joined, {dock.Catalog.Count(app => app.Target is not null && app.Folder is null)} without a known place.");
        await Task.Delay(2500);
        AppLibrary? previous = null;
        for (int round = 1; round <= 2; round++)
        {
            watch.Restart();
            dock.ShowLibrary();
            var window = app.Windows.OfType<DockWindow>().Single();
            var library = (AppLibrary)((ContentControl)window.FindName("InlineContent")).Content;
            await library.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Loaded);
            var (first, all) = Icons(library);
            long shown = watch.ElapsedMilliseconds, last = shown;
            int ready = first;
            while (ready < all && watch.ElapsedMilliseconds < 12000)
            {
                await Task.Delay(8);
                (int now, all) = Icons(library);
                if (now != ready) (ready, last) = (now, watch.ElapsedMilliseconds);
            }
            Console.WriteLine($"Open {round}: Start after {shown} ms with {first} of {all} icons, {ready} of {all} after {last} ms.");
            if (previous is not null && previous != library)
                throw new InvalidOperationException("The same Dock should reuse Start.");
            previous = library;
            window.DismissPanel();
            await Task.Delay(500);
            if (library.IsVisible || library.IsKeyboardFocusWithin || library.Parent is null)
                throw new InvalidOperationException("Resting Start must keep its parent without keeping visibility or focus.");
        }

        // Reading the programs again in the background holds nothing up, clears an old error and never swallows a refresh.
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        FieldInfo Field(string name) => typeof(DockWorkspace).GetField(name, hidden) ?? throw new MissingFieldException(name);
        bool Loading() => (bool)Field("_loading").GetValue(dock)!;
        var shell = (ShellApps)typeof(DockWorkspace).GetProperty("Shell", hidden)!.GetValue(dock)!;
        await Until(() => !Loading(), "The first reading did not end.", 15000);
        await shell.Run(() => 0);
        var before = dock.Catalog;
        Field("_status").SetValue(dock, "Windows-Apps konnten nicht geladen werden. Aktualisieren versucht es erneut.");
        Field("_catalogRead").SetValue(dock, -100_000L);
        watch.Restart();
        dock.ShowLibrary();
        if (!Loading()) throw new InvalidOperationException("Opening Start did not look for new programs.");
        await shell.Run(() => 0);
        long free = watch.ElapsedMilliseconds;
        await Until(() => !Loading(), "The quiet reading did not end.", 15000);
        long read = watch.ElapsedMilliseconds;
        Console.WriteLine($"Quiet reading: {read} ms, a launch would have waited {free} ms.");
        if (free > read / 2 && free > 250) throw new InvalidOperationException("The quiet reading holds launches up.");
        if ((string)Field("_status").GetValue(dock)! != "") throw new InvalidOperationException("An old load error stayed.");
        if (!ReferenceEquals(before, dock.Catalog)) throw new InvalidOperationException("An unchanged catalog was replaced.");
        Field("_catalogRead").SetValue(dock, -100_000L);
        app.Windows.OfType<DockWindow>().Single().DismissPanel();
        await Task.Delay(400);
        dock.ShowLibrary();
        _ = (Task)typeof(DockWorkspace).GetMethod("LoadCatalog", hidden)!.Invoke(dock, [false])!;
        await Until(() => !Loading() && !ReferenceEquals(before, dock.Catalog), "A refresh during the quiet reading was lost.", 15000);
        app.Windows.OfType<DockWindow>().Single().DismissPanel();

        static (int Ready, int All) Icons(AppLibrary library)
        {
            // Only what lies in the visible part of the list, without the lines WPF prepares below it. Folders draw their own face.
            var list = (ListBox)library.FindName("Results");
            var images = Descendants<Image>(list).Where(image => image.IsVisible && image.TranslatePoint(new Point(0, image.ActualHeight), list).Y is var y && y > 0 && y < list.ActualHeight &&
                image.DataContext?.GetType().GetProperty("Contents")?.GetValue(image.DataContext) is null).ToArray();
            return (images.Count(image => image.Source is not null), images.Length);
        }
    }
}
