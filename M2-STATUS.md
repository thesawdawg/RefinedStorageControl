# M2 current handoff

## Current status: M2 implementation complete; native acceptance deferred

All LOAD-01..07 implementation work is built, including host and remote Restock.
7,536 automated checks pass. Native UI, independent Steam co-op, fault injection
and throughput acceptance are deferred, not passed. M0 remains unaccepted and
existing SAVE-02/recovery limitations remain in force. Older sections below are
slice history; this section supersedes their pending-implementation statements.

Terminal -> Loadouts supports personal profiles, editable backpack capture,
exact-variant shortage previews, Restock backpack and Cancel restock. Shared
controller budgets/routing and owner turns govern batches. Runs freeze targets;
completed counts remain visible, surplus stays untouched, and no crafting or
world overflow drop is used. The first observed shortage caps each run.

Remote restock is host-owned per authenticated actor/world. Start validates the
owned profile revision and terminal. One proposed batch binds to one admitted
Take epoch/id; current native sender bag snapshots and current room/target caps
are checked before queued withdrawal. Every budget retry rechecks connection,
window lease, reach, topology/power, provider ACL/in-use, counts and capacity.
Room/target-capacity heartbeats can reduce a queued batch, never enlarge its
admitted capacity. Final placement independently checks live capacity again.
The server never uses a remote EntityPlayer.bag as the player's authoritative bag.

Client evidence precedes transfer/placement. A retained reply is pending custody,
not delivery credit. Only full bag placement and AppliedObserved trigger a matching
applied receipt. The host checks actor/world/run/ticket/durable identity and exact
outcome count before crediting once. Repeated polls and lost receipt acknowledgements
resynchronize; they never replay a source withdrawal. Restock reports are bounded
separate frames (one exact reference plus up to 200 small results), not expanded
profile pages. Targets/space changing in flight retain the reply until safe.

Cancel/close/disconnect or a six-second lost-window lease stops new dispatch.
Unsubmitted proposals can be abandoned without inventory change. Queued bound
requests finish with a durable zero refusal if cancelled before dispatch; already
committed replies remain retained and can finish after closing. Native mutation
or journal uncertainty blocks rather than guesses a refund. Existing proven Take
recovery can acknowledge a surviving restock binding by original durable identity;
it never restarts an old run or grants inventory from restock metadata. Applied
receipts follow the existing vanilla-style client inventory trust boundary.

Take packets gained run/ticket fields and new restock command/state packages.
Update every peer together with the complete build. Profile files remain RSCL v1;
no new inventory journal, backup fallback or recovery grant was introduced. Live
run metadata is not persisted as custody. Disconnect/restart ambiguity stays
subject to existing proof/manual reconciliation gates, not automatic compensation.

Remaining M2 work: only deferred native/co-op acceptance and fixes from those
results. Use the quick milestone run at the top of M2-TEST-GUIDE.md. M3 routing
presets are the next planned implementation milestone, not started here.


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
1,900 checks; this is not native rendering or actual Steam co-op evidence.

## Backpack capture slice implemented, native acceptance pending

In Terminal -> Loadouts, Capture backpack opens a separate volatile draft of
supported backpack supplies. Repeated stacks combine by exact reference; variants
stay separate. Only the backpack is included, never toolbelt/equipment or saved
preference copies. The host captures the current actor's bag (native latest player
snapshot for remote clients). Capturing and editing do not modify inventory or
existing profiles. Moving items afterward does not silently recapture targets.

Select a draft row to change its target or remove it with zero. Name the draft,
then Save as new loadout to publish it atomically, or Discard draft. Publication
checks all profile/line/world reference limits first; failures retain the editable
draft and leave saved data unchanged. Existing profiles are never overwritten.
Drafts exceeding the current configured line limit remain reviewable up to the
200-variant hard bound, so lines can be removed before confirming. Larger or
unrepresentable captures are refused whole rather than silently truncated.

Draft nonces/revisions bind to actor, world, connection and window. New windows,
disconnect/world reset abandon unsaved drafts; drafts are not in loadouts.dat.
Only a confirmed new profile persists. Metadata replay guards and consumed draft
state prevent duplicate confirmation; Refresh can recover the result of a lost
acknowledgement without publishing again. Old native snapshot recovery proof is
never changed. The view schema changed; update every peer together.

The combined suite passes 1,900 checks. Profile and capture layouts pass static
bounds/overlap/localization checks; this does not prove native rendering/co-op.

## Next slice

1. Explicit restock execution through guarded transfers/shared budgets, fresh
   per-line counts/access/power/stock and room checks, cancellation, one pending
   operation and replay-safe partial results. No auto-craft or overflow drops.
2. Native/co-op acceptance when the owner starts a combined test run.

Profile editing, capture and preview are implemented but await native acceptance.
LOAD-04..06 delivery is still pending; there is no Restock button yet.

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

## Restock coordinator slice (pure, not wired into gameplay yet)

RestockSession/RestockRun now model a private volatile run, frozen profile
revision, round-robin line selection and one outstanding attempt. Fresh trusted
observations bound each proposed batch by shortage, stock, room and native stack
limit. Budget deferral issues no attempt. No automatic stock reservation exists.
Each line can deliver at most its initial observed shortage in a run: consuming
supplies during execution never turns one click into an ongoing keep-stock job.

