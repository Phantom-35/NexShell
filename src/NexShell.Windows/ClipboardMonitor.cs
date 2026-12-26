
using System.Runtime.InteropServices;
using System.Text;
using NexShell.Core;

namespace NexShell.Windows;

// The caller supplies and owns a message-only HWND on the dispatcher.
public sealed class ClipboardMonitor(nint window) : IDisposable
{
    public const int ChangedMessage = 0x031D;
    private const uint UnicodeText = 13;
    private const uint Dib = 8;
    private const uint Moveable = 2;
    private readonly uint _exclude = RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing");
    private readonly uint _history = RegisterClipboardFormatW("CanIncludeInClipboardHistory");
    private readonly uint _cloud = RegisterClipboardFormatW("CanUploadToCloudClipboard");
    private readonly uint _own = RegisterClipboardFormatW("NexShell.OwnClipboard");
    private volatile uint _seen = GetClipboardSequenceNumber();
    private bool _registered;

    public bool Start() => _registered || (_registered = AddClipboardFormatListener(window));

    // false means the clipboard was busy. The dispatcher can retry this specific event.
    // Runs on a pool thread: a program may deliver its content late, and a hanging one would freeze every surface.
    public bool Read(ProductivitySettings options, out ClipboardItem? item)
    {
        item = null;
        uint sequence = GetClipboardSequenceNumber();
        if (sequence == _seen)
            return true;
        if (!OpenClipboard(0))
            return false;
        try
        {
            // Use the sequence after obtaining the clipboard lock to bind it to the actual payload.
            _seen = GetClipboardSequenceNumber();
            if (_exclude == 0 || _history == 0 || _cloud == 0 || _own == 0
                || IsClipboardFormatAvailable(_own) || IsClipboardFormatAvailable(_exclude)
                || Restricts(_history) || Restricts(_cloud))
                return true;

            var now = DateTimeOffset.UtcNow;
            if (options.ClipboardImages && ReadDib(options.ClipboardImageMiB * 1024 * 1024) is { } pixels)
                item = new(Guid.NewGuid(), now, false, null, pixels);
            else if (options.ClipboardText && ReadText() is { Length: > 0 } text)
                item = new(Guid.NewGuid(), now, false, text, null);
            // Delayed rendering can itself advance the sequence.
            _seen = GetClipboardSequenceNumber();
            return true;
        }
        finally { _ = CloseClipboard(); }
    }

    public bool Copy(string? text, byte[]? pixels)
    {
        if (_own == 0 || _exclude == 0 || (text is null) == (pixels is null) || !OpenClipboard(window))
            return false;
        try
        {
            var data = text is not null ? Encoding.Unicode.GetBytes(text + "\0") : pixels!;
            if (!EmptyClipboard() || !Write(_exclude, [0]) || !Write(_own, [1]))
                return false;
            return Write(text is null ? Dib : UnicodeText, data);
        }
        finally
        {
            _seen = GetClipboardSequenceNumber();
            _ = CloseClipboard();
        }
    }

    private static bool Restricts(uint format)
    {
        if (!IsClipboardFormatAvailable(format))
            return false;
        // A malformed privacy marker is treated as a request to exclude the item.
        return ReadBytes(format, sizeof(int)) is not { } marker || BitConverter.ToInt32(marker) != 1;
    }

    private static string? ReadText()
    {
        if (!IsClipboardFormatAvailable(UnicodeText))
            return null;
        nint handle = GetClipboardData(UnicodeText);
        var capacity = GlobalSize(handle);
        if (capacity < 2)
            return null;
        int chars = (int)Math.Min(capacity / 2, ClipboardHistory.MaxText + 1);
        nint memory = GlobalLock(handle);
        if (memory == 0)
            return null;
        try
        {
            for (int i = 0; i < chars; i++)
                if (Marshal.ReadInt16(memory, 2 * i) == 0)
                    return Marshal.PtrToStringUni(memory, i);
            return null;
        }
        finally { _ = GlobalUnlock(handle); }
    }

    private static byte[]? ReadDib(int maximum)
    {
        if (!IsClipboardFormatAvailable(Dib))
            return null;
        nint handle = GetClipboardData(Dib);
        var capacity = GlobalSize(handle);
        if (capacity < 40)
            return null;
        nint memory = GlobalLock(handle);
        if (memory == 0)
            return null;
        try
        {
            var header = new byte[40];
            Marshal.Copy(memory, header, 0, header.Length);
            int length = ClipboardHistory.DibLength(header, maximum);
            if (length == 0 || (nuint)length > capacity)
                return null;
            var bytes = new byte[length];
            Marshal.Copy(memory, bytes, 0, length);
            return bytes;
        }
        finally { _ = GlobalUnlock(handle); }
    }

    private static byte[]? ReadBytes(uint format, int length)
    {
        nint handle = GetClipboardData(format);
        if (GlobalSize(handle) < (nuint)length)
            return null;
        nint memory = GlobalLock(handle);
        if (memory == 0)
            return null;
        try
        {
            var bytes = new byte[length];
            Marshal.Copy(memory, bytes, 0, length);
            return bytes;
        }
        finally { _ = GlobalUnlock(handle); }
    }

    private static bool Write(uint format, byte[] data)
    {
        nint memory = GlobalAlloc(Moveable, (nuint)data.Length);
        if (memory == 0)
            return false;
        bool transferred = false;
        try
        {
            nint pointer = GlobalLock(memory);
            if (pointer == 0)
                return false;
            try { Marshal.Copy(data, 0, pointer, data.Length); }
            finally { _ = GlobalUnlock(memory); }
            transferred = SetClipboardData(format, memory) != 0;
            return transferred;
        }
        finally { if (!transferred) _ = GlobalFree(memory); }
    }

    public void Dispose()
    {
        if (_registered)
            _ = RemoveClipboardFormatListener(window);
        _registered = false;
    }

    [DllImport("user32.dll")] private static extern bool AddClipboardFormatListener(nint window);
    [DllImport("user32.dll")] private static extern bool RemoveClipboardFormatListener(nint window);
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] private static extern bool OpenClipboard(nint window);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern bool EmptyClipboard();
    [DllImport("user32.dll")] private static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll")] private static extern nint GetClipboardData(uint format);
    [DllImport("user32.dll")] private static extern nint SetClipboardData(uint format, nint memory);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint RegisterClipboardFormatW(string format);
    [DllImport("kernel32.dll")] private static extern nuint GlobalSize(nint memory);
    [DllImport("kernel32.dll")] private static extern nint GlobalAlloc(uint flags, nuint bytes);
    [DllImport("kernel32.dll")] private static extern nint GlobalFree(nint memory);
    [DllImport("kernel32.dll")] private static extern nint GlobalLock(nint memory);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(nint memory);
}
