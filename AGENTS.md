# RefinedStorageControl

Latest change: storage blocks are joined with wires and conduits are retired; read
WIRE-STATUS.md before touching connections or power.

Current feature handoff: M6-STATUS.md. M6 Drone Re-Supply is implemented and passes its
scripted game tests; the by-hand and two-player checks in M6-TEST-GUIDE.md are open. The
Beacon-Pad that extends it is described in BEACON-STATUS.md. M5
implementation is complete; its native/Steam acceptance remains deferred.
M5-TEST-GUIDE.md has the queued no-console run. Dated notes below
preserve slice history and do not supersede this current handoff.

Owner direction: M0 native testing is deferred and M2 implementation is now
authorized despite its outstanding acceptance gates. This supersedes earlier
instructions to block M2 work. Preserve existing recovery safeguards and known
SAVE-02 limits; deferral does not count as a native/co-op/performance pass.

Current M0 handoff: [M0-STATUS.md](M0-STATUS.md) is the authoritative current
implementation/acceptance index. Dated notes below retain their slice history;
new compaction, entity/station coverage and proof-gated terminal restart behavior
supersede their earlier unsupported-scope statements. Native tests are deferred,
not passed; the owner has now authorized M2 implementation despite that deferral.

7 Days to Die mod: a wired storage network for centralized access to connected
containers and powered digital disks, with manual terminal crafting via native
stations. Targets game 3.5.0; managed assembly references come from
`<GameRoot>\7DaysToDie_Data\Managed` via the `GameManaged` msbuild property.

## Start here

1. [DEVELOPMENT.md](DEVELOPMENT.md): current status and next work, new-machine
   setup, build/test/install, the art pipeline, and gotchas already found.
2. `TODO.md` (milestones, what is built and awaiting in-game checks),
   `SPECS.md` (requirements with IDs, acceptance scenarios, open decisions),
   `RefinedStorage-Design.md` (decision record and per-phase implementation
   notes; the source of truth).
3. The owner tests in game from the `P*-TEST-GUIDE.md` files and reports back;
   fix what they find, rebuild with `-Install`, and say what to re-check.

## Layout

- `Source/` — the mod assembly (`RefinedStorageControl.dll`, net48).
  - `Source/Core/` — network topology registry (pure).
  - `Source/Storage/` — disk records, the world disk store (cabinet slots,
    world binding) and binary serialization (pure).
  - `Source/Access/` — owner + allowlist ACLs (pure).
  - `Source/Routing/` — transfer budget, stack placement, provider ordering
    and filters (pure).
  - `Source/View/` — terminal search, categories, sorting and favorites
    ordering (pure).
  - `Source/Crafting/` — ingredient planning, station choice, countdown
    reservations, job records and their file format (pure).
  - `Source/Config/` — `RscSettings`: Settings.xml values, ranges, defaults (pure).
  - `Source/Diagnostics/` — the bounded journal buffer (pure).
  - `Source/Logistics/` — drone docks and Beacon-Pads: cargo holds, routes, flights, recovery, save
    format and window messages (pure).
  - `Source/Game/` — the only layer allowed to touch game/Unity types
    (`IModApi` entry point, `Log`, console commands).
    - `Source/Game/Topology/` — wire tree projection and wire rules.
    - `Source/Game/Providers/` — vanilla container providers, the host
      transfer service, and `rsc net` commands.
    - `Source/Game/Persistence/` — RSC save files (`nodes.dat`, `disks.dat`,
      `jobs.dat`, `aliases.dat`, `logistics.dat`, `monitors.dat`, `power-panels.dat` via `RscSaveFile`) and the save/removal hooks.
      `transfers.dat` uses a dedicated append-only, durably flushed recovery log;
      never delete it or replace it with an older per-file backup. Only the verified
      RecoveryLogFiles projection may compact it; preserve every replay identity.
      `ClientEvidenceFile` also keeps per-world/player snapshots under local user
      data `RefinedStorageControl/recovery/`; these are not in the host save.
    - `Source/Game/Blocks/` — `BlockRscNode` (E action for terminals,
      interfaces and drive cabinets; pickup/destruction hooks; sets the
      `T_Block` tag on bundled models; keeps the vanilla powered tile entity),
      `BlockRscDock`, `BlockRscBeacon` (a composite storage box) and the display-only drone `DockCourier`.
    - `Source/Game/UI/` — XUi controllers and host/client window backends;
      layouts live in `Mod/Config/XUi_InGame/`.
    - `Source/Game/Crafting/` — native station adapter, the host crafting
      service (countdown, dispatch, collection, XP, claim keepalive) and
      `rsc craft` commands.
    - `Source/Game/Net/` — co-op network packages and the client session.
      Write primitives through `(BinaryWriter)_bw`: the game's
      PooledBinaryWriter has span overloads net48 cannot resolve.
    - `Source/Game/Prototypes/` — P0 `rsc proto` commands (dev only).
