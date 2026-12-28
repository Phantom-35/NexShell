namespace NexShell.Core;

public enum UiLanguage { System, German, English }
public enum AccentSource { Palette, Windows, Custom }
public enum SurfaceMaterial { Solid, Tinted, Glass }
public enum DockIndicator { Bar, Dot }
public enum ProfilePreset { Standard, Midnight, Glass, Light, Compact }

public sealed record SurfaceStyle
{
    public string? Background { get; init; }
    public string? Border { get; init; }
    public int Opacity { get; init; } = 100;
    public int Radius { get; init; } = 21;
    public int BorderWidth { get; init; } = 1;
    public int Shadow { get; init; }
    public SurfaceMaterial Material { get; init; }

    public SurfaceStyle Normalize() => this with
    {
        Background = Customization.Hex(Background), Border = Customization.Hex(Border),
        Opacity = Math.Clamp(Opacity, 78, 100), Radius = Math.Clamp(Radius, 0, 32),
        BorderWidth = Math.Clamp(BorderWidth, 0, 3), Shadow = Math.Clamp(Shadow, 0, 12),
        Material = Enum.IsDefined(Material) ? Material : SurfaceMaterial.Solid
    };
}

public sealed record NotchLayout
{
    public SurfaceStyle Surface { get; init; } = new() { Radius = 23, Opacity = 88, Material = SurfaceMaterial.Glass };
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool BlackMaterial { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public SurfaceStyle EffectiveSurface => BlackMaterial
        ? Surface with { Material = SurfaceMaterial.Solid, Background = "#000000", Opacity = 100, BorderWidth = 0, Shadow = 0 }
        : Surface;
    public int CompactWidth { get; init; } = 244;
    public int CompactHeight { get; init; } = 48;
    public int ExpandedWidth { get; init; } = 444;
    public int EdgeGap { get; init; } = 8;
    public int HoverDelay { get; init; }
    public int CollapseDelay { get; init; }
    public bool ShowIdle { get; init; } = true;

    public NotchLayout Normalize() => this with
    {
        Surface = (Surface ?? new() { Radius = 23, Opacity = 88, Material = SurfaceMaterial.Glass }).Normalize(),
        CompactWidth = Math.Clamp(CompactWidth, 200, 400), CompactHeight = Math.Clamp(CompactHeight, 42, 64),
        ExpandedWidth = Math.Clamp(ExpandedWidth, 420, 560), EdgeGap = Math.Clamp(EdgeGap, 0, 36),
        HoverDelay = Math.Clamp(HoverDelay, 0, 1200), CollapseDelay = Math.Clamp(CollapseDelay, 0, 4000)
    };
}

public sealed record DockLayout
{
    public SurfaceStyle Surface { get; init; } = new() { Radius = 23, Opacity = 90, Material = SurfaceMaterial.Glass };
    public int IconSize { get; init; } = 40;
    public int ItemSpacing { get; init; } = 4;
    public int Padding { get; init; } = 7;
    public int EdgeGap { get; init; } = 6;
    public OverlayAlignment Alignment { get; init; }
    public int RevealDelay { get; init; } = 120;
    public int CollapseDelay { get; init; } = 650;
    public bool RevealOnHover { get; init; } = true;
    public bool ShowClock { get; init; } = true;
    public bool ShowSystem { get; init; } = true;
    public bool ShowRunning { get; init; } = true;
    public bool ShowSeconds { get; init; }
    public bool ShowTray { get; init; } = true;
    public bool ShowDevices { get; init; } = true;
    public bool ShowTaskView { get; init; }
    public bool ShowDesktop { get; init; }
    public bool ShowAttention { get; init; } = true;
    /// <summary>Every program icon stands on the same rounded tile.</summary>
    public bool EvenIcons { get; init; } = true;
    /// <summary>Every Dock lists only the windows on its own display.</summary>
    public bool OwnWindowsOnly { get; init; }
    public int HoverZoom { get; init; } = 46;
    public DockIndicator Indicator { get; init; } = DockIndicator.Dot;
    public int IndicatorSize { get; init; } = 4;

    public DockLayout Normalize() => this with
    {
        Surface = (Surface ?? new() { Radius = 23, Opacity = 90, Material = SurfaceMaterial.Glass }).Normalize(),
        IconSize = Math.Clamp(IconSize, 18, 64), ItemSpacing = Math.Clamp(ItemSpacing, 2, 14),
        Padding = Math.Clamp(Padding, 5, 20), EdgeGap = Math.Clamp(EdgeGap, 0, 40),
        Alignment = Enum.IsDefined(Alignment) ? Alignment : OverlayAlignment.Center,
        RevealDelay = Math.Clamp(RevealDelay, 0, 1400), CollapseDelay = Math.Clamp(CollapseDelay, 200, 4000),
        HoverZoom = Math.Clamp(HoverZoom, 0, 60), IndicatorSize = Math.Clamp(IndicatorSize, 2, 6),
        Indicator = Enum.IsDefined(Indicator) ? Indicator : DockIndicator.Dot
    };
}

public sealed record Customization
{
    public NotchLayout Notch { get; init; } = new();
    public DockLayout Dock { get; init; } = new();
    public AccentSource AccentSource { get; init; }
    public string CustomAccent { get; init; } = "#BEC9DC";
    public string CustomCanvas { get; init; } = "#17191F";
    public UiLanguage Language { get; init; }
    public bool Animations { get; init; } = true;
    /// <summary>Clear glass that bends the wallpaper. Off brings back the frosted glass of versions before 0.34.0.</summary>
    public bool LiquidGlass { get; init; } = true;
    /// <summary>Lets the glass bend programs and moving wallpapers too. NexShell then captures the windows below the glass.</summary>
    public bool LiveGlass { get; init; } = true;
    public int MotionPercent { get; init; } = 100;
    public int TextPercent { get; init; } = 100;

