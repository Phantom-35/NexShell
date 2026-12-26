
using System.IO;
using System.Security.Cryptography;
using NexShell.Core;

namespace NexShell.Desktop;

// Dispatcher-owned state with replaceable snapshots. All disk operations on a file are ordered off the UI thread.
internal sealed class ProductivityData<T>(ProductivityStore<T> store, Action changed, Action failed)
{
    private Task _tail = Task.CompletedTask;
    private bool _ready;
    private bool _blocked;
    private int _revision;

    public T[] Items { get; private set; } = [];
    public bool Loading { get; private set; }
    /// <summary>What is on disk has been read. Saving earlier would write over it.</summary>
    public bool Ready => _ready && !Loading;
    public bool Unavailable => _blocked;

    public void Load(Func<T[], T[], T[]>? merge = null, bool saveMerge = false)
    {
        if (_ready || Loading)
            return;
        Loading = true;
        int revision = _revision;
        var job = _tail.ContinueWith(_ => store.Read(), TaskScheduler.Default);
        _tail = job;
        _ = FinishLoad(job, revision, merge, saveMerge);
    }

    private async Task FinishLoad(Task<LoadedData<T>> job, int revision, Func<T[], T[], T[]>? merge, bool saveMerge)
    {
        var result = await job;
        if (revision != _revision)
            return;
        Loading = false;
        _ready = true;
        _blocked = result.Status != DataLoadStatus.Ready;
        if (_blocked)
            failed();
        else
        {
            Items = merge is null ? result.Items : merge(Items, result.Items);
            if (saveMerge && !Items.SequenceEqual(result.Items))
                _ = Replace(Items);
        }
        changed();
    }

    public Task Replace(T[] items, bool persist = true)
    {
        Items = items;
        return persist && !_blocked && !Loading ? Enqueue(() => store.Write(items)) : Task.CompletedTask;
    }

    public Task PersistIfLoaded() => _ready ? Replace(Items) : Task.CompletedTask;

    public void CancelLoading()
    {
        if (!Loading)
            return;
        _revision++;
        Loading = false;
    }

    public Task Clear()
    {
        _revision++;
        _ready = true;
        Loading = false;
        _blocked = false;
        Items = [];
        return Enqueue(store.Delete);
    }

    public Task Flush() => _tail;

    private Task Enqueue(Action action)
    {
        var job = _tail.ContinueWith(_ => action(), TaskScheduler.Default);
        _tail = job;
        _ = Watch(job);
        return job;
    }

    private async Task Watch(Task job)
    {
        try { await job; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            failed();
        }
    }
}
