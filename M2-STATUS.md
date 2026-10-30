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

## Next slice

1. Terminal loadout editor and preview, including item selection from accessible
   stock/backpack and an editable capture-backpack preview.
2. Authenticated host/client profile endpoints: derive actor from sender, scope
   every profile lookup/edit to that actor, check terminal reach/role and validate
   actual stackable-supply eligibility. Exclude equipment/disks and preserve
   unresolved item references; do not accept an arbitrary owner id from a client.
3. Explicit restock execution using current guarded transfers and shared budgets,
   fresh per-line counts/access/power/stock checks, room checks, cancellation,
   one pending operation and replay-safe results. No auto-craft or overflow drops.
4. Native/co-op acceptance using M2-TEST-GUIDE.md after playable integration.

There are no Loadouts controls or profile endpoints in this build yet. Foundation
code is not a completed player workflow. LOAD-01, LOAD-03 and LOAD-07 are partial;
LOAD-02 game eligibility and LOAD-04..06 delivery remain to be integrated.

## Data boundaries

Profiles are metadata, not inventory, escrow or grants. Only currently authorized
stock may enter a live preview; only backpack counts may satisfy a target.
The pure store's actor parameter is a trusted adapter boundary, not proof of
authentication by itself. The next game adapter must enforce that boundary.

loadouts.dat metadata backups are intentionally recoverable. This does not permit
backup fallback or identity reset for transfers.dat or either delivery outbox.
If neither profile generation is readable, preserve both and disable profiles
while normal storage remains usable. Existing temporary files remain for
inspection instead of being silently overwritten. Unknown references are never
loaded as native items by the serializer.
