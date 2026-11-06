# RSC roadmap: an organized, ready base

Owner direction: M0 native testing is deferred and M2 implementation is now
authorized despite its outstanding acceptance gates. This supersedes earlier
instructions to block M2 work. Preserve existing recovery safeguards and known
SAVE-02 limits; deferral does not count as a native/co-op/performance pass.

Drafted October 24, 2026. This specifies the proposed work after alpha-1;
it does not claim implementation or in-game verification. Phase order is
recommended, not a release-date commitment. The owner requested this roadmap;
the detailed defaults below remain proposals until accepted for implementation.

## Product direction and boundaries

Connection-system exploration: [CONDUIT-PROPOSAL.md](CONDUIT-PROPOSAL.md)
describes replacing RSC-to-RSC vanilla wires with placed salvage cable trays on
`design/storage-conduits`. Implementation was authorized October 24, 2026;
the branch is built and awaiting gameplay checks. See SPECS CON-01..10 and the
[conduit test guide](CONDUIT-TEST-GUIDE.md). This connection-system work is separate
from the M0-M6 product milestones below.

Help players find supplies, understand their network, prepare for an activity,
and coordinate base projects. Preserve centralized access to physical and digital
storage as the core experience.

Keep existing power, native container permissions, digital ACLs, exact item
identity, transfer budgets and native crafting rules. All mutations remain
host-authoritative. Every feature must be usable through in-game UI; console
commands remain optional diagnostics.

M0-M5 add no wireless access, automatic crafting chains, automatic
balancing between containers, vehicle adapters or permanent chunk keepalive.
M6 proposes bounded drone cargo deliveries between explicitly paired docks;
it does not merge remote inventories or add vanilla drone inventory adapters.
Existing P5 pattern automation and F08/F09 remain separate decisions. Milestones
below use M identifiers to avoid changing the existing P0-P5 history.

## Delivery sequence

| Milestone | Player outcome | Depends on | Suggested release grouping |
|---|---|---|---|
| M0: alpha confidence | Existing items, jobs and saves remain reliable | Current alpha | Alpha maintenance |
| M1: network visibility | Implementation complete; gameplay acceptance pending | M0 | Next feature alpha |
| M2: restock loadouts | Prepare supplies with one action | M1 and safe bulk transfers | Following feature alpha |
| M3: routing presets | Quickly configure predictable storage destinations | M1 | After M2 |
| M4: keep-stock planning | Turn shortages into explicit manual craft requests | M2 and current crafting | After M3 |
| M5: co-op supply requests | Coordinate shared material needs | M2 and real co-op validation | Later feature release |
| M6: Drone Re-Supply | Ship supplies between a main base and remote storage | M0 reliability, M1 diagnostics, durable dock identity and transport feasibility | Separate logistics release |

Each milestone should be independently useful and shippable. Do not wait for
M5 to test or release M1. Start the design of later milestones while preceding
ones are tested, but complete their safety gates before dependent mutations ship.

## M0: alpha confidence

Current implementation and remaining gates: [M0-STATUS.md](M0-STATUS.md).
Authority/replay guards, durable host/client phase evidence, Recovery UI,
primary-save readback, guarded reconnect and saved cabinet/terminal replies,
same-connection response retries and verified evidence maintenance are built.
Terminal saved recovery requires complete digital/physical/mixed provider proof
at startup and again at claim, with immutable physical instance admission.
The suite passes 1,735 automated checks. This does not close native fault,
actual remote co-op, uncertain ownership or benchmark gates. M0 remains open;
The owner authorizes M2 implementation with M0 tests deferred. See [M0-TEST-GUIDE.md](M0-TEST-GUIDE.md).

- Run existing A01-A15 and P2/P3 guides; retain earlier host results and explicitly
  record skipped checks rather than treating them as passes.
- Verify real host/client permission changes, concurrent transfers, disconnects,
  crafting and save/reload. Include six-player contention separately from the
  three-player performance profile.
- Benchmark the existing 24-interface, two-terminal, two-cabinet, three-player
  scenario; settle F12 budgets and advanced transfer cap from measurements.
