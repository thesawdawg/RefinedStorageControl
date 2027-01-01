# Refined Storage Control overview TODO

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

## M0 - alpha confidence follow-up

- [x] Fix returning-player spawn collision by deferring only unmapped RSC disk ids behind native modifiers; preserve recorded mappings (639 automated checks; targeted saved-bag offline validation; owner confirmed real co-op retry).

- [x] Close routing-settings permission bypass across host UI, remote packages and player console; fail closed on unavailable disk authority (built; runtime pending).
- [x] Add per-connection terminal request replay guard, exact-key/count-checked one-time replies and same-session missing-player deferral (built; native/co-op pending).
- [x] Extend request/reply replay protection to cabinet mutations, with correlated no-item acknowledgements, selected-disk checks and locked-source refusal (built; native/co-op pending).
- [x] Add append-only durable host intent/outcome evidence, restored replay boundaries, client readiness checks and host-local inspection (built; native fault/co-op pending).
- [x] Add durable local client preparation/source/reply/application evidence, per-world/player isolation, interruption notices and read-only inspection (built; native/co-op pending).
- [x] Add no-console Recovery phase-comparison pages, authenticated own-history projection and stale-response protection (built; native/co-op pending).
- [x] Implement guarded same-host and proof-gated saved terminal/cabinet reply recovery; complete touched digital/physical/mixed footprints require startup admission and one-time durable retirement (native acceptance pending).
- [x] Add same-connection, same-token recovered-response retries without claiming twice (native transport fault acceptance pending).
- [x] Add verified atomic evidence compaction and Recovery -> Maintain logs without removing identity/tombstone boundaries (filesystem tests pass; native UI/concurrency pending).
- [x] Extend isolated physical readback to inspected entity38, workstation50 and sleeper18 framing without native instantiation.
- [ ] Resolve supported in-flight loss from actual native fault evidence; uncertain ownership still has no automatic reconciliation/escrow. Full status and exact holds: [M0-STATUS.md](M0-STATUS.md).
- [x] Add cabinet startup admission parity, shared failed-audit maintenance guard and mandatory cabinet journal readiness (built; native acceptance pending).
- [x] Retain recovered replies during temporary player/backpack absence with one bounded session inbox, duplicate/conflict guards and no repeated host claim (built; native acceptance pending).
- [ ] Native claim/Configure revocation acceptance: [M0-TEST-GUIDE.md](M0-TEST-GUIDE.md).
- [ ] Resolve in-flight client item loss/replay, run real co-op/contention and performance gates before M2.

## Wire network (built; awaiting by-hand checks)

- [x] Record the owner's decisions; WIRE-01..10 in SPECS.
- [x] Wires replace conduits: either click order, power through the controller, violet wires, conversion of older worlds.
- [x] Scripted game tests pass with one player: wiring rules, power, restart and the switch, plus all M2-M6 and Beacon-Pad suites on wires.
- [x] Owner tried wiring, power loss, refusals, the switch, the dock and the Beacon-Pad by hand on small test bases (December 29, 2026).
- [x] A copy of the main world was switched with all items and disks intact; the owner accepted it (December 29, 2026).
- [ ] Switch the main world itself, then play it with a second player.
- [ ] Later: "string" points that always show a connection as a pipe-like line the player can route (see WIRE-STATUS.md).
- [ ] Later: remove the conduit block and code once no world needs them.

Current handoff: WIRE-STATUS.md.

## Storage Monitor (built; awaiting co-op checks)

