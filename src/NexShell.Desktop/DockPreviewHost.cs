using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

// DWM requires a top-level destination. The passive, owned HWND is the image
// plane of the dock hover surface. It never accepts keyboard focus.
internal sealed class DockPreviewHost : IDisposable
{
    private readonly Window _window;
    private readonly OverlayChrome _chrome = new();
    private readonly Grid _grid = new();
    private readonly List<WindowThumbnail> _links = [];
    private readonly List<(TrackedWindow Window, Button Image, SoftText Title)> _tiles = [];
    private nint _handle;
    private bool _disposed;

    private DockPreviewHost(Window owner)
    {
        var frame = new Border { Child = _grid, Padding = new Thickness(8, 6, 8, 8), BorderThickness = new Thickness(1) };
        _window = new Window
        {
            Owner = owner, ShowInTaskbar = false, ShowActivated = false, Topmost = true, AllowsTransparency = true,
            ResizeMode = ResizeMode.NoResize, WindowStyle = WindowStyle.None, Content = frame,
            Title = Ui.Text("Dock-Fenstervorschau"), UseLayoutRounding = true, Background = Brushes.Transparent
        };
        _window.SetResourceReference(Window.FontFamilyProperty, "InterfaceFont");
        _chrome.TrackBackdrop(frame, _window);
        _chrome.Apply(frame, new SurfaceStyle { Material = SurfaceMaterial.Glass, Opacity = 100, Radius = 9, BorderWidth = 1 },
            GlassDensity.Preview);
        _window.Closed += (_, _) => Release();
    }

    public bool PointerInside => _handle != 0 && NativeWindows.PointerOnWindow(_handle);

    public static DockPreviewHost? Open(Window owner, Button anchor, FrameworkElement dock, Display display,
        IReadOnlyList<TrackedWindow> windows, DockIcons? icons, DockEntry entry, Action<TrackedWindow> activate, Action<TrackedWindow> close)
    {
        double dpi = PresentationSource.FromVisual(anchor)?.CompositionTarget?.TransformToDevice.M11 ?? 1;
        var center = anchor.PointToScreen(new Point(anchor.ActualWidth / 2, 0));
        var top = dock.PointToScreen(new Point(0, 0));
        var placement = DockPreviewPlacement.Fit(display.WorkArea, (int)center.X, (int)top.Y, dpi, windows.Count);
        if (placement.Count == 0) return null;

        var preview = new DockPreviewHost(owner);
        try
        {
            foreach (var source in windows.Take(placement.Count))
                preview.AddTile(source, activate, close);
            preview._handle = new WindowInteropHelper(preview._window).EnsureHandle();
            HwndSource.FromHwnd(preview._handle)?.AddHook(NoActivate);
            NativeWindows.SetPassive(preview._handle);
            NativeWindows.PreferRoundedCorners(preview._handle);
            NativeWindows.SetBounds(preview._handle, placement.Bounds);
            preview._window.Show();
            NativeWindows.SetBounds(preview._handle, placement.Bounds);
            preview._window.UpdateLayout();
            preview._chrome.PresentBackdrop();
            preview.RenderThumbnails();
            if (icons is not null) _ = preview.LoadIcons(icons, entry);
            return preview;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            preview.Dispose();
            return null;
        }
    }

    private readonly List<Image> _images = [];

    private async Task LoadIcons(DockIcons icons, DockEntry entry)
    {
        var source = await icons.Get(entry.Key, entry.Executable);
        if (_disposed || _handle == 0 || source is null) return;
        foreach (var image in _images) image.Source = source;
    }

