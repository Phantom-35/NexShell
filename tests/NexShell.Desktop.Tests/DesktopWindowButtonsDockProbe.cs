using System.Diagnostics;
using System.IO;
using System.Windows;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static partial class DesktopPreviewProbe
{
    public static int RunWindowButtonsDock(Application app) => Run(app, () => CheckWindowButtonsDock(app));

    // Full screen of a window in another process: Dock and Island leave, answer at the edge and come back.
    private static async Task CheckWindowButtonsDock(Application app)
    {
        var displays = NativeWindows.GetDisplays();
        var display = displays.First(item => item.Primary);
        var area = display.Bounds ?? display.WorkArea;
        var profile = Directory.CreateTempSubdirectory("nexshell-buttons-").FullName;
        var settings = new AppSettings { WelcomeDismissed = true, Pins = ["app:QA.1"], NotchBluetooth = false, NotchMedia = false,
            Phone = new() { Enabled = false }, Widgets = new() { Weather = false } };
        _ = GetCursorPos(out var pointer);
        SetCursorPos(area.X + area.Width / 2, area.Y + area.Height / 2);
        using var fixture = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--preview-fixture") { UseShellExecute = false })!;
        var buttons = new WindowButtons([]);
        try
        {
            using var productivity = new ProductivityWorkspace(profile, (_, _) => { });
            using var widgets = new WidgetWorkspace(profile, _ => { }, (_, _) => { });
            using var gaming = new GamingWorkspace(app.Dispatcher, _ => { });
            using var privacy = new PrivacyWorkspace(app.Dispatcher, profile);
            using var phone = new PhoneWorkspace(app.Dispatcher, profile, productivity, () => null);
            var audio = new OutputAudio();
            using var island = new NotchWorkspace(app.Dispatcher, () => { }, (_, _) => { }, productivity, widgets, phone, gaming, privacy, audio);
            using var dock = new DockWorkspace(profile, audio, () => { }, () => { }, () => { }, _ => { }, (_, _) => { });
            dock.FullscreenChanged += island.FullscreenChanged;
            using var peek = new EdgePeek(dock.Peek, island.Peek);
            dock.Update(settings, display, true, false, displays);
            island.Update(settings, display, display, false, null, []);
            await Until(() => Shown<DockWindow>() && Shown<NotchWindow>(), "Dock and Island must be visible first.");

            nint window = 0;
            await Until(() => (window = CaptionWindows.Candidates().FirstOrDefault(item => CaptionWindows.ProcessOf(item) == (uint)fixture.Id)) != 0, "The test window is missing.");
            await Until(() => buttons.Find(window) is not null, "The test window needs buttons.");
            CaptionWindows.BeginDrag(window);
            var before = CaptionWindows.Place(window)!.Value.Bounds;
            if (!CaptionWindows.IsForeground(window))
            {
                // Windows only hands over the focus after a real click.
                SetCursorPos(before.X + 200, before.Y + 120); mouse_event(2, 0, 0, 0, 0); mouse_event(4, 0, 0, 0, 0);
                await Until(() => CaptionWindows.IsForeground(window), "The test window needs the focus.");
            }
            SetCursorPos(area.X + area.Width / 2, area.Y + area.Height / 2);

            buttons.Press(window, CaptionButton.Fill);
            await Until(() => CaptionWindows.Fills(window), "Green must fill the display.");
            await Until(() => !Shown<DockWindow>(), "The Dock must leave.");
            await Until(() => !Shown<NotchWindow>(), "The Island must leave.");

            SetCursorPos(area.X + area.Width / 2, area.Y + area.Height - 1);
            await Until(Shown<DockWindow>, "The Dock must answer at the lower edge.");
            if (Shown<NotchWindow>()) throw new InvalidOperationException("The lower edge must not bring the Island.");
            SetCursorPos(area.X + area.Width / 2, area.Y + area.Height / 2);
            await Until(() => !Shown<DockWindow>(), "The Dock must leave again.");
            SetCursorPos(area.X + area.Width / 2, area.Y);
            await Until(Shown<NotchWindow>, "The Island must answer at the upper edge.");
            SetCursorPos(area.X + area.Width / 2, area.Y + area.Height / 2);
            await Until(() => !Shown<NotchWindow>(), "The Island must leave again.");

            buttons.Press(window, CaptionButton.Zoom);
            await Until(() => Shown<DockWindow>() && Shown<NotchWindow>(), "Dock and Island must return with the previous size.");
            await Until(() => CaptionWindows.Place(window)!.Value.Bounds == before, "The previous size must return.");

            // Turning the buttons off while a window is full gives the size back as well.
            buttons.Press(window, CaptionButton.Fill);
            await Until(() => CaptionWindows.Fills(window), "Green must fill the display again.");
            buttons.Dispose();
            await Until(() => CaptionWindows.Place(window)!.Value.Bounds == before, "Turning off must restore the size.");
            Console.WriteLine("Window buttons with Dock and Island: OK");
        }
        finally
        {
            SetCursorPos(pointer.X, pointer.Y);
            buttons.Dispose();
            if (!fixture.HasExited) fixture.Kill();
            try { Directory.Delete(profile, true); } catch (IOException) { }
        }

        bool Shown<T>() where T : Window => app.Windows.OfType<T>().Any(item => item.IsVisible);
        static async Task Until(Func<bool> done, string message)
        {
            for (int i = 0; i < 80; i++) { if (done()) return; await Task.Delay(50); }
            throw new InvalidOperationException(message);
        }
    }
}
