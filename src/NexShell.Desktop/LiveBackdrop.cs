using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;
using Windows.System;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WinRT;

namespace NexShell.Desktop;

// The compositor owns the blurred scene. The layer below the WPF HWND does
// not present a texture to NexShell and never participates in input/focus.
internal sealed class LiveBackdrop(Border surface, Window owner, Action<bool> changed, GlassBody? body = null, bool moving = false) : IDisposable
{
    private PassiveWindow? _host;
    private DesktopWindowTarget? _target;
    private ContainerVisual? _root;
    private CompositionBackdropBrush? _brush;
    private readonly List<Plate> _plates = [];
    private Func<IEnumerable<Border>>? _pieces;
    private bool _light;
    private Piece[] _bounds = [];
    private (int X, int Y, int Width, int Height) _hostBounds;
    private readonly Queue<(int Due, Piece[] Pieces)> _following = [];
    private int _frame;
    private bool _visible;
    private bool _active;
    private bool _tracking;
    private readonly Patience _trouble = new();
    private bool _stopping;
    private bool _scheduled;
    private int _radius;
    private float _opacity = 1;

    // Nested rounded shapes. Light and color gather toward the rim like in a thick
    // glass edge. Windows rejects any transform of a backdrop brush, so the rim
    // cannot bend the scene geometrically.
    private static readonly (float Inset, float Glow, float Saturation)[] Profile =
        [(0, .11f, 1.7f), (1, .05f, 1.6f), (2.5f, .02f, 1.5f), (5, 0, 1.4f)];

    /// <summary>Second blur of the shared glass in layout units. The Island calms its scene through its own range.</summary>
    private const float Calm = 26;

    /// <summary>One rounded shape in screen pixels. Scale turns layout units into pixels.</summary>
    private readonly record struct Piece(int X, int Y, int Width, int Height, float Radius, float Scale, float Opacity);

    /// <summary>The nested lenses of one shape.</summary>
    private sealed class Plate(ContainerVisual root)
    {
        public ContainerVisual Root { get; } = root;
        public List<Lens> Lenses { get; } = [];
        public bool Toned { get; set; }
        /// <summary>The bent wallpaper above the live glass. Weaker while a window lies below.</summary>
        public ContainerVisual? Liquid { get; set; }
        public List<Bend> Bends { get; } = [];
        public LiquidLens.Scene? Scene { get; set; }
        /// <summary>Dims or brightens the bent picture for the text. A plain colour can change at once, an effect can not.</summary>
        public Bend? Shade { get; set; }
        public bool Program { get; set; }
        public global::Windows.UI.Color? Tone { get; set; }
        public Piece? Geometry { get; set; }
        public bool? Sheet { get; set; }
        public bool Soft { get; set; }
        public bool Clear { get; set; }
        /// <summary>The state last drawn. Layout runs with every frame of an animation, the glass only when something moved.</summary>
        public (Piece Piece, LiquidLens.Scene? Scene, bool Light, bool Covered, int Version, bool Frosted)? Drawn { get; set; }
        public float Strength { get; set; }
        public float Calm { get; set; }
    }

    private sealed record Lens(SpriteVisual Visual, CompositionRoundedRectangleGeometry Geometry, CompositionGeometricClip Clip,
        (float Inset, float Glow, float Saturation) Step)
    {
        public CompositionEffectBrush? Brush { get; set; }
    }

    /// <summary>One ring of the liquid edge, or the calm middle.</summary>
    private sealed record Bend(SpriteVisual Visual, CompositionRoundedRectangleGeometry Geometry, CompositionGeometricClip Clip,
        CompositionSurfaceBrush Picture)
    {
        public CompositionEffectBrush? Brush { get; set; }
    }

    private const int Rings = 14;
    private GlassDensity _density = GlassDensity.Dock;

    /// <summary>
    /// Hints and the closed Island are too small for a lens and lie above other glass, which the wallpaper would hide.
    /// They keep the frosted glass that shows what is really below.
    /// </summary>
    private bool Frosted => _density is GlassDensity.Compact or GlassDensity.Hint;

    /// <summary>What the surface shows right now. Set before <see cref="Request"/>.</summary>
    public GlassDensity Density
    {
        set
        {
            if (_density == value) return;
            bool before = Frosted;
            _density = value;
            if (before != Frosted && _visible) SceneChanged();
        }
    }

    /// <summary>True while every shape has a wallpaper to bend, so the content above needs far less tint.</summary>
    public bool IsClear { get; private set; }

    private static readonly global::Windows.UI.ViewManagement.UISettings Effects = new();

