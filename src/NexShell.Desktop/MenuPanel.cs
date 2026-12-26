using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>The glass sheet below the menu bar. One menu, the devices or the quick settings at a time.</summary>
internal sealed class MenuPanel : OverlayWindow
{
    private const int Below = 6;
    private readonly Border _surface = new();
    private readonly OverlayChrome _chrome = new();
    private DockUtilities? _utilities;
    private (Display Display, int Left, bool Right)? _place;

    /// <summary>The bar handles its own clicks: the same entry closes, another one switches.</summary>
    internal Func<bool>? PointerOnBar { get; set; }
    internal event Action? Dismissed;

    public MenuPanel()
    {
        Title = "NexShell Menu";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = ShowInTaskbar = false;
        AllowsTransparency = Topmost = UseLayoutRounding = true;
        Background = Brushes.Transparent;
        FontWeight = FontWeights.Medium;
        FontSize = 13;
        SetResourceReference(FontFamilyProperty, "InterfaceFont");
        SetResourceReference(ForegroundProperty, "Text");
        Content = _surface;
        _chrome.TrackBackdrop(_surface, this);
        PreviewKeyDown += (_, e) =>
        {
            if (_utilities is not null || e.Key is not (Key.Down or Key.Up)) return;
            e.Handled = true;
            if (Keyboard.FocusedElement is UIElement focused && !ReferenceEquals(focused, this))
                focused.MoveFocus(new TraversalRequest(e.Key == Key.Down ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous));
            else _surface.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        };
    }

    internal bool IsOpen => _surface.Child is not null;
    internal nint Handle => new WindowInteropHelper(this).Handle;

    internal void Open(Display display, AppSettings settings, FrameworkElement content, int left, bool right)
    {
        Release();
        _utilities = content as DockUtilities;
        KeyboardNavigation.SetTabNavigation(content, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetDirectionalNavigation(content, KeyboardNavigationMode.Cycle);
        _surface.Child = content;
        _surface.Padding = _utilities is null ? new Thickness(6) : default;
        _chrome.Pieces = _utilities is { } separate ? () => separate.Pieces : null;
        _chrome.Apply(_surface, new SurfaceStyle { Material = SurfaceMaterial.Glass, Opacity = settings.Customization.Dock.Surface.Opacity,
            Radius = _utilities is null ? 16 : 26, BorderWidth = 1, Shadow = 0 }, _utilities is null ? GlassDensity.Launcher : GlassDensity.Controls);
        _place = (display, left, right);
        Fit();
        WatchDismiss(true);
        SetKeyboardMode(true);
        ResetDismissFocus();
        _chrome.PresentBackdrop();
    }

    /// <summary>Measures the content again, for example after a page of the menu changed.</summary>
    internal void Fit()
    {
        if (_place is not { } place) return;
        var bounds = place.Display.Bounds ?? place.Display.WorkArea;
        for (int pass = 0; pass < 2; pass++)
        {
            double scale = ScreenScale;
            int top = (int)Math.Round((MenuBarWindow.BarHeight + Below) * scale);
            double room = (bounds.Height - top) / scale - 24;
            _surface.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var size = _utilities is null ? _surface.DesiredSize : new Size(350, 580);
            // The menu starts under its entry and never leaves the display.
            int free = Math.Max(0, bounds.Width - (int)Math.Ceiling((size.Width + 16) * scale));
            int shift = place.Right ? 0 : Math.Clamp(place.Left - (int)Math.Round(8 * scale), 0, free);
            Present(place.Display with { WorkArea = new(bounds.X + shift, bounds.Y + top, bounds.Width - shift, bounds.Height - top) },
                size.Width, Math.Min(size.Height, room), OverlayEdge.Top, 0, place.Right ? OverlayAlignment.Right : OverlayAlignment.Left);
        }
    }

    internal void Dismiss()
    {
        if (!IsOpen) return;
        Release();
        WatchDismiss(false);
        SetKeyboardMode(false);
        _place = null;
        Hide();
        Dismissed?.Invoke();
    }

    private void Release()
    {
        _utilities?.Dispose();
        _utilities = null;
        _surface.Child = null;
    }

    protected override bool DismissTransient(bool explicitRequest)
    {
        if (!IsOpen || !explicitRequest && PointerOnBar?.Invoke() == true) return false;
        Dismiss();
        return true;
    }

    protected override void OnClosed(EventArgs e)
    {
        Release();
        _chrome.Dispose();
        base.OnClosed(e);
    }
}

/// <summary>Plain text rows in groups, the way a menu under a bar reads best.</summary>
internal sealed class MenuList : StackPanel
{
    public MenuList() => MinWidth = 228;

    public Button Row(string text, Action run, string? detail = null, bool enabled = true, ImageSource? icon = null)
    {
        var content = new DockPanel();
        if (icon is not null)
        {
            var image = new Image { Source = icon, Width = 20, Height = 20, Margin = new Thickness(0, 0, 10, 0) };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            content.Children.Add(image);
        }
        if (detail is not null)
        {
            var note = new TextBlock { Text = detail, FontSize = 12, Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            note.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            DockPanel.SetDock(note, Dock.Right);
            content.Children.Add(note);
        }
        content.Children.Add(new TextBlock { Text = text, MaxWidth = 300, VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis });
        var button = new Button { Content = content, Height = 30, Padding = new Thickness(10, 0, 10, 0), FontSize = 13, IsEnabled = enabled,
            HorizontalContentAlignment = HorizontalAlignment.Stretch };
        button.SetResourceReference(StyleProperty, "TextAction");
        AutomationProperties.SetName(button, detail is null ? text : text + " · " + detail);
        button.Click += (_, _) => run();
        Children.Add(button);
        return button;
    }

    public void Line()
    {
        var line = new Border { Height = 1, Margin = new Thickness(10, 5, 10, 5), Opacity = .6 };
        line.SetResourceReference(Border.BackgroundProperty, "Outline");
        Children.Add(line);
    }

    public void Title(string text)
    {
        var title = new TextBlock { Text = text, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 6, 10, 6) };
        title.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        Children.Add(title);
    }

    public void Note(string text)
    {
        var note = new TextBlock { Text = text, FontSize = 12, MaxWidth = 250, Margin = new Thickness(10, 2, 10, 8), TextWrapping = TextWrapping.Wrap };
        note.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        Children.Add(note);
    }
}
