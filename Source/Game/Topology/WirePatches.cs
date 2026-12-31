using System;
using HarmonyLib;
using UnityEngine;

namespace RefinedStorageControl.Game.Topology
{
    // The wire tool checks CanHaveParent on the client before sending; on the
    // host (IsServer) the server is authoritative, so the policy applies here.

    [HarmonyPatch(typeof(TileEntityPowered), nameof(TileEntityPowered.CanHaveParent))]
    internal static class CanHaveParentPatch
    {
        private static bool Prefix(TileEntityPowered __instance, IPowered powered, ref bool __result)
        {
            if (!ConnectionManager.Instance.IsServer)
                return true;
            if (!(powered is TileEntityPowered parent))
                return true;
            var eval = RscWirePolicy.Evaluate(__instance.ToWorldPos(), parent.ToWorldPos(), out _);
            if (eval.allowed)
                return true;
            RscLog.Warning("wire rejected: " + eval.reason
                + " (" + __instance.ToWorldPos() + " -> " + parent.ToWorldPos() + ")");
            WireRejectionTooltip.Remember(eval.tooltipKey);
            __result = false;
            return false;
        }
    }

    // The game would hang the second block from the first. RSC makes wires between its own blocks itself, so that
    // the order they were picked in does not matter (see WirePlan).
    [HarmonyPatch(typeof(TileEntityPowered), nameof(TileEntityPowered.SetParentWithWireTool))]
    internal static class SetParentWithWireToolPatch
    {
        private static bool Prefix(TileEntityPowered __instance, IPowered newParentTE)
        {
            if (!ConnectionManager.Instance.IsServer || !(newParentTE is TileEntityPowered first))
                return true;
            var eval = RscWirePolicy.Evaluate(__instance.ToWorldPos(), first.ToWorldPos(), out bool bothStorage);
            if (!bothStorage)
                return true;
            if (eval.allowed)
            {
                WireTopology.Join(first.ToWorldPos(), __instance.ToWorldPos());
                Audio.Manager.BroadcastPlay(__instance.ToWorldPos().ToVector3(), first.IsPowered ? "wire_live_connect" : "wire_dead_connect");
            }
            return false;
        }
    }

