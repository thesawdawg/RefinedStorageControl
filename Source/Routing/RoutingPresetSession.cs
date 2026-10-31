using System;

namespace RefinedStorageControl.Routing
{
    // One trusted actor/world/connection context. Clipboard spans windows; previews do not.
    public sealed class RoutingPresetSession
    {
        public Guid World { get; }
        public string Actor { get; }
        public RoutingRule Clipboard { get; private set; }
        public RoutingChangePreview Preview { get; private set; }
        public Guid PreviewId { get; private set; }
        private Guid _window;
        public RoutingPresetSession(Guid world, string actor)
        {
            RoutingPresetStore.Actor(actor); if (world == Guid.Empty) throw new ArgumentException("Missing preset world.");
            World = world; Actor = actor;
        }
        public void AssertScope(Guid world, string actor)
        { if (World != world || Actor != actor) throw new InvalidOperationException("Preset session changed; reopen settings."); }
        public void BindWindow(Guid window)
        {
            if (window == Guid.Empty) throw new ArgumentException("Missing preset window.");
            if (_window != window) { ClearPreview(); _window = window; }
        }
        public void ClearPreview() { Preview = null; PreviewId = Guid.Empty; }
        public void Copy(NodeConfig trustedSource) { Clipboard = RoutingRule.Capture(trustedSource); }
        public Guid Stage(Guid window, long target, NodeConfig current, RoutingRule desired)
        {
            BindWindow(window); ClearPreview();
            Preview = new RoutingChangePreview(World, Actor, target, current, desired); PreviewId = Guid.NewGuid(); return PreviewId;
        }
        public void Apply(Guid world, string actor, Guid window, Guid preview, long target,
            Func<bool> authorized, Func<NodeConfig> readCurrent, Action<NodeConfig> publish)
        {
            AssertScope(world, actor);
            if (_window != window || preview == Guid.Empty || preview != PreviewId || Preview == null)
                throw new InvalidOperationException("Routing preview expired; review again.");
            Preview.Apply(world, actor, target, authorized, readCurrent, publish);
        }
    }
}
