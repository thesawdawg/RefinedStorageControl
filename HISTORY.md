# History of the work notes

Notes that agents and the owner kept while M0 to M5 were built (October 2026) and until the mod packs of December 2026.
They were in AGENTS.md, DEVELOPMENT.md and TODO.md and are kept here word for word, oldest decisions included. Words such as
"current", "next" and "pending" mean the day of the note. For today, read [STATUS.md](STATUS.md).

**Still binding:** the notes about recovery files, saved replies and grants say why that code is strict. Read those on a file before
you change it, together with [M0-STATUS.md](M0-STATUS.md).

## From AGENTS.md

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

### Native player-save checkpoints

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


### Current recovery implementation rules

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

### Cabinet startup parity and failed-audit maintenance

CabinetOutboxFile now shares SavedReplyStartupAdmission with terminal recovery.
Ready requires the audit to finish for the current DiskStore runtime; the remote
mutation gate requires both journals. Successful admissions persist across normal
maintenance. Attempt.Invalidate marks missing startup prerequisites/open failures;
a failed Attempt can subsequently retire only, never evaluate fresh proof. Keep
this object across stream reopen in BOTH file owners. Reset only on a new loaded
DiskStore runtime. Do not re-admit from later matching disk contents or counts.

### Recovered response availability

ClientSession owns one ResumeReplyInbox per pending resume. Do not clear the
candidate/token merely because a correlated response arrives without a player
or initialized bag. Retain at most 16 KiB immutable bytes, suppress dispatch
retries once observed, and release once from Tick through the existing handler
with all source/evidence/identity/conservation checks. Pending blocks new RSC
mutations and maintenance; UI close does not reset it. Conflicts remain held,
foreign frames are ignored, and disconnect/reset discards the volatile inbox.
Do not infer persistent custody or new grant authority from received bytes.

### M2 foundation and next work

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

### M2 editor slice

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

### M2 capture slice

Editable backpack capture is now implemented; restock delivery is next.
LoadoutDraftSession holds one private volatile draft, bound to actor/world/window
in each ClientInfo's metadata state. Do not reset its connection sequence on
window reopen. Capture delegates are trusted native backpack-only sources;
clients never submit draft references/counts. Edit only targets with nonce and
revision. Save as new loadout calls atomic LoadoutStore.CreateFromLines; failures
must preserve draft and profiles. No saved-profile overwrite, quantity mutation,
draft persistence or recovery authority. Query resynchronizes a consumed draft's
result after lost ack, never repeats publication. Native tests remain pending.

### M2 restock coordinator foundation

Source/Loadouts/RestockRun.cs is a pure volatile scheduler, not delivery/recovery
integration. Freeze profiles, reobserve each batch, cap delivery to the initial
shortage and preserve one outstanding intent until its actual receipt. Never
retry an uncertain take or forget it on cancellation. Future adapters must retain
one session per authenticated actor/world across windows, enforce global pending
limits and use the existing controller budget/fair queue and durable delivery IDs.
No new profile grants or inventory custody lives in this model. Gameplay UI/host/
co-op integration is next; native tests are still deferred.

### Current M2 host restock integration

Host/solo Restock/Cancel and queued native Withdraw are integrated. See newest
M2-STATUS.md section. HostRestockService holds one local host/world session across
windows; closure cancels, metadata revision freezes targets, each budget retry
revalidates fresh counts/room/access. TransferQueue budget waits now yield owner
turns with FIFO intact; frame work is bounded. Mutation exceptions block instead
of guessing rollback. Remote Restock is still absent: ordinary ClientSession.Give
can drop overflow and must not be reused unchanged. Next add retained no-drop
co-op delivery with actual-delivery receipts and existing durable recovery IDs.
Do not claim a new host SAVE-02 guarantee or native/Steam acceptance.

### Current M2 retained remote Take prerequisite

ClientSession routes Take replies to RetainedDelivery after existing reply
validation/evidence; all retained remainders count as Pending. Never route Take
through the Store overflow-drop path. Wait for whole remaining capacity, retain
exact partial prefixes/remainders and write AppliedObserved only after full bag
placement. Exceptions/evidence failure block rather than retry/refund. Guard
consumption alone is no longer sufficient for recovery UI success. This is live
state, not a new durable inventory or grant. Do not replay Deliver intents or
relax SAVE-02 gates. Remote Restock UI/host shortage/receipt integration is next;
normal co-op Take now uses no-drop retained placement. Native tests deferred.

### M2 final implementation handoff (supersedes pending slices above)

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

### Current M3 start (supersedes M2-next statements)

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

### Current M3 persistence/service slice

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

### Current M3 UI/co-op integration (supersedes pending slices)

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

### Current M4 start (supersedes M3-next notes)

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

### Current M4 persistence/identity slice (supersedes pending notes)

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

### Current M4 native planning slice (supersedes adapter-pending notes)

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

### Current M4 integration complete (supersedes UI-pending notes)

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

### Current M5 complete (supersedes M4-next notes)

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


## From DEVELOPMENT.md

The move to game 3.5.0 b16 is complete: see [GAME-3.5.md](GAME-3.5.md) for changes,
results, known issues and how to host from Linux.

Current work: M6 Drone Re-Supply is implemented and passes its scripted game tests.
Start at M6-STATUS.md; M6-TEST-GUIDE.md has the open by-hand and two-player checks.
Earlier deferred native acceptance is still deferred, not passed.

Earlier: M4 keep-stock/manual replenishment started. Pure target/shortage/
manual-batch confirmation foundation is built; native identity, persistence,
adapters and UI/co-op are next. Start at M4-STATUS.md and M4-TEST-GUIDE.md. All
previously deferred native acceptance remains deferred, not passed.

Earlier milestone handoffs follow.


Current work: M3 implementation is complete, including authenticated co-op and
private preset/copy-paste UI. Native/Steam/lifecycle acceptance is deferred.
Start at M3-STATUS.md and M3-TEST-GUIDE.md; M0/M2 acceptance also remains deferred. Older sections retain slice history.


M2 is now authorized with M0 testing deferred. See [M2-STATUS.md](M2-STATUS.md).
M2 implementation is complete, including host/remote Restock and applied receipts.
Native/co-op acceptance is deferred. See the current handoff/test guide:
[M2-STATUS.md](M2-STATUS.md), [M2-TEST-GUIDE.md](M2-TEST-GUIDE.md).
Validation: 7,536 automated checks; static layouts/localization pass.

Current recovery implementation and remaining acceptance gates are consolidated
in [M0-STATUS.md](M0-STATUS.md). The newest build passes 1,735 automated checks;
older check counts and unsupported-scope statements below are slice history.
Recovery maintenance, same-connection response retries, bounded entity/station
readback and startup-proof-gated terminal restart replies are now implemented.
The native fault/co-op/benchmark gates remain open; M0 is not accepted.

### 1. Where things stand (October 28, 2026)

