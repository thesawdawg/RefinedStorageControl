using System;
using System.Linq;
using System.Collections.Generic;
using RefinedStorageControl.View;
using RefinedStorageControl.Game.Crafting;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Storage;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Loadouts;
using UnityEngine;

namespace RefinedStorageControl.Game.Net
{
    // Client-side state for the open terminal or interface window. Stores run
    // one stack at a time: the stack leaves the backpack, the server answers
    // with whatever it did not accept, and a budget answer puts the slot back at
    // the front of the line for a short retry. All returns and Take replies use
    // retained no-drop placement and block new work until fully applied.
    internal static class ClientSession
    {
        private const float RetryDelay = 0.3f;

        private sealed class InFlight
        {
            public long Id;
            public int Slot;
            public StoreLine Line;
        }
        private sealed class StoreLine
        {
            public int Id, Slot, Count;
            public int Held; // the whole stack in the slot; Count of it are stored
            public ItemKey Key;
            public Guid SupplyPermit;
        }

        // Terminal
        public static Vector3i? TerminalPos { get; private set; }
        public static List<TransferService.Entry> Entries { get; private set; } = new List<TransferService.Entry>();
        public static string Error { get; private set; }
        public static string Status { get; set; } = "";
        internal static string SupplyStatus { get; private set; } = "";
        public static int Version { get; private set; }

        public static string TransferDetails { get; private set; } = "";
        public static string TransferProblem { get; private set; }
        private static TransferSummary _batch;
        private static int _generation, _batchGeneration;
        private static readonly LinkedList<StoreLine> StoreQueue = new LinkedList<StoreLine>();
        private static InFlight _inFlight;
        private static long _nextId = 1;
        private static Guid _transferEpoch = Guid.NewGuid();
        private static TransferReplyGuard _replyGuard;
        private static TerminalResumeCandidate _resume;
        private static CabinetResumeCandidate _cabinetResume;
        private static Guid _resumeToken;
        private static byte[] _resumeDigest;
        private static ResumeReplyInbox _resumeInbox;
        private static double _nextResumeRetry;
        public static string RecoveryStatus { get; private set; } = "";
        private sealed class DeferredReply
        {
            public ItemValue Item;
            public int Count;
            public string Message;
            public long Id;
            public bool Budget;
            public TransferReceipt Receipt;
            public Guid Epoch;
        }
        private static DeferredReply _deferredReply;
        private sealed class RetainedTake
        {
            public ItemValue Item;
            public Guid Epoch;
            public long Id;
            public TransferReceipt Receipt;
            public RetainedDelivery Delivery;
            public bool Faulted;
            public bool Store;
            public bool Budget;
            public string Message;
        }
        private static RetainedTake _retainedTake;
        private static float _nextAttempt;
        private static bool _recoveryReady, _evidenceNoticeShown;
        private static Guid _recoveryWorld;
        private static double _recoveryAt, _nextRecoveryQuery;
        private static string _recoveryError = "Checking host recovery storage; try again shortly.";

        public static void OnRecoveryState(bool ready, Guid world, string error)
        {
            if (_recoveryWorld != Guid.Empty && world != _recoveryWorld)
            { _recoveryReady = false; _recoveryError = "Host world identity changed; reconnect before transferring items."; return; }
            _recoveryWorld = world;
            if (world != Guid.Empty) ClientEvidenceFile.Open(world);
            if (!_evidenceNoticeShown && ClientEvidenceFile.Notice != null)
            { Status = CabinetStatus = ClientEvidenceFile.Notice; _evidenceNoticeShown = true; }
            _recoveryReady = ready && world != Guid.Empty && string.IsNullOrEmpty(error);
            _recoveryAt = Time.realtimeSinceStartupAsDouble;
            _recoveryError = _recoveryReady ? null : (string.IsNullOrEmpty(error) ? "Host recovery storage is unavailable." : error);
            TransferProblem = !_recoveryReady ? _recoveryError : !ClientEvidenceFile.CanBegin
                ? ClientEvidenceFile.Error ?? "Client evidence near capacity; use Recovery -> Maintain logs, or preserve it, raise ClientRecoveryFileMb and reconnect." : null;
            if (TransferProblem != null) Status = CabinetStatus = TransferProblem;
        }

        private static bool RequireRecovery()
        {
            if (_recoveryReady && Time.realtimeSinceStartupAsDouble - _recoveryAt <= 6)
            {
                if (ClientEvidenceFile.CanBegin) return true;
                EvidenceFailed(); return false;
            }
            TransferProblem = _recoveryError ?? "Checking host recovery storage; try again shortly.";
            Status = CabinetStatus = TransferProblem;
            TransferDetails = "";
            return false;
        }


        private static void EvidenceFailed()
        {
            TransferProblem = ClientEvidenceFile.Error ?? "Client evidence near capacity; use Recovery -> Maintain logs, or preserve it, raise ClientRecoveryFileMb and reconnect.";
            Status = CabinetStatus = TransferProblem;
            TransferDetails = "";
        }

        public static int Pending => StoreQueue.Count + (_replyGuard != null && !_replyGuard.Consumed ? 1 : 0) + (_cabinetFlight != null ? 1 : 0)
            + (_resume != null || _cabinetResume != null ? 1 : 0) + (_retainedTake != null ? 1 : 0);

