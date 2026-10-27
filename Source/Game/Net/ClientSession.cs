using System.Collections.Generic;
using RefinedStorageControl.View;
using RefinedStorageControl.Game.Crafting;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Storage;
using UnityEngine;

namespace RefinedStorageControl.Game.Net
{
    // Client-side state for the open terminal or interface window. Stores run
    // one stack at a time: the stack leaves the backpack, the server answers
    // with whatever it did not accept, and a budget answer puts the slot back at
    // the front of the line for a short retry. Returned items that no longer
    // fit are dropped at the player's feet rather than lost.
    internal static class ClientSession
    {
        private const float RetryDelay = 0.3f;

        private sealed class InFlight
        {
            public int Id;
            public int Slot;
            public StoreLine Line;
        }
        private sealed class StoreLine
        {
            public int Id, Slot, Count;
            public ItemKey Key;
        }

        // Terminal
        public static Vector3i? TerminalPos { get; private set; }
        public static List<TransferService.Entry> Entries { get; private set; } = new List<TransferService.Entry>();
        public static string Error { get; private set; }
        public static string Status { get; set; } = "";
        public static int Version { get; private set; }

        public static string TransferDetails { get; private set; } = "";
        private static TransferSummary _batch;
        private static int _generation, _batchGeneration;
        private static readonly LinkedList<StoreLine> StoreQueue = new LinkedList<StoreLine>();
        private static InFlight _inFlight;
        private static int _nextId = 1;
        private static float _nextAttempt;

        public static int Pending => StoreQueue.Count + (_inFlight != null ? 1 : 0);

        // Interface
        public static Vector3i? InterfacePos { get; private set; }
        public static NodeConfig InterfaceConfig { get; private set; } = NodeConfig.Default;
        public static int InterfaceContainers { get; private set; }
        public static string InterfaceError { get; private set; }
        public static int InterfaceVersion { get; private set; }

        private static EntityPlayerLocal Player => GameManager.Instance.World?.GetPrimaryPlayer();

        public static void OpenTerminal(Vector3i pos)
        {
            TerminalPos = pos;
            _generation++; TransferDetails = "";
            Entries = new List<TransferService.Entry>();
            Error = "Loading...";
            Status = "";
            Version++;
            RequestList();
        }

        public static void CloseTerminal()
        {
            TerminalPos = null;
            CancelQueued("action cancelled: terminal closed"); // in-flight items still return via OnGive
        }

        public static void RequestList()
        {
            if (TerminalPos.HasValue)
                ConnectionManager.Instance.SendToServer(
                    NetPackageManager.GetPackage<NetPackageRscTerminalQuery>().Setup(TerminalPos.Value));
        }

        public static void Take(TransferService.Entry entry, int count)
        {
            var player = Player;
            if (!TerminalPos.HasValue || player == null || Pending > 0)
                return;
            int room = new BagEndpoint(player).RoomFor(entry.Key, entry.Sample.ItemClass.MaxCount);
            if (room <= 0)
            {
                var summary = new TransferReceipt(count, 0, "backpack is full").Summary();
                Status = summary.Caption("Took");
                TransferDetails = summary.Details("Took", "From") + "\nDestination: backpack";
                return;
            }
            ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscTake>()
                .Setup(TerminalPos.Value, entry.Key, count, room));
        }

        public static void Store(IEnumerable<(int slot, ItemKey key)> slots)
        {
            if (Pending > 0 || Player == null || !TerminalPos.HasValue) return;
            _batch = new TransferSummary(); _batchGeneration = _generation;
            var bag = new BagEndpoint(Player);
            int lineId = 0;
            foreach (var s in slots)
            {
                if (s.slot < 0 || s.slot >= bag.Grid.Length || GridEndpoint.IsEmpty(bag.Grid[s.slot])) continue;
                var line = new StoreLine { Id = lineId++, Slot = s.slot, Key = s.key, Count = bag.Grid[s.slot].count };
                _batch.Add(line.Id, line.Count); StoreQueue.AddLast(line);
            }
            Status = _batch.Complete ? "Nothing to store" : "Storing...";
            TransferDetails = "";
        }

        private static void FinishLine(StoreLine line, int moved, string reason, System.Collections.Generic.IEnumerable<TransferDestination> routes = null)
        {
            _batch?.Finish(line.Id, moved, reason, routes);
            if (_batch?.Complete == true && TerminalPos.HasValue && _batchGeneration == _generation)
            { Status = _batch.Caption("Stored"); TransferDetails = _batch.Details("Stored", "To"); }
        }
        private static void CancelQueued(string reason)
        {
            while (StoreQueue.Count > 0)
            {
                var line = StoreQueue.First.Value; StoreQueue.RemoveFirst(); FinishLine(line, 0, reason);
            }
        }

