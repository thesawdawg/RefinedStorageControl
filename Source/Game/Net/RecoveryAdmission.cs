using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RefinedStorageControl.Diagnostics;

namespace RefinedStorageControl.Game.Net
{
    internal static class RecoveryAdmission
    {
        private static ConditionalWeakTable<ClientInfo, JoinBackpackProof> _joins = new ConditionalWeakTable<ClientInfo, JoinBackpackProof>();
        public static void Capture(ClientInfo sender, PlayerDataFile admitted)
        {
            if (sender == null || !ConnectionManager.Instance.IsServer) return;
            try { _joins.GetValue(sender, _ => new JoinBackpackProof(admitted?.bagData?.ToArray())); }
            catch (Exception e)
            {
                _joins.GetValue(sender, _ => new JoinBackpackProof(null));
                RscLog.Warning("Recovery admission snapshot unavailable; no grant for this connection: " + e.Message);
            }
        }
        public static bool Matches(ClientInfo sender, byte[] digest) => sender != null
            && _joins.TryGetValue(sender, out var proof) && proof.Matches(digest);
        public static void Reset() => _joins = new ConditionalWeakTable<ClientInfo, JoinBackpackProof>();
    }
    [HarmonyPatch(typeof(ConnectionManager), nameof(ConnectionManager.SetClientEntityId))]
    internal static class RecoveryAdmissionPatch
    {
        private static void Postfix(ClientInfo _cInfo, PlayerDataFile _pdf) => RecoveryAdmission.Capture(_cInfo, _pdf);
    }
}
