namespace NexShell.Core;

public sealed record PrivacyOptions
{
    public bool Microphone { get; init; } = true;
    public bool Indicators { get; init; } = true;
    public bool Camera { get; init; } = true;
    public bool Mirror { get; init; } = true;
    public bool Obs { get; init; }
    public bool Twitch { get; init; }
    public bool YouTube { get; init; }
    public int ObsPort { get; init; } = 4455;

    public PrivacyOptions Normalize() => this with { ObsPort = Math.Clamp(ObsPort, 1, 65535) };
}

public enum MicrophoneState { Unknown, NoDevice, Unmuted, Muted }

public sealed class ObsConfirmation
{
    private ObsAction? _pending;
    private long _until;

    public bool Request(ObsAction action, long now)
    {
        if (action is not (ObsAction.StartStream or ObsAction.StopRecord)) { Cancel(); return true; }
        _pending = action;
        _until = now + 8000;
        return false;
    }

    public ObsAction? Confirm(long now)
    {
        var action = now <= _until ? _pending : null;
        Cancel();
        return action;
    }

    public void Cancel() => _pending = null;
}

public enum ObsAction { StartRecord, StopRecord, PauseRecord, ResumeRecord, StartStream, StopStream, StartReplay, StopReplay, SaveReplay }