**Wire network, `feat/wire-network` (December 28, 2026):** storage blocks are joined with the game's wire tool, and
conduits are retired. See [WIRE-STATUS.md](WIRE-STATUS.md) and SPECS WIRE-01..10. Worlds that use conduits keep
doing so until the host switches them. The choice is saved in `<save>/RefinedStorageControl/connections.dat`, and
the wires in the game's `power.dat`; include both in backups.

| Phase | State |
|---|---|
| P0 feasibility | Closed. [P0-FINDINGS.md](P0-FINDINGS.md) |
| P1 physical storage (network, interfaces, terminal, co-op packages) | Built, host-tested in game |
| P2 digital storage (disks, cabinets, ACLs, destruction, recipes/gates) | Built, host-tested in game |
| P3 terminal crafting (native stations, countdown, jobs, XP, claim keepalive) | Built; crafting and output collection host-tested |
| P4 release prep | Settings file, journal, disk export, docs, final names, icons and block models done |

**Open work, in order** (details in [TODO.md](TODO.md)):

1. The owner's full in-game test run: the [P2](P2-TEST-GUIDE.md) and [P3](P3-TEST-GUIDE.md) guides, the co-op checks, and the [acceptance scenarios](SPECS.md#11-acceptance-scenarios). Fix what it finds.
2. The P4 performance benchmark (24 interfaces, 2 terminals, 2 cabinets, 3 players), which settles F12 (the final advanced transfer cap).
3. A balance review of recipe costs and unlock levels (`Mod/Config/recipes.xml`, `progression.xml`).
4. Optional: world models for dropped and held disks; disks still use the vanilla electrical-parts model.
5. Nexus page: [Release/NEXUS.md](Release/NEXUS.md) needs version, permissions and screenshots. Publishing needs the owner's go-ahead.

Known gaps already accepted are listed under "Known gap" in [RefinedStorage-Design.md](RefinedStorage-Design.md).

#### M1 implementation complete on the conduit branch

All-device Inspect, saved device names/container aliases, terminal Network
diagnostics and action receipts are built (447 automated checks). Gameplay
acceptance remains pending: [M1-TEST-GUIDE.md](M1-TEST-GUIDE.md). Container aliases:
interface hold-E -> Inspect -> Container aliases; native storage access and build
permission are required to edit. Transfer Result shows accepted/unmoved counts,
destination/source quantities and mixed reasons after one action finishes.

New world file: aliases.dat (RSCA v1) stores display metadata and stale-edit tokens;
composite block add/remove clears it, unload preserves it. Include it in whole-save
backups. nodes.dat still writes v2 and accepts v1. Every peer must update together:
inspection/transfer package schemas changed. Next work is M0 item-loss/co-op and
benchmark gates before M2 loadouts; M1's own UI/provider/alias playtests are open.

#### Latest M0 follow-up

Routing settings now use one host authority service for UI/packages/player console:
native build permission plus Configure on every installed cabinet disk. Denied
reads clear client settings; edits revalidate current grants. The shared pure
policy passes automated coverage (459 total checks); build/package/dev install
passed on October 26, 2026. Follow [M0-TEST-GUIDE.md](M0-TEST-GUIDE.md) for native
claim/co-op acceptance. Terminal request/reply replay guards now serialize both
stores and takes, validate conservation before delivery and defer a reply while
the local player is temporarily absent. Every peer must update: Store/Take/Give
packet schemas changed (epoch plus 64-bit request ids). No save formats changed.
Cabinet mutations now share the replay sequence and one pending exchange with
terminal inventory operations. Their single correlated acknowledgement includes
any returned disk and updated view; the legacy uncorrelated item path is removed.
Selected disk ids prevent stale slot edits/removals, and backpack locks prevent
insertion. Cabinet request/state and slot-view schemas changed too: all peers
must update/restart together. In-flight disconnect/restart recovery remains open.
The journal correlates client request ids with host outcomes; it is not a durable
transaction log. The latest build/package/dev install passes 639 automated checks (terminal/cabinet
protocols, recovery stream failures and phase comparisons); native acceptance remains pending in M0-TEST-GUIDE.md.
New `<save>/RefinedStorageControl/transfers.dat` durably records remote mutation
intents/outcomes and restores replay rejection on host load. It is append-only,
world-bound, checked and never rotated. Include it in whole-save backups; do not
delete it or restore it alone. `RecoveryFileMb` (default 64; 4-1024 MB) sets its cap;
if full, preserve it, raise the cap and restart. Corrupt/incomplete files are
preserved and pause remote mutations. Clients check recovery readiness before
source removal. Read-only host-local `rsc recovery` prints recent evidence; there
is no automatic refund/replay. All peers need the new readiness packages.
Local client evidence now records prepared/source/reply/applied observations under
`<user game data>/RefinedStorageControl/recovery/`, one file per world/player.
Back up/copy this folder from every client machine when migrating or diagnosing
an interrupted transfer. `ClientRecoveryFileMb` is local (64 MB default; 8-1024).
Do not delete/rotate history to clear a pause; raise the cap and reconnect if full.
`rscrecovery` is explicitly client-executed and inspects only that machine's
evidence. Existing host-local `rsc recovery` still inspects host records. No automatic item restoration occurs. Each complete
exchange now costs four client durable flushes plus two on the host.
Terminal/cabinet headers now offer Recovery: manually refreshed, paged host/client
phase comparison for up to 32 own session cursors. It uploads identities only,
never backpack data; it cannot refund, replay or modify logs. New comparison
packages require matching peers/restart; existing RSCR files need no migration.
Missing/newer/unavailable host evidence remains unknown, never refund authority.
Native UI/co-op privacy/stale-response acceptance is pending in M0-TEST-GUIDE.md.
Next work is native save/delivery proof, ownership reconciliation/escrow, bounded
evidence compaction and native fault tests,
followed by co-op/benchmark acceptance before M2.

#### Returning co-op player spawn regression (October 28, 2026)

A host log showed EndOfStreamException in native ItemValue.ReadData -> Bag.ReadInto
-> PlayerDataFile.ToPlayer during returning-player spawn. Native items.xml is
parsed before item_modifiers.xml: appending the six RSC disks shifted unrecorded
modifier ids in an existing save. One saved laser sight (id 66967 in the affected
world) resolved to rscDisk500k, whose non-modifier format has extra fields. These
ids are diagnostic examples, never constants used by the fix.

DiskItemAllocationPatch now stably defers ONLY the six unmapped disk definitions
to the end of ItemClass.assignLeftOverItems. All existing native/RSC name-id
mappings and other items' relative order remain authoritative. No player save,
backpack contents or mapping file is edited. The affected main and backup bags
both decode fully in offline checks with the corrected order, as do the host's.
Both returning-player bags have identical contents, so restoring that .bak alone
would not fix this allocation collision. Owner confirmed successful native co-op retry on October 28, 2026.

After installing the same corrected build on both peers and restarting, check for
`[RSC] Item ID compatibility: deferred ...` in the host log and retry the existing
player on a backed-up save. Do not reset/delete the character as the first fix.
Already-pinned conflicting mappings or unrelated removed mods need separate
investigation; this patch does not guess or migrate recorded identities.

