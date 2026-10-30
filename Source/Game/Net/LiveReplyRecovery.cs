using System;
using System.Runtime.CompilerServices;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Game.Persistence;

namespace RefinedStorageControl.Game.Net
{
    internal static class LiveReplyRecovery
    {
        private sealed class ConnectionToken { public readonly Guid Value = Guid.NewGuid(); }
        private static ConditionalWeakTable<ClientInfo, ConnectionToken> _connections = new ConditionalWeakTable<ClientInfo, ConnectionToken>();
        private static LiveReplyCache _replies = new LiveReplyCache();
        private static Guid Token(ClientInfo sender) => _connections.GetValue(sender, _ => new ConnectionToken()).Value;
        public static void Remember(ClientInfo sender, Guid epoch, long id, string operation, NetPackageRscGive reply)
        {
            if (sender?.InternalId == null) return;
            try { var payload = reply.RecoveryPayload(); TerminalOutboxFile.Stage(sender, epoch, id, operation, payload);
                _replies.Remember(sender.InternalId.CombinedString, epoch, id, operation, Token(sender), payload); }
            catch (Exception e) { RscLog.Warning("Terminal reply is not eligible for live reconnect recovery: " + e.Message); }
        }
        public static void Remember(ClientInfo sender, Guid epoch, long id, string operation, NetPackageRscCabinetState reply)
        {
            if (sender?.InternalId == null) return;
            try
            {
                var payload = reply.RecoveryPayload(DiskFile.Store);
                CabinetOutboxFile.Stage(sender, epoch, id, operation, payload);
                _replies.Remember(sender.InternalId.CombinedString, epoch, id, operation, Token(sender), payload);
            }
            catch (Exception e) { RscLog.Warning("Cabinet reply is not eligible for live reconnect recovery: " + e.Message); }
        }
        public static byte[] Claim(ClientInfo sender, Guid world, Guid epoch, long id, string operation, byte[] sourceDigest)
        {
            if (!TransferRecoveryFile.Ready || world != TransferRecoveryFile.WorldId || sender?.InternalId == null
                || !RecoveryAdmission.Matches(sender, sourceDigest)) return null;
            string user = sender.InternalId.CombinedString;
            var cached = _replies.Find(user, epoch);
            if (cached == null || cached.Claimed || cached.Id != id || cached.Operation != operation)
                return operation == "Store" || operation == "Take" ? TerminalOutboxFile.ClaimSaved(user, epoch, id, operation)
                    : CabinetOutboxFile.ClaimSaved(sender, world, epoch, id, operation);
            if (cached.Operation == "CabinetInsert" || cached.Operation == "CabinetRemove")
            {
                // Validate current disk state without re-running the cabinet action or exposing its view.
                if (!CabinetOutboxFile.Ready) return null;
                try
                {
                    var reply = new NetPackageRscCabinetState(); reply.ReadRecoveryPayload(cached.Payload);
                    if (!reply.CanRecoverDisk(DiskFile.Store)) return null;
                }
                catch (Exception e) { RscLog.Warning("Cabinet recovery payload/state unavailable: " + e.Message); return null; }
            }
            bool oldActive = false;
            foreach (var client in ConnectionManager.Instance.Clients.List)
                if (_connections.TryGetValue(client, out var token) && token.Value == cached.Connection) { oldActive = true; break; }
            if (!_replies.TryClaim(user, epoch, id, operation, Token(sender), oldActive, TransferRecoveryFile.Cursor(user, epoch), out var payload)) return null;
            // A staged cabinet reply must not become eligible again from a saved outbox after host restart.
            if (CabinetDeliveryOutbox.Supports(operation) && !CabinetOutboxFile.ClaimLive(sender, epoch, id, operation)) return null;
            if ((operation == "Store" || operation == "Take") && !TerminalOutboxFile.ClaimLive(user, epoch, id, operation)) return null;
            RscLog.Out("Issued one live " + operation + " reply recovery grant " + epoch.ToString("N") + "/" + id
                + "; original mutation was not repeated. Saved cabinet grants use separate persisted-state checks.");
            return payload;
        }
        public static void Reset()
        { _replies = new LiveReplyCache(); _connections = new ConditionalWeakTable<ClientInfo, ConnectionToken>(); }
    }
}
