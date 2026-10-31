# M3 acceptance plan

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
