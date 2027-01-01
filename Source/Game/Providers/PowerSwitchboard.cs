using System;
using System.Collections.Generic;
using System.Linq;
using Audio;
using HarmonyLib;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>
    /// Runs the Power Panels on the host. A panel reaches every block on the wires of the sources that the Power Alerters of its
    /// network touch. Sources, switches and lights have a switch of their own in the game. Everything else is held off: it gets no
    /// power, while the blocks behind it still do.
    /// </summary>
    internal static class PowerSwitchboard
    {
        private static readonly Vector3 Middle = Vector3.one * 0.5f;

        private static PanelBoard Board => PanelFile.Board;

        /// <summary>Whether a panel holds a block off. Only ever true on the host.</summary>
        public static bool IsHeldOff(PowerItem item) => Board.AnyOff && Board.IsOff(Key(item.Position));

        /// <summary>Every panel that is known, loaded or not.</summary>
        public static IEnumerable<Vector3i> Panels =>
            ServerTopology.Parts.Values.Where(p => p.Kind == NodeKind.PowerPanel).Select(p => RscBlocks.FromNodeId(p.Id));

        /// <summary>Runs one click of the window and returns its new content.</summary>
        /// <param name="player">Who asks; must stand near the panel.</param>
        /// <param name="user">The same player's account.</param>
        /// <param name="pos">The panel.</param>
        /// <param name="request">What to do.</param>
        public static PanelView Handle(EntityPlayer player, PlatformUserIdentifierAbs user, Vector3i pos, PanelRequest request)
        {
            var world = GameManager.Instance.World;
            if (player == null || user == null || Vector3.Distance(player.position, pos.ToVector3() + Middle) > DockEditorService.Reach
                || !RscBlocks.TryGetRole(world.GetBlock(pos).Block, out var role, out _) || role != NodeKind.PowerPanel)
                return new PanelView { Message = "Stand closer to the panel." };
            var profile = GameManager.Instance.GetPersistentPlayerList()?.GetPlayerData(user);
            if (profile == null || !world.CanPlaceBlockAt(pos, profile))
                return new PanelView { Message = "Only players who may build here can use this panel." };
            return Run(pos, request, device => world.CanPlaceBlockAt(device, profile));
        }

        /// <summary>Runs a request that was already allowed.</summary>
        /// <param name="pos">The panel.</param>
        /// <param name="request">What to do.</param>
        /// <param name="mayUse">Whether the player may build where a device stands.</param>
        public static PanelView Run(Vector3i pos, PanelRequest request, Func<Vector3i, bool> mayUse)
        {
            if (!TryNetwork(pos, out var members, out string message))
                return new PanelView { Message = message };
            PowerWatch.Read();
            try
            {
                message = Change(pos, members, request, mayUse);
                if (request.Action != PanelAction.Query)
                    PowerWatch.Read(); // the answer shows what the click did
            }
            catch (InvalidOperationException e)
            {
                message = e.Message;
            }
            return Build(pos, members, message);
        }

        private static string Change(Vector3i pos, Vector3i[] members, PanelRequest request, Func<Vector3i, bool> mayUse)
        {
            long panel = Key(pos);
            switch (request.Action)
            {
                case PanelAction.Query:
                    return "";
                case PanelAction.Create:
                    return "Group " + Board.Create(request.Text, panel).Name + " created. Add its devices here, then press Done.";
                case PanelAction.Switch:
                {
                    var item = Find(members, request.Device);
                    if (!mayUse(item.Position))
                        throw new InvalidOperationException("You may not change what stands there.");
                    if (!request.On && !request.Sure && Feeders(members).Contains(item))
                        throw new InvalidOperationException("This storage network gets its own power through it.");
                    Set(item, request.On, panel);
                    return "";
                }
                case PanelAction.Put:
                {
                    var item = Find(members, request.Device);
                    Board.Put(request.Device, Name(item), request.Group == 0 ? null : Known(request.Group));
                    return "";
                }
            }
            var group = Known(request.Group);
            switch (request.Action)
            {
                case PanelAction.Rename:
                    Board.Rename(group, request.Text);
                    return "";
                case PanelAction.Delete:
                    Board.Delete(group);
                    return "Group " + group.Name + " deleted. Its devices stay as they are.";
                case PanelAction.SetMode:
                    Board.SetMode(group, request.Mode);
                    Follow(group, IsNight);
                    return "";
                default:
                    return Set(group, Devices(members).Select(d => d.Item).Where(i => mayUse(i.Position)), Feeders(members), request.On, panel);
            }
        }

        private static PowerGroup Known(int id) => Board.Get(id) ?? throw new InvalidOperationException("That group is gone.");

        private static PowerItem Find(Vector3i[] members, long device) =>
            Devices(members).Select(d => d.Item).FirstOrDefault(i => Key(i.Position) == device)
            ?? throw new InvalidOperationException("That device is no longer on these wires.");

        // A group never turns off what feeds the network itself: nothing could turn it on again from here.
        private static string Set(PowerGroup group, IEnumerable<PowerItem> reached, HashSet<PowerItem> feeders, bool on, long panel)
        {
            var problems = new HashSet<string>();
            foreach (var item in reached.Where(i => group.Members.Contains(Key(i.Position))).ToArray())
                if (!on && feeders.Contains(item))
                    problems.Add("What feeds this storage network stayed on.");
                else
                    try { Set(item, on, panel); }
                    catch (InvalidOperationException e) { problems.Add(e.Message); }
            return string.Join(" ", problems);
        }

        /// <summary>Does what has to happen by itself: groups that follow the day, and devices or panels that are gone. Host only.</summary>
        public static void Tick()
        {
            var world = GameManager.Instance.World;
            foreach (long device in Board.Tidy(NameAt, NoPanel, Heir))
                ServerTopology.PowerItemAt(Place(device))?.SendHasLocalChangesToRoot();
            foreach (var pair in Board.Waiting.ToArray())
                if (!(ServerTopology.PowerItemAt(Place(pair.Key)) is PowerTrigger))
                    Board.Settled(pair.Key);
                else if (world.GetChunkFromWorldPos(Place(pair.Key)) != null)
                {
                    Board.Settled(pair.Key);
                    SetLever(Place(pair.Key), pair.Value);
                }
            bool night = IsNight;
            foreach (var group in Board.Groups.Where(g => g.Mode != GroupMode.Hand && g.Done != night))
                Follow(group, night);
        }

        private static bool IsNight => !GameManager.Instance.World.IsDaytime();

        // Waits until a working panel reaches the group, so that a network without power catches up later.
        private static void Follow(PowerGroup group, bool night)
        {
            if (group.Mode == GroupMode.Hand)
                return;
            bool reached = false;
            foreach (var panel in Panels)
                if (TryNetwork(panel, out var members, out _))
                {
                    var items = Devices(members).Select(d => d.Item).Where(i => group.Members.Contains(Key(i.Position))).ToArray();
                    reached |= items.Length > 0;
                    Set(group, items, Feeders(members), group.WantsOn(night), Key(panel));
                }
            if (reached)
                Board.SetDone(group, night);
        }

        private static string NameAt(long device)
        {
            var item = ServerTopology.PowerItemAt(Place(device));
            return item == null ? null : Name(item);
        }

        private static bool NoPanel(long place)
        {
            var world = GameManager.Instance.World;
            return world.GetChunkFromWorldPos(Place(place)) != null
                && !(RscBlocks.TryGetRole(world.GetBlock(Place(place)).Block, out var role, out _) && role == NodeKind.PowerPanel);
        }

        private static long? Heir(long device) =>
            Panels.Where(p => TryNetwork(p, out var members, out _) && Devices(members).Any(d => Key(d.Item.Position) == device)).Select(p => (long?)Key(p)).FirstOrDefault();

        private static bool TryNetwork(Vector3i pos, out Vector3i[] members, out string message)
        {
            members = null;
            var graph = ServerTopology.Snapshot();
            var id = RscBlocks.ToNodeId(pos);
            var status = graph.Contains(id) ? graph.GetStatus(id) : default;
            if (status.State != NodeState.Connected || !status.Controller.HasValue)
            {
                message = "Wire this panel to your storage network.";
                return false;
            }
            var controller = status.Controller.Value;
            if (graph.TierOf(controller) == ControllerTier.Advanced && !NetworkPower.Powered(controller))
            {
                message = "The storage network has no power, so this panel cannot switch anything.";
                return false;
            }
            members = graph.Members(controller).Select(RscBlocks.FromNodeId).ToArray();
            message = "";
            return true;
        }

        private static IEnumerable<(PowerItem Item, TrapState State, PanelKind Kind)> Devices(Vector3i[] members) =>
            TrapWatch.Wired(members).Select(w => (w.Item, w.State, KindOf(w.Item))).Where(d => d.Item3.HasValue).Select(d => (d.Item, d.State, d.Item3.Value));

        // Null for what only passes power on, for sensors and timers, which set themselves, and for the storage network's own blocks.
        private static PanelKind? KindOf(PowerItem item)
        {
            var block = Block.list[item.BlockID];
            if (item is PowerSource)
                return PanelKind.Source;
            if (item is PowerTrigger trigger)
                return block is BlockSwitch && trigger.TriggerType == PowerTrigger.TriggerTypes.Switch ? PanelKind.Switch : (PanelKind?)null;
            if (block.GetType() == typeof(BlockPowered) || RscBlocks.TryGetRole(block, out _, out _))
                return null;
            return item is PowerConsumerToggle || block is BlockPoweredLight ? PanelKind.Light
                : TrapWatch.IsTrap(item) ? PanelKind.Trap
                : block is BlockPoweredDoor ? PanelKind.Door : PanelKind.Other;
        }

        // Everything between the network's controllers and their source.
        private static HashSet<PowerItem> Feeders(Vector3i[] members)
        {
            var feeders = new HashSet<PowerItem>();
            foreach (var pos in members)
                if (RscBlocks.TryGetRole(Block.list[ServerTopology.PowerItemAt(pos)?.BlockID ?? 0], out var kind, out _) && kind == NodeKind.Controller)
                    for (var item = ServerTopology.PowerItemAt(pos).Parent; item != null; item = item.Parent)
                        feeders.Add(item);
            return feeders;
        }

        private static bool IsOn(PowerItem item) =>
            item is PowerSource source ? source.IsOn : item is PowerTrigger trigger ? trigger.IsTriggered
            : item is PowerConsumerToggle toggle ? toggle.IsToggled : !IsHeldOff(item);

        private static void Set(PowerItem item, bool on, long panel)
        {
            if (IsOn(item) == on)
                return;
            var pos = item.Position;
            if (item is PowerSource source)
            {
                if (on && source.SlotCount == 0)
                    throw new InvalidOperationException("A power source has nothing in its slots.");
                source.IsOn = on;
            }
            else if (item is PowerTrigger trigger)
            {
                trigger.IsTriggered = on;
                if (GameManager.Instance.World.GetChunkFromWorldPos(pos) == null)
                    Board.Await(Key(pos), on);
                else
                    SetLever(pos, on);
            }
            else if (item is PowerConsumerToggle toggle)
            {
                if (item.TileEntity is TileEntityPoweredBlock light)
                    light.IsToggled = on;
                else
                    toggle.IsToggled = on;
            }
            else
            {
                if (on)
                    Board.Release(Key(pos));
                else
                    Board.HoldOff(Key(pos), Name(item), panel);
                item.SendHasLocalChangesToRoot();
            }
            item.TileEntity?.SetModified();
        }

        // The game takes the state of a switch from the block whenever its area loads, so the block has to agree.
        private static void SetLever(Vector3i pos, bool on)
        {
            const int LeverBit = 2;
            var world = GameManager.Instance.World;
            var value = world.GetBlock(pos);
            if (!(value.Block is BlockSwitch) || BlockSwitch.IsSwitchOn(value.meta) == on)
                return;
            value.meta = (byte)((value.meta & ~LeverBit) | (on ? LeverBit : 0));
            world.SetBlockRPC(pos, value);
            Manager.BroadcastPlay(pos.ToVector3(), on ? "switch_up" : "switch_down");
        }

        private static PanelView Build(Vector3i pos, Vector3i[] members, string message)
        {
            long panel = Key(pos);
            var feeders = Feeders(members);
            var devices = Devices(members).OrderBy(d => d.Kind).ThenBy(d => Name(d.Item), StringComparer.Ordinal).ThenBy(d => RscBlocks.ToNodeId(d.Item.Position))
                .Select(d => new PanelDevice { Id = Key(d.Item.Position), Block = Name(d.Item), Kind = d.Kind, On = IsOn(d.Item), State = d.State,
                    Group = Board.GroupOf(Key(d.Item.Position))?.Id ?? 0, FeedsUs = feeders.Contains(d.Item),
                    X = d.Item.Position.x, Y = d.Item.Position.y, Z = d.Item.Position.z }).ToArray();
            var used = new HashSet<int>(devices.Select(d => d.Group));
            foreach (var group in Board.Groups.Where(g => used.Contains(g.Id) && g.Home != panel && NoPanel(g.Home)).ToArray())
                Board.SetHome(group, panel);
            return new PanelView { Ready = true, Night = IsNight, Message = message, Alerters = members.Count(PowerWatch.Alerters.Contains),
                Devices = devices.Take(PanelView.MaxDevices).ToArray(), Left = Math.Max(0, devices.Length - PanelView.MaxDevices),
                Groups = Board.Groups.Where(g => used.Contains(g.Id) || g.Home == panel).OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(g => new PanelGroup { Id = g.Id, Name = g.Name, Mode = g.Mode }).ToArray() };
        }

        private static string Name(PowerItem item) => Block.list[item.BlockID].GetBlockName();

        private static long Key(Vector3i pos) => PositionKey.Pack(pos.x, pos.y, pos.z);

        private static Vector3i Place(long key)
        {
            PositionKey.Unpack(key, out int x, out int y, out int z);
            return new Vector3i(x, y, z);
        }
    }

    /// <summary>Gives a block that is held off no power, and passes all of it on. It then behaves like one without electricity.</summary>
    [HarmonyPatch(typeof(PowerItem), nameof(PowerItem.HandlePowerReceived))]
    internal static class HeldOffPatch
    {
        private static bool Prefix(PowerItem __instance, ref ushort power)
        {
            if (!PowerSwitchboard.IsHeldOff(__instance))
                return true;
            if (__instance.isPowered)
            {
                __instance.isPowered = false;
                __instance.IsPoweredChanged(false);
                __instance.TileEntity?.SetModified();
            }
            if (!__instance.PowerChildren())
                return false;
            foreach (var child in __instance.Children)
            {
                if (power <= 0)
                    break;
                child.HandlePowerReceived(ref power);
            }
            return false;
        }
    }
}
