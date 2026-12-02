using System.Text;
using System.Net;
using NexShell.Core;

namespace NexShell.Phone;

public enum TransferDirection { Incoming, Outgoing }
public enum TransferState { Waiting, Active, Review, Saving, Complete, Cancelled, Failed }
public sealed record PhoneTransfer(Guid Id, string Name, long Size, long Sent, TransferDirection Direction, TransferState State, DateTimeOffset Created);

public sealed class PhoneTransfers : IDisposable
{
    private sealed class Entry(PhoneTransfer view)
    {
        public PhoneTransfer View = view;
        public readonly CancellationTokenSource Stop = new();
        public string? Staging;
        public FileStream? Source;
        public string? Ticket;
        public long TicketTime;
    }

    private readonly Dictionary<Guid, Entry> _entries = [];
    private readonly object _gate = new();
    private readonly SemaphoreSlim _slots = new(2, 2);
    private readonly string _staging;
    private readonly long _limit;
    private bool _disposed;

    public PhoneTransfers(string staging, long limit)
    {
        _staging = Path.GetFullPath(staging);
        _limit = limit;
    }

    public PhoneTransfer[] Items
    {
        get { lock (_gate) return [.. _entries.Values.Select(item => item.View).OrderByDescending(item => item.Created)]; }
    }