#### Owner co-op report and terminal spacing (October 28, 2026)

Owner confirmed the corrected build works in real co-op: player spawn, storage,
crafting and moving items between containers. This confirms the spawn retry and
normal gameplay path; disconnect/crash recovery, ACL contention and performance
acceptance remain open. Terminal overlaps/crowding were reported. The layout now
corrects simplebutton template offsets, widens to 760 pixels, preserves 60-pixel
cells, pages the backpack in four rows, and separates status from pagination.
Variable labels shrink within their bounds. Check Storage/Crafting/Network tabs,
long recipe/status text, next backpack page, Recovery and Result at the player
UI scale. Owner accepted this spacing change in game on October 28, 2026.

#### M0 player-save readback slice (October 28, 2026)

Owner confirmed the revised terminal layout in game. Real co-op spawn, storage,
crafting and container transfer paths also passed; interruption/ACL contention and
performance tests remain open. Manual Recovery -> Check player save now compares
a completed client's post-application backpack digest against the actual primary
native .ttp bag. A matched bag/file fingerprint and UTC readback time are flushed
to separate player-checkpoints.dat (RSCR v1). Include it in whole-save backups;
RecoveryFileMb applies independently to this stream. No format changes to the
transfer/client logs. Comparison package schema changed; all peers must update.

Only an exact authenticated host outcome and completed local observation may
request a new checkpoint. Normal transfers add no checkpoint IO. The button sends
a native snapshot of the CURRENT player, never replays the recorded bag. Native
SavePlayerData can swallow save errors, so its callback alone does not count:
read and parse ONLY primary .ttp v62; compare saved bag bytes and, on save callback,
the submitted bag bytes. Do not use Load(), which can silently load .bak.

Readback is historical, not an fsync guarantee for the native file or proof that
providers/drops persisted. Changed bag/locks/preferences can prevent a match.
Unavailable/malformed/full checkpoint storage pauses checkpoints only, preserves
history and grants no recovery rights. Manual attempts are throttled to one per
user/two seconds, with at most 128 armed-user entries per host lifetime.
A new epoch can have separate observations; old unresolved rows are not repaired.
Next: establish source/provider save boundaries and durable delivery ownership,
then implement guarded reconciliation; automatic escrow/refunds remain unbuilt.
Native checkpoint UI/save callback/restart tests are pending.

Checkpoint slice validation: build/package/dev install passed 677 automated
checks; native multiplayer checkpoint/readback acceptance remains pending.

Owner direction (October 28, 2026): defer new in-game/co-op testing until the
next major milestone and run the accumulated checks together. Continue automated
checks per slice. Deferred native checks remain pending, not passed.

#### M0 guarded terminal reply resume (October 28, 2026)

Checkpoint work committed as d0ab59e. Per owner, batch native tests at the next
major milestone; do not treat postponed cases as passes or stop development for
each UI/protocol slice. The next slice adds Recovery -> Resume terminal reply.

Scope: a client disconnected/restarted before recording ANY reply, while the host
world remained running. Source-observed Store/Take plus its original prepare
metadata are reconstructed from the unchanged RSCR stream's latest intent/cursor.
The current backpack must exactly match its recorded source snapshot, both when
clicking and receiving, with room for the full original quantity. Source rollback,
changed bags, reply/application observations, cabinets and uncertain host outcomes
are refused. No old inventory snapshot is applied.

Host retains exact serialized original terminal reply bodies after a flushed
outcome and before the normal send, at most 256 user/session cursors and 16 KiB
per reply (4 MiB payload cap). Cached payloads include raw item state and receipts;
no provider access/routing runs on resume. Original connection must no longer be
registered; the authenticated reconnecting user needs an exact current host
outcome. The host retires its sole grant BEFORE sending, preventing duplicate
clicks/delayed replies/multiple reconnects from issuing it twice. Failed resumed
delivery is uncertain, not a new refund/retry right. Full/oversized caches simply
leave that reply unavailable for recovery; ordinary transfer behavior is unchanged.

The cache is intentionally NOT rebuilt from disk and is cleared on host-world
load/shutdown: provider persistence is unproven across a host restart. A replay
tombstone alone cannot authorize item reconstruction. Client validates old request
identity/key/count and conservation, durably records reply/application via the
existing path, and never requeues a recovered budget refusal. Closing Recovery
does not discard an issued reply. Pending resume blocks other terminal/cabinet
mutations until reply/disconnect; there is no speculative timeout cancellation.

New resume package classes require matching peers/restart. Existing packet bodies
and RSCR versions are unchanged. The latest intent index is rebuilt while parsing
existing records; nothing is compacted or deleted. Current scope does not handle
cabinet disks, missing host outcomes, host-restart recovery, lost resumed grants,
source/provider crash atomicity, or uncertain application. Those remain M0 work.

Live terminal resume slice: build/package/dev install passed 720 automated
checks. XML control bounds/non-overlap and localization checks passed. Native
Steam co-op and fault testing remains deferred to the combined milestone.

#### M0 same-host cabinet exchange recovery (October 28, 2026)

Terminal recovery slice committed as 1c11917. Recovery -> Resume reply now handles
source-observed terminal Store/Take AND cabinet Insert/Remove. Cabinet prepared
metadata must contain exactly one original carrier/selected disk, original source
slot and position, and the expected insert/remove detail fields. Uploaded inserts
require a changed source bag; removes require unchanged bag and a nonempty selected
disk id. Current backpack bytes must match at click and delivery, with an unlocked
empty slot for any possible carrier return. This conservative rule can refuse an
otherwise no-item acknowledgement from a full-bag snapshot; no overflow is dropped.

Terminal/cabinet replies now share LiveReplyCache/LiveReplyRecovery, preserving
the combined 256-user/epoch and 16 KiB-per-reply bounds, one-time grant and original
connection/outcome checks. New generic resume package class names replace the
terminal-only ones: matching peers/restart required. Normal transfer/cabinet packet
bodies and all native/RSC save formats remain unchanged.

Cabinet cache bodies exclude CabinetView entirely: no stock, owner, candidate or
allowlist snapshot survives in the grant. They contain a v1 private envelope with
the DiskStore runtime token and captured custody version, then the original
position/action/result/item/message exchange. Native normal replies still include
their authorized view. Recovered results never install the historical view; any
open cabinet is requeried using current access/reach/ACLs. ACL/ownership mutations
are not supported by recovery and are never replayed.

Successful disk removal needs its exact original id/world, an existing record,
and uninstalled/unchanged custody. DiskStore increments an in-memory per-disk
version on create/install/uninstall/cabinet removal, invalidates it on destroy,
and uses a new runtime token on every store instance. Install-then-remove cycles
therefore invalidate old replies even if the disk ends up uninstalled again.
Counters never wrap into authority; exhausted versions are unavailable. These
fields are deliberately not serialized, and cached grants are never rebuilt after
host restart. Originally rejected blank/foreign/missing carriers may return
unchanged; a formerly live local record destroyed after capture is refused.

