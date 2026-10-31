using System;
using System.Runtime.CompilerServices;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.Routing;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    // Host/co-op adapters supply the authenticated actor/player and a connection-private session.
    // No uploaded rule or clipboard is accepted as native configuration authority.
    internal static class RoutingPresetService
    {
        private sealed class TargetStamp { public Guid Preview; public object Entity; public int BlockType; }
        private static readonly ConditionalWeakTable<RoutingPresetSession, TargetStamp> Targets = new ConditionalWeakTable<RoutingPresetSession, TargetStamp>();
        public static RoutingPresetSession CreateSession(PlatformUserIdentifierAbs actor)
        {
            var store = Store(actor); return new RoutingPresetSession(store.World, actor.CombinedString);
        }
        private static RoutingPresetStore Store(PlatformUserIdentifierAbs actor, RoutingPresetSession session = null)
        {
            if (!ConnectionManager.Instance.IsServer || actor == null || RoutingPresetFile.Store == null
                || DiskFile.Store?.WorldId != RoutingPresetFile.Store.World)
                throw new InvalidOperationException(RoutingPresetFile.Error ?? "Routing presets are not ready.");
            var store = RoutingPresetFile.Store; session?.AssertScope(store.World, actor.CombinedString); return store;
        }
        private static NodeConfig Read(PlatformUserIdentifierAbs actor, EntityPlayer player, Vector3i pos)
        {
            if (player == null || GameManager.Instance.World == null || Vector3.Distance(player.position, pos.ToVector3() + Vector3.one * .5f) > 8)
                throw new InvalidOperationException("Routing target unavailable or out of reach.");
            if (!RoutingSettingsService.TryRead(actor, pos, out var config, out _, out var reason)) throw new InvalidOperationException(reason);
            return config;
        }
        private static RoutingPresetStore ScopedStore(PlatformUserIdentifierAbs actor, RoutingPresetSession session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            return Store(actor, session);
        }
        public static RoutingPreset[] List(PlatformUserIdentifierAbs actor) => Store(actor).List(actor.CombinedString);
        public static NodeConfig Inspect(PlatformUserIdentifierAbs actor, EntityPlayer player, Vector3i pos, RoutingPresetSession session)
        { ScopedStore(actor, session); return Read(actor, player, pos); }
        public static void Copy(PlatformUserIdentifierAbs actor, EntityPlayer player, Vector3i source, RoutingPresetSession session)
        { ScopedStore(actor, session); session.Copy(Read(actor, player, source)); }
        public static RoutingPreset SaveSource(PlatformUserIdentifierAbs actor, EntityPlayer player, Vector3i source,
            RoutingPresetSession session, string name, Guid replace = default(Guid), long revision = 0)
        {
            var store = ScopedStore(actor, session); var rule = RoutingRule.Capture(Read(actor, player, source));
            return replace == Guid.Empty ? store.Create(actor.CombinedString, name, rule)
                : store.Replace(actor.CombinedString, replace, revision, name, rule);
        }
        public static RoutingPreset Rename(PlatformUserIdentifierAbs actor, Guid id, long revision, string name)
        {
            var store = Store(actor); var p = store.Get(actor.CombinedString, id) ?? throw new InvalidOperationException("Preset missing.");
            return store.Replace(actor.CombinedString, id, revision, name, p.Rule);
        }
        public static void Delete(PlatformUserIdentifierAbs actor, Guid id, long revision) => Store(actor).Delete(actor.CombinedString, id, revision);
        public static Guid Prepare(PlatformUserIdentifierAbs actor, EntityPlayer player, Vector3i target, RoutingPresetSession session,
            Guid window, Guid preset = default(Guid), long revision = 0, bool overflow = false)
        {
            var store = ScopedStore(actor, session); session.BindWindow(window); session.ClearPreview();
            var current = Read(actor, player, target);
            RoutingRule desired;
            if (overflow) desired = RoutingRule.Overflow;
            else if (preset != Guid.Empty)
            {
                var p = store.Get(actor.CombinedString, preset);
                if (p == null || p.Revision != revision) throw new InvalidOperationException("Preset changed; select and review again.");
                desired = p.Rule;
            }
            else desired = session.Clipboard ?? throw new InvalidOperationException("Copy routing settings first.");
            var entity = GameManager.Instance.World.GetTileEntity(target);
            if (entity == null) throw new InvalidOperationException("Target tile entity unavailable; reload before reviewing routing.");
            var preview = session.Stage(window, RscBlocks.ToNodeId(target).Value, current, desired);
            Targets.Remove(session); Targets.Add(session, new TargetStamp { Preview = preview, Entity = entity, BlockType = GameManager.Instance.World.GetBlock(target).type });
            return preview;
        }
        public static bool SameTarget(RoutingPresetSession session, Guid preview, Vector3i target)
            => Targets.TryGetValue(session, out var stamp) && stamp.Preview == preview && GameManager.Instance.World != null
                && ReferenceEquals(stamp.Entity, GameManager.Instance.World.GetTileEntity(target)) && stamp.BlockType == GameManager.Instance.World.GetBlock(target).type;
        public static void Apply(PlatformUserIdentifierAbs actor, EntityPlayer player, Vector3i target,
            RoutingPresetSession session, Guid window, Guid preview)
        {
            var store = ScopedStore(actor, session);
            if (!SameTarget(session, preview, target)) throw new InvalidOperationException("Target was replaced or reloaded; review again.");
            session.Apply(store.World, actor.CombinedString, window, preview, RscBlocks.ToNodeId(target).Value,
                () => { Read(actor, player, target); return true; }, () => Read(actor, player, target),
                config => { if (!RoutingSettingsService.TryApply(actor, target, config, out var reason)) throw new InvalidOperationException(reason); });
        }
    }
}
