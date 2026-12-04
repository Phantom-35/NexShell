using Microsoft.Win32;
using Windows.UI.ViewManagement;

namespace NexShell.Windows;

public sealed class DesktopSignals : IDisposable
{
    private readonly UISettings _ui = new();
    public event Action? DisplaysChanged;
    public event Action? AppearanceChanged;
    public event Action? TimeChanged;
    public event Action? Resumed;
    public event Action? Suspending;
    public event Action? SessionLocked;

    public DesktopSignals()
    {
        _ui.ColorValuesChanged += ColorsChanged;
        _ui.AdvancedEffectsEnabledChanged += EffectsChanged;
        SystemEvents.DisplaySettingsChanged += DisplaySettingsChanged;
        SystemEvents.UserPreferenceChanged += UserPreferenceChanged;
        SystemEvents.TimeChanged += SystemTimeChanged;
        SystemEvents.PowerModeChanged += PowerModeChanged;
        SystemEvents.SessionSwitch += SessionSwitch;
    }

    public bool IsDark
    {
        get
        {
            var background = _ui.GetColorValue(UIColorType.Background);
            return background.R + background.G + background.B < 384;
        }
    }

    public string AccentColor
    {
        get
        {
            var value = _ui.GetColorValue(UIColorType.Accent);
            return $"#{value.R:X2}{value.G:X2}{value.B:X2}";
        }
    }

    private void DisplaySettingsChanged(object? sender, EventArgs e) => DisplaysChanged?.Invoke();
    private void SystemTimeChanged(object? sender, EventArgs e) => TimeChanged?.Invoke();
    private void PowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) Resumed?.Invoke();
        else if (e.Mode == PowerModes.Suspend) Suspending?.Invoke();
    }
    private void SessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionLogoff
            or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect) SessionLocked?.Invoke();
    }

    private void ColorsChanged(UISettings sender, object args) => AppearanceChanged?.Invoke();
    private void EffectsChanged(UISettings sender, object args) => AppearanceChanged?.Invoke();

    private void UserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        switch (e.Category)
        {
            case UserPreferenceCategory.Window:
            case UserPreferenceCategory.General:
                DisplaysChanged?.Invoke();
                break;
            case UserPreferenceCategory.Accessibility:
            case UserPreferenceCategory.Color:
            case UserPreferenceCategory.VisualStyle:
                AppearanceChanged?.Invoke();
                break;
        }
    }

    public void Dispose()
    {
        _ui.ColorValuesChanged -= ColorsChanged;
        _ui.AdvancedEffectsEnabledChanged -= EffectsChanged;
        SystemEvents.DisplaySettingsChanged -= DisplaySettingsChanged;
        SystemEvents.UserPreferenceChanged -= UserPreferenceChanged;
        SystemEvents.TimeChanged -= SystemTimeChanged;
        SystemEvents.PowerModeChanged -= PowerModeChanged;
        SystemEvents.SessionSwitch -= SessionSwitch;
    }
}
