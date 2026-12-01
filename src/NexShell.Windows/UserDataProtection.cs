
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace NexShell.Windows;

public static class UserDataProtection
{
    private const int NoPrompt = 1;
    private static readonly byte[] Zeros = new byte[4096];

    public static byte[] Protect(byte[] bytes) => Transform(bytes, encrypt: true);
    public static byte[] Unprotect(byte[] bytes) => Transform(bytes, encrypt: false);

    private static byte[] Transform(byte[] bytes, bool encrypt)
    {
        var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        DataBlob output = default;
        try
        {
            var input = new DataBlob { Size = bytes.Length, Pointer = pinned.AddrOfPinnedObject() };
            bool success = encrypt
                ? CryptProtectData(ref input, 0, 0, 0, 0, NoPrompt, out output)
                : CryptUnprotectData(ref input, 0, 0, 0, 0, NoPrompt, out output);
            if (!success || output.Size is < 1 or > 24 * 1024 * 1024)
                throw new CryptographicException(Marshal.GetLastPInvokeError());
            var result = new byte[output.Size];
            Marshal.Copy(output.Pointer, result, 0, output.Size);
            return result;
        }
        finally
        {
            if (output.Pointer != 0)
            {
                if (!encrypt && output.Size is > 0 and <= 24 * 1024 * 1024)
                    for (int offset = 0; offset < output.Size; offset += Zeros.Length)
                        Marshal.Copy(Zeros, 0, output.Pointer + offset, Math.Min(Zeros.Length, output.Size - offset));
                _ = LocalFree(output.Pointer);
            }
            pinned.Free();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob { public int Size; public nint Pointer; }

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptProtectData(ref DataBlob input, nint description, nint entropy, nint reserved,
        nint prompt, int flags, out DataBlob output);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptUnprotectData(ref DataBlob input, nint descriptionOutput, nint entropy, nint reserved,
        nint prompt, int flags, out DataBlob output);

    [DllImport("kernel32.dll")]
    private static extern nint LocalFree(nint memory);
}