Client uses the existing CabinetReplyGuard and durable reply/application stages.
A successful insert resumes only its acknowledgement; a rejected insert returns
only its exact uploaded key; a successful remove delivers one selected disk.
No install/remove/permission change runs during recovery. Lost resumed grants,
uncertain application and host/provider restart atomicity remain open M0 work.
The owner deferred native tests until the next major milestone; continue building
with automated checks and retain all queued runtime scenarios.

Cabinet recovery slice validation: build/package/dev install passed 788 automated
checks; terminal regressions and disk save roundtrip checks passed. Recovery XML
controls fit without overlap and localization is unique. Native Steam co-op/fault
acceptance remains deferred to the combined milestone; no native pass claimed.

#### M0 cabinet host-restart recovery slice (October 28, 2026)

Previous same-host cabinet slice committed as 56a2481. This next slice retains
CabinetInsert/Remove replies in separate cabinet-outbox.dat, using world-bound
RSCR v1 framing, a separate RecoveryFileMb cap and 256 total retained request
identities. This is not a live-cache dump: retained original exchange payloads,
provider checkpoints and durable one-time grant tombstones have their own codec.
Do not rotate/delete it or restore it alone. Include it in whole-save backups.
Tombstone compaction remains unbuilt; reaching either bound stops new captures,
never evicts older authority. Normal delivery still proceeds when capture is
unavailable; restart recovery is then unavailable for that request.

Stage the exact view-free cabinet envelope after the host outcome flush, before
normal send. Each request has a deterministic derived RSCR epoch containing its
original user/session/id identity. Step 1 intent stores the reply; outcome seals
a provider checkpoint (or explicitly closes unsealed history for a live grant).
Step 2 intent is the FINAL grant tombstone, flushed before returning item bytes.
It is not an incomplete transfer to replay. No later grant/ack clears it.

After DiskFile.SaveIfNeeded in World.Save, eligible original-runtime/custody
replies can be sealed: open ONLY primary disks.dat, flush its existing file with
Flush(true), stream SHA256, and require exact equality with the live store's
serialized hash. Hashing is capped at 64 MiB and never keeps a second whole store
in memory. Never write live data at claim time or load .bak to manufacture proof.
On clean shutdown this early mod event precedes the final World.Save, so save
digital state and seal before closing the outbox. Any later differing save still
refuses the old checkpoint on restart. Pending unsealed prior-runtime replies
are NEVER promoted into checkpoints after reload.

After host restart, Resume reply can use an exact retained cabinet payload only
when the primary/live disk snapshot still equals the sealed fingerprint, current
main host outcome matches, disk world/record/uninstalled state is valid, the store
has a DIFFERENT runtime token, and local tracked disk custody is at its loaded
zero baseline. Any intervening install/remove cycle, missing formerly live disk,
changed snapshot, missing checkpoint, corrupt/partial/oversized outbox or already
issued grant refuses recovery. Same-host cabinet grants also durably retire any
outbox entry, preventing a live recovery from being granted again after restart.
A live grant on a never-captured request has no future saved authority. Outbox
IO failure disables cabinet recovery grants without deleting history; ordinary
transfers keep their existing journal/reply behavior.

All resume paths now require a join-backpack proof. Harmony captures the FIRST
PlayerDataFile.bagData in ConnectionManager.SetClientEntityId for a ClientInfo;
periodic saves cannot replace it. Client uploads only a 32-byte digest of its
validated source/current bag. Host must match that digest to the admitted native
bag. A restored source moved elsewhere after rejoining therefore cannot wash
its current bag into recovery eligibility. Missing admission fails closed, and
window close does not clear pending delivery authority. Existing durable client
source/reply/application checks still apply; no historical backpack is restored.

Resume request and comparison reply schemas changed: all peers must update and
restart. Saved cabinet status is exposed only in the authenticated own-history
Recovery comparison. No cabinet ACL/stock view is retained or returned. Native
Steam testing remains deferred by owner to the combined milestone. This is a
narrow cabinet restart path, not physical/mixed terminal recovery, general crash
atomicity, uncertain-application recovery, lost resumed-grant retry or compaction.

Cabinet restart slice validation: source/test builds and packaging pass 854
automated checks, including grant replay/flush faults, exact streaming hashes,
capacity, world/player isolation, custody and immutable admission snapshots.
Native save/admission hook and Steam fault acceptance remain deferred to the
combined milestone; no native runtime proof is claimed.


#### M0 terminal provider provenance slice (October 28, 2026)

Cabinet restart slice committed as 043fe08. Remote terminal Store/Take now capture
live before/after provider fingerprints around the actual routing mutations.
Container identity is resolved parent position; fingerprint includes block type,
slot order, slot locks, emptiness, counts and RAW ItemValue.Write bytes (including
seed, metadata and modifications). Disk identity includes disk id/cabinet/slot;
fingerprint includes deterministic DiskRecordSerializer bytes, including ACLs.
Only already eligible/touched providers are inspected. No additional providers
are enumerated or read for this diagnostic, and normal host/crafting paths do
not pay for it.

ProviderMutationEvidence is a pure bounded codec appended to host outcome evidence
as RMP1 after the existing v1 fields and detail string. Existing no-trailer records
remain readable. RSCR framing, world/user/epoch/id identity and durable outcome
flush remain unchanged. Crash between mutation and outcome is still intent-only;
this is not a new provider write-ahead journal. Max 16 providers and 128 KiB hash
input per side (4 MiB combined serialized input per remote request). Refuse disks
above 1024 distinct items/256 ACL entries before serializer sorting, and containers
above 4096 slots. Limit/error cases keep total touched count and report incomplete
evidence; they do not interrupt the original transfer or infer persistence.

Recovery comparison sends only a bounded own-request capture summary, never provider
ids, contents, hashes or ACLs. Host-local rsc recovery prints that same summary;
exact identities/hashes stay in transfers.dat for future reconciliation tooling.
Comparison response adds ProviderState, so update/restart ALL peers together.
The existing Recovery text area shrinks content; additional prose needs native
layout acceptance at the combined milestone. Full native container save readback,
terminal restart delivery, uncertain application and history compaction remain
open. Do not interpret matching live provider fingerprints as native saved state.

Terminal provider provenance validation: build/package/dev install passed 976
automated checks. Six existing CS0108 warnings remain; no build errors. Native
Steam, save readback, UI and performance acceptance remain deferred.


#### M0 manual digital-provider readback slice (October 28, 2026)

Continues the uncommitted terminal provenance slice; no new commit requested.
Recovery -> Check providers uses an exact own Store/Take outcome (source- or
application-observed client row), then Refresh shows its readback status. No
backpack is uploaded by this action and it does not force a provider save.

ProviderSaveCheckpoint records request provenance in separate world-bound RSCR
provider-checkpoints.dat (RecoveryFileMb cap per file). The native adapter opens
ONLY primary disks.dat read-only, with FileShare.Read, a 64 MiB length cap and no
backup fallback. It hashes and parses the same open file, rejects trailing bytes
and wrong worlds, then compares every captured digital provider's post-transfer
fingerprint with BOTH primary and live records. Disk id, original cabinet/slot,
raw deterministic record contents and ACLs must match. Limits/missing/changed
state remain uncertain; no provider inventory is changed to obtain a match.