    /// <param name="pieces">Separate glass shapes inside the surface. Null makes the whole surface one shape.</param>
    public void Request(bool enabled, int radius, bool light, Func<IEnumerable<Border>>? pieces = null)
    {
        bool radiusChanged = _radius != radius || _pieces != pieces;
        if (_pieces != pieces) { _bounds = []; _hostBounds = default; }
        _pieces = pieces;
        _radius = radius;
        if (_light != light)
        {
            _light = light;
            foreach (var plate in _plates) plate.Toned = false;
            _bounds = [];
            radiusChanged = true;
        }
        if (!enabled || !Effects.AdvancedEffectsEnabled)
        {
            Stop();
            return;
        }
        if (_stopping || !_trouble.Ready(Environment.TickCount64)) return;
        if (_tracking)
        {
            if (radiusChanged) Schedule();
            return;
        }
        _tracking = true;
        LiquidLens.Join(this);
        surface.LayoutUpdated += LayoutUpdated;
        surface.IsVisibleChanged += VisibilityChanged;
        if (owner is DockWindow dock)
        {
            dock.ReturningFocus += MatchOwner;
            dock.KeyboardModeChanged += RestoreOrder;
        }
        owner.Activated += OwnerChanged;
        owner.Deactivated += OwnerChanged;
        owner.LocationChanged += OwnerMoved;
        owner.DpiChanged += OwnerDpiChanged;
        owner.Closed += OwnerClosed;
        Schedule();
    }

    internal bool Intersects(PixelRect area)
    {
        if (!_visible || _density == GlassDensity.Hint) return false;
        // Include the prepared opening and the margin sampled around each live lens.
        if (body is not null && LiquidLens.Overlaps(area, new(_hostBounds.X, _hostBounds.Y, _hostBounds.Width, _hostBounds.Height))) return true;
        foreach (var piece in _bounds)
            if (LiquidLens.Overlaps(area, new(piece.X - 48, piece.Y - 48, piece.Width + 96, piece.Height + 96))) return true;
        return false;
    }

    internal void SceneChanged()
    {
        if (!_visible || _root is null) return;
        try
        {
            for (int i = 0; i < _plates.Count && i < _bounds.Length; i++) Refract(_plates[i], _bounds[i], true);
            ShowClear();
        }
        catch (Exception ex) when (CanFallback(ex)) { HandleFailure(ex); }
    }

    private void ShowClear()
    {
        bool clear = _plates.Count > 0 && _plates.TrueForAll(plate => plate.Clear);
        if (IsClear == clear) return;
        IsClear = clear;
        if (_active) changed(true);
    }