    // After CanHaveParent fails, the wire tool shows the stock "ttCantHaveParent"
    // text ("Power source cannot have a parent connection"), which hides why an
    // RSC wire was refused. Swap in our reason when it is shown the same frame.
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.ShowTooltip),
        new[] { typeof(EntityPlayerLocal), typeof(string), typeof(bool), typeof(bool), typeof(float) })]
    internal static class WireRejectionTooltip
    {
        private static string _pendingKey;
        private static int _frame = -1;

        public static void Remember(string tooltipKey)
        {
            _pendingKey = tooltipKey;
            _frame = Time.frameCount;
        }

        private static void Prefix(ref string _text)
        {
            if (_pendingKey == null)
                return;
            if (_frame == Time.frameCount && _text == Localization.Get("ttCantHaveParent"))
                _text = Localization.Get(_pendingKey);
            _pendingKey = null;
        }
    }

    // Remote clients send NetPackageWireActions; the vanilla handler applies
    // SetParent with no CanHaveParent check, so the policy must run here too.
    // Package fields tileEntityPosition (child) and wireChildren[0] (new parent)
    // are public.
    [HarmonyPatch(typeof(NetPackageWireActions), "ProcessPackage")]
    internal static class WireActionsPackagePatch
    {
        private static bool Prefix(NetPackageWireActions __instance, World _world, GameManager _callbacks)
        {
            if (_world == null || !ConnectionManager.Instance.IsServer)
                return true;
            if (__instance.currentOperation != NetPackageWireActions.WireActions.SetParent)
                return true;
            if (__instance.wireChildren == null || __instance.wireChildren.Count == 0)
                return true;
            var eval = RscWirePolicy.Evaluate(__instance.tileEntityPosition, __instance.wireChildren[0], out bool bothStorage);
            if (eval.allowed)
            {
                if (bothStorage)
                    WireTopology.Join(__instance.wireChildren[0], __instance.tileEntityPosition);
                return !bothStorage;
            }
            RscLog.Warning("wire rejected (package): " + eval.reason
                + " (" + __instance.tileEntityPosition + " -> " + __instance.wireChildren[0] + ")");
            // Push authoritative wire state back so the client drops its
            // client-side prediction of the rejected link.
            if (_world.GetTileEntity(__instance.tileEntityPosition) is TileEntityPowered child)
            {
                child.SetModified();
                child.SendWireData();
            }
            var sender = __instance.Sender;
            if (sender != null && _world.GetEntity(sender.entityId) is EntityPlayer player)
                GameManager.ShowTooltipMP(player, Localization.Get(eval.tooltipKey), "ui_denied");
            return false;
        }
    }

    // The game makes a wired block's tile entity only for the player who holds the wire tool. In the games of the other
    // players the block has none until its chunk is sent again, and they drop what the host sends about it: its wires,
    // its power and where a camera is aimed. The first such package makes the tile entity here.
    [HarmonyPatch(typeof(NetPackageTileEntity), nameof(NetPackageTileEntity.ProcessPackage))]
    internal static class TileEntityPackagePatch
    {
        private static void Prefix(NetPackageTileEntity __instance, World _world)
        {
            if (_world != null && _world.IsRemote() && _world.GetBlock(__instance.teWorldPos).type == __instance.teBlockId)
                WireTopology.EnsureTile(__instance.teWorldPos);
        }
    }

    // NET-02: wires between storage blocks are violet, so they cannot be taken for normal power (yellow), electric
    // fences (blue) or trip wires (magenta). The flow in them stops while the network has no power. Whether it does
    // is read from the source block's powered flag, which NetworkPower keeps and the game sends to every player.
    // The game sets colours inside DrawWires, so the postfix must push them to the material itself. Pooled wires
    // keep their colour when they are reused, so every other wire is forced back to the game's black.
    [HarmonyPatch(typeof(TileEntityPowered), nameof(TileEntityPowered.DrawWires))]
    internal static class DrawWiresPatch
    {
        private static readonly Color StorageWire = new Color(0.24f, 0.08f, 0.55f);
        private static readonly Color StorageFlow = new Color(0.62f, 0.28f, 1f);
        private static readonly Color VanillaWire = Color.black;
        private static readonly Color VanillaFlow = Color.yellow;

        private static void Postfix(TileEntityPowered __instance)
        {
            try
            {
                var world = GameManager.Instance.World;
                if (world == null || __instance.currentWireNodes.Count == 0)
                    return;
                var selfPos = __instance.ToWorldPos();
                bool storageSource = IsStorage(world, selfPos);
                bool shown = PulseShowing(__instance, world, selfPos);
                foreach (var node in __instance.currentWireNodes)
                {
                    if (!(node is FastWireNode wire))
                        continue;
                    if (storageSource && EndsAtStorage(__instance, world, wire.GetEndPosition()))
                        // The game turns the flow of every wire on when a player takes out the wire tool. A flow
                        // in the colour of the wire itself stands still, even then.
                        Apply(wire, StorageWire, __instance.IsPowered ? StorageFlow : StorageWire, shown);
                    else if (wire.wireColor != VanillaWire)
                        Apply(wire, VanillaWire, wire.pulseColor == StorageFlow || wire.pulseColor == StorageWire
                            ? VanillaFlow : wire.pulseColor, shown);
                }
            }
            catch (Exception e)
            {
                RscLog.Error("DrawWires colour patch failed: " + e);
            }
        }

        private static void Apply(FastWireNode wire, Color wireColor, Color pulseColor, bool pulse)
        {
            wire.SetWireColor(wireColor);
            wire.SetPulseColor(pulseColor);
            wire.TogglePulse(pulse);
        }

        // Mirrors the flag DrawWires passes to TogglePulse.
        private static bool PulseShowing(TileEntityPowered te, World world, Vector3i selfPos)
        {
            if (!WireManager.Instance.ShowPulse)
                return false;
            return te.wireDataList.Count == 0
                || world.CanPlaceBlockAt(selfPos, world.gameManager.GetPersistentLocalPlayer());
        }

        private static bool EndsAtStorage(TileEntityPowered te, World world, Vector3 end)
        {
            foreach (var childPos in te.wireDataList)
            {
                if ((childPos.ToVector3() - end).sqrMagnitude < 0.01f)
                    return IsStorage(world, childPos);
            }
            return false;
        }

        private static bool IsStorage(World world, Vector3i pos) => RscBlocks.TryGetRole(world.GetBlock(pos).Block, out _, out _);
    }
}
