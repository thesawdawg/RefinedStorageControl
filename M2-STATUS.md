# M2 current handoff

The owner explicitly deferred M0 testing and authorized M2 implementation.
M0 remains unaccepted; its existing recovery safeguards and known SAVE-02
limitations remain in force. No new testing or approval is required to continue
the authorized M2 work.

## First slice: foundation implemented

- Personal profiles with create, rename, duplicate, delete and exact-line targets.
  Zero removes a line; duplicates edit independently. Profile ids and positive
  revisions protect against stale edits. Returned snapshots are immutable.
- Stable item name plus exact serialized ItemKey. References contain no item
  quantities in custody. Missing or incompatible items can remain unresolved.
- Host settings MaxLoadoutsPerPlayer=20 (1-100) and MaxLoadoutLines=40 (1-200).
  Lowered limits preserve existing profiles and allow existing-line edits/removal.
- World-bound RSCL v1 loadouts.dat, ordinary World.Save and early-shutdown hooks.
  Metadata primary/backup validation, flushed/validated atomic publication,
  preservation of invalid originals and refusal to overwrite an interrupted tmp.
- Pure shortage planner: target, backpack held, missing, accessible stock and
  available-for-shortage count. Surplus stays untouched; exact variants and
  canonical type names do not substitute. Unknown references offer zero stock.
  Counts saturate safely. This is an estimate, not a reservation or capacity proof.

The combined suite passes 1,800 automated checks, including profile, malformed
save, resource-bound, preview and real filesystem publication/backup fixtures.
Compilation/filesystem evidence is separate from native game/co-op acceptance.

Technical bounds are documented under LOAD-01..07 in SPECS.md. These metadata
limits do not change F12 controller budgets or any recovery-journal rules.

## Editor slice implemented, native acceptance pending

Open a terminal and select Loadouts in its header. The separate editor supports
personal profile creation, rename, independent copy and deletion; six-row supply
pages show target, backpack-held, shortage and authorized stock estimates. Choose
from Network stock or Backpack, set a target, and Save target / Add supply. Zero
or Remove selected line removes the selected reference. Back returns to terminal.

Host and client use the same pure edit dispatcher. The host derives actor from
ClientInfo, verifies world/terminal role/eight-block reach, and filters stock with
current access/power/in-use/slot rules. New references require supply eligibility
and currently accessible stock or the sender's native latest backpack snapshot.
That latest snapshot is NOT the immutable join proof and never authorizes item
recovery. Bag2/Grid2 readback is bounded; preference copies never count as stock.

Stackability, stack size, quality, disk and equipment exclusions are checked.
Unknown or reused numeric type ids are rejected before native reconstruction;
full serialized item framing is validated separately. Unresolved existing lines
remain editable/removable. UI item-state codes distinguish exact variants.

Connection-scoped increasing request ids reject replayed metadata commands;
window/world/epoch/request correlation ignores stale responses. Row selections
freeze the original profile revision. The editor refreshes stock every two
seconds; a lost metadata reply can be resynchronized with Refresh after five
seconds, without automatically repeating a mutation. Metadata editing never
performs inventory transfers. Every peer must update together for the new packages.

Wire messages are capped at 60 KiB, with at most 100 private profile summaries
and six rows per list. Each list has a 20 KiB byte budget and adapts pagination
for large references instead of truncating them. The combined suite now passes
1,857 checks; this is not native rendering or actual Steam co-op evidence.

## Next slice

1. Editable capture-backpack preview and explicit confirmation before saving.
   Backpack item selection is available now; whole-backpack capture is not.
2. Explicit restock execution through guarded transfers/shared budgets, fresh
   per-line counts/access/power/stock and room checks, cancellation, one pending
   operation and replay-safe partial results. No auto-craft or overflow drops.
3. Native/co-op acceptance using M2-TEST-GUIDE.md when the owner starts testing.

LOAD-01/02/03 and the UI/network part of LOAD-07 are implemented but awaiting
native acceptance. LOAD-04..06 delivery and bulk capture remain unimplemented.
There is no Restock button or inventory mutation in the editor yet.

## Data boundaries

Profiles are metadata, not inventory, escrow or grants. Only currently authorized
stock may enter a live preview; only backpack counts may satisfy a target.
The pure store's actor parameter is a trusted adapter boundary, not proof of
authentication by itself. The game adapter enforces that boundary using the authenticated sender.

loadouts.dat metadata backups are intentionally recoverable. This does not permit
backup fallback or identity reset for transfers.dat or either delivery outbox.
If neither profile generation is readable, preserve both and disable profiles
while normal storage remains usable. Existing temporary files remain for
inspection instead of being silently overwritten. Unknown references are never
loaded as native items by the serializer.
