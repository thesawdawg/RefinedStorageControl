using System;
using System.Linq;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Routing;

namespace RefinedStorageControl.Game.Providers
{
    internal sealed class PresetEditorContext
    {
        public RoutingPresetSession Session;
        public Guid Window;
        public string Message = "";
    }
    internal static class PresetEditorService
    {
        public static PresetView Handle(EntityPlayer player, PlatformUserIdentifierAbs actor, Vector3i pos,
            Guid world, Guid window, PresetRequest request, PresetEditorContext ctx)
        {
            try
            {
                if (world == Guid.Empty || world != DiskFile.Store?.WorldId || actor == null || window == Guid.Empty)
                    throw new InvalidOperationException("Preset world changed; reopen settings.");
                var q = PresetRequest.Read(request.Encode());
                if (ctx.Session == null) ctx.Session = RoutingPresetService.CreateSession(actor);
                ctx.Session.AssertScope(world, actor.CombinedString);
                if (ctx.Window != window) { ctx.Window = window; ctx.Message = ""; }
                var s = ctx.Session; s.BindWindow(window);
                var current = RoutingPresetService.Inspect(actor, player, pos, s);
                switch (q.Action)
                {
                    case PresetAction.Copy: RoutingPresetService.Copy(actor, player, pos, s); ctx.Message = "Routing copied privately. Open another device and preview Paste."; break;
                    case PresetAction.Save:
                        q.Preset = RoutingPresetService.SaveSource(actor, player, pos, s, q.Name).Id;
                        ctx.Message = "New preset captured from this target. Persistence occurs on world save."; break;
                    case PresetAction.Replace:
                        RoutingPresetService.SaveSource(actor, player, pos, s, q.Name, q.Preset, q.Revision); ctx.Message = "Preset replaced from this target; target unchanged."; break;
                    case PresetAction.Rename: RoutingPresetService.Rename(actor, q.Preset, q.Revision, q.Name); ctx.Message = "Preset renamed; target unchanged."; break;
                    case PresetAction.Delete: RoutingPresetService.Delete(actor, q.Preset, q.Revision); q.Preset = Guid.Empty; ctx.Message = "Preset deleted; target unchanged."; break;
                    case PresetAction.PastePreview:
                        RoutingPresetService.Prepare(actor, player, pos, s, window); q.Page = 0; ctx.Message = "Clipboard staged. Review all pages, then Apply explicitly."; break;
                    case PresetAction.PresetPreview:
                        RoutingPresetService.Prepare(actor, player, pos, s, window, q.Preset, q.Revision); q.Page = 0; ctx.Message = "Preset staged. Review all pages, then Apply explicitly."; break;
                    case PresetAction.OverflowPreview:
                        RoutingPresetService.Prepare(actor, player, pos, s, window, overflow: true); q.Page = 0;
                        ctx.Message = "Overflow staged: unfiltered priority 100. Normal equal-priority ties still apply."; break;
                    case PresetAction.Apply:
                        RoutingPresetService.Apply(actor, player, pos, s, window, q.Preview); ctx.Message = "Routing applied. Future deposits only; contents, labels and access remain unchanged."; break;
                    case PresetAction.Discard: s.ClearPreview(); ctx.Message = "Preview discarded. No additional routing changes."; break;
                }
                current = RoutingPresetService.Inspect(actor, player, pos, s);
                var presets = RoutingPresetService.List(actor); var selected = presets.FirstOrDefault(p => p.Id == q.Preset) ?? presets.FirstOrDefault();
                var preview = s.Preview;
                var before = preview?.Before ?? RoutingRule.Capture(current);
                var after = preview?.After ?? selected?.Rule ?? s.Clipboard ?? before;
                int page = Math.Min(q.Page, Math.Max(0, Math.Max(before.Names.Count, after.Names.Count) - 1));
                bool stale = preview != null && !preview.Consumed && (!before.Equals(RoutingRule.Capture(current))
                    || !RoutingPresetService.SameTarget(s, s.PreviewId, pos));
                string msg = ctx.Message;
                if (stale) msg += " Target changed; discard and review again.";
                if (RoutingPresetFile.Error != null) msg += " " + RoutingPresetFile.Error;
                return new PresetView {
                    Available = true,
                    Selected = selected?.Id ?? Guid.Empty, Preview = s.PreviewId, Clipboard = s.Clipboard != null,
                    Consumed = preview?.Consumed ?? false, Stale = stale, CanApply = preview != null && !preview.Consumed && !stale,
                    Page = page, Message = Short(msg), Before = PresetPage.From(before, page), After = PresetPage.From(after, page),
                    Presets = presets.Select(p => new PresetSummary { Id = p.Id, Revision = p.Revision, Name = p.Name,
                        Priority = p.Rule.Priority, Mode = p.Rule.Mode, Names = p.Rule.Names.Count }).ToArray()
                };
            }
            catch (Exception e)
            {
                // A failed operation must not leave an older proposal selected behind an error frame.
                ctx.Session?.ClearPreview(); ctx.Message = e.Message;
                return new PresetView { Message = Short(e.Message) };
            }
        }
        private static string Short(string s) => s.Length <= 256 ? s : s.Substring(0, 256);
    }
}
