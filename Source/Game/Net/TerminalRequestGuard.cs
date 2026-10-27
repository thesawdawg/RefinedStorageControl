using System;
using System.Runtime.CompilerServices;
using RefinedStorageControl.Routing;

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

        public static bool TryBegin(ClientInfo sender, Guid epoch, long id)
        {
            if (sender?.InternalId == null) return false;
            return _connections.GetValue(sender, _ => new TransferRequestSequence()).TryAccept(epoch, id);
        }

        public static void Reset() => _connections = new ConditionalWeakTable<ClientInfo, TransferRequestSequence>();
    }
}
