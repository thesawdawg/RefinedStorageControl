using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Game.Topology;
using UnityEngine;

namespace RefinedStorageControl.Game.Prototypes
{
    // M6 dev-only feasibility probe dispatched from `rsc proto dock ...`; see
    // M6-TEST-GUIDE.md. A controller stands in for a future dock's identity and
    // dockspike.dat for its host-file buffer. Not shipped behavior: delete it once
    // findings are recorded. Crash conservation is deliberately not attempted.
    internal static class DockSpike
    {
        private const string FileName = "dockspike.dat";
        private const uint Magic = 0x44435352; // "RSCD"
        private const int Version = 1, MaxCargo = 16, StablePolls = 3;
        private const string Usage = "usage: rsc proto dock <players|bind <cx cy cz> <tx ty tz> [playerId|stranger]|status|capture <slot>|drain|drainonload|watch|stop|reset>";

        private sealed class Cargo
        {
            public byte[] Raw;
            public int Count;
        }

        private static string _loadedFrom;
        private static bool _bound;
        private static Vector3i _controller, _target;
        private static string _owner;
        private static Guid _boundId;
        private static readonly List<Cargo> Buffer = new List<Cargo>();
        private static Coroutine _watch;
        private static bool _drainArmed;

        public static void Dispatch(List<string> args, CommandSenderInfo sender)
        {
            EnsureLoaded();
            if (args.Count == 0) { Say(Usage); return; }
            var rest = args.GetRange(1, args.Count - 1);
            switch (args[0].ToLowerInvariant())
            {
                case "players": Players(); break;
                case "bind": Bind(rest, sender); break;
                case "status": Say(Probe(out _)); Say("buffer stacks=" + Buffer.Count + " " + CargoSummary()); break;
                case "capture": Capture(rest); break;
                case "drain": Say(Drain()); break;
                case "drainonload": _drainArmed = true; StartWatch(); Say("drain armed; runs once the target has been ready for " + StablePolls + "s"); break;
                case "watch": StartWatch(); Say("watching once per second; changes go to the log"); break;
                case "stop": _drainArmed = false; StopWatch(); Say("stopped"); break;
                case "reset": Reset(); break;
                default: Say(Usage); break;
            }
        }

        public static void OnWorldShuttingDown()
        {
            StopWatch();
            _drainArmed = false;
            _loadedFrom = null;
            _bound = false;
            Buffer.Clear();
        }

        private static void Say(string message)
        {
            SdtdConsole.Instance.Output("[RSC dock] " + message);
            RscLog.Out("dock " + message);
        }

        private static void Players()
        {
            var players = GameManager.Instance.persistentPlayers?.Players;
            if (players == null) { Say("no player list"); return; }
            foreach (var pair in players)
            {
                string id = pair.Value?.PrimaryId?.CombinedString ?? pair.Key?.CombinedString;
                Say(id + " name=" + pair.Value?.PlayerName?.DisplayName + " online=" + IsOnline(id));
            }
        }

        private static void Bind(List<string> args, CommandSenderInfo sender)
        {
            if (args.Count < 6 || args.Count > 7 || !TryVec(args, 0, out var controller) || !TryVec(args, 3, out var target))
            { Say(Usage); return; }
            if (Buffer.Count > 0) { Say("rejected: buffer holds cargo; drain it first"); return; }
            string owner;
            if (args.Count == 7)
                owner = args[6] == "stranger" ? "Local_rsc-spike-stranger" : args[6];
            else
                owner = (sender.IsLocalGame ? Platform.PlatformManager.InternalLocalUserIdentifier : sender.RemoteClientInfo?.InternalId)?.CombinedString;
            if (owner == null || PlatformUserIdentifierAbs.FromCombinedString(owner, false) == null)
            { Say("rejected: unknown identity; see rsc proto dock players"); return; }
            if (!ControllerIdentity.TryResolve(controller, out var id, out string reason))
            { Say("rejected: stand near a placed controller. " + reason); return; }
            _controller = controller; _target = target; _owner = owner; _boundId = id; _bound = true;
            Say(Save() ? "bound controllerId=" + id + " owner=" + owner : "bind not saved");
            Say(Probe(out _));
        }