- [x] A wall screen with pages: how full the network is, the biggest stocks, and what changed in the last hour.
- [x] Owner tried it by hand and likes the look, by day and at night (`rsc-monitor-feel`, December 29, 2026).
- [x] Low stock page from the Keep stock targets, and an alerts page with a blinking sign on every page.
- [x] Owner tried low stock and alerts by hand (part of `rsc-monitor-pages-feel`, December 30, 2026).
- [x] Pages for pinned items, drones and crafting, and monitors that join into one large screen.
- [x] Owner tried those four by hand and likes them (`rsc-monitor-pages-feel`, December 30, 2026).
- [x] One settings window instead of a large menu on E, and a help text that does not cover the screen.
- [x] Owner tried the settings window and the new place of the help text: "looks really good" (December 30, 2026).
- [x] Surveillance Camera block, and a camera page that shows its picture.
- [x] Owner tried the camera by hand, by day and at night: "this is awesome and works well" (`rsc-camera-feel`, December 30, 2026).
- [x] Found by the owner: the camera could not be seen before it was placed. The preview and the hand show it now.
- [x] Power Alerter block, and a power page and alerts on the monitor. Passes its scripted game test (`rsc-power`).
- [x] Power Panel: switches traps, lights, doors, switches and sources one by one or in groups, also by day and night. See [POWER-PANEL.md](POWER-PANEL.md).
- [x] The panel also lights and puts out forges, campfires and chemistry stations, turns smelting off, and has Auto-off.
- [ ] Owner tries the Power Panel by hand, with the fires.
- [ ] Later, if wanted: groups that turn on for the blood moon, or off when a source runs low.
- [x] Owner tried the Power Alerter by hand: "it looks perfect to me" (`rsc-power-feel`, December 31, 2026).
- [ ] Check with a second player that their game shows the same light and readings.
- [x] Traps page: health, power and ammo of every trap on the wires of a watched source, with alerts.
- [x] Machines page: fuel, orders and molten metal of stations and what collectors have ready, with alerts.
- [ ] Owner tries the Traps and Machines pages by hand (`rsc-traps-feel`).
- [x] Large screens are 3x3 at most, as the owner asked.
- [ ] Check it with a second player: their own view of locked storage, and a page changed by the other player.

How it works: [MONITOR-STATUS.md](MONITOR-STATUS.md).

## M6 - Drone Re-Supply (built; awaiting co-op and by-hand checks)

- [x] Record owner decisions DRONE-D1..D9 in SPECS and the design.
- [x] Native spike passed in the test kit; findings recorded and the spike code removed.
- [x] DRONE-01..12 promoted to SPECS and built: dock, routes, flights, recall, recovery, window, co-op packages.
- [x] Scripted game tests `m6-dock` and `m6-dock-away` pass (one player, conduit world).
- [ ] Owner runs M6-TEST-GUIDE.md, including the two-player part; adjust balance.
- [ ] Dedicated server and crash behaviour.
- [x] A map waypoint for each Drone Dock, placed with the dock and renamed with it (DRONE-19).
- [x] Owner tried the waypoints by hand (`m6-dock-map-feel`, December 29, 2026).
- [ ] Check the waypoints on a second player's map.
- [x] First by-hand run: destination ticks, item names in finished flights, blocks hidden after a flight.
- [x] Give the dock and its drone their own look (DRONE-D10): helipad and scout drone.

Current handoff: M6-STATUS.md.

### Beacon-Pad (built; awaiting by-hand checks)

- [x] Record owner decisions DRONE-D11..D16; prove that the host can load a far base.
- [x] DRONE-13..18 built: pad, order, call, landing, return, window, save format v2.
- [x] Give the pad its own look (DRONE-D16): an open field case.
- [ ] Owner tries it by hand, then with a second player.

Current handoff: BEACON-STATUS.md.

## M5 - co-op supply requests (implementation complete; acceptance deferred)

