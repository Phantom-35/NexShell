using System.Runtime.InteropServices;
using System.Text;
using NexShell.Core;

namespace NexShell.Windows;

/// <summary>Reads both Start menus, the user's own and the common one. AppsFolder reports the same entries without their folders.</summary>
public static class StartShortcuts
{
    private const int MaxPath = 1024;
    private static readonly EnumerationOptions Search = new() { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0, MaxRecursionDepth = 8 };

    /// <summary>Reads on a thread of its own while the catalog is being listed. Shortcuts need a single-threaded apartment.</summary>
    public static Task<List<StartLink>> ReadAsync()
    {
        var result = new TaskCompletionSource<List<StartLink>>();
        var thread = new Thread(() =>
        {
            // Without folders the programs are still all there.
            try { result.SetResult(Read()); }
            catch (Exception ex) when (ex is COMException or IOException or ArgumentException) { result.SetResult([]); }
            catch (Exception ex) { result.SetException(ex); }
        }) { IsBackground = true, Name = "NexShell Start menu" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return result.Task;
    }

    private static List<StartLink> Read()
    {
        var links = new List<StartLink>();
        foreach (var place in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
        {
            string root = Environment.GetFolderPath(place);
            if (root.Length == 0 || !Directory.Exists(root)) continue;
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var file in new DirectoryInfo(root).EnumerateFiles("*", Search))
                {
                    string kind = file.Extension.ToLowerInvariant();
                    if (kind is not (".lnk" or ".url" or ".appref-ms")) continue;
                    string relative = Path.GetRelativePath(root, file.FullName);
                    int end = relative.IndexOf(Path.DirectorySeparatorChar);
                    string folder = end < 0 ? "" : relative[..end];
                    if (folder.Length > 0 && !names.ContainsKey(folder)) names[folder] = DisplayName(Path.Combine(root, folder)) ?? folder;
                    string name = Path.GetFileNameWithoutExtension(file.Name);
                    string label = folder.Length == 0 ? "" : names[folder], stamp = Stamp(file);
                    if (kind == ".url") links.Add(new(folder, label, name, null, Address(file.FullName), null, stamp));
                    else if (kind == ".lnk" && Shortcut(file.FullName) is var (id, target, arguments)) links.Add(new(folder, label, name, id, target, arguments, stamp));
                    else links.Add(new(folder, label, name, null, null, null, stamp));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return links;
    }

    public static string Stamp(FileInfo file)
    {
        try { return file.Exists ? $"{file.Length:x}.{file.LastWriteTimeUtc.Ticks:x}" : ""; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return ""; }
    }

    private static string? Address(string file)
    {
        try
        {
            return File.ReadLines(file).Take(40).FirstOrDefault(line => line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))?[4..].Trim();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private static (string? Id, string? Target, string? Arguments)? Shortcut(string file)
    {
        object? link = null;
        try
        {
            link = new ShellLink();
            ((IPersistFile)link).Load(file, 0);
            var text = new StringBuilder(MaxPath);
            // Raw paths keep variables and never touch a disk that sleeps or is missing.
            string? target = ((IShellLinkW)link).GetPath(text, MaxPath, 0, 0) == 0 && text.Length > 0 ? Environment.ExpandEnvironmentVariables(text.ToString()) : null;
            var arguments = new StringBuilder(4096);
            _ = ((IShellLinkW)link).GetArguments(arguments, arguments.Capacity);
            string? id = null;
            var key = new PropertyKey(new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), 5);
            if (((IPropertyStore)link).GetValue(in key, out var value) == 0)
            {
                // VT_LPWSTR
                if (value.Type == 31) id = Marshal.PtrToStringUni(value.Pointer);
                _ = PropVariantClear(ref value);
            }
            return (string.IsNullOrEmpty(id) ? null : id, target, arguments.ToString());
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException or InvalidCastException) { return null; }
        finally { if (link is not null) Marshal.ReleaseComObject(link); }
    }

    // Windows translates the names of its own folders.
    private static string? DisplayName(string folder)
    {
        var info = new FileInfoResult();
        const uint displayName = 0x200;
        return SHGetFileInfo(folder, 0, ref info, Marshal.SizeOf<FileInfoResult>(), displayName) != 0 && info.DisplayName.Length > 0 ? info.DisplayName : null;
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] private class ShellLink;

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        [PreserveSig] int GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int length, nint found, uint flags);
        [PreserveSig] int GetIDList(out nint list);
        [PreserveSig] int SetIDList(nint list);
        [PreserveSig] int GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int length);
        [PreserveSig] int SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        [PreserveSig] int GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder folder, int length);
        [PreserveSig] int SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
        [PreserveSig] int GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int length);
    }

    [ComImport, Guid("0000010B-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPersistFile
    {
        void GetClassID(out Guid id);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string file, uint mode);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(in PropertyKey key, out PropVariant value);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private readonly struct PropertyKey(Guid format, uint id) { public readonly Guid Format = format; public readonly uint Id = id; }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant { [FieldOffset(0)] public ushort Type; [FieldOffset(8)] public nint Pointer; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileInfoResult
    {
        public nint Icon;
        public int Index;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetFileInfoW")]
    private static extern nint SHGetFileInfo(string path, uint attributes, ref FileInfoResult info, int size, uint flags);
    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PropVariant value);
}
