using System;
using System.Linq;

namespace RefinedStorageControl.Diagnostics
{
    // Immutable first-admission state. Never refresh this from subsequent client saves:
    // doing so could turn a restored upload moved elsewhere into a matching "empty" bag.
    public sealed class JoinBackpackProof
    {
        private readonly byte[] _digest;
        public JoinBackpackProof(byte[] admittedBag)
        { if (admittedBag != null && admittedBag.Length > 0) _digest = PlayerSaveCheckpoint.Digest(admittedBag); }
        public bool Matches(byte[] sourceDigest) => _digest != null && sourceDigest != null && sourceDigest.Length == 32 && _digest.SequenceEqual(sourceDigest);
    }
}
