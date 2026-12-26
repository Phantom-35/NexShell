using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

/// <summary>The part of the Dock behind the line: minimized windows as small live pictures, then the recycle bin.</summary>
public partial class DockWindow
{
    private const int MaxMinimized = 5;
    private sealed class Resting(TrackedWindow window, Button button, Grid artwork)
    {
        public TrackedWindow Window { get; set; } = window;
        public Button Button { get; } = button;
        public Grid Artwork { get; } = artwork;
        public WindowThumbnail? Picture { get; set; }
        public bool Tried { get; set; }
        public Border? Rim { get; set; }
    }

    private readonly List<Resting> _resting = [];
    private Button? _trashButton;
    private DockArt? _trashArt;
    private Border? _restDivider;
    internal event Action? EmptyTrash;
    internal event Action? Placed;
    internal void ShowArrived() => PaintMinimized();

    private TrackedWindow[] MinimizedWindows(IEnumerable<DockEntry> entries) => entries.SelectMany(entry => entry.Windows)
        .Where(window => window.Minimized).DistinctBy(window => window.Handle).ToArray();

    // Keeps the order in which the windows arrived.
    private void SyncMinimized(DockEntry[] entries)
    {
        var current = MinimizedWindows(entries);
        foreach (var gone in _resting.Where(item => current.All(window => window.Handle != item.Window.Handle || window.ProcessId != item.Window.ProcessId)).ToArray())
        {
            gone.Picture?.Dispose();
            if (ReferenceEquals(_hoverButton, gone.Button)) ClearLabel();
            _resting.Remove(gone);
        }
        foreach (var window in current)
        {
            var known = _resting.FirstOrDefault(item => item.Window.Handle == window.Handle);
            if (known is null)
            {
                if (_resting.Count >= MaxMinimized) continue;
                known = CreateResting(window);
                _resting.Add(known);
                // Only now, because a cached icon is there at once and looks for its tile.
                var owner = entries.First(entry => entry.Windows.Contains(window));
                if (_icons is { } icons && (owner.CanLaunch ? owner.Key : owner.Executable) is { } key) _ = LoadIcon(known, icons.Get(key, owner.Executable));
            }
            known.Window = window;
            AutomationProperties.SetName(known.Button, window.Title);
        }
    }

