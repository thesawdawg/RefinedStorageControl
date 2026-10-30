using System;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Game.Persistence;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.UI
{
    [Preserve]
    public class XUiC_RscRecovery : XUiController
    {
        private static XUiC_RscRecovery _active;
        private RecoveryRecord[] _client = Array.Empty<RecoveryRecord>();
        private HostRecoveryObservation[] _host = Array.Empty<HostRecoveryObservation>();
        private Guid _token, _world;
        private int _page;
        private double _nextRefresh;
        private string _message = "";

        public static void Open(EntityPlayerLocal player) => LocalPlayerUI.GetUIForPlayer(player).windowManager.Open("rscRecovery", true);
        internal static void RecoveryChanged() { if (_active != null) _active.RefreshBindings(); }
        public override void Init()
        {
            base.Init();
            Button("btnRefreshRecovery", Refresh);
            Button("btnMaintainRecovery", () => { _message = RecoveryMaintenance.Run(); RefreshBindings(); });
            Button("btnPlayerCheckpoint", CheckPlayerSave);
            Button("btnProviderCheckpoint", CheckProviders);
            Button("btnResumeReply", ResumeReply);
            Button("btnRecoveryPrev", () => { _page = Math.Max(0, _page - 1); RefreshBindings(); });
            Button("btnRecoveryNext", () => { _page = Math.Min(Math.Max(0, _client.Length - 1), _page + 1); RefreshBindings(); });
        }
        public override void OnOpen() { base.OnOpen(); _active = this; _page = 0; _nextRefresh = 0; Refresh(); }
        public override void OnClose()
        { if (_active == this) _active = null; _token = Guid.Empty; _client = Array.Empty<RecoveryRecord>(); _host = Array.Empty<HostRecoveryObservation>(); base.OnClose(); }

        private void Refresh()
        {
            double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
            if (now < _nextRefresh) return;
            _nextRefresh = now + 2;
            _token = Guid.NewGuid(); _world = ClientEvidenceFile.WorldId;
            _client = ClientEvidenceFile.ComparisonRows; _host = new HostRecoveryObservation[_client.Length];
            _page = Math.Min(_page, Math.Max(0, _client.Length - 1));
            if (ConnectionManager.Instance.IsServer)
                _message = "This screen compares a co-op client's local evidence with its host record.\n\nOn the host, F1: rsc recovery inspects remote request records. Direct host inventory actions do not use this log.\n\n" + RecoveryComparison.Caveat;
            else if (_client.Length == 0 || _world == Guid.Empty)
                _message = "No local session evidence is loaded for comparison.\n" + (ClientEvidenceFile.Error ?? "Complete a remote transfer, or refresh after joining the host.") + "\n\n" + RecoveryComparison.Caveat;
            else
            {
                _message = "Comparing up to 32 session cursors. Interrupted sessions appear first. Refresh to capture newer observations.";
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscRecoveryCompare>().Setup(_token, _world, _client));
            }
            RefreshBindings();
        }
        private void CheckProviders()
        {
            if (ConnectionManager.Instance.IsServer || _client.Length == 0 || ClientSession.Pending > 0
                || _world == Guid.Empty || _world != ClientEvidenceFile.WorldId) return;
            double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
            if (now < _nextRefresh) return;
            _nextRefresh = now + 2;
            var row = _client[_page]; var host = _host[_page];
            if (host == null || host.State != HostRecoveryState.OutcomeRecorded || (host.Operation != "Store" && host.Operation != "Take")
                || host.Epoch != row.Epoch || host.Request != RecoveryComparison.RequestId(row)
                || (!row.Operation.Equals(host.Operation + ".Send", StringComparison.Ordinal) && !row.Operation.Equals(host.Operation + ".Deliver", StringComparison.Ordinal)))
            { _message = "Refresh and compare an exact terminal host outcome before checking providers."; RefreshBindings(); return; }
            ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscProviderCheckpoint>()
                .Setup(_world, row.Epoch, host.Request, host.Operation));
            _message = "Provider check requested. Refresh for digital readback and primary physical chunk status. No save is forced; physical contents and delivery remain unproven.";
            RefreshBindings();
        }
        private void CheckPlayerSave()
        {
            if (ConnectionManager.Instance.IsServer || _client.Length == 0 || _world == Guid.Empty
                || _world != ClientEvidenceFile.WorldId || ClientSession.Pending > 0) return;
            double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
            if (now < _nextRefresh) return;
            _nextRefresh = now + 2;
            var row = _client[_page];
            var player = GameManager.Instance.World?.GetPrimaryPlayer();
            if (player == null || !row.Outcome || (row.Id & 1) != 0 || !row.Operation.EndsWith(".Deliver", StringComparison.Ordinal))
            { _message = "A player-save checkpoint requires an application-observed row and no active transfer. Interrupted/uncertain rows cannot authorize a refund."; RefreshBindings(); return; }
            var current = ClientEvidenceFile.ComparisonRows;
            if (Array.FindIndex(current, r => r.Epoch == row.Epoch && r.Id == row.Id && r.Operation == row.Operation && r.Outcome) < 0) return;
            var digest = PlayerSaveCheckpoint.Digest(row.Evidence);
            string operation = row.Operation.Substring(0, row.Operation.Length - ".Deliver".Length);
            var host = _host[_page];
            if (host == null || host.State != HostRecoveryState.OutcomeRecorded || host.Operation != operation)
            { _message = "Refresh and compare an exact host outcome first. Missing, newer or uncertain host records cannot establish a player-save checkpoint."; RefreshBindings(); return; }
            ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscPlayerCheckpoint>()
                .Setup(_world, row.Epoch, RecoveryComparison.RequestId(row), operation, digest));
            // Send a normal native snapshot, never replay an old backpack or fabricate a player file.
            GameManager.Instance.doSendLocalPlayerData(player);
            _message = "Player-save check requested. Refresh after a moment to read the host result. Changed backpack/locks can prevent an exact match. No inventory was restored; provider and overflow-drop saves remain unproven.";
            RefreshBindings();
        }
        private static bool SupportsResume(string operation) => operation == "Store.Send" || operation == "Take.Send"
            || operation == "CabinetInsert.Send" || operation == "CabinetRemove.Send";
        private void ResumeReply()
        {
            if (ConnectionManager.Instance.IsServer || _client.Length == 0 || _world != ClientEvidenceFile.WorldId) return;
            double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
            if (now < _nextRefresh) return;
            _nextRefresh = now + 2;
            var host = _host[_page];
            var row = _client[_page];
            if (host == null || host.State != HostRecoveryState.OutcomeRecorded || !row.Outcome || (row.Id & 1) == 0
                || !SupportsResume(row.Operation)
                || host.Operation + ".Send" != row.Operation)
            { _message = "Refresh first: only an exact supported exchange outcome with no observed client reply can be resumed."; RefreshBindings(); return; }
            try
            {
                if (row.Operation == "CabinetInsert.Send" || row.Operation == "CabinetRemove.Send") ClientSession.ResumeCabinet(row.Epoch);
                else ClientSession.ResumeTerminal(row.Epoch);
            }
            catch (Exception e) { _message = "Unable to prepare recovery; no source was replayed. Preserve evidence. " + e.Message; }
            RefreshBindings();
        }
        internal static void Accept(Guid token, Guid world, HostRecoveryObservation[] rows)
        {
            var active = _active;
            if (active == null || token != active._token || world != active._world || world != ClientEvidenceFile.WorldId
                || rows.Length != active._client.Length) return;
            for (int i = 0; i < rows.Length; i++)
                if (rows[i].Epoch != active._client[i].Epoch || rows[i].Request != RecoveryComparison.RequestId(active._client[i])) return;
            active._host = rows; active.RefreshBindings();
        }
        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            if (bindingName == "canresumereply")
            { value = (!ConnectionManager.Instance.IsServer && _client.Length > 0 && _client[_page].Outcome && (_client[_page].Id & 1) != 0
                && SupportsResume(_client[_page].Operation)).ToString(); return true; }
            if (bindingName == "canprovidercheckpoint")
            { value = (!ConnectionManager.Instance.IsServer && _client.Length > 0 && (_client[_page].Operation.StartsWith("Store.", StringComparison.Ordinal)
                || _client[_page].Operation.StartsWith("Take.", StringComparison.Ordinal))).ToString(); return true; }
            if (bindingName == "cancheckpoint")
            { value = (!ConnectionManager.Instance.IsServer && _client.Length > 0 && _client[_page].Outcome && (_client[_page].Id & 1) == 0).ToString(); return true; }
            if (bindingName == "recoverypage") { value = _client.Length == 0 ? "0/0" : (_page + 1) + "/" + _client.Length; return true; }
            if (bindingName == "recoverydetails")
            {
                value = _message;
                if (!ConnectionManager.Instance.IsServer && _client.Length > 0)
                    value += "\n\n" + RecoveryComparison.Describe(_client[_page], _host[_page]);
                if (!string.IsNullOrEmpty(ClientSession.RecoveryStatus)) value += "\n\n" + ClientSession.RecoveryStatus;
                return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
        private void Button(string id, Action press)
        {
            var child = GetChildById(id);
            if (child is XUiC_SimpleButton button) button.OnPressed += (sender, mouse) => press();
            else if (child != null) child.OnPress += (sender, mouse) => press();
        }
    }
}