- [x] TEAM-01: world/controller boards, private member projects, exact material lines and four request states.
- [x] TEAM-02: explicit owner/allowlist independent of disk access; native creation authority and denied-view privacy.
- [x] TEAM-03: explicit selected-line contributions through existing deposit routing, pending headroom, accepted-only one-time credit and no-drop returns.
- [x] TEAM-04: historical contribution fulfillment, no inventory reservations or automatic credit from existing stock/withdrawal.
- [x] TEAM-05: requester/owner cancellation, owner membership, stable receipt IDs and strict no-rollback primary persistence.
- [x] TEAM-06: native GUID binding, unavailable/archive hooks and no location-based reassignment.
- [x] Searchable public material references plus authorized visible variants, terminal UI and bounded authenticated co-op packages.
- [x] 8,787 automated checks, static Supply (61 controls) and Stock (50 controls) checks; build/package validation.
- [x] Scripted game test `m5-supply` passes (one player, conduit world): board, projects, capped and refused contributions, restart.
- [ ] Deferred real two-client, native authority/privacy, source/return, save/replacement, fault and combined regression acceptance.

Current feature handoff: M5-STATUS.md; queued native run: M5-TEST-GUIDE.md.

## M4 - keep-stock targets and manual replenishment (implementation complete; acceptance deferred)

- [x] Pure personal world/controller target sets, optimistic revisions/tombstones, exact references and quotas.
- [x] Stored-only shortage/progress preview, explicit recipe/batch arithmetic and guarded one-shot manual confirmation (native service built; acceptance pending).
- [x] Native chunk-backed placed-controller identity/retirement adapter; no coordinate-derived IDs (native lifecycle acceptance pending).
- [x] World-bound RSCK v1 target metadata codec and validated stocktargets.dat lifecycle (native lifecycle acceptance pending).
- [x] Native stored-only stock/recipe/station/ingredient adapters and exact new-job attribution; private server review/confirm service (native acceptance pending).
- [x] Terminal target/replenishment UI plus authenticated private co-op commands, explicit selection/confirmation into normal manual crafting (native acceptance pending).
- [x] Scripted game test `m4-keep-stock` passes (one player, conduit world): target, review, exactly one batch, blocked batch, restart.
- [ ] Deferred native/co-op/lifecycle/permission/regression acceptance; see M4-TEST-GUIDE.md.

Current handoff: M4-STATUS.md. Terminal -> Keep stock is implemented; native/Steam acceptance remains deferred.

## M3 - storage rules and configuration presets (implementation complete; acceptance deferred)

- [x] Immutable explicit priority/filter snapshots, private world/player libraries, revisions/quotas and bounded RSCP v1 serialization (pure foundation).
- [x] Scoped before/after preview with authority/current-routing checks, label preservation and one-shot publication (pure; native adapters pending).
- [x] Validated host presets.dat lifecycle, metadata backup/error handling and save/shutdown integration (built; native acceptance pending).
- [x] Private actor/world clipboard session, cross-window preview invalidation and native source/target service boundary (built; native transport/UI pending).
- [x] Authenticated private co-op endpoints, connection/world clipboard and request/window/reply guards (built; native acceptance pending).
- [x] Interface/cabinet preset/copy/paste UI, complete 12-row before/after pagination and explicit Apply/Discard with live target stamps (built; native acceptance pending).
- [x] Native service delegates to existing Configure/native authority, reach/role and unknown-selection checks (compiled; UI/native acceptance pending).
- [x] Scripted game test `m3-presets` passes (one player, conduit world): save, preview, stale preview refused, apply, routing, restart.
- [ ] Deferred native/co-op acceptance and regression run; see M3-TEST-GUIDE.md.

Current handoff: M3-STATUS.md. Starting M3 does not accept the deferred M0/M2 tests.

## M2 - restock loadouts (implementation complete; native acceptance deferred)

