# M4 current handoff

M4 is authorized by the owner's continue to m4 instruction. M3 implementation is
complete; native M0/M2/M3 acceptance remains deferred, not passed. Pure planning,
world-bound target persistence and a native chunk-backed controller identity
adapter are built. Native stock/recipe/work adapters and a server review/confirm
service are also built. Terminal UI/authenticated RPC integration and native
acceptance remain. No new keep-stock controls or automatic jobs exist.

## Implemented foundation

- StockTargetStore holds private world/actor/controller-id target sets with exact
  M2 LoadoutItem references and optimistic revisions. Immutable snapshots, separate
  variants and personal plans do not reserve inventory or conflict with another
  player's target. Zero removes a line. Empty sets retain revision tombstones so
  stale revision-zero creates cannot replay after all lines are removed.
- StockPreview accepts currently authorized STORED quantities only, never backpack
  input. Resolved exact-state stock alone satisfies a target. Outstanding output
  is separate: own attributable quantity plus a relevant-work warning, never a
  deduction from shortage or a guarantee of future access/exclusive fulfillment.
- StockWork inputs must already be viewer-visible. World/controller/actor/exact
  output scope gates attribution. Unknown references do not become substitutes;
  quantity sums saturate safely. Merely observing a shortage queues nothing.
- StockCraftPlan retains all matching recipe choices; it never picks the first.
  Explicit selection rounds up using effective output batch size, displays the
  full goal and bounded one-request quantity, and enforces current request caps.
  An explicitly chosen smaller batch is supported; missing immediate inputs or
  station readiness blocks the default request instead of recursively crafting.
- StockCraftConfirmation requires matching actor/world/controller, current target
  revision/shortage/work warning, selected recipe/batch/request limit and native
  review signature. A trusted native refresh must reproduce the reviewed facts.
  Only explicit confirmation can call one normal manual request. Consume before
  invoking it; publisher uncertainty cannot auto-retry/refund or spawn a loop.

Fixed initial bounds: 64 controller scopes/player (including empty revision
records), 64 lines/scope, 1,024 actors/4,096 scopes/16,384 targets per world and
8 MiB accounted references. These are core bounds, not new Settings.xml controls.
Existing M2 stackable-item eligibility must still be applied by the native adapter.

## Next implementation slices

1. Integrate terminal controls and bounded authenticated private RPC sessions: add/
   edit targets, page recipe alternatives, review immediate inputs/station/rounded
   output and explicitly confirm. Resolve actor/player from Sender or local host
   identity, never uploaded actor/controller authority. Store reviews server-side;
   scope them to window/connection/world and discard them on close/reset.
2. Verify native controller identity/save lifecycle, accessible counts, real recipe
   effects/station selection and own-work projection including legacy/restarted/
   in-use jobs. Compiled adapters and fixtures are not native proof.
3. Run the combined native/co-op/permission/regression acceptance after integration;
   M0/M2/M3 tests and SAVE-02 limits remain deferred/open. See M4-TEST-GUIDE.md.

Native dispatch must still validate current unlocks, perks/time/cost, tools, fuel,
reserves, stock/provider permissions, power/network/reach and request limits.
Do not treat the pure CanSubmit/signature or controller Guid as native authority.
No automatic keepalive, auto-crafting, recursive ingredients, surplus clearing,
stock reservation across personal plans or recovery policy changes are added.

M4 foundation validation: 8,024 automated checks pass, including personal scopes,
revision tombstones, exact-state stored/progress separation, recipe alternatives,
batch rounding/caps and refresh/one-shot callback guards. Native integration
and native/Steam acceptance are still pending.

## Target persistence and controller identity slice

StockTargetSerializer uses bounded world-bound RSCK v1 records, deterministic
ordering, exact item references and positive revisions, including empty revision
tombstones. Unknown item references remain metadata, not reconstructed inventory.
StockTargetFile loads after DiskFile and saves dirty plans on World.Save and early
shutdown. No stocktargets.dat is created until a plan is edited. StockTargetFiles
validates a durably flushed exclusive candidate before publication; valid same-
world backup may restore plans only. Preserve conflicting .tmp, invalid generations
and a good backup when replacing an unreadable primary. Never use this policy
for inventory, transfer evidence, refunds or permission grants.

