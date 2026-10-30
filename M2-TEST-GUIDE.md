# M2 acceptance plan

M2 is authorized with M0 testing deferred. Profiles, metadata persistence,
the terminal editor, authenticated co-op endpoints and shortage previews are
implemented. Whole-backpack capture and restock delivery are still pending.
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
   Restock and bulk capture controls do not exist yet; their steps remain queued.

## Automated foundation evidence

Tools/Build.ps1 compiles the game assembly and the pure test harness, then checks
and packages mod XML/content. The combined suite passes 1,857 checks.

Loadout fixtures cover private owner namespaces, immutable snapshots, stale
revisions, independent duplicates, zero removal, profile/line/world bounds,
lowered settings, exact variants and stable item names, unresolved references,
partial stock, surplus, saturated counts and side-effect-free previews.
Serialization tests cover world/version/bounds/truncation, duplicate owners/
profiles/lines, invalid references/revisions/targets and deterministic round-trip.
Temporary filesystem fixtures cover atomic publication, valid-backup recovery,
invalid-primary preservation, interrupted candidates and two unreadable files.
None of those results constitute actual native save or co-op acceptance.

## Additional profile acceptance (capture step still pending)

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