- `Tests/` — net48 console harness compiling `Source/**` **except** `Source/Game/`.
  This is the purity check: Core/Storage/Access/Routing must never use game or
  Unity types. If the test build needs a game reference, the purity boundary
  has been violated.
- `Mod/` — deployable mod files (`ModInfo.xml`, `Settings.xml`, `README.txt`,
  `Config/`, `UIAtlases/ItemIconAtlas/` icons, `Resources/rsc.unity3d` models).
- `Art/` — Blender scene, 512 px previews, baked textures and FBX meshes for the RSC models;
  all generated by `Tools/Art/rsc_art.py`, which also writes the shipped
  160 px icons to `Mod/UIAtlases/ItemIconAtlas/`. Re-run after changing it:
  `blender -b --factory-startup -P Tools/Art/rsc_art.py -- <repo root>`.
- `Tools/Unity/` — `RscBundle` (Unity 2022.3.62 project; only `Assets/Editor`,
  `Packages`, `ProjectSettings` are source) and `BuildBundle.ps1`, which
  re-exports the Blender models and builds `Mod/Resources/rsc.unity3d` in
  batch mode. The bundle is committed, so `Tools/Build.ps1` does not need
  Unity; re-run `pwsh ./Tools/Unity/BuildBundle.ps1` after changing models.
  The Unity version must match the game's (3.5 b16: 2022.3.62).
- `Release/` — release drafts (Nexus page); never packaged or published by the build.
- `Artifacts/RefinedStorageControl/` — packaged mod produced by the build
  (gitignored).

## Build and test

```
pwsh ./Tools/Build.ps1
```

Builds both projects, runs the test harness, and assembles the packaged mod.
The build fails if the artifact contains any file that also exists in the
game's Managed directory (no game assemblies may ship).

```
pwsh ./Tools/Build.ps1 -Install
```

Additionally mirrors the artifact into `Mods/RefinedStorageControl_Dev` under
the game root so the mod can be loaded in-game without touching this dev
tree. Close the game first — `RefinedStorageControl.dll` stays locked while
it is running.

## Important

- **Never** place a `ModInfo.xml` at the repo root — this repo sits inside the
  game's Mods folder and the game would load the dev tree. The mod manifest
  lives only in `Mod/`.
- Do not commit build output (`bin/`, `obj/`, `Artifacts/`).
- Decisions still open in `SPECS.md` (F08/F09, and the F12 cap value) must not
  be hardcoded as accepted — keep them configurable or unimplemented. When the
  owner accepts a decision, record it in the design doc and SPECS together.
- Pushing, PRs, and publishing (Nexus) need the owner's go-ahead.

## Native player-save checkpoints

Manual Recovery -> Check player save records readback evidence in
<save>/RefinedStorageControl/player-checkpoints.dat (RSCR v1). Preserve it with
the whole save; never delete/rotate it to resolve a mismatch. RecoveryFileMb caps
this separate stream. It does not establish provider/drop durability or ownership.
The native adapter reads ONLY the primary .ttp, version 62, with no .bak fallback.
It requests an ordinary current player snapshot; it never replays a saved bag.

