using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Topology;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Blocks
{
    // Block class for every RSC node (XML: Class="RefinedStorageControl.Game.Blocks.RscNode,
    // RefinedStorageControl"). It keeps BlockPowered's vanilla tile entity and
    // power item (P0 finding 2) and only adds an "open" activation for terminals,
    // interfaces and drive cabinets. Host and co-op clients use the same windows; clients
    // talk to the server through the RSC network packages.
    [Preserve]
    public class BlockRscNode : BlockPowered
    {
        private const string OpenCommand = "rsc_open";

        private BlockActivationCommand[] _commands;

        public override void OnBlockAdded(WorldBase world, Chunk chunk, Vector3i pos, BlockValue value, PlatformUserIdentifierAbs addedBy)
        {
            base.OnBlockAdded(world, chunk, pos, value, addedBy);
            ConduitTopology.Track(pos, value);
            ConduitVisuals.Changed(pos);
        }

        public override void OnBlockLoaded(WorldBase world, Vector3i pos, BlockValue value)
        {
            base.OnBlockLoaded(world, pos, value);
            ConduitTopology.Track(pos, value);
            ConduitVisuals.Changed(pos);
        }

        public override void OnBlockUnloaded(WorldBase world, Vector3i pos, BlockValue value)
        {
            ConduitTopology.Remove(pos);
            ConduitVisuals.Remove(pos);
            base.OnBlockUnloaded(world, pos, value);
        }

        public override void OnBlockRemoved(WorldBase world, Chunk chunk, Vector3i pos, BlockValue value)
        {
            ConduitTopology.Remove(pos);
            ConduitVisuals.Remove(pos);
            base.OnBlockRemoved(world, chunk, pos, value);
            ConduitVisuals.Changed(pos);
        }

        public override void OnBlockValueChanged(WorldBase world, Chunk chunk, Vector3i pos, BlockValue oldValue, BlockValue value)
        {
            base.OnBlockValueChanged(world, chunk, pos, oldValue, value);
            ConduitTopology.Track(pos, value);
            ConduitVisuals.Changed(pos);
        }

        public override bool CanPlaceBlockAt(WorldBase world, Vector3i pos, BlockValue value, bool omit = false)
        {
            return base.CanPlaceBlockAt(world, pos, value, omit) && ConduitTopology.CanApply(pos, value);
        }

        public override void OnBlockEntityTransformAfterActivated(WorldBase world, Vector3i pos, BlockValue value, BlockEntityData data)
        {
            base.OnBlockEntityTransformAfterActivated(world, pos, value, data);
            ConduitTopology.Track(pos, value);
            if (RscBlocks.TryGetRole(this, out var kind, out _) && kind == NodeKind.Conduit)
                ConduitVisuals.Register(pos, data?.transform);
        }

        // The game finds the block behind an aimed-at model through colliders
        // tagged T_Block. A mod bundle stores tags as indexes into the building
        // project's tag list, which do not match the game's, so the tag is
        // set here by name each time the model is activated (pooled models too).
        private const string BlockTag = "T_Block";

        public override void OnBlockEntityTransformBeforeActivated(WorldBase _world, Vector3i _blockPos,
            BlockValue _blockValue, BlockEntityData _ebcd)
        {
            base.OnBlockEntityTransformBeforeActivated(_world, _blockPos, _blockValue, _ebcd);
            var root = _ebcd?.transform;
            if (root == null)
                return;
            root.gameObject.tag = BlockTag;
            foreach (var collider in root.GetComponentsInChildren<UnityEngine.Collider>(true))
                collider.gameObject.tag = BlockTag;
        }

        public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase _world, BlockValue _blockValue,
            Vector3i _blockPos, EntityAlive _entityFocusing)
        {
            var inherited = base.GetBlockActivationCommands(_world, _blockValue, _blockPos, _entityFocusing);
            if (RscBlocks.TryGetRole(this, out var role, out _) && (role == NodeKind.Conduit || role == NodeKind.Controller || role == NodeKind.Hub))
            {
                var list = new System.Collections.Generic.List<BlockActivationCommand>
                { new BlockActivationCommand("rsc_inspect", "hand", true) };
                if (role == NodeKind.Conduit)
                    for (int f = 0; f < 6; f++)
                        list.Add(new BlockActivationCommand("rsc_face" + f, "tool", true));
                if (role == NodeKind.Controller)
                {
                    list.Add(new BlockActivationCommand("rsc_previewConduits", "tool", true));
                    list.Add(new BlockActivationCommand("rsc_convertConduits", "tool", true));
                }
                list.AddRange(inherited);
                return list.ToArray();
            }
            if (!Opens(out var kind))
                return inherited;
            if (_commands == null || _commands.Length != inherited.Length + 1)
                _commands = new BlockActivationCommand[inherited.Length + 1];
            _commands[0] = new BlockActivationCommand(OpenCommand, kind == NodeKind.Terminal ? "hand" : "tool", true);
            for (int i = 0; i < inherited.Length; i++)
                _commands[i + 1] = inherited[i];
            return _commands;
        }

        public override string GetActivationText(WorldBase _world, BlockValue _blockValue, Vector3i _blockPos,
            EntityAlive _entityFocusing)
        {
            if (_entityFocusing is EntityPlayerLocal inspecting && RscBlocks.TryGetRole(this, out var role, out _)
                && (role == NodeKind.Conduit || role == NodeKind.Controller || role == NodeKind.Hub))
                return string.Format(Localization.Get("rscPromptInspect"),
                    inspecting.playerInput.Activate.GetBindingXuiMarkupString(), GetLocalizedBlockName());
            if (!Opens(out var kind) || !(_entityFocusing is EntityPlayerLocal player))
                return base.GetActivationText(_world, _blockValue, _blockPos, _entityFocusing);
            string key = player.playerInput.Activate.GetBindingXuiMarkupString()
                + player.playerInput.PermanentActions.Activate.GetBindingXuiMarkupString();
            return string.Format(Localization.Get(kind == NodeKind.Interface ? "rscPromptInterface" : "rscPromptTerminal"),
                key, GetLocalizedBlockName());
        }

        public override bool OnBlockActivated(string _commandName, WorldBase _world, Vector3i _blockPos,
            BlockValue _blockValue, EntityPlayerLocal _player)
        {
            if (_commandName.StartsWith("rsc_face") || _commandName == "rsc_inspect" || _commandName == "rsc_previewConduits" || _commandName == "rsc_convertConduits")
            {
                Net.ConduitActions.Request(_player, _blockPos, _commandName, _blockValue.meta2and1);
                return true;
            }
            if (_commandName != OpenCommand || !Opens(out var kind))
                return base.OnBlockActivated(_commandName, _world, _blockPos, _blockValue, _player);
            if (kind == NodeKind.Terminal)
                UI.XUiC_RscTerminal.Open(_player, _blockPos);
            else if (kind == NodeKind.DriveCabinet)
                UI.XUiC_RscCabinet.Open(_player, _blockPos);
            else
                UI.XUiC_RscInterface.Open(_player, _blockPos);
            return true;
        }

        // DISK-04/05: tell the removal hook that this removal is a destruction.
        public override DestroyedResult OnBlockDestroyedBy(WorldBase _world, BlockValueRef _bvRef, BlockValue _blockValue,
            int _entityId, bool _bUseHarvestTool)
        {
            if (_bvRef.TryGetBlockPos(out var pos))
                Persistence.RemovalHooks.MarkDestroyed(pos);
            return base.OnBlockDestroyedBy(_world, _bvRef, _blockValue, _entityId, _bUseHarvestTool);
        }

        public override DestroyedResult OnBlockDestroyedByExplosion(WorldBase _world, BlockValueRef _bvRef,
            BlockValue _blockValue, int _playerThatStartedExpl)
        {
            if (_bvRef.TryGetBlockPos(out var pos))
                Persistence.RemovalHooks.MarkDestroyed(pos);
            return base.OnBlockDestroyedByExplosion(_world, _bvRef, _blockValue, _playerThatStartedExpl);
        }

        // A collapsing block is treated as destroyed too.
        public override void OnBlockStartsToFall(WorldBase _world, Vector3i _blockPos, BlockValue _blockValue)
        {
            Persistence.RemovalHooks.MarkDestroyed(_blockPos);
            base.OnBlockStartsToFall(_world, _blockPos, _blockValue);
        }

        // DISK-09: a cabinet can be picked up only when it holds no disks. The host
        // knows directly; a client asks the server and retries. Should a stale
        // answer still let a loaded cabinet through, the server drops its disks
        // intact, so nothing is lost.
        public override bool takeItemWithTimerCanTake(Vector3i _blockPos, EntityAlive _player)
        {
            if (!RscBlocks.TryGetRole(this, out var kind, out _) || kind != NodeKind.DriveCabinet)
                return base.takeItemWithTimerCanTake(_blockPos, _player);
            bool? loaded;
            if (ConnectionManager.Instance.IsServer)
                loaded = !(Persistence.DiskFile.Store?.IsEmpty(PositionKey.Pack(_blockPos.x, _blockPos.y, _blockPos.z)) ?? true);
            else
            {
                loaded = Net.ClientSession.CabinetLoaded(_blockPos);
                if (!loaded.HasValue)
                {
                    Net.ClientSession.ProbeCabinet(_blockPos);
                    Deny(_player, "rscCabinetChecking");
                    return false;
                }
            }
            if (loaded.Value)
            {
                Deny(_player, "rscCabinetNotEmpty");
                return false;
            }
            return base.takeItemWithTimerCanTake(_blockPos, _player);
        }

        private static void Deny(EntityAlive player, string key)
        {
            if (player is EntityPlayerLocal local)
                GameManager.ShowTooltip(local, Localization.Get(key), string.Empty, "ui_denied");
        }

        private bool Opens(out NodeKind kind)
        {
            return RscBlocks.TryGetRole(this, out kind, out _)
                && (kind == NodeKind.Terminal || kind == NodeKind.Interface || kind == NodeKind.DriveCabinet);
        }
    }
}
