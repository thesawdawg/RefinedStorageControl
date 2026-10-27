using System;
using System.Runtime.CompilerServices;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Storage;
using RefinedStorageControl.Game.Persistence;

namespace RefinedStorageControl.Game.Net
{
    internal static class TerminalRequestGuard
    {
        // Shared by terminal and cabinet mutations. ClientInfo is a transport
        // connection, not a persistent player id. A
        // reconnect gets its own sequence; old connections retain their tombstone
        // while referenced, without an ever-growing per-player request cache.
        private static ConditionalWeakTable<ClientInfo, TransferRequestSequence> _connections =
            new ConditionalWeakTable<ClientInfo, TransferRequestSequence>();

        public static bool TryBegin(ClientInfo sender, Guid epoch, long id, string operation, Vector3i pos, int count, ItemKey? key, string detail)
        {
            if (sender?.InternalId == null) return false;
            if (!_connections.GetValue(sender, _ => new TransferRequestSequence()).TryAccept(epoch, id)) return false;
            bool accepted = TransferRecoveryFile.Begin(sender, epoch, id, operation, pos, count, key, detail);
            if (!accepted)
                sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscRecoveryState>()
                    .Setup(TransferRecoveryFile.CanAccept, TransferRecoveryFile.WorldId,
                        TransferRecoveryFile.AvailabilityError ?? "Recovery record already exists or its prior outcome is uncertain; no request was replayed."));
            return accepted;
        }

        public static void Reset() => _connections = new ConditionalWeakTable<ClientInfo, TransferRequestSequence>();
    }
}