Live same-host recovery is shared by terminal Store/Take and cabinet Insert/Remove
in LiveReplyCache/LiveReplyRecovery. Never serialize/reload those delivery grants.
Cabinet envelopes exclude CabinetView and bind DiskStore.RuntimeId/CustodyVersion;
DiskStore serialization excludes these stamps; cached copies are provenance only. In-game tests
are deferred by the owner to the next major milestone; continue automated checks
and append queued acceptance cases without marking native behavior passed.

Cabinet restart recovery is a separate, proof-gated cabinet-outbox.dat (RSCR v1)
stream. It does NOT reload LiveReplyCache grants. Preserve its payload/checkpoint/
grant tombstones with the whole save; never rotate/delete/restore it alone. Only
an exact primary disks.dat hash matching the LIVE serialized store plus baseline
loaded custody can authorize one saved cabinet reply. Durably retire both live
and saved captured disk grants before sending. RecoveryAdmission captures the
first native join bag per ClientInfo and is never updated by later player saves;
all resume requests must match it, preventing restored-upload inventory washing.


Terminal provider provenance (October 28): remote Store/Take outcomes may append
RMP1 ProviderMutationEvidence after the unchanged v1 evidence prefix/detail.
This records live before/after SHA256 fingerprints, NOT native persistence or
recovery entitlement. Do not grant terminal restart delivery from these hashes.
Capture only touched providers, max 16, 128 KiB serialized hash input each side;
large/failed captures remain explicitly incomplete. Keep raw ItemValue bytes in
container hashes (never normalized stacking keys). No historical inventory writes.


ProviderSaveCheckpointFile owns provider-checkpoints.dat (separate bounded RSCR).
Recovery -> Check providers manually reads ONLY primary disks.dat (read-only,
64 MiB cap), no .bak fallback/forced save/normalization. It compares captured
installed digital identities/slot/record bytes against primary AND live stores.
Historical matches never authorize terminal restart delivery. Physical/uncaptured
providers remain unverified. Preserve this file with the whole host save. No
periodic chunk-load/save hook or background provider readback was introduced.


Physical primary chunk evidence (October 29): physical-chunks.dat is a separate
bounded RSCR stream. Check providers reads only existing <save>/Region/r.*.7rg
files, read-only with FileShare.Read. Never use RegionFile.Get (can create files),
region caches, Chunk.load or tile-entity lifecycle methods for readback. Current
reader handles inspected sector header version 1 and chunk envelope version 47,
with native negative-coordinate indexing, bounds and a 4 MiB inflation cap. It
records envelope hashes only: container contents are STILL unverified, and no
terminal recovery grant may use them. Preserve this file with the whole save.


Physical content decoder update (October 29): CompositeStorageReader is a PURE
restricted v47 chunk/TE19/composite18/storage20/grid2/item9 parser. It rejects
entity-bearing chunks, uninspected non-composite TEs, legacy/unknown versions and unknown
item types instead of instantiating native objects. Historical
physical-chunks.dat outcome v2 requires ALL captured physical post-state hashes
in both primary bytes and current accessible/unused live providers. V1 envelope
observations remain unverified and immutable. Neither version authorizes delivery.


Saved preferences update (October 29): SavedInventoryPreferences now validates
and skips inspected PreferenceTracker toolbelt/equipment/bag arrays inside the
bounded storage payload. Total entries <=4096; nested items use the same bounded
item9 parser. These entries never count as stored stock or alter fingerprints.
No native preferences/items are instantiated/restored and no delivery is granted.


Powered-neighbor coverage (October 29): physical decoding now recognizes saved
TE types 15 (PoweredBlock) and 16 (PowerSource) alongside composites. Both require
TE19, powered payload1 and local version18. Validate placement/power-type/wire
boundaries, consume persistency fields only and never restore power state. Other uninspected
non-composite types and serialized entities remain unsupported. No new grants.


