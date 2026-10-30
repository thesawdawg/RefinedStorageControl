using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Diagnostics
{
    // Restart envelope: complete provider footprint or a proven zero-mutation refusal. Native physical proof is supplied separately.
    public sealed class TerminalReplyEnvelope
    {
        public Guid Runtime { get; }
        public ProviderMutationEvidence Providers { get; }
        private readonly byte[] _reply;
        public byte[] Reply => _reply.ToArray();
        public TerminalReplyEnvelope(Guid runtime, ProviderMutationEvidence providers, byte[] reply)
        {
            if (runtime == Guid.Empty || providers == null || !providers.Complete || reply == null || reply.Length == 0 || reply.Length > 12000
                || providers.Changes.Any(c => !DigitalProviderFingerprint.TryIdentity(c.Identity, out _, out _, out _) && !PrimaryRegionChunk.TryProvider(c.Identity, out _, out _)))
                throw new ArgumentException("Only complete known terminal footprints can enter this outbox.");
            Runtime = runtime; Providers = providers; _reply = reply.ToArray();
        }
        public bool Matches(DiskStore store, bool restart, Func<ProviderMutationEvidence.Change, bool> physical = null)
        {
            if (store == null || (restart ? store.RuntimeId == Runtime : store.RuntimeId != Runtime)) return false;
            return Providers.Changes.All(c => DigitalProviderFingerprint.TryIdentity(c.Identity, out var id, out _, out _)
                ? DigitalProviderFingerprint.Matches(store, c) && (!restart || store.CustodyVersion(id) == 0)
                : physical != null && physical(c));
        }
        public byte[] Encode()
        {
            using (var s = new MemoryStream())
            {
                var w = new BinaryWriter(s); w.Write(1); w.Write(Runtime.ToByteArray()); w.Write(_reply.Length); w.Write(_reply); Providers.Write(w); w.Flush();
                if (s.Length > 16384) throw new InvalidDataException("Terminal delivery envelope too large.");
                return s.ToArray();
            }
        }
        public static TerminalReplyEnvelope Read(byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                if (r.ReadInt32() != 1) throw new InvalidDataException("Unknown terminal delivery envelope.");
                var runtime = new Guid(r.ReadBytes(16)); int count = r.ReadInt32();
                if (count < 1 || count > 12000) throw new InvalidDataException("Invalid terminal reply length.");
                var reply = r.ReadBytes(count); if (reply.Length != count) throw new EndOfStreamException();
                var providers = ProviderMutationEvidence.Read(r);
                if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing terminal envelope.");
                return new TerminalReplyEnvelope(runtime, providers, reply);
            }
        }
    }
}
