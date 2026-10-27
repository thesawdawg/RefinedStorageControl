using System.Collections.Generic;

namespace RefinedStorageControl.Game
{
    // A separate client-executed command avoids forwarding private local evidence
    // to the host, without changing how the existing rsc admin commands execute.
    public sealed class RscRecoveryConsoleCommand : ConsoleCmdAbstract
    {
        public override bool IsExecuteOnClient => true;
        public override int DefaultPermissionLevel => 1000;
        public override string[] getCommands() => new[] { "rscrecovery" };
        public override string getDescription() => "Inspect this machine's RSC recovery evidence (read-only)";
        public override void Execute(List<string> args, CommandSenderInfo sender)
        {
            if (!sender.IsLocalGame) { SdtdConsole.Instance.Output("[RSC recovery] Local inspection only."); return; }
            if (ConnectionManager.Instance.IsServer) Persistence.TransferRecoveryFile.Inspect();
            else Persistence.ClientEvidenceFile.Inspect();
        }
    }
}
