# M2 acceptance plan

M2 is authorized with M0 testing deferred. The current slice implements core
profiles, metadata persistence and pure shortage calculations only. There is
no Loadouts tab yet; the gameplay steps below are queued for UI/network and
execution integration. No console commands are required or introduced.

## Automated foundation evidence

Tools/Build.ps1 compiles the game assembly and the pure test harness, then checks
and packages mod XML/content. The combined suite passes 1,800 checks.

Loadout fixtures cover private owner namespaces, immutable snapshots, stale
revisions, independent duplicates, zero removal, profile/line/world bounds,
lowered settings, exact variants and stable item names, unresolved references,
partial stock, surplus, saturated counts and side-effect-free previews.
Serialization tests cover world/version/bounds/truncation, duplicate owners/
profiles/lines, invalid references/revisions/targets and deterministic round-trip.
Temporary filesystem fixtures cover atomic publication, valid-backup recovery,
invalid-primary preservation, interrupted candidates and two unreadable files.
None of those results constitute actual native save or co-op acceptance.

## Queued profile and preview UI checks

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
