# M2 acceptance plan

## Current milestone test run (implementation finished; tests deferred)

Install the complete same build on host and independent client; Take packet
schema changed. No console commands are needed. Use a working RSC network with
terminal and physical storage; include powered advanced storage for disk checks.
The steps below supersede older pending-control statements in slice history.

1. Open Terminal -> Loadouts. Create a named profile, add stackable supplies from
   accessible stock/backpack, change targets, rename and copy. Copies must edit
   independently; zero removes a line. Only the current player's profiles appear.
   Try quality gear, armor, disks and nonstackable items: they are excluded.
2. Put two stacks of one supply and an exact variant into the backpack, plus
   supplies only in the toolbelt. Capture backpack. Check combined exact stacks,
   separate variants, no toolbelt/equipment/preferences, and no inventory changes.
   Edit targets/remove rows, name and Save as new loadout. Repeat with Discard.
   Original profiles stay intact. Over-quota/invalid saves preserve the draft.
3. Choose a saved profile with some missing and some surplus supplies. Click
   Restock backpack on host, then remote client. Expect shortage-only stack
   merging, per-line got counts/states and aggregate delivery; no craft/drop or
   surplus clearing. Repeat with zero, partial and sufficient storage stock.
4. Repeat with a full/partly full bag, unresolved reference, locked/in-use source
   and denied disk permissions. Eligible lines should still work, blocked lines
   must be attributable, and inaccessible contents must not leak into previews.
   Toolbelt/equipment never satisfy targets or receive restock placements.
5. Rapid-click Restock. Use a slow controller and change bag contents during a
   budget wait. Fresh counts, native stack sizes, room and shared limits must
   apply. A run never chases consumption past its initial observed shortages.
   Profile changes affect future runs, not the frozen active target list.
6. Fill bag space while a remote reply is in flight. The reply stays retained,
   other transfers remain blocked and nothing drops. Free space to apply once.
   Add matching supplies instead: the pending batch must wait until it fits the
   target (move/use matching supplies), even when there are spare physical slots.
7. Cancel, close the editor, walk out of reach, remove the terminal and revoke
   power/access in separate multi-batch runs. No further source withdrawals
   follow invalidation; committed replies can still arrive exactly once. Closing
   a window must not discard retained items. Reopen to inspect final partial results.
8. Two independent clients request the last stack together. Verify totals are
   conserved and shared budgets/owner turns prevent either bypassing limits.
   An exhausted controller must not block another controller's queued work.
9. Delay/repeat proposals, Take packets, application acknowledgements and state
   replies in controlled fixtures. Exactly one durable Take binds per proposal,
   only full application credits the run, and lost acknowledgement responses
   can resynchronize without taking again or double-crediting a partial result.
10. Drop connection/heartbeats during queued work and during retained delivery.
    New dispatch stops immediately on known disconnect or after the six-second
    lease. Preserve both sides' evidence/native saves on uncertain outcomes.
    Existing proven recovery may finish the original Take and release matching
    metadata; it must not restart the old restock, replay an uncertain Deliver
    intent or invent a refund. Retained state is not a durable inventory file.
11. Save/reload: personal profiles, target variants and limits persist. Unsaved
    capture drafts and live run metadata do not become inventory grants. M0's
    known SAVE-02 limits still apply. Recheck Store/cabinet/crafting regressions.
12. Review both UI modes/scales: no overlap, paging still works for large exact
    references and up to 200 saved lines; progress decorations apply only to the
    matching frozen profile id/revision. In normal operation a lost metadata
    reply permits read-only refresh rather than an automatic repeated mutation.

Evidence supplied: 7,536 automated checks, including protocol/receipt/cancellation
models, plus static XML bounds/overlap/localization validation. These do not prove
native rendering, independent Steam transport, crash atomicity or measured fairness.
All native/co-op acceptance remains explicitly deferred until the combined run.

## Earlier slice-specific notes