- [x] Personal immutable profiles with exact item references, create/rename/duplicate/delete, revision checks and configurable limits (pure core).
- [x] World-bound loadouts.dat persistence, validated metadata backup handling and ordinary save/shutdown integration (built; native acceptance pending).
- [x] Read-only backpack shortage planner, exact-variant matching, inaccessible/unresolved stock exclusion and overflow-safe counts (pure core).
- [x] Terminal loadout editor, paged preview, authenticated host/client metadata endpoints and current supply eligibility/source checks (built; native/co-op acceptance pending).
- [x] Editable private backpack capture draft with explicit atomic save as new profile or discard, plus revision/session/replay guards (built; native/co-op acceptance pending).
- [x] Pure restock coordinator: frozen runs, bounded fresh batch intents, one pending receipt, round-robin lines, cancellation/uncertainty and exact partial results (simulated only).
- [x] Host/solo Restock/Cancel UI, queued native Withdraw with fresh retry observations and shared controller budget/owner fairness (built; native acceptance pending).
- [x] Retained no-drop co-op Take application with global pending gate, exact remainders and full-placement applied evidence (built; native/co-op acceptance pending).
- [x] Remote Restock UI/host shortage authority, shared scheduling, bounded command/state protocol and exact durable attempt/full-application receipt correlation (built; native/co-op acceptance deferred).
- [x] Scripted game test `m2-loadouts` passes (one player, conduit world): capture, restock of the shortage only, full backpack, restart.
- [ ] Deferred M2 native/co-op/fault/performance acceptance; combined walkthrough is at the top of M2-TEST-GUIDE.md.

Current scope and next slice: [M2-STATUS.md](M2-STATUS.md). M0 tests are deferred by explicit owner instruction, not passed.

## M1 - network visibility (implementation complete; gameplay acceptance pending)

- [x] Inspect window on every RSC block, controller/location/node summary and outage reasons.
- [x] Saved device labels, native claim checks and all-installed-disk Configure check for cabinets; v1 node-file migration and removal cleanup.
- [ ] Host gameplay and real co-op verification: [M1-TEST-GUIDE.md](M1-TEST-GUIDE.md).
- [x] Attached-container aliases via interface Inspect, native access/build checks, versioned save and stale-edit/removal protection (built; runtime pending).
- [x] Terminal Network tab, six-row device/provider pages and bounded per-session disconnected history (built; gameplay pending).
- [x] Permission-aware provider counts/settings and held-item full/filter probes with in-use/locked/outage reasons (built; gameplay and benchmark pending).
- [x] One transfer summary per action, host receipts, requested/moved/unmoved totals, bounded destinations/reasons and Result window (built; runtime pending).
- [ ] Deferred M0 loss/replay, co-op and benchmark acceptance; owner authorizes M2 implementation with existing safeguards.

## Roadmap

| Stage | Outcome | Dependency |
|---|---|---|
| P0 | Prove the native integrations and recovery approach | First |
| P1 | Playable centralized physical storage | P0 storage/topology findings |
| P2 | Powered disks, permissions, and progression | P1 and media/access decisions |
| P3 | Manual terminal crafting and unattended accepted jobs | P1/P2 and P0 station/claim findings |
| P4 | Validate and package v1 | P1-P3 complete |
| P5 | Design and build v2 pattern automation | Separate scope after v1 |

P0 investigates crafting and claim activity early to expose architectural constraints. P1 remains focused on the primary product value: centralized storage.

## P0 - Feasibility and foundation

- [x] Establish the C# mod/build skeleton and modular boundaries for 3.3.0 b18. Keep game assemblies external to distributable files. **MOD-01 through MOD-03**
- [x] Prototype vanilla-style wires, an unpowered data network, blue advanced-network wires, and relay-like hubs. **RSC-04; NET-02/03** *(blue-wire re-test, wire limits, reload deferred to P1)*
- [x] Prove one host-authorized container transfer, exact item preservation, native access checks, and safe rejection of competing requests. **RSC-06; A01-A03/A05** *(in-use/locked rejection and modded items deferred to P1)*
- [x] Prototype portable disk identity/save records and determine recovery guarantees at actual game save boundaries. **RSC-08/15; SAVE-01/02** *(tag survival and crash guarantee deferred to P2)*
- [x] Prove a native station queue request and job-scoped claim activity; test fuel, power, unload/reload, completion, and observer cleanup. **RSC-11/12/13; CRAFT-01/RUN-01** *(completion, fuel gating, absent catch-up and observer deferred to P3)*
- [x] Record findings and resolve prototype-dependent blockers before committing later modules to an unsupported approach. **F10/F12**

