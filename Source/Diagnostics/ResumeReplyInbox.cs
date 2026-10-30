using System;
using System.Linq;

namespace RefinedStorageControl.Diagnostics
{
    public enum ResumeReplyObservation { Ignored, Accepted, Duplicate, Conflict }

    // One pending recovery response on one client session. No provider or inventory authority.
    public sealed class ResumeReplyInbox
    {
        public Guid Token { get; }
        public Guid World { get; }
        public Guid Epoch { get; }
        public long Id { get; }
        private byte[] _payload;
        private bool _taken;
        public bool Held { get; private set; }
        public bool HasObservation => _payload != null || _taken || Held;
        public ResumeReplyInbox(Guid token, Guid world, Guid epoch, long id)
        {
            if (token == Guid.Empty || world == Guid.Empty || epoch == Guid.Empty || id <= 0)
                throw new ArgumentException("Invalid recovery response identity.");
            Token = token; World = world; Epoch = epoch; Id = id;
        }
        public ResumeReplyObservation Observe(Guid token, Guid world, Guid epoch, long id, byte[] payload)
        {
            if (token != Token || world != World || epoch != Epoch || id != Id || _taken || Held)
                return ResumeReplyObservation.Ignored;
            if (payload == null || payload.Length > 16384 || (_payload != null && !_payload.SequenceEqual(payload)))
            {
                Held = true; _payload = null; return ResumeReplyObservation.Conflict;
            }
            if (_payload != null) return ResumeReplyObservation.Duplicate;
            _payload = payload.ToArray(); return ResumeReplyObservation.Accepted;
        }
        public bool TryTake(bool playerAvailable, Guid currentWorld, out byte[] payload)
        {
            payload = null;
            if (!playerAvailable || currentWorld != World || _taken || Held || _payload == null) return false;
            // Mark consumed before returning to the caller's evidence/conservation/application checks.
            _taken = true; payload = _payload; _payload = null; return true;
        }
    }
}