A durable checkpoint outcome contains primary SHA256 and UTC ticks; its intent
retains exact original provider provenance. It is historical evidence, never
current ownership, a refund, native fsync, cross-file atomicity or terminal
restart-delivery permission. Mixed/incomplete captures state only how many
captured digital providers matched; physical and uncaptured providers stay
unverified. All captured digital providers must match together; a digital mismatch
records no success. Existing success is immutable and a repeated click skips IO.

Requests authenticate through Sender, accept no client user/provider/hash fields,
require exact current host outcome, and are limited to once/user/2 seconds and
128 requesting users/host runtime. No automatic save/readback loop exists. An
unresolved intent is preserved; it is not cleared to allow a newer same-epoch
checkpoint. Primary read errors leave it uncertain; checkpoint stream faults
preserve the file and disable this diagnostic without pausing normal transfers.
Load/close follow the existing game-start/shutdown lifecycle.

Code-reading reason physical readback remains separate: RegionFileChunkReader
uses region access/cache streams and decompresses whole chunks. Chunk.load/read
instantiates tile entities and invokes OnReadComplete; TileEntityComposite.read
can catch module errors internally. Reusing these paths naively is not an
isolated primary-file proof. A bounded read-only physical provider parser and
its native acceptance remain unfinished; do not substitute loaded world state.

New provider request package and extended Recovery comparison response require
ALL peers to update/restart. Check providers occupies the bottom-left row next
to Resume reply; player-save and Refresh controls stay above it. Native layout,
actual primary-file failure/rollback/co-op behavior and performance remain queued
for the owner's combined milestone; automated tests are not Steam acceptance.

Manual provider readback validation: build/package/dev install passed 1021
automated checks. XML/localization and Recovery button bounds passed static
checks. Six existing CS0108 warnings remain, no build errors. Native readback,
co-op, layout and performance remain deferred to the combined milestone.


#### M0 physical primary chunk envelope slice (October 29, 2026)

Previous provider provenance and digital readback slices committed as b88b6cf.
Check providers now also stages exact own terminal physical-provider provenance
in physical-chunks.dat and reads the corresponding primary region chunk envelopes.
This is the file-isolation foundation for physical readback, not container content
verification or terminal restart delivery. Native tile-entity parsing is still open.

PrimaryRegionChunk is pure and reads an already-open seekable stream without
writing to it. The adapter uses ONLY <save>/Region/r.<regionX>.<regionZ>.7rg with
FileMode.Open, FileAccess.Read and FileShare.Read; no file creation, .bak fallback,
cache lookup, forced save, native Chunk.load or tile-entity instantiation occurs.
Physical provider addresses derive from canonical host container PositionKey ids;
multiple containers in one chunk are deduplicated. Paths are numeric and derived
from the active save, with no client-provided path or provider coordinates.

Supported inspected format: RegionFileV2 sector file header 7rg + version byte 1,
three reserved 4096-byte sectors, location table at byte 4096, int16 little-endian
sector address plus byte sector length, 16-byte allocation prefix and ttc/47
compressed chunk envelope. Native LocationIndex uses C# negative modulo +31;
this differs from a simple chunk &31 mask and is covered explicitly. Region names
use floor(chunk/32), and block positions use arithmetic block>>4. The reader
checks header/version, target location bounds/reserved bytes, overlapping sector
allocations, payload length, compressed header, decoded size and chunk coordinates.

Max primary region length 128 MiB, allocated chunk payload <=255 sectors and
inflated input <=4 MiB per chunk. A request covers <=16 captured providers, so
manual physical reads inflate at most 64 MiB across deduplicated chunks; digital
readback is independently capped at 64 MiB. Do not call this every transfer/tick.
The parser validates the envelope and coordinates, NOT the remaining chunk body,
entity/feature integrity or item contents. Deflate end/body validation and exact
native container decoding remain future work. A readable envelope cannot imply
that the container still exists or its post-transfer state was saved.

PhysicalChunkCheckpoint uses separate world-bound RSCR framing (RecoveryFileMb
per file), original provider evidence as intent, and UTC time plus sorted chunk
coordinates/payload SHA256 values as outcome. Every requested captured physical
chunk must be read before observing success; failures keep uncertainty. Historical
success is immutable. Record no chunk bodies/provider inventories in this file.
Different chunks can be read at different times; there is no cross-chunk snapshot
or crash-atomicity guarantee. No live-state equality is claimed by this slice.

Manual requests use Sender auth, exact world/user/epoch/request/op and host cursor,
rate limits (one/user/2 seconds, 128 users/host runtime), and no caller-provided
hashes or paths. Separate failures do not pause normal transfers or digital
readback. Unresolved intents remain preserved, not auto-cancelled for newer same-
epoch requests. Load/close follow world lifecycle; corrupt/full evidence is never
rotated/deleted or replaced from an older backup. Include physical-chunks.dat in
whole-save backups alongside all other recovery files.

Recovery reuses Check providers and the existing bounded ProviderSave response
string for an aggregate own-request envelope status; no coordinates or hashes go
to clients. UI explicitly says container contents remain unverified. All peers
must update/restart. Physical-container parsing/comparison, terminal restart
delivery, uncertain client application and safe history compaction remain open.

Validation: 1065 automated checks pass. The .NET Framework reader also read one
existing primary chunk in each of three current save region files read-only,
with full primary-file SHA256 unchanged. An independent Python raw-deflate read
confirmed v47 coordinates/decoded lengths for those files. This is offline save-
format evidence only; native concurrent saves, faults, UI, perf and Steam co-op
acceptance remain deferred to the combined milestone per the owner.


#### M0 restricted physical container decoder (October 29, 2026)

Primary envelope slice committed as 7a81660. Check providers can now decode and
compare supported physical storage sections without native chunk/TE/feature/item
instantiation. PrimaryRegionChunk offers an ephemeral inspection callback over its
bounded inflated stream; it never persists decoded bodies. CompositeStorageReader
walks block layers/channels/custom-data metadata to the tile section, validates
saved block identity/non-child status, TE position and composite size markers,
and extracts only the requested storage feature by the live feature-name hash.

Supported slice is intentionally restricted: v47 chunk, no serialized entities,
only composite TEs in the tile section, TE base19/composite18/storage20/grid2 and
item9. Saved storage must have an owner identifier. Unknown versions/types,
legacy layouts, non-composite TEs (including powered nodes in the same chunk),
preference-bearing grids, missing features and malformed boundaries remain
UNSUPPORTED/unverified. This is not general physical provider coverage yet.

Grid decoding preserves slot order, counts, raw item state bytes and lock bits.
It validates dimensions <=4096 slots, storage payload <=128 KiB, bounded strings,
metadata types, stats, texture values and modification/cosmetic nesting <=8 levels
and <=256 item nodes per root. ItemClass lookup only classifies known modifier
item ids; no native ItemValue.Read or allocation/lifecycle is invoked. Unknown
item ids refuse comparison. Stacking-key seed normalization is never used.
Block-layer/TE ids must agree; stale ID mappings conservatively fail comparison.
Chunk suffixes beyond the tile section and unrelated feature bodies are not
validated, so do not claim whole-chunk integrity or native fsync.