**Exit:** supported hooks and limits are documented; transfer, station, media, and claim prototypes identify a viable approach or a concrete unresolved blocker.

## P1 - Centralized physical storage

- [ ] Implement the network registry, simple controller, interfaces, hubs, and terminals. Enforce one controller (wire rejection + Conflict state) and the vanilla-wiring rule. **RSC-04/05; NET-01 through NET-06**
- [ ] Add vanilla container providers, excluding vehicle/drone adapters; preserve native inventory and destruction rules. **RSC-06; PHY-01 through PHY-04** *(built: interface serves adjacent player-placed containers; host transfer service with `rsc net` commands; awaiting in-game checks)*
- [ ] Apply native permissions to both per-viewer inventory displays and host-side transfers. **RSC-06; ACCESS-01/02**
- [ ] Implement deposit-only filters, configurable priority 0-100 (default 50), deterministic deposit/withdraw ordering, and safe full-storage behavior. **RSC-02; ROUTE-01 through ROUTE-05** *(built: routing order, filters, saved interface settings, `rsc net priority/filter`; awaiting in-game checks)*
- [ ] Enforce the simple-tier two-transfer/second budget (round-robin, deposit matching counted) and the advanced-tier technical cap. **RSC-07; PROG-04/06** *(built with the deposit queue; awaiting in-game checks)*
- [ ] Build a vanilla-like terminal (keyboard/mouse) with search, favorites, categories/sort, deposit matching, and individual equipment variants. **RSC-16; UI-01 through UI-05** *(built: search, categories, sort by name/count/quality, favorites, paging, deposit matching/all, exact variants, interface settings window, co-op client packages. Host tested October 23, 2026; categories/sort/favorites and co-op awaiting in-game tests)*

**Exit:** players can connect containers and safely view/deposit/withdraw through the terminal. Includes the P0-deferred checks: in-use/locked container rejection, modded-item transfer, second-controller rejection, wire limits, reload, blue wires. Pass applicable A01-A05/A15 scenarios, including six-player contention checks.

## P2 - Powered digital storage and progression

- [ ] Implement the advanced controller and native power integration; block all advanced storage access during outages. **RSC-10; PWR-01/02/04**
- [ ] Add drive cabinets and disks of **1k, 10k, 100k, 250k, 500k, and 1m individual items**. Preserve portable data and exact item state. **RSC-08; DISK-01 through DISK-03** *(built: disk store + disks.dat with world binding, six disk items, drive cabinet block, F01 power values, cabinet window with insert/remove for host and co-op. disks as storage providers with ACL and power checks, cabinet priority/filter, destruction rolls and empty-only pickup. All P2 steps built; awaiting in-game checks)*
- [ ] Implement owner plus explicit player allowlist with independent deposit/withdraw/craft/configure permissions. Finish ownership lifecycle rules before shipping disks. **RSC-01; ACCESS-03/04** *(built: owner on first insert, allowlist editing in the cabinet window, ownership transfer, `rsc disk owner`; deposit/withdraw checks arrive with disks in routing; awaiting in-game checks)*
- [ ] Apply configurable priority/filter behavior to digital providers alongside physical containers. **RSC-02; ROUTE-01 through ROUTE-04** *(built: per-cabinet priority/filter in shared routing; awaiting in-game checks)*
- [ ] Implement per-disk destruction survival and filter/upgrade loss, without duplicate drops or stale media resurrection. **RSC-09; DISK-04 through DISK-06** *(built: survival rolls, exactly-once cleanup, empty-only pickup, filter loss for rebuilt blocks; awaiting in-game checks)*
- [ ] Add Advanced Engineering rank 2/5 gates, approved Wiring 101 thresholds, and recipes using existing components. **RSC-03; PROG-01/02/MOD-03** *(built: recipes.xml, progression.xml unlocks and Wiring 101 display entries; awaiting in-game checks)*