- Reproduce and resolve the known in-flight client-stack loss path before M2
  adds another bulk withdrawal flow. Define retry and disconnect behavior from
  actual transport and inventory lifecycle evidence.
- Smoke-test packaged alpha installation, current models/localization and clean
  save/reload; retain the documented cross-file crash-recovery limitation.

Exit: evidence distinguishes unit tests, host gameplay and actual remote co-op;
item-loss blockers relevant to the next milestone are resolved. Declaring alpha
availability does not imply every deferred acceptance scenario passed.

## M1: network visibility and names

Implementation is complete on `design/storage-conduits`: all-device Inspect,
saved device names and container aliases, terminal Network/provider pages,
public disconnection history, held-item routing probes and aggregate action
receipts. The latest build passes 447 automated checks. See SPECS VIS-01..06 and
[M1-TEST-GUIDE.md](M1-TEST-GUIDE.md). Host gameplay and independent-client acceptance
remain pending. M0 acceptance and M2 safety gates remain open.

| ID | Proposed requirement |
|---|---|
| VIS-01 | Add an Inspect action to every RSC device. A relay shows its connected controller, network state and branch summary; it remains a wiring device and does not acquire storage-interface behavior. |
| VIS-02 | Allow authorized users to name RSC devices and set an RSC display alias for attached containers. Names are 1-40 trimmed characters, reject control/markup characters, allow duplicates and fall back to localized names plus coordinates. Aliases do not rename vanilla containers or establish identity. |
| VIS-03 | Add a terminal Network panel listing connected devices and visible provider status: ready, full, filtered, in use, locked, unpowered, conflict or unavailable. Preserve the last observed connected-node list while that terminal session remains open so a removed branch can be identified as disconnected. Do not expose inaccessible stock, owners or private container aliases. |
| VIS-04 | Show the controller, location and relevant configured priority/filter for providers the viewer may inspect. Counts distinguish providers, item variants and quantities; blocked providers are excluded from usable stock. |
| VIS-05 | Report actual transfer results with accepted quantity, remaining quantity and destination names where authorized. Summarize bulk activity once per action; include mixed-result reasons without a notification per stack. |
| VIS-06 | Show actionable reasons for rejection. Distinguish a full destination from filters, permission loss, native in-use state and power failure. Do not retain inventory access simply to keep a diagnostics window open. |

UI: terminal tabs for Storage, Craft and Network. Device Inspect windows offer
Rename only when authorized. Network inspection is available locally when
storage access is blocked; it cannot grant transfers during an outage.

Implemented naming authority: native build/claim checks for physical devices
and aliases; cabinet names require Configure on every installed disk plus native
device access. If a device has no reliable native modification check, disable
renaming until that policy is explicitly resolved; do not invent ownership from
the current viewer. Basic status remains read-only.

Persistence: version node configuration to store labels; old saves load unnamed.
Labels follow the existing node removal lifecycle and never attach by display
name. Removal/replacement must not inherit another device's authority.

Exit: a player can identify a disconnected branch, full provider or wrong filter
from UI alone; inaccessible contents stay hidden; rename/save/reload works.

## M2: restock loadouts

Implementation authorized with M0 testing deferred. Profiles, persistence, the
editor, co-op metadata endpoints, editable capture and a pure restock coordinator
and host/remote restock with retained delivery and exact applied receipts are
built. M2 implementation is complete; native/co-op/fault/performance acceptance
is deferred. M3 routing presets is the next planned milestone. See
[M2-STATUS.md](M2-STATUS.md). Native acceptance remains pending.