Auxiliary native tile coverage: saved types17/21 traps, type19 trigger and type18
light can now share storage chunks. Traps require inherited local18 PLUS subclass
local18 and bounded owner fields; triggers require enum0..4 with owner only for
motion; light local18 has 27 fixed bytes. Never read network-only ammo/trigger
settings or apply light/power/owner state. Serialized entities and uninspected
native layouts remain unsupported; historical records and grants are unchanged.


## Current recovery implementation rules

RecoveryLogFiles owns atomic primary publication for every RSCR owner. Retain all
identities and latest four phase ids byte-for-byte; .precompact is forensic only.
Never auto-load an older backup. Preserve interrupted .compact.tmp files and fail
closed. RecoveryMaintenance reopens evidence owners only, preserving admission
and live caches; it cannot clear uncertainty or reset replay boundaries.
TerminalOutboxFile audits current outbox replies synchronously at GameStartDone
before MutationReady. Check primary/live provider proof and baseline custody;
retire mismatches durably before remote mutations. Physical claims additionally
require the original startup TE instance via weak ProviderIncarnationProof.
Do not load chunks, invent providers from counts, or re-admit on maintenance.
ResumeDispatchCache is scoped to ClientInfo and reset on world transitions.
Same-token response retry never reclaims; no grant survives a new transport.
SAVE-02 uncertainties remain explicit holds. Native fault, co-op and performance
acceptance remains pending; use M0-STATUS and the combined test matrix.

## Cabinet startup parity and failed-audit maintenance

CabinetOutboxFile now shares SavedReplyStartupAdmission with terminal recovery.
Ready requires the audit to finish for the current DiskStore runtime; the remote
mutation gate requires both journals. Successful admissions persist across normal
maintenance. Attempt.Invalidate marks missing startup prerequisites/open failures;
a failed Attempt can subsequently retire only, never evaluate fresh proof. Keep
this object across stream reopen in BOTH file owners. Reset only on a new loaded
DiskStore runtime. Do not re-admit from later matching disk contents or counts.

## Recovered response availability

ClientSession owns one ResumeReplyInbox per pending resume. Do not clear the
candidate/token merely because a correlated response arrives without a player
or initialized bag. Retain at most 16 KiB immutable bytes, suppress dispatch
retries once observed, and release once from Tick through the existing handler
with all source/evidence/identity/conservation checks. Pending blocks new RSC
mutations and maintenance; UI close does not reset it. Conflicts remain held,
foreign frames are ignored, and disconnect/reset discards the volatile inbox.
Do not infer persistent custody or new grant authority from received bytes.

## M2 foundation and next work

Owner explicitly overrides the M0-before-M2 implementation gate. Start with
M2-STATUS.md; preserve M0 testing debt and all current recovery safeguards.
Source/Loadouts is pure: immutable reference-only profiles, revisions, bounded
RSCL v1 serialization, metadata file handling and shortage planning. Game
Persistence/LoadoutFile loads after DiskFile and saves before shutdown close.
The editor and authenticated metadata endpoints are now built (details below).
Restock execution remains pending. Do not claim native acceptance or invent a
console workflow. Actor derives from authenticated sender, with terminal reach,
actual item eligibility and access-filtered stock. Unknown/type-reused references
remain unresolved; no silent substitutions. UI previews do not reserve stock.
loadouts.dat metadata backups are allowed; recovery-journal backups remain
forensic-only. Never confuse profile metadata with inventory/grant authority.

## M2 editor slice

M2-STATUS.md now describes a playable metadata editor (native acceptance pending).
Terminal header Loadouts opens XUiC_RscLoadouts; LoadoutEdits is the shared pure
command dispatcher. LoadoutPackages derives actor from Sender, never a payload
owner; requires world/role/reach, connection sequence and response correlation.
Do not reset metadata sequence on window reopen. Native remote bag membership
uses Sender.latestPlayerData.bagData, NOT EntityPlayer.bag, with bounded pure
Bag2/Grid2 validation and canonical type/exact-key checks. This is NOT recovery
proof and never updates RecoveryAdmission. Keep UI-selected revisions frozen.
Wire views cap at 60 KiB, rows at six/20 KiB per list. No restock/capture execution
exists yet; next implement editable bulk capture and guarded restock delivery.

