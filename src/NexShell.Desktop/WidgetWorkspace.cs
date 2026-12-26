using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal sealed class WidgetWorkspace : IDisposable
{
    private readonly DispatcherTimer _pulse = new(DispatcherPriority.Background);
    private readonly ProductivityStore<FocusSnapshot> _timerFile;
    private readonly ProductivityStore<WeatherReport> _cache;
    private readonly Action<WidgetOptions> _save;
    private readonly Action<string, Exception?> _report;
    private readonly FocusSession _focus = new();
    private CancellationTokenSource? _weatherRequest;
    private CancellationTokenSource? _calendarRequest;
    private CancellationTokenSource? _searchRequest;
    private HttpClient? _http;
    private readonly CalendarSubscription _subscription;
    private readonly HashSet<(string, DateTimeOffset)> _announced = [];
    private WidgetView? _visible;
    private bool _restored;
    private bool _open;
    private bool _timerWritable;
    private WidgetOptions? _raw;
    private DateTimeOffset _nextWeather;
    private DateTimeOffset _nextCalendar;
    private DateTimeOffset _nextSearch;
    private int _failures;
    private long _nextFocusTick;
    private (long Minute, TimeSpan Offset)? _lastClock;
    private readonly object _cacheLock = new();

    public WidgetOptions Options { get; private set; } = new();
    public WeatherReport? Weather { get; private set; }
    public Agenda? Agenda { get; private set; }
    public string? WeatherMessage { get; private set; }
    public string? CalendarMessage { get; private set; }
    public bool TimerActive => _open && Options.Shows(WidgetView.Focus) && _focus.Active;
    public bool TimerRunning => _focus.Running;
    public ulong TimerRevision { get; private set; }
    public bool InFocus => TimerActive && TimerRunning && TimerPhase == FocusPhase.Focus;
    public bool HideDockInFocus => InFocus && Options.HideDockDuringFocus;
    public FocusPhase TimerPhase => _focus.Phase;
    public int TimerSeconds => _focus.Remaining(NativeWindows.ElapsedMilliseconds);
    public double Progress => _focus.TotalSeconds > 0 ? 1 - TimerSeconds / (double)_focus.TotalSeconds : 0;
    public event Action? DataChanged;
    public event Action? TimerChanged;
    public event Action<FocusPhase>? Finished;

    public event Action<AgendaEvent>? Upcoming;
    public string? TimerLabel => _focus.Label;
    public string TimerName => TimerLabel ?? Ui.Text(WidgetPanel.PhaseName(TimerPhase));

    public WidgetWorkspace(string profile, Action<WidgetOptions> save, Action<string, Exception?> report, HttpMessageHandler? calendar = null)
    {
        _subscription = new(profile, calendar);
        _save = save;
        _report = report;
        _timerFile = new(Path.Combine(profile, "focus.json"), 8192, items => items.Take(1).ToArray());
        _cache = new(Path.Combine(profile, "weather-cache.json"), 192 * 1024,
            items => items.Where(item => item is not null).Take(1).ToArray());
        _pulse.Tick += (_, _) => Tick();
    }

    private WidgetWeather Client => new(_http ??= new HttpClient(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.None
    }) { Timeout = Timeout.InfiniteTimeSpan });

    public void Update(WidgetOptions options, bool open)
    {
        if (ReferenceEquals(_raw, options) && _open == open) return;
        _raw = options;
        var old = Options;
        Options = options;
        _open = open;
        if (!_open || !Options.Shows(WidgetView.Weather) || old.Location != Options.Location)
        {
            Cancel(ref _weatherRequest);
            Cancel(ref _searchRequest);
            if (!_open || !Options.Shows(WidgetView.Weather))
            {
                _http?.Dispose();
                _http = null;
            }
            Weather = null;
            WeatherMessage = null;
            _nextWeather = DateTimeOffset.MinValue;
            _failures = 0;
        }
        if (!_open || !Options.Shows(WidgetView.Calendar) || old.CalendarPath != Options.CalendarPath || old.CalendarOnline != Options.CalendarOnline)
        {
            Cancel(ref _calendarRequest);
            Agenda = null;
            CalendarMessage = null;
            _nextCalendar = DateTimeOffset.MinValue;
        }
        if (!_open || !Options.Shows(WidgetView.Focus))
        {
            if (_focus.Running)
            {
                _focus.Pause(NativeWindows.ElapsedMilliseconds);
                SaveTimer();
            }
        }
        else if (!_restored)
        {
            _restored = true;
            var saved = _timerFile.Read();
            _timerWritable = saved.Status == DataLoadStatus.Ready || _timerFile.SetAside();
            if (saved.Items.FirstOrDefault() is { } snapshot)
                _focus.Restore(snapshot, NativeWindows.ElapsedMilliseconds, DateTimeOffset.UtcNow);
        }
        if (_visible is { } view && (!_open || !Options.Shows(view))) _visible = null;
        Tick();
        DataChanged?.Invoke();
    }

    public void Show(WidgetView? view)
    {
        if (_visible == view) return;
        _visible = view;
        if (!Wants(WidgetView.Weather)) Cancel(ref _weatherRequest);
        if (!Wants(WidgetView.Calendar)) Cancel(ref _calendarRequest);
        if (view != WidgetView.Weather) Cancel(ref _searchRequest);
        Tick();
    }

    private bool Wants(WidgetView widget) => _open && Options.Shows(widget)
        && (_visible == widget || _visible == WidgetView.Overview || InDay(widget));

    // The Island shows weather and appointments at rest, so a chosen source stays current without its view.
    private bool InDay(WidgetView widget) => widget switch
    {
        WidgetView.Weather => Options.Location is not null, WidgetView.Calendar => Options.HasCalendar, _ => false
    };

    /// <summary>Reads the calendar once and keeps its address only if that worked.</summary>
    public async Task<bool> Subscribe(string text)
    {
        if (CalendarAddress.Read(text) is not { } address) { CalendarMessage = "Das ist keine gültige Kalender-Adresse. Sie beginnt mit https:// oder webcal://."; DataChanged?.Invoke(); return false; }
        Cancel(ref _calendarRequest);
        using var request = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            var now = DateTimeOffset.Now;
            string content = await _subscription.Load(address, request.Token);
            await Task.Run(() => { WidgetCalendar.Parse(content, now, request.Token); _subscription.Save(address); }, request.Token);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            // The message of the exception may contain the secret address.
            CalendarMessage = "Unter dieser Adresse antwortet kein lesbarer Kalender.";
            DataChanged?.Invoke();
            return false;
        }
        Agenda = null;
        CalendarMessage = null;
        _nextCalendar = DateTimeOffset.MinValue;
        Set(Options with { CalendarOnline = true, CalendarPath = null });
        Tick();
        return true;
    }

    public void ForgetCalendar()
    {
        try { _subscription.Remove(); }
        catch (Exception ex) when (Recoverable(ex)) { _report("Die Kalender-Adresse konnte nicht gelöscht werden.", null); return; }
        Set(Options with { CalendarOnline = false, CalendarPath = null });
    }

    public void Set(WidgetOptions options) => _save(options.Normalize());

    public async Task<WeatherPlace[]?> Search(string query)
    {
        if (!Wants(WidgetView.Weather) || _visible != WidgetView.Weather)
            return null;
        Cancel(ref _searchRequest);
        var request = new CancellationTokenSource();
        _searchRequest = request;
        try
        {
            // The service gets at most one search every two seconds. A quick correction waits for its turn.
            if (_nextSearch - DateTimeOffset.UtcNow is { Ticks: > 0 } wait) await Task.Delay(wait, request.Token);
            _nextSearch = DateTimeOffset.UtcNow.AddSeconds(2);
            return await Client.Search(true, query, Ui.German ? "de" : "en", request.Token);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return null; }
        finally
        {
            if (ReferenceEquals(_searchRequest, request)) _searchRequest = null;
            request.Dispose();
        }
    }

    public void ClearWeather()
    {
        Cancel(ref _weatherRequest);
        Weather = null;
        WeatherMessage = null;
        _nextWeather = DateTimeOffset.UtcNow.AddMinutes(30);
        try { lock (_cacheLock) _cache.Delete(); }
        catch (Exception ex) when (Recoverable(ex))
        {
            _report("Wetter-Zwischenspeicher konnte nicht gelöscht werden.", null);
        }
        DataChanged?.Invoke();
    }

    public void RefreshCalendar()
    {
        if (!Wants(WidgetView.Calendar)) return;
        _nextCalendar = DateTimeOffset.MinValue;
        Tick();
    }

    private async Task WeatherAsync(WeatherPlace place)
    {
        if (_weatherRequest is not null) return;
        var request = new CancellationTokenSource();
        _weatherRequest = request;
        var now = DateTimeOffset.UtcNow;
        try
        {
            if (Weather is null)
            {
                var old = await Task.Run(() =>
                {
                    lock (_cacheLock) return _cache.Read();
                }, request.Token);
                if (request.IsCancellationRequested) return;
                Weather = old.Items.FirstOrDefault(value => value.Matches(place, now));
                WeatherMessage = Weather is null ? "Wetter wird geladen …" : null;
                DataChanged?.Invoke();
            }
            if (Weather is { } cached && now - cached.Fetched < TimeSpan.FromMinutes(30))
            {
                _nextWeather = cached.Fetched.AddMinutes(30);
                return;
            }
            var latest = await Client.Forecast(true, place, now, request.Token);
            if (request.IsCancellationRequested || latest is null) return;
            Weather = latest;
            WeatherMessage = null;
            _failures = 0;
            _nextWeather = now.AddMinutes(30);
            DataChanged?.Invoke();
            await Task.Run(() =>
            {
                lock (_cacheLock)
                {
                    request.Token.ThrowIfCancellationRequested();
                    _cache.Write([latest]);
                }
            }, request.Token);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) when (Recoverable(ex))
        {
            if (request.IsCancellationRequested) return;
            WeatherMessage = "Wetterdienst nicht erreichbar oder Daten ungültig.";
            _failures = Math.Min(4, _failures + 1);
            _nextWeather = now.AddMinutes(5 * (1 << _failures));
            DataChanged?.Invoke();
        }
        finally
        {
            if (ReferenceEquals(_weatherRequest, request)) _weatherRequest = null;
            request.Dispose();
        }
    }

    private async Task CalendarAsync(string? path)
    {
        if (_calendarRequest is not null) return;
        var request = new CancellationTokenSource();
        _calendarRequest = request;
        _nextCalendar = DateTimeOffset.UtcNow.AddMinutes(path is null ? 15 : 2);
        try
        {
            var now = DateTimeOffset.Now;
            var agenda = await Task.Run(async () =>
            {
                if (path is null) return WidgetCalendar.Parse(await _subscription.Load(request.Token), now, request.Token);
                if (!ShelfFiles.LocalDrive(path)) throw new IOException("Calendar requires a local file.");
                for (string? item = path; item is { Length: > 3 }; item = Path.GetDirectoryName(item))
                    if (File.GetAttributes(item).HasFlag(FileAttributes.ReparsePoint))
                        throw new IOException("Calendar requires a regular local file.");

                await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                    8192, FileOptions.Asynchronous | FileOptions.SequentialScan);
                if (file.Length is < 1 or > WidgetCalendar.Limit) throw new IOException("Calendar size outside limits.");
                byte[] bytes = new byte[(int)file.Length];
                await file.ReadExactlyAsync(bytes, request.Token);
                var text = new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF');
                return WidgetCalendar.Parse(text, now, request.Token);
            }, request.Token);
            if (request.IsCancellationRequested) return;
            Agenda = agenda;
            CalendarMessage = null;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            if (request.IsCancellationRequested) return;
            // A calendar from the network keeps its last state while the connection is down.
            if (path is not null) Agenda = null;
            else _nextCalendar = DateTimeOffset.UtcNow.AddMinutes(3);
            CalendarMessage = path is null ? "Der Kalender ist gerade nicht erreichbar." : "Kalenderdatei konnte nicht gelesen werden.";
        }
        finally
        {
            if (ReferenceEquals(_calendarRequest, request)) _calendarRequest = null;
            request.Dispose();
        }
        DataChanged?.Invoke();
    }

    public static bool Recoverable(Exception ex) => ex is HttpRequestException or IOException or UnauthorizedAccessException
        or InvalidDataException or OperationCanceledException or JsonException or InvalidOperationException or ArgumentException or KeyNotFoundException;

    public void Start(FocusPhase phase, int seconds, string? label = null)
    {
        if (!_open || !Options.Shows(WidgetView.Focus)) return;
        TimerRevision++;
        _focus.Start(phase, seconds, NativeWindows.ElapsedMilliseconds, label);
        TimerAction();
    }

    public void Toggle()
    {
        if (!_open || !Options.Shows(WidgetView.Focus)) return;
        TimerRevision++;
        long tick = NativeWindows.ElapsedMilliseconds;
        Complete(tick);
        if (_focus.Running) _focus.Pause(tick);
        else if (_focus.Active) _focus.Resume(tick);
        else _focus.Start(FocusPhase.Focus, Options.Seconds(FocusPhase.Focus), tick);
        TimerAction();
    }

    public void Stop()
    {
        TimerRevision++;
        _focus.Stop();
        TimerAction();
    }

    public void Reset() => Start(TimerActive ? _focus.Phase : FocusPhase.Focus, TimerActive ? _focus.TotalSeconds : Options.Seconds(FocusPhase.Focus), TimerLabel);

    private void TimerAction()
    {
        SaveTimer();
        Tick();
        TimerChanged?.Invoke();
    }

    private void Complete(long tick)
    {
        if (_focus.Advance(tick, Options) is not { } phase) return;
        SaveTimer();
        Finished?.Invoke(phase);
    }

    public void RefreshTime()
    {
        // The clock may have run ahead. Limits from that time would block for just as long.
        _nextCalendar = _nextWeather = _nextSearch = DateTimeOffset.MinValue;
        Tick();
        DataChanged?.Invoke();
    }

    private void Tick()
    {
        var now = DateTimeOffset.UtcNow;
        long tick = NativeWindows.ElapsedMilliseconds;
        if (Wants(WidgetView.Weather) && Options.Location is { } place && now >= _nextWeather)
            _ = WeatherAsync(place);
        if (Wants(WidgetView.Calendar) && Options.HasCalendar && now >= _nextCalendar)
            _ = CalendarAsync(Options.CalendarOnline ? null : Options.CalendarPath);
        if (!_open) { _pulse.Stop(); return; }
        if (Agenda is { } agenda && IslandDay.Announce(agenda.Events, DateTimeOffset.Now, TimeSpan.FromMinutes(10), _announced) is { } soon) Upcoming?.Invoke(soon);
        if (_focus.Running && tick >= _nextFocusTick)
        {
            Complete(tick);
            _nextFocusTick = tick + 900;
            TimerChanged?.Invoke();
        }
        if (_visible is WidgetView.Overview or WidgetView.WorldClock or WidgetView.Weather)
        {
            var clock = (now.Ticks / TimeSpan.TicksPerMinute, TimeZoneInfo.Local.GetUtcOffset(now));
            if (_lastClock != clock)
            {
                _lastClock = clock;
                DataChanged?.Invoke();
            }
        }
        var interval = TimeSpan.FromMilliseconds(_focus.Running ? 250 : 30_000);
        if (_pulse.Interval != interval) _pulse.Interval = interval;
        if (_focus.Running || _visible is not null || Wants(WidgetView.Weather) || Wants(WidgetView.Calendar)) _pulse.Start();
        else _pulse.Stop();
    }

    private void SaveTimer()
    {
        if (!_timerWritable) return;
        try { _timerFile.Write([_focus.Capture(NativeWindows.ElapsedMilliseconds, DateTimeOffset.UtcNow)]); }
        catch (Exception ex) when (Recoverable(ex)) { _report("Fokus-Timer konnte nicht gespeichert werden.", ex); }
    }

    private static void Cancel(ref CancellationTokenSource? request)
    {
        request?.Cancel();
        request = null;
    }

    public void Dispose()
    {
        _open = false;
        _pulse.Stop();
        Cancel(ref _weatherRequest);
        Cancel(ref _calendarRequest);
        Cancel(ref _searchRequest);
        _http?.Dispose();
        _subscription.Dispose();
        if (_restored) SaveTimer();
    }
}
