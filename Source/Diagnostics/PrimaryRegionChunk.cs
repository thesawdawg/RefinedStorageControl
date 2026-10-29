using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using RefinedStorageControl.Core;

namespace RefinedStorageControl.Diagnostics
{
    // Reads only the inspected v1 sector container / v47 chunk envelope. No world or tile-entity loads.
    public sealed class PrimaryRegionChunk
    {
        public const int DecodedLimit = 4 * 1024 * 1024;
        private readonly byte[] _hash;
        private PrimaryRegionChunk(int x, int z, byte[] hash) { X = x; Z = z; _hash = hash; }
        public int X { get; }
        public int Z { get; }
        public byte[] Hash => (byte[])_hash.Clone();
        public static bool TryProvider(string identity, out int chunkX, out int chunkZ)
        {
            chunkX = chunkZ = 0;
            const string prefix = "container:";
            if (identity == null || !identity.StartsWith(prefix, StringComparison.Ordinal)
                || !long.TryParse(identity.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out long key)
                || key < 0 || key >= (1L << 50) || identity != prefix + key.ToString(CultureInfo.InvariantCulture)) return false;
            PositionKey.Unpack(key, out int x, out _, out int z); chunkX = x >> 4; chunkZ = z >> 4; return true;
        }
        public static string FileName(int x, int z) => "r." + (x >> 5).ToString(CultureInfo.InvariantCulture)
            + "." + (z >> 5).ToString(CultureInfo.InvariantCulture) + ".7rg";
        // Preserve the inspected native negative-coordinate permutation, rather than assuming a bit mask.
        public static int LocationIndex(int x, int z) => 4 * (Local(x) + 32 * Local(z));
        private static int Local(int v) => v % 32 + (v < 0 ? 31 : 0);
        public static PrimaryRegionChunk Read(Stream primary, int x, int z, Action<Stream> inspect = null)
        {
            if (primary == null || !primary.CanRead || !primary.CanSeek || primary.Length < 12288
                || primary.Length > 128L * 1024 * 1024) throw new InvalidDataException("Unsupported primary region length.");
            primary.Position = 0; var r = new BinaryReader(primary, System.Text.Encoding.UTF8, true);
            if (r.ReadByte() != '7' || r.ReadByte() != 'r' || r.ReadByte() != 'g' || r.ReadByte() != 1)
                throw new InvalidDataException("Unsupported primary region version.");
            primary.Position = 4096; byte[] locations = Exact(r, 4096);
            int index = LocationIndex(x, z), sector = locations[index] | (locations[index + 1] << 8), sectors = locations[index + 3];
            if (locations[index + 2] != 0 || sector < 3 || sector > short.MaxValue || sectors == 0
                || (long)(sector + sectors) * 4096 > primary.Length) throw new InvalidDataException("Missing or invalid primary chunk location.");
            for (int i = 0; i < locations.Length; i += 4)
            {
                if (i == index || locations[i + 3] == 0) continue;
                int other = locations[i] | (locations[i + 1] << 8), length = locations[i + 3];
                if (other < sector + sectors && sector < other + length) throw new InvalidDataException("Overlapping primary chunk sectors.");
            }
            primary.Position = (long)sector * 4096; int bytes = r.ReadInt32();
            if (bytes < 8 || bytes > sectors * 4096 - 16) throw new InvalidDataException("Invalid primary chunk payload length.");
            primary.Position += 12; var payload = Exact(r, bytes);
            using (var input = new MemoryStream(payload))
            {
                var header = new BinaryReader(input);
                if (header.ReadByte() != 't' || header.ReadByte() != 't' || header.ReadByte() != 'c' || header.ReadByte() != 0 || header.ReadUInt32() != 47)
                    throw new InvalidDataException("Unsupported primary chunk version.");
                using (var inflate = new DeflateStream(input, CompressionMode.Decompress, true))
                using (var decoded = new MemoryStream())
                {
                    var buffer = new byte[8192]; int count;
                    while ((count = inflate.Read(buffer, 0, buffer.Length)) != 0)
                    {
                        if (decoded.Length + count > DecodedLimit) throw new InvalidDataException("Primary chunk exceeds decoded limit.");
                        decoded.Write(buffer, 0, count);
                    }
                    if (decoded.Length < 20) throw new InvalidDataException("Truncated primary chunk coordinates.");
                    decoded.Position = 0; var body = new BinaryReader(decoded);
                    int savedX = body.ReadInt32(), savedY = body.ReadInt32(), savedZ = body.ReadInt32(); body.ReadUInt64();
                    if (savedX != x || savedY != 0 || savedZ != z) throw new InvalidDataException("Primary chunk coordinates mismatch.");
                    decoded.Position = 0; inspect?.Invoke(decoded);
                }
            }
            using (var sha = SHA256.Create()) return new PrimaryRegionChunk(x, z, sha.ComputeHash(payload));
        }
        private static byte[] Exact(BinaryReader r, int count)
        { var b = r.ReadBytes(count); if (b.Length != count) throw new EndOfStreamException(); return b; }
    }
}