## M2 capture slice

Editable backpack capture is now implemented; restock delivery is next.
LoadoutDraftSession holds one private volatile draft, bound to actor/world/window
in each ClientInfo's metadata state. Do not reset its connection sequence on
window reopen. Capture delegates are trusted native backpack-only sources;
clients never submit draft references/counts. Edit only targets with nonce and
revision. Save as new loadout calls atomic LoadoutStore.CreateFromLines; failures
must preserve draft and profiles. No saved-profile overwrite, quantity mutation,
draft persistence or recovery authority. Query resynchronizes a consumed draft's
result after lost ack, never repeats publication. Native tests remain pending.

## M2 restock coordinator foundation

Source/Loadouts/RestockRun.cs is a pure volatile scheduler, not delivery/recovery
integration. Freeze profiles, reobserve each batch, cap delivery to the initial
shortage and preserve one outstanding intent until its actual receipt. Never
retry an uncertain take or forget it on cancellation. Future adapters must retain
one session per authenticated actor/world across windows, enforce global pending
limits and use the existing controller budget/fair queue and durable delivery IDs.
No new profile grants or inventory custody lives in this model. Gameplay UI/host/
co-op integration is next; native tests are still deferred.

## Current M2 host restock integration

Host/solo Restock/Cancel and queued native Withdraw are integrated. See newest
M2-STATUS.md section. HostRestockService holds one local host/world session across
windows; closure cancels, metadata revision freezes targets, each budget retry
revalidates fresh counts/room/access. TransferQueue budget waits now yield owner
turns with FIFO intact; frame work is bounded. Mutation exceptions block instead
of guessing rollback. Remote Restock is still absent: ordinary ClientSession.Give
can drop overflow and must not be reused unchanged. Next add retained no-drop
co-op delivery with actual-delivery receipts and existing durable recovery IDs.
Do not claim a new host SAVE-02 guarantee or native/Steam acceptance.

## Current M2 retained remote Take prerequisite

ClientSession routes Take replies to RetainedDelivery after existing reply
validation/evidence; all retained remainders count as Pending. Never route Take
through the Store overflow-drop path. Wait for whole remaining capacity, retain
exact partial prefixes/remainders and write AppliedObserved only after full bag
placement. Exceptions/evidence failure block rather than retry/refund. Guard
consumption alone is no longer sufficient for recovery UI success. This is live
state, not a new durable inventory or grant. Do not replay Deliver intents or
relax SAVE-02 gates. Remote Restock UI/host shortage/receipt integration is next;
normal co-op Take now uses no-drop retained placement. Native tests deferred.

## M2 final implementation handoff (supersedes pending slices above)

M2 implementation is complete: host and remote Restock/Cancel, profiles/capture,
previews, frozen targets, bounded protocol and exact applied receipts. Start with
the current sections at the tops of M2-STATUS.md and M2-TEST-GUIDE.md. Native/co-op
acceptance is deferred, not passed; M0/SAVE-02 limitations remain unchanged.
RemoteRestockService owns actor/world/connection/window sessions and shared queued
Take dispatch. Native remote bag snapshots are the count authority, never server
EntityPlayer.bag. One proposal binds to one durable Take epoch/id; credit only a
matching known full applied outcome. The client acknowledges only after retained
placement and applied evidence. Replay/polls must never start another source take.
Disconnect/lease/close cancels future dispatch, not committed custody. Existing
proven recovery may retire matching volatile metadata; it grants no new inventory
or automatic Deliver-intent replay/refund. New Take fields/packages require all
peers to update. RSCL/recovery formats are unchanged. Next milestone is M3 routing
presets; no M3 implementation started in this turn.

## Current M3 start (supersedes M2-next statements)