Current live providers must resolve to the exact captured parent position and
pass native access and in-use checks before supplying a fingerprint/feature hash.
No live world is loaded to obtain saved contents. A historical content match
requires every captured physical provider in BOTH decoded primary and current
live fingerprints to equal the original host post-state. Missing, inaccessible,
in-use, changed or unsupported providers leave the result envelope-only.
Digital/uncaptured providers are outside this physical match; partial capture
counts still appear in the surrounding Recovery evidence. No single snapshot
across independently read chunks/files, crash atomicity or current ownership is
inferred. No provider or backpack is replayed or rewritten.

physical-chunks.dat remains RSCR v1 framing with original provider provenance
intent. Outcome payload v1 remains envelope-only; v2 asserts the all-captured-
physical saved/live comparison plus existing chunk hashes/time. Both load without
rotation. Existing historical outcomes are immutable: old envelope-only results
are NOT silently upgraded or retried as content matches. Use a new transfer/request
for later comparison evidence. No terminal restart grants, uncertain application
reconciliation or history compaction are introduced. Native coverage expansion
(entity/non-composite/preference layouts) and combined acceptance remain open.

Decoder errors are isolated from envelope/digital diagnostics and ordinary
transfers. UI reports historical content matches only for v2 and keeps delivery
unproven. All peers should update/restart for new behavior. Automated synthetic
format fixtures verify parser/matcher boundaries; they do not prove native/Steam
behavior. Owner's native test deferral remains in force.

Restricted decoder validation: build/package/dev install passed 1132 automated
checks, including exact slot/item bytes, supported/unsupported formats, negative
origins, truncated items, durable v1/v2 history and saved/live mismatch behavior.
All shipped XML parses; git diff --check passed. Six existing CS0108 warnings
remain. Native format coverage and actual in-game acceptance stay deferred.


#### M0 preference-bearing saved grids (October 29, 2026)

Restricted physical decoder committed as 89da277. Next coverage slice supports
PreferenceTracker payloads embedded in modern saved ItemStackGrid data.
SavedInventoryPreferences is pure: consume PlayerID and the three optional native
arrays (toolbelt stacks, optional equipment ItemValues, bag stacks) with strict
presence flags, exact item boundaries and a shared 4096-entry cap. Source remains
inside the existing <=128 KiB saved storage payload. No arrays/native inventory
objects are allocated or applied; per-item nesting limits remain in force.

Preference entries are bookkeeping copies, not storage inventory. Their counts,
items, player id and metadata do not enter provider contents or fingerprints.
Only actual storage slots/counts/raw item state/locks are compared, preserving the
existing v2 content-match semantics. Grid timestamp/ownership fields after the
preference payload must still align exactly; truncation, unknown item formats,
invalid flags, impossible callback bounds and oversized counts fail closed.
Malformed preferences remain envelope-only and do not interrupt normal transfers.

This removes the preference-presence coverage gap. Serialized entities, non-
composite TEs, legacy/unknown versions and unknown item types remain unsupported.
No native file framing, checkpoint outcome format, package schema, UI layout or
terminal restart recovery entitlement changed. Existing immutable envelope-only
records cannot be upgraded; use new transfer evidence to exercise new coverage.
Native actual saves/concurrency/performance/Steam acceptance stays deferred to the
combined milestone. Synthetic fixtures alone are not native acceptance.

Saved preference slice validation: build/package/dev install passed 1225
automated checks. XML and diff checks passed. Native/co-op/performance acceptance
remains deferred; new work is uncommitted after 89da277.


#### M0 powered-neighbor physical readback (October 29, 2026)

Continued M0 from clean commit be548d0. CompositeStorageReader now accepts saved
PoweredBlock (TE type15) and PowerSource (type16) neighbors before/after requested
composite storage. This removes the same-chunk RSC-device/generator coverage gap
without loading native tile entities, power items, wire graphs or fuel inventories.

Inspected format: TE base19 position/heat fields, powered payload version int32=1,
placement boolean, bounded known power-item enum0..11, byte-sized wire count with
12 bytes per Vector3i, parent Vector3i, two floats (pitch/yaw), and local ushort
version18. Both PoweredBlock and PowerSource append only that local version in
Persistency; toggle/IsPowered, fuel and battery slots belong to other streams or
power.dat and are NOT consumed as saved provider stock. Native BlockPowered
creates TileEntityPoweredBlock, which matches the inspected type15 writer.

The parser validates common position/duplicate/base-version rules, non-air/non-
child saved block presence and exact powered field bounds. Wire lists are skipped
without allocations, at most255 entries. Old/unknown payload/local versions,
invalid booleans/power-item enums and truncated records fail closed, including
when the requested storage section was already parsed before the bad record.
Native power-class/block-kind semantics are not inferred from these skipped
bytes. Saved powered nodes are never storage providers or fingerprint inputs.

Existing composite/preference/raw-item decoding and ALL-captured saved/live gates
are unchanged. No package/checkpoint format/UI changes or new replay authority.
Historical envelope-only results remain immutable; new transfer evidence is
needed to exercise expanded coverage. Entity-bearing chunks, other non-composite
TE subclasses (range/melee traps, lights, workstations, triggers, etc.), unknown
items and legacy layouts still refuse content promotion. Continue those coverage
slices before terminal restart recovery; uncertain application, history compaction
and native acceptance remain open. Owner's combined-test deferral stays in force.

Powered-neighbor slice validation: build/package/dev install passed 1304 automated
checks. XML and diff checks passed. Powered/source positioning, enum/wire bounds,
unsupported versions and trailing truncation are covered by synthetic fixtures;
native/co-op/performance acceptance remains deferred. New work is uncommitted.


#### M0 auxiliary native tile coverage continuation

Continues the uncommitted powered-neighbor slice. The pure physical decoder now
handles saved ranged trap17, melee trap21, trigger19 and light18 records, alongside
existing powered15/source16/composite25. Base TE19 position/duplicate/block-presence
checks apply to each. No native chunk/TE/item/owner/power objects are constructed.

Trap writers inherit PoweredBlock, so save bytes include BOTH inherited local18
and trap local18, then an optional owner identifier. Ammo inventories, locked
state, target settings and live activity are not in these Persistency payloads;
they must not be parsed as storage stock. Trigger inherits Powered directly:
its local18 is followed by trigger enum0..4, with optional owner only for motion3.
Timer/delay/duration/target fields from network streams are absent here. Native
Light derives from TE directly: local18 then 27 bytes of intensity/range/color/
type/angle/shadows/state/rate/delay. Those settings are skipped, never applied.
Owner fields are bounded raw identifier framing, not authentication or grants.

