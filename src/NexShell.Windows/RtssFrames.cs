using System.IO.MemoryMappedFiles;
using NexShell.Core;

namespace NexShell.Windows;

public static class RtssFrames
{
    public static RtssSample? Read(int pid)
    {
        if (pid <= 0) return null;
        try
        {
            using var map = MemoryMappedFile.OpenExisting("RTSSSharedMemoryV2", MemoryMappedFileRights.Read);
            using var view = map.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            return RtssData.Read(view.ReadUInt32, view.Capacity, (uint)pid, unchecked((uint)NativeWindows.ElapsedMilliseconds));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        { return null; }
    }
}