Owner requested Start M3. See M3-STATUS.md and M3-TEST-GUIDE.md. Only pure preset/
codec/preview foundations are built; native presets.dat lifecycle, authenticated
clipboard/co-op and interface/cabinet UI are next. M0/M2 native acceptance stays
deferred. RoutingRule must stay immutable and contain only priority/filter names,
not device labels, ACL/owner or inventory. Capture native settings only through
RoutingSettingsService authority. Each explicit Apply must recheck role/reach/
Configure and stale routing, preserve current label and refuse unknown selections
rather than silently drop them. Failed/denied targets stay unchanged; consumed
publisher confirmations cannot be replayed. Keep Overflow as ordinary priority
100 and names as labels, without automatic categories or redistribution.

## Current M3 persistence/service slice

RoutingPresetFile now loads/saves/closes presets.dat on normal lifecycle; validated
metadata backup policy is in RoutingPresetFiles (not inventory recovery). Preserve
candidate conflicts and invalid generations; never clear files to force a save.
RoutingPresetSession holds connection-private actor/world clipboard across windows,
clears previews on window change and freezes reviewed after-values. Native
RoutingPresetService is the adapter boundary for copy/library/preview/Apply; use
current reach and RoutingSettingsService/DeviceInspection authority and never
publish directly from an RPC payload. Derive actor/player from host/Sender.
UI/authenticated endpoints are still pending. Native tests remain deferred.
Next implement bounded private RPCs and paginated before/after preset UI.

## Current M3 UI/co-op integration (supersedes pending slices)

M3 implementation is present. Start at the tops of M3-STATUS.md/M3-TEST-GUIDE.md.
Settings -> Presets on interface/cabinet uses XUiC_RscPresets, PresetProtocol and
PresetEditorService with native authority via RoutingPresetService. RPC actor/
player comes from Sender; sequence ids span windows. No uploaded rule or owner.
Copy/clipboard is private per connection/world; a source read needs Configure.
Apply uses server preview id, fresh settings/authority, and a live placement
(`ConduitTopology.Placement`)/block-type stamp so replacement/reload requires new review. Pages include all
explicit names, 12 per column, bounded 60 KiB frames. Save current/replace capture
TARGET, not staged values. Preserve labels/ACL/items and ordinary routing policy.
Only Query may resynchronize after timeout; never auto-retry mutations. All peers
must update for new packages/window. Native/Steam/lifecycle/regression acceptance
stays deferred; M0/M2 gates and SAVE-02 limits remain unchanged. M4 is next.

## Current M4 start (supersedes M3-next notes)

M4 is authorized. Start at M4-STATUS.md and M4-TEST-GUIDE.md. Source/Stock contains
pure target sets, stored-only previews, explicit recipe/batch planning and one-
shot manual confirmation. No native file/UI/RPC integration exists yet. Durable
placed-controller Guid binding must be established; do not reassign plans by
position/label/NodeId. Legacy CraftJob position/name/quality is insufficient for
exact controller/output attribution. Count actual authorized stored items only,
never backpack or uncollected work; warn on relevant visible work separately.
Native refresh/signatures/readiness are trusted adapter inputs, never proof from
a client. Route actual confirmation through the existing validated manual craft
request/countdown once. No recursive/automatic jobs, retries/refunds or recovery
gate relaxation. Native M0/M2/M3 acceptance remains deferred, not passed.

## Current M4 persistence/identity slice (supersedes pending notes)

RSCK v1 stocktargets.dat and StockTargetFile lifecycle are built. StockTargetFiles
is metadata-only backup policy, never inventory/evidence recovery. Preserve bad
generations/candidate conflicts and revision tombstones. No file until dirty.
ControllerIdentity uses native server-only ChunkCustomData, random per-placement
Guid with world/chunk-scoped key/payload; no powered TE serialization patch.
BlockRscNode placement/removal hooks mint/retire, unload preserves, legacy missing
binding mints on first native resolve. Never reattach plans by position or accept
an RPC Guid as current native authority. Native lifecycle acceptance is pending;
8,064 checks cover models/codecs/files/framing fixtures only. Next native stock/
recipe/reliable work attribution and target UI/co-op. No keep-stock UI exists yet.
Read M4-STATUS.md/M4-TEST-GUIDE.md; deferred acceptance and SAVE-02 remain open.