New coverage validates local versions, trigger enum, owner flags/lengths, common
positions and complete record extents. A malformed trailing neighbor still refuses
the whole storage comparison. Light numeric settings are uninterpreted fixed
bytes; no semantics/full-body validation is claimed. Existing power wire bounds,
preference parser, raw-item fingerprints, current access/in-use checks and exact
ALL-captured primary/live comparisons remain unchanged. No checkpoint/package
schema or UI-layout changes. Legacy historical envelope results remain immutable.

Serialized entities, sleepers, uninspected workstation/other TE layouts, legacy
formats and unknown item types remain unsupported rather than guessed. Continue
M0 coverage and restart/uncertain-delivery/compaction work. Real save concurrency,
multiplayer, native device behavior and performance acceptance remain deferred
to the combined milestone; automated fixtures alone do not close M0.

Auxiliary tile validation: build/package/dev install passed 1417 automated
checks. XML and diff checks passed. Fixture coverage includes trap/trigger/light
ordering, local-version inheritance, owners, trigger variants and truncation.
Native/co-op/performance acceptance remains deferred; work is uncommitted.

#### Current M0 cabinet startup parity slice

Saved cabinet claims now require the startup snapshot/custody admission, matching
terminal recovery's policy. Unproven current replies retire before remote
mutations. Both owners retain a failed-attempt guard across maintenance: missing
initial journal/prerequisites, failed flush or proof exception cannot later turn
matching counts into fresh eligibility. Successful admission survives ordinary
reopen. Cabinet faults pause new remote mutations. No data/packet format change.
The suite passes 1,735 checks; native acceptance remains queued in M0-TEST-GUIDE.

#### Current M0 recovered-response deferral slice

Recovered replies now wait in one bounded immutable session inbox when the
player/backpack is temporarily unavailable. The pending exchange survives UI
close, receipt stops host dispatch retries, and Tick releases the response
once through existing source/evidence/conservation guards. Both terminal and
cabinet actions use the same path. No packet/save schema changes; another
connection or uncertain application remains held. The suite passes 1,735 checks;
actual native lifecycle/transport acceptance remains pending.

#### M2 started with M0 testing deferred by the owner

See M2-STATUS.md. First slice adds pure profiles, exact stable item references,
revision-safe editing, configurable 20/40 limits, world-bound loadouts.dat and a
read-only shortage planner. Game save/load hooks are integrated. UI/network item
selection and restock execution are next, so there is no Loadouts tab to test yet.
Profile files hold references/targets only and never restore inventory. Existing
M0 recovery limits and the deferred native test backlog remain unchanged.

#### M2 editor/co-op metadata slice

Terminal header -> Loadouts now manages personal profiles and exact supply
references from stock/backpack, with paged shortage preview. New packages bind
sender/world/window/epoch/request and reuse connection sequence guards. Remote
backpack membership uses validated latest native player snapshots; recovery join
proof is untouched. Supply eligibility and unknown/type-reused references fail
closed. The combined suite passes 1,857 checks. Native UI/co-op acceptance remains
pending. Editable bulk capture and restock execution are next; no item moves in
the metadata editor.

#### M2 editable backpack capture slice

Terminal -> Loadouts -> Capture backpack now opens an editable review draft.
Change targets/remove rows, name it and Save as new loadout, or Discard. Supported
backpack supplies only; inventory and saved profiles stay unchanged until the
new profile is explicitly published. Native sender snapshots, private session
nonces/revisions, atomic quota checks and replay/ack-resync handling are integrated.
The view schema changes (update every peer); RSCL files remain v1. Validation:
1,900 automated checks and static geometry/localization checks. Native UI/co-op
acceptance remains pending. Restock delivery is the next implementation slice.

#### Restock coordinator slice

The pure RestockRun/RestockSession foundation passes the combined 7,468-check
suite, including deterministic consumption/receipt simulations. It does not
expose a Restock button or move native items. Next wire UI/host/co-op adapters
to guarded withdrawals, shared budgets and durable delivery receipts. Existing
profile/capture gameplay remains available; native acceptance stays pending.

#### Host/solo restock slice

Local host can now use Terminal -> Loadouts -> Restock backpack and Cancel restock.
Per-line/aggregate delivered results appear; closure stops future batches. The
adapter uses guarded Withdraw, fresh observations after budget waits and shared
owner/controller budgets. Remote buttons remain unavailable until co-op delivery
retains overflow instead of ordinary Give's drop behavior. 7,473 automated checks
and static layout/localization validation pass. Native testing remains deferred;
M2 is incomplete. Use the newest M2-STATUS.md and M2-TEST-GUIDE.md sections.

#### Retained co-op Take prerequisite

Co-op Take replies now wait in ClientSession when backpack room is insufficient,
without dropping overflow. They block new work until complete; closing the
terminal does not discard them. Pure RetainedDelivery tracks exact remainder and
halts uncertain mutations. Existing reply evidence precedes placement; applied
evidence follows full placement. Restart reconciliation limits remain unchanged.
7,500 automated checks pass. Native/co-op tests remain deferred. Remote Restock
UI plus host shortage/actual-delivery correlation is still the next slice.

#### M2 implementation finished

Terminal -> Loadouts -> Restock backpack / Cancel restock now works through both
host and remote adapters. Remote delivery uses retained no-drop application,
current host validations, shared budgets/owner queue and exact durable-identity
application receipts. Update all peers for new Take fields and restock packages.
7,536 checks and static layout/localization validation pass. Native/co-op/fault/
performance acceptance remains deferred; no new SAVE-02 guarantees. Current
handoff/test run are at the tops of M2-STATUS.md and M2-TEST-GUIDE.md. M3 routing
presets is next; do not silently count deferred tests as a completed acceptance.

M3 foundation validation: 7,583 automated checks pass. No new preset controls
or native save integration are exposed yet; see M3-STATUS.md for next slices.

#### M3 persistence and native routing service

Preset-file recovery/publication and load/World.Save/shutdown hooks are integrated.
Private clipboard/preview sessions and RoutingPresetService cover native authority,
reach, staged settings and explicit guarded publication. No new preset UI or RPC
is exposed yet. Next: private authenticated transport and interface/cabinet views.
Keep these metadata backups separate from all inventory/recovery journals; native
lifecycle/UI/co-op acceptance is still deferred. See current M3-STATUS.md section.

Current slice validation: 7,611 automated checks pass, including real temporary-
file generation/recovery/conflict fixtures and clipboard/session models. Native
lifecycle/authority/UI/co-op acceptance remains pending.

#### M3 host/co-op UI integration complete

Interface/cabinet Settings -> Presets now exposes the private library, copy/paste,
complete paginated before/after review and explicit Apply/Discard. Native role/
reach/Configure, source/target freshness and live entity/type checks protect
publication. Update all peers for new packages/window. 7,982 checks plus static
layout/localization validation pass. Native/Steam/lifecycle acceptance is deferred.
Current walkthrough/handoff are at the tops of M3-TEST-GUIDE.md and M3-STATUS.md.
M4 keep-stock/manual replenishment is next; no M4 work started here.

