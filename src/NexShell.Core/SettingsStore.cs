using System.Text.Json;
using System.Text.Json.Serialization;

namespace NexShell.Core;

public enum SettingsLoadStatus { Ready, Recovered, DefaultsAfterError, TooNew }
public sealed record LoadedSettings(AppSettings Value, SettingsLoadStatus Status);

public sealed class SettingsStore(string folder)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };
    private readonly string _file = Path.Combine(folder, "settings.json");
    private readonly string _backup = Path.Combine(folder, "settings.json.bak");
    private bool _canSave = true;
    private bool _backupHasValidCopy;

    /// <summary>The first reading takes longest. Done beside the start of the window system, nobody waits for it.</summary>
    public static void Warm() => _ = JsonSerializer.Deserialize<AppSettings>("{}", JsonOptions);

    public LoadedSettings Load()
    {
        var (settings, status) = Read(_file);
        var (backup, backupStatus) = Read(_backup);
        _backupHasValidCopy = settings is null && backup is not null;
        _canSave = status != SettingsLoadStatus.TooNew && backupStatus != SettingsLoadStatus.TooNew;
        if (!_canSave)
            return new(settings ?? new(), SettingsLoadStatus.TooNew);
        if (settings is not null)
            return new(settings, status);

        return backup is null
            ? new(new(), status == SettingsLoadStatus.Ready ? backupStatus : status)
            : new(backup, SettingsLoadStatus.Recovered);
    }

    public void Save(AppSettings settings)
    {
        if (!_canSave)
            throw new InvalidOperationException("Eine neuere Einstellungsdatei ist vorhanden.");

        Directory.CreateDirectory(folder);
        string temporary = Path.Combine(folder, $"settings.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, settings.Normalize(), JsonOptions);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(_file))
                File.Replace(temporary, _file, _backupHasValidCopy ? null : _backup);
            else
                File.Move(temporary, _file);

            _backupHasValidCopy = false;
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static (AppSettings?, SettingsLoadStatus) Read(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            if (stream.Length > 512 * 1024)
                return (null, SettingsLoadStatus.DefaultsAfterError);

            using var document = JsonDocument.Parse(stream);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return (null, SettingsLoadStatus.DefaultsAfterError);
            if (document.RootElement.TryGetProperty("version", out var version))
            {
                if (version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int number) || number < 1)
                    return (null, SettingsLoadStatus.DefaultsAfterError);
                if (number > AppSettings.CurrentVersion)
                    return (null, SettingsLoadStatus.TooNew);
            }

            var settings = document.RootElement.Deserialize<AppSettings>(JsonOptions);
            if (settings is { Version: < 6 } legacy)
            {
                var defaults = new Customization();
                var visuals = legacy.Customization ?? defaults;
                SurfaceStyle Upgrade(SurfaceStyle? old, SurfaceStyle standard) =>
                    old is { Background: null, Border: null, Opacity: 100, Shadow: 0, Material: SurfaceMaterial.Solid }
                        ? standard with { Radius = old.Radius, BorderWidth = old.BorderWidth } : old ?? standard;

                var notch = visuals.Notch ?? defaults.Notch;
                var dock = visuals.Dock ?? defaults.Dock;
                settings = legacy with
                {
                    NotchOpenOnHover = true,
                    Accent = legacy.Accent == AccentTone.Jade && visuals.AccentSource == AccentSource.Palette ? AccentTone.Neutral : legacy.Accent,
                    Customization = visuals with
                    {
                        Notch = notch with { HoverDelay = 0, CollapseDelay = 0, Surface = Upgrade(notch.Surface, defaults.Notch.Surface) },
                        Dock = dock with { HoverZoom = dock.HoverZoom == 13 ? defaults.Dock.HoverZoom : dock.HoverZoom,
                            IconSize = dock.IconSize == 24 ? defaults.Dock.IconSize : dock.IconSize,
                            Surface = Upgrade(dock.Surface, defaults.Dock.Surface) }
                    }
                };
            }
            if (settings is { Version: < 10 } previous && (previous.Shortcuts ?? []).All(item => item?.Action != ShortcutAction.Microphone))
                settings = previous with { Shortcuts = [.. previous.Shortcuts ?? [], new(ShortcutAction.Microphone, ShortcutModifiers.Control | ShortcutModifiers.Alt | ShortcutModifiers.Shift, 'M')] };
            // Ctrl+Alt is AltGr. The old default took the µ key away from German keyboards.
            var typing = new Shortcut(ShortcutAction.Microphone, ShortcutModifiers.Control | ShortcutModifiers.Alt, 'M');
            var beside = typing with { Modifiers = typing.Modifiers | ShortcutModifiers.Shift };
            if (settings is { Version: < 16, Shortcuts: { } keys } && keys.Contains(typing) && !keys.Any(item => item is not null && item.Modifiers == beside.Modifiers && item.Key == beside.Key))
                settings = settings with { Shortcuts = [.. keys.Select(item => item == typing ? beside : item)] };
            // Version 17 brings the search in the middle of the display. A key the user already gave away stays theirs.
            var find = new Shortcut(ShortcutAction.Find, ShortcutModifiers.Alt, ' ');
            if (settings is { Version: < 17 } unsearched && (unsearched.Shortcuts ?? []).All(item => item is null || item.Action != find.Action && (item.Modifiers, item.Key) != (find.Modifiers, find.Key)))
                settings = unsearched with { Shortcuts = [.. unsearched.Shortcuts ?? [], find] };
            if (settings is { Version: < 11 }) settings = settings with { WelcomeDismissed = true };
            // Version 14 turns the useful functions on once. Whoever turns one off afterwards keeps it off.
            // Microphone, camera and clipboard stay as they were in an existing profile.
            bool Chosen(string group, string name) => document.RootElement.TryGetProperty(group, out var part)
                && part.ValueKind == JsonValueKind.Object && part.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
            if (settings is { Version: < 14 } quiet)
                settings = quiet with
                {
                    NotchBrightness = true, NotchBluetooth = true,
                    Phone = (quiet.Phone ?? new()) with { Enabled = true, Files = true, Media = true, Trackpad = true, Slides = true },
                    Gaming = (quiet.Gaming ?? new()) with { Monitor = true, Gaming = true, Warnings = true },
                    Privacy = (quiet.Privacy ?? new()) with
                    {
                        Indicators = true, Microphone = Chosen("privacy", "microphone"), Camera = Chosen("privacy", "camera")
                    },
                    Widgets = (quiet.Widgets ?? new()) with { Weather = true },
                    Productivity = (quiet.Productivity ?? new()) with { KeepShelf = true, Clipboard = Chosen("productivity", "clipboard") }
                };
            // Version 15 brings the slimmer Dock. Every measure that was still at its old default follows, own choices stay.
            if (settings is { Version: < 15, Customization: { Dock: { } bar } look } wide)
            {
                var slim = new DockLayout();
                settings = wide with { Customization = look with { Dock = bar with
                {
                    IconSize = bar.IconSize == 32 ? slim.IconSize : bar.IconSize, ItemSpacing = bar.ItemSpacing == 6 ? slim.ItemSpacing : bar.ItemSpacing,
                    Padding = bar.Padding == 9 ? slim.Padding : bar.Padding, EdgeGap = bar.EdgeGap == 8 ? slim.EdgeGap : bar.EdgeGap,
                    Indicator = bar is { Indicator: DockIndicator.Bar, IndicatorSize: 2 } ? slim.Indicator : bar.Indicator,
                    IndicatorSize = bar is { Indicator: DockIndicator.Bar, IndicatorSize: 2 } ? slim.IndicatorSize : bar.IndicatorSize
                } } };
            }
            // Version 11 and older did not record whether false was a preference or a default.
            if (settings is { } previousDock && !document.RootElement.TryGetProperty("dockPreviews", out _) &&
                (!document.RootElement.TryGetProperty("version", out var dockSchema) ||
                    dockSchema.TryGetInt32(out int dockVersion) && dockVersion < 12))
                settings = previousDock with { DockPreviews = false };
            return (settings?.Normalize(), SettingsLoadStatus.Ready);
        }
        catch (FileNotFoundException) { return (null, SettingsLoadStatus.Ready); }
        catch (DirectoryNotFoundException) { return (null, SettingsLoadStatus.Ready); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return (null, SettingsLoadStatus.DefaultsAfterError);
        }
    }
}