## Current M4 native planning slice (supersedes adapter-pending notes)

StockService now provides trusted actor/player + reachable live terminal + current
powered network/controller scope, stored-only counts, guarded target edits and
recipe/review/one-shot confirmation APIs. StockCraftAdapter shares CraftService
formulas/planner/chooser. Never accept a client signature, actor or Guid as native
authority; next add bounded private window/connection sessions and terminal UI.
Capture original terminal/player/station instances; no preview-time reservations.

jobs.dat writes RSCJ v2 optional CraftOutputAttribution; reads v1 without inventing
bindings and preserves XP/ledger. Freeze eligible exact output/effective batch and
world/controller identity at dispatch. Own-only work uses live matching tags/
completions plus owed jointly bounded by physical output; unknown/pending/legacy/in-use/
unloaded is warning-only. Never derive exact progress from position/name or count
it as stored. Bound countdowns/jobs reject controller replacement. v2 is forward-
only: restore matching whole save/build to roll back, never an inventory refund.
8,098 automated checks pass; native acceptance remains deferred. No keep-stock UI/
RPC exists yet. M4-STATUS.md/M4-TEST-GUIDE.md are current; M4 is not finished.

## Current M4 integration complete (supersedes UI-pending notes)

M4 implementation is complete. Terminal -> Keep stock uses XUiC_RscStock,
StockEditorService and StockEditorSession with live native authority via StockService.
New StockEdit/StockState packages derive actor/player from registered Sender;
no uploaded item bytes/signature/actor. Opaque host row/recipe/review tickets,
private connection/window scope, revision freeze while typing, close/15s lease
cleanup and response epoch/world/window/id matching protect editing/submission.
Confirm clears its ticket before publication; only Query resyncs after timeout.
All peers update. Keep numeric target edits and review separate; no auto-craft.

8,169 checks pass; Tools/Check-StockUi.py validates 50 explicit element bounds,
localization and IDs, not native font/scale/Steam. M4-STATUS.md is current; the
no-console run starts M4-TEST-GUIDE.md. Native M0/M2/M3/M4 acceptance and SAVE-02
limits remain open. Next planned feature stage is M5; it is not started here.

## Current M5 complete (supersedes M4-next notes)

Read M5-STATUS.md and M5-TEST-GUIDE.md. TEAM-01..06 implementation is present;
native/Steam/fault/lifecycle acceptance is deferred. Source/Supply is pure, with
RSCB v1 supplyboards.dat metadata/receipt replay boundaries. SupplyBoardFiles must
never fallback/promote/reset/evict history to unblock operations. All mutations
commit immediately; preserve candidate/primary/backup on errors. Pending consumed
operations never reroute, auto-credit or refund; known unused approvals may settle
zero. Board membership and disk ACLs are separate; native controller modification
authority is required to create, host-derived identity for every action.

SupplyEditorService/Access and SupplyContributions use current native controller
Guid, terminal/player/reach/network and owner/member scope. Terminal Supply uses
opaque reference tickets and private correlated metadata sessions. Material search
includes public eligible catalog defaults and authorized exact stored variants;
public references grant no items. Contribution approvals bind exact selected line,
actor/window/controller and cap request headroom before backpack debit. Existing
Store source/outcome/reply custody is reused; Store now carries a permit Guid.
Credit only actual accepted outcomes once. All Store returns now retain without
drops, with original-slot preference and application evidence after full placement;
ordinary budget retries remain, supply attempts never auto-retry. Update all peers.

8,787 checks and static Supply(61)/Stock(50) element checks pass; no native proof.
Known SAVE-02 and previous milestone gates stay open. M6 is next, not started.