| ID | Proposed requirement |
|---|---|
| LOAD-01 | Create, rename, duplicate and delete personal named loadouts in the terminal. Each line records an item and target count; zero removes the line. Initial configurable limits: 20 loadouts per player and 40 lines per loadout. |
| LOAD-02 | Limit the first release to stackable consumables, ammunition, materials and supplies. Select entries from accessible terminal stock or backpack. Do not substitute different ammunition, quality variants, modifications or disk identities. Equipment loadouts are deferred. |
| LOAD-03 | Preview target, backpack-held, missing and currently available amounts. Count backpack only; leave toolbelt and equipped slots untouched. Preview estimates do not reserve stock. |
| LOAD-04 | Restock withdraws only the missing quantity into the backpack. Leave surplus items untouched. Never craft automatically, drop overflow or clear inventory. Report fulfilled, partial and blocked lines. |
| LOAD-05 | Revalidate player, terminal reach, topology, power, permissions, current backpack counts and stock before each transfer. Use existing routing, shared controller budgets and round-robin fairness. Stop when the terminal closes, player disconnects or network becomes invalid; committed transfers remain committed. |
| LOAD-06 | Repeated clicks, retries and stale previews cannot duplicate requests or overfill targets through the same restock operation. Cancellation stops pending work without reversing completed transfers. |
| LOAD-07 | Store profiles per world and stable player identity on the host, with a versioned format. Only that player edits or uses their profiles. Support clean-save recovery; profiles contain references and counts, never stored inventory. Missing mod items appear as unresolved lines and are skipped. |

Flow: Loadouts -> select profile -> inspect shortage preview -> Restock -> one
progress/result summary. Offer "Save backpack supplies as loadout" with an
editable preview before saving. No automatic restock on opening the terminal.

Exit: horde-night and mining profiles refill correctly with limited stock,
nearly full bags and competing clients, preserving exact items and total counts.

## M3: storage rules and configuration presets

M3 implementation is complete: private saved routing, copy/paste, host/co-op UI,
complete before/after review and explicit guarded Apply. Native/Steam/lifecycle
acceptance remains deferred. M4 keep-stock/manual replenishment is next.
See [M3-STATUS.md](M3-STATUS.md). Deferred M0/M2 tests are not acceptance.

| ID | Proposed requirement |
|---|---|
| RULE-01 | Provide named presets for the existing deposit filter and priority, plus copy/paste settings between interfaces and cabinets. Show a before/after preview and require an explicit Apply action. |
| RULE-02 | Presets are snapshots of explicit item selections and existing priority values. Ammo, Building Supplies and Overflow are suggested names; assigning a name alone never classifies items or changes routing. Category-driven rules require a later compatibility design. |
| RULE-03 | Applying a preset changes future deposits only. Existing contents remain visible/withdrawable subject to access; items are never redistributed automatically. Preserve current ordering, equal-priority matching preference and withdrawal order. |
| RULE-04 | An Overflow preset uses unfiltered priority 100. Explain that it is later than lower-numbered providers and shares normal tie behavior with other priority-100 providers; it is not guaranteed last by a separate routing class. |
| RULE-05 | Store personal reusable presets by world/player. Revalidate Configure/native authority at application time for each target. A denied target remains unchanged; no bulk operation silently skips authorization. |

Exit: create an Ammo destination and Overflow destination from UI, observe the
expected deposit route, then change a filter without moving existing contents.

## M4: keep-stock targets and manual replenishment

Started by owner direction. Pure private target/shortage/recipe-selection and
manual-confirmation models, world-bound target persistence and native chunk-backed
controller identity, native stock/recipe/work adapters and terminal/co-op UI are
built. M4 implementation is complete; native/Steam acceptance remains deferred; see [M4-STATUS.md](M4-STATUS.md).

| ID | Proposed requirement |
|---|---|
| STOCK-01 | Let a player save personal per-controller item targets. Show target, currently accessible stored quantity and shortage; exclude backpack stock and do not expose inaccessible providers. |
| STOCK-02 | Reuse the M2 stackable-item scope. Targets remain player plans; two players may have different targets for the same network without reserving inventory against each other. |
| STOCK-03 | Offer Craft shortage for a selected line. Show the recipe, output batch size, rounded-up request quantity, immediate ingredient shortage and compatible station before confirmation. Multiple recipe matches require explicit selection. |
| STOCK-04 | Confirmation submits one ordinary manual crafting request using current unlocks, stats, tools, fuel, reserves, permissions and countdown. Never recursively craft ingredients or repeatedly dispatch to maintain a target. |
| STOCK-05 | Refresh shortage before confirmation and enforce normal crafting request limits. Display attributable in-progress output separately from actual stock; do not count uncollected output as stored. Warn about existing relevant work without promising exclusive target fulfillment across players. |

