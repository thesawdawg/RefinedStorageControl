using System;
using System.IO;
using System.Security.Cryptography;

namespace RefinedStorageControl.Diagnostics
{
    public static class SnapshotDigest
    {
        // Stream serialized state into SHA256 without retaining a second complete disk store in memory.
        public static byte[] Compute(Action<BinaryWriter> serialize, long limit)
        {
            if (serialize == null || limit <= 0) throw new ArgumentException("Invalid snapshot digest request.");
            using (var hash = SHA256.Create())
            using (var crypto = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write))
            using (var capped = new CappedWriter(crypto, limit))
            using (var writer = new BinaryWriter(capped, System.Text.Encoding.UTF8, true))
            {
                serialize(writer); writer.Flush(); crypto.FlushFinalBlock(); return (byte[])hash.Hash.Clone();
            }
        }
        private sealed class CappedWriter : Stream
        {
            private readonly Stream _inner;
            private readonly long _limit;
            private long _length;
            public CappedWriter(Stream inner, long limit) { _inner = inner; _limit = limit; }
            public override void Write(byte[] buffer, int offset, int count)
            {
                if (count < 0 || _length > _limit - count) throw new IOException("Provider snapshot exceeds the recovery hashing limit.");
                _inner.Write(buffer, offset, count); _length += count;
            }
            public override void Flush() => _inner.Flush();
            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => _length;
            public override long Position { get => _length; set => throw new NotSupportedException(); }
            public override int Read(byte[] b, int o, int c) => throw new NotSupportedException();
            public override long Seek(long o, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
        }
    }
}
