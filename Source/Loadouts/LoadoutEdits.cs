using System;
using System.Linq;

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
        public static LoadoutEditResult Apply(LoadoutStore store, string actor, LoadoutEditRequest request, Func<LoadoutItem, bool> mayAdd)
        {
            var q = LoadoutEditRequest.Read(request.Encode());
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