Exit: a concrete-mix target offers a valid manual batch; missing ingredients,
fuel/tools and power remain understandable; crossing below target starts no job.

## M5: co-op supply requests

Owner authorized completion of M5. TEAM-01..06 implementation is present, including
terminal/co-op controls and contribution receipt persistence. Native/Steam exit
acceptance remains deferred; see [M5-STATUS.md](M5-STATUS.md) and
[M5-TEST-GUIDE.md](M5-TEST-GUIDE.md). Implementation does not count as a native pass.

| ID | Requirement |
|---|---|
| TEAM-01 | Add a per-controller supply board with requester, short project title, item/count lines and Open, In progress, Fulfilled or Cancelled state. Initial scope is material requests, not craft jobs or stock reservations. |
| TEAM-02 | Use an explicit board owner and allowlist, separate from disk ACLs. Board membership permits viewing project requests; it grants no storage permission. Creation requires native controller modification authority; unresolved authority follows the M1 rule. Only members see requests or fulfillment activity. |
| TEAM-03 | A member may explicitly contribute matching backpack items through existing deposit routing. Credit only accepted quantities up to the outstanding request. Each accepted quantity contributes to one selected request once; failed or excess quantities stay in the backpack. |
| TEAM-04 | Fulfillment means supplies were contributed to the network, not reserved there. Later withdrawals do not reopen a fulfilled request. Existing network stock is shown only through each viewer's normal access and is not automatically credited. |
| TEAM-05 | Requesters cancel their requests; board owners may cancel any request and manage membership. All actions revalidate authority on the host. Persist requests and contribution totals using stable IDs; retries cannot double-credit a contribution. |
| TEAM-06 | Show unavailable status when a controller is removed; never reassign its board to a replacement by coordinates alone. Archive metadata without moving or destroying inventory. Establish durable controller identity before this milestone ships. |

Exit: two real clients create and contribute to a project, partial deposits and
retries credit correctly, revoked membership takes effect, and private storage
remains private. No additional claim keepalive is introduced.

## M6: Drone Re-Supply