        // One line of everything the custody design depends on. Reads only what is
        // already loaded; power is read from PowerManager to learn if it survives unload.
        private static string Probe(out bool ready)
        {
            ready = false;
            if (!_bound) return "not bound";
            var world = GameManager.Instance.World;
            var user = PlatformUserIdentifierAbs.FromCombinedString(_owner, false);
            bool debug = GamePrefs.GetBool(EnumGamePrefs.DebugMenuEnabled);
            string line = "owner=" + _owner + " ownerOnline=" + IsOnline(_owner)
                + " ownerIsThisMachine=" + _owner.Equals(Platform.PlatformManager.InternalLocalUserIdentifier?.CombinedString)
                + " debugMenu=" + debug;

            if (world.GetChunkFromWorldPos(_controller) == null)
                line += " | controllerChunk=absent";
            else if (ControllerIdentity.TryResolve(_controller, out var id, out string reason))
                line += " | controllerChunk=loaded id=" + (id == _boundId ? "same" : "CHANGED:" + id);
            else
                line += " | controllerChunk=loaded idUnavailable=" + reason;

            var power = PowerManager.Instance.GetPowerItemByWorldPos(_controller);
            line += " | power=" + (power == null ? "noItem" : power.IsPowered.ToString());

            if (world.GetChunkFromWorldPos(_target) == null)
                return line + " | targetChunk=absent";
            if (!ContainerProvider.TryResolve(world, _target, out var container, out string missing))
                return line + " | targetChunk=loaded target=" + missing;
            bool access = container.CanAccess(user), inUse = container.InUse;
            ready = access && !inUse;
            return line + " | targetChunk=loaded access=" + access + " inUse=" + inUse
                + " locked=" + (container.Storage.lockFeature?.IsLocked() ?? false);
        }

        private static bool IsOnline(string id)
        {
            var user = id == null ? null : PlatformUserIdentifierAbs.FromCombinedString(id, false);
            var data = user == null ? null : GameManager.Instance.persistentPlayers?.GetPlayerData(user);
            return data != null && data.EntityId != -1
                && GameManager.Instance.World.GetEntity(data.EntityId) is EntityPlayer;
        }

        private static void Capture(List<string> args)
        {
            if (!_bound) { Say("not bound"); return; }
            if (args.Count != 1 || !int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int slot))
            { Say(Usage); return; }
            if (Buffer.Count >= MaxCargo) { Say("rejected: buffer full"); return; }
            if (!Target(out var container, out string reason)) { Say("rejected: " + reason); return; }
            var grid = container.Grid;
            if (slot < 0 || slot >= grid.Length || grid[slot] == null || grid[slot].IsEmpty() || container.SlotLocked(slot))
            { Say("rejected: slot empty, locked or out of range"); return; }
            var stack = grid[slot];
            var cargo = new Cargo { Raw = RawBytes(stack.itemValue), Count = stack.count };
            // File first: a failed write leaves the slot untouched.
            Buffer.Add(cargo);
            if (!Save()) { Buffer.Remove(cargo); Say("rejected: buffer file not written"); return; }
            grid[slot] = ItemStack.Empty;
            container.MarkModified();
            Say("captured count=" + cargo.Count + " hash=" + Hash(cargo.Raw) + " bytes=" + cargo.Raw.Length
                + " item=" + stack.itemValue.ItemClass?.GetItemName());
        }

        private static string Drain()
        {
            if (!_bound) return "not bound";
            if (Buffer.Count == 0) return "buffer empty";
            if (!Target(out var container, out string reason)) return "held: " + reason;
            var grid = container.Grid;
            int placed = 0;
            for (int i = 0; i < grid.Length && Buffer.Count > 0; i++)
            {
                if (container.SlotLocked(i) || (grid[i] != null && !grid[i].IsEmpty())) continue;
                var cargo = Buffer[0];
                var item = FromRaw(cargo.Raw);
                bool exact = RawBytes(item).SequenceEqual(cargo.Raw);
                grid[i] = new ItemStack(item, cargo.Count);
                Buffer.RemoveAt(0);
                placed++;
                RscLog.Out("dock drained slot=" + i + " count=" + cargo.Count + " hash=" + Hash(cargo.Raw) + " exactBytes=" + exact);
            }
            if (placed == 0) return "held: no empty unlocked slot";
            container.MarkModified();
            bool saved = Save();
            return "drained stacks=" + placed + " left=" + Buffer.Count + " as owner=" + _owner + " ownerOnline=" + IsOnline(_owner)
                + (saved ? "" : " WARNING buffer file not updated; drained cargo would return on reload");
        }

        private static bool Target(out ContainerProvider container, out string reason)
        {
            container = null;
            var world = GameManager.Instance.World;
            if (world.GetChunkFromWorldPos(_target) == null) { reason = "target chunk absent"; return false; }
            if (!ContainerProvider.TryResolve(world, _target, out container, out reason)) return false;
            var user = PlatformUserIdentifierAbs.FromCombinedString(_owner, false);
            if (!container.CanAccess(user)) { reason = "owner denied by the target's lock"; return false; }
            if (container.InUse) { reason = "target in use"; return false; }
            return true;
        }

        private static void Reset()
        {
            if (Buffer.Count > 0) { Say("rejected: buffer holds cargo; drain it first"); return; }
            StopWatch();
            _drainArmed = false;
            _bound = false;
            string path = RscSaveFile.PathFor(FileName);
            foreach (var p in new[] { path, path + ".bak" })
                if (File.Exists(p)) File.Delete(p);
            Say("spike state removed");
        }

