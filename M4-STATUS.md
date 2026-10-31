# M4 current handoff

M4 is authorized by the owner's continue to m4 instruction. M3 implementation is
complete; native M0/M2/M3 acceptance remains deferred, not passed. Pure planning,
world-bound target persistence and a native chunk-backed controller identity
adapter are built. Native identity/save acceptance and stock/recipe/work/UI
integration remain. No new in-game keep-stock controls or automatic jobs exist.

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

1. Verify native controller identity lifecycle: placement, lazy legacy assignment,
   save/reload/unload, removal/pickup/replacement and copied/corrupt chunks. The
   adapter is built; native persistence is inspected/compiled, not runtime-proven.
2. Bind authenticated actor and the current network controller through that native
   identity boundary; never trust an uploaded Guid as access proof. Reuse this
   boundary for M5 only after its native lifecycle acceptance.
3. Native accessible-stock and recipe/station/ingredient adapters plus precise
   attributable work. Existing CraftJob stores controller positions and output
   name/quality, not durable controller identity/full exact output. Legacy jobs
   must not be guessed into exact-state progress; warn only when visibility and
   relevance are established. Capture reliable attribution for new work.
4. Terminal UI/authenticated co-op: select/edit targets; choose among compatible
   recipes; review rounded batch, ingredients, station and existing work; then
   explicit confirm into the unchanged normal manual crafting/countdown path.
   Native signatures and readiness are trusted adapter outputs, not client fields.
5. Native/co-op/lifecycle/permission and regression acceptance after integration.
   Initial queued walkthrough is in M4-TEST-GUIDE.md.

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
