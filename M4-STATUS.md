# M4 current handoff

M4 is authorized by the owner's continue to m4 instruction. M3 implementation is
complete; native M0/M2/M3 acceptance remains deferred, not passed. This first M4
slice adds pure personal target/shortage/manual-batch models only. No new in-game
keep-stock controls, automatic jobs or native save files are introduced yet.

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

1. Establish/verify durable placed-controller identity and retirement across save,
   reload, removal/pickup/replacement. The core requires a Guid, NOT coordinates,
   NodeId hashing or a label. This binding is not implemented yet. Do not silently
   attach old plans to a new controller at the same position. Reuse the eventual
   identity boundary for M5; do not claim coordinate-only metadata is durable.
2. World-bound target serialization, validated metadata file lifecycle and native
   actor/controller selection. Targets are plans, never inventory/recovery grants.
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