M2 is authorized with M0 testing deferred. Profiles, metadata persistence,
the terminal editor, authenticated co-op endpoints and shortage previews are
implemented. Editable backpack capture is implemented; restock delivery is still pending.
No console commands are required. Native UI/co-op acceptance has not been run.

## Current editor walkthrough (queued native acceptance)

1. With the new build on every peer, open a reachable storage terminal and click
   Loadouts in the header. Enter a profile name and Create. The previous terminal
   closes; Back to terminal returns to storage without discarding the profile.
2. Select Network stock or Backpack, then a supply. Enter the desired total in
   Target and click Save target / Add supply. Repeat with several materials and
   ammo variants. Held counts use backpack only; toolbelt/equipment do not count.
3. Select a profile row to change its target. Zero or Remove selected line removes
   that exact line. Unknown old references show unresolved and remain removable.
   Stock counts are estimates, not reserved space or guaranteed delivery.
4. Navigate supply and source pages, switch profiles with the upper arrows,
   rename, Copy, edit the copy, and Delete. Confirm the original is independent.
   The # item-state code distinguishes otherwise similarly named variants.
5. With two independent players, confirm private lists and targets. Move beyond
   eight blocks/remove the terminal: refresh or edit returns no stock/private
   profile payload until authorization is restored. Revoke storage access or
   power while the window is open; periodic refresh clears unusable stock.
6. Change a profile from another same-player editor/request while a line or name
   is selected. The original frozen revision must reject a stale write. Closed
   window, old world, old request and duplicate packets cannot overwrite a new
   view or repeat a metadata command. A delayed reply requires Refresh after
   five seconds to resynchronize; it does not automatically retry the edit.
7. Select an item held only in the remote backpack. The normal native snapshot
   is sent before Add; a still-stale snapshot may reject selection until refresh.
   It must never fall back to toolbelt/preference copies or another player's bag,
   update recovery join proof, or move an item as part of profile editing.
8. Exercise large references and many profiles. Pages adapt to byte budgets;
   max-sized strings/keys must not overflow packet buffers or truncate entries.
   Check the new editor at normal UI scales for overlap and legibility.
9. Save/reload the host and confirm profiles, targets, exact state and revisions.
   Restock does not exist yet; its execution steps remain queued.

## Automated foundation evidence

Tools/Build.ps1 compiles the game assembly and the pure test harness, then checks
and packages mod XML/content. The combined suite passes 1,900 checks.

Loadout fixtures cover private owner namespaces, immutable snapshots, stale
revisions, independent duplicates, zero removal, profile/line/world bounds,
lowered settings, exact variants and stable item names, unresolved references,
partial stock, surplus, saturated counts and side-effect-free previews.
Serialization tests cover world/version/bounds/truncation, duplicate owners/
profiles/lines, invalid references/revisions/targets and deterministic round-trip.
Temporary filesystem fixtures cover atomic publication, valid-backup recovery,
invalid-primary preservation, interrupted candidates and two unreadable files.
None of those results constitute actual native save or co-op acceptance.

## Additional profile acceptance

1. Open a reachable terminal and manage personal Horde Night and Mining profiles.
   Create, rename, duplicate and delete; set target zero to remove a line.
   Duplicating/editing must not change the source profile or another player's data.
2. Add eligible supplies from accessible stock and backpack. Equipment, disks
   and nonstackable items are refused. Item variants/ammunition/metadata cannot
   silently substitute; missing mods remain unresolved and are skipped.
3. Count backpack only: toolbelt/equipment do not satisfy targets. Show target,
   held, missing and accessible stock. Nearly full bags and partial stock must
   not imply reserved capacity or guaranteed completion.
4. Capture backpack supplies into an editable preview before saving. No inventory
   changes or automatic restock should occur from opening/previewing a profile.
5. Use two independent players. Each sees only their own profiles; forged ids/
   owner fields and stale edits cannot cross identities or overwrite newer data.