Added at the owner's request. M6 is the seventh milestone (M0-M6). Started
November 1, 2026: **owner decisions in [SPECS](SPECS.md#m6-started-owner-decisions-and-spike-gate)
supersede the conflicting recommendations below** (host-file destination buffer,
one dock block, dock-side visuals only, buffer accepts regardless of power,
exact-state equipment cargo). Remaining mechanics stay recommendations and no
engine capability is verified until the native spike reports. See
[M6-STATUS.md](M6-STATUS.md).

### Player experience

Build an RSC Drone Dock at the main base and a Receiving Dock at the horde base.
Pair the destination while physically visiting it, then return to the source
terminal. Open Logistics, select "Horde Base", choose supplies or a saved manifest,
review available cargo and travel estimate, and explicitly Send shipment.

Example: send 1,000 matching rounds, 20 first-aid bandages and 500 concrete blocks.
The source stages the accepted cargo, a dedicated courier departs, and the remote
dock receives it after travel. The receiving dock exposes a local cargo buffer;
an optional connection to a destination RSC network drains that buffer using
normal deposit routing. The destination needs no network for manual collection.

The player sees Loading, In transit, Waiting to unload, Delivered or Needs
attention, with accepted, delivered and remaining counts. A saved manifest is
only a reusable shipment list; it does not run on a schedule or maintain stock.

### Recommended first implementation

| Topic | Recommendation and rationale |
|---|---|
| Courier identity | A dedicated RSC delivery drone assigned to a source dock. Keep the player's companion drone separate; courier/native entity integration requires a prototype. |
| Endpoint progression | Powered advanced-network source dock; powered standalone receiving dock with a finite buffer and optional local RSC connection. Remote outposts need less infrastructure than the main base. |
| Dispatch | Manual, one-way shipments to a paired destination. Reverse shipping requires an independently authorized source dock at the other end. |
| Cargo | Start with ordinary stackable supplies, following M2 item eligibility. Exclude storage disks, equipment and nested cargo containers initially; exact variants remain distinct. |
| Limits | Proposed starting settings: 8 native stack slots per courier, one active shipment per source dock and a 16-slot destination buffer. No overflow drops. Validate balance before finalizing values. |
| Travel | Distance-based host simulation with departure/arrival visuals when observable. Prototype local flight/landing first; do not require physical navigation across unloaded terrain. Actual flight actors are presentation, never an additional cargo inventory. |
| Range and cost | Configurable finite range, launch energy cost and source-supplied battery/fuel consumable. Show distance, travel duration and total cost before dispatch; choose numerical defaults after prototype/balance testing. |
| Risk | First release has no random cargo loss or shoot-down mechanic. Endpoint destruction creates recoverable stranded cargo. Physical interception is a later survival-mode design. |
| Unloaded bases | Persist logical travel without keeping the flight corridor or either base permanently active. Arrival waits for safe destination loading/validation if remote mutation cannot be proven safe. Show Waiting for destination to load explicitly. |
| Offline behavior | Flights progress only while the host runs. A requester logging out does not cancel an authorized loaded shipment; clean shutdown pauses travel. Persist authority independently of a live player entity, or wait for the requester to return if safe checks are unavailable. |

### Proposed requirements

| ID | Proposed requirement |
|---|---|
| DRONE-01 | Introduce durable dock and shipment IDs. Pairing requires an on-site destination approval by its owner/authorized operator, bound to the source dock, destination dock and explicit permissions. Coordinates or dock names alone never establish a route. |
| DRONE-02 | Dock operation uses an owner and explicit operator allowlist, with Configure and Send permissions. Route approval grants delivery into its buffer only; it reveals no remote inventory and grants no withdrawal rights. Source/native/disk access and destination local routing permissions remain independently enforced. |
| DRONE-03 | Preview requested, available and cargo-capacity-limited quantities plus route, cost and travel estimate. Default Send requires the whole manifest to fit and be available; offer an explicit Send available option for partial shipments. Preview reserves nothing. |
| DRONE-04 | Load through the host transfer service with current source permissions, power, filters where applicable and shared transfer budgets. Stage exact items in a bounded source buffer. A partial failure leaves cargo staged for retry or authorized retrieval; never silently launches an incomplete full-manifest request. |
| DRONE-05 | At launch transfer cargo ownership from the source staging buffer to one persisted shipment record. Each unit exists in exactly one logical location: source storage, staging, transit, destination buffer, destination storage or stranded recovery. The visual drone carries no second authoritative copy. |
| DRONE-06 | Receive into the finite destination buffer, then route into local storage with a destination-authorized receiving identity and current deposit permissions, filters, power and capacity. Never impersonate the remote sender to gain local storage access. Stop draining when authority is revoked. |
| DRONE-07 | A full, busy or unpowered receiver blocks unloading; keep undelivered cargo in transit. Support partial unload with per-item acknowledged counts; delivered cargo is never credited again on retries. Destination buffer contents remain locally retrievable under native/dock access checks. |
| DRONE-08 | Cancel before launch leaves items in source staging for return through ordinary authorized routing or manual retrieval. After launch, Recall routes only remaining cargo back to the source; delivered quantities remain delivered. A blocked return waits safely or becomes stranded. Do not refund committed launch cost. |
| DRONE-09 | Source power loss pauses loading/departure; launched logical travel continues using committed launch energy. Destination power loss pauses receipt and local distribution. Revoked route approval blocks further unloading and offers recall; dock destruction never silently deletes or recreates cargo. |
| DRONE-10 | Persist manifest, exact cargo, ownership, endpoints, route authorization reference, phase, remaining host-running travel time and delivery acknowledgments. Clean save/reload resumes once; clients cannot spawn shipments or confirm delivery. Keep the existing cross-file crash limitation explicit until recovery is proven. |
| DRONE-11 | Removing a dock with staged cargo, buffered cargo or outstanding shipments refuses normal pickup. Destruction marks affected cargo stranded and exposes an owner/admin recovery workflow. Recovery reclaims the same shipment once into an authorized replacement dock; copied IDs and retries cannot mint cargo. |
| DRONE-12 | Provide a Logistics UI for dock pairing, manifests, preview/dispatch, progress, recall and recovery. Show inaccessible/full/unloaded/power-blocked destinations without exposing private stock. Journal each custody transition using shipment IDs. |

Pairing is a control link with finite cargo delivery, not a wireless storage
connection. Terminal stock totals never include remote providers or in-transit
cargo. A co-op supply request may later create a manifest draft, but M6 does not
automatically mark a request fulfilled at departure; any integration needs
explicit receipt-based accounting.

### Lifecycle and failure behavior

`Draft -> Loading -> Ready -> In transit -> Waiting to unload -> Delivered`

Loading may pause or cancel. Transit may switch to Returning; missing endpoints
or invalid identities may switch to Stranded. Delivered means the full manifest
has entered the destination buffer, not necessarily that local routing drained
it. Show buffer-to-storage distribution separately. A returning shipment ends
Returned only after its remaining cargo enters the source buffer. Every state
transition and partial delivery must be retry-safe.

Do not reserve remote container slots for the entire flight. Buffer capacity
checked at dispatch is advisory; actual receipt revalidates current room. A
blocked shipment occupies its source courier slot until delivered, returned or
recovered. Use bounded retries and a visible reason, not continuous chunk scans.

### Feasibility gate and build slices

1. **Prototype:** validate ownership/access checks without an online requester,
   durable dock identity, observable flight visuals, unload/reload and destination
   access while chunks are absent. Record observed engine behavior; no promise
   of unloaded-base delivery until tested.
2. **Local freight:** manually stage cargo, pair nearby docks and prove one
   authoritative shipment, partial receipt, recall and clean-save recovery.
3. **Remote freight:** add logical distance/time, unloaded-destination handling,
   power failures and destruction/recovery. No flight-path chunk residency.
4. **Player workflow:** add manifests, Logistics UI, balance costs, diagnostics
   and a real co-op guide. Test old worlds loading without dock data.

Exit: dispatch from a main base to a remote horde-base receiver, including when
no player is there; either safely deliver under verified hooks or visibly wait
for destination loading. Item conservation holds across retries, partial receipt,
recall, permission changes, endpoint destruction and supported save boundaries.
M2 manifest reuse is optional; M3-M5 need not block a standalone freight prototype.

## Acceptance scenarios for the roadmap

These extend, rather than replace, SPECS A01-A15. Promote requirement IDs and
scenarios into SPECS and record accepted decisions in the design when each
milestone is authorized for implementation.

| ID | Scenario and required result | Coverage |
|---|---|---|
| RM-A01 | Inspect unwired, disconnected, conflicting and unpowered devices. Useful status appears without granting storage access; relay placement alone never attaches storage. | VIS-01/03/06 |
| RM-A02 | Rename, save/reload, revoke access and replace a device. Labels persist only for the intended device; private aliases/contents remain hidden and unauthorized edits fail. | VIS-02/04 |
| RM-A03 | Deposit across multiple destinations, including a full or filtered one. One result summary accounts for accepted and remaining items with accurate reasons. | VIS-05/06 |
| RM-A04 | Restock with exact, insufficient and zero stock; surplus supplies, a full bag and distinct item variants. Only eligible deficits transfer and nothing drops or disappears. | LOAD-01 through LOAD-04 |
| RM-A05 | Two clients restock the last stack; duplicate requests, close UI, disconnect and revoke power/access during work. Totals are conserved, completed work is retained and pending work stops fairly. | LOAD-05/06, M0 |
| RM-A06 | Save/reload personal profiles and remove an item-providing mod. Other players cannot edit them and unresolved entries cause no substitution or save failure. | LOAD-07 |
| RM-A07 | Apply presets to authorized/denied targets; fill preferred storage and use overflow. Only approved settings change, existing contents stay put and established routing semantics hold. | RULE-01 through RULE-05 |
| RM-A08 | Request shortage crafting with alternate recipes, partial batch counts, unavailable resources and concurrent work. Player confirms one normal job; no automatic refill or dependency work starts. | STOCK-01 through STOCK-05 |
| RM-A09 | Real co-op contributors partially fill one request, retry packets and then withdraw supplies. Credit is once per accepted contribution; withdrawals do not reopen it. | TEAM-01/03/04/05 |
| RM-A10 | Revoke board membership, change disk ACLs, reload and remove/replace a controller. No privilege crossover, duplicated credit, reassigned board or inventory mutation occurs. | TEAM-02/05/06 |
| RM-A11 | Pair two docks as authorized players; attempt forged, revoked and coordinate-reused routes. Only explicitly approved dock identities accept cargo; remote stock is never exposed. | DRONE-01/02 |
| RM-A12 | Dispatch full/partial manifests with insufficient stock, cargo slots and source power. Actual loaded quantities and launch cost match confirmation; rejected items stay at source or in visible staging. | DRONE-03/04/05 |
| RM-A13 | Fly to a full, unpowered or unloaded receiver and unload in partial batches with duplicate acknowledgments. Cargo waits visibly, delivery counts once and no corridor keepalive is created. | DRONE-06/07/09/10 |
| RM-A14 | Cancel loading, recall after partial delivery, disconnect the sender and restart the host mid-flight. Committed delivery remains delivered; remaining cargo occupies exactly one location and shutdown time adds no travel. | DRONE-05/08/10 |
| RM-A15 | Destroy either dock, replace it at the same position, then retry owner/admin recovery twice. Cargo stays recoverable, no automatic route reassignment occurs and recovery grants no duplicates. | DRONE-01/11/12 |

## Engineering and validation plan

- Keep names/status projections, deficit calculation, preset validation, target
  planning and request accounting in pure modules; game adapters own native UI,
  access checks and inventory mutation.
- Extend existing provider/routing services rather than adding separate inventory
  movers for loadouts or contributions. Preserve item-key normalization and
  native stackability behavior.
- Add versioned persistence with old-save defaults. Player data and later boards
  need stable identities; coordinates and display names alone are insufficient.
- Use bounded, paged status snapshots with refresh on open, action and topology
  change. Measure refresh cost at the existing benchmark scale before choosing
  polling intervals or promising numerical performance limits.
- Add meaningful pure tests for deficit math, fairness, retry accounting and
  migrations. Supply an in-game test guide per milestone; run real co-op checks
  for client-visible features and record evidence separately from simulations.
- Each milestone updates SPECS, design decisions, TODO, compatibility notes and
  player documentation. Package through `pwsh ./Tools/Package.ps1 <version>`;
  publishing remains a separate owner-authorized action.

## Decisions to confirm before implementation

| Decision | Recommended default | Needed before |
|---|---|---|
| Device naming authority | Native modification checks; cabinet Configure checks; disable edits where authority is unresolved | M1 |
| Profile ownership and persistence | Personal, host-saved, per-world profiles; no sharing/import initially | M2 |
| Restock inventory scope | Backpack only; stackable supplies; never return surplus automatically | M2 |
| Preset semantics | Explicit item snapshots using existing filter and priority rules | M3 |
| Stock plan ownership | Personal per-controller targets; manual single-recipe replenishment | M4 |
| Supply-board meaning | Explicit team membership; contribution tracking without reserved stock | M5 |
| Drone integration | Dedicated RSC courier; native companion inventory remains untouched | M6 prototype |
| Remote simulation | Logical host-time travel; visible local actors; safely wait if destination is unloaded | M6 prototype |
| Freight authority | Explicit pairing and operators; independent destination receiving authority | M6 prototype |
| Freight balance | 8 cargo slots, 16 receiving slots, one active shipment per source; range/time/energy configurable | M6 balance pass |
| Delivery risk and recovery | No random loss initially; stranded cargo recovered once by owner/admin | M6 |

These defaults make the roadmap concrete enough to review without silently
closing F08/F09 or expanding the current v1 implementation contract.

### October 28 M0 continuation

Owner confirmed native co-op storage/crafting/transfers and revised terminal UI.
Native player-backpack readback checkpoints are built as a manual Recovery action
(XFER-11..13), awaiting runtime acceptance. This is historical readback evidence,
not recovery or provider durability. Next: source/provider save boundaries and
durable delivery ownership/reconciliation, then bounded evidence compaction and
fault/ACL/contention/performance acceptance before M2.

### October 28 live reply recovery continuation

M0 now includes a built guarded same-host terminal lost-reply path: Resume terminal
reply can deliver the original cached payload once after client reconnect only
when durable source evidence and current backpack match. Host restarts/cabinets/
uncertain application remain unsupported. Per owner, defer native tests until
the next major milestone and batch the new cases together; automated checks
continue per implementation slice. This does not close M0 or authorize M2 yet.

### October 28 cabinet recovery slice

Same-host lost-reply recovery now covers cabinet Insert/Remove, sharing terminal
one-time grant limits and requiring exact backpack/disk identity plus unchanged
live disk custody. Recovery does not retain or apply cabinet ACL/stock views.
Host restart, uncertain application and provider-save ownership remain open;
no M0 closure/M2 start is implied. Native checks remain queued for the owner's
next combined major-milestone test run.

### October 28 cabinet restart slice

Cabinet outbox/checkpoint/final-grant persistence and a narrow host-restart
delivery path are built, with immutable first-native-join backpack proof added
to all resumes. Eligibility requires exact saved/live disk state and unchanged
loaded custody; live grants cannot be reissued from disk after restart. Native
tests are deferred to the combined milestone, not marked passed. Physical/mixed
terminal restart recovery, uncertain application/lost grants and safe compaction
remain open M0 work; M2 remains gated.


M0 update (October 28): remote terminal outcomes now retain bounded touched-provider
before/after fingerprints, with own-request Recovery capture summaries. This is live
provenance groundwork only; native physical/mixed save readback and terminal restart
delivery remain open. Added native/performance checks stay queued for the combined
milestone per the owner's testing preference.


M0 next slice (October 28): Recovery -> Check providers now records manual primary
DISK save readback for exact captured digital provider states, with historical
own-request status. Mixed/physical/uncaptured coverage stays explicitly unverified.
Physical chunk parsing and terminal restart delivery remain open. Native checks
remain deferred to the combined milestone.


M0 update (October 29): physical provider checks now read bounded primary region
chunk envelopes without loading worlds/tile entities and retain historical hashes
in physical-chunks.dat. Container contents remain unverified; isolated storage
feature decoding/comparison is next. M0/restart delivery is not complete and new
native acceptance remains deferred to the combined milestone.


M0 update (October 29): isolated physical composite-storage decoding/comparison is
built for an explicitly restricted native context. Supported captured physical
saved/live matches get historical content status; unsupported contexts remain
envelope-only. Expand native entity/TE/preference coverage, then complete terminal
restart ownership/recovery. Combined in-game acceptance remains deferred.


M0 coverage update (October 29): preference-bearing modern saved grids are now
supported by bounded isolated parsing. Preference copies never count as storage
stock. Entity-bearing/non-composite contexts and terminal restart recovery remain
open; native acceptance stays queued for the combined milestone.


M0 coverage update (October 29): physical readback now handles inspected powered
block and power-source neighbors in storage chunks. Other native TE subclasses
and serialized entities remain coverage gaps. Terminal restart recovery, uncertain
delivery, compaction and combined native acceptance remain open before M2.


M0 coverage continuation: isolated physical decoding now includes inspected trap,
trigger and native light neighbors. Serialized entities and other uninspected
layouts remain gaps. Terminal restart recovery, uncertain delivery, compaction
and combined native acceptance remain open before M2.
