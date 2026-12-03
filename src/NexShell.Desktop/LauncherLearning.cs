using System.IO;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal sealed class LauncherLearning : IDisposable
{
    private static readonly StringComparer Keys = StringComparer.OrdinalIgnoreCase;
    private readonly ProductivityData<LauncherUse> _data;
    private readonly DispatcherTimer _save = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(15) };
    private readonly DispatcherTimer _dwell = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
    private string? _candidate;
    private Func<string?>? _readForeground;
    private string? _previous;
    private DateTimeOffset _previousAt;
    private bool _enabled;

    public LauncherLearning(string profile, Action failed)
    {
        _data = new(new ProductivityStore<LauncherUse>(Path.Combine(profile, "launcher.dpapi"), 2 * 1024 * 1024,
            items => LauncherModel.Normalize(items, DateTimeOffset.UtcNow),
            UserDataProtection.Protect, UserDataProtection.Unprotect), () => { }, failed);
        _save.Tick += (_, _) => Save();
        _dwell.Tick += (_, _) => ConfirmForeground();
    }

    public void Enable(bool value)
    {
        if (_enabled == value) return;
        _enabled = value;
        if (value) _data.Load();
        else
        {
            ForgetContext();
            if (_save.IsEnabled) Save();
            _data.CancelLoading();
        }
    }

    // Checks a candidate once after a short dwell, using the existing foreground event source.
    public void Observe(string? key, Func<string?> readForeground)
    {
        if (!_enabled || Keys.Equals(key, _candidate)) return;
        _dwell.Stop();
        _candidate = key;
        _readForeground = readForeground;
        if (key is not null) _dwell.Start();
    }

    private void ConfirmForeground()
    {
        _dwell.Stop();
        if (!_enabled || _candidate is not { } key || !Keys.Equals(_readForeground?.Invoke(), key)
            || _data.Loading || _data.Unavailable || _data.Items.Any(item => item.Excluded && Keys.Equals(item.Key, key)))
            return;
        var now = DateTimeOffset.UtcNow;
        if (Keys.Equals(key, _previous) && now - _previousAt < TimeSpan.FromMinutes(10)) return;
        string? previous = now - _previousAt < TimeSpan.FromMinutes(30) ? _previous : null;
        _previous = key;
        _previousAt = now;
        _ = _data.Replace(LauncherModel.Normalize([new(key, now, previous), .. _data.Items], now), persist: false);
        if (!_save.IsEnabled) _save.Start();
    }

    public LauncherSuggestion[] Recommend(IEnumerable<InstalledApp> catalog, IEnumerable<string> pins) =>
        LauncherModel.Recommend(catalog, pins, _data.Items, DateTimeOffset.UtcNow, TimeZoneInfo.Local, _previous, _enabled);

    public bool CanExclude => _enabled && !_data.Loading && !_data.Unavailable;

    public void Exclude(string key)
    {
        if (!CanExclude || !DockModel.IsPin(key)) return;
        if (Keys.Equals(_previous, key)) ForgetContext();
        _ = _data.Replace(LauncherModel.Normalize([new(key, default, Excluded: true), .. _data.Items], DateTimeOffset.UtcNow));
    }

    public void ForgetContext()
    {
        _candidate = _previous = null;
        _previousAt = default;
        _dwell.Stop();
    }

    public void Clear()
    {
        ForgetContext();
        _save.Stop();
        _ = _data.Clear();
    }

    private void Save()
    {
        _save.Stop();
        _ = _data.PersistIfLoaded();
    }

    public void Dispose()
    {
        Enable(false);
        try { _data.Flush().GetAwaiter().GetResult(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException) { }
    }
}