6. Save/reload with the host. Lower profile/line limits in host Settings.xml and
   restart: preserve existing data; allow existing-line edits/removal while new
   additions obey the new limits. Names/ids/revisions/references remain stable.
7. On disposable closed copies, test invalid profile primary and valid backup,
   two invalid generations and an interrupted tmp. Preserve originals; profiles
   disable if neither generation loads, without disabling normal storage.

## Queued restock execution checks

1. Explicitly restock missing supply quantities, leaving surplus and toolbelt/
   equipment untouched. Do not auto-craft, clear inventory or drop overflow.
2. Compete with other players using limited stock. Shared controller budgets
   and fairness hold; actual per-line results distinguish partial/blocked lines.
3. Change permissions, locks, power, connectivity, backpack and stock after
   preview. Revalidate every transfer; a preview is never transfer authority.
4. Repeated clicks, late replies and retries cannot overfill targets or repeat
   a logical withdrawal. Closing/cancelling stops pending work; completed
   transfers stay committed. Reuse existing correlation/evidence safeguards.
5. Disconnect/save/reload cases must record original request, host outcome,
   client phases and exact item totals. Known M0/SAVE-02 uncertainty is not
   resolved by profiles or matching later counts; no speculative refunds.

M0 tests remain deferred, not passed. Record skipped cases and actual host/client
build hashes when the owner starts a combined native test run.

## Current backpack capture walkthrough (queued native acceptance)

1. Prepare multiple stacks of eligible supplies and at least two exact variants.
   Include supplies only in the toolbelt plus armor, disks and nonstackable gear
   to confirm they are excluded. Open Terminal -> Loadouts -> Capture backpack.
2. Review the draft: exact stacks combine, variants remain separate, targets
   reflect the captured snapshot and profile/inventory totals are unchanged.
   Edit a target, remove a row with zero, and change the draft name. Move backpack
   items afterward: original draft targets must not automatically change.
3. Discard draft. Existing profiles and inventories must remain unchanged. Start
   another capture, edit it and Save as new loadout. Only the new profile is
   created, with all edited targets; save/reload preserves it. No restock occurs.
4. Use a configured line limit smaller than the captured variety. Preview all
   captured rows (up to 200), try saving, and expect refusal without a partial
   profile. Remove enough rows and save successfully. Repeat with a full profile
   quota and invalid name; the draft stays editable and no existing profile changes.
5. In controlled fixtures/native developer tests, exceed hard source/variant/
   target bounds. Capture must refuse the whole operation, never keep only an
   early subset or wrap a target. Empty/no-supported-supply bags get a clear refusal.
6. On an independent client, confirm snapshot sender/world/reach/role checks and
   no preference/toolbelt stock. Forge a stale draft nonce/revision, reopen the
   window or change actor/world: old edits/confirmation cannot address the new
   session. Closing abandons the unsaved draft; no profile file stores it.
7. Repeat/delay confirmation and its response. Publish at most one new profile.
   If the ack is lost, Refresh after five seconds must find the saved result
   without repeating capture or confirmation. A discarded draft cannot be saved.
8. Check both UI modes at normal scales: profile buttons/source choices are
   replaced by Save as new loadout/Discard and review text while drafting.
   Metadata packet limits/paging and localization still hold. Update all peers.

These native checks remain pending. Capture is reference/target metadata only,
not inventory escrow or recovery authority. M0 testing stays deferred.

## Restock coordinator foundation verification

The pure harness now exercises one outstanding batch, fresh held/stock/room/stack
bounds, finite initial-shortage caps under simulated consumption, round-robin line
selection, budget waits, blocked/partial results, duplicate/stale receipts,
cancellation with late acknowledgement and uncertain-delivery blocking. It does
not move native items. There is still no Restock button. RM-A04/A05 stay pending
until UI/host/co-op adapters reuse guarded transfers and existing recovery.

