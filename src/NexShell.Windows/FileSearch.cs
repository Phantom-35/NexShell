using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using NexShell.Core;

namespace NexShell.Windows;

public sealed record FoundFile(string Path, bool Folder, DateTime Changed)
{
    public string Name => System.IO.Path.GetFileName(Path);
}

/// <summary>
/// Asks the search index of Windows for file names. The question stays on this PC and nothing of it is stored or logged.
/// NexShell reads no folders itself, so only what the user lets Windows index can be found.
/// </summary>
public static class FileSearch
{
    private const int Asked = 600;

    /// <summary>The best matches, or null when Windows does not answer.</summary>
    public static FoundFile[]? Find(string text, int count)
    {
        if (Statement(text) is not { } statement) return [];
        object? connection = null, answer = null;
        try
        {
            connection = Activator.CreateInstance(Type.GetTypeFromProgID("ADODB.Connection", throwOnError: true)!)!;
            dynamic index = connection;
            index.CommandTimeout = 4;
            index.Open("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';");
            answer = index.Execute(statement);
            dynamic rows = answer!;
            if (rows.EOF) return [];
            var cells = (object?[,])rows.GetRows();
            var found = new List<FoundFile>();
            for (int row = cells.GetLowerBound(1); row <= cells.GetUpperBound(1); row++)
                if (Local(cells[0, row] as string) is { } path && Shown(path))
                    found.Add(new(path, cells[1, row] as string == "Directory", cells[2, row] as DateTime? ?? default));
            return Rank(found, text, count);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or TypeLoadException or UnauthorizedAccessException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            return null;
        }
        finally
        {
            if (answer is not null) Marshal.ReleaseComObject(answer);
            if (connection is not null) Marshal.ReleaseComObject(connection);
        }
    }

    /// <summary>Only letters and digits reach the query, so nothing typed can change its meaning.</summary>
    public static string? Statement(string text)
    {
        var plain = new StringBuilder();
        foreach (char letter in text) plain.Append(char.IsLetterOrDigit(letter) ? letter : ' ');
        var words = plain.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || words.Sum(word => word.Length) < 2) return null;
        string terms = string.Join(" AND ", words.Take(8).Select(word => $"\"{word}*\""));
        return $"SELECT TOP {Asked} System.ItemUrl, System.ItemType, System.DateModified FROM SystemIndex " +
            $"WHERE SCOPE='file:' AND CONTAINS(System.ItemNameDisplay, '{terms}') ORDER BY System.DateModified DESC";
    }

    public static FoundFile[] Rank(IEnumerable<FoundFile> found, string text, int count) =>
        found.DistinctBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(file => Math.Max(LauncherModel.SearchScore(file.Name, text), LauncherModel.SearchScore(System.IO.Path.GetFileNameWithoutExtension(file.Path), text)))
            .ThenByDescending(file => file.Changed).Take(count).ToArray();

    private static string? Local(string? address) => address is not null && address.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
        ? address[5..].Replace('/', '\\') : null;

    /// <summary>Shortcuts repeat the apps, and folders of tools hold thousands of names nobody looks for.</summary>
    public static bool Shown(string path) => !path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) &&
        !path.Split('\\').Any(part => part.StartsWith('.') || Noise.Contains(part));

    private static readonly HashSet<string> Noise = new(["node_modules", "obj", "bin", "Start Menu"], StringComparer.OrdinalIgnoreCase);

    public static bool Open(string path)
    {
        try
        {
            using var started = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException) { return false; }
    }

    public static bool Reveal(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return false;
        try
        {
            using var started = Process.Start(new ProcessStartInfo(LocalProgram.Explorer, $"/select,\"{path}\"") { UseShellExecute = false });
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException) { return false; }
    }
}