        private static bool HasEmptyDiskSlot()
        {
            if (Player == null) return false;
            var bag = new BagEndpoint(Player);
            for (int slot = 0; slot < bag.Grid.Length; slot++)
                if (!bag.SlotLocked(slot) && GridEndpoint.IsEmpty(bag.Grid[slot])) return true;
            return false;
        }

        public static void ResumeCabinet(Guid epoch)
        {
            if (Pending > 0 || !RecoveryPlayerAvailable || !RequireRecovery())
            { RecoveryStatus = "Finish the current action and wait for recovery readiness before resuming."; return; }
            var candidate = ClientEvidenceFile.CabinetCandidate(epoch);
            if (candidate == null || epoch == _transferEpoch)
            { RecoveryStatus = "No safe unreplied disk exchange matches the current backpack. No items changed."; return; }
            if (candidate.InsertKey.HasValue && !DiskItems.TryGetTier(ItemKeys.ToItemValue(candidate.InsertKey.Value), out _))
            { RecoveryStatus = "The original item is not an available storage disk; preserve the evidence."; return; }
            if (!HasEmptyDiskSlot())
            { RecoveryStatus = "The recorded backpack has no unlocked empty slot for a possible disk return. This snapshot cannot be resumed safely."; return; }
            var digest = ClientEvidenceFile.CurrentBackpackDigest();
            _cabinetResume = candidate; _resumeToken = Guid.NewGuid(); _nextResumeRetry = 0;
            _resumeInbox = new ResumeReplyInbox(_resumeToken, _recoveryWorld, candidate.Epoch, candidate.Id);
            RecoveryStatus = "Requesting the original disk exchange reply. Do not move backpack items.";
            _resumeDigest = digest;
            RetryPendingResume();
        }