ControllerIdentity stores random per-placement Guids in native ChunkCustomData,
server-only, expiry ulong.MaxValue. Key and RSCI v1 payload bind world and chunk;
local positions locate records but never derive identity. Payload cap is 40 KiB /
2,048 controllers, below the native UInt16 framing bound. Runtime duplicate and
retired-ID tracking is bounded at 16,384 identities, failing closed on exhaustion.
Placement mints a fresh ID; removal retires/removes it; unload leaves it alone.
Legacy missing records get a fresh ID on first native M4 resolution. Old target
plans remain unattached metadata after replacement, never inherited by location.
Corrupt/mismatched metadata is preserved and blocks identity use, not normal wiring.

Inspected 3.3 b18 APIs: ChunkCustomData.Read/Write frame key/expiry/network flag/
UInt16-length bytes; Chunk.Read/Write carries these alongside native blocks.
BlockRscNode uses native OnBlockAdded/OnBlockRemoved; same-type value changes and
unload do not mint IDs. Powered tile-entity serialization is unchanged. Existing
CompositeStorageReader already skips framed custom data. These are source/compile
findings, not proof of native save/reload, reset/copy behavior or Steam acceptance.
Chunk metadata and stocktargets.dat are not one atomic transaction: crash rollback
may leave orphaned plans; never guess a replacement binding or grant inventory.

Current validation: 8,064 automated checks pass, including metadata round trips,
wrong-world/duplicate/truncated refusal, revision preservation, file generation/
recovery/candidate conflicts, replacement isolation and native-envelope framing.
No target UI/RPC or crafting side effects were added. Next implement trusted native
stock/recipe/work adapters and authenticated terminal controls. All native acceptance
and existing SAVE-02 limits remain open.

## Native stock, recipe and job-attribution slice

StockService now binds a trusted native actor/player, live terminal within 8 blocks,
current powered network and controller Guid to that actor's targets. Read aggregates
only currently viewable, non-in-use provider entries in long/saturating counts;
backpack and station output never enter STORED. New targets require eligible,
currently visible stored references; existing unresolved references may be removed.
No UI/RPC accepts these calls yet. Native callers must derive actor/player from
authenticated Sender or host-local identity, never payload fields.

StockCraftAdapter shares CraftService's actual effective recipe formulas, native
station chooser, immediate ingredient planner and reservation checks. Exact output
recipes remain separate choices, including blocked/locked options. Review uses the
requested rounded/capped batch and displays per-craft inputs/time, output and a
station/blocker. Its server-generated signature covers chosen live station nonce,
queue structure, tools/fuel readiness, effective tier/cost/time/output and planned
inputs; continuous timer/fuel ticks are excluded. Confirmation refreshes all facts,
checks the original player/terminal instances and scope/revision, consumes once,
and calls ordinary CraftService.Request/countdown. No reservation or input move
happens during planning. Normal dispatch rechecks remain required.

RSCJ jobs.dat now writes v2 optional CraftOutputAttribution: world/controller Guid,
exact eligible output and effective per-craft count frozen at dispatch. v1 jobs and
XP still load; their missing attribution stays missing. Ordinary requests capture
identity when available; absent metadata does not prevent a new ordinary request.
An identified countdown cancels on controller replacement/identity failure; bound
jobs stop RSC tracking/collection after a loaded controller mismatch, leaving native
station work/output for manual handling. Unsupported outputs remain unattributed.
Forward-only file upgrade: older builds cannot read v2; whole-save backup restoration
is the rollback path, not jobs.dat-only rollback or fabricated inventory recovery.

Projection preserves existing own-only craft visibility. For matching world/placed
controller it reads live tagged queues and exact tagged unharvested completions,
with all produced output (completions plus owed) jointly capped by current exact
physical output. These are separate
outstanding estimates, never stored stock or exclusive fulfillment. Pending, legacy,
unloaded/in-use or mismatched output gives warning-only metadata when relevant;
legacy position/name never becomes exact progress. Other players' private jobs are
not exposed. Legacy warnings require a currently connected station. Cross-world/
replacement-controller bindings do not contribute. Saved metadata/native queues
are not atomic proof of inventory ownership or crash-safe completion.

Validation: 8,098 automated checks pass, including v1-to-v2 job/XP migration,
optional attribution roundtrip and bounded malformed/truncated refusal, exact
progress mismatch/overflow, physical-output bounds and warning-only stale-review
checks. Native adapters compile; actual recipe/perk/tool/fuel/access, replacement,
restart, co-op and regression acceptance remains deferred. Next: terminal UI and
bounded authenticated session protocol. M4 implementation is not complete yet.