Only confirmed delivery receipts add to results. Duplicate/foreign/stale receipts
are inert, and invalid quantities leave the pending attempt untouched. Cancel
stops new attempts while retaining both committed counts and outstanding custody.
Uncertainty requires recovery, blocks replacement runs and never replays a take.
A recovered receipt finishes the cancelled run without automatic continuation.
Snapshots/results do not mutate saved profile metadata or represent inventory.

The deterministic fixtures exercise constrained/partial batches, current held
counts, round-robin selection, budget waits, rejection, cancellation, duplicate
and lost/late receipt handling, and bounded simulated consumption. These are
pure model checks, not proof of native transfer behavior or Steam co-op.

Next: integrate the coordinator with terminal actions and the existing guarded
host withdrawal/co-op durable delivery protocol. Keep one session per actor/world
across window changes; enforce the existing global pending-transfer gate too.
Authenticate ownership and validate reach/topology/power/ACL/current backpack and
room immediately at dispatch, not from a metadata preview. Reuse controller-wide
budgets/fair queue rather than inventing a private allowance. Map attempt IDs to
actual durable transfer IDs; acknowledge only confirmed application, never source
debit alone. A disconnected/restarted coordinator is not recovery authority;
existing transfer evidence/outboxes remain authoritative. No Restock button yet.

Current validation: 7,468 automated checks pass, including deterministic restock simulations. No native/restock gameplay acceptance is claimed.

## Current slice: host/solo restock integrated, native acceptance pending

Terminal -> Loadouts -> Restock backpack now runs a saved profile for the local
host. Cancel restock and closing the editor stop future batches; per-line got
counts/states and aggregate status remain visible after completion/reopening.
The selected profile id/revision is checked against the current actor's store.
The run uses a frozen profile and never changes targets or clears surplus.

HostRestockService enqueues one step in TransferQueue's existing owner queue.
Each dispatch and budget retry rechecks world, terminal role/reach, open-window
generation, topology/power, accessible stock, reference validity, backpack-only
held counts and insertion room. Native Withdraw rechecks provider ACL/in-use,
room and shared controller budgets before synchronous bag placement. No overflow
drop path or remote server EntityPlayer.bag is used. Ordinary host SAVE-02/crash
limits remain; this is not a new atomic cross-file inventory transaction.

Budget-limited work now yields its owner turn while preserving owner FIFO.
Other owners/controllers can run rather than waiting behind an exhausted budget.
Frame attempts are bounded by the initial queue size and existing 16-attempt cap.
Completed batches are counted once; pending cancellation cancels a queued intent
without inventing items. Native mutation exceptions block the run as uncertain
for inspection; no automatic retry/refund or new host recovery promise exists.

Remote Restock remains unavailable: ClientSession.Give currently drops overflow
if room changes while a normal Take reply is in flight. Reusing it would violate
LOAD-04. Next implement a no-drop retained delivery contract, correlate each run
attempt with durable transfer identity, and credit only actual bag application.
Keep existing transfer recovery evidence authoritative and global pending guards.
Remote profiles/capture and ordinary manual transfers remain as before.

Validation: 7,473 automated checks pass, including budget-yield FIFO tests and
prior restock simulations. Static host/client profile/capture layouts fit without
overlap and resolve unique localization keys. Native UI/storage/co-op acceptance
has not been run. M0 testing remains deferred; M2 is not complete.

## Current slice: retained co-op Take delivery (restock transport prerequisite)

ClientSession now routes every authenticated Take reply through RetainedDelivery,
not the ordinary store-return drop branch. Reply evidence is recorded before
placement; the reply guard consumes once and the retained payload counts as
pending work. If the whole remaining stack cannot fit, no bag mutation occurs.
Freeing room allows Tick to apply it, even after the terminal closes. Replayed
wire replies cannot create another payload. An unexpected partial native insert
keeps only its exact remainder, so its already placed prefix is never repeated.

AppliedObserved is recorded only after the full reply enters the backpack.
Until then terminal/cabinet/store/recovery initiation stays blocked by Pending.
Mutation exceptions or invalid insertion results stop the retained application;
evidence-write failure also blocks, without another insertion or assumed refund.
Recovery UI no longer treats guard consumption alone as proof of application.
Zero-item refusals complete without constructing inventory. Store/disk return
behavior is unchanged. No network payload or file format has changed.

The retained payload is live connection state backed by the existing immutable
reply evidence, not a new durable inventory/escrow file. Disconnect/restart may
leave an uncertain delivery requiring existing inspection/reconciliation gates;
this slice does not authorize replay of Deliver intents, backup fallback, saved
snapshot replacement or automatic refunds. Existing SAVE-02 limits still apply.

Validation: 7,500 automated checks pass. New fixtures cover full-room deferral,
exact remainder accounting, duplicate/reentrant application, exceptions, quantity
bounds and the reply-intent/applied-evidence boundary. These are pure/model tests;
no actual Steam co-op overflow/disconnect test was run.

Next: connect remote Restock UI/run attempts to this delivery path, validate
current authenticated profile/backpack shortage on the host, share scheduling
and correlate run progress with actual applied receipts. Remote Restock is still
unavailable; host/solo Restock and remote ordinary Take are available. M2 remains
incomplete, and M0/native acceptance is still deferred.