    public Customization Normalize() => this with
    {
        Notch = (Notch ?? new()).Normalize(), Dock = (Dock ?? new()).Normalize(),
        AccentSource = Enum.IsDefined(AccentSource) ? AccentSource : AccentSource.Palette,
        CustomAccent = Hex(CustomAccent) ?? "#BEC9DC",
        CustomCanvas = Hex(CustomCanvas) ?? "#17191F",
        Language = Enum.IsDefined(Language) ? Language : UiLanguage.System,
        MotionPercent = Math.Clamp(MotionPercent, 50, 180), TextPercent = Math.Clamp(TextPercent, 90, 130)
    };

    public static string? Hex(string? value) => value is { Length: 7 } && value[0] == '#'
        && value.AsSpan(1).IndexOfAnyExcept("0123456789ABCDEFabcdef") == -1 ? value.ToUpperInvariant() : null;

    public static AppSettings ApplyPreset(AppSettings settings, ProfilePreset preset)
    {
        var current = settings.Customization;
        var defaults = new Customization { Language = current.Language, TextPercent = current.TextPercent };
        return preset switch
        {
            ProfilePreset.Midnight => settings with
            {
                Theme = AppearanceMode.Custom,
                Accent = AccentTone.Lilac,
                Customization = defaults with
                {
                    CustomCanvas = "#101524",
                    Notch = new() { Surface = new() { Background = "#141B2D", Radius = 25 } },
                    Dock = new() { Surface = new() { Background = "#141B2D", Radius = 21 } }
                }
            },
            ProfilePreset.Glass => settings with
            {
                Theme = AppearanceMode.Dark,
                Accent = AccentTone.Blue,
                Customization = defaults with
                {
                    Notch = new() { Surface = new() { Opacity = 84, Material = SurfaceMaterial.Glass, Radius = 25, Shadow = 5 } },
                    Dock = new() { Surface = new() { Opacity = 85, Material = SurfaceMaterial.Glass, Radius = 21, Shadow = 5 } }
                }
            },
            ProfilePreset.Light => settings with { Theme = AppearanceMode.Light, Accent = AccentTone.Neutral, Customization = defaults },
            ProfilePreset.Compact => settings with
            {
                Theme = AppearanceMode.System, NotchScale = 85, DockScale = 85,
                Customization = defaults with
                {
                    Notch = new() { CompactWidth = 210, CompactHeight = 44 },
                    Dock = new() { IconSize = 20, ItemSpacing = 3, Padding = 5, ShowClock = false, HoverZoom = 6 }
                }
            },
            _ => settings with { Theme = AppearanceMode.Dark, Accent = AccentTone.Neutral, NotchScale = 100, DockScale = 100, Customization = defaults }
        };
    }
}

public enum ShortcutAction { Notch, Dock, Search, Settings, PlayPause, Next, Previous, Shelf, Clipboard, Notes, NewNote, Tasks, Widgets, WidgetCalendar, WidgetFocus, ToggleFocus, Performance, Gaming, Measure, Microphone, Find }

[Flags]
public enum ShortcutModifiers : uint { None = 0, Alt = 1, Control = 2, Shift = 4 }

public sealed record Shortcut(ShortcutAction Action, ShortcutModifiers Modifiers, int Key)
{
    public bool Valid => Enum.IsDefined(Action) && (Modifiers & ~(ShortcutModifiers.Control | ShortcutModifiers.Alt | ShortcutModifiers.Shift)) == 0
        && (Modifiers & (ShortcutModifiers.Control | ShortcutModifiers.Alt)) != 0
        && Key is 0x20 or >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A or >= 0x70 and <= 0x7A;

    public static Shortcut[] Defaults() =>
    [
        new(ShortcutAction.Find, ShortcutModifiers.Alt, ' '),
        new(ShortcutAction.Notch, ShortcutModifiers.Control | ShortcutModifiers.Alt | ShortcutModifiers.Shift, 'N'),
        new(ShortcutAction.Dock, ShortcutModifiers.Control | ShortcutModifiers.Alt | ShortcutModifiers.Shift, 'D'),
        new(ShortcutAction.Search, ShortcutModifiers.Control | ShortcutModifiers.Alt | ShortcutModifiers.Shift, 'F'),
        new(ShortcutAction.Settings, ShortcutModifiers.Control | ShortcutModifiers.Alt | ShortcutModifiers.Shift, 'S'),
        new(ShortcutAction.Microphone, ShortcutModifiers.Control | ShortcutModifiers.Alt | ShortcutModifiers.Shift, 'M')
    ];
}
