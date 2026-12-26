using System.Text;

namespace NexShell.Core;

/// <summary>
/// Finished program pictures in one local file, so Start never waits for Windows to draw them again. An entry only counts
/// while its stamp still describes the source. A damaged or missing file means an empty cache, never an error.
/// </summary>
public sealed class IconCache(string file, int maxEntries = 600, long maxBytes = 32 * 1024 * 1024)
{
    private const int Magic = 0x4E584943, Format = 1, MaxPicture = 512 * 1024;
    private sealed record Entry(string Stamp, long Offset, int Length, byte[]? Fresh) { public bool Used { get; set; } }

    private readonly Lock _gate = new();
    private Dictionary<string, Entry>? _entries;
    private bool _changed;

    public bool Has(string key, string stamp) { lock (_gate) return Entries().TryGetValue(key, out var entry) && entry.Stamp == stamp; }

    /// <param name="stamp">Null accepts whatever was kept last, for the first moments before Windows has reported its programs.</param>
    public byte[]? Read(string key, string? stamp)
    {
        lock (_gate)
        {
            if (!Entries().TryGetValue(key, out var entry) || stamp is not null && entry.Stamp != stamp) return null;
            entry.Used = true;
            if (entry.Fresh is not null) return entry.Fresh;
            try
            {
                using var stream = File.OpenRead(file);
                return Load(stream, entry);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }
    }

    public void Write(string key, string stamp, byte[] picture)
    {
        if (key.Length > 1200 || stamp.Length > 1200 || picture.Length is 0 or > MaxPicture) return;
        lock (_gate)
        {
            Entries()[key] = new(stamp, 0, picture.Length, picture) { Used = true };
            _changed = true;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _entries = [];
            _changed = false;
            try { File.Delete(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>Writes new pictures. Beyond the limits those go first that nobody asked for since the start.</summary>
    public void Save()
    {
        lock (_gate)
        {
            if (!_changed || _entries is null) return;
            string temporary = file + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                var kept = new List<KeyValuePair<string, Entry>>();
                long bytes = 0;
                foreach (var pair in _entries.OrderByDescending(pair => pair.Value.Used))
                {
                    if (kept.Count >= maxEntries || (bytes += pair.Value.Length) > maxBytes) break;
                    kept.Add(pair);
                }
                using (var source = File.Exists(file) ? File.OpenRead(file) : null)
                using (var writer = new BinaryWriter(File.Create(temporary), Encoding.UTF8))
                {
                    writer.Write(Magic);
                    writer.Write(Format);
                    foreach (var (key, entry) in kept)
                    {
                        if ((entry.Fresh ?? (source is null ? null : Load(source, entry))) is not { } picture) continue;
                        writer.Write(key);
                        writer.Write(entry.Stamp);
                        writer.Write(picture.Length);
                        writer.Write(picture);
                    }
                }
                File.Move(temporary, file, overwrite: true);
                var used = _entries.Where(pair => pair.Value.Used).Select(pair => pair.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
                _entries = Index();
                foreach (var (key, entry) in _entries) entry.Used = used.Contains(key);
                _changed = false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                try { File.Delete(temporary); } catch (Exception inner) when (inner is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    private Dictionary<string, Entry> Entries() => _entries ??= Index();

    // Only the positions stay in memory, the pictures are read when they are needed.
    private Dictionary<string, Entry> Index()
    {
        var entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var stream = File.OpenRead(file);
            using var reader = new BinaryReader(stream, Encoding.UTF8);
            if (stream.Length > maxBytes * 2 || reader.ReadInt32() != Magic || reader.ReadInt32() != Format) return entries;
            while (stream.Position < stream.Length)
            {
                string key = reader.ReadString(), stamp = reader.ReadString();
                int length = reader.ReadInt32();
                if (length is <= 0 or > MaxPicture || stream.Position + length > stream.Length) break;
                entries[key] = new(stamp, stream.Position, length, null);
                stream.Position += length;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException) { }
        return entries;
    }

    private static byte[]? Load(FileStream stream, Entry entry)
    {
        if (entry.Offset + entry.Length > stream.Length) return null;
        var picture = new byte[entry.Length];
        stream.Position = entry.Offset;
        stream.ReadExactly(picture);
        return picture;
    }
}
