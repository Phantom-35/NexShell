using System.Buffers.Binary;
using System.Security.Cryptography;

namespace NexShell.Phone;

/// <summary>
/// Seals every message between the phone and this PC with the key from the QR code (ChaCha20-Poly1305, RFC 8439).
/// A message is a random 8 byte name followed by frames. A frame is a 4 byte length whose top bit marks the last one,
/// the sealed bytes and a 16 byte tag. Name and frame number form the nonce. The tag also covers the direction and,
/// for an answer, the name of its request.
/// </summary>
internal static class PhoneSeal
{
    public const int Frame = 65536, Tag = 16, Name = 8;
    public const byte ToComputer = 1, ToPhone = 2;
    private const uint Last = 0x80000000;

    public static void Nonce(Span<byte> nonce, ReadOnlySpan<byte> name, uint number)
    {
        name.CopyTo(nonce);
        BinaryPrimitives.WriteUInt32LittleEndian(nonce[Name..], number);
    }

    public static void Bound(Span<byte> bound, uint length, byte direction, ReadOnlySpan<byte> request)
    {
        bound.Clear();
        BinaryPrimitives.WriteUInt32LittleEndian(bound, length);
        bound[4] = direction;
        request.CopyTo(bound[5..]);
    }

    /// <summary>One whole message of a single frame, as the trackpad sends it. Null if it was not sealed for this use.</summary>
    public static byte[]? Open(ChaCha20Poly1305 cipher, ReadOnlySpan<byte> message, byte direction, ReadOnlySpan<byte> request)
    {
        int size = message.Length - Name - 4 - Tag;
        if (size < 0 || BinaryPrimitives.ReadUInt32LittleEndian(message[Name..]) != ((uint)size | Last)) return null;
        Span<byte> nonce = stackalloc byte[12], bound = stackalloc byte[13];
        Nonce(nonce, message[..Name], 0);
        Bound(bound, (uint)size | Last, direction, request);
        var open = new byte[size];
        try { cipher.Decrypt(nonce, message.Slice(Name + 4, size), message[^Tag..], open, bound); }
        catch (CryptographicException) { return null; }
        return open;
    }

    public static byte[] Close(ChaCha20Poly1305 cipher, ReadOnlySpan<byte> open, byte direction, ReadOnlySpan<byte> request)
    {
        var message = new byte[Name + 4 + open.Length + Tag];
        RandomNumberGenerator.Fill(message.AsSpan(0, Name));
        BinaryPrimitives.WriteUInt32LittleEndian(message.AsSpan(Name), (uint)open.Length | Last);
        Span<byte> nonce = stackalloc byte[12], bound = stackalloc byte[13];
        Nonce(nonce, message.AsSpan(0, Name), 0);
        Bound(bound, (uint)open.Length | Last, direction, request);
        cipher.Encrypt(nonce, open, message.AsSpan(Name + 4, open.Length), message.AsSpan(Name + 4 + open.Length), bound);
        return message;
    }

    public sealed class Reader(Stream source, byte[] key, byte direction, byte[]? request = null) : ReadOnlyStream
    {
        private readonly ChaCha20Poly1305 _cipher = new(key);
        private readonly byte[] _name = new byte[Name];
        private readonly byte[] _sealed = new byte[Frame + Tag];
        private readonly byte[] _open = new byte[Frame];
        private uint _number;
        private int _at, _length;
        private bool _last;
        private long _left;

        /// <summary>Opens the first frame. Throws a <see cref="CryptographicException"/> for a foreign key.</summary>
        public async Task<(ulong Name, byte[] Head)> Begin(CancellationToken token)
        {
            await source.ReadExactlyAsync(_name, token);
            await Next(token);
            _at = _length;
            return (BinaryPrimitives.ReadUInt64LittleEndian(_name), _open[.._length]);
        }

        public byte[] MessageName => _name;
        /// <summary>The body may not exceed what the first frame announced.</summary>
        public void Expect(long size) => _left = size;

        private async Task Next(CancellationToken token)
        {
            var prefix = new byte[4];
            await source.ReadExactlyAsync(prefix, token);
            uint length = BinaryPrimitives.ReadUInt32LittleEndian(prefix);
            int size = (int)(length & ~Last);
            if ((length & ~Last) > Frame) throw new IOException("Frame is too large.");
            await source.ReadExactlyAsync(_sealed.AsMemory(0, size + Tag), token);
            Open(length, size);
            _last = (length & Last) != 0;
            (_at, _length) = (0, size);
        }

        private void Open(uint length, int size)
        {
            Span<byte> nonce = stackalloc byte[12], bound = stackalloc byte[13];
            Nonce(nonce, _name, _number++);
            Bound(bound, length, direction, request);
            _cipher.Decrypt(nonce, _sealed.AsSpan(0, size), _sealed.AsSpan(size, Tag), _open.AsSpan(0, size), bound);
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        {
            if (buffer.Length == 0) return 0;
            while (_at == _length)
            {
                if (_last) return 0;
                try { await Next(token); }
                catch (CryptographicException ex) { throw new IOException("The message was changed.", ex); }
                if ((_left -= _length) < 0) throw new IOException("More data than announced.");
            }
            int count = Math.Min(buffer.Length, _length - _at);
            _open.AsMemory(_at, count).CopyTo(buffer);
            _at += count;
            return count;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _cipher.Dispose();
            base.Dispose(disposing);
        }
    }

    public sealed class Writer(byte[] key, byte direction, byte[]? request, Func<Task<(Stream Target, byte[] Head)>> begin) : WriteOnlyStream
    {
        private readonly ChaCha20Poly1305 _cipher = new(key);
        private readonly byte[] _name = RandomNumberGenerator.GetBytes(Name);
        private readonly byte[] _open = new byte[Frame];
        private Stream? _target;
        private uint _number;
        private int _length;

        private async Task Start(CancellationToken token)
        {
            if (_target is not null) return;
            (_target, var head) = await begin();
            await _target.WriteAsync(_name, token);
            await _target.WriteAsync(Close(head, false), token);
        }

        private byte[] Close(ReadOnlySpan<byte> open, bool last)
        {
            uint length = (uint)open.Length | (last ? Last : 0);
            var frame = new byte[4 + open.Length + Tag];
            Span<byte> nonce = stackalloc byte[12], bound = stackalloc byte[13];
            BinaryPrimitives.WriteUInt32LittleEndian(frame, length);
            Nonce(nonce, _name, _number++);
            Bound(bound, length, direction, request);
            _cipher.Encrypt(nonce, open, frame.AsSpan(4, open.Length), frame.AsSpan(4 + open.Length), bound);
            return frame;
        }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> data, CancellationToken token = default)
        {
            while (data.Length > 0)
            {
                if (_length == Frame)
                {
                    await Start(token);
                    await _target!.WriteAsync(Close(_open, false), token);
                    _length = 0;
                }
                int count = Math.Min(data.Length, Frame - _length);
                data[..count].CopyTo(_open.AsMemory(_length));
                _length += count;
                data = data[count..];
            }
        }

        public async Task Finish(CancellationToken token)
        {
            await Start(token);
            await _target!.WriteAsync(Close(_open.AsSpan(0, _length), true), token);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _cipher.Dispose();
            base.Dispose(disposing);
        }
    }

    internal abstract class ReadOnlyStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken token) => ReadAsync(buffer.AsMemory(offset, count), token).AsTask();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    internal abstract class WriteOnlyStream : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override Task FlushAsync(CancellationToken token) => Task.CompletedTask;
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken token) => WriteAsync(buffer.AsMemory(offset, count), token).AsTask();
    }
}
