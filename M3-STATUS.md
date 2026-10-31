# M3 current handoff

## Current status: M3 implementation complete; native acceptance pending

Interface E -> settings -> Presets now opens the private preset editor. For a
drive cabinet use its Settings button, then Presets. Host and remote adapters
support Save current, Replace from target, Rename/Delete, Copy current, Preview
paste, Preview saved, Preview Overflow, page review, explicit Apply and Discard.
No console commands are needed. Empty Allow accepts nothing; names such as Ammo
or Building Supplies classify nothing. Overflow is unfiltered priority 100 with
ordinary matching/position ties, never a special guaranteed-last provider.

Before/after mode, priority, counts and sorted explicit names are shown in
12-name pages. All 4,096 possible selections can be reviewed without truncating
stored snapshots. A saved/clipboard view without a staged preview cannot enable
Apply. Changes in target routing mark a review stale; device names may change
independently and the latest label is preserved. Replacement/reload of the live
tile entity or block type invalidates the native preview even with equal settings.
Applying publishes routing only; it neither moves inventory nor copies ACL/owner.

Co-op requests derive actor/player from Sender and keep session/clipboard private
to connection/world. Monotonic command identities span windows; responses bind
world/epoch/window/request. No uploaded owner or rule is trusted. Every native
read/application rechecks reach, role and existing Configure/native policy.
Closing/discard/new window invalidates the preview while clipboard stays within
the current connection. Host context resets on world changes. Mutation replies
are never automatically replayed; timeout polling only reads current state.

Frames cap at 60 KiB, twenty summaries and twelve names per before/after column.
Independent strings/counts/enums/flags/selection/can-apply invariants are validated.
One-time server preview ids remain the apply boundary. Save/replace capture the
CURRENT TARGET settings, not uncommitted after-values; Apply first if you want to
save the staged result. Presets persist through existing presets.dat lifecycle.
Metadata save errors are surfaced; unreadable preset storage still leaves normal
storage/recovery available. Unknown names persist but native apply refuses them.

Validation: 7,982 automated checks pass, including full 4,096-name pagination,
large UTF-8 pages, malformed frames and apply state flags, plus previous file/
session/authority/conflict fixtures. Static window registration, both Apply
visibility modes, bounds/separation and localization pass. Compilation/static
checks do not prove native rendering, target lifecycle or actual Steam transport.

Remaining: deferred native UI/co-op/authority/save lifecycle and regression
acceptance, using the quick run at the top of M3-TEST-GUIDE.md. All RULE-01..05
implementation is present; M0/M2 deferred acceptance is not retroactively passed.
Update every peer with the complete build for new window/packages. M4 keep-stock
targets/manual replenishment is the next planned milestone, not started here.

## Earlier slice history


M3 is authorized by the owner's Start M3 instruction. M0/M2 native acceptance
remains deferred, not passed. M2 implementation is complete; M3 has started with
the pure foundation plus preset-file lifecycle and native routing service.
Transport/UI integration is still pending; ordinary storage behavior is unchanged.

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

1. Authenticated co-op commands with per-connection session ownership and monotonic
   request/window/reply guards. Native services exist but no RPC is exposed yet.
2. Interface/cabinet UI: create/name/replace/delete presets, copy settings, paste
   preview with before/after mode/priority/explicit selections, then explicit Apply.
3. Wire host and remote adapters to RoutingPresetService, not direct store writes.
   Unknown selections remain saved but must be resolved or refused on application;
   never silently omit them. Presets affect future deposits, not existing contents.
4. Surface file errors, missing clipboard and stale/consumed preview status without
   inferring a completed save or silently repeating a publisher.
5. Native/co-op acceptance. Initial plan is in M3-TEST-GUIDE.md; none run yet.

Keep labels and disk access/ownership out of presets. Do not reset recovery
journals/identities or relax SAVE-02 gates. Rule/preview types are metadata and
trusted-adapter boundaries, not inventory or permission grants. For future native
publisher exceptions, never infer success or repeat a consumed confirmation.

Validation for this slice: 7,583 automated checks pass (pure models/codec and
existing suite). Native lifecycle/UI/co-op tests are not run.

## Preset persistence and native service slice

RoutingPresetFile now loads presets.dat after the disk world identity, saves dirty
metadata on normal World.Save and early shutdown, and clears state when closing.
Save guards match both path and world. Bad metadata disables presets without
throwing into ordinary storage. No empty file is written until an actual edit.

RoutingPresetFiles validates primary then backup in the same world, treats an
orphan .tmp as evidence rather than a new world, creates candidates exclusively,
flushes/revalidates before replace and never overwrites an existing candidate.
Normal saves retain the previous generation; after backup recovery, an explicit
edit/save archives the bad primary while preserving the known-good backup.
These are metadata backups, never inventory/journal rollback inputs.

RoutingPresetSession now owns an immutable private clipboard across windows and
one scoped preview. A new window invalidates preview id but retains clipboard;
a new actor/world/connection context starts separately. Recopying never silently
changes an existing preview. Confirmations still recheck scope, authority and
current target routing and cannot be replayed after publication/failure.

RoutingPresetService is the trusted host/remote adapter boundary for list, source
capture/save, rename/delete, copy, staged preset/clipboard/Overflow, and Apply.
It checks current world/store/session, source/target reach and the existing
RoutingSettingsService/DeviceInspection Configure/native policy. Publication
rechecks native authority/item-name validity and preserves current labels. The
caller must derive actor/player from host identity or authenticated Sender and
keep the session connection-private. No uploaded owner/rule conveys authority.

No new preset controls or network packages exist yet, so player-facing preset
creation/application is still unavailable. Next wire authenticated co-op endpoints
and interface/cabinet UI with bounded paginated before/after views. Native file
lifecycle, reach/Configure and co-op acceptance are not proven by compilation.

Current slice validation: 7,611 automated checks pass, including real temporary-
file generation/recovery/conflict fixtures and clipboard/session models. Native
lifecycle/authority/UI/co-op acceptance remains pending.
