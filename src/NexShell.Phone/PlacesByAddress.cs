using System.Net;

namespace NexShell.Phone;

/// <summary>Counts how many places one device holds at the same time, so that it cannot shut out the others.</summary>
internal sealed class PlacesByAddress(int limit)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<IPAddress, int> _taken = [];

    public bool Enter(IPAddress address)
    {
        lock (_gate)
        {
            int taken = _taken.GetValueOrDefault(address);
            if (taken >= limit) return false;
            _taken[address] = taken + 1;
            return true;
        }
    }

    public void Leave(IPAddress address)
    {
        lock (_gate)
            if (_taken.GetValueOrDefault(address) is > 1 and var taken) _taken[address] = taken - 1;
            else _taken.Remove(address);
    }
}
