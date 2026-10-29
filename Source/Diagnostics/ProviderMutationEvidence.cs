using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RefinedStorageControl.Diagnostics
{
    // Observed live contents only. This codec cannot authorize delivery or prove native persistence.
    public sealed class ProviderMutationEvidence
    {
        public const int MaxProviders = 16;
        public const int SnapshotLimit = 128 * 1024;
        private const int Magic = 0x31504D52; // RMP1
        public sealed class Change
        {
            private readonly byte[] _before, _after;
            public Change(string identity, byte[] before, byte[] after)
            {
                if (string.IsNullOrEmpty(identity) || identity.Length > 160 || before?.Length != 32 || after?.Length != 32)
                    throw new ArgumentException("Invalid provider change.");
                Identity = identity; _before = (byte[])before.Clone(); _after = (byte[])after.Clone();
            }
            public string Identity { get; }
            public byte[] Before => (byte[])_before.Clone();
            public byte[] After => (byte[])_after.Clone();
        }
        private readonly Change[] _changes;
        public ProviderMutationEvidence(int touched, IEnumerable<Change> changes)
        {
            if (touched < 0 || changes == null) throw new ArgumentException("Invalid provider evidence.");
            _changes = changes.Take(MaxProviders + 1).ToArray();
            if (_changes.Length > MaxProviders || _changes.Length > touched || _changes.Any(c => c == null)
                || _changes.Select(c => c.Identity).Distinct(StringComparer.Ordinal).Count() != _changes.Length)
                throw new ArgumentException("Invalid provider evidence entries.");
            Touched = touched;
        }
        public int Touched { get; }
        public Change[] Changes => (Change[])_changes.Clone();
        public bool Complete => Touched == _changes.Length;
        public string Describe() => "Live provider fingerprints: " + _changes.Length + "/" + Touched
            + (Complete ? " captured." : " captured; evidence incomplete.")
            + " Native provider saves are unproven; terminal restart delivery remains unavailable.";
        public void Write(BinaryWriter writer)
        {
            writer.Write(Magic); writer.Write(Touched); writer.Write(_changes.Length);
            foreach (var c in _changes) { writer.Write(c.Identity); writer.Write(c.Before); writer.Write(c.After); }
        }
        public static ProviderMutationEvidence Read(BinaryReader reader)
        {
            if (reader.ReadInt32() != Magic) throw new InvalidDataException("Unknown provider evidence version.");
            int touched = reader.ReadInt32(), count = reader.ReadInt32();
            if (touched < 0 || count < 0 || count > MaxProviders || count > touched) throw new InvalidDataException("Invalid provider evidence counts.");
            var changes = new List<Change>();
            try
            {
                for (int i = 0; i < count; i++)
                {
                    string identity = reader.ReadString(); var before = reader.ReadBytes(32); var after = reader.ReadBytes(32);
                    if (before.Length != 32 || after.Length != 32) throw new EndOfStreamException("Truncated provider hashes.");
                    changes.Add(new Change(identity, before, after));
                }
                return new ProviderMutationEvidence(touched, changes);
            }
            catch (ArgumentException e) { throw new InvalidDataException("Invalid provider evidence.", e); }
        }
        public static ProviderMutationEvidence FromOutcome(RecoveryRecord row)
        {
            if (row == null || !row.Outcome || (row.Operation != "Store" && row.Operation != "Take")) return null;
            using (var r = new BinaryReader(new MemoryStream(row.Evidence)))
            {
                if (r.ReadInt32() != 1) throw new InvalidDataException();
                for (int i = 0; i < 5; i++) r.ReadInt32();
                int keyLength = r.ReadInt32();
                if (keyLength < 0 || keyLength > r.BaseStream.Length - r.BaseStream.Position) throw new InvalidDataException();
                r.BaseStream.Position += keyLength; r.ReadString();
                if (r.BaseStream.Position == r.BaseStream.Length) return null;
                var evidence = Read(r);
                if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException();
                return evidence;
            }
        }
        public static string DescribeOutcome(RecoveryRecord row)
        {
            if (row == null || !row.Outcome || (row.Operation != "Store" && row.Operation != "Take")) return "";
            try { return FromOutcome(row)?.Describe() ?? "No provider fingerprints retained for this outcome."; }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException || e is FormatException)
            { return "Provider evidence unreadable; no persistence or delivery authority inferred."; }
        }
    }
}
