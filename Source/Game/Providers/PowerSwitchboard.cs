using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Crafting;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>
    /// Runs the Power Panels on the host. A panel reaches every block on the wires of the sources that the Power Alerters of its
    /// network touch, and every station with a fire beside the network's interfaces.
    /// </summary>
    internal static class PowerSwitchboard
    {
        private static readonly Vector3 Middle = Vector3.one * 0.5f;

        private static PanelBoard Board => PanelFile.Board;

        /// <summary>Whether a panel holds a block off. Only ever true on the host.</summary>
        public static bool IsHeldOff(PowerItem item) => Board.AnyOff && Board.Holds(Key(item.Position), PanelHold.NoPower);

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
                    var device = Find(members, request.Device, mayUse);
                    if (!request.On && !request.Sure && Feeders(members).Contains(device.Position))
                        throw new InvalidOperationException("This storage network gets its own power through it.");
                    device.Set(request.On, panel);
                    return "";
                }
                case PanelAction.SwitchSmelting:
                    FireOf(Find(members, request.Device, mayUse)).SetSmelting(request.On, panel);
                    return "";
                case PanelAction.SwitchAutoOff:
                    FireOf(Find(members, request.Device, mayUse)).SetAutoOff(request.On, panel);
                    return "";
                case PanelAction.Put:
                    Board.Put(request.Device, Find(members, request.Device, device => true).Block, request.Group == 0 ? null : Known(request.Group));
                    return "";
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
                    return Set(group, Devices(members).Where(d => mayUse(d.Position)), Feeders(members), request.On, panel);
            }
        }

        private static PowerGroup Known(int id) => Board.Get(id) ?? throw new InvalidOperationException("That group is gone.");

        private static PanelTarget Find(Vector3i[] members, long device, Func<Vector3i, bool> mayUse)
        {
            var found = Devices(members).FirstOrDefault(d => d.Key == device) ?? throw new InvalidOperationException("This panel no longer reaches that device.");
            return mayUse(found.Position) ? found : throw new InvalidOperationException("You may not change what stands there.");
        }

        private static StationFire FireOf(PanelTarget device) =>
            (device as StationTarget)?.Fire ?? throw new InvalidOperationException("That device has no fire.");

        // A group never turns off what feeds the network itself: nothing could turn it on again from here.
        private static string Set(PowerGroup group, IEnumerable<PanelTarget> reached, HashSet<Vector3i> feeders, bool on, long panel)
        {
            var problems = new HashSet<string>();
            foreach (var device in reached.Where(d => group.Members.Contains(d.Key)).ToArray())
                if (!on && feeders.Contains(device.Position))
                    problems.Add("What feeds this storage network stayed on.");
                else
                    try { device.Set(on, panel); }
                    catch (InvalidOperationException e) { problems.Add(e.Message); }
            return string.Join(" ", problems);
        }

        /// <summary>Does what has to happen by itself: groups that follow the day, and devices or panels that are gone. Host only.</summary>
        public static void Tick()
        {
            var world = GameManager.Instance.World;
            foreach (var (device, hold) in Board.Tidy(NameAt, Unseen, NoPanel, Lost, Heir))
                if (hold == PanelHold.NoPower)
                    ServerTopology.PowerItemAt(Place(device))?.SendHasLocalChangesToRoot();
                else if (hold == PanelHold.NoSmelting)
                    StationTarget.At(Place(device))?.Fire.SetSmelting(true, 0);
            foreach (var pair in Board.Waiting.ToArray())
                if (!(ServerTopology.PowerItemAt(Place(pair.Key)) is PowerTrigger))
                    Board.Settled(pair.Key);
                else if (world.GetChunkFromWorldPos(Place(pair.Key)) != null)
                {
                    Board.Settled(pair.Key);
                    PoweredTarget.SetLever(Place(pair.Key), pair.Value);
                }
            foreach (long station in Board.Held(PanelHold.AutoOff).Union(Board.Held(PanelHold.FireOut)))
                StationTarget.At(Place(station))?.Fire.Tick();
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
                    var devices = Devices(members).Where(d => group.Members.Contains(d.Key)).ToArray();
                    reached |= devices.Length > 0;
                    Set(group, devices, Feeders(members), group.WantsOn(night), Key(panel));
                }
            if (reached)
                Board.SetDone(group, night);
        }

        private static string NameAt(long device)
        {
            var item = ServerTopology.PowerItemAt(Place(device));
            return item != null ? PoweredTarget.NameOf(item) : StationTarget.At(Place(device))?.Block;
        }

        // Electricity is known for the whole world, a station only where somebody is.
        private static bool Unseen(long device) =>
            ServerTopology.PowerItemAt(Place(device)) == null && GameManager.Instance.World.GetChunkFromWorldPos(Place(device)) == null;

        // A station whose interface was taken away could never be changed again, as its own window has no button for smelting.
        private static bool Lost(long panel, long device) =>
            NoPanel(panel) || ServerTopology.PowerItemAt(Place(device)) == null && TryNetwork(Place(panel), out var members, out _)
                && members.All(m => GameManager.Instance.World.GetChunkFromWorldPos(m) != null) && !Reaches(members, device);

        private static bool Reaches(Vector3i[] members, long device) => Devices(members).Any(d => d.Key == device);

        private static bool NoPanel(long place)
        {
            var world = GameManager.Instance.World;
            return world.GetChunkFromWorldPos(Place(place)) != null
                && !(RscBlocks.TryGetRole(world.GetBlock(Place(place)).Block, out var role, out _) && role == NodeKind.PowerPanel);
        }

        private static long? Heir(long device) =>
            Panels.Where(p => TryNetwork(p, out var members, out _) && Reaches(members, device)).Select(p => (long?)Key(p)).FirstOrDefault();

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

        private static IEnumerable<PanelTarget> Devices(Vector3i[] members)
        {
            var parts = ServerTopology.Parts;
            return PoweredTarget.Of(members).Concat(StationTarget.Of(members.Where(m => parts.TryGetValue(RscBlocks.ToNodeId(m), out var part) && part.Kind == NodeKind.Interface)))
                .GroupBy(d => d.Key).Select(same => same.First());
        }

        // Everything between the network's controllers and their source.
        private static HashSet<Vector3i> Feeders(Vector3i[] members)
        {
            var feeders = new HashSet<Vector3i>();
            foreach (var pos in members)
                if (RscBlocks.TryGetRole(Block.list[ServerTopology.PowerItemAt(pos)?.BlockID ?? 0], out var kind, out _) && kind == NodeKind.Controller)
                    for (var item = ServerTopology.PowerItemAt(pos).Parent; item != null; item = item.Parent)
                        feeders.Add(item.Position);
            return feeders;
        }

        private static PanelView Build(Vector3i pos, Vector3i[] members, string message)
        {
            long panel = Key(pos);
            var feeders = Feeders(members);
            var devices = Devices(members).OrderBy(d => d.Kind).ThenBy(d => d.Block, StringComparer.Ordinal).ThenBy(d => RscBlocks.ToNodeId(d.Position))
                .Select(d => d.Describe()).ToArray();
            foreach (var device in devices)
                device.FeedsUs = feeders.Contains(new Vector3i(device.X, device.Y, device.Z));
            var used = new HashSet<int>(devices.Select(d => d.Group));
            foreach (var group in Board.Groups.Where(g => used.Contains(g.Id) && g.Home != panel && NoPanel(g.Home)).ToArray())
                Board.SetHome(group, panel);
            return new PanelView { Ready = true, Night = IsNight, Message = message, Alerters = members.Count(PowerWatch.Alerters.Contains),
                Devices = devices.Take(PanelView.MaxDevices).ToArray(), Left = Math.Max(0, devices.Length - PanelView.MaxDevices),
                Groups = Board.Groups.Where(g => used.Contains(g.Id) || g.Home == panel).OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(g => new PanelGroup { Id = g.Id, Name = g.Name, Mode = g.Mode }).ToArray() };
        }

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
