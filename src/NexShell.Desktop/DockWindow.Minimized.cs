using System.Diagnostics;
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
        public WindowThumbnail? Edge { get; set; }
        public bool Tried { get; set; }
        /// <summary>Place of the picture inside its square tile, in pixels at rest.</summary>
        public PixelRect Inside { get; set; }
        public ImageSource? Icon { get; set; }
        public int Slot { get; init; }
        /// <summary>It came through the air, so its tile must not grow once more.</summary>
        public bool Flown { get; set; }
        public double Shown { get; set; }
        public void Release()
        {
            Picture?.Dispose();
            Edge?.Dispose();
            (Picture, Edge, Tried) = (null, null, false);
        }
    }

    private readonly List<Resting> _resting = [];
    private Button? _trashButton;
    private DockArt? _trashArt;
    private Border? _restDivider;
    private DockRestSheet? _restSheet;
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
            gone.Release();
            if (ReferenceEquals(_hoverRest, gone)) StopPreview();
            if (ReferenceEquals(_hoverButton, gone.Button)) ClearLabel(now: true);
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
        var result = new Resting(window, button, area) { Slot = Enumerable.Range(0, MaxMinimized).First(slot => _resting.All(item => item.Slot != slot)) };
        button.PreviewMouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            ShowMenu(button,
            [
                ("Wiederherstellen", "IconDisplay", () => WindowAction?.Invoke(result.Window, false)),
                ("Fenster schließen", "IconClose", () => CloseWindow?.Invoke(result.Window))
            ]);
        };
        WatchLabel(button, rest: result);
        return result;
    }

    // Small at the corner of the picture. Without a picture it fills the tile.
    private async Task LoadIcon(Resting item, Task<ImageSource?> task)
    {
        if (await task is not { } source || !_resting.Contains(item)) return;
        item.Icon = source;
        if (item.Picture is not null) { PaintMinimized(); return; }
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
            foreach (var item in _resting) { item.Picture?.Hide(); item.Edge?.Hide(); }
            return;
        }
        if (_resting.Count == 0) return;
        double scale = ScreenScale * _settings.DockScale / 100d;
        if (_restSheet is null || _restSheet.Icon != _layout.Icon || Math.Abs(_restSheet.Scale - scale) > .001)
        {
            foreach (var item in _resting) item.Release();
            _restSheet?.Dispose();
            _restSheet = new DockRestSheet(MaxMinimized, _layout.Icon, scale);
        }
        bool fading = false;
        foreach (var item in _resting)
        {
            // Its size is known before it arrives, so the movement ends exactly on it.
            if (!item.Tried) Attach(item);
            // The list of windows follows some moments later. Until then a window that is back must not show up twice.
            if (WindowSuction.Flying(item.Window.Handle) || !CaptionWindows.IsMinimized(item.Window.Handle))
            {
                (item.Flown, item.Shown, item.Artwork.Opacity) = (true, 0, 0);
                item.Picture?.Hide();
                item.Edge?.Hide();
                continue;
            }
            item.Artwork.Opacity = 1;
            if (item.Picture is not { } picture) continue;
            // A window that Windows minimized itself grows together with the place the Dock makes for it.
            double grown = item.Flown ? 1 : Math.Clamp(item.Button.ActualWidth / Math.Max(1, _layout.Width), 0, 1);
            if (Box(item.Artwork, grown) is not { } box || box.Width < 6) { picture.Hide(); item.Edge?.Hide(); continue; }
            picture.Place(Inside(item, box), new(0, 0, picture.Width, picture.Height), 255);
            _restSheet.Set(item.Slot, new Rect(item.Inside.X / scale, item.Inside.Y / scale, item.Inside.Width / scale, item.Inside.Height / scale), item.Icon);
            double rim = DockRestSheet.Rim * box.Width / _layout.Icon;
            box.Inflate(rim, rim);
            item.Edge?.Place(Whole(box), _restSheet.Part(item.Slot), (byte)Math.Round(255 * item.Shown));
            fading |= item.Shown < 1;
        }
        if (fading && !_restFading)
        {
            _restFading = true;
            _restFrame = Stopwatch.GetTimestamp();
            CompositionTarget.Rendering += FadeRest;
        }

        void Attach(Resting item)
        {
            item.Tried = true;
            item.Picture = WindowThumbnail.Rest(OverlayHandle, item.Window, (int)Math.Round(4 * scale));
            if (item.Picture is not { } picture) return;
            item.Edge = WindowThumbnail.Own(OverlayHandle, _restSheet!.Handle);
            int size = (int)Math.Round(_layout.Icon * scale);
            item.Inside = DockPreviewPlacement.Letterbox(new(0, 0, size, size), picture.Width, picture.Height);
            item.Artwork.Children.Clear();
        }
    }

    // Edge and icon come up softly once the picture has its place.
    private bool _restFading;
    private long _restFrame;
    private void FadeRest(object? sender, EventArgs e)
    {
        double part = Stopwatch.GetElapsedTime(_restFrame).TotalMilliseconds / Math.Max(1, _animate ? Theme.Motion(_settings, 150) : 1);
        _restFrame = Stopwatch.GetTimestamp();
        foreach (var item in _resting) item.Shown = Math.Min(1, item.Shown + part);
        PaintMinimized();
        if (_resting.Any(item => item.Shown < 1 && !WindowSuction.Flying(item.Window.Handle) && item.Picture is not null)) return;
        CompositionTarget.Rendering -= FadeRest;
        _restFading = false;
    }

    /// <summary>The square of a tile in pixels of the Dock window, as large as it is drawn right now.</summary>
    private Rect? Box(FrameworkElement artwork, double grown = 1)
    {
        if (PresentationSource.FromVisual(artwork) is not { CompositionTarget: { } target, RootVisual: { } root }) return null;
        double size = _layout.Icon * grown;
        var box = new Rect((artwork.ActualWidth - size) / 2, (artwork.ActualHeight - size) / 2, size, size);
        return Rect.Transform(artwork.TransformToAncestor(root).TransformBounds(box), target.TransformToDevice);
    }

    private static PixelRect Whole(Rect rect)
    {
        int x = (int)Math.Round(rect.X), y = (int)Math.Round(rect.Y);
        return new(x, y, (int)Math.Round(rect.Right) - x, (int)Math.Round(rect.Bottom) - y);
    }

    private PixelRect Inside(Resting item, Rect box)
    {
        double part = box.Width / (_layout.Icon * ScreenScale * _settings.DockScale / 100d);
        return Whole(new Rect(box.X + item.Inside.X * part, box.Y + item.Inside.Y * part, item.Inside.Width * part, item.Inside.Height * part));
    }

    /// <summary>Screen places for windows on their way into the Dock, or null while nothing can land here.</summary>
    internal DockLanding? Landing()
    {
        if (_display is not { } display) return null;
        var area = display.Bounds ?? display.WorkArea;
        if (_suspended || !IsVisible || Surface.Visibility != Visibility.Visible || _trashButton is not { IsVisible: true, Content: FrameworkElement bin } ||
            PresentationSource.FromVisual(bin)?.RootVisual is not UIElement root || Box(bin) is not { } trash)
            return new(area, new(area.X + area.Width / 2 - 24, area.Y + area.Height - 40, 48, 36), new Dictionary<nint, PixelRect>());
        // The same places that PaintMinimized uses, so a picture ends exactly where the Dock goes on with it.
        var corner = root.PointToScreen(new Point());
        PixelRect Screen(PixelRect place) => place with { X = place.X + (int)Math.Round(corner.X), Y = place.Y + (int)Math.Round(corner.Y) };
        var tiles = new Dictionary<nint, PixelRect>();
        foreach (var item in _resting)
            if (item.Button.IsVisible && Box(item.Artwork) is { } box)
                tiles[item.Window.Handle] = Screen(item.Picture is null ? Whole(box) : Inside(item, box));
        // A new tile moves the bin half a step to the right and takes its place on the left.
        trash.Offset(-(_layout.Width + _layout.Gap) / _layout.Icon * trash.Width / 2, 0);
        return new(area, Screen(Whole(trash)), tiles);
    }
}
