# M3 acceptance plan

Only pure preset/codec/preview foundations are built. No new in-game controls or
presets.dat save integration exist yet. The steps below are queued acceptance,
not currently playable functionality or completed native/co-op evidence.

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
