using System.Windows.Threading;
using NexShell.Core;
using NexShell.Windows;

namespace NexShell.Desktop;

internal sealed record GamingPoint(double? Cpu, double? Gpu, double? Ram, double? Vram, double? Temperature, double? Fps, string? Adapter);

internal sealed class GamingWorkspace(Dispatcher dispatcher, Action<GamingOptions> save) : IDisposable
{
    private CancellationTokenSource? _sampling;
    private FrameCapture? _capture;
    private bool _captureAccessDenied;
    private (int Pid, string Path)? _captureTarget;
    private Task _closingCapture = Task.CompletedTask;
    private Task _closingSamples = Task.CompletedTask;
    private SampleRing<GamingPoint> _history = new(90);
    private PerformanceWarning _warning = new();
    private PerformanceSession? _session;
    private int? _sessionTarget;
    private string? _sessionAdapter;
    private bool _visible, _manual, _island, _disposed, _suspended;
    private ModeKind? _profileMode;
    private readonly GamingAutoGate _auto = new();
    private DispatcherTimer? _autoTick;
    private (bool Active, GamingPlacement Placement) _activity;
    private int _pid, _interval = 1000;
    private GameTarget? _target;
    public event Action? Changed;
    public event Action? ActivityChanged;
    public event Action<string>? Warning;
    public GamingOptions Options { get; private set; } = new();
    public bool Enabled => _island && (Options.Gaming || Options.Monitor);
    public bool Active => Enabled && !_suspended && Options.Gaming && _profileMode != ModeKind.Focus &&
        (_manual || _profileMode == ModeKind.Gaming || _auto.Active is not null);
    public bool Measuring => _session is not null;
    public HardwareSample? Latest { get; private set; }
    public GpuSample? Gpu => Latest is { } sample ? HardwareSample.ChooseGpu(sample.Gpus, _sessionAdapter ?? Options.Adapter) : null;
    public FrameView Frames { get; private set; } = new(null, []);
    public RtssSample? Rtss { get; private set; }
    public double? Fps => Frames.Statistics?.AverageFps ?? Rtss?.Fps;
    public double? FrameMilliseconds => Frames.Statistics?.LastMilliseconds ?? Rtss?.FrameMilliseconds;
    private FpsProvider? _lastFpsSource;
    private int _fpsPreference;
    public GameTarget? Target => _target;
    internal GameTarget? ObservedGame => _target is { } target && (target.Fullscreen ||
        Options.Preferred.Contains(target.Name, StringComparer.OrdinalIgnoreCase)) ? target : null;
    public SessionSummary? Summary { get; private set; }
    public GamingPoint[] History => _history.Read();
    public string CaptureLabel => Rtss is not null ? "RTSS · Zeitfenster und letzter Frame"
        : _target is null ? "Keine Desktop-Anwendung im Vordergrund"
        : Options.FpsSource == FpsProvider.Rtss ? "RTSS · keine aktuellen Messdaten"
        : Options.CaptureTool is null ? "PresentMon 2.6.0 in den Einstellungen auswählen"
        : _captureAccessDenied ? FrameCapture.AccessDenied
        : _capture?.Error ?? (Frames.Statistics is null ? "Warte auf gemessene Present-Ereignisse" : "PresentMon · Present-Abstände");

    public void Update(GamingOptions options, bool island)
    {
        if (ReferenceEquals(Options, options) && _island == island) return;
        if (Options.HistoryPoints != options.HistoryPoints) _history = new(options.HistoryPoints);
        if (Options.Adapter != options.Adapter) _history.Clear();
        if (Options.Warnings != options.Warnings) _warning = new();
        if (Options.CaptureTool != options.CaptureTool) _captureAccessDenied = false;
        if (Options.FpsSource != options.FpsSource)
        {
            StopSession();
            Frames = new(null, []);
            Rtss = null;
            _history.Clear();
        }
        if (Options.Auto != options.Auto || !Options.Preferred.SequenceEqual(options.Preferred, StringComparer.OrdinalIgnoreCase))
            _auto.Reset();
        Options = options;
        Volatile.Write(ref _fpsPreference, (int)options.FpsSource);
        _island = island;
        if (!Options.Gaming) _manual = false;
        if (!Enabled) { StopSession(); _visible = false; Latest = null; Rtss = null; _history.Clear(); }
        Reconcile();
    }

