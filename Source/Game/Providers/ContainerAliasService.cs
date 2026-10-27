using System;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    internal static class ContainerAliasService
    {
        public static string Label(ContainerProvider container, PlatformUserIdentifierAbs user)
        {
            if (!container.CanAccess(user)) return "Container " + container.Position;
            var entry = AliasFile.Store.Find(container.SortKey, container.Te.blockValue.Block.GetBlockName());
            return (string.IsNullOrEmpty(entry?.Label) ? "Container" : entry.Label) + " " + container.Position;
        }

        public static DeviceInspection Build(EntityPlayer player, PlatformUserIdentifierAbs user, Vector3i interfacePos,
            int index, int action, string name, string expected)
        {
            var view = new DeviceInspection { Title = "Container alias" };
            var manager = GameManager.Instance; var world = manager.World;
            if (!ConnectionManager.Instance.IsServer || world == null || user == null || player == null
                || Vector3.Distance(player.position, interfacePos.ToVector3() + Vector3.one * .5f) > 8
                || world.GetChunkFromWorldPos(interfacePos) == null
                || !RscBlocks.TryGetRole(world.GetBlock(interfacePos).Block, out var role, out _) || role != NodeKind.Interface)
            { view.Status = "Interface unavailable or out of reach."; return view; }
            var containers = TransferService.ContainersAround(world, interfacePos);
            view.AliasCount = containers.Count;
            if (index < 0 || index >= containers.Count)
            { view.Status = "No attached container at this selection. Refresh or select another."; return view; }
            var container = containers[index];
            bool access = container.CanAccess(user);
            var profile = manager.persistentPlayers?.GetPlayerData(user);
            view.CanRename = ConnectionMode.Ready && access && !container.InUse && profile != null
                && world.CanPlaceBlockAt(container.Position, profile);
            string block = world.GetBlock(container.Position).Block.GetBlockName();
            var entry = access ? AliasFile.Store.Find(container.SortKey, block) : null;
            if (view.CanRename) entry = AliasFile.Store.Ensure(container.SortKey, block);
            if (action != 0)
            {
                if (!view.CanRename) view.Message = "Requires native container access and build permission; close any native container window.";
                else if (!Guid.TryParse(expected, out var token) || entry.Token != token)
                    view.Message = "Container changed. Refresh before applying an alias.";
                else if (action == 2 || (action == 1 && DeviceNames.TryNormalize(name, out _)))
                {
                    AliasFile.Store.Rename(container.SortKey, block, token, action == 2 ? "" : name);
                    view.Message = action == 2 ? "Default container label restored." : "RSC alias saved; vanilla name unchanged.";
                }
                else view.Message = "Use 1-40 characters without control or markup characters.";
            }
            view.Label = access ? entry?.Label ?? "" : "";
            view.AliasToken = view.CanRename ? entry.Token.ToString("N") : "";
            view.Title = access ? Label(container, user) : "Container " + container.Position;
            view.Status = !access ? "Locked / permission denied. Alias hidden."
                : container.InUse ? "Container in use. Close its native window before editing."
                : "RSC display alias only. Storage contents and vanilla name are unchanged.";
            view.Details = "Attached container " + (index + 1) + " / " + containers.Count + "\nInterface " + interfacePos
                + "\n" + container.Position + "\nAliases grant no inventory access and clear on container removal.";
            return view;
        }
    }
}
