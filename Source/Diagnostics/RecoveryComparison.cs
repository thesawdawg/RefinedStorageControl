using System;
using System.IO;

namespace RefinedStorageControl.Diagnostics
{
    public enum HostRecoveryState { Unavailable, Missing, IntentOnly, OutcomeRecorded, HostAhead, WrongWorld }

    public sealed class HostRecoveryObservation
    {
        public HostRecoveryObservation(HostRecoveryState state, Guid epoch, long request, long hostRequest = 0,
            string operation = "", int moved = 0, int returned = 0, string playerSave = "", string cabinetRestart = "", string providerState = "", string providerSave = "")
        {
            if (!Enum.IsDefined(typeof(HostRecoveryState), state) || epoch == Guid.Empty || request <= 0
                || hostRequest < 0 || operation == null || operation.Length > 40 || moved < 0 || returned < 0
                || playerSave == null || playerSave.Length > 512 || cabinetRestart == null || cabinetRestart.Length > 512
                || providerState == null || providerState.Length > 512 || providerSave == null || providerSave.Length > 512)
                throw new ArgumentException("Invalid host recovery observation.");
            State = state; Epoch = epoch; Request = request; HostRequest = hostRequest;
            Operation = operation; Moved = moved; Returned = returned;
            PlayerSave = playerSave;
            CabinetRestart = cabinetRestart;
            ProviderState = providerState;
            ProviderSave = providerSave;
        }
        public HostRecoveryState State { get; }
        public Guid Epoch { get; }
        public long Request { get; }
        public long HostRequest { get; }
        public string Operation { get; }
        public int Moved { get; }
        public int Returned { get; }
        public string PlayerSave { get; }
        public string CabinetRestart { get; }
        public string ProviderState { get; }
        public string ProviderSave { get; }
    }

    // Compares observations, never infers item ownership or performs recovery.
    public static class RecoveryComparison
    {
        public const string Caveat = "No items changed. Native player, provider and drop saves are not proven by these records. Preserve both logs and save files before reconciliation.";

        public static HostRecoveryObservation Project(Guid expectedWorld, Guid hostWorld, bool available, string user,
            Guid epoch, long request, RecoveryRecord cursor)
        {
            if (hostWorld != Guid.Empty && expectedWorld != hostWorld)
                return new HostRecoveryObservation(HostRecoveryState.WrongWorld, epoch, request);
            if (!available || hostWorld == Guid.Empty || string.IsNullOrEmpty(user))
                return new HostRecoveryObservation(HostRecoveryState.Unavailable, epoch, request);
            bool own = cursor != null && cursor.User == user && cursor.Epoch == epoch;
            if (!own || cursor.Id < request)
                return new HostRecoveryObservation(HostRecoveryState.Missing, epoch, request, own ? cursor.Id : 0);
            if (cursor.Id > request)
                return new HostRecoveryObservation(HostRecoveryState.HostAhead, epoch, request, cursor.Id);
            int moved = 0, returned = 0;
            if (cursor.Outcome)
            {
                try
                {
                    using (var reader = new BinaryReader(new MemoryStream(cursor.Evidence)))
                    {
                        if (reader.ReadInt32() != 1) return new HostRecoveryObservation(HostRecoveryState.Unavailable, epoch, request);
                        reader.ReadInt32(); reader.ReadInt32(); reader.ReadInt32();
                        moved = reader.ReadInt32(); returned = reader.ReadInt32();
                    }
                    if (moved < 0 || returned < 0) return new HostRecoveryObservation(HostRecoveryState.Unavailable, epoch, request);
                }
                catch (IOException) { return new HostRecoveryObservation(HostRecoveryState.Unavailable, epoch, request); }
            }
            return new HostRecoveryObservation(cursor.Outcome ? HostRecoveryState.OutcomeRecorded : HostRecoveryState.IntentOnly,
                epoch, request, cursor.Id, cursor.Operation, moved, returned, providerState: ProviderMutationEvidence.DescribeOutcome(cursor));
        }

        public static long RequestId(RecoveryRecord client) => client.Id / 2 + client.Id % 2;
        public static string ClientPhase(RecoveryRecord client) => (client.Id & 1) != 0
            ? client.Outcome ? "Source observed; upload/delivery not proven" : "Prepared; source change uncertain"
            : client.Outcome ? "Application observed; native save not proven" : "Reply observed; application uncertain";

        public static string Describe(RecoveryRecord client, HostRecoveryObservation host)
        {
            if (client == null) throw new ArgumentNullException(nameof(client));
            long id = RequestId(client);
            bool delivery = (client.Id & 1) == 0;
            string suffix = delivery ? ".Deliver" : ".Send";
            if (!client.Operation.EndsWith(suffix, StringComparison.Ordinal)) return "Invalid client phase. Preserve the evidence; no recovery was attempted.";
            string op = client.Operation.Substring(0, client.Operation.Length - suffix.Length);
            string header = op + "\nRequest " + client.Epoch.ToString("N") + "/" + id + "\nClient: " + ClientPhase(client) + "\n\n";
            string result;
            if (host == null) result = "Waiting for the host observation. Refresh when connected.";
            else if (host.Epoch != client.Epoch || host.Request != id) result = "Evidence identity mismatch. Do not combine these records.";
            else if (host.State == HostRecoveryState.WrongWorld) result = "Host world does not match this evidence. No records were combined.";
            else if (host.State == HostRecoveryState.Unavailable) result = "Host evidence is unavailable. Do not infer that the request was rejected.";
            else if (host.State == HostRecoveryState.HostAhead) result = "Host cursor is newer (request " + host.HostRequest + "). This request's outcome is not available in the cursor; inspect the preserved log.";
            else if (host.State == HostRecoveryState.Missing) result = "No matching host record was found. Missing evidence is not proof of rejection or permission to refund.";
            else if (host.HostRequest != id || host.Operation != op) result = "Operation or request mismatch between client and host. Preserve both files for investigation.";
            else if (host.State == HostRecoveryState.IntentOnly) result = delivery
                ? "Client has a reply observation, but host has only an intent. Evidence conflicts or history was rolled back; application/ownership is uncertain."
                : "Host intent recorded; its outcome is uncertain. Do not replay or refund this request.";
            else
            {
                result = !delivery ? "Host outcome recorded; client reply/application not observed."
                    : !client.Outcome ? "Host outcome and client reply recorded; client application is uncertain."
                    : "Host outcome and client application both observed. This does not prove native save persistence.";
                result += "\nHost moved/success: " + host.Moved + "; returned: " + host.Returned + ".";
            }
            return header + result + (host != null && host.Epoch == client.Epoch && host.Request == id && !string.IsNullOrEmpty(host.PlayerSave)
                ? "\n\nPlayer save: " + host.PlayerSave : "")
                + (host != null && host.Epoch == client.Epoch && host.Request == id && !string.IsNullOrEmpty(host.CabinetRestart)
                    ? "\n\nSaved cabinet reply: " + host.CabinetRestart : "") + (host != null && host.Epoch == client.Epoch && host.Request == id && host.Operation == op
                    && !string.IsNullOrEmpty(host.ProviderState) ? "\n\nProviders: " + host.ProviderState : "") + (host != null && host.Epoch == client.Epoch && host.Request == id && host.Operation == op
                    && !string.IsNullOrEmpty(host.ProviderSave) ? "\n\nProvider save: " + host.ProviderSave : "") + "\n\n" + Caveat;
        }
    }
}