    private Resting CreateResting(TrackedWindow window)
    {
        var artwork = CreateGlyph("IconApp");
        var area = new Grid { IsHitTestVisible = false };
        area.Children.Add(artwork);
        var button = CreateButton(window.Title, "IconApp", (sender, _) =>
        {
            CloseInline();
            if (_resting.FirstOrDefault(item => ReferenceEquals(item.Button, sender)) is { } item) WindowAction?.Invoke(item.Window, false);
        });
        button.Content = area;
        var result = new Resting(window, button, area);
        button.PreviewMouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            ShowMenu(button,
            [
                ("Wiederherstellen", "IconDisplay", () => WindowAction?.Invoke(result.Window, false)),
                ("Fenster schließen", "IconClose", () => CloseWindow?.Invoke(result.Window))
            ]);
        };
        WatchLabel(button);
        return result;
    }

    // Only visible when Windows has no picture of the window.
    private async Task LoadIcon(Resting item, Task<ImageSource?> task)
    {
        if (await task is not { } source || !_resting.Contains(item) || item.Rim is not null) return;
        item.Artwork.Children.Clear();
        item.Artwork.Children.Add(new Image { Source = source, Width = _layout.Icon, Height = _layout.Icon });
    }

    private void CreateTrash()
    {
        _trashArt = new DockArt(trash: true);
        _trashButton = CreateButton("", "IconApp", (_, _) => { CloseInline(); if (!RecycleBin.Open()) Report?.Invoke("Der Papierkorb konnte nicht geöffnet werden."); });
        _trashButton.Content = new Grid { IsHitTestVisible = false, Children = { _trashArt } };
        _trashButton.PreviewMouseRightButtonUp += (sender, e) =>
        {
            e.Handled = true;
            var rows = new List<(string, string, Action)> { ("Öffnen", "IconFolder", () => RecycleBin.Open()) };
            if (_trashArt.Full) rows.Add(("Papierkorb leeren …", "IconDelete", () => EmptyTrash?.Invoke()));
            ShowMenu((Button)sender, rows);
        };
        WatchLabel(_trashButton);
        _restDivider = Divider();
    }

    internal void SetTrash(bool full) { if (_trashArt is not null) _trashArt.Full = full; }

    /// <summary>Places the live pictures over their tiles. They follow every step of the magnification.</summary>
    private void PaintMinimized()
    {
        if (_suspended || !IsVisible || Surface.Visibility != Visibility.Visible)
        {
            foreach (var item in _resting) item.Picture?.Hide();
            return;
        }
        foreach (var item in _resting)
        {
            bool flying = WindowSuction.Busy(item.Window.Handle);
            item.Artwork.Opacity = flying ? 0 : 1;
            // Its size is known before it arrives, so the movement ends exactly on it.
            if (item.Picture is null && !item.Tried)
            {
                item.Tried = true;
                item.Picture = WindowThumbnail.Rest(OverlayHandle, item.Window);
                if (item.Picture is { } picture) Frame(item, picture);
            }
            if (flying) { item.Picture?.Hide(); continue; }
            if (item.Picture is null || Place(item.Artwork) is not { } area) continue;
            item.Picture.Move(area);
        }

        // A dark window on dark glass would look like a hole. A fine light line gives it an edge.
        void Frame(Resting item, WindowThumbnail picture)
        {
            double ratio = Math.Min(_layout.Icon / (double)Math.Max(1, picture.Width), _layout.Icon / (double)Math.Max(1, picture.Height));
            item.Rim = new Border { Width = Math.Round(picture.Width * ratio) + 2, Height = Math.Round(picture.Height * ratio) + 2, CornerRadius = new CornerRadius(2.5),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, BorderThickness = new Thickness(1),
                BorderBrush = Theme.Brush(Color.FromArgb(120, 255, 255, 255)) };
            item.Artwork.Children.Clear();
            item.Artwork.Children.Add(item.Rim);
        }

        PixelRect? Place(FrameworkElement artwork)
        {
            if (PresentationSource.FromVisual(artwork) is not { CompositionTarget: { } target, RootVisual: { } root }) return null;
            var box = new Rect((artwork.ActualWidth - _layout.Icon) / 2, (artwork.ActualHeight - _layout.Icon) / 2, _layout.Icon, _layout.Icon);
            var device = Rect.Transform(artwork.TransformToAncestor(root).TransformBounds(box), target.TransformToDevice);
            return new((int)Math.Round(device.X), (int)Math.Round(device.Y), (int)Math.Round(device.Width), (int)Math.Round(device.Height));
        }
    }

    /// <summary>Screen places for windows on their way into the Dock, or null while nothing can land here.</summary>
    internal DockLanding? Landing()
    {
        if (_display is not { } display) return null;
        var area = display.Bounds ?? display.WorkArea;
        if (_suspended || !IsVisible || Surface.Visibility != Visibility.Visible || _trashButton is not { IsVisible: true } trash)
            return new(area, new(area.X + area.Width / 2 - 24, area.Y + area.Height - 40, 48, 36), new Dictionary<nint, PixelRect>());
        double scale = ScreenScale * _settings.DockScale / 100d;
        int icon = (int)Math.Round(_layout.Icon * scale), half = (int)Math.Round((_layout.Width + _layout.Gap) * scale / 2);
        PixelRect Box(FrameworkElement element, int shift)
        {
            var centre = element.PointToScreen(new Point(element.ActualWidth / 2, element.ActualHeight / 2));
            return new((int)centre.X - icon / 2 + shift, (int)centre.Y - icon / 2, icon, icon);
        }
        var tiles = _resting.Where(item => item.Button.IsVisible).ToDictionary(item => item.Window.Handle, item =>
        {
            var box = Box(item.Button, 0);
            return item.Picture is { } picture ? DockPreviewPlacement.Letterbox(box, picture.Width, picture.Height) : box;
        });
        // A new tile moves the bin half a step to the right and takes its place on the left.
        return new(area, Box(trash, -half), tiles);
    }
}
