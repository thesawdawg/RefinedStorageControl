using System;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    internal sealed class SupplyScope
    {
        internal Guid Controller;
        internal Vector3i ControllerPosition;
        internal TransferService.Network Network;
        internal object Terminal;
    }
    internal static class SupplyAccess
    {
        internal static SupplyScope Resolve(PlatformUserIdentifierAbs actor, EntityPlayer player, Vector3i pos, Guid world)
        {
            var native = GameManager.Instance?.World;
            if (!ConnectionManager.Instance.IsServer || native == null || actor == null || player == null || native.GetEntity(player.entityId) != player
                || world == Guid.Empty || DiskFile.Store?.WorldId != world || !(Vector3.Distance(player.position, pos.ToVector3() + Vector3.one * .5f) <= 8f)
                || native.GetBlock(pos).ischild || !RscBlocks.TryGetRole(native.GetBlock(pos).Block, out var role, out _) || role != NodeKind.Terminal)
                throw new InvalidOperationException("Supply board unavailable: terminal/player/world changed or out of reach.");
            if (!TransferService.TryResolveNetwork(pos, out var net, out string error)) throw new InvalidOperationException("Supply board unavailable; metadata retained. " + error);
            var cp = RscBlocks.FromNodeId(net.Controller);
            if (!BlockIdentity.Controllers.TryResolve(cp, out var id, out error)) throw new InvalidOperationException(error);
            return new SupplyScope { Controller = id, ControllerPosition = cp, Network = net,
                Terminal = ConduitTopology.Placement(pos) ?? throw new InvalidOperationException("The terminal is not loaded.") };
        }
        internal static string PlayerId(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException("Enter an exact known player name or ID.");
            var online = ConnectionManager.Instance.Clients.List.Where(c => c.InternalId != null
                && (c.InternalId.CombinedString == text || string.Equals(c.playerName, text, StringComparison.OrdinalIgnoreCase))).ToArray();
            if (online.Length == 1) return online[0].InternalId.CombinedString;
            if (online.Length > 1) throw new InvalidOperationException("Player name is ambiguous; use the exact player ID.");
            var players = GameManager.Instance.persistentPlayers?.Players;
            if (players != null)
            {
                var matches = players.Where(p => (p.Value?.PrimaryId?.CombinedString ?? p.Key?.CombinedString) == text
                    || string.Equals(p.Value?.PlayerName?.DisplayName, text, StringComparison.OrdinalIgnoreCase))
                    .Select(p => p.Value?.PrimaryId?.CombinedString ?? p.Key?.CombinedString).Where(p => p != null).Distinct().ToArray();
                if (matches.Length == 1) return matches[0];
            }
            throw new InvalidOperationException("Known player not uniquely resolved. Use an exact online name or known player ID.");
        }
        internal static string Name(string id)
        {
            var online = ConnectionManager.Instance.Clients.List.FirstOrDefault(c => c.InternalId?.CombinedString == id);
            return StockEditorService.Limit(online?.playerName ?? CabinetService.NameOf(id), 256);
        }
    }
}