        private static void RetryPendingResume()
        {
            if ((_resume == null && _cabinetResume == null) || _resumeToken == Guid.Empty || _resumeDigest == null || !RecoveryPlayerAvailable) return;
            if (_resumeInbox != null && _resumeInbox.HasObservation) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < _nextResumeRetry) return;
            _nextResumeRetry = now + 3;
            try
            {
                if (!System.Linq.Enumerable.SequenceEqual(_resumeDigest, ClientEvidenceFile.CurrentBackpackDigest())) return;
                Guid epoch = _resume != null ? _resume.Epoch : _cabinetResume.Epoch;
                long id = _resume != null ? _resume.Id : _cabinetResume.Id;
                string op = _resume != null ? _resume.Operation : _cabinetResume.Operation;
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscResumeReply>()
                    .Setup(_resumeToken, _recoveryWorld, epoch, id, op, _resumeDigest));
            }
            catch (Exception e) { RscLog.Warning("Pending recovery dispatch remains uncertain: " + e.Message); }
        }

        public static void OnResumedReply(Guid token, Guid world, Guid epoch, long id, byte[] payload)
        {
            if (_resumeInbox == null || world != _recoveryWorld || world != ClientEvidenceFile.WorldId) return;
            var observed = _resumeInbox.Observe(token, world, epoch, id, payload);
            if (observed == ResumeReplyObservation.Conflict)
                RecoveryStatus = "Conflicting or invalid recovery responses. Delivery is held; preserve evidence and do not refund or retry.";
            else if (observed == ResumeReplyObservation.Accepted && !RecoveryPlayerAvailable)
                RecoveryStatus = "Original recovery response retained while the player/backpack is unavailable. Waiting to recheck evidence; no new grant will be requested.";
            ApplyPendingResume();
        }

        private static bool ApplyPendingResume()
        {
            var inbox = _resumeInbox;
            if (inbox == null || !inbox.TryTake(RecoveryPlayerAvailable, ClientEvidenceFile.WorldId, out var payload)) return false;
            _resumeInbox = null;
            if (_cabinetResume != null) OnResumedCabinet(inbox.Token, inbox.World, inbox.Epoch, inbox.Id, payload);
            else OnResumedTerminal(inbox.Token, inbox.World, inbox.Epoch, inbox.Id, payload);
            return true;
        }

        private static void OnResumedCabinet(Guid token, Guid world, Guid epoch, long id, byte[] payload)
        {
            var candidate = _cabinetResume;
            if (candidate == null || token != _resumeToken || world != _recoveryWorld || world != ClientEvidenceFile.WorldId
                || epoch != candidate.Epoch || id != candidate.Id) return;
            _cabinetResume = null; _resumeToken = Guid.Empty;
            if (payload.Length == 0)
            { RecoveryStatus = "Disk reply unavailable/claimed, or join backpack/saved disk state did not match. No cabinet action or refund was repeated."; return; }
            try
            {
                var current = Player == null ? null : ClientEvidenceFile.CabinetCandidate(epoch);
                if (current == null || current.Id != candidate.Id || current.Operation != candidate.Operation || current.InsertKey != candidate.InsertKey
                    || current.Disk != candidate.Disk || current.X != candidate.X || current.Y != candidate.Y || current.Z != candidate.Z
                    || current.CabinetSlot != candidate.CabinetSlot || current.SourceSlot != candidate.SourceSlot || !HasEmptyDiskSlot())
                { RecoveryStatus = "Backpack/evidence changed while waiting. The one-time disk grant is uncertain; preserve evidence and do not refund."; return; }
                var reply = new NetPackageRscCabinetState(); reply.ReadRecoveryPayload(payload);
                var guard = candidate.Guard(); var pos = new Vector3i(candidate.X, candidate.Y, candidate.Z);
                if (!reply.MatchesRecovery(guard, pos, world))
                { RecoveryStatus = "Disk reply failed identity/world checks. No item delivered; preserve both logs."; return; }
                // A historical result must never replace the currently authorized cabinet view.
                _cabinetFlight = new CabinetFlight { Guard = guard, Pos = pos, Generation = -1 };
                reply.ProcessPackage(GameManager.Instance.World, GameManager.Instance);
                RecoveryStatus = guard.Consumed && _retainedTake == null && ClientEvidenceFile.Error == null
                    ? "Original cabinet exchange reply applied once. No install/remove was repeated; cabinet details refresh with current permissions."
                    : "Disk delivery could not be confirmed. Preserve evidence; no speculative refund or retry.";
            }
            catch (Exception e)
            { RecoveryStatus = "Disk recovery failed; preserve evidence and do not automatically retry/refund."; RscLog.Warning(RecoveryStatus + " " + e.Message); }
        }

        public static void ResumeTerminal(Guid epoch)
        {
            if (Pending > 0 || !RecoveryPlayerAvailable || !RequireRecovery())
            { RecoveryStatus = "Finish the current action and wait for recovery readiness before resuming."; return; }
            var candidate = ClientEvidenceFile.ResumeCandidate(epoch);
            if (candidate == null || epoch == _transferEpoch)
            { RecoveryStatus = "No safe unreplied terminal request matches the current backpack. No items changed."; return; }
            var sample = ItemKeys.ToItemValue(candidate.Key);
            if (sample?.ItemClass == null || new BagEndpoint(Player).RoomFor(candidate.Key, sample.ItemClass.MaxCount) < candidate.Count)
            { RecoveryStatus = "Leave room for the full original request before resuming; recovered items will not be dropped."; return; }
            var digest = ClientEvidenceFile.CurrentBackpackDigest();
            _resume = candidate; _resumeToken = Guid.NewGuid(); _nextResumeRetry = 0;
            _resumeInbox = new ResumeReplyInbox(_resumeToken, _recoveryWorld, candidate.Epoch, candidate.Id);
            RecoveryStatus = "Requesting the original terminal reply. Do not move backpack items.";
            _resumeDigest = digest;
            RetryPendingResume();
        }

        public static void OnResumedTerminal(Guid token, Guid world, Guid epoch, long id, byte[] payload)
        {
            var candidate = _resume;
            if (candidate == null || token != _resumeToken || world != _recoveryWorld || world != ClientEvidenceFile.WorldId
                || epoch != candidate.Epoch || id != candidate.Id) return;
            _resume = null; _resumeToken = Guid.Empty;
            if (payload.Length == 0)
            { RecoveryStatus = "Original reply unavailable/claimed, or join backpack did not match. Unproven startup providers, changed physical instances, connected original sessions and uncertain outcomes cannot be resumed. No refund was attempted."; return; }
            try
            {
                // Re-read durable evidence and the LIVE backpack at delivery time, not just when clicked.
                var current = Player == null ? null : ClientEvidenceFile.ResumeCandidate(epoch);
                if (current == null || current.Id != candidate.Id || current.Operation != candidate.Operation || current.Key != candidate.Key || current.Count != candidate.Count)
                { RecoveryStatus = "Backpack/evidence changed while waiting. Recovery stopped; the one-time host grant is now uncertain. Preserve evidence; do not refund."; return; }
                var sample = ItemKeys.ToItemValue(candidate.Key);
                if (sample?.ItemClass == null || new BagEndpoint(Player).RoomFor(candidate.Key, sample.ItemClass.MaxCount) < candidate.Count)
                { RecoveryStatus = "Backpack room changed. Recovery stopped without dropping items; preserve evidence for reconciliation."; return; }
                var reply = new NetPackageRscGive();
                reply.ReadRecoveryPayload(payload);
                var guard = new TransferReplyGuard(epoch, id, candidate.Key, candidate.Count, candidate.Operation == "Store");
                if (!reply.MatchesRecovery(guard))
                { RecoveryStatus = "Original reply failed identity/conservation checks. No items delivered; preserve both logs."; return; }
                _replyGuard = guard;
                _batch = null; _batchGeneration = -1; // A recovered budget refusal must never create a new store retry.
                if (candidate.Operation == "Store")
                    _inFlight = new InFlight { Id = id, Slot = candidate.Slot,
                        Line = new StoreLine { Id = 0, Slot = candidate.Slot, Key = candidate.Key, Count = candidate.Count } };
                reply.ProcessPackage(GameManager.Instance.World, GameManager.Instance);
                RecoveryStatus = guard.Consumed && ClientEvidenceFile.Error == null
                    ? "Original terminal reply applied once. Storage routing was not repeated. Native save/provider durability still requires its own checks."
                    : "Delivery could not be confirmed. Preserve evidence; no speculative refund or retry.";
            }
            catch (Exception e)
            { RecoveryStatus = "Recovery failed; preserve evidence and do not retry/refund automatically."; RscLog.Warning(RecoveryStatus + " " + e.Message); }
        }

        // Interface
        public static Vector3i? InterfacePos { get; private set; }
        public static NodeConfig InterfaceConfig { get; private set; } = NodeConfig.Default;
        public static int InterfaceContainers { get; private set; }
        public static string InterfaceError { get; private set; }
        public static int InterfaceVersion { get; private set; }

        private static EntityPlayerLocal Player => GameManager.Instance.World?.GetPrimaryPlayer();
        private static bool RecoveryPlayerAvailable
        {
            get { var grid = Player?.bag?.ItemGrid; return grid != null && grid.Length > 0; }
        }

        public static void OpenTerminal(Vector3i pos)
        {
            TerminalPos = pos;
            _generation++; TransferDetails = "";
            Entries = new List<TransferService.Entry>();
            Error = "Loading...";
            Status = ClientEvidenceFile.Notice ?? "";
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
            if (!RequireRecovery()) return;
            int room = new BagEndpoint(player).RoomFor(entry.Key, entry.Sample.ItemClass.MaxCount);
            if (room <= 0)
            {
                var summary = new TransferReceipt(count, 0, "backpack is full").Summary();
                Status = summary.Caption("Took");
                TransferDetails = summary.Details("Took", "From") + "\nDestination: backpack";
                return;
            }
            if (!BeginReply(entry.Key, count, false, out long requestId)) return;
            if (!ClientEvidenceFile.SourceObserved(_transferEpoch, requestId, "Take")) { EvidenceFailed(); return; }
            Status = "Taking..."; TransferDetails = "";
            ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscTake>()
                .Setup(TerminalPos.Value, entry.Key, count, room, _transferEpoch, requestId));
        }

        internal static bool RestockReady => Pending == 0 && RecoveryPlayerAvailable && RequireRecovery();
        internal static void TakeRestock(Vector3i pos, RestockReport view, ItemValue sample)
        {
            var player = Player;
            if (player == null || !RestockReady) return;
            TerminalPos = pos;
            int room = new BagEndpoint(player).RoomFor(view.Item.Key, sample.ItemClass.MaxCount);
            long held = LoadoutService.Backpack(player).Where(c => c.Item.Equals(view.Item)).Sum(c => c.Count);
            room = (int)Math.Min(room, Math.Max(0L, view.Target - held));
            if (!BeginReply(view.Item.Key, view.Count, false, out long requestId)) return;
            RemoteRestockClient.Bind(_transferEpoch, requestId, view);
            if (!ClientEvidenceFile.SourceObserved(_transferEpoch, requestId, "Take")) { EvidenceFailed(); return; }
            GameManager.Instance.doSendLocalPlayerData(player);
            Status = "Restocking...";
            ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscTake>()
                .Setup(pos, view.Item.Key, view.Count, room, _transferEpoch, requestId, view.Run, view.Ticket));
        }

        public static void Store(IEnumerable<(int slot, ItemKey key, int count)> slots)
        {
            if (Pending > 0 || Player == null || !TerminalPos.HasValue || !RequireRecovery()) return;
            _batch = new TransferSummary(); _batchGeneration = _generation;
            var bag = new BagEndpoint(Player);
            int lineId = 0;
            foreach (var s in slots)
            {
                if (s.slot < 0 || s.slot >= bag.Grid.Length || GridEndpoint.IsEmpty(bag.Grid[s.slot])) continue;
                int held = bag.Grid[s.slot].count;
                var line = new StoreLine { Id = lineId++, Slot = s.slot, Key = s.key, Held = held, Count = Math.Min(s.count, held) };
                _batch.Add(line.Id, line.Count); StoreQueue.AddLast(line);
            }
            Status = _batch.Complete ? "Nothing to store" : "Storing...";
            TransferDetails = "";
        }

        // A single explicit approved supply contribution uses the ordinary Store custody channel.
        // Clamp BEFORE debit; excess stays in its original slot. No automatic budget retry.
        internal static void ContributeSupply(Vector3i pos, Guid permit, LoadoutItem reference, int approved)
        {
            if (permit == Guid.Empty || reference == null || approved < 1 || !RestockReady) return;
            var bag = new BagEndpoint(Player);
            for (int slot = 0; slot < bag.Grid.Length; slot++)
            {
                if (bag.SlotLocked(slot) || !bag.KeyAt(slot).HasValue || bag.KeyAt(slot).Value != reference.Key) continue;
                int count = Math.Min(approved, bag.Grid[slot].count); if (count < 1) continue;
                TerminalPos = pos;
                if (!BeginReply(reference.Key, count, true, out long id, slot, "supply=" + permit.ToString("N"))) return;
                _batch = new TransferSummary(); _batchGeneration = _generation; _batch.Add(0, count);
                var line = new StoreLine { Id = 0, Slot = slot, Count = count, Key = reference.Key, SupplyPermit = permit };
                _inFlight = new InFlight { Id = id, Slot = slot, Line = line };
                var item = bag.Grid[slot].itemValue.Clone(); bag.Take(slot, count); bag.MarkModified();
                if (!ClientEvidenceFile.SourceObserved(_transferEpoch, id, "Store")) { EvidenceFailed(); return; }
                Status = SupplyStatus = "Contributing supplies...";
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscStore>().Setup(pos, id, item, count, _transferEpoch, permit));
                return;
            }
            Status = SupplyStatus = "No unlocked matching backpack stack. No contribution sent; approval will expire.";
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
            ApplyRetainedTake();
            RemoteRestockClient.Tick();
            if (ApplyPendingResume()) UI.XUiC_RscRecovery.RecoveryChanged();
            RetryPendingResume();
            double now = Time.realtimeSinceStartupAsDouble;
            if (Player != null && now >= _nextRecoveryQuery && (TerminalPos.HasValue || CabinetPos.HasValue || Pending > 0 || !_recoveryReady))
            {
                _nextRecoveryQuery = now + 3;
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscRecoveryQuery>());
            }
            if (_deferredCabinet != null && Player != null)
            {
                var reply = _deferredCabinet; _deferredCabinet = null;
                OnCabinetReply(reply.Pos, reply.Message, reply.View, reply.Epoch, reply.Id, reply.Action, reply.Success, reply.Item);
            }
            if (_deferredReply != null && Player != null)
            {
                var reply = _deferredReply; _deferredReply = null;
                OnGive(reply.Item, reply.Count, reply.Message, reply.Id, reply.Budget, reply.Receipt, reply.Epoch);
            }
            if (_retainedTake != null || _cabinetFlight != null || (_replyGuard != null && !_replyGuard.Consumed) || StoreQueue.Count == 0 || !TerminalPos.HasValue || Time.time < _nextAttempt)
                return;
            var player = Player;
            if (player == null)
                return;
            if (!RequireRecovery()) { CancelQueued("host recovery storage unavailable; source left untouched"); return; }
            var bag = new BagEndpoint(player);
            while (StoreQueue.Count > 0)
            {
                var line = StoreQueue.First.Value;
                int slot = line.Slot;
                StoreQueue.RemoveFirst();
                if (slot < 0 || slot >= bag.Grid.Length || bag.SlotLocked(slot))
                { FinishLine(line, 0, "source slot changed or became locked"); continue; }
                var current = bag.KeyAt(slot);
                if (!current.HasValue || !current.Value.Equals(line.Key) || bag.Grid[slot].count != line.Held)
                { FinishLine(line, 0, "source slot changed; left untouched"); continue; }
                var stack = bag.Grid[slot];
                var item = stack.itemValue.Clone();
                int count = line.Count;
                if (!BeginReply(line.Key, count, true, out long requestId, slot))
                { FinishLine(line, 0, "request identity unavailable; reopen the connection"); continue; }
                _inFlight = new InFlight { Id = requestId, Slot = slot, Line = line };
                bag.Take(slot, count);
                bag.MarkModified();
                if (!ClientEvidenceFile.SourceObserved(_transferEpoch, requestId, "Store")) { EvidenceFailed(); return; }
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscStore>()
                    .Setup(TerminalPos.Value, _inFlight.Id, item, count, _transferEpoch));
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

        private static bool BeginReply(ItemKey key, int count, bool store, out long id, int slot = -1, string detail = "")
        {
            id = 0;
            if ((_replyGuard != null && !_replyGuard.Consumed) || count <= 0 || _nextId > long.MaxValue / 2) return false;
            id = _nextId++;
            if (!ClientEvidenceFile.Prepare(_transferEpoch, id, store ? "Store" : "Take", TerminalPos.Value, key, count, slot, detail))
            { EvidenceFailed(); return false; }
            _replyGuard = new TransferReplyGuard(_transferEpoch, id, key, count, store);
            RscLog.Out("terminal request " + _transferEpoch.ToString("N") + "/" + id
                + (store ? " store " : " take ") + count + " key=" + ItemKeys.HexPrefix(key));
            return true;
        }

        public static void OnGive(ItemValue item, int count, string message, long requestId, bool budgetLimited, TransferReceipt receipt, Guid epoch)
        {
            var player = Player;
            bool terminalReply = requestId > 0;
            bool isStoreReply = terminalReply && _inFlight != null && _inFlight.Id == requestId;
            string operation = isStoreReply ? "Store" : "Take";
            if (terminalReply)
            {
                var key = item != null && !item.IsEmpty() && item.ItemClass != null ? (ItemKey?)ItemKeys.FromItemValue(item) : null;
                if (receipt == null || _replyGuard == null
                    || !_replyGuard.Matches(epoch, requestId, key, count, receipt.Requested, receipt.Moved, budgetLimited))
                { RscLog.Warning("Ignored unmatched, replayed or invalid terminal transfer reply."); return; }
                if (!ClientEvidenceFile.ReplyObserved(epoch, requestId, operation, item, count, receipt.Requested, receipt.Moved, budgetLimited))
                { EvidenceFailed(); return; }
                if (player == null)
                {
                    // A packet can arrive before the local player is available. Keep
                    // one validated reply until delivery, rather than discarding it.
                    if (_deferredReply == null)
                        _deferredReply = new DeferredReply { Item = item?.Clone(), Count = count, Message = message,
                            Id = requestId, Budget = budgetLimited, Receipt = receipt, Epoch = epoch };
                    return;
                }
                if (!_replyGuard.TryConsume(epoch, requestId, key, count, receipt.Requested, receipt.Moved, budgetLimited)) return;
                _deferredReply = null;
            }
            else { RscLog.Warning("Ignored uncorrelated inventory delivery."); return; }
            _retainedTake = new RetainedTake { Item = item, Epoch = epoch, Id = requestId, Store = isStoreReply, Budget = budgetLimited,
                Message = message, Receipt = receipt, Delivery = new RetainedDelivery(count) };
            ApplyRetainedTake();
        }

        private static void FinishStoreReturn(RetainedTake held, EntityPlayerLocal player)
        {
            var line = _inFlight.Line;
            bool retry = false;
            if (held.Receipt.Reason != null) Status = held.Message;
            if (held.Budget && line.SupplyPermit == Guid.Empty && TerminalPos.HasValue && player != null && _batchGeneration == _generation)
            {
                var bag = new BagEndpoint(player);
                var key = line.Slot >= 0 && line.Slot < bag.Grid.Length ? bag.KeyAt(line.Slot) : null;
                retry = key.HasValue && key.Value.Equals(line.Key) && bag.Grid[line.Slot].count == line.Held && !bag.SlotLocked(line.Slot);
                if (retry) { StoreQueue.AddFirst(line); _nextAttempt = Time.time + RetryDelay; }
            }
            if (!retry)
            {
                string reason = held.Receipt.Reason ?? held.Message;
                if (held.Budget) reason = "budget unavailable; contribution returned or ordinary retry cancelled";
                FinishLine(line, held.Receipt.Moved, reason, held.Receipt.Routes);
            }
            _inFlight = null;
            if (line.SupplyPermit != Guid.Empty)
                Status = SupplyStatus = "Last contribution: " + (held.Message ?? "accepted " + held.Receipt.Moved + "; returned " + (held.Receipt.Requested - held.Receipt.Moved));
        }

        private static void ApplyRetainedTake()
        {
            var held = _retainedTake; var player = Player;
            if (held == null || !RecoveryPlayerAvailable || held.Faulted) return;
            try
            {
                var bag = new BagEndpoint(player);
                int room = held.Delivery.Remaining == 0 ? 0
                    : bag.RoomFor(ItemKeys.FromItemValue(held.Item), held.Item.ItemClass.MaxCount);
                int physicalRoom = room;
                if (!held.Store) room = RemoteRestockClient.TargetRoom(held.Epoch, held.Id, room);
                if (!held.Delivery.TryApply(room, count => InsertReturn(held, bag, count)))
                {
                    Status = held.Delivery.Uncertain ? "Delivery uncertain; preserve recovery evidence and inspect inventory."
                        : room < physicalRoom && room < held.Delivery.Remaining
                            ? "Restock retained: use or move matching supplies so the pending batch fits its target."
                            : "Return/delivery retained: free backpack room for " + held.Delivery.Remaining + " items. Nothing was dropped.";
                    TransferDetails = "Delivered " + held.Delivery.Delivered + "; retained " + held.Delivery.Remaining
                        + ". New transfers remain blocked. Closing the terminal does not discard delivery.";
                    return;
                }
                // An applied observation means full bag placement, never source debit or a held reply.
                if (!ClientEvidenceFile.AppliedObserved(held.Epoch, held.Id, held.Store ? "Store" : "Take")) { held.Faulted = true; EvidenceFailed(); return; }
                _retainedTake = null;
                if (held.Store) { FinishStoreReturn(held, player); RequestList(); return; }
                RemoteRestockClient.Applied(held.Epoch, held.Id, held.Receipt.Moved);
                var summary = held.Receipt.Summary();
                Status = summary.Caption("Took");
                TransferDetails = summary.Details("Took", "From") + "\nDestination: backpack";
                RequestList();
            }
            catch (Exception e)
            {
                held.Faulted = true;
                Status = "Inventory delivery stopped; preserve recovery evidence: " + e.Message;
                RscLog.Error("retained inventory delivery failed: " + e);
            }
        }

        private static int InsertReturn(RetainedTake held, BagEndpoint bag, int count)
        {
            int left = count;
            // Preserve ordinary Store budget retries by preferring its original slot,
            // and merge contribution returns with the excess that never left that slot.
            if (held.Store && _inFlight != null)
            {
                int slot = _inFlight.Slot;
                if (slot >= 0 && slot < bag.Grid.Length && !bag.SlotLocked(slot))
                {
                    bool empty = GridEndpoint.IsEmpty(bag.Grid[slot]); var key = bag.KeyAt(slot);
                    if (empty || key.HasValue && key.Value == ItemKeys.FromItemValue(held.Item))
                    {
                        int existing = empty ? 0 : bag.Grid[slot].count;
                        int put = Math.Min(left, Math.Max(0, held.Item.ItemClass.MaxCount - existing));
                        if (put > 0)
                        {
                            if (empty) bag.Grid[slot] = new ItemStack(held.Item.Clone(), put);
                            else bag.Grid[slot].count += put;
                            left -= put; bag.MarkModified();
                        }
                    }
                }
            }
            return left > 0 ? bag.Insert(held.Item, left) : 0;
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
            InterfaceError = "Saving...";
            InterfaceVersion++;
            ConnectionManager.Instance.SendToServer(
                NetPackageManager.GetPackage<NetPackageRscInterface>().Setup(InterfacePos.Value, config));
        }

        public static void OnInterfaceState(Vector3i pos, NodeConfig config, int containers, string error)
        {
            if (InterfacePos != pos)
                return;
            InterfaceError = error;
            InterfaceConfig = config ?? NodeConfig.Default;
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
            _cabinetGeneration++;
            Cabinet = new CabinetView { Error = "Loading..." };
            CabinetStatus = ClientEvidenceFile.Notice ?? "";
            CabinetVersion++;
            SendCabinet(CabinetAction.Query);
        }

        public static void CloseCabinet() => CabinetPos = null;

        private static int _cabinetGeneration;
        private sealed class CabinetFlight
        {
            public CabinetReplyGuard Guard;
            public int Generation;
            public Vector3i Pos;
        }
        private sealed class DeferredCabinet
        {
            public Vector3i Pos;
            public string Message;
            public CabinetView View;
            public Guid Epoch;
            public long Id;
            public CabinetAction Action;
            public bool Success;
            public ItemValue Item;
        }
        private static CabinetFlight _cabinetFlight;
        private static DeferredCabinet _deferredCabinet;

        public static void InsertCabinet(int bagSlot, int preferredSlot)
        {
            var player = Player;
            if (player == null || Pending > 0 || !CabinetPos.HasValue) return;
            var bag = new BagEndpoint(player);
            if (bagSlot < 0 || bagSlot >= bag.Grid.Length || bag.SlotLocked(bagSlot) || GridEndpoint.IsEmpty(bag.Grid[bagSlot])) return;
            var item = bag.Grid[bagSlot].itemValue.Clone();
            if (!DiskItems.TryGetTier(item, out _)) { CabinetStatus = "That is not a storage disk"; return; }
            if (!BeginCabinet(CabinetAction.Insert, preferredSlot, item, out long id, out Guid disk, bagSlot)) return;
            // Reserve identity BEFORE touching the source, so repeat clicks cannot remove another disk.
            bag.Take(bagSlot, 1); bag.MarkModified();
            if (!ClientEvidenceFile.SourceObserved(_transferEpoch, id, "CabinetInsert")) { EvidenceFailed(); return; }
            ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscCabinet>()
                .Setup(CabinetPos.Value, CabinetAction.Insert, preferredSlot, item: item, epoch: _transferEpoch, requestId: id, disk: disk));
        }

        private static bool BeginCabinet(CabinetAction action, int slot, ItemValue item, out long id, out Guid disk, int bagSlot = -1, string detail = "")
        {
            id = 0; disk = Guid.Empty;
            if (Pending > 0 || !CabinetPos.HasValue || _nextId > long.MaxValue / 2 || !RequireRecovery()) return false;
            if (action != CabinetAction.Insert)
            {
                if (slot < 0 || slot >= Cabinet.Slots.Length || Cabinet.Slots[slot].DiskId == Guid.Empty)
                { CabinetStatus = "Configure permission and a current disk selection are required; refresh."; return false; }
                disk = Cabinet.Slots[slot].DiskId;
            }
            id = _nextId++;
            if (!ClientEvidenceFile.Prepare(_transferEpoch, id, "Cabinet" + action, CabinetPos.Value,
                item == null ? (ItemKey?)null : ItemKeys.FromItemValue(item), 1, bagSlot,
                "slot=" + slot + ";disk=" + disk.ToString("N") + ";" + detail))
            { EvidenceFailed(); return false; }
            _cabinetFlight = new CabinetFlight { Pos = CabinetPos.Value, Generation = _cabinetGeneration,
                Guard = new CabinetReplyGuard(_transferEpoch, id, (CabinetMutation)action,
                    item == null ? (ItemKey?)null : ItemKeys.FromItemValue(item), disk) };
            CabinetStatus = "Waiting for cabinet...";
            RscLog.Out("cabinet request " + _transferEpoch.ToString("N") + "/" + id + " " + action);
            return true;
        }

        internal static void SendCabinet(CabinetAction action, int slot = -1, string target = null,
            Access.DigitalPermission perms = Access.DigitalPermission.None, ItemValue item = null)
        {
            if (!CabinetPos.HasValue) return;
            if (action == CabinetAction.Query)
            {
                if (_cabinetFlight == null)
                    ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscCabinet>().Setup(CabinetPos.Value, action));
                return;
            }
            // Insertion must reserve and remove exactly one backpack disk via InsertCabinet.
            if (action == CabinetAction.Insert || !BeginCabinet(action, slot, null, out long id, out Guid disk, detail: "target=" + target + ";perms=" + (int)perms)) return;
            if (!ClientEvidenceFile.SourceObserved(_transferEpoch, id, "Cabinet" + action)) { EvidenceFailed(); return; }
            ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscCabinet>()
                .Setup(CabinetPos.Value, action, slot, target, perms, epoch: _transferEpoch, requestId: id, disk: disk));
        }

        internal static void OnCabinetReply(Vector3i pos, string message, CabinetView view, Guid epoch, long id,
            CabinetAction action, bool success, ItemValue item)
        {
            if (action == CabinetAction.Query)
            {
                if (epoch == Guid.Empty && id == 0 && item == null && _cabinetFlight == null) OnCabinetState(pos, message, view);
                return;
            }
            var key = item != null && !item.IsEmpty() && item.ItemClass != null ? (ItemKey?)ItemKeys.FromItemValue(item) : null;
            bool isDisk = DiskItems.TryGetTier(item, out _);
            if (item != null && (!isDisk || !key.HasValue))
            { RscLog.Warning("Ignored invalid cabinet item payload."); return; }
            var disk = DiskItems.DiskId(item);
            var flight = _cabinetFlight;
            if (flight == null || flight.Pos != pos || !flight.Guard.Matches(epoch, id, (CabinetMutation)action, success, key, disk, isDisk))
            { RscLog.Warning("Ignored unmatched, replayed or invalid cabinet reply."); return; }
            if (!ClientEvidenceFile.ReplyObserved(epoch, id, "Cabinet" + action, item, item == null ? 0 : 1, 1, success ? 1 : 0, success))
            { EvidenceFailed(); return; }
            var player = Player;
            if (player == null)
            {
                if (_deferredCabinet == null) _deferredCabinet = new DeferredCabinet { Pos = pos, Message = message,
                    View = view, Epoch = epoch, Id = id, Action = action, Success = success, Item = item?.Clone() };
                return;
            }
            if (!flight.Guard.TryConsume(epoch, id, (CabinetMutation)action, success, key, disk, isDisk)) return;
            // Consume delivery authority before adding/dropping the disk.
            if (item != null)
            {
                int left = new BagEndpoint(player).Insert(item, 1);
                if (left > 0) { Drops.Drop(item, left, player.GetPosition(), player.entityId); message = (message ?? "Disk returned") + "; disk dropped (backpack full)"; }
            }
            if (!ClientEvidenceFile.AppliedObserved(epoch, id, "Cabinet" + action)) { EvidenceFailed(); return; }
            _cabinetFlight = null; _deferredCabinet = null;
            if (CabinetPos == pos && flight.Generation == _cabinetGeneration)
                OnCabinetState(pos, message ?? (success ? "Cabinet action completed" : "Cabinet action rejected"), view);
            else if (CabinetPos.HasValue) SendCabinet(CabinetAction.Query);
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

        public static void SendCraft(CraftAction action, int recipeIndex = -1, string itemName = null, int crafts = 0, int requestId = 0, long station = 0)
        {
            if (!TerminalPos.HasValue)
                return;
            if (action == CraftAction.List && CraftOptions.Count == 0)
                CraftError = "Loading...";
            ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscCraft>()
                .Setup(TerminalPos.Value, action, recipeIndex, itemName, crafts, requestId, station));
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
            RemoteRestockClient.Reset();
            UI.XUiC_RscLoadouts.ResetSession();
            if (_resume != null) RscLog.Warning("Unresolved terminal resume grant " + _resume.Epoch.ToString("N") + "/" + _resume.Id + "; no automatic retry.");
            if (_cabinetResume != null) RscLog.Warning("Unresolved cabinet resume grant " + _cabinetResume.Epoch.ToString("N") + "/" + _cabinetResume.Id + "; no automatic retry.");
            _cabinetResume = null;
            _resume = null; _resumeInbox = null; _resumeToken = Guid.Empty; _resumeDigest = null; _nextResumeRetry = 0; RecoveryStatus = "";
            CraftOptions = new List<CraftOption>();
            _craftPending = new List<CraftPendingView>();
            CabinetPos = null;
            KnownCabinets.Clear();
            TerminalPos = null;
            InterfacePos = null;
            StoreQueue.Clear();
            if (_replyGuard != null && !_replyGuard.Consumed)
                RscLog.Warning("Unresolved terminal request " + _transferEpoch.ToString("N") + "/" + (_nextId - 1)
                    + " at disconnect; no automatic refund was attempted. Preserve logs/save for reconciliation.");
            if (_cabinetFlight != null)
                RscLog.Warning("Unresolved cabinet request " + _transferEpoch.ToString("N") + "/" + (_nextId - 1)
                    + " at disconnect; no automatic refund was attempted.");
            _cabinetFlight = null; _deferredCabinet = null;
            _inFlight = null; _replyGuard = null; _deferredReply = null; _retainedTake = null;
            ClientEvidenceFile.Close();
            _transferEpoch = Guid.NewGuid(); _nextId = 1; _nextAttempt = 0;
            _recoveryReady = _evidenceNoticeShown = false; _recoveryWorld = Guid.Empty; _recoveryAt = _nextRecoveryQuery = 0;
            _recoveryError = "Checking host recovery storage; try again shortly.";
            _batch = null; TransferDetails = ""; TransferProblem = null; SupplyStatus = "";
            Entries = new List<TransferService.Entry>();
        }
    }
}
