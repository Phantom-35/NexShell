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
            if (stream.Length > 128 * 1024)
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
