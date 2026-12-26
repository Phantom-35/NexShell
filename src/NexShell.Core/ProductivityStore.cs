
using System.Security.Cryptography;
using System.Text.Json;

namespace NexShell.Core;

public enum DataLoadStatus { Ready, Unavailable }
public sealed record LoadedData<T>(T[] Items, DataLoadStatus Status);

public sealed class ProductivityStore<T>(string file, int maximumBytes, Func<T[], T[]> validate,
    Func<byte[], byte[]>? protect = null, Func<byte[], byte[]>? unprotect = null)
{
    private sealed record Document(int Version, T[] Items);

    public LoadedData<T> Read()
    {
        byte[]? bytes = null;
        byte[]? payload = null;
        try
        {
            CheckLocalContainer();
            using var stream = File.OpenRead(file);
            if (stream.Length is < 2 || stream.Length > maximumBytes)
                return new([], DataLoadStatus.Unavailable);
            bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            payload = unprotect is null ? bytes : unprotect(bytes);
            var document = JsonSerializer.Deserialize<Document>(payload);
            return document is { Version: 1, Items: { } items } ? new(validate(items), DataLoadStatus.Ready)
                : new([], DataLoadStatus.Unavailable);
        }
        catch (FileNotFoundException) { return new([], DataLoadStatus.Ready); }
        catch (DirectoryNotFoundException) { return new([], DataLoadStatus.Ready); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or CryptographicException)
        {
            return new([], DataLoadStatus.Unavailable);
        }
        finally
        {
            if (unprotect is not null && payload is not null)
                CryptographicOperations.ZeroMemory(payload);
        }
    }

    public void Write(T[] items)
    {
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(new Document(1, validate(items)));
        try
        {
            CheckLocalContainer();
            byte[] output = protect is null ? data : protect(data);
            if (output.Length > maximumBytes)
                throw new IOException("Productivity file exceeded its size limit.");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            string staging = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(output);
                    stream.Flush(flushToDisk: true);
                }
                File.Move(staging, file, overwrite: true);
            }
            finally { File.Delete(staging); }
        }
        finally
        {
            if (protect is not null) CryptographicOperations.ZeroMemory(data);
        }
    }

    /// <summary>Keeps an unreadable file under another name, so that the next write starts afresh.</summary>
    public bool SetAside()
    {
        try
        {
            CheckLocalContainer();
            File.Move(file, file + ".unreadable", overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    public void Delete()
    {
        CheckLocalContainer();
        var folder = Path.GetDirectoryName(file)!;
        if (!Directory.Exists(folder))
            return;
        File.Delete(file);
        // Only the staging names created by Write are eligible, including files left after an abrupt stop.
        foreach (var staging in Directory.EnumerateFiles(folder, Path.GetFileName(file) + ".*.tmp"))
        {
            var name = Path.GetFileName(staging);
            var stem = Path.GetFileName(file) + ".";
            if (name.StartsWith(stem, StringComparison.OrdinalIgnoreCase) && name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)
                && Guid.TryParseExact(name[stem.Length..^4], "N", out _))
                File.Delete(staging);
        }
    }

    private void CheckLocalContainer()
    {
        var folder = Path.GetDirectoryName(file)!;
        if (Directory.Exists(folder) && File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint)
            || File.Exists(file) && File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Productivity files require a regular local directory.");
    }
}
