namespace NexShell.Core;

public enum AppearanceMode { System, Dark, Light, Custom }
public enum AccentTone { Jade, Blue, Lilac, Coral, Amber, Neutral }

public sealed record AppSettings
{
    public const int CurrentVersion = 18;
    public const int MinScale = 80;
    public const int MaxScale = 140;
    public const int MaxPins = 32;
    public const int MaxProfiles = 12;

    public int Version { get; init; } = CurrentVersion;
    public bool WelcomeDismissed { get; init; }
    public bool ShowNotch { get; init; } = true;
    public bool ShowDock { get; init; } = true;
    public bool ReduceMotion { get; init; }
    public bool DockAutoHide { get; init; }
    public bool DockHideInFullscreen { get; init; } = true;
    public bool DockPreviews { get; init; } = true;
    public TaskbarMode TaskbarIntegration { get; init; }
    /// <summary>The Dock takes over as soon as NexShell runs. The Windows taskbar returns when it ends.</summary>
    public bool ReplaceTaskbar { get; init; }
    /// <summary>An additional Windows task starts NexShell right after signing in. Off, because virus scanners may mistake it for malware.</summary>
    public bool EarlyStartup { get; init; }
    /// <summary>Three coloured buttons cover the Windows ones. Nothing in other programs is changed.</summary>
    public bool WindowButtons { get; init; }
    /// <summary>A bar along the upper edge of every display with a menu, the active program, status and clock.</summary>
    public bool MenuBar { get; init; }
    /// <summary>Process names whose windows keep the Windows buttons.</summary>
    public string[] WindowButtonsExcluded { get; init; } = [];
    public bool LauncherLearning { get; init; }
    public bool NotchMedia { get; init; } = true;
    public bool NotchAutomaticMedia { get; init; } = true;
    public bool NotchCompactMedia { get; init; } = true;
    public bool NotchVolume { get; init; } = true;
    public bool NotchBattery { get; init; } = true;
    public bool NotchBrightness { get; init; } = true;
    public bool NotchBluetooth { get; init; } = true;
    public bool NotchAutoCollapse { get; init; } = true;
    public bool NotchOpenOnHover { get; init; } = true;
    public bool IslandQuickMic { get; init; } = true;
    public bool IslandQuickGaming { get; init; } = true;
    public bool IslandQuickFocus { get; init; } = true;
    public bool IslandQuickNote { get; init; } = true;
    public bool IslandQuickClipboard { get; init; } = true;
    public bool NotchHideFullscreen { get; init; } = true;
    public bool NotchDownloads { get; init; } = true;
    public int NotchNoticeSeconds { get; init; } = 3;
    public AppearanceMode Theme { get; init; } = AppearanceMode.Dark;
    public AccentTone Accent { get; init; } = AccentTone.Neutral;
    public int NotchScale { get; init; } = 100;
    public int DockScale { get; init; } = 100;
    public string? MonitorId { get; init; }
    public string? NotchMonitorId { get; init; }
    public string? DockMonitorId { get; init; }
    public bool DockOnAllDisplays { get; init; }
    public string[] ExtraDockMonitors { get; init; } = [];
    public bool ReserveReplacementDockSpace { get; init; } = true;
    public Customization Customization { get; init; } = new();
    public PrivacyOptions Privacy { get; init; } = new();
    public GamingOptions Gaming { get; init; } = new();
    public ModeProfile[] Modes { get; init; } = ModeProfile.Defaults();
    public PhoneOptions Phone { get; init; } = new();
    public WidgetOptions Widgets { get; init; } = new();
    public ProductivitySettings Productivity { get; init; } = new();
    public AppearanceProfile[] Profiles { get; init; } = [];
    public Shortcut[] Shortcuts { get; init; } = Shortcut.Defaults();
    public bool GlobalShortcuts { get; init; } = true;
    public bool StartInBackground { get; init; }
    public string[] Pins { get; init; } = [];
    public string[] StartPins { get; init; } = [];
    /// <summary>Programs that left the grid of NexShell Start. Searching still finds them.</summary>
    public string[] HiddenApps { get; init; } = [];

    public static bool IsExecutablePath(string? path)
    {
        return path is { Length: >= 8 and <= 4096 }
            && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] == '\\'
            && path.AsSpan(3).IndexOfAny(":<>|\"?*".AsSpan()) < 0
            && !path.Any(char.IsControl)
            && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
    }

    private static string[] NormalizePins(string[]? pins) => (pins ?? []).Where(DockModel.IsPin)
        .Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxPins).ToArray();

    public AppSettings Normalize() => this with
    {
        Version = CurrentVersion,
        Theme = Enum.IsDefined(Theme) ? Theme : AppearanceMode.Dark,
        Accent = Enum.IsDefined(Accent) ? Accent : AccentTone.Neutral,
        NotchScale = Math.Clamp(NotchScale, MinScale, MaxScale),
        DockScale = Math.Clamp(DockScale, MinScale, MaxScale),
        TaskbarIntegration = Enum.IsDefined(TaskbarIntegration) ? TaskbarIntegration : TaskbarMode.Coexist,
        NotchNoticeSeconds = Math.Clamp(NotchNoticeSeconds, 1, 8),
        MonitorId = string.IsNullOrWhiteSpace(MonitorId) ? null : MonitorId,
        NotchMonitorId = OverlayPlacement.NormalizeMonitor(NotchMonitorId),
        DockMonitorId = OverlayPlacement.NormalizeMonitor(DockMonitorId),
        ExtraDockMonitors = (ExtraDockMonitors ?? []).Where(id => id is { Length: > 0 and <= 4096 } &&
            !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase).Take(16).ToArray(),
        WindowButtonsExcluded = CaptionModel.NormalizeExcluded(WindowButtonsExcluded),
        Customization = (Customization ?? new()).Normalize(),
        Privacy = (Privacy ?? new()).Normalize(),
        Gaming = (Gaming ?? new()).Normalize(),
        Modes = ModeProfile.NormalizeAll(Modes),
        Phone = (Phone ?? new()).Normalize(),
        Widgets = (Widgets ?? new()).Normalize(),
        Productivity = (Productivity ?? new()).Normalize(),
        Profiles = (Profiles ?? []).Where(profile => profile?.IsValid() == true)
            .DistinctBy(profile => profile.Name, StringComparer.OrdinalIgnoreCase).Take(MaxProfiles).ToArray(),
        Shortcuts = (Shortcuts ?? []).Where(shortcut => shortcut?.Valid == true).DistinctBy(shortcut => shortcut.Action).ToArray(),
        Pins = NormalizePins(Pins),
        StartPins = NormalizePins(StartPins),
        HiddenApps = StartCatalog.NormalizeHidden(HiddenApps)
    };
}