M4 foundation validation: 8,024 automated checks pass, including personal scopes,
revision tombstones, exact-state stored/progress separation, recipe alternatives,
batch rounding/caps and refresh/one-shot callback guards. Native integration
and native/Steam acceptance are still pending.

#### M4 target persistence and controller identity adapter

Current handoff: M4-STATUS.md. RSCK v1 stocktargets.dat loads after disk world
identity and saves dirty plans at World.Save/early shutdown; candidate validation,
metadata-only backup fallback and corruption preservation are implemented. Never
apply that backup policy to inventory/evidence. No target file before edits.

ControllerIdentity persists random IDs through native ChunkCustomData, with a
world/chunk-scoped key and bounded RSCI payload (40 KiB/2,048 controller records),
server-only and non-expiring. Add/remove hooks mint/retire IDs; unload preserves.
No native powered TE format changes. Missing legacy bindings mint on first M4 use;
replacements never borrow old plans. This is inspected/compiled, not native proven.
Plan/chunk files are not one crash-atomic transaction. Orphans grant nothing.
8,064 automated checks pass; native save/reload/reset/copy/co-op acceptance remains
deferred. Next native stock/recipe/exact work adapters, then authenticated terminal
target controls and explicit manual confirmation. No keep-stock UI exists yet.

#### M4 native stock/recipe/progress adapters

StockService supplies the native trusted-actor/terminal/reach/network/controller
boundary and target/edit/recipe/review/confirm API. StockCraftAdapter shares real
CraftService formulas/planner/chooser; server snapshots/signatures refresh before
one ordinary manual request. Terminal UI and authenticated bounded RPC sessions
remain next. Read M4-STATUS.md and queued M4-TEST-GUIDE.md for current limits.

jobs.dat now writes RSCJ v2 optional world/controller/exact-output/effective-batch
attribution; v1 jobs/XP remain readable without invented bindings. Older builds
cannot read v2: whole-save backup with matching build is the rollback path. Native
queue and metadata files are not atomic inventory proof. Private own-work snapshots
read actual tags and jointly cap completions plus owed by present output; unavailable/legacy/
pending work warns only. No new keep-stock UI, auto jobs, retries or recovery grant.
8,098 checks pass, including compatibility/malformed metadata/progress fixtures.
Native/Steam permission, recipe-effects, replacement and restart acceptance remains
deferred. Existing known warnings and SAVE-02 limits remain unchanged.

#### M4 keep-stock terminal/co-op integration complete

Terminal -> Keep stock opens the private target/manual replenishment window.
XUiC_RscStock -> StockEditorService -> StockService uses host-held item/recipe/
review tickets with native authority and ordinary crafting. StockEdit/StockState
RPCs are bounded metadata frames; registered Sender supplies actor/player.
Update every peer. World/window/connection/lease/revision guards clear stale
reviews; only Query can resync an uncertain response. No automatic retry/jobs.

Run pwsh ./Tools/Build.ps1 [-Install] as usual; 8,169 automated checks pass.
Optional read-only layout/localization check: python ./Tools/Check-StockUi.py
(no external packages; run with standard Python 3). It checks 50 explicit controls/
labels for bounds/overlap and localization/IDs/group wiring, not native rendering.
M4 implementation is complete with all native/Steam acceptance deferred. Start
M4-STATUS.md and M4-TEST-GUIDE.md for handoff/testing. jobs.dat v2 remains forward-
only; use matching whole-save/build backup for rollback. M5 is the next feature.

#### M5 co-op supply requests complete

Current feature handoff: M5-STATUS.md. Terminal -> Supply opens owner/member boards,
projects, public material search, exact count lines and explicit contributions.
Native/Steam acceptance remains deferred; M5-TEST-GUIDE.md is the no-console run.
Update every peer: new Supply metadata packages and a Guid in ordinary Store wire
bodies require matching DLLs. Source/Supply is pure; Game adapters own authority,
identity, source custody and routing. Native crafting Supply type uses an explicit
CraftSupply alias to avoid the new namespace collision.

supplyboards.dat RSCB v1 is a persistent replay boundary, not editable plan backup.
Never delete it, fallback to .bak, promote .tmp, evict receipts or create an empty
store over failed history. Pending interrupted contribution headroom remains held
without automatic inventory/credit replay. SAVE-02 is not expanded. Store returns
now retain without dropping and prefer their original slot; recheck normal Store,
Take/restock/cabinet and saved original-reply recovery in combined acceptance.

pwsh ./Tools/Build.ps1 [-Install] builds/packages/runs 8,787 checks. Optional static
layout/registration checks with Python 3: python ./Tools/Check-SupplyUi.py and
python ./Tools/Check-StockUi.py. Supply checks 61 explicit elements plus header/
bindings/localization; Stock checks 50. Native fonts/scales, real independent Steam
accounts, permissions, replacement/restart/faults and performance remain unproven.
No game assemblies ship. M6 Drone Re-Supply remains the next planned stage.


### Builds of the first mod packs

- `main` holds the work that passed in game. Mod pack v2026.12.28 was built from `a8bb7cb`; it added the drone docks (M6) and the Beacon-Pad, which are not played in co-op yet. Mod pack v2026.12.28.1 was built from `92dc5cf`; it only changes the look of the blocks (server room). Mod pack v2026.12.29 was built from `ab29f54`; wires replace conduits, not played in co-op yet. Mod pack v2026.12.29.1 was built from `ef527f8`; it adds the dock waypoints, not played in co-op yet. The build before them (v2026.12.26) is on `game-3.5`. New work goes on its own branch from `main` and is merged after it passes in game; merging is the owner's decision. `develop` is the older alpha line, fully contained in `main`. The remote is `origin` on GitHub. Pushing, opening PRs and publishing to Nexus need the owner's go-ahead.

## From TODO.md

Owner direction: M0 native testing is deferred and M2 implementation is now
authorized despite its outstanding acceptance gates. This supersedes earlier
instructions to block M2 work. Preserve existing recovery safeguards and known
SAVE-02 limits; deferral does not count as a native/co-op/performance pass.

Current M0 recovery mechanisms are built (1,735 automated checks); native
fault/co-op/performance acceptance and the in-flight-loss gate remain open.
See [M0-STATUS.md](M0-STATUS.md) before picking up dated slice notes below.

Updated October 28, 2026. Status: **Owner confirmed normal co-op storage/crafting/transfers and the revised terminal UI. M0 recovery implementation continues; new native fault/acceptance checks are deferred to the next combined major milestone. Full acceptance and performance gates remain open.** Checks skipped during P0 are tracked by the stage that depends on them (see [P0-FINDINGS.md](P0-FINDINGS.md#p0-closure-october-23-2026)). This overview follows [SPECS.md](SPECS.md); rationale and the original RSC task IDs are in [the design](RefinedStorage-Design.md).

Post-alpha feature proposals and detailed acceptance criteria are in
[ROADMAP.md](ROADMAP.md): network visibility/names, restock loadouts, routing
presets, keep-stock planning, co-op supply requests and Drone Re-Supply. These proposed milestones
do not replace the verification work below or authorize P5 automation.