        private static void StartWatch()
        {
            if (_watch == null) _watch = GameManager.Instance.StartCoroutine(WatchLoop());
        }

        private static void StopWatch()
        {
            if (_watch != null && GameManager.Instance != null) GameManager.Instance.StopCoroutine(_watch);
            _watch = null;
        }

        // Console output needs a running command, so changes go to the log only.
        private static IEnumerator WatchLoop()
        {
            string last = null;
            int stable = 0;
            while (true)
            {
                yield return new WaitForSeconds(1f);
                string now;
                bool ready = false;
                try { now = Probe(out ready); }
                catch (Exception e) { now = "probe failed: " + e.Message; }
                if (now != last)
                {
                    RscLog.Out("dock watch t=" + Time.realtimeSinceStartup.ToString("F1", CultureInfo.InvariantCulture) + " " + now);
                    last = now;
                }
                stable = ready ? stable + 1 : 0;
                if (_drainArmed && stable >= StablePolls)
                {
                    _drainArmed = false;
                    RscLog.Out("dock watch drainonload: " + Drain());
                }
            }
        }

        private static bool TryVec(List<string> args, int start, out Vector3i pos)
        {
            pos = default;
            if (!int.TryParse(args[start], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
                || !int.TryParse(args[start + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y)
                || !int.TryParse(args[start + 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int z))
                return false;
            pos = new Vector3i(x, y, z);
            return true;
        }

        // Raw ItemValue bytes including the seed, unlike the stacking-normalized ItemKey.
        private static byte[] RawBytes(ItemValue value)
        {
            var stream = MemoryPools.poolMemoryStream.AllocSync(_bReset: true);
            try
            {
                using (var writer = MemoryPools.poolBinaryWriter.AllocSync(_bReset: false))
                {
                    writer.SetBaseStream(stream);
                    value.Write(writer);
                }
                return stream.ToArray();
            }
            finally
            {
                MemoryPools.poolMemoryStream.FreeSync(stream);
            }
        }

        private static ItemValue FromRaw(byte[] raw)
        {
            var reader = MemoryPools.poolBinaryReader.AllocSync(_bReset: false);
            try
            {
                reader.SetBaseStream(new MemoryStream(raw));
                var item = new ItemValue();
                item.Read(reader);
                return item;
            }
            finally
            {
                MemoryPools.poolBinaryReader.FreeSync(reader);
            }
        }

        private static string Hash(byte[] raw)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(raw), 0, 6).Replace("-", "").ToLowerInvariant();
        }

        private static string CargoSummary() =>
            string.Join(" ", Buffer.Select(c => "[count=" + c.Count + " hash=" + Hash(c.Raw) + "]"));

        private static void EnsureLoaded()
        {
            string path = RscSaveFile.PathFor(FileName);
            if (_loadedFrom == path) return;
            _loadedFrom = path;
            _bound = false;
            Buffer.Clear();
            if (!RscSaveFile.TryLoad(path, Read, "dock spike", out bool ok) || !ok)
                return;
            RscLog.Out("dock loaded bind controller=" + _controller + " target=" + _target + " stacks=" + Buffer.Count);
        }

        private static bool Read(BinaryReader r)
        {
            if (r.ReadUInt32() != Magic || r.ReadInt32() != Version)
                throw new InvalidDataException("not a dock spike file");
            _controller = new Vector3i(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
            _target = new Vector3i(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
            _owner = r.ReadString();
            _boundId = new Guid(r.ReadBytes(16));
            int count = r.ReadInt32();
            if (count < 0 || count > MaxCargo) throw new InvalidDataException("bad cargo count");
            for (int i = 0; i < count; i++)
            {
                int stack = r.ReadInt32();
                int length = r.ReadInt32();
                if (stack <= 0 || length <= 0 || length > 65536) throw new InvalidDataException("bad cargo entry");
                Buffer.Add(new Cargo { Count = stack, Raw = r.ReadBytes(length) });
            }
            _bound = true;
            return true;
        }

        private static bool Save() => RscSaveFile.Write(RscSaveFile.PathFor(FileName), w =>
        {
            w.Write(Magic);
            w.Write(Version);
            foreach (var pos in new[] { _controller, _target })
            {
                w.Write(pos.x);
                w.Write(pos.y);
                w.Write(pos.z);
            }
            w.Write(_owner);
            w.Write(_boundId.ToByteArray());
            w.Write(Buffer.Count);
            foreach (var cargo in Buffer)
            {
                w.Write(cargo.Count);
                w.Write(cargo.Raw.Length);
                w.Write(cargo.Raw);
            }
        }, "dock spike");
    }
}
