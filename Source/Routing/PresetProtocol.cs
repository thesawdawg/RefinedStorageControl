using System;
using System.IO;
using System.Linq;
using System.Text;

namespace RefinedStorageControl.Routing
{
    public enum PresetAction { Query, Copy, Save, Replace, Rename, Delete, PastePreview, PresetPreview, OverflowPreview, Apply, Discard }
    public sealed class PresetRequest
    {
        public PresetAction Action;
        public Guid Preset, Preview;
        public long Revision;
        public string Name = "";
        public int Page;
        public byte[] Encode() => PresetWire.Encode(w => {
            Validate(); w.Write((byte)Action); w.Write(Preset.ToByteArray()); w.Write(Revision); w.Write(Preview.ToByteArray()); w.Write(Name); w.Write(Page);
        });
        public static PresetRequest Read(byte[] bytes)
        {
            var q = new PresetRequest(); PresetWire.Decode(bytes, r => {
                q.Action = (PresetAction)r.ReadByte(); q.Preset = new Guid(PresetWire.Bytes(r, 16)); q.Revision = r.ReadInt64();
                q.Preview = new Guid(PresetWire.Bytes(r, 16)); q.Name = PresetWire.Text(r, 160); q.Page = r.ReadInt32(); q.Validate();
            }); return q;
        }
        private void Validate()
        {
            if (!Enum.IsDefined(typeof(PresetAction), Action) || Name == null || Name.Length > 40 || Revision < 0 || Page < 0 || Page >= RoutingRule.MaxNames
                || (Action == PresetAction.Replace || Action == PresetAction.Rename || Action == PresetAction.Delete || Action == PresetAction.PresetPreview)
                    && (Preset == Guid.Empty || Revision < 1)
                || Action == PresetAction.Apply && Preview == Guid.Empty) throw new InvalidDataException("Invalid preset request.");
        }
    }
    public sealed class PresetSummary
    {
        public Guid Id; public long Revision; public string Name; public int Priority, Names; public FilterMode Mode;
    }
    public sealed class PresetPage
    {
        public int Priority = 50, Total;
        public FilterMode Mode;
        public string[] Names = Array.Empty<string>();
        public static PresetPage From(RoutingRule rule, int start) => new PresetPage {
            Priority = rule.Priority, Mode = rule.Mode, Total = rule.Names.Count, Names = rule.Names.Skip(start).Take(PresetView.PageSize).ToArray() };
        internal void Write(BinaryWriter w) { w.Write(Priority); w.Write((int)Mode); w.Write(Total); w.Write(Names.Length); foreach (var n in Names) w.Write(n); }
        internal static PresetPage Read(BinaryReader r)
        {
            var p = new PresetPage { Priority = r.ReadInt32(), Mode = (FilterMode)r.ReadInt32(), Total = r.ReadInt32() };
            p.Names = new string[PresetWire.Count(r, PresetView.PageSize)];
            for (int i = 0; i < p.Names.Length; i++) p.Names[i] = PresetWire.Text(r, 1024); return p;
        }
        internal void Validate(int start)
        {
            if (Total < 0 || Total > RoutingRule.MaxNames || Names == null || Names.Length != Math.Min(PresetView.PageSize, Math.Max(0, Total - start)))
                throw new InvalidDataException("Invalid preset page.");
            var canonical = new RoutingRule(Priority, Mode, Names);
            if (!canonical.Names.SequenceEqual(Names)) throw new InvalidDataException("Unsorted preset page.");
        }
    }
    public sealed class PresetView
    {
        public const int PageSize = 12;
        public Guid Selected, Preview;
        public bool Clipboard, CanApply, Consumed, Stale, Available;
        public string Message = "";
        public int Page;
        public PresetSummary[] Presets = Array.Empty<PresetSummary>();
        public PresetPage Before = new PresetPage(), After = new PresetPage();
        public byte[] Encode() => PresetWire.Encode(w => {
            Validate(); w.Write(Selected.ToByteArray()); w.Write(Preview.ToByteArray()); w.Write(Clipboard); w.Write(CanApply); w.Write(Consumed); w.Write(Stale); w.Write(Available);
            w.Write(Message); w.Write(Page); w.Write(Presets.Length);
            foreach (var p in Presets) { w.Write(p.Id.ToByteArray()); w.Write(p.Revision); w.Write(p.Name); w.Write(p.Priority); w.Write((int)p.Mode); w.Write(p.Names); }
            Before.Write(w); After.Write(w);
        });
        public static PresetView Read(byte[] bytes)
        {
            var v = new PresetView(); PresetWire.Decode(bytes, r => {
                v.Selected = new Guid(PresetWire.Bytes(r, 16)); v.Preview = new Guid(PresetWire.Bytes(r, 16)); v.Clipboard = PresetWire.Bool(r);
                v.CanApply = PresetWire.Bool(r); v.Consumed = PresetWire.Bool(r); v.Stale = PresetWire.Bool(r); v.Available = PresetWire.Bool(r); v.Message = PresetWire.Text(r, 1024);
                v.Page = r.ReadInt32(); v.Presets = new PresetSummary[PresetWire.Count(r, RoutingPresetStore.MaxPerPlayer)];
                for (int i = 0; i < v.Presets.Length; i++) v.Presets[i] = new PresetSummary { Id = new Guid(PresetWire.Bytes(r, 16)), Revision = r.ReadInt64(),
                    Name = PresetWire.Text(r, 160), Priority = r.ReadInt32(), Mode = (FilterMode)r.ReadInt32(), Names = r.ReadInt32() };
                v.Before = PresetPage.Read(r); v.After = PresetPage.Read(r); v.Validate();
            }); return v;
        }
        private void Validate()
        {
            if (Message == null || Message.Length > 256 || Page < 0 || Page >= RoutingRule.MaxNames || Presets == null || Presets.Length > RoutingPresetStore.MaxPerPlayer
                || Presets.Any(p => p == null || p.Id == Guid.Empty || p.Revision < 1 || p.Names < 0 || p.Names > RoutingRule.MaxNames
                    || !View.DeviceNames.TryNormalize(p.Name, out var n) || n != p.Name || !Enum.IsDefined(typeof(FilterMode), p.Mode)
                    || p.Priority < 0 || p.Priority > 100) || Presets.Select(p => p.Id).Distinct().Count() != Presets.Length
                || Selected != Guid.Empty && !Presets.Any(p => p.Id == Selected) || CanApply && (!Available || Preview == Guid.Empty || Consumed || Stale)
                || Preview == Guid.Empty && (Consumed || Stale)) throw new InvalidDataException("Invalid preset view.");
            if (Before == null || After == null) throw new InvalidDataException("Missing preset pages.");
            Before.Validate(Page); After.Validate(Page);
        }
    }
    public static class PresetWire
    {
        public const int MaxBytes = 60 * 1024;
        public static byte[] Encode(Action<BinaryWriter> write)
        {
            using (var m = new MemoryStream()) { var w = new BinaryWriter(m); write(w); w.Flush();
                if (m.Length > MaxBytes) throw new InvalidDataException("Oversized preset message."); return m.ToArray(); }
        }
        public static void Decode(byte[] bytes, Action<BinaryReader> read)
        {
            if (bytes == null || bytes.Length > MaxBytes) throw new InvalidDataException("Oversized preset message.");
            using (var r = new BinaryReader(new MemoryStream(bytes))) { read(r); if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing preset message data."); }
        }
        public static byte[] Bytes(BinaryReader r, int n)
        { var b = r.ReadBytes(n); if (b.Length != n) throw new EndOfStreamException(); return b; }
        public static int Count(BinaryReader r, int max)
        { int n = r.ReadInt32(); if (n < 0 || n > max) throw new InvalidDataException("Invalid preset count."); return n; }
        public static bool Bool(BinaryReader r)
        { byte b = r.ReadByte(); if (b > 1) throw new InvalidDataException("Invalid preset flag."); return b == 1; }
        public static string Text(BinaryReader r, int max)
        {
            uint n = 0;
            for (int i = 0; i < 5; i++) { byte b = r.ReadByte(); if (i == 4 && b > 7) throw new InvalidDataException("Invalid text length.");
                n |= (uint)(b & 127) << (7 * i); if ((b & 128) == 0) { if (n > max) throw new InvalidDataException("Oversized text."); return new UTF8Encoding(false, true).GetString(Bytes(r, (int)n)); } }
            throw new InvalidDataException("Invalid text length.");
        }
    }
}