## Host/solo restock walkthrough (queued native acceptance)

1. As local host, connect a terminal to eligible storage. Save a profile with
   multiple stackable supplies and distinct exact variants. Put some matching
   supplies in the backpack and leave surplus of one line. Toolbelt/equipment
   must not satisfy targets. Select the profile and click Restock backpack.
2. Expect shortages only, normal stack merging and no drops. Per-line got counts
   and states plus aggregate delivered status update. Surplus stays untouched.
   Repeat Restock: already satisfied lines must transfer nothing. Rapid repeated
   clicks must not replace an outstanding run or overfill a target.
3. Repeat with insufficient/zero stock, unknown reference and full/partly full
   backpack. Expect attributable blocked/partial lines, retained delivered totals
   and no overflow. Move supplies while waiting for a slow controller budget:
   the next batch must use current counts/room, not the old preview.
4. Use a multi-stack target and click Cancel restock during a budget wait. Close
   the editor, walk out of reach, remove the terminal, cut power, lock/open a
   source container or revoke disk permissions in separate runs. Committed
   deliveries stay; pending batches stop or use only currently eligible providers.
   Reopen to inspect results. A fresh run requires completion/cancellation first.
5. Queue bulk deposits for another owner/controller while one controller is out
   of budget. Verify other controllers progress, same-owner FIFO stays intact,
   and shared controller wattage/throughput limits are not bypassed.
6. Change a profile while its run is active: the run keeps its original targets;
   future runs use the edited revision. Current-row result decorations only apply
   when the shown profile id/revision matches the run. Consumption during a run
   cannot increase total delivery beyond each line's first observed shortage.
7. In a controlled native mutation failure, expect uncertainty to block that run,
   no guessed receipt or automatic refund/retry. Inspect native state/logs; this
   slice adds no durable host recovery guarantee beyond existing SAVE-02 limits.
8. As a remote client, Restock/Cancel buttons must be absent; profile editing and
   capture remain available. Remote restock stays queued until retained no-drop
   co-op delivery is integrated. Do not treat host checks as Steam co-op proof.

These steps are deferred, not passed. Static geometry and pure harness evidence
only accompany this build; RM-A04/A05 remain open.

## Retained remote Take delivery checks (queued native/co-op acceptance)

1. On an independent client, request a normal terminal Take with room, then fill
   that space before the server reply arrives (controlled latency/debug fixture
   may be needed). Expect a retained-delivery message, no world item drop and
   no partial bag addition while known room is smaller than the whole reply.
2. Attempt another Take/Store, cabinet exchange and recovery operation while it
   is retained: all must remain blocked. Free enough ordinary backpack room and
   verify the original exact variant arrives once, then transfers become usable.
3. Close the terminal before freeing space. Tick must still deliver the held
   reply once room exists. Reopen to inspect results. Repeat/delay the same wire
   response: guard correlation prevents a second held stack or application.
4. In controlled insertion fixtures, report a partial insert. Only the exact
   remainder remains held; prefix quantities are never reapplied or dropped.
   Throw during insertion or fail evidence writes: expect blocked uncertainty,
   no automatic retry/refund and preserved evidence. An applied record must not
   precede full placement. A zero-item rejection must release pending normally.
5. Inspect evidence while waiting: reply intent exists without applied outcome.
   After successful full placement, the outcome can appear. It is a memory
   observation, not proof that native .ttp saving completed.
6. Disconnect/restart while holding a reply or after placement before save.
   Preserve both sides' logs/native saves and expect existing uncertainty gates;
   this slice does not grant automatic replay/refund of a recorded Deliver intent.
   Never clear/reset evidence merely to make the test pass.
7. Recheck ordinary Store returns and cabinet exchanges (unchanged behavior).
   Remote Restock controls remain unavailable until the next integration slice.

All these native/co-op checks remain deferred. The pure quantity/evidence
fixtures passing is not independent-client or crash-recovery acceptance.
