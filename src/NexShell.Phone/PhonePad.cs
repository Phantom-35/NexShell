namespace NexShell.Phone;

/// <summary>
/// What a pointer needs between two messages: the parts of a pixel that have not moved yet,
/// and whether the left button is down, so that a lost phone can never leave it that way.
/// </summary>
internal sealed class PhonePad(Func<PhoneCommand, Func<bool>, Task<bool>> send, Func<bool> release, TimeProvider clock)
{
    /// <summary>A held button needs a sign of life this often. The phone sends one every 400 ms.</summary>
    public static readonly TimeSpan Silence = TimeSpan.FromSeconds(1.5);
    private readonly Lock _gate = new();
    private double _x, _y, _wheelX, _wheelY;
    private Func<bool>? _held;
    private long _heard;

    public bool Held { get { lock (_gate) return _held is not null; } }

    public Task<bool> Apply(PhoneCommand command, Func<bool> allowed)
    {
        lock (_gate)
        {
            _heard = clock.GetTimestamp();
            switch (command.Action)
            {
                case "hold": return Task.FromResult(true);
                case "up": Lift(); return Task.FromResult(true);
                case "move":
                    var (x, y) = (Whole(ref _x, command.X), Whole(ref _y, command.Y));
                    return x == 0 && y == 0 ? Task.FromResult(true) : send(command with { X = x, Y = y }, allowed);
                case "scroll":
                    // 120 units are one notch of a mouse wheel, smaller steps scroll smoothly.
                    var (h, v) = (Whole(ref _wheelX, command.X * 120), Whole(ref _wheelY, command.Y * 120));
                    return h == 0 && v == 0 ? Task.FromResult(true) : send(command with { X = h / 120d, Y = v / 120d }, allowed);
                case "down":
                    if (_held is not null) return Task.FromResult(true);
                    var down = send(command, allowed);
                    if (!down.IsCompletedSuccessfully || down.Result) _held = allowed;
                    return down;
                default:
                    Lift();
                    return send(command, allowed);
            }
        }
    }

    /// <summary>Releases a button whose phone fell silent or lost its right.</summary>
    public void Watch()
    {
        lock (_gate)
            if (_held is { } allowed && (clock.GetElapsedTime(_heard) >= Silence || !allowed())) Lift();
    }

    public void Release()
    {
        lock (_gate)
        {
            _x = _y = _wheelX = _wheelY = 0;
            Lift();
        }
    }

    // Windows may refuse on the lock screen; the next look tries again.
    private void Lift()
    {
        if (_held is not null && release()) _held = null;
    }

    private static int Whole(ref double rest, double add)
    {
        rest += add;
        // The tolerance keeps ten steps of 0.1 from ending just below one pixel.
        double whole = Math.Truncate(rest + Math.CopySign(1e-7, rest));
        rest -= whole;
        return (int)whole;
    }
}