        // Runs every frame on clients (GameManager.Update hook).
        public static void Tick()
        {
            if (_inFlight != null || StoreQueue.Count == 0 || !TerminalPos.HasValue || Time.time < _nextAttempt)
                return;
            var player = Player;
            if (player == null)
                return;
            var bag = new BagEndpoint(player);
            while (StoreQueue.Count > 0)
            {
                var line = StoreQueue.First.Value;
                int slot = line.Slot;
                StoreQueue.RemoveFirst();
                if (slot < 0 || slot >= bag.Grid.Length || bag.SlotLocked(slot))
                { FinishLine(line, 0, "source slot changed or became locked"); continue; }
                var current = bag.KeyAt(slot);
                if (!current.HasValue || !current.Value.Equals(line.Key) || bag.Grid[slot].count != line.Count)
                { FinishLine(line, 0, "source slot changed; left untouched"); continue; }
                var stack = bag.Grid[slot];
                var item = stack.itemValue.Clone();
                int count = stack.count;
                bag.Take(slot, count);
                bag.MarkModified();
                _inFlight = new InFlight { Id = _nextId++, Slot = slot, Line = line };
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscStore>()
                    .Setup(TerminalPos.Value, _inFlight.Id, item, count));
                return;
            }
        }

        public static void OnTerminalList(Vector3i pos, string error, List<TransferService.Entry> entries)
        {
            if (TerminalPos != pos)
                return;
            Entries = entries;
            Error = error;
            Version++;
        }

        public static void OnGive(ItemValue item, int count, string message, int requestId, bool budgetLimited, TransferReceipt receipt)
        {
            var player = Player;
            string deliveryNote = null;
            bool isStoreReply = requestId >= 0 && _inFlight != null && _inFlight.Id == requestId;
            if (player != null && item != null && count > 0)
            {
                var bag = new BagEndpoint(player);
                int left = count;
                // A returned store goes back to its own slot when that is still free.
                if (isStoreReply && _inFlight.Slot < bag.Grid.Length && GridEndpoint.IsEmpty(bag.Grid[_inFlight.Slot])
                    && !bag.SlotLocked(_inFlight.Slot))
                {
                    int put = Mathf.Min(left, item.ItemClass?.MaxCount ?? left);
                    bag.Grid[_inFlight.Slot] = new ItemStack(item.Clone(), put);
                    bag.MarkModified();
                    left -= put;
                }
                if (left > 0)
                    left = bag.Insert(item, left);
                if (left > 0)
                {
                    Drops.Drop(item, left, player.GetPosition(), player.entityId);
                    deliveryNote = left + " dropped (backpack full)";
                    message = (message != null ? message + "; " : "") + deliveryNote;
                }
            }
            if (isStoreReply)
            {
                var line = _inFlight.Line;
                bool retry = false;
                if (budgetLimited && TerminalPos.HasValue && player != null && _batchGeneration == _generation)
                {
                    var bag = new BagEndpoint(player);
                    var key = line.Slot >= 0 && line.Slot < bag.Grid.Length ? bag.KeyAt(line.Slot) : null;
                    retry = key.HasValue && key.Value.Equals(line.Key) && bag.Grid[line.Slot].count == line.Count && !bag.SlotLocked(line.Slot);
                    if (retry) { StoreQueue.AddFirst(line); _nextAttempt = Time.time + RetryDelay; }
                }
                if (!retry)
                {
                    string reason = receipt?.Reason ?? message;
                    if (budgetLimited) reason = "budget retry cancelled: returned items moved or terminal closed";
                    if (deliveryNote != null) reason = (reason == null ? "" : reason + "; ") + deliveryNote;
                    FinishLine(line, receipt?.Moved ?? System.Math.Max(0, line.Count - count), reason, receipt?.Routes);
                }
                _inFlight = null;
            }
            else if (requestId < 0 && receipt != null)
            {
                var summary = receipt.Summary();
                Status = summary.Caption("Took");
                TransferDetails = summary.Details("Took", "From") + "\nDestination: backpack"
                    + (deliveryNote == null ? "" : "\n" + deliveryNote);
            }
            else if (message != null) Status = message;
            RequestList();
        }

        public static void OpenInterface(Vector3i pos)
        {
            InterfacePos = pos;
            InterfaceConfig = NodeConfig.Default;
            InterfaceError = "Loading...";
            InterfaceVersion++;
            ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscInterface>().Setup(pos, null));
        }

        public static void SetInterface(NodeConfig config)
        {
            if (!InterfacePos.HasValue)
                return;
            InterfaceConfig = config; // optimistic; the server's answer replaces it
            InterfaceVersion++;
            ConnectionManager.Instance.SendToServer(
                NetPackageManager.GetPackage<NetPackageRscInterface>().Setup(InterfacePos.Value, config));
        }

        public static void OnInterfaceState(Vector3i pos, NodeConfig config, int containers, string error)
        {
            if (InterfacePos != pos)
                return;
            InterfaceError = error;
            if (config != null)
                InterfaceConfig = config;
            InterfaceContainers = containers;
            InterfaceVersion++;
        }

        // Drive cabinet
        public static Vector3i? CabinetPos { get; private set; }
        public static CabinetView Cabinet { get; private set; } = new CabinetView();
        public static string CabinetStatus { get; set; } = "";
        public static int CabinetVersion { get; private set; }

        public static void OpenCabinet(Vector3i pos)
        {
            CabinetPos = pos;
            Cabinet = new CabinetView { Error = "Loading..." };
            CabinetStatus = "";
            CabinetVersion++;
            SendCabinet(CabinetAction.Query);
        }

        public static void CloseCabinet() => CabinetPos = null;

        internal static void SendCabinet(CabinetAction action, int slot = -1, string target = null,
            Access.DigitalPermission perms = Access.DigitalPermission.None, ItemValue item = null)
        {
            if (CabinetPos.HasValue)
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscCabinet>()
                    .Setup(CabinetPos.Value, action, slot, target, perms, item));
        }

        // DISK-09 pickup check on clients: the last known "has disks" answer per
        // cabinet, trusted for a few seconds.
        private const float KnownCabinetSeconds = 5f;
        private static readonly Dictionary<Vector3i, (bool loaded, float time)> KnownCabinets =
            new Dictionary<Vector3i, (bool, float)>();

        public static bool? CabinetLoaded(Vector3i pos) =>
            KnownCabinets.TryGetValue(pos, out var known) && Time.time - known.time <= KnownCabinetSeconds
                ? known.loaded
                : (bool?)null;

        public static void ProbeCabinet(Vector3i pos) =>
            ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscCabinet>()
                .Setup(pos, CabinetAction.Query));

        public static void OnCabinetState(Vector3i pos, string message, CabinetView view)
        {
            if (view.Error == null)
                KnownCabinets[pos] = (System.Array.Exists(view.Slots, s => s.Present), Time.time);
            if (CabinetPos != pos)
                return;
            Cabinet = view;
            if (message != null)
                CabinetStatus = message;
            CabinetVersion++;
        }

        // Terminal crafting
        public static List<CraftOption> CraftOptions { get; private set; } = new List<CraftOption>();
        public static string CraftError { get; private set; }
        public static int CraftVersion { get; private set; }
        private static List<CraftPendingView> _craftPending = new List<CraftPendingView>();
        private static float _craftPendingAt;

        // Countdowns aged by the time since the server sent them.
        public static List<CraftPendingView> CraftPending
        {
            get
            {
                float age = Time.time - _craftPendingAt;
                var list = new List<CraftPendingView>(_craftPending.Count);
                foreach (var p in _craftPending)
                    list.Add(new CraftPendingView { Id = p.Id, Item = p.Item, Crafts = p.Crafts, SecondsLeft = Mathf.Max(0f, p.SecondsLeft - age) });
                return list;
            }
        }

        public static void SendCraft(CraftAction action, int recipeIndex = -1, string itemName = null, int crafts = 0, int requestId = 0)
        {
            if (!TerminalPos.HasValue)
                return;
            if (action == CraftAction.List && CraftOptions.Count == 0)
                CraftError = "Loading...";
            ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscCraft>()
                .Setup(TerminalPos.Value, action, recipeIndex, itemName, crafts, requestId));
        }

        public static void OnCraftState(Vector3i pos, string error, string message, List<CraftOption> options,
            List<CraftPendingView> pending)
        {
            if (TerminalPos != pos)
            {
                // A notice about a request or job while the terminal is closed.
                var player = Player;
                if (message != null && player != null)
                    GameManager.ShowTooltip(player, message);
                return;
            }
            if (options != null)
            {
                CraftOptions = options;
                CraftError = error;
            }
            else if (error != null)
                CraftError = error;
            if (pending != null)
            {
                _craftPending = pending;
                _craftPendingAt = Time.time;
            }
            if (message != null)
                Status = message;
            CraftVersion++;
        }

        public static void Reset()
        {
            CraftOptions = new List<CraftOption>();
            _craftPending = new List<CraftPendingView>();
            CabinetPos = null;
            KnownCabinets.Clear();
            TerminalPos = null;
            InterfacePos = null;
            StoreQueue.Clear();
            _inFlight = null;
            _batch = null; TransferDetails = "";
            Entries = new List<TransferService.Entry>();
        }
    }
}
