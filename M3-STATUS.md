# M3 current handoff

M3 is authorized by the owner's Start M3 instruction. M0/M2 native acceptance
remains deferred, not passed. M2 implementation is complete; M3 has started with
the pure storage-rule preset foundation. Native storage behavior is unchanged.

## Implemented foundation

- RoutingRule is an immutable snapshot of existing priority and explicit canonical
  item-name filter selections. It contains no device label, disk ACL, owner or
  inventory. Exported mutable NodeConfig/ItemFilter values cannot mutate a preset.
- RoutingPresetStore holds named private actor/world presets, stable ids and
  optimistic revisions. Create/replace/delete are quota checked before publication.
  Copies can be created from the same immutable rule without sharing mutable state.
- RoutingPresetSerializer defines RSCP v1, binds the world, bounds the whole file,
  record counts/text and validates complete input before returning a library.
  Unknown selected item names are retained; there is no native item reconstruction.
- RoutingChangePreview freezes before/after routing and actor/world/target scope.
  Explicit Apply rechecks trusted authority BEFORE reading current target settings,
  rejects stale routing, preserves the latest device label, and consumes its
  confirmation before publication so publisher failures cannot be blindly retried.
- Overflow is ordinary unfiltered priority 100. Ammo/Building Supplies are suggested
  names only; naming a preset never classifies items or changes deposit ordering.
  Empty Allow still accepts nothing; existing withdrawal behavior is unchanged.

Initial bounded library limits: 20 presets per player, 1,024 owners/4,096 presets
per world, 8 MiB accounted metadata; each rule supports up to 4,096 names but must
also fit 48 KiB. Oversized snapshots are refused whole, never truncated. A preset
name uses the existing 1-40 character DeviceNames validation. These are fixed core
bounds in this slice, not newly exposed Settings.xml configuration.

## Still to build

1. Validated host presets.dat persistence, normal save/shutdown integration and
   metadata-only backup/error handling. The serializer alone does not create a
   save file; no presets are currently exposed or saved by the running game.
2. Authenticated co-op commands and an actor/world-scoped clipboard. Capture a
   source only after RoutingSettingsService.TryRead authority; never trust a client
   owner or uploaded target settings as Configure proof.
3. Interface/cabinet UI: create/name/replace/delete presets, copy settings, paste
   preview with before/after mode/priority/explicit selections, then explicit Apply.
4. Apply through current RoutingSettingsService/DeviceInspection authority, current
   role/reach and exact target preview checks. Unknown selections remain saved but
   must be resolved or refused at application; never silently omit them. Denied
   targets remain unchanged. Presets affect future deposits, never redistribute items.
5. Native/co-op acceptance. Initial plan is in M3-TEST-GUIDE.md; none run yet.

Keep labels and disk access/ownership out of presets. Do not reset recovery
journals/identities or relax SAVE-02 gates. Rule/preview types are metadata and
trusted-adapter boundaries, not inventory or permission grants. For future native
publisher exceptions, never infer success or repeat a consumed confirmation.

Validation for this slice: 7,583 automated checks pass (pure models/codec and
existing suite). Native lifecycle/UI/co-op tests are not run.
