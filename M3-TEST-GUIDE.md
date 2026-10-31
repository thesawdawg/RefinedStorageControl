# M3 acceptance plan

## Current playable walkthrough (native acceptance deferred)

Install the complete same build on host and independent client. New preset
packages/window require every peer to update. No console commands are needed.
Older foundation notes below describe implementation history, not current limits.

1. Open an interface's normal settings. Use its existing filter buttons/held
   items to make an explicit ammunition Allow list and set priority 10. Choose
   Presets in the settings header. Name it Ammo and Save current. The source
   remains unchanged. Rename/Delete/Replace from target affect only saved metadata.
2. Copy current, close and open a different interface or cabinet's Settings ->
   Presets. Clipboard must persist within your connection. Preview paste or select
   Ammo with the arrows and Preview saved. Inspect before/after mode, priority,
   counts and every page of explicit names. Discard: no settings change. Stage
   again and Apply: only future deposit routing changes; contents and access do not.
3. Preview Overflow on a different destination: After must be None/unfiltered,
   priority 100 and zero names. Apply, name it Overflow and Save current. Eligible
   ammo deposits should prefer the lower-numbered Ammo target. Other priority-100
   matching providers keep normal tie behavior; Overflow is not a separate class.
4. Name an unfiltered priority-50 snapshot Ammo or Building Supplies: its name
   alone must not classify items/change priority. Empty Allow still accepts nothing.
   Save current always captures target settings, never an uncommitted staged rule.
5. While reviewing, change routing through another authorized client/path: Apply
   disappears or refuses stale confirmation. Discard/review again. Rename only the
   device: applying must preserve its latest label. Remove/replace/reload the
   target with identical routing: the live entity/type check must force new review.
6. Revoke disk Configure or native authority, walk out of reach, change actor/world
   or remove a selected item definition before Apply. Target settings/items/ACLs
   must remain unchanged on refusal. Unknown selections persist in the library but
   cannot be silently omitted or substituted at native publication.
7. Use two independent clients: libraries/clipboards are private; reconnect/world
   changes start new clipboard contexts. New windows/Discard invalidate old preview
   tickets. Repeat/delay/reorder requests/replies and lose an Apply acknowledgement:
   metadata/read refresh may resynchronize, but no mutation auto-retry/double Apply.
8. Review large lists across all pages, including a final short page. Test per-player,
   world/name/byte bounds and missing/invalid names. Oversized snapshots refuse
   whole. UI should fit normal scales and show complete explicit selections by page.
9. Save/reload presets; test invalid primary/valid backup, two invalid generations,
   candidate conflicts and wrong-world files in controlled fixtures. Preserve files
   and expect isolated preset errors, never a silently emptied library or journal
   reset. Native normal World.Save and early shutdown must preserve dirty presets.
10. Recheck deposit matching/priority ties, withdrawal visibility/ordering policy,
    disks/power/locks, M2 host/remote restock and manual crafting. No automatic item
    redistribution, source inventory movement or disk ownership/allowlist changes.

All native/co-op steps are still deferred, not passed. Current automated evidence:
7,982 checks plus static XML/layout/localization validation; no actual Steam or
native UI/save/target-replacement acceptance is claimed.

## Earlier detailed acceptance notes


Preset models, validated presets.dat lifecycle and native service are built.
No new preset controls or authenticated RPCs are exposed yet. The steps below
are queued acceptance, not completed native/co-op evidence.

1. Configure a source interface with explicit ammunition selections and priority.
   Copy/save as Ammo. Change the source afterward: saved preset must not change.
   A preset named Ammo with unfiltered settings must remain unfiltered.
2. Open another interface/cabinet and preview Paste. Inspect the exact before/after
   filter mode, selected names and priority. Cancel: no target changes. Apply:
   only routing changes; device name, installed disks, owner/allowlist and inventory
   are unchanged. Existing stored items stay withdrawable under normal permissions.
3. Make an Overflow destination: unfiltered priority 100. A lower-numbered Ammo
   destination wins eligible deposits. Other priority-100 matching destinations
   share ordinary ties; Overflow must not be a new guaranteed-last routing class.
4. Change target priority/filter while a preview is open: confirmation refuses and
   requests fresh review. Rename the target only: applying routing preserves its
   new label. Repeated confirmation cannot publish twice or repeat a failed publisher.
5. Revoke Configure/native authority, move out of reach, remove/swap target or change
   world/player after preview. No unauthorized settings reads/writes or skipped
   bulk targets; no inventory redistribution. Recheck cabinet Configure policy for
   currently installed disks at confirmation, not only when copying the source.
6. On independent clients verify private world/player libraries, revision conflicts,
   clipboard isolation and reconnect/reload behavior. Corrupt/truncate metadata in
   controlled fixtures: preserve files, disable presets as needed and leave ordinary
   storage/recovery alone. Unknown item names must not become replacements.
7. Exercise personal/global/name/byte limits: whole failure, no truncated snapshot
   or partial library entry. Check empty Allow/Block/None modes, retained unknown
   names, labels, pagination, localization and normal UI scales.
8. Recheck existing deposit ordering/matching preference and withdrawal ordering,
   native container locks/in-use, disks/power and M2 restock/crafting regressions.

Pure evidence covers immutable snapshots, world/private ownership, quota failures,
corrupt/truncated codec input, preview authority/conflicts/one-shot confirmation,
label preservation and unchanged ordinary deposit ties. It is not native UI,
Steam transport, disk Configure or persistence lifecycle acceptance.

Validation for this slice: 7,583 automated checks pass (pure models/codec and
existing suite). Native lifecycle/UI/co-op tests are not run.

## Persistence/session slice checks (queued native acceptance)

File helpers, normal save/shutdown hooks, clipboard sessions and native service
are now implemented; the older first-slice status above is historical. There are
still no new preset controls or authenticated RPCs. Future UI acceptance should:

- Save presets, save/reload the world and restart server: same world/player library
  and revisions persist, without changing nodes/disks/items. An untouched library
  need not create presets.dat. Wrong-world files must not load as a new library.
- Corrupt primary with valid backup: use backup without automatic resave. On an
  explicit edit/save, preserve the good backup and archive the bad primary. Two
  invalid generations/orphan candidate disable presets while normal storage works.
  Existing .tmp must never be overwritten to make saving succeed.
- Copy interface -> change window -> preview cabinet: clipboard survives, previous
  preview ticket does not. Recopy while previewing must not change reviewed values.
  New connection/world/player starts a separate context. Closing/cancel/new review
  must invalidate prior confirmation; repeat/failing publication never replays.
- Move out of reach, remove/replace target, revoke Configure/native authority or
  remove a referenced item type before applying. Source/target reads and final
  publication must refuse correctly, leave target settings/items/ACL untouched,
  and request fresh review instead of silently dropping selections.

Pure filesystem/session fixtures verify these data/state boundaries; compiling
native hooks/services does not prove actual World.Save/Steam/UI behavior.

Current slice validation: 7,611 automated checks pass, including real temporary-
file generation/recovery/conflict fixtures and clipboard/session models. Native
lifecycle/authority/UI/co-op acceptance remains pending.