**Exit:** mixed physical/digital storage passes access, capacity, power, portability, and destruction scenarios A02/A03/A06-A08.

## P3 - v1 manual crafting

- [ ] Add workbench, forge, and campfire adapters; require a connected workbench for terminal backpack/general crafting. **RSC-11/12; CRAFT-01** *(built: stations touching an interface; terminal craft mode; awaiting in-game checks)*
- [ ] Validate native unlocks, costs, tools, quality, immediate ingredients, and existing forge reserves; leave fueling and reserve maintenance to the player. **RSC-11/12; CRAFT-02/03** *(built; awaiting in-game checks)*
- [ ] Implement ingredient/queue reservations, five-second pre-dispatch cancellation, and host revalidation before dispatch. **RSC-11; CRAFT-04/06** *(built and unit-tested; awaiting in-game checks)*
- [ ] Dispatch each request to one station; allow separate requests on separate stations without splitting a request. Resolve stats, XP, queue order, and disconnect/outage behavior. **RSC-11; CRAFT-05/F05-F07** *(built per CRAFT-10/11, PWR-05; awaiting in-game checks)*
- [ ] Return attributable products to currently accessible storage, with safe native-output fallback when full/unavailable. Preserve dispatched native jobs through RSC outages. **RSC-10/11; CRAFT-07/08/PWR-03** *(built: job tags on queue entries; awaiting in-game checks)*
- [ ] Keep the claimed area active only while accepted native crafting remains; persist/recover jobs and release activity resources correctly. Stop time when the host closes. **RSC-13; CRAFT-09/RUN-01 through RUN-05** *(built: claim observers, jobs.dat; awaiting in-game checks)*

**Exit:** A09-A14 pass for all three station types, including absent players, full output destinations, power loss, and save/restart.

## P4 - v1 verification and release preparation