    private static nint NoActivate(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
    {
        if (message != 0x0021) return 0;
        handled = true;
        return 3;
    }

    private void AddTile(TrackedWindow source, Action<TrackedWindow> activate, Action<TrackedWindow> close)
    {
        int column = _grid.ColumnDefinitions.Count;
        _grid.ColumnDefinitions.Add(new ColumnDefinition());
        var tile = new DockPanel { Margin = new Thickness(5, 0, 5, 0) };
        Grid.SetColumn(tile, column);
        _grid.Children.Add(tile);

        var labelRow = new DockPanel { Height = 30, Margin = new Thickness(2, 1, 0, 4) };
        DockPanel.SetDock(labelRow, Dock.Top);
        tile.Children.Add(labelRow);
        var dismiss = ActionButton(Ui.Format("{0} schließen", source.Title), () => close(source));
        dismiss.Width = 28;
        dismiss.MinHeight = 0;
        dismiss.SetResourceReference(FrameworkElement.StyleProperty, "DockIconButton");
        InterfaceIcon.Set(dismiss, "IconClose", 12);
        DockPanel.SetDock(dismiss, Dock.Right);
        labelRow.Children.Add(dismiss);
        var appIcon = new Grid { Width = 18, Margin = new Thickness(0, 0, 6, 0) };
        appIcon.Children.Add(InterfaceIcon.Create("IconApp", 13));
        var icon = new Image { Width = 16, Height = 16 };
        appIcon.Children.Add(icon);
        _images.Add(icon);
        DockPanel.SetDock(appIcon, Dock.Left);
        labelRow.Children.Add(appIcon);
        var title = new SoftText { Text = source.Title, TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
        title.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        labelRow.Children.Add(title);

        var image = ActionButton(source.Title, () => activate(source));
        image.SetResourceReference(FrameworkElement.StyleProperty, "DockIconButton");
        image.VerticalAlignment = VerticalAlignment.Stretch;
        image.HorizontalAlignment = HorizontalAlignment.Stretch;
        var fallbackLabel = new SoftText { Text = Ui.Text(source.Minimized ? "Minimiert · Wiederherstellen" : "Livebild nicht verfügbar"),
            FontSize = 10, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
        fallbackLabel.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        image.Content = fallbackLabel;
        AutomationProperties.SetItemStatus(image, fallbackLabel.Text);
        var well = new Border { Child = image, CornerRadius = new CornerRadius(8) };
        well.SetResourceReference(Border.BackgroundProperty, "Raised");
        tile.Children.Add(well);
        _tiles.Add((source, image, title));
    }

    public void Retitle(IReadOnlyList<TrackedWindow> windows)
    {
        foreach (var (source, _, title) in _tiles)
            if (windows.FirstOrDefault(window => window.Handle == source.Handle) is { } current && title.Text != current.Title) title.Text = current.Title;
    }

    private static Button ActionButton(string name, Action action)
    {
        var button = new Button { ToolTip = name };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => action();
        return button;
    }

    private void RenderThumbnails()
    {
        var matrix = HwndSource.FromHwnd(_handle)?.CompositionTarget?.TransformToDevice ?? Matrix.Identity;
        foreach (var (source, image, _) in _tiles)
        {
            var origin = matrix.Transform(image.TranslatePoint(new Point(), _grid));
            var inset = matrix.Transform(_grid.TranslatePoint(new Point(), (UIElement)_window.Content));
            var rect = new PixelRect((int)Math.Ceiling(origin.X + inset.X + 3), (int)Math.Ceiling(origin.Y + inset.Y + 3),
                (int)Math.Floor(image.ActualWidth * matrix.M11 - 6), (int)Math.Floor(image.ActualHeight * matrix.M22 - 6));
            if (WindowThumbnail.Show(_handle, source, rect, (int)Math.Round(4 * matrix.M11)) is not { } link) continue;
            _links.Add(link);
            image.Content = null;
            AutomationProperties.SetItemStatus(image, Ui.Text("Live-Vorschau"));
        }
    }

    private void Release()
    {
        _chrome.Dispose();
        foreach (var link in _links) link.Dispose();
        _links.Clear();
        _images.Clear();
        _handle = 0;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Release();
        _window.Close();
    }
}
