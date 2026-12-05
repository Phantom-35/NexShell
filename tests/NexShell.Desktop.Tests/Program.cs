using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Media;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Desktop;
using NexShell.Windows;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
#if NEXSHELL_TASKBAR_LAB
        if (args is ["--taskbar-lab"]) return TaskbarLab.Start();
        if (args.Length > 0 && args[0].StartsWith("--taskbar-lab-", StringComparison.Ordinal)) return TaskbarLab.Run(args);
#endif
        if (args is ["--preview-fixture"]) return DesktopPreviewProbe.Fixture();
        if (args is ["--launch-fixture"]) return DesktopPreviewProbe.Fixture(delay: true);
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/NexShell;component/Styles.xaml")
        });
        new Theme(application.Resources).Apply(new(), systemDark: true, "#CFD9EC");
        Ui.Apply(application.Resources, UiLanguage.English);
        Assert(Ui.Text("Arbeitsprofile") == "Activity profiles", "Mode profile resources must load in English.");
        Ui.Apply(application.Resources, UiLanguage.System);
        if (args is ["--desktop-preview"]) return DesktopPreviewProbe.Run(application);
        if (args is ["--desktop-launch"]) return DesktopPreviewProbe.RunLaunch(application);
        if (args is ["--desktop-glass"]) return DesktopPreviewProbe.RunGlass(application);
        if (args is ["--desktop-glass-placement"]) return DesktopPreviewProbe.RunGlassPlacement(application);
        if (args is ["--desktop-glass-soak"]) return DesktopPreviewProbe.RunGlassSoak(application);
        if (args is ["--desktop-displacement"]) return DesktopPreviewProbe.RunDisplacement(application);
        if (args is ["--desktop-focus"]) return DesktopPreviewProbe.RunFocus(application);
        VerifySwitch(application);
        VerifyLauncher(application);
        return 0;
    }

    private static void VerifySwitch(Application application)
    {
        application.Resources["InterfaceMotion"] = "static";
        var control = new ReportedSwitch
        {
            Style = (Style)application.FindResource("ReportedSwitch"),
            IsThreeState = true,
            IsChecked = null
        };
        control.Measure(new Size(190, 48));
        control.Arrange(new Rect(0, 0, 190, 48));
        var thumb = (FrameworkElement)control.Template.FindName("Thumb", control);
        var offset = (TranslateTransform)thumb.RenderTransform;
        Assert(!offset.IsFrozen && offset.X == 9, "The materialized template must own a mutable unknown-state thumb.");
        control.IsChecked = false;
        Assert(offset.X == 0, "Off must use the left position.");

        int requests = 0;
        control.Requested += (_, _) => requests++;
        var automation = (IToggleProvider)new CheckBoxAutomationPeer(control);
        automation.Toggle();
        Assert(requests == 1 && control.IsChecked == false && offset.X == 0,
            "The accessible action requests a change and waits for the system state.");

        control.IsChecked = true;
        Assert(offset.X == 18, "Confirmed on moves the thumb to the right.");
        application.Resources["InterfaceMotion"] = "animate";
        control.IsChecked = false;
        Assert(!offset.IsFrozen && offset.HasAnimatedProperties, "Motion must run on the instance transform.");
        Console.WriteLine("PASS WPF switch template and Windows-confirmed interaction.");
    }

    private static void VerifyLauncher(Application application)
    {
        var effects = new List<SessionAction>();
        var launcher = new AppLibrary(action => action != SessionAction.Hibernate, action => { effects.Add(action); return true; });
        launcher.Measure(new Size(450, 480));
        launcher.Arrange(new Rect(0, 0, 450, 480));
        var power = (Button)launcher.FindName("PowerButton");
        power.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var menu = (StackPanel)launcher.FindName("SessionContent");
        var choices = menu.Children.OfType<Button>().ToArray();
        Assert(choices.Length == 3, "The flyout shows only available power actions.");
        Assert(((ListBox)launcher.FindName("Results")).Visibility == Visibility.Visible,
            "The application list must stay visible under the flyout.");
        Assert(effects.Count == 0 && launcher.DismissFlyout() && !launcher.DismissFlyout(),
            "Dismissing the flyout should consume just one dismiss and execute no action.");
        power.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        choices = menu.Children.OfType<Button>().ToArray();
        choices[^1].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        var framePump = new DispatcherFrame();
        _ = Task.Delay(350).ContinueWith(_ => application.Dispatcher.BeginInvoke(() => framePump.Continue = false));
        Dispatcher.PushFrame(framePump);
        Assert(effects.SequenceEqual([SessionAction.Restart]) && menu.Children.Count == 0,
            "Explicitly choosing restart forwards one action directly and closes the flyout.");

        var text = new Button { Style = (Style)application.FindResource("TextAction"), Content = "Network description" };
        text.Measure(new Size(180, 36));
        text.Arrange(new Rect(0, 0, 180, 36));
        var label = text.Template.FindName("Label", text);
        Assert(label is ContentPresenter and not ActionGlyph, "A text row must not inherit icon magnification.");

        var frame = new Border();
        using var chrome = new OverlayChrome();
        chrome.Apply(frame, new SurfaceStyle { Material = SurfaceMaterial.Glass, Opacity = 90 }, GlassDensity.Launcher);
        Assert(frame.Background is LinearGradientBrush brush && brush.GradientStops.Any(stop => stop.Color.A < 255),
            "Launcher material must resolve to a translucent analytic brush.");
        var theme = new Theme(application.Resources);
        foreach (bool dark in new[] { true, false })
        {
            theme.Apply(new AppSettings { Theme = AppearanceMode.System }, dark, "#238CD9");
            chrome.Apply(frame, new SurfaceStyle { Material = SurfaceMaterial.Glass, Opacity = 78 }, GlassDensity.Dock);
            var textColor = ((SolidColorBrush)frame.Resources["Text"]).Color;
            var muted = ((SolidColorBrush)frame.Resources["Muted"]).Color;
            var fill = ((SolidColorBrush)application.Resources["ControlTileOn"]).Color;
            var on = ((SolidColorBrush)application.Resources["ControlTileText"]).Color;
            Assert((textColor.R > 127) == dark && (muted.R > 127) == dark, "Secondary glass text must preserve theme polarity.");
            Assert(fill == Theme.Parse("#238CD9") && Theme.Contrast(fill, on) >= 4.5, "Funk controls use a readable Windows accent.");
        }
        Console.WriteLine("PASS direct power flyout, capability filtering, stable text actions, theme and Windows accent.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