    public void SelectTarget(GameTarget? target)
    {
        if (_target == target) return;
        if (_target?.Pid != target?.Pid)
        {
            StopSession();
            Frames = new(null, []);
            Rtss = null;
            _history.Clear();
        }
        _target = target;
        Volatile.Write(ref _pid, target?.Pid ?? 0);
        Reconcile();
    }

    public void ToggleGaming()
    {
        if (!Enabled || !Options.Gaming) return;
        if (Active) _auto.Dismiss(_target?.Pid);
        _manual = !Active;
        Reconcile();
    }

    public void UseProfile(ModeKind? mode, bool suppressCurrentAutoGame = false)
    {
        if (_profileMode == mode && !suppressCurrentAutoGame) return;
        if (suppressCurrentAutoGame) _auto.Dismiss(_target?.Pid);
        _profileMode = mode;
        Reconcile();
    }

    public void ToggleSession()
    {
        if (!Enabled) return;
        if (_session is not null) StopSession();
        else
        {
            Summary = null;
            _sessionTarget = _target?.Pid;
            _sessionAdapter = Gpu?.Id;
            _session = new(_target?.Name, Environment.TickCount64);
            _capture?.Observe(_session);
        }
        Reconcile();
    }

    private void StopSession()
    {
        if (_session is not { } recording) return;
        _capture?.Observe(null);
        Summary = recording.Finish(Environment.TickCount64);
        _session = null;
        _sessionTarget = null;
        _sessionAdapter = null;
    }

    public void SetAdapter(string? id) => save(Options with { Adapter = id });

    public void TogglePreferred()
    {
        if (_target is not { } app) return;
        bool existing = Options.Preferred.Contains(app.Name, StringComparer.OrdinalIgnoreCase);
        var preferred = existing ? Options.Preferred.Where(name => !name.Equals(app.Name, StringComparison.OrdinalIgnoreCase)).ToArray()
            : Options.Preferred.Append(app.Name).Take(20).ToArray();
        save(Options with { Preferred = preferred });
    }

    public void SetVisible(bool visible)
    {
        if (_disposed || _visible == visible) return;
        _visible = visible;
        Reconcile();
    }

    public void Suspend(bool value)
    {
        if (_suspended == value) return;
        _suspended = value;
        if (value) StopSession();
        Reconcile();
    }

    private void Reconcile()
    {
        if (_disposed) return;
        UpdateAuto();
        bool active = Active, sample = Enabled && !_suspended && (_visible || active || Measuring);
        if (!sample) Rtss = null;
        Volatile.Write(ref _interval, _visible || Measuring ? Math.Min(Options.IntervalMilliseconds, 1500) : Options.IntervalMilliseconds);
        if (sample && _sampling is null)
        {
            var owner = new CancellationTokenSource();
            _sampling = owner;
            var previous = _closingSamples;
            _closingSamples = Task.Run(async () =>
            {
                await previous.ConfigureAwait(false);
                await SampleLoop(owner).ConfigureAwait(false);
            });
        }
        else if (!sample && _sampling is { } stop)
        {
            _sampling = null;
            stop.Cancel();
        }

        (int Pid, string Path)? wanted = sample && !_captureAccessDenied && Options.FpsSource != FpsProvider.Rtss && Options.CaptureTool is { } tool && _target is { } target ? (target.Pid, tool) : null;
        if (_captureTarget != wanted)
        {
            if (_capture is { } source) _closingCapture = source.End();
            _capture = null;
            _captureTarget = wanted;
            Frames = new(null, []);
            if (wanted is { } next) _ = OpenCapture(next, _closingCapture);
        }
        var state = (active, Options.Placement);
        if (_activity != state)
        {
            _activity = state;
            ActivityChanged?.Invoke();
        }
        Changed?.Invoke();
    }

