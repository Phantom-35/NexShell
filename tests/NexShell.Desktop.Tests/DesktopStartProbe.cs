using System.Diagnostics;
using System.IO;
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
            window.DismissPanel();
            await Task.Delay(500);
        }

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
