using System;
using System.Linq;
using System.Collections.Generic;

namespace RefinedStorageControl.Loadouts
{
    public readonly struct LoadoutEditResult
    {
        public Guid Selected { get; }
        public string Message { get; }
        public LoadoutEditResult(Guid selected, string message) { Selected = selected; Message = message; }
    }
    public static class LoadoutEdits
    {
        // Actor and mayAdd are trusted game-adapter inputs, never client-provided authority.
        public static LoadoutEditResult Apply(LoadoutStore store, string actor, LoadoutEditRequest request, Func<LoadoutItem, bool> mayAdd,
            LoadoutDraftSession capture = null, Func<IEnumerable<LoadoutCount>> backpack = null)
        {
            var q = LoadoutEditRequest.Read(request.Encode());
            if (capture != null)
            {
                capture.AssertBound(store.WorldId, actor);
                if (q.Action == LoadoutEditAction.BeginCapture)
                {
                    if (capture.Draft != null) throw new InvalidOperationException("Save or discard the current draft first.");
                    capture.Begin(backpack?.Invoke(), store.Get(actor, q.Profile)?.Id ?? Guid.Empty);
                    return new LoadoutEditResult(capture.ReturnProfile, "Backpack draft captured. Edit targets, then Save as new loadout. Current line limit: " + store.MaxLines + ".");
                }
                if (q.Action == LoadoutEditAction.EditCaptureLine)
                { capture.SetTarget(q.Profile, q.Revision, q.Line, q.Target); return new LoadoutEditResult(capture.ReturnProfile, "Draft updated; nothing saved yet."); }
                if (q.Action == LoadoutEditAction.ConfirmCapture)
                    return new LoadoutEditResult(capture.Confirm(store, actor, q.Profile, q.Revision, q.Name).Id, "Captured loadout created.");
                if (q.Action == LoadoutEditAction.DiscardCapture)
                { capture.Discard(q.Profile, q.Revision); return new LoadoutEditResult(capture.ReturnProfile, "Draft discarded; existing profiles unchanged."); }
                if (capture.Draft != null)
                {
                    if (q.Action == LoadoutEditAction.Query) return new LoadoutEditResult(capture.ReturnProfile,
                        "Draft only. Current saved line limit: " + store.MaxLines + ". Edit targets, then save or discard.");
                    throw new InvalidOperationException("Save or discard the capture draft before editing saved profiles.");
                }
                if (q.Action == LoadoutEditAction.Query && q.Profile != Guid.Empty && store.Get(actor, q.Profile) == null
                    && capture.ReturnProfile != Guid.Empty)
                    return new LoadoutEditResult(capture.ReturnProfile, "Capture result refreshed.");
            }
            if (q.Action >= LoadoutEditAction.BeginCapture) throw new InvalidOperationException("Capture session is unavailable.");
            var profile = store.Get(actor, q.Profile);
            switch (q.Action)
            {
                case LoadoutEditAction.Create: return new LoadoutEditResult(store.Create(actor, q.Name).Id, "Loadout created.");
                case LoadoutEditAction.Rename: store.Rename(actor, q.Profile, q.Revision, q.Name); return new LoadoutEditResult(q.Profile, "Loadout renamed.");
                case LoadoutEditAction.Duplicate: return new LoadoutEditResult(store.Duplicate(actor, q.Profile, q.Revision, q.Name).Id, "Independent copy created.");
                case LoadoutEditAction.Delete: store.Delete(actor, q.Profile, q.Revision); return new LoadoutEditResult(Guid.Empty, "Loadout deleted.");
                case LoadoutEditAction.SetLine:
                    if (profile == null || q.Line >= profile.Lines.Count) throw new InvalidOperationException("Line changed; refresh first.");
                    store.SetTarget(actor, q.Profile, q.Revision, profile.Lines[q.Line].Item, q.Target);
                    return new LoadoutEditResult(q.Profile, "Target updated.");
                case LoadoutEditAction.AddItem:
                    if (profile == null) throw new InvalidOperationException("Create or select a loadout first.");
                    if (!profile.Lines.Any(l => l.Item.Equals(q.Item)) && (mayAdd == null || !mayAdd(q.Item)))
                        throw new InvalidOperationException("Choose a current accessible supply or backpack item; refresh if the backpack snapshot is still updating.");
                    store.SetTarget(actor, q.Profile, q.Revision, q.Item, q.Target);
                    return new LoadoutEditResult(q.Profile, "Supply target saved.");
                default: return new LoadoutEditResult(q.Profile, "");
            }
        }
    }
}
