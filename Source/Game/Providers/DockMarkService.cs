using System.Linq;
using System.Runtime.CompilerServices;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Logistics;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>
    /// Tells every player's game which docks to mark on its map. The host decides, so nobody learns where a dock
    /// is that they may not use, and names are right even for docks in unloaded areas.
    /// </summary>
    internal static class DockMarkService
    {
        // Per connection, so a player who rejoins gets the list again.
        private static ConditionalWeakTable<ClientInfo, byte[]> _sent = new ConditionalWeakTable<ClientInfo, byte[]>();

        /// <summary>Forgets what was sent.</summary>
        public static void Reset() => _sent = new ConditionalWeakTable<ClientInfo, byte[]>();

        /// <summary>Sends each player their list if it has changed. Runs with the dock step on the host.</summary>
        /// <param name="store">The world's docks.</param>
        public static void Step(LogisticsStore store)
        {
            if (!GameManager.IsDedicatedServer)
                UI.DockWaypoints.Accept(store.MarksFor(Platform.PlatformManager.InternalLocalUserIdentifier?.CombinedString));
            foreach (var client in ConnectionManager.Instance.Clients.List)
            {
                if (client.InternalId == null || client.disconnecting || !(GameManager.Instance.World.GetEntity(client.entityId) is EntityPlayer))
                    continue;
                byte[] body = DockMarks.Encode(store.MarksFor(client.InternalId.CombinedString));
                if (_sent.TryGetValue(client, out var last) && last.SequenceEqual(body))
                    continue;
                _sent.Remove(client);
                _sent.Add(client, body);
                client.SendPackage(NetPackageManager.GetPackage<NetPackageRscDockMarks>().Setup(body));
            }
        }
    }
}