    private void UpdateAuto()
    {
        _autoTick?.Stop();
        if (!Enabled || _suspended || !Options.Gaming || Options.Auto == GamingAuto.Off || _profileMode is not null)
        {
            _auto.Reset(keepDismissal: true);
            return;
        }
        long now = Environment.TickCount64;
        _auto.Observe(Options.IsGaming(false, _target) ? _target?.Pid : null, now);
        if (_auto.NextChange is not long next) return;
        if (_autoTick is null)
        {
            _autoTick = new DispatcherTimer(DispatcherPriority.Background, dispatcher);
            _autoTick.Tick += RecheckAuto;
        }
        _autoTick.Interval = TimeSpan.FromMilliseconds(Math.Max(1, next - now));
        _autoTick.Start();
    }

    private void RecheckAuto(object? sender, EventArgs e) => Reconcile();

    private async Task OpenCapture((int Pid, string Path) next, Task previous)
    {
        await previous;
        if (_disposed || _captureTarget != next || _capture is not null) return;
        _capture = new(next.Path, next.Pid);
        _capture.Observe(_session);
    }

    private async Task SampleLoop(CancellationTokenSource owner)
    {
        var token = owner.Token;
        try
        {
            using var source = new HardwareMonitor();
            while (!token.IsCancellationRequested)
            {
                int pid = Volatile.Read(ref _pid);
                var sample = await source.Read(pid, token).ConfigureAwait(false);
                var rtss = (FpsProvider)Volatile.Read(ref _fpsPreference) != FpsProvider.PresentMon ? RtssFrames.Read(pid) : null;
                await dispatcher.InvokeAsync(() => Accept(owner, sample, pid, rtss), DispatcherPriority.Background, token).Task.ConfigureAwait(false);
                await Task.Delay(Volatile.Read(ref _interval), token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || dispatcher.HasShutdownStarted) { }
        catch (Exception ex) when (ex is InvalidOperationException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            if (!dispatcher.HasShutdownStarted && !token.IsCancellationRequested)
                await dispatcher.InvokeAsync(() => { if (_sampling == owner) { Latest = null; Changed?.Invoke(); } }, DispatcherPriority.Background).Task.ConfigureAwait(false);
        }
        finally
        {
            if (!dispatcher.HasShutdownStarted)
                try { await dispatcher.InvokeAsync(() => { if (_sampling == owner) _sampling = null; }, DispatcherPriority.Background, token).Task.ConfigureAwait(false); }
                catch (OperationCanceledException) { }
            owner.Dispose();
        }
    }

    private void Accept(CancellationTokenSource owner, HardwareSample sample, int pid, RtssSample? rtss)
    {
        if (_disposed || _sampling != owner) return;
        Latest = sample;
        Frames = _capture?.Read() ?? new(null, []);
        var selected = FpsProviderSelection.Select(Options.FpsSource, Frames.Statistics is not null, pid == _pid && rtss is not null);
        Rtss = selected == FpsProvider.Rtss ? rtss : null;
        if (selected is not null && _lastFpsSource != selected)
        {
            if (_lastFpsSource is not null) _history.Clear();
            _lastFpsSource = selected;
        }
        if (_capture?.Error == FrameCapture.AccessDenied) _captureAccessDenied = true;
        if (_capture?.Finished == true)
        {
            // Long games outlast one measurement. If the game itself is over, its target changes and nothing starts.
            _captureTarget = null;
            Reconcile();
        }
        var gpu = Gpu;
        if (_session is { } session)
        {
            if (_sessionTarget == _target?.Pid) session.Sample(sample, gpu);
            if (_sessionAdapter is null) _sessionAdapter = gpu?.Id;
        }
        _history.Add(new(sample.Cpu.Usage, gpu?.Busy, sample.Ram?.Usage, gpu?.DedicatedPercent, gpu?.Temperature, Fps, gpu?.Id));
        if (Options.Warnings && _warning.Check(Environment.TickCount64, sample.Ram?.Usage, gpu?.DedicatedPercent) is { } warning)
            Warning?.Invoke(warning);
        Changed?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_autoTick is { } timer)
        {
            timer.Stop();
            timer.Tick -= RecheckAuto;
            _autoTick = null;
        }
        StopSession();
        _sampling?.Cancel();
        _sampling = null;
        var ending = _capture?.End() ?? _closingCapture;
        _capture = null;
        try { Task.WaitAll([ending, _closingSamples], TimeSpan.FromSeconds(4)); }
        catch (AggregateException ex) when (ex.InnerExceptions.All(error => error is OperationCanceledException or InvalidOperationException)) { }
    }
}