    public static bool SafeName(string? name)
    {
        if (name is not { Length: > 0 and <= 120 } || name != name.Trim() || name.EndsWith('.')
            || name.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format
                || "\\/:*?\"<>|".Contains(c))) return false;
        string stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        return stem is not ("" or "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$")
            && !(stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal))
                && "0123456789¹²³".Contains(stem[^1]));
    }

    public static bool RegularPath(string path, bool directory)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal)) return false;
        for (string? item = path; item is not null; item = Path.GetDirectoryName(item))
        {
            var attributes = File.GetAttributes(item);
            if ((attributes & (FileAttributes.ReparsePoint | FileAttributes.Device)) != 0
                || ((item != path || directory) != attributes.HasFlag(FileAttributes.Directory))) return false;
        }
        if (OperatingSystem.IsWindows())
        {
            string root = Path.GetPathRoot(path)!;
            return new DriveInfo(root).DriveType == DriveType.Fixed;
        }
        return true;
    }

    public async Task<PhoneTransfer?> Receive(Stream input, string name, long size, Func<bool> allowed, CancellationToken token)
    {
        if (!SafeName(name) || size < 0 || size > _limit || !_slots.Wait(0)) return null;
        Entry? entry = null;
        try
        {
            if (!allowed()) return null;
            entry = Add(name, size, TransferDirection.Incoming, TransferState.Active);
            if (entry is null) return null;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token, entry.Stop.Token);
            timeout.CancelAfter(TimeSpan.FromMinutes(3));

            string? parent = Path.GetDirectoryName(_staging);
            if (parent is null || !RegularPath(parent, directory: true)) throw new IOException();
            Directory.CreateDirectory(_staging);
            if (!RegularPath(_staging, directory: true)) throw new IOException();
            entry.Staging = Path.Combine(_staging, entry.View.Id.ToString("N") + ".part");
            await using (var output = new FileStream(entry.Staging, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
                await Copy(input, output, entry, allowed, timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();
            if (!allowed()) throw new OperationCanceledException();
            lock (_gate)
            {
                if (entry.Stop.IsCancellationRequested) throw new OperationCanceledException();
                entry.View = entry.View with { State = TransferState.Review };
                return entry.View;
            }
        }
        catch (OperationCanceledException) { if (entry is not null) Finish(entry, TransferState.Cancelled); return null; }
        catch (Exception ex) when (FileError(ex)) { if (entry is not null) Finish(entry, TransferState.Failed); return null; }
        finally { _slots.Release(); }
    }

    public bool Offer(string path)
    {
        var name = Path.GetFileName(path);
        if (!SafeName(name)) return false;
        FileStream? stream = null;
        try
        {
            if (!RegularPath(path, directory: false)) return false;
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (stream.Length > _limit) return false;
            lock (_gate)
            {
                var entry = Add(name, stream.Length, TransferDirection.Outgoing, TransferState.Waiting);
                if (entry is null) return false;
                entry.Source = stream;
                stream = null;
                return true;
            }
        }
        catch (Exception ex) when (FileError(ex)) { return false; }
        finally { stream?.Dispose(); }
    }

    public string? PrepareDownload(Guid id)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(id, out var item) || item.View is not { Direction: TransferDirection.Outgoing, State: TransferState.Waiting })
                return null;
            item.Ticket = PhonePairing.Token();
            item.TicketTime = Environment.TickCount64;
            return item.Ticket;
        }
    }

    public async Task<bool> Send(string ticket, Stream output, Action<PhoneTransfer> headers, Func<bool> allowed, CancellationToken token)
    {
        if (ticket.Length != 43 || !_slots.Wait(0)) return false;
        Entry? entry = null;
        try
        {
            if (!allowed()) return false;
            lock (_gate)
            {
                entry = _entries.Values.FirstOrDefault(e => e.Ticket == ticket && e.View.State == TransferState.Waiting
                    && Environment.TickCount64 - e.TicketTime < 20_000);
                if (entry is null) return false;
                entry.View = entry.View with { State = TransferState.Active };
                entry.Ticket = null;
            }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token, entry.Stop.Token);
            timeout.CancelAfter(TimeSpan.FromMinutes(3));
            timeout.Token.ThrowIfCancellationRequested();
            if (!allowed()) throw new OperationCanceledException();
            headers(entry.View);
            await Copy(entry.Source!, output, entry, allowed, timeout.Token);
            Finish(entry, TransferState.Complete);
            return true;
        }
        catch (OperationCanceledException) { if (entry is not null) Finish(entry, TransferState.Cancelled); return false; }
        catch (Exception ex) when (FileError(ex)) { if (entry is not null) Finish(entry, TransferState.Failed); return false; }
        finally { _slots.Release(); }
    }

    private async Task Copy(Stream input, Stream output, Entry entry, Func<bool> allowed, CancellationToken token)
    {
        byte[] buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(65536);
        try
        {
            long expected = entry.View.Size, size = 0;
            while (size < expected)
            {
                token.ThrowIfCancellationRequested();
                if (!allowed()) throw new OperationCanceledException();
                int count = await input.ReadAsync(buffer.AsMemory(0, (int)Math.Min(65536, expected - size)), token);
                if (count == 0) throw new IOException();
                await output.WriteAsync(buffer.AsMemory(0, count), token);
                size += count;
                lock (_gate) entry.View = entry.View with { Sent = size };
            }
            await output.FlushAsync(token);
        }
        finally { System.Buffers.ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
    }

    public async Task<string?> Accept(Guid id, string folder, CancellationToken token = default)
    {
        Entry entry;
        lock (_gate)
        {
            if (!_entries.TryGetValue(id, out var item) || item.View.State != TransferState.Review) return null;
            item.View = item.View with { State = TransferState.Saving };
            entry = item;
        }
        string? pending = null;
        try
        {
            if (!RegularPath(folder, directory: true)) throw new IOException();
            using var abort = CancellationTokenSource.CreateLinkedTokenSource(token, entry.Stop.Token);
            pending = Path.Combine(folder, ".nexshell-" + Guid.NewGuid().ToString("N") + ".part");
            await using (var target = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                65536, FileOptions.Asynchronous | FileOptions.WriteThrough))
            await using (var source = File.OpenRead(entry.Staging!))
                await source.CopyToAsync(target, abort.Token);

            if (OperatingSystem.IsWindows())
                await File.WriteAllTextAsync(pending + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n", abort.Token);
            string proposed = entry.View.Name;
            for (int i = 0; i < 100; i++)
            {
                abort.Token.ThrowIfCancellationRequested();
                string path = Path.Combine(folder, i == 0 ? proposed :
                    Path.GetFileNameWithoutExtension(proposed) + $" ({i})" + Path.GetExtension(proposed));
                try
                {
                    lock (_gate)
                    {
                        abort.Token.ThrowIfCancellationRequested();
                        if (!RegularPath(folder, directory: true)) throw new IOException();
                        File.Move(pending!, path, overwrite: false);
                        pending = null;
                        Finish(entry, TransferState.Complete);
                    }
                    return path;
                }
                catch (IOException) when (File.Exists(path) || Directory.Exists(path)) { }
            }
            throw new IOException();
        }
        catch (OperationCanceledException) { Finish(entry, TransferState.Cancelled); return null; }
        catch (Exception ex) when (FileError(ex)) { Finish(entry, TransferState.Failed); return null; }
        finally { Delete(pending); }
    }

    public void Cancel(Guid id)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(id, out var entry)) return;
            if (entry.View.State is TransferState.Active or TransferState.Saving) entry.Stop.Cancel();
            else if (entry.View.State is TransferState.Waiting or TransferState.Review)
            {
                entry.Stop.Cancel();
                Finish(entry, TransferState.Cancelled);
            }
        }
    }

    public void Revoke(TransferDirection? direction = null)
    {
        lock (_gate)
            foreach (var id in _entries.Values.Where(item => direction is null || item.View.Direction == direction).Select(item => item.View.Id).ToArray())
                Cancel(id);
    }

    public void Prune()
    {
        foreach (var item in Items)
            if (item.State is TransferState.Waiting or TransferState.Review && DateTimeOffset.UtcNow - item.Created >= TimeSpan.FromMinutes(5))
                Cancel(item.Id);
    }

    private Entry? Add(string name, long size, TransferDirection direction, TransferState state)
    {
        lock (_gate)
        {
            var active = _entries.Values.Where(e => !Terminal(e.View.State)).ToArray();
            if (_disposed || active.Length >= 12 || active.Where(e => e.View.Direction == direction).Sum(e => e.View.Size) + size > 2 * _limit)
                return null;
            foreach (var id in _entries.Values.Where(e => Terminal(e.View.State)).OrderByDescending(e => e.View.Created).Skip(11).Select(e => e.View.Id).ToArray())
                _entries.Remove(id);
            var view = new PhoneTransfer(Guid.NewGuid(), name, size, 0, direction, state, DateTimeOffset.UtcNow);
            var entry = new Entry(view);
            _entries.Add(view.Id, entry);
            return entry;
        }
    }

    private void Finish(Entry item, TransferState state)
    {
        lock (_gate)
        {
            item.View = item.View with { State = state };
            item.Stop.Dispose();
            item.Source?.Dispose();
            item.Source = null;
            Delete(item.Staging);
            item.Staging = null;
        }
    }

    private static bool Terminal(TransferState state) => state is TransferState.Cancelled or TransferState.Failed or TransferState.Complete;
    private static bool FileError(Exception ex) => ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    private static void Delete(string? path)
    {
        if (path is null) return;
        try { File.Delete(path); }
        catch (Exception ex) when (FileError(ex)) { }
    }

    public static void CleanInterrupted(string staging)
    {
        try
        {
            if (!Directory.Exists(staging) || !RegularPath(staging, directory: true)) return;
            foreach (var file in Directory.EnumerateFiles(staging, "*.part"))
                if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out _) && RegularPath(file, directory: false))
                    Delete(file);
        }
        catch (Exception ex) when (FileError(ex)) { }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            Revoke();
        }
    }
}