    private void OwnerClosed(object? sender, EventArgs e) => Dispose();
    private void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (surface.IsVisible) Schedule();
        else HideLayer();
    }
    private void LayoutUpdated(object? sender, EventArgs e) => Schedule();
    private void OwnerMoved(object? sender, EventArgs e) => Schedule();
    private void OwnerDpiChanged(object sender, DpiChangedEventArgs e) => Schedule();
    private void OwnerChanged(object? sender, EventArgs e)
    {
        _bounds = [];
        Schedule();
    }

    private void RestoreOrder()
    {
        // The foreground change can restack topmost windows after the activation event. Restore the
        // order synchronously on both entry and exit, before a frame can show the content alone.
        // Release the temporary group even if a panel hid during activation.
        _host?.SetOwner(0);
        if (_visible && _host is { IsDisposed: false } && _content is { IsDisposed: false })
            _ = SetWindowPos(_host.Handle, _content.Handle, 0, 0, 0, 0, KeepPlace);
    }

    private void MatchOwner()
    {
        // Windows raises an owned overlay together with its WPF owner. An unrelated
        // glass window would stay underneath that group for a frame on focus return.
        // Never attach to the foreground app. Standalone overlays have no owner.
        if (!_visible) return;
        var parent = owner.Owner;
        _host?.SetOwner(parent is not null && PresentationSource.FromVisual(parent) is HwndSource source
            ? source.Handle : 0);
    }

    private void Schedule()
    {
        // LayoutUpdated also fires for changes elsewhere on the dispatcher.
        // VisibilityChanged hides synchronously and schedules again on return.
        if (_scheduled || !_tracking || !surface.IsVisible || surface.Dispatcher.HasShutdownStarted) return;
        _scheduled = true;
        _ = surface.Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
        {
            _scheduled = false;
            if (_tracking) Update();
        });
    }

    /// <summary>Fades the glass together with its content. The compositor runs it, so it never waits for a layout pass.</summary>
    /// <param name="after">How long the glass waits, because its content reaches the screen a picture or two later.</param>
    public void Fade(float from, float to, double milliseconds, double after = 0)
    {
        _opacity = to;
        if (_root is null) return;
        _root.StopAnimation("Opacity");
        _root.Opacity = to;
        if (milliseconds <= 0) return;
        var compositor = LiveBackdropRuntime.Get(surface.Dispatcher);
        using var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0, from);
        fade.InsertKeyFrame(1, to, compositor.CreateCubicBezierEasingFunction(new Vector2(.33f, 1), new Vector2(.68f, 1)));
        fade.Duration = TimeSpan.FromMilliseconds(milliseconds);
        fade.DelayTime = TimeSpan.FromMilliseconds(after);
        fade.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
        _root.StartAnimation("Opacity", fade);
    }

    public void Prepare()
    {
        if (!_tracking || _host is not null || !owner.IsVisible) return;
        try { CreateLayer(); }
        catch (Exception ex) when (CanFallback(ex)) { HandleFailure(ex); }
    }

    public void Present(bool refresh)
    {
        if (!_tracking || (_visible && !refresh) || !surface.IsVisible) return;
        owner.UpdateLayout();
        Update();
    }

    private void Update()
    {
        var foreground = (PresentationSource.FromVisual(surface) as HwndSource)?.Handle ?? 0;
        if (!surface.IsVisible || !owner.IsVisible || foreground == 0 ||
            surface.ActualWidth < 2 || surface.ActualHeight < 2)
        {
            HideLayer();
            return;
        }

        try
        {
            Piece[] bounds;
            if (_pieces is { } pieces)
                bounds = [.. pieces().Where(piece => piece.IsVisible).Select(piece => Measure(piece, piece.CornerRadius.TopLeft)).OfType<Piece>()];
            else if (Measure(surface, _radius) is { } single)
                bounds = _bounds.Length == 1 && _bounds[0] == single ? _bounds : [single];
            else bounds = [];
            if (bounds.Length == 0) { HideLayer(); return; }
            Attach(foreground);
            if (body is not null || moving || _pieces is not null) { Contain(foreground, bounds); return; }
            if (_visible && _bounds.SequenceEqual(bounds)) return;
            if (_host is null) CreateLayer();
            _host!.LetClicksThrough(false);

            var shape = bounds[0];
            Shape(bounds, shape.X, shape.Y);
            if (!Place(foreground, shape.X, shape.Y, shape.Width, shape.Height))
                throw new System.ComponentModel.Win32Exception();
            _bounds = bounds;
            _visible = true;
            SetActive(true);
        }
        catch (Exception ex) when (CanFallback(ex)) { HandleFailure(ex); }
    }

    private bool _placing;
    private bool Place(nint foreground, int x, int y, int width, int height)
    {
        _placing = true;
        try { return SetWindowPos(_host!.Handle, foreground, x, y, width, height, NoActivateShow); }
        finally { _placing = false; }
    }

    // The glass ends one pixel inside the border, so no blurred seam shows outside the rounded edge.
    private Piece? Measure(FrameworkElement element, double radius)
    {
        if (element.ActualWidth < 2 || element.ActualHeight < 2) return null;
        var start = element.PointToScreen(new Point());
        var end = element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight));
        int width = (int)Math.Round(end.X - start.X) - 2, height = (int)Math.Round(end.Y - start.Y) - 2;
        if (width < 2 || height < 2) return null;
        float scale = (float)(width / element.ActualWidth);
        int above = 0;
        if (element is Border { CornerRadius: { TopLeft: 0, BottomLeft: > 0 } corners })
        {
            // It hangs from the edge of the display. The round upper corners lie above the window, which cuts them off.
            radius = corners.BottomLeft;
            above = (int)Math.Ceiling(radius * scale) + 2;
            height += above;
        }
        return new((int)Math.Round(start.X) + 1, (int)Math.Round(start.Y) + 1 - above, width, height,
            Math.Clamp((float)(radius * scale - 1), 0, Math.Min(width, height) / 2f), scale, Visibility());

        // The compositor does not know the opacity WPF gives the content above the glass.
        float Visibility()
        {
            double opacity = 1;
            for (DependencyObject? item = element; item is UIElement visual && item is not Window; item = System.Windows.Media.VisualTreeHelper.GetParent(item))
                if (!ReferenceEquals(visual, surface)) opacity *= visual.Opacity; // Fade covers the surface itself.
            return (float)Math.Round(opacity, 2);
        }
    }

    // A surface with its own body changes its shape in motion. The compositor follows a resized window
    // many frames late, so the native window covers the owner and only the shape inside it moves.
    private void Contain(nint foreground, Piece[] bounds)
    {
        if (!GetWindowRect(foreground, out var window)) throw new System.ComponentModel.Win32Exception();
        var host = (window.Left, window.Top, window.Right - window.Left, window.Bottom - window.Top);
        if (_visible && _hostBounds == host && _bounds.SequenceEqual(bounds)) return;
        if (_host is null) CreateLayer();
        _host!.LetClicksThrough(true);
        if (!_visible || _hostBounds != host || _bounds.Length == 0)
        {
            StopFollowing();
            // The very first compact frame must already request the full opening, even on a static desktop.
            _hostBounds = host;
            Shape(bounds, window.Left, window.Top);
            if (!Place(foreground, window.Left, window.Top, host.Item3, host.Item4))
                throw new System.ComponentModel.Win32Exception();
        }
        else
        {
            if (_following.Count == 0) System.Windows.Media.CompositionTarget.Rendering += Follow;
            int lag = _density == GlassDensity.Hint || _bounds.Length == 1 && bounds.Length == 1 && (_bounds[0].Height > bounds[0].Height || _bounds[0].Width > bounds[0].Width) ? ShrinkingLag : GrowingLag;
            // While the Island opens, a skipped picture of WPF is wide enough to see the glass beside the body.
            // The glass waits below the closed body until the wide steps are over, then it takes the newest shape.
            if (body is not null && _bounds.Length == 1 && bounds.Length == 1 && lag == GrowingLag)
            {
                bool leap = bounds[0].Width - _bounds[0].Width + bounds[0].Height - _bounds[0].Height > 24;
                if (_leaping) _following.Clear();
                _leaping = leap;
                lag = leap ? LeapingLag : GrowingLag + 2;
            }
            else
            {
                _leaping = false;
                // The body covers its glass while it shrinks. Glass that goes first is never seen, late glass is a bright strip.
                if (body is not null && lag == ShrinkingLag) lag = 0;
            }
            // The Control Center has no opaque cover in clear mode. Keep its header over the glass.
            if (_pieces is not null && LiquidLens.Enabled) lag = 2;
            // An immediate shrink must not wait behind a delayed expansion.
            if (lag == 0) _following.Clear();
            _following.Enqueue((_frame + lag, bounds));
        }
        _hostBounds = host;
        _bounds = bounds;
        _visible = true;
        SetActive(true);
    }

    // WPF shows a layout pass about two or three frames later than the compositor shows its shape, and it varies.
    // The glass therefore always takes the smaller side: a narrow edge without blur goes unnoticed, glass
    // outside the body looks like a second window.
    private const int GrowingLag = 4, ShrinkingLag = 2, LeapingLag = 12;
    private bool _leaping;

    private void Follow(object? sender, EventArgs e)
    {
        _frame++;
        try
        {
            // A composition frame can only show the last layout due now.
            Piece[]? latest = null;
            while (_following.TryPeek(out var next) && next.Due <= _frame)
                latest = _following.Dequeue().Pieces;
            if (latest is not null) Shape(latest, _hostBounds.X, _hostBounds.Y);
            if (_following.Count == 0) StopFollowing();
        }
        catch (Exception ex) when (CanFallback(ex)) { HandleFailure(ex); }
    }

    private void StopFollowing()
    {
        System.Windows.Media.CompositionTarget.Rendering -= Follow;
        _following.Clear();
        _leaping = false;
    }

    private void Shape(Piece[] pieces, int left, int top)
    {
        while (_plates.Count > pieces.Length) RemovePlate();
        while (_plates.Count < pieces.Length) AddPlate();
        for (int i = 0; i < pieces.Length; i++)
        {
            Shape(_plates[i], pieces[i], left, top);
            Refract(_plates[i], pieces[i], false);
        }
        ShowClear();
    }

    private void Shape(Plate plate, Piece piece, int left, int top)
    {
        var compositor = LiveBackdropRuntime.Get(surface.Dispatcher);
        // Thin shapes such as hints and the compact Island keep a proportional rim.
        float depth = Math.Min(1, Math.Min(piece.Width, piece.Height) / (64 * piece.Scale)) * piece.Scale;
        plate.Root.Offset = new Vector3(piece.X - left, piece.Y - top, 0);
        plate.Root.Opacity = piece.Opacity;
        plate.Root.Size = new Vector2(piece.Width, piece.Height);
        foreach (var lens in plate.Lenses)
        {
            float inset = lens.Step.Inset * depth;
            var inner = new Vector2(Math.Max(1, piece.Width - inset * 2), Math.Max(1, piece.Height - inset * 2));
            lens.Visual.Offset = new Vector3(inset, inset, 0);
            lens.Visual.Size = lens.Geometry.Size = inner;
            lens.Geometry.CornerRadius = new Vector2(Math.Max(0, piece.Radius - inset));
            if (plate.Toned) continue;
            var previous = lens.Brush;
            lens.Visual.Brush = lens.Brush = GlassEffect.Create(compositor, _brush!, _light, lens.Step.Glow, lens.Step.Saturation,
                body?.Range(_light), body is null ? Calm * piece.Scale : 0);
            previous?.Dispose();
        }
        plate.Toned = true;
    }

    // Every ring shows the wallpaper a little smaller around the middle of the shape. The next one inside covers it,
    // so only a thin line of each remains and together they bend the scene like the rounded edge of thick glass.
    private void Refract(Plate plate, Piece piece, bool fade)
    {
        bool frosted = Frosted;
        // The closed Island has its lens ready, so nothing is built while it opens. A hint never needs one.
        if (_density == GlassDensity.Hint) return;
        var place = new PixelRect(piece.X, piece.Y, piece.Width, piece.Height);
        var scene = LiquidLens.At(place);
        bool clear = scene is not null;
        // Above a program the glass keeps its rim and the colours of the desktop, while the live backdrop shines through.
        bool covered = clear && LiquidLens.Covered(place);
        int version = 0;
        bool pending = false, program = false;
        bool below = covered || !clear;
        // The closed Island touches no window, the open one does. Its picture is ready before it opens, and it is measured
        // for the whole room of the Island, so neither the glass nor its brightness changes on the way.
        var reach = body is not null && _hostBounds.Width > 0
            ? new PixelRect(_hostBounds.X, _hostBounds.Y, _hostBounds.Width, _hostBounds.Height) : place;
        var opening = body is null ? null : LiquidLens.Behind(reach);
        if (LiquidLens.Enabled && LiveScene.Enabled && LiquidLens.Loaded && (below && !frosted || body is not null && opening is null))
        {
            var view = LiveScene.Want(plate, reach);
            opening = view;
            if (view is not null) view.PrepareOpening = frosted ? PrepareOpening : null;
            // Bind the live surface while it is still hidden. A display with an animated wallpaper
            // may have no static scene to build the refraction layers from.
            if (below && !frosted || body is not null && frosted && view is not null)
            {
                if (view is { } live)
                    (scene, clear, covered, program, version) = (live, true, false, live.Program, live.Version * 2 + (live.Program ? 1 : 0));
                // Until the first picture is there, the live backdrop shows the right colours. The wallpaper would flash up.
                else if (LiveScene.Awaits(plate)) (pending, version) = (true, -1);
            }
        }
        else LiveScene.Release(plate);
        if (body is not null && frosted && opening is not null) PrepareOpening?.Invoke(opening);
        if (plate.Drawn == (piece, scene, _light, covered, version, frosted)) return;
        plate.Drawn = (piece, scene, _light, covered, version, frosted);
        if (scene is not null)
        {
            var compositor = LiveBackdropRuntime.Get(surface.Dispatcher);
            if (plate.Liquid is null)
            {
                plate.Liquid = compositor.CreateContainerVisual();
                plate.Liquid.Opacity = 0;
                plate.Root.Children.InsertAtTop(plate.Liquid);
                for (int i = 0; i <= Rings + 1; i++)
                {
                    var geometry = compositor.CreateRoundedRectangleGeometry();
                    var clip = compositor.CreateGeometricClip(geometry);
                    var visual = compositor.CreateSpriteVisual();
                    visual.Clip = clip;
                    var picture = compositor.CreateSurfaceBrush();
                    picture.Stretch = CompositionStretch.None;
                    picture.HorizontalAlignmentRatio = picture.VerticalAlignmentRatio = 0;
                    if (i > Rings) plate.Shade = new(visual, geometry, clip, picture);
                    else plate.Bends.Add(new(visual, geometry, clip, picture));
                    plate.Liquid.Children.InsertAtTop(visual);
                }
            }
            var (dark, bright) = scene.Light(piece.X, piece.Y, piece.Width, piece.Height);
            var range = LensModel.Range(dark, bright, _light);
            var (depth, shift) = LensModel.Rim(Math.Min(piece.Width, piece.Height) / piece.Scale);
            // Large panels scatter the light more, like the thicker glass of a menu. The blur grows from the rim to the middle.
            // A bar from edge to edge has no rounded rim. It stays calm, because small text runs across all of it.
            bool sheet = piece.Radius < 1;
            (depth, shift) = (depth * piece.Scale, sheet ? 0 : shift * piece.Scale);
            float calm = (sheet ? 16 : Math.Clamp(Math.Min(piece.Width, piece.Height) / piece.Scale / 20, body is null ? 1.5f : 6, 26)) * piece.Scale;
            // One line of text runs across a field that is as low as the Dock. Sharp shapes below it would look like dirt.
            if (_density == GlassDensity.Search) calm = Math.Max(calm, 20 * piece.Scale);
            if (covered) calm = Math.Max(calm, 20 * piece.Scale);
            // Text of a program would stand mirrored and sharp in the rim of the Dock.
            if (program) calm = Math.Max(calm, 12 * piece.Scale);
            bool tone = plate.Sheet != sheet || plate.Soft != calm >= 5 || plate.Bends[0].Brush is null;
            bool soften = tone || Math.Abs(plate.Calm - calm) > .5f || plate.Program != program || plate.Geometry?.Scale != piece.Scale;
            plate.Program = program;
            var middle = new Vector2(piece.Width / 2f, piece.Height / 2f);
            var origin = new Vector2(piece.X - scene.Area.X, piece.Y - scene.Area.Y);
            // Brightness updates only change the shade. Avoid rewriting all 15 composition layers.
            bool update = soften || plate.Geometry != piece || plate.Scene != scene;
            for (int i = 0; update && i < plate.Bends.Count; i++)
            {
                var bend = plate.Bends[i];
                float inset = sheet ? 0 : (float)(depth * i / Rings);
                float moved = (float)LensModel.Bend(inset + depth / Rings / 2, depth, shift);
                var size = new Vector2(Math.Max(1, piece.Width - inset * 2), Math.Max(1, piece.Height - inset * 2));
                bend.Visual.Offset = new Vector3(inset, inset, 0);
                bend.Visual.Size = bend.Geometry.Size = size;
                bend.Geometry.CornerRadius = new Vector2(Math.Max(0, piece.Radius - inset));
                // A point at the edge shows what lies further inside: the scene grows around the middle.
                var zoom = new Vector2(1 / Math.Max(.2f, 1 - moved / Math.Max(1, middle.X)), 1 / Math.Max(.2f, 1 - moved / Math.Max(1, middle.Y)));
                bend.Picture.Scale = zoom;
                bend.Picture.Offset = middle - new Vector2(inset) - (origin + middle) * zoom;
                if (plate.Scene != scene) bend.Picture.Surface = scene.Surface;
                float edge = 1 - i / (float)Rings;
                bool soft = i == Rings || !sheet && calm >= 5;
                if (tone)
                {
                    var previous = bend.Brush;
                    bend.Visual.Brush = bend.Brush = GlassEffect.Ring(compositor, bend.Picture, sheet ? 0 : edge * edge * .11f, 1.25f + .25f * edge, soft);
                    previous?.Dispose();
                }
                if (soft && soften) GlassEffect.Soften(bend.Brush!, i == Rings ? calm : Math.Max((program ? 8 : 3) * piece.Scale, calm * MathF.Pow(1 - edge, 1.2f)));
            }
            plate.Geometry = piece;
            if (soften) plate.Calm = calm;
            (plate.Scene, plate.Sheet, plate.Soft) = (scene, sheet, calm >= 5);
            if (_density == GlassDensity.Search && scene.Tone(piece.X, piece.Y, piece.Width, piece.Height, 160 * piece.Scale) is { } around)
            {
                var (cover, red, green, blue) = LensModel.Shade(dark, bright, around, _light);
                Shade(compositor, plate, piece, Tone(cover, red, green, blue));
            }
            else
            {
                double cover = 1 - range.Gain, grey = cover < .02 ? 0 : range.Lift / cover;
                Shade(compositor, plate, piece, Tone(cover, grey, grey, grey));
            }
        }
        if (plate.Liquid is null) return;
        clear &= !frosted;
        plate.Clear = clear || pending;
        float strength = !clear || pending ? 0 : covered ? .74f : 1, before = plate.Strength;
        if (strength == before) return;
        plate.Strength = strength;
        plate.Liquid.StopAnimation("Opacity");
        plate.Liquid.Opacity = strength;
        if (!fade) return;
        using var change = LiveBackdropRuntime.Get(surface.Dispatcher).CreateScalarKeyFrameAnimation();
        change.InsertKeyFrame(0, before);
        change.InsertKeyFrame(1, strength);
        change.Duration = TimeSpan.FromMilliseconds(140);
        plate.Liquid.StartAnimation("Opacity", change);
    }

    internal Action<LiquidLens.Scene>? PrepareOpening { get; init; }

    /// <summary>What lies below the whole room of a moving body, or null while it is not known.</summary>
    public LiquidLens.Scene? Below(PixelRect room)
    {
        if (!_visible || _plates.Count == 0 || !LiquidLens.Enabled) return null;
        if (LiquidLens.Behind(room) is { } wallpaper) return wallpaper;
        return LiveScene.Enabled && LiquidLens.Loaded ? LiveScene.Want(_plates[0], room) : null;
    }

    private static global::Windows.UI.Color Tone(double cover, double red, double green, double blue)
    {
        return global::Windows.UI.Color.FromArgb(Part(cover), Part(red), Part(green), Part(blue));
        static byte Part(double value) => (byte)Math.Round(255 * Math.Clamp(value, 0, 1));
    }

    // Picture * gain + lift is the same as a grey layer with the opacity 1 - gain above the picture.
    private void Shade(Compositor compositor, Plate plate, Piece piece, global::Windows.UI.Color tone)
    {
        var shade = plate.Shade!;
        shade.Visual.Size = shade.Geometry.Size = new Vector2(piece.Width, piece.Height);
        shade.Geometry.CornerRadius = new Vector2(piece.Radius);
        if (plate.Tone == tone) return;
        if (plate.Tone is null || shade.Visual.Brush is not CompositionColorBrush brush) shade.Visual.Brush = compositor.CreateColorBrush(tone);
        else if (plate.Strength == 0) { brush.StopAnimation("Color"); brush.Color = tone; }
        else
        {
            using var change = compositor.CreateColorKeyFrameAnimation();
            change.InsertKeyFrame(1, tone);
            change.Duration = TimeSpan.FromMilliseconds(120);
            brush.StartAnimation("Color", change);
        }
        plate.Tone = tone;
    }

    private void AddPlate()
    {
        var compositor = LiveBackdropRuntime.Get(surface.Dispatcher);
        var plate = new Plate(compositor.CreateContainerVisual());
        foreach (var step in body?.Rim ?? Profile)
        {
            var geometry = compositor.CreateRoundedRectangleGeometry();
            var clip = compositor.CreateGeometricClip(geometry);
            var visual = compositor.CreateSpriteVisual();
            visual.Clip = clip;
            plate.Lenses.Add(new(visual, geometry, clip, step));
            plate.Root.Children.InsertAtTop(visual);
        }
        _plates.Add(plate);
        _root!.Children.InsertAtTop(plate.Root);
    }

    private void RemovePlate()
    {
        var plate = _plates[^1];
        _plates.RemoveAt(_plates.Count - 1);
        _root?.Children.Remove(plate.Root);
        LiveScene.Release(plate);
        foreach (var lens in plate.Lenses)
        {
            lens.Visual.Dispose();
            lens.Brush?.Dispose();
            lens.Clip.Dispose();
            lens.Geometry.Dispose();
        }
        if (plate.Shade is { } shade)
        {
            shade.Visual.Brush?.Dispose();
            plate.Bends.Add(shade);
        }
        foreach (var bend in plate.Bends)
        {
            bend.Visual.Dispose();
            bend.Brush?.Dispose();
            bend.Picture.Dispose();
            bend.Clip.Dispose();
            bend.Geometry.Dispose();
        }
        plate.Liquid?.Dispose();
        plate.Root.Dispose();
    }

    private static bool CanFallback(Exception ex) => ex is COMException or InvalidOperationException or NotSupportedException or
        UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception;

    private void HandleFailure(Exception ex)
    {
        System.Diagnostics.Trace.TraceWarning("NexShell live backdrop failed ({0:X8}).", ex.HResult);
        // Once more after a while: the screens may only have been changing.
        int wait = _trouble.Failed(Environment.TickCount64);
        Stop();
        // Nobody else asks again while the settings stay the same.
        _again = new(DispatcherPriority.Background, surface.Dispatcher) { Interval = TimeSpan.FromMilliseconds(wait + 50) };
        _again.Tick += (_, _) => { StopWaiting(); Request(true, _radius, _light, _pieces); };
        _again.Start();
    }

    private DispatcherTimer? _again;
    private void StopWaiting() { _again?.Stop(); _again = null; }

    private void CreateLayer()
    {
        var compositor = LiveBackdropRuntime.Get(surface.Dispatcher);
        _host = new PassiveWindow("NexShell Live Material", KeepBelow);
        int enabled = 1;
        Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(_host.Handle, 17, ref enabled, sizeof(int)));
        var interop = compositor.As<ICompositorDesktopInterop>();
        Marshal.ThrowExceptionForHR(interop.CreateDesktopWindowTarget(_host.Handle, true, out nint target));
        try { _target = MarshalInterface<DesktopWindowTarget>.FromAbi(target); }
        finally { if (target != 0) _ = Marshal.Release(target); }
        _brush = compositor.CreateHostBackdropBrush();
        _root = compositor.CreateContainerVisual();
        _root.Opacity = _opacity;
        _target.Root = _root;
    }

    // Glass in front of its content blurs every letter. Windows can restack topmost windows at any time,
    // so both windows keep the order themselves.
    private HwndSource? _content;

    private void Attach(nint foreground)
    {
        if (_content?.Handle == foreground) return;
        Detach();
        _content = HwndSource.FromHwnd(foreground);
        _content?.AddHook(ContentMoved);
    }

    private void Detach()
    {
        if (_content is { IsDisposed: false }) _content.RemoveHook(ContentMoved);
        _content = null;
    }

    private nint ContentMoved(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
    {
        if (message == WindowPosChanged && _visible && _host is { IsDisposed: false }
            && (Marshal.PtrToStructure<WindowPosition>(lparam).Flags & NoZOrder) == 0)
            _ = SetWindowPos(_host.Handle, hwnd, 0, 0, 0, 0, KeepPlace);
        return 0;
    }

    private void KeepBelow(nint data)
    {
        if (_content is not { IsDisposed: false } content) return;
        var position = Marshal.PtrToStructure<WindowPosition>(data);
        if ((position.Flags & NoZOrder) == 0 && position.After != content.Handle)
            Marshal.StructureToPtr(position = position with { After = content.Handle }, data, false);
        // Windows rearranges windows when displays change. Glass alone at another place looks like a second Dock.
        if (!_placing && _visible && (position.Flags & 3) != 3)
            Marshal.StructureToPtr(position with { Flags = position.Flags | 3 }, data, false);
    }

    private void SetActive(bool active)
    {
        if (_active == active) return;
        _active = active;
        changed(active);
    }

    internal void HideLayer()
    {
        StopFollowing();
        if (_visible && _host is { IsDisposed: false }) _ = ShowWindow(_host.Handle, 0);
        _bounds = [];
        _visible = false;
        foreach (var plate in _plates)
        {
            LiveScene.Release(plate);
            plate.Drawn = null;
        }
    }

    private void Stop()
    {
        if (_stopping) return;
        _stopping = true;
        StopWaiting();
        try
        {
            if (_tracking)
            {
                _tracking = false;
                LiquidLens.Leave(this);
                surface.LayoutUpdated -= LayoutUpdated;
                surface.IsVisibleChanged -= VisibilityChanged;
                if (owner is DockWindow dock)
                {
                    dock.ReturningFocus -= MatchOwner;
                    dock.KeyboardModeChanged -= RestoreOrder;
                }
                owner.Activated -= OwnerChanged;
                owner.Deactivated -= OwnerChanged;
                owner.LocationChanged -= OwnerMoved;
                owner.DpiChanged -= OwnerDpiChanged;
                owner.Closed -= OwnerClosed;
            }
            HideLayer();
            Detach();
            SetActive(false);
            if (_target is not null) _target.Root = null;
            while (_plates.Count > 0) RemovePlate();
            _root?.Dispose(); _root = null;
            _brush?.Dispose(); _brush = null;
            _target?.Dispose(); _target = null;
            _host?.Dispose(); _host = null;
        }
        finally { _stopping = false; }
    }

    public void Dispose() => Stop();

    private const uint NoActivateShow = 0x0250, KeepPlace = 0x0213, NoZOrder = 0x0004;
    private const int WindowPosChanged = 0x0047;
    [StructLayout(LayoutKind.Sequential)] private record struct WindowPosition(nint Window, nint After, int X, int Y, int Width, int Height, uint Flags);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int value, int size);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint hwnd, nint behind, int x, int y, int width, int height, uint flags);
    [StructLayout(LayoutKind.Sequential)] private readonly record struct WindowRect(int Left, int Top, int Right, int Bottom);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hwnd, out WindowRect rect);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ShowWindow(nint hwnd, int command);

    [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICompositorDesktopInterop
    {
        [PreserveSig] int CreateDesktopWindowTarget(nint hwnd, [MarshalAs(UnmanagedType.Bool)] bool topmost, out nint target);
    }
}

internal sealed class LiveBackdropRuntime
{
    [ThreadStatic] private static LiveBackdropRuntime? _current;
    private readonly DispatcherQueueController? _queue;
    private readonly Compositor _compositor;

    private LiveBackdropRuntime(Dispatcher dispatcher)
    {
        if (DispatcherQueue.GetForCurrentThread() is null)
        {
            Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(new(12, 2, 2), out nint queue));
            try { _queue = MarshalInterface<DispatcherQueueController>.FromAbi(queue); }
            finally { if (queue != 0) _ = Marshal.Release(queue); }
        }
        _compositor = new Compositor();
        dispatcher.ShutdownFinished += (_, _) =>
        {
            _compositor.Dispose();
            if (_queue is not null) _ = _queue.ShutdownQueueAsync();
            _current = null;
        };
    }

    public static Compositor Get(Dispatcher dispatcher) => (_current ??= new(dispatcher))._compositor;

    [StructLayout(LayoutKind.Sequential)] private readonly record struct Options(int Size, int Thread, int Apartment);
    [DllImport("CoreMessaging.dll")] private static extern int CreateDispatcherQueueController(Options options, out nint controller);
}
