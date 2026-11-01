using System;
using RefinedStorageControl.Diagnostics;
using System.Collections.Generic;
using System.IO;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Storage;
using RefinedStorageControl.View;
using UnityEngine;
using FilterMode = RefinedStorageControl.Routing.FilterMode;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    // Co-op client support. A client's backpack is owned by the client, so items
    // travel inside packages: a store removes the stack from the client's bag
    // first and the server returns whatever the network did not accept; a take
    // removes items from the network and ships them to the client for retained
    // no-drop placement. Every request is re-validated on the server.
    // Class names are unique because the game maps packages by type name.

    internal static class RemoteGuard
    {
        private const float MaxReach = 8f;

        public static bool TryAuthorize(ClientInfo sender, Vector3i pos, NodeKind kind, out PlatformUserIdentifierAbs user, out string reason) =>
            TryAuthorize(sender, pos, new[] { kind }, out user, out reason);

        public static bool TryAuthorize(ClientInfo sender, Vector3i pos, NodeKind[] kinds, out PlatformUserIdentifierAbs user, out string reason)
        {
            var kind = kinds[0];
            user = sender?.InternalId;
            var world = GameManager.Instance.World;
            if (world == null || sender == null || user == null)
            {
                reason = "unknown player";
                return false;
            }
            if (!(world.GetEntity(sender.entityId) is EntityPlayer player))
            {
                reason = "player not found";
                return false;
            }
            if (Vector3.Distance(player.position, pos.ToVector3() + Vector3.one * 0.5f) > MaxReach)
            {
                reason = "too far from the " + (kind == NodeKind.Terminal ? "terminal" : "interface");
                return false;
            }
            if (!RscBlocks.TryGetRole(world.GetBlock(pos).Block, out var actual, out _) || System.Array.IndexOf(kinds, actual) < 0)
            {
                reason = "the block is gone";
                return false;
            }
            reason = null;
            return true;
        }

        public static void WriteKey(BinaryWriter bw, ItemKey key)
        {
            var bytes = key.ToArray();
            bw.Write(bytes.Length);
            bw.Write(bytes);
        }

        public static ItemKey? ReadKey(PooledBinaryReader br)
        {
            int length = br.ReadInt32();
            if (length <= 0 || length > 1 << 20)
                return null;
            return new ItemKey(br.ReadBytes(length));
        }
    }

    // Client -> server: send me what this terminal shows for me.
    [Preserve]
    public class NetPackageRscTerminalQuery : NetPackage
    {
        private Vector3i _pos;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        public NetPackageRscTerminalQuery Setup(Vector3i pos)
        {
            _pos = pos;
            return this;
        }

        public override void read(PooledBinaryReader _br) => _pos = StreamUtils.ReadVector3i(_br);

        public override void write(PooledBinaryWriter _bw)
        {
            base.write(_bw);
            StreamUtils.Write(_bw, _pos);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (!ConnectionManager.Instance.IsServer)
                return;
            var entries = new List<TransferService.Entry>();
            if (RemoteGuard.TryAuthorize(Sender, _pos, NodeKind.Terminal, out var user, out string reason)
                && TransferService.TryList(user, _pos, out var list, out reason))
                entries = list;
            Sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscTerminalList>().Setup(_pos, reason, entries));
        }
    }

    // Server -> client: the terminal contents for that player.
    [Preserve]
    public class NetPackageRscTerminalList : NetPackage
    {
        private Vector3i _pos;
        private string _error;
        private List<TransferService.Entry> _entries;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;
        public override bool Compress => true;

        internal NetPackageRscTerminalList Setup(Vector3i pos, string error, List<TransferService.Entry> entries)
        {
            _pos = pos;
            _error = error;
            _entries = entries;
            return this;
        }

        public override void read(PooledBinaryReader _br)
        {
            _pos = StreamUtils.ReadVector3i(_br);
            _error = _br.ReadBoolean() ? _br.ReadString() : null;
            int count = _br.ReadInt32();
            _entries = new List<TransferService.Entry>(count);
            for (int i = 0; i < count; i++)
            {
                var key = RemoteGuard.ReadKey(_br);
                var item = new ItemValue();
                item.Read(_br);
                int amount = _br.ReadInt32();
                if (key.HasValue)
                    _entries.Add(new TransferService.Entry { Key = key.Value, Sample = item, Count = amount });
            }
        }

        public override void write(PooledBinaryWriter _bw)
        {
            base.write(_bw);
            StreamUtils.Write(_bw, _pos);
            ((BinaryWriter)_bw).Write(_error != null);
            if (_error != null)
                ((BinaryWriter)_bw).Write(_error);
            ((BinaryWriter)_bw).Write(_entries.Count);
            foreach (var e in _entries)
            {
                RemoteGuard.WriteKey(_bw, e.Key);
                e.Sample.Write(_bw);
                ((BinaryWriter)_bw).Write(e.Count);
            }
        }

        public override void ProcessPackage(World _world, GameManager _callbacks) =>
            ClientSession.OnTerminalList(_pos, _error, _entries);
    }

    // Client -> server: take up to `count` of this exact item for me.
    [Preserve]
    public class NetPackageRscTake : NetPackage
    {
        private Guid _restockRun;
        private long _restockTicket;
        private Vector3i _pos;
        private ItemKey? _key;
        private int _count, _room;
        private Guid _epoch;
        private long _requestId;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageRscTake Setup(Vector3i pos, ItemKey key, int count, int room, Guid epoch, long requestId, Guid restockRun = default(Guid), long restockTicket = 0)
        {
            _pos = pos;
            _key = key;
            _count = count; _room = room; _epoch = epoch; _requestId = requestId;
            _restockRun = restockRun; _restockTicket = restockTicket;
            return this;
        }

        public override void read(PooledBinaryReader _br)
        {
            _pos = StreamUtils.ReadVector3i(_br);
            _key = RemoteGuard.ReadKey(_br);
            _count = _br.ReadInt32(); _room = _br.ReadInt32();
            _epoch = new Guid(_br.ReadBytes(16)); _requestId = _br.ReadInt64();
            _restockRun = new Guid(_br.ReadBytes(16)); _restockTicket = _br.ReadInt64();
        }

        public override void write(PooledBinaryWriter _bw)
        {
            base.write(_bw);
            StreamUtils.Write(_bw, _pos);
            RemoteGuard.WriteKey(_bw, _key.Value);
            ((BinaryWriter)_bw).Write(_count); ((BinaryWriter)_bw).Write(_room);
            ((BinaryWriter)_bw).Write(_epoch.ToByteArray()); ((BinaryWriter)_bw).Write(_requestId);
            ((BinaryWriter)_bw).Write(_restockRun.ToByteArray()); ((BinaryWriter)_bw).Write(_restockTicket);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (!ConnectionManager.Instance.IsServer)
                return;
            if (!TerminalRequestGuard.TryBegin(Sender, _epoch, _requestId, "Take", _pos, _count, _key,
                "room=" + _room + "; restock=" + _restockRun.ToString("N") + "/" + _restockTicket)) return;
            if (_restockRun != Guid.Empty && _key.HasValue && _count > 0)
            {
                RemoteRestockService.Take(Sender, _restockRun, _restockTicket, _epoch, _requestId, _pos, _key.Value, _count, _room);
                return;
            }
            ItemValue taken = null;
            int moved = 0;
            TransferReceipt receipt = null;
            ProviderMutationEvidence providers = null;
            string message;
            if (!_key.HasValue || _count <= 0 || _room < 0)
                message = "bad request";
            else if (RemoteGuard.TryAuthorize(Sender, _pos, NodeKind.Terminal, out var user, out message))
            {
                var result = TransferService.TakeItem(user, _pos, _key.Value, System.Math.Min(_count, _room), out taken);
                moved = result.Ok ? result.Moved : 0;
                providers = result.ProviderEvidence;
                string reason = result.Reason;
                if (_room < _count) reason = (reason == null ? "" : reason + "; ") + "backpack room limited the request";
                receipt = new TransferReceipt(System.Math.Max(0, _count), moved, reason, result.Routes);
                message = result.Ok
                    ? "Took " + moved + " " + taken.ItemClass.GetLocalizedItemName() + (result.Reason != null ? " (" + result.Reason + ")" : "")
                    : result.Reason;
            }
            if (!TransferRecoveryFile.Complete(Sender, _epoch, _requestId, "Take", _pos, moved, moved, taken, message, providers)) return;
            RscLog.Event("terminal-receipt", _epoch.ToString("N") + "/" + _requestId + " take requested=" + _count
                + " moved=" + moved + " for=" + Sender.InternalId.CombinedString);
            var reply = NetPackageManager.GetPackage<NetPackageRscGive>().Setup(taken, moved, message, _requestId, false, receipt ?? new TransferReceipt(System.Math.Max(0, _count), 0, message), _epoch);
            LiveReplyRecovery.Remember(Sender, _epoch, _requestId, "Take", reply);
            Sender.SendPackage(reply);
        }
    }

    // Client -> server: store this stack (already removed from my backpack).
    [Preserve]
    public class NetPackageRscStore : NetPackage
    {
        private Guid _supplyPermit;
        private Vector3i _pos;
        private long _requestId;
        private Guid _epoch;
        private ItemValue _item;
        private int _count;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageRscStore Setup(Vector3i pos, long requestId, ItemValue item, int count, Guid epoch, Guid supplyPermit = default(Guid))
        {
            _pos = pos;
            _requestId = requestId; _epoch = epoch;
            _item = item;
            _count = count;
            _supplyPermit = supplyPermit;
            return this;
        }

        public override void read(PooledBinaryReader _br)
        {
            _pos = StreamUtils.ReadVector3i(_br);
            _requestId = _br.ReadInt64();
            _epoch = new Guid(_br.ReadBytes(16));
            _item = new ItemValue();
            _item.Read(_br);
            _count = _br.ReadInt32();
            _supplyPermit = new Guid(_br.ReadBytes(16));
        }

        public override void write(PooledBinaryWriter _bw)
        {
            base.write(_bw);
            StreamUtils.Write(_bw, _pos);
            ((BinaryWriter)_bw).Write(_requestId);
            ((BinaryWriter)_bw).Write(_epoch.ToByteArray());
            _item.Write(_bw);
            ((BinaryWriter)_bw).Write(_count);
            ((BinaryWriter)_bw).Write(_supplyPermit.ToByteArray());
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (!ConnectionManager.Instance.IsServer)
                return;
            if (!TerminalRequestGuard.TryBegin(Sender, _epoch, _requestId, "Store", _pos, _count,
                _item == null || _item.IsEmpty() ? (ItemKey?)null : ItemKeys.FromItemValue(_item),
                _supplyPermit == Guid.Empty ? "" : "supply=" + _supplyPermit.ToString("N"))) return;
            // Malformed uploads never reach routing. Valid clients send one real stack.
            if (_count <= 0 || _item == null || _item.IsEmpty() || _item.ItemClass == null)
            { RscLog.Warning("Rejected invalid terminal store payload."); return; }
            int accepted = 0;
            TransferReceipt receipt = null;
            ProviderMutationEvidence providers = null;
            bool budget = false;
            SupplyGrant contribution = null;
            string message;
            if (RemoteGuard.TryAuthorize(Sender, _pos, NodeKind.Terminal, out var user, out message))
            {
                TransferService.Result result;
                try
                {
                    if (_supplyPermit != Guid.Empty)
                    {
                        if (Sender.disconnecting || !ReferenceEquals(ConnectionManager.Instance.Clients.ForEntityId(Sender.entityId), Sender)
                            || !LoadoutService.TryItem(_item, out var supplyItem)) throw new InvalidOperationException("Supply source/connection unavailable.");
                        contribution = SupplyContributions.Consume(user, _world.GetEntity(Sender.entityId) as EntityPlayer, _pos, _supplyPermit, supplyItem, _count);
                    }
                    result = TransferService.DepositItem(user, _pos, _item, _count);
                }
                catch (InvalidOperationException e) when (contribution == null) { result = TransferService.Result.Fail(e.Message); }
                accepted = result.Ok ? result.Moved : 0;
                providers = result.ProviderEvidence;
                budget = result.BudgetLimited;
                receipt = result.Receipt(_count);
                message = result.Reason;
            }
            // Everything not accepted goes straight back to the client.
            if (!TransferRecoveryFile.Complete(Sender, _epoch, _requestId, "Store", _pos, accepted, _count - accepted,
                _count > accepted ? _item : null, "budget=" + budget + "; "
                    + (_supplyPermit == Guid.Empty ? "" : "supply=" + _supplyPermit.ToString("N") + "; ") + message, providers)) return;
            if (contribution != null)
            {
                try { SupplyContributions.Complete(contribution, accepted); }
                catch (Exception e)
                {
                    message = (message ?? "") + "; contribution credit needs attention; no routing retry. " + e.Message;
                    receipt = new TransferReceipt(_count, accepted, message, receipt?.Routes);
                }
            }
            RscLog.Event("terminal-receipt", _epoch.ToString("N") + "/" + _requestId + " store requested=" + _count
                + " accepted=" + accepted + " returned=" + (_count - accepted) + " budget=" + budget
                + " for=" + Sender.InternalId.CombinedString);
            var reply = NetPackageManager.GetPackage<NetPackageRscGive>()
                .Setup(_item, _count - accepted, message, _requestId, budget,
                    receipt ?? new TransferReceipt(System.Math.Max(0, _count), 0, message), _epoch);
            LiveReplyRecovery.Remember(Sender, _epoch, _requestId, "Store", reply);
            Sender.SendPackage(reply);
        }
    }

    // Server -> client: items for your backpack (a take, or the part of a store
    // the network did not accept), plus a status line.
    [Preserve]
    public class NetPackageRscGive : NetPackage
    {
        private ItemValue _item;
        private int _count;
        private string _message;
        private long _requestId; // Positive terminal request id; cabinets use their own acknowledgement.
        private Guid _epoch;
        private bool _budgetLimited;
        private TransferReceipt _receipt;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageRscGive Setup(ItemValue item, int count, string message, long requestId, bool budgetLimited, TransferReceipt receipt, Guid epoch)
        {
            _item = item;
            _count = item == null ? 0 : count;
            _message = message;
            _requestId = requestId; _epoch = epoch;
            _budgetLimited = budgetLimited;
            _receipt = receipt;
            return this;
        }

        public override void read(PooledBinaryReader _br)
        {
            _count = _br.ReadInt32();
            _item = null;
            if (_count > 0)
            {
                _item = new ItemValue();
                _item.Read(_br);
            }
            _message = _br.ReadBoolean() ? _br.ReadString() : null;
            _requestId = _br.ReadInt64();
            _epoch = new Guid(_br.ReadBytes(16));
            _budgetLimited = _br.ReadBoolean();
            _receipt = _br.ReadBoolean() ? TransferReceipt.Read(_br) : null;
        }

        public override void write(PooledBinaryWriter _bw)
        {
            base.write(_bw);
            WriteBody(_bw);
        }

        private void WriteBody(PooledBinaryWriter _bw)
        {
            ((BinaryWriter)_bw).Write(_count);
            if (_count > 0)
                _item.Write(_bw);
            ((BinaryWriter)_bw).Write(_message != null);
            if (_message != null)
                ((BinaryWriter)_bw).Write(_message);
            ((BinaryWriter)_bw).Write(_requestId);
            ((BinaryWriter)_bw).Write(_epoch.ToByteArray());
            ((BinaryWriter)_bw).Write(_budgetLimited);
            ((BinaryWriter)_bw).Write(_receipt != null);
            _receipt?.Write((BinaryWriter)_bw);
        }

        internal byte[] RecoveryPayload()
        {
            using (var memory = new System.IO.MemoryStream())
            {
                using (var w = MemoryPools.poolBinaryWriter.AllocSync(_bReset: false))
                { w.SetBaseStream(memory); WriteBody(w); }
                return memory.ToArray();
            }
        }
        internal void ReadRecoveryPayload(byte[] payload)
        {
            using (var memory = new System.IO.MemoryStream(payload))
            using (var r = MemoryPools.poolBinaryReader.AllocSync(_bReset: false))
            {
                r.SetBaseStream(memory); read(r);
                if (memory.Position != memory.Length) throw new System.IO.InvalidDataException("Trailing recovery reply data.");
            }
        }
        internal bool MatchesRecovery(Routing.TransferReplyGuard guard) => _receipt != null && guard.Matches(_epoch, _requestId,
            _item != null && !_item.IsEmpty() && _item.ItemClass != null ? (ItemKey?)ItemKeys.FromItemValue(_item) : null,
            _count, _receipt.Requested, _receipt.Moved, _budgetLimited);

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (!ConnectionManager.Instance.IsServer)
                ClientSession.OnGive(_item, _count, _message, _requestId, _budgetLimited, _receipt, _epoch);
        }
    }

    // Client -> server: read (set = false) or change (set = true) interface settings.
    [Preserve]
    public class NetPackageRscInterface : NetPackage
    {
        private Vector3i _pos;
        private bool _set;
        private int _priority;
        private FilterMode _mode;
        private List<string> _names = new List<string>();

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageRscInterface Setup(Vector3i pos, NodeConfig change)
        {
            _pos = pos;
            _set = change != null;
            if (change != null)
            {
                _priority = change.Priority;
                _mode = change.Filter.Mode;
                _names = new List<string>(change.Filter.Names);
            }
            return this;
        }

        public override void read(PooledBinaryReader _br)
        {
            _pos = StreamUtils.ReadVector3i(_br);
            _set = _br.ReadBoolean();
            _priority = _br.ReadInt32();
            _mode = (FilterMode)_br.ReadInt32();
            int n = _br.ReadInt32();
            if (n < 0 || n > 4096) throw new InvalidDataException("Invalid routing filter count");
            _names = new List<string>();
            for (int i = 0; i < n; i++)
                _names.Add(_br.ReadString());
        }

        public override void write(PooledBinaryWriter _bw)
        {
            base.write(_bw);
            StreamUtils.Write(_bw, _pos);
            ((BinaryWriter)_bw).Write(_set);
            ((BinaryWriter)_bw).Write(_priority);
            ((BinaryWriter)_bw).Write((int)_mode);
            ((BinaryWriter)_bw).Write(_names.Count);
            foreach (var name in _names)
                ((BinaryWriter)_bw).Write(name);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (!ConnectionManager.Instance.IsServer)
                return;
            if (Sender == null) return;
            NodeConfig config = null;
            int containers = 0;
            if (RemoteGuard.TryAuthorize(Sender, _pos, new[] { NodeKind.Interface, NodeKind.DriveCabinet }, out var user, out string reason))
            {
                if (_set)
                {
                    if (_priority < ProviderRouting.MinPriority || _priority > ProviderRouting.MaxPriority
                        || !System.Enum.IsDefined(typeof(FilterMode), _mode))
                        reason = "Invalid routing settings; refresh and try again.";
                    else
                        RoutingSettingsService.TryApply(user, _pos, new NodeConfig(_priority, new ItemFilter(_mode, _names)), out reason);
                }
                if (reason == null || reason.Length == 0)
                    RoutingSettingsService.TryRead(user, _pos, out config, out containers, out reason);
            }
            Sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscInterfaceState>()
                .Setup(_pos, config, containers, reason));
        }
    }

    // Server -> client: current interface settings.
    [Preserve]
    public class NetPackageRscInterfaceState : NetPackage
    {
        private Vector3i _pos;
        private NodeConfig _config;
        private int _containers;
        private string _error;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageRscInterfaceState Setup(Vector3i pos, NodeConfig config, int containers, string error)
        {
            _pos = pos;
            _config = config;
            _containers = containers;
            _error = error;
            return this;
        }

        public override void read(PooledBinaryReader _br)
        {
            _pos = StreamUtils.ReadVector3i(_br);
            _error = _br.ReadBoolean() ? _br.ReadString() : null;
            _containers = _br.ReadInt32();
            int priority = _br.ReadInt32();
            var mode = (FilterMode)_br.ReadInt32();
            int n = _br.ReadInt32();
            var names = new List<string>();
            for (int i = 0; i < n && i < 4096; i++)
                names.Add(_br.ReadString());
            _config = _error != null ? null
                : new NodeConfig(Mathf.Clamp(priority, ProviderRouting.MinPriority, ProviderRouting.MaxPriority),
                    new ItemFilter(mode, names));
        }

        public override void write(PooledBinaryWriter _bw)
        {
            base.write(_bw);
            StreamUtils.Write(_bw, _pos);
            ((BinaryWriter)_bw).Write(_error != null);
            if (_error != null)
                ((BinaryWriter)_bw).Write(_error);
            ((BinaryWriter)_bw).Write(_containers);
            var config = _config ?? NodeConfig.Default;
            ((BinaryWriter)_bw).Write(config.Priority);
            ((BinaryWriter)_bw).Write((int)config.Filter.Mode);
            ((BinaryWriter)_bw).Write(config.Filter.Names.Count);
            foreach (var name in config.Filter.Names)
                ((BinaryWriter)_bw).Write(name);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks) =>
            ClientSession.OnInterfaceState(_pos, _config, _containers, _error);
    }
}