- [ ] Add structured logs, read-only inspection commands, bounded journal/reconciliation, and owner/admin disk export. **RSC-15; SAVE-02/03** *(built: journal + `rsc journal`, `rsc settings`, `rsc craft jobs`, `rsc disk export`; reconciliation stays manual from the journal and exports)*
- [ ] Run all [acceptance scenarios A01-A15](SPECS.md#11-acceptance-scenarios), including permissions, item conservation, failures, and recoverable interruption cases.
- [ ] Benchmark **24 interfaces, two terminals, two cabinets, three players, one active claimed base**; measure and agree budgets. Verify six-player support separately. **RSC-14; ENV-02/F12**
- [ ] Finalize original visuals, localization, input bindings, recipes, balance/configuration, and documented limitations. **RSC-03/16/21; F01/F11** *(configuration done: Settings.xml; visuals, final names and balance review still open)*
- [ ] Write install, configuration, backup/export, update, and uninstall instructions; package the mod without game assemblies. **RSC-15/21; ENV-03/05** *(written: README.md, packaged README.txt; packaging check exists in Build.ps1)*
- [ ] Prepare Nexus-ready metadata and artifacts. Upload/publish only as a separate authorized step. **RSC-21** *(draft: Release/NEXUS.md; needs final name, version, permissions, screenshots)*

**Exit:** v1 requirements are verified, unresolved release-blocking choices are closed, and the package is ready for review.

## P5 - v2 backlog

- [ ] Design minimal creator-bound patterns and latest-known offline creator-stat records; resolve buffs, XP, and missing profiles. **RSC-17; AUTO-01/02/F08**
- [ ] Define standalone/station crafter execution and tier progression; decide pattern capacity, concurrency, and whether multiblocks are wanted. **RSC-18; AUTO-03/F09**
- [ ] Implement pattern dependencies and full cancellation after the v2 execution model is agreed. **RSC-17/18/19; AUTO-01 through AUTO-05**
- [ ] Add dependency previews, job-monitoring UI, and source-container lookup. **RSC-19; AUTO-05**
- [ ] Scope vehicle adapters, wireless, and more complex networks independently. Other automation extensions need their own scope decisions. **RSC-20**

**Exit:** define a separate v2 acceptance plan; do not expand v1 to absorb this backlog.

## Decisions still needed

- [x] Before P1: resolve network conflicts, routing defaults/filter direction, transfer accounting, and initial input support. **F02/F03/F11/F12** *(decided October 23, 2026; F12 performance budgets stay with the P4 benchmark)*
- [x] Before P2: resolve balance values, media movement/ownership, cabinet pickup, and survival rules. **F01/F04** *(decided October 23, 2026)*
- [x] During P0 and before P3: resolve claim bounds/removal; crafting stats/XP, station selection, and pending countdown behavior. **F05/F06/F07/F10** *(decided October 24, 2026: CRAFT-10, CRAFT-11, PWR-05, RUN-05)*
- [ ] Before P5: resolve creator-stat details and crafter architecture. **F08/F09**

Full decision descriptions are in [SPECS.md](SPECS.md#12-open-decisions). Do not count a proposed default as an accepted answer.

## Maintaining this list

Check a task only when its result and relevant verification are complete. Update the specification when behavior changes and record the decision/rationale in the design. Keep detailed implementation subtasks beside their module or test evidence rather than expanding this overview into a duplicate of every source-code change.


### Owner co-op report and terminal spacing (October 28, 2026)

Owner confirmed the corrected build works in real co-op: player spawn, storage,
crafting and moving items between containers. This confirms the spawn retry and
normal gameplay path; disconnect/crash recovery, ACL contention and performance
acceptance remain open. Terminal overlaps/crowding were reported. The layout now
corrects simplebutton template offsets, widens to 760 pixels, preserves 60-pixel
cells, pages the backpack in four rows, and separates status from pagination.
Variable labels shrink within their bounds. Check Storage/Crafting/Network tabs,
long recipe/status text, next backpack page, Recovery and Result at the player
UI scale. Owner accepted this spacing change in game on October 28, 2026.

### October 28, 2026 - UI acceptance and recovery continuation

- [x] Owner verified the revised terminal UI in game; spacing looks good.
- [x] Build manually armed native player-save readback checkpoints and Recovery
  display (XFER-11..13); source/provider atomicity and item ownership not inferred.
- [ ] Run native matching/mismatch/save-failure/restart checkpoint acceptance.
- [ ] Next recovery slice: source/provider save boundaries and durable delivery
  ownership, guarded reconciliation/escrow, then safe history compaction.

Owner direction (October 28, 2026): defer new in-game/co-op testing until the
next major milestone and run the accumulated checks together. Continue automated
checks per slice. Deferred native checks remain pending, not passed.

### October 28 - next recovery slice

- [x] Commit native player-save readback foundation (d0ab59e).
- [x] Build guarded same-host terminal reply resume: original cached payload,
  source-observed exact-backpack checks, disconnected original connection and
  one-time host grant; never reroute, refund or retry a budget refusal.
- [ ] Combined milestone native acceptance (owner deferred per-slice testing):
  checkpoints, eligible/refused resume, lost grant, UI and regular co-op regression.
- [ ] Cabinet reconnect delivery, host-restart/provider ownership, uncertain
  application reconciliation and safe evidence compaction remain open before M2.

### October 28 - cabinet reply recovery continuation

- [x] Commit terminal reply resume slice (1c11917).
- [x] Build same-host Insert/Remove reply resume with original disk selection,
  exact bag, shared one-time grants, current-world/record/uninstalled checks and
  per-disk custody/runtime stamps; never rerun cabinet actions or retain ACL views.
- [ ] Combined milestone acceptance: checkpoint/terminal/cabinet recovery,
  disk conservation/custody cycles, revoked access/privacy and regular co-op UI.
- [ ] Next: durable host-restart delivery ownership and source/provider save
  boundaries, uncertain application/lost-grant reconciliation, then compaction.

### October 28 - cabinet restart recovery continuation

- [x] Commit guarded cabinet reconnect slice (56a2481).
- [x] Retain view-free cabinet replies, provider snapshot checkpoints and final
  durable recovery-grant tombstones in separate cabinet-outbox.dat.
- [x] Add narrow cabinet host-restart resume with exact primary/live disk state,
  loaded custody, original host/client evidence and immutable native join-bag proof.
- [ ] Combined native acceptance: save/shutdown hooks, admission capture, saved
  reply/grant crash boundaries, rollback/washing refusal and normal co-op regression.
- [ ] Physical/mixed terminal provider persistence, uncertain application/lost
  recovered grants and safe outbox/evidence compaction remain open before M2.


M0 terminal provenance slice (October 28):
- [x] Retain bounded live before/after provider identity fingerprints in remote
      terminal outcomes; explicit incomplete/legacy/malformed evidence summaries.
- [x] Expose authenticated exact-request capture summary without provider contents.
- [ ] Prove actual physical/mixed provider persistence and design terminal restart
      delivery; live fingerprints alone cannot authorize it.
- [ ] Run queued native metadata/limits/layout/performance cases at the combined
      milestone; owner deferred new native testing.


M0 manual provider readback slice (October 28):
- [x] Add Recovery -> Check providers and durable primary disks.dat readback for
      captured digital providers; exact host identity, live/primary match and
      explicit historical/partial coverage with no delivery authority.
- [ ] Implement isolated bounded physical-container primary-save readback and
      eventual physical/mixed terminal restart recovery.
- [ ] Combined milestone native readback/rollback/IO faults/layout/performance;
      tests remain deferred by owner. M0 is not complete.


M0 physical primary envelope slice (October 29):
- [x] Commit provider provenance + digital readback as b88b6cf.
- [x] Add bounded primary region envelope reader and manual exact-request physical
      chunk evidence, including native negative coordinate indexing and dedup.
- [ ] Decode isolated native storage contents and compare captured physical
      provider post-state; an envelope hash is insufficient for recovery.
- [ ] Combined milestone concurrent-save/fault/layout/perf/co-op acceptance;
      no new native pass claimed, and M0 remains incomplete.


M0 restricted physical content slice (October 29):
- [x] Commit primary chunk readback as 7a81660.
- [x] Add isolated supported composite-storage/item format walker and all-captured
      physical saved/live post-state comparison; preserve envelope-only history.
- [ ] Expand native contexts (serialized entities, non-composite TEs, preferences)
      and verify actual save/concurrency/performance/Steam behavior at milestone.
- [ ] Terminal restart delivery, uncertain application and safe compaction remain
      open; M0 is not complete and native acceptance is still deferred.


M0 saved preference slice (October 29):
- [x] Commit restricted physical decoder as 89da277.
- [x] Validate/skip bounded saved inventory preferences without restoring them or
      counting their items as provider stock; preserve exact grid alignment.
- [ ] Expand serialized-entity/non-composite native contexts and complete deferred
      milestone acceptance. Terminal restart recovery/compaction remain open.


M0 powered-neighbor slice (October 29):
- [x] Add exact bounded saved PoweredBlock/PowerSource skipping so same-chunk RSC
      nodes/generators do not inherently block physical content comparisons.
- [ ] Expand remaining native TE/entity contexts; run combined native faults,
      co-op contention/performance and save/readback acceptance when milestone ready.
- [ ] Complete terminal restart recovery, uncertain delivery and safe compaction.


M0 auxiliary neighbor continuation:
- [x] Parse inspected ranged/melee traps, triggers and native lights without native
      object construction or adding device state/ammo as terminal stock.
- [ ] Expand serialized entity and remaining native layouts; retain deferred
      concurrency/co-op/performance/IO-fault acceptance for the combined milestone.
- [ ] Terminal restart recovery, uncertain application and safe compaction remain.
