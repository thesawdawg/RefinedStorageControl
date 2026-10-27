using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RefinedStorageControl.View
{
    public sealed class ContainerAliases
    {
        public sealed class Entry
        {
            public Guid Token { get; }
            public string BlockName { get; }
            public string Label { get; private set; }
            internal Entry(Guid token, string blockName, string label)
            { Token = token; BlockName = blockName; Label = DeviceNames.ValidateStored(label); }
            internal void Rename(string label) => Label = DeviceNames.ValidateStored(label);
        }
        private readonly Dictionary<long, Entry> _entries = new Dictionary<long, Entry>();
        public bool Dirty { get; set; }
        public Entry Find(long key, string blockName)
        {
            if (!_entries.TryGetValue(key, out var entry)) return null;
            if (entry.BlockName == blockName) return entry;
            Remove(key); return null;
        }
        public Entry Ensure(long key, string blockName)
        {
            var entry = Find(key, blockName);
            if (entry != null) return entry;
            entry = new Entry(Guid.NewGuid(), blockName, "");
            _entries.Add(key, entry); Dirty = true; return entry;
        }
        public bool Rename(long key, string blockName, Guid expected, string label)
        {
            var entry = Find(key, blockName);
            if (entry == null || entry.Token != expected) return false;
            entry.Rename(label); Dirty = true; return true;
        }
        public void Remove(long key) { if (_entries.Remove(key)) Dirty = true; }
        public void Write(BinaryWriter w)
        {
            w.Write(0x41435352); w.Write(1); w.Write(_entries.Count); // RSCA v1
            foreach (var entry in _entries.OrderBy(e => e.Key))
            { w.Write(entry.Key); w.Write(entry.Value.Token.ToByteArray()); w.Write(entry.Value.BlockName); w.Write(entry.Value.Label); }
        }
        public static ContainerAliases Read(BinaryReader r)
        {
            try
            {
                if (r.ReadInt32() != 0x41435352 || r.ReadInt32() != 1) throw new InvalidDataException("Invalid alias file version.");
                int count = r.ReadInt32();
                if (count < 0 || count > 1 << 20) throw new InvalidDataException("Invalid alias count.");
                var store = new ContainerAliases();
                for (int i = 0; i < count; i++)
                {
                    long key = r.ReadInt64(); var bytes = r.ReadBytes(16);
                    if (bytes.Length != 16) throw new InvalidDataException("Truncated alias token.");
                    var token = new Guid(bytes); string block = r.ReadString(), label = r.ReadString();
                    if (token == Guid.Empty || string.IsNullOrEmpty(block) || store._entries.ContainsKey(key))
                        throw new InvalidDataException("Invalid or duplicate alias entry.");
                    store._entries.Add(key, new Entry(token, block, label));
                }
                return store;
            }
            catch (EndOfStreamException e) { throw new InvalidDataException("Truncated alias file.", e); }
            catch (ArgumentException e) { throw new InvalidDataException("Invalid alias label.", e); }
        }
    }
}
