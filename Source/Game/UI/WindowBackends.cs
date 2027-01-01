using System.Collections.Generic;
using RefinedStorageControl.Game.Crafting;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Storage;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Game.UI
{
    // The windows talk to one of these. The host calls the transfer service
    // directly; a co-op client goes through ClientSession and network packages.
    internal interface ITerminalBackend
    {
        void Open(Vector3i pos);
        void Close();
        void Refresh();
        int Version { get; }
        List<TransferService.Entry> Entries { get; }
        string Error { get; }
        string Status { get; }
        string TransferDetails { get; }
        int Pending { get; }
        void Take(TransferService.Entry entry, int count);
        void Store(List<(int slot, ItemKey key, int count)> slots);
    }

    internal sealed class HostTerminalBackend : ITerminalBackend
    {
        private readonly EntityPlayerLocal _player;
        private Vector3i _pos;
        private TransferSummary _batch;
        private bool _closed;

        public HostTerminalBackend(EntityPlayerLocal player) => _player = player;

        private static PlatformUserIdentifierAbs User => Platform.PlatformManager.InternalLocalUserIdentifier;

        public int Version { get; private set; }
        public List<TransferService.Entry> Entries { get; private set; } = new List<TransferService.Entry>();
        public string Error { get; private set; }
        public string Status { get; private set; } = "";
        public string TransferDetails { get; private set; } = "";
        public int Pending => TransferQueue.PendingFor(User);

        public void Open(Vector3i pos)
        {
            _pos = pos;
            _closed = false;
            Status = ""; TransferDetails = "";
            Refresh();
        }

        public void Close()
        {
            _closed = true;
        }

        public void Refresh()
        {
            if (TransferService.TryList(User, _pos, out var entries, out string reason))
            {
                Entries = entries;
                Error = null;
            }
            else
            {
                Entries = new List<TransferService.Entry>();
                Error = reason;
            }
            Version++;
        }

        public void Take(TransferService.Entry entry, int count)
        {
            if (_batch != null && !_batch.Complete) return;
            var result = TransferService.Withdraw(User, _pos, entry.Key, count, new BagEndpoint(_player));
            var summary = result.Receipt(count).Summary();
            Status = summary.Caption("Took");
            TransferDetails = summary.Details("Took", "From") + "\nDestination: backpack";
            Refresh();
        }

        public void Store(List<(int slot, ItemKey key, int count)> slots)
        {
            if (_batch != null && !_batch.Complete) return;
            var bag = new BagEndpoint(_player);
            var batch = _batch = new TransferSummary();
            foreach (var (slot, key, wanted) in slots)
            {
                if (slot < 0 || slot >= bag.Grid.Length || GridEndpoint.IsEmpty(bag.Grid[slot])) continue;
                int held = bag.Grid[slot].count, count = System.Math.Min(wanted, held);
                batch.Add(slot, count);
                TransferQueue.EnqueueDeposit(User, _pos, bag, slot, key, held, count,
                    () => !_closed && GameManager.Instance.World != null && UnityEngine.Vector3.Distance(_player.position, _pos.ToVector3() + UnityEngine.Vector3.one * .5f) <= 8
                        && Topology.RscBlocks.TryGetRole(GameManager.Instance.World.GetBlock(_pos).Block, out var kind, out _) && kind == Core.NodeKind.Terminal,
                    result =>
                    {
                        batch.Finish(slot, result.Moved, result.Reason, result.Routes);
                        if (batch.Complete)
                        {
                            Status = batch.Caption("Stored");
                            TransferDetails = batch.Details("Stored", "To");
                        }
                    });
            }
            Status = batch.Complete ? "Nothing to store" : "Storing...";
            TransferDetails = "";
        }
    }

    internal sealed class ClientTerminalBackend : ITerminalBackend
    {
        public int Version => ClientSession.Version;
        public List<TransferService.Entry> Entries => ClientSession.Entries;
        public string Error => ClientSession.TransferProblem ?? ClientSession.Error;
        public string Status => ClientSession.Status;
        public string TransferDetails => ClientSession.TransferDetails;
        public int Pending => ClientSession.Pending;

        public void Open(Vector3i pos) => ClientSession.OpenTerminal(pos);
        public void Close() => ClientSession.CloseTerminal();
        public void Refresh() => ClientSession.RequestList();
        public void Take(TransferService.Entry entry, int count) => ClientSession.Take(entry, count);

        public void Store(List<(int slot, ItemKey key, int count)> slots)
        {
            ClientSession.Store(slots);
        }
    }

    // Terminal crafting, host or client.
    internal interface ICraftBackend
    {
        int Version { get; }
        List<CraftOption> Options { get; }
        string Error { get; }
        List<CraftPendingView> Pending { get; }
        string Status { get; }
        // The key of the only station to order from, or 0 for the best of all.
        long Station { get; set; }
        void List();
        void Request(CraftOption option, int crafts);
        void Cancel(int requestId);
        void Poll();
    }

    internal sealed class HostCraftBackend : ICraftBackend
    {
        private readonly EntityPlayerLocal _player;
        private readonly Vector3i _pos;

        public HostCraftBackend(EntityPlayerLocal player, Vector3i pos)
        {
            _player = player;
            _pos = pos;
        }

        private static PlatformUserIdentifierAbs User => Platform.PlatformManager.InternalLocalUserIdentifier;

        public int Version { get; private set; }
        public List<CraftOption> Options { get; private set; } = new List<CraftOption>();
        public string Error { get; private set; }
        public List<CraftPendingView> Pending => CraftService.PendingFor(User);
        public string Status { get; private set; }
        public long Station { get; set; }

        public void List()
        {
            CraftService.List(User, _player, _pos, out var options, out string reason, Station);
            Options = options;
            Error = reason;
            Version++;
        }

        public void Request(CraftOption option, int crafts)
        {
            CraftService.Request(User, _player, _pos, option.RecipeIndex, option.Output.ItemClass.GetItemName(), crafts,
                out string message, only: Station);
            Status = message;
            List();
        }

        public void Cancel(int requestId)
        {
            CraftService.Cancel(User, requestId, out string message);
            Status = message;
            List();
        }

        public void Poll()
        {
        }
    }

    internal sealed class ClientCraftBackend : ICraftBackend
    {
        public int Version => ClientSession.CraftVersion;
        public List<CraftOption> Options => ClientSession.CraftOptions;
        public string Error => ClientSession.CraftError;
        public List<CraftPendingView> Pending => ClientSession.CraftPending;
        public long Station { get; set; }
        public string Status => null; // replies land in the terminal status line

        public void List() => ClientSession.SendCraft(CraftAction.List, station: Station);

        public void Request(CraftOption option, int crafts) =>
            ClientSession.SendCraft(CraftAction.Request, option.RecipeIndex, option.Output.ItemClass.GetItemName(), crafts, station: Station);

        public void Cancel(int requestId) => ClientSession.SendCraft(CraftAction.Cancel, requestId: requestId);

        public void Poll() => ClientSession.SendCraft(CraftAction.Status);
    }

    internal interface ICabinetBackend
    {
        void Open(Vector3i pos);
        void Close();
        void Refresh();
        CabinetView View { get; }
        string Status { get; }
        int Version { get; }
        void Insert(int bagSlot, int preferredSlot);
        void Remove(int slot);
        void SetPermissions(int slot, string playerId, Access.DigitalPermission perms);
        void Transfer(int slot, string playerId);
    }

    internal sealed class HostCabinetBackend : ICabinetBackend
    {
        private readonly EntityPlayerLocal _player;
        private Vector3i _pos;

        public HostCabinetBackend(EntityPlayerLocal player) => _player = player;

        private static PlatformUserIdentifierAbs User => Platform.PlatformManager.InternalLocalUserIdentifier;

        public CabinetView View { get; private set; } = new CabinetView();
        public string Status { get; private set; } = "";
        public int Version { get; private set; }

        public void Open(Vector3i pos)
        {
            _pos = pos;
            Status = "";
            Refresh();
        }

        public void Close()
        {
        }

        public void Refresh()
        {
            View = CabinetService.BuildView(User, _pos);
            Version++;
        }

        public void Insert(int bagSlot, int preferredSlot)
        {
            var bag = new BagEndpoint(_player);
            if (bagSlot < 0 || bagSlot >= bag.Grid.Length || bag.SlotLocked(bagSlot) || GridEndpoint.IsEmpty(bag.Grid[bagSlot]))
                return;
            var item = bag.Grid[bagSlot].itemValue.Clone();
            // Validate before touching the backpack; the service only fails before
            // it changes anything, so the item stays put on refusal.
            string error = CabinetService.InsertDisk(User, _pos, preferredSlot, item, out int slot);
            if (error == null)
            {
                bag.Take(bagSlot, 1);
                bag.MarkModified();
            }
            Finish(error ?? "Disk inserted in slot " + (slot + 1));
        }

        public void Remove(int slot)
        {
            if (!SelectionMatches(slot)) return;
            string error = CabinetService.RemoveDisk(User, _pos, slot, out var item);
            if (error == null)
            {
                int left = new BagEndpoint(_player).Insert(item, 1);
                if (left > 0)
                    Drops.Drop(item, left, _player.GetPosition(), _player.entityId);
            }
            Finish(error ?? "Disk removed");
        }

        public void SetPermissions(int slot, string playerId, Access.DigitalPermission perms)
        {
            if (SelectionMatches(slot)) Finish(CabinetService.SetPermissions(User, _pos, slot, playerId, perms) ?? "");
        }

        public void Transfer(int slot, string playerId)
        {
            if (SelectionMatches(slot)) Finish(CabinetService.TransferOwnership(User, _pos, slot, playerId) ?? "Ownership transferred");
        }

        private bool SelectionMatches(int slot)
        {
            var store = DiskFile.Store;
            if (store != null && slot >= 0 && slot < View.Slots.Length && View.Slots[slot].DiskId != System.Guid.Empty
                && store.Slots(Topology.RscBlocks.ToNodeId(_pos).Value)[slot] == View.Slots[slot].DiskId) return true;
            Finish("The selected disk changed or Configure access is unavailable; refresh and try again.");
            return false;
        }

        private void Finish(string status)
        {
            Status = status;
            Refresh();
        }
    }

    internal sealed class ClientCabinetBackend : ICabinetBackend
    {
        private readonly EntityPlayerLocal _player;

        public ClientCabinetBackend(EntityPlayerLocal player) => _player = player;

        public CabinetView View => ClientSession.Cabinet;
        public string Status => ClientSession.CabinetStatus;
        public int Version => ClientSession.CabinetVersion;

        public void Open(Vector3i pos) => ClientSession.OpenCabinet(pos);
        public void Close() => ClientSession.CloseCabinet();
        public void Refresh() => ClientSession.SendCabinet(CabinetAction.Query);

        public void Insert(int bagSlot, int preferredSlot) => ClientSession.InsertCabinet(bagSlot, preferredSlot);

        public void Remove(int slot) => ClientSession.SendCabinet(CabinetAction.Remove, slot);

        public void SetPermissions(int slot, string playerId, Access.DigitalPermission perms) =>
            ClientSession.SendCabinet(CabinetAction.SetPermissions, slot, playerId, perms);

        public void Transfer(int slot, string playerId) =>
            ClientSession.SendCabinet(CabinetAction.Transfer, slot, playerId);
    }

    internal interface IInterfaceBackend
    {
        void Open(Vector3i pos);
        NodeConfig Config { get; }
        int Containers { get; }
        string Error { get; }
        int Version { get; }
        void Apply(NodeConfig config);
    }

    internal sealed class HostInterfaceBackend : IInterfaceBackend
    {
        private Vector3i _pos;
        private static PlatformUserIdentifierAbs User => Platform.PlatformManager.InternalLocalUserIdentifier;
        public NodeConfig Config { get; private set; } = NodeConfig.Default;
        public int Containers { get; private set; }
        public string Error { get; private set; }
        public int Version { get; private set; }

        public void Open(Vector3i pos)
        {
            _pos = pos;
            Read();
        }

        private bool InReach()
        {
            var player = GameManager.Instance.World?.GetPrimaryPlayer();
            return player != null && UnityEngine.Vector3.Distance(player.position,
                _pos.ToVector3() + UnityEngine.Vector3.one * .5f) <= 8;
        }

        private void Read()
        {
            string reason = "Move within 8 blocks of the device and reopen settings.";
            NodeConfig config = null;
            int containers = 0;
            if (InReach()) RoutingSettingsService.TryRead(User, _pos, out config, out containers, out reason);
            Config = config ?? NodeConfig.Default;
            Containers = containers;
            Error = reason;
            Version++;
        }

        public void Apply(NodeConfig config)
        {
            string reason = "Move within 8 blocks of the device and reopen settings.";
            bool applied = InReach() && RoutingSettingsService.TryApply(User, _pos, config, out reason);
            Read();
            if (!applied) Error = reason;
        }
    }

    internal sealed class ClientInterfaceBackend : IInterfaceBackend
    {
        public void Open(Vector3i pos) => ClientSession.OpenInterface(pos);
        public NodeConfig Config => ClientSession.InterfaceConfig;
        public int Containers => ClientSession.InterfaceContainers;
        public string Error => ClientSession.InterfaceError;
        public int Version => ClientSession.InterfaceVersion;
        public void Apply(NodeConfig config) => ClientSession.SetInterface(config);
    }
}
