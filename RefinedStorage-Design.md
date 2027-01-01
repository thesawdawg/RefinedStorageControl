# Refined Storage Control: current design

Current M0 implementation/acceptance is indexed in [M0-STATUS.md](M0-STATUS.md).
The latest recovery decision note extends earlier slice scopes; native fault,
co-op and performance checks remain pending. No generic crash refund is implied.

Updated October 19, 2026, America/Chicago. This is the requirements source of truth. It supersedes the recommendations in RefinedStorage-Research.md. Implementation has not started.

## Product goal and supported environment

Centralized access to physical and digital storage is the primary goal. Autocrafting is a secondary feature delivered later. The Minecraft references span 1.16-1.21: Simple Storage Network, Refined Storage, and the expanded-crafter progression associated with Reborn Storage.

- Name: **Refined Storage Control**.
- First target: **7 Days to Die 3.3.0 b18**.
- Windows PC, solo and Windows player-hosted co-op. Maximum six players; usually two or three.
- No support requirement for existing saves. Development worlds may be reset.
- All clients install the mod; EAC disabled is accepted.
- Eventual distribution on Nexus Mods. Publishing is a future milestone, not an instruction to upload now.
- No initial named compatibility list. Storage, topology, progression, power, recipes, stations, and presentation must be replaceable or extendable without rewriting the core.

## Confirmed release boundaries

### v1: centralized storage and manual terminal crafting

- Simple Storage Control and powered Refined Storage Control progression.
- Storage interfaces, vanilla-style wire connections, a relay-like network-hub, and terminals.
- Read, deposit into, and withdraw from connected eligible vanilla containers. No vehicle or drone interfaces.
- Powered digital drive cabinets and portable storage disks, alongside physical storage.
- Favorites, categories, sorting, and deposit-matching interaction.
- Show equipment variants individually; no automatic exclusions from storage or bulk deposit.
- Simple-tier networks expose physical containers; digital drive providers require the advanced tier and valid power, so a simple controller cannot bypass their power gate.
- Manual recipe requests through connected workbench, forge, and campfire adapters, using real station queues and native requirements/times.
- Return finished products to storage accessible under the crafting request's permissions. If no eligible destination has room, leave products safely in the native station output.
- A connected workbench is required for backpack/general crafting from a terminal.
- Five-second cancellation countdown before a manual request dispatches its ingredients. Full post-dispatch cancellation is deferred.
- One available station per request; distinct requests may use separate compatible stations. A request is not automatically split between stations.
- Accepted jobs finish while the host runs. Keep the controller's claimed area active only while accepted crafting jobs remain, subject to a runtime feasibility test.

### v2: patterns and advanced automation

- Pattern encoder, creator-bound patterns, standalone and station-connected crafters, and tiered crafter progression.
- Store creator identity on patterns; use their latest known crafting statistics, including when the creator is offline. Improvements become available as creator statistics are updated.
- No item-type exclusion list for automation; normal recipe unlocks, station requirements, access checks, and resource requirements still apply.
- Vehicle adapters, potentially differentiated by vehicle class.
- Full cancellation flow, dependency previews, job-monitoring interface, and source-container lookup.
- Wireless access, remote loot handling, and more complex network models are deferred to this version for later design.
- Keep-in-stock, auto-fueling, automatic forge-feed management, world interaction, farming, harvesting, salvage, turret supply, and bulk fluid systems are outside v1. Deferral does not imply that every feature is committed for v2.

Native station progress and current inventories remain the authority in v1. Moving automation to v2 does not remove the need for internal job identifiers, ingredient reservations, persistence, recovery states, and diagnostics in v1.

Manual crafting in v1 requires its immediate ingredients to exist already in accessible network storage or the selected forge's internal reserves. Automatically producing missing intermediate ingredients is pattern automation and belongs to v2.

## Progression and resource choices

Confirmed:

- Advanced Engineering rank **2** unlocks Simple Storage Control.
- Advanced Engineering rank **5** unlocks Refined Storage Control.
- Stage components are gated by Wiring 101 progression, analogous to electrical equipment.
- Use existing ingredients and components. Keep recipes data-driven for future extensions.
- Simple Storage Control requires no electricity.
- Simple controller transfers are limited to **two completed stack transfers per second per controller**, shared across all players and configurable. Deposit-matching consumes the same transfer budget.
- Advanced equipment requires electricity, with demand scaling by attached interfaces, crafters, and other devices.
- Advanced storage access is totally unavailable without power.
- Native station jobs already dispatched continue under their own normal fuel/tools/processing rules during an RSC outage. Advanced network transfers, including output collection, wait for power to return.
- Equipment adds no heat or noise. This does not remove the native effects of connected stations or generators.

Proposed implementation details, not yet balance commitments:

- Separate controller unlocks from component-tier unlocks; controller crafting requires its specified perk rank and magazine gate, while support components use their configured magazine thresholds.
- Begin component availability near the existing electrical thresholds. Installed XML currently gates generators/relays at electrician skill 25, a second electrical tier at 45, and battery banks at 55.
- Recipe gates (F01, decided October 23, 2026): simple components at 25, advanced controller/components at 55, disks at 55/60/70/80/90/100, mirroring vanilla relays (25), battery banks (55) and quality car batteries (55-100). Wiring 101 goes to 100 in 3.3.
- A transfer action moves at most one native stack, or one nonstacking item. Bulk operations queue individual transfers; they cannot bypass throttling by requesting an unlimited quantity in one action.
- Queue fairness should prevent one bulk deposit from blocking every other player indefinitely. A simple round-robin of pending player requests is the starting recommendation.
- The scope of the transfer budget for crafting dispatch and automatic output collection needs to be specified alongside those flows; internal transfers must not become an accidental way to bypass the intended simple-tier limit.
- Advanced operation may avoid the simple-tier gameplay throttle, but still needs a configurable technical request/transfer budget.

## Network topology and wiring

Confirmed:

- One controller per network in v1.
- Wire interactions should behave like vanilla electrical wiring. Wires connected to an advanced RSC network appear blue.
- Add a **network-hub** block following the wire-relay interaction model to extend connections between network devices.
- ~~A controller placement that would create a network with two controllers should show a red placement indicator. If placement nevertheless occurs, break the rejected block.~~ Superseded by F02 (October 23, 2026): placing a block never creates a wire, so conflicts are prevented at wire time instead.

Recommended model:

- An authoritative host-side network registry containing stable network and node identifiers, with wire edges exposed through a topology adapter.
- Reuse the vanilla wire-tool interaction and range/connection model where compatible. Do not assume native powered nodes can supply an unpowered data network without custom behavior.
- A controller grants network membership to connected interfaces, terminals, hubs, and drive cabinets. Data routing and electrical supply are distinct concerns even when their wire interactions resemble one another.
- On controller removal, surviving storage is not erased; disconnected providers simply become unavailable through that terminal network.
- Revalidate only affected components on cable changes. A component lacking a controller is disconnected; a component with conflicting controllers is invalid.
- Validate new wire links, because two existing controller networks can be joined by wiring. Conflicting wires are rejected; neither controller is destroyed (F02, decided).
- The reject/break path must run once on the host and cannot duplicate a placed controller or its drop.

## Storage, routing, permissions, and destruction

### Physical providers

An interface reads and changes the connected container's actual inventory. It does not migrate or copy the contents into the controller. Container movement, breakage, and other behavior follow vanilla or the provider mod's rules.

v1 covers eligible vanilla container blocks and workstation adapters; it excludes vehicle/drone inventory providers. All item types are eligible for storage. A normal item being portable in a vehicle is separate from having a network adapter for that vehicle.

Each viewer sees and operates only on providers that their current container access permits. The host rechecks permissions for every transfer. Network topology alone never grants access to a locked or foreign container. Cache/index contents must also be filtered per viewer to avoid exposing inaccessible inventories.

### Digital providers

Confirmed disk capacities, counted in individual items:

| Tier | Capacity |
|---|---:|
| 1 | 1,000 |
| 2 | 10,000 |
| 3 | 100,000 |
| 4 | 250,000 |
| 5 | 500,000 |
| 6 | 1,000,000 |

Disks retain their data and are portable. Their contents are accessible only while installed in a drive cabinet connected to a usable network. Providers preserve exact item state, including quality, durability, modifications, and custom properties.

Implementation recommendation: use durable media identifiers and versioned records, with sparse item records rather than preallocating one slot per capacity unit. A million identical items need not create a million UI entries. Aggregate counters must be wide enough for multiple full disks; native stack limits still apply to transfers.

Confirmed digital RBAC baseline: an owner plus an explicit per-player allowlist, with distinct **deposit, withdraw, craft, and configure** permissions. Physical containers continue to use their native access rules. Host-side checks apply to every operation; inserting a disk does not make its contents public.

**TODO RSC-01 is required before digital storage can ship:** implement that framework with the ownership lifecycle decided under F04 (see below).

### Routing policy

1. Exclude disconnected, unpowered where applicable, inaccessible, filtered-out, and full/nonmatching providers as appropriate to the operation.
2. Apply integer priority **0-100**, with the lowest value preferred.
3. Within equal priority, prefer a provider already holding the matching item.
4. Otherwise choose the first provider with capacity, in a deterministic order.

Every attached storage interface needs a configurable priority field. Drive priority is also needed to implement the requested shared routing policy. Default priority, tie-breaker, filter direction, and extraction ordering are decided under F03 (October 23, 2026).

Rejected or excess items remain at the source. No automatic disposal is included in v1. Different-quality equipment must not merge into a single indistinguishable entry.

### Destruction

- Terminal: owns no stored items, so terminal destruction loses no network contents.
- Storage interface: may lose filters/upgrades randomly; underlying container follows its native destruction rules.
- Drive cabinet: roll survival once per installed disk. Surviving disks drop intact with their data. Destroyed disks and their stored contents are permanently lost.
- Controlled pickup of a disk is distinct from destructive loss. Cleanup must preserve surviving disk records and remove destroyed disk records exactly once.
- Survival probabilities and cabinet pickup are decided under F01/F04 (see below).

## Crafting: native stations first

### v1 manual request flow

1. A player chooses a known recipe and amount in the terminal; the host validates access, effective costs, required connected station, tools, fuel conditions, and output rules.
2. Reserve the required ingredients and target queue capacity. Keep physical ingredients at their source during the five-second confirmation window.
3. Display a five-second countdown with a cancel action. Cancellation before dispatch releases reservations.
4. At the deadline, revalidate the sources, permissions, station, and applicable power state. Dispatch once or return a clear failure without partial item loss.
5. Queue the recipe at a single real compatible station using the native recipe and queue mechanisms. Do not emulate a workbench with an invented generic input inventory.
6. Preserve native time, fuel consumption, quality-dependent cost rules, and required tools. The user maintains fuel; the network does not refuel or fill forge material reserves automatically in v1.
7. Return finished products to eligible accessible network storage using the crafting request's authority, rechecking current permissions, routing filters, capacity, connection, and power. Leave any unaccepted products safely in the station output. Do not collect unrelated manual-job outputs as if they belonged to the request.
8. Persist enough job state to track accepted work and release the claimed-area keepalive when native processing completes. Output awaiting capacity or power must remain recoverable in the native station and must not keep the claim active forever merely to wait for a destination. Retry collection when the station/network is available again.

One request for 100 rounds uses one workbench. A second request may use another workbench. There is no automatic 50/50 split in v1. Recommend choosing an accessible compatible station with queue capacity, then the shortest estimated queue, using stable node order for ties. Station selection and queue order are decided under F06 (below).

Forge crafting uses material already smelted in the selected forge. It must not treat an iron item in a crate as immediately interchangeable with forge iron units. The first forge integration should use existing reserves and native queue validation.

Confirmed outage behavior: an already dispatched native station job continues using its own normal rules and available fuel. The advanced terminal and network remain inaccessible, and network output collection waits until power returns. Do not remove, restart, or refund a native queued job merely because RSC power fails. Requests still in the pre-dispatch countdown are cancelled (F07, below).

### v2 patterns and crafter tiers

Pattern metadata should reference creator identity and recipe identity plus only the parameters needed to identify the intended output. Maintain one versioned creator-stat record per world/player rather than duplicating their entire profile onto every pattern. Refresh relevant records while the creator plays; the last saved record supports offline execution.

Resolve and freeze effective recipe parameters when a job is accepted, so mid-job stat changes do not alter reserved costs or outputs. Persistent progression versus temporary buffs, XP attribution, and offline record failure behavior remain F08.

The author describes Reborn Storage as a multiblock crafter whose CPU blocks increase crafting speed and storage blocks increase pattern capacity, plus larger storage disks. ExtraStorage explicitly offers upgraded autocrafter tiers. Both inform the requested progression, without requiring an exact port of either implementation.

- [Reborn Storage author's description](https://www.curseforge.com/minecraft/mc-mods/rebornstorage)
- [ExtraStorage author's description](https://www.curseforge.com/minecraft/mc-mods/extrastorage)

Recommendation: single-block crafter tiers first, with increasing pattern capacity and dispatch concurrency, for example 8/16/32/64 pattern slots and 1/2/4/8 dispatch slots. These are proposed numbers only. Station adapters do not accelerate native crafting time. More throughput requires more capable orchestration and available real stations. The role of a standalone crafter versus the connected-workbench requirement remains F09.

## Keeping an unattended base active

Confirmed starting policy: **keep the controller's claimed area active only while accepted crafting jobs remain**. No wall-clock catch-up after the host closes the game. Keepalive must not grant access to a container or override the agreed power rules.

Installed Assembly-CSharp inspection found `ChunkManager.AddChunkObserver` and `RemoveChunkObserver`, with arguments controlling visual-mesh construction and an entity destination. This is an implementation lead, not proof that an observer alone sustains native workstation, electricity, or entity updates correctly.

Initial prototype requirements:

- Register one host-side residency request for the owning claim while jobs are active; avoid forcing remote clients to render that area.
- Cover the actual configured claim bounds, including boundary chunks. Deduplicate overlapping requests and reference-count jobs/networks.
- Determine which simulation/update services must run in addition to residency. Do not invent a fake player until actual API behavior is understood.
- Test native time, forge fuel/materials, workbench queues, electricity, and save/load while all players are away.
- Release observers/residency requests on completion, world shutdown, invalidated jobs, and controller removal; reconstruct only valid unfinished requests after loading.
- Machines outside the claim and claim/controller removal are decided under F10 (below).

| Approach | Benefits | Costs and risks | Current status |
|---|---|---|---|
| Job-scoped claimed-area activity | Preserves native station inventories and progression; least duplicated crafting logic | Resident chunks and potentially additional simulation consume resources; update coverage and cleanup must be verified | Chosen starting approach |
| Selective native station progression without full-area activity | Potentially smaller retained world footprint; keeps station semantics | Requires suitable hooks and careful handling of unavailable inventories, power, and saves | Possible later optimization |
| Detached background simulation | Work can scale independently of resident world regions | Must reproduce costs, fuel, power, and outputs; reload reconciliation and compatibility are substantially harder | Deferred alternative |

A land claim supplies the bounds and ownership context. This plan does not assume that placing a vanilla land claim itself keeps all required systems active.

## Modular implementation boundaries

These are proposed responsibilities, not promises of a large plugin framework:

| Module | Responsibility and extension point |
|---|---|
| Core / NetworkRegistry | Stable IDs, network membership, one-controller validation, lifecycle |
| Topology | Vanilla wire integration, connection changes, wire appearance, network-hub |
| Storage | Physical-container and disk providers; capacity and exact item identity |
| Access | Native container permission adapter; digital owner/allowlist with separate deposit, withdraw, craft, and configure permissions |
| Routing / Transfers | Filters, priority, deterministic selection, reservations, throttle, host commits |
| Persistence | Versioned disk records, request identifiers, recovery journal, migrations |
| Power | Native electrical supply adapter and configurable device consumption |
| Recipes / Stations | Effective recipes, station adapters, queue access, creator-stat service |
| Crafting | Manual job dispatch in v1; pattern planning/scheduling added in v2 |
| Residency | Claim bounds, job-scoped activity, observer lifetime and cleanup |
| Presentation | Vanilla-like XUi terminal, configuration screens, localization, input bindings |
| Content | XML blocks/items/recipes/progression, icons/models, balance configuration |

Prefer registered providers and station capabilities over hardcoded lists spread through UI or network code. Host logic owns mutations; clients send intent and display authorized state. Do not publish or redistribute game assemblies in a Nexus package.

## Scale, performance, and developer tools

Chosen primary benchmark profile: **24 storage interfaces, two terminals, two drive cabinets, three players, one active claimed base**. This is a test target, not a hard gameplay limit. The separate six-player support requirement remains; repeat contention/correctness checks with six clients.

Digital capacity, number of distinct stored item states, and visible UI entries are separate measures. Include duplicate resource stacks and individually distinct equipment in the benchmark rather than treating every stored item as a separate network record.

Recommended starting tools, accepted in principle by the user:

- Disposable development worlds and full save copies before destructive/recovery scenarios.
- Structured host logs with operation IDs, provider IDs, and concise rejection reasons.
- Read-only debug commands for network topology, effective access, capacities, reservations, power, and active job/claim counts.
- A small bounded transfer/job journal for diagnosis and restart reconciliation; no automatic restoration that duplicates legitimate transfers.
- An owner/admin disk-export path and versioned save migrations before public release.
- Focused automated tests for routing, item identity, throttling, job transitions, and serialization; in-game tests for the native integrations.

Product priority order (approved October 23, 2026, F11): inventory correctness and current access rules; dependable centralized storage; clear UI; modular maintainability; progression balance; automation breadth. Safety checks are part of a working storage feature, not an optional polish pass.

## Implementation milestones

| Milestone | Scope | Verification |
|---|---|---|
| P0: feasibility | Native wire tool/data links, permission checks, one container transfer, disk identity/persistence, manual station queue, job-scoped claim activity | Record supported APIs and unresolved constraints on 3.3.0 b18 |
| P1: first playable storage | Simple controller, interface, network-hub, terminal, favorites/sort/deposit matching, shared two-transfer budget | Normal three-player profile plus six-player contention; no duplication or unauthorized inventory access |
| P2: advanced storage | Advanced controller/power, cabinet, six disk tiers, RBAC minimum, destruction policy, progression XML | Portable media preserve data; outages block access; deterministic mixed-provider routing |
| P3: v1 crafting | Manual workbench/forge/campfire dispatch, five-second countdown, one station per request, accepted-job residency | Correct queue/time/fuel behavior, cancellation before dispatch, return from an empty base, save/restart |
| P4: v1 release preparation | Original assets, instructions, configurable balance, export/recovery tools, packaging | Full v1 acceptance scenarios and Nexus-ready package; publishing handled separately |
| P5: v2 | Creator-bound patterns, tiered crafters, advanced cancellation, optional vehicle/wireless features | Detailed design and scope decision before implementation |

P0 establishes crafting and residency feasibility early even though P1 centers on storage. No existing Project-Coruscant files are changed for this project.

## TODO register

- [ ] **RSC-01 (release blocker for disks):** implement the confirmed owner-plus-explicit-player-allowlist RBAC with separate deposit/withdraw/craft/configure permissions; finish ownership transfer, offline identities, and default-deny behavior when lifecycle policy is unresolved.
- [ ] **RSC-02:** add priority 0-100 configuration (default 50) and deposit-only allow/block filters to every storage interface and drive provider (F03 decided).
- [ ] **RSC-03:** confirm exact Advanced Engineering and Wiring 101 unlock table, recipes, and player-facing progression text.
- [ ] **RSC-04:** prototype vanilla-style data wires without requiring power for Simple Storage Control, advanced blue appearance, and relay-like network-hub.
- [ ] **RSC-05:** reject wires that would join two controllers (host and remote-client paths); put any two-controller network that still arises into a Conflict state (F02 decided).
- [ ] **RSC-06:** prototype native permission checks and per-viewer indexing for all eligible vanilla container types.
- [ ] **RSC-07:** implement the simple-tier two-transfers/second budget with round-robin fairness and player-first scheduling, and the advanced-tier technical cap (F12 decided).
- [ ] **RSC-08:** implement portable disk identity, exact item serialization, capacities, versioning, and same-world versus cross-world policy.
- [ ] **RSC-09:** decide and implement survival probabilities and exactly-once cleanup/drop behavior for destroyed media and interface upgrades.
- [ ] **RSC-10:** define watts per device, connection limits, and power propagation; preserve dispatched native jobs during outages and suspend advanced network output collection until power returns.
- [ ] **RSC-11:** define manual-crafting actor stats, XP, queue selection, and countdown disconnect/failure behavior; implement the confirmed return-to-accessible-storage flow with safe station-output fallback.
- [ ] **RSC-12:** validate forge internal reserves and native queues without adding automatic smelting/fueling.
- [ ] **RSC-13:** prototype job-scoped claimed-area activity, update coverage, ownership/claim changes, cleanup, and restart reconstruction.
- [ ] **RSC-14:** measure the selected small-base profile and test six-player correctness separately.
- [ ] **RSC-15:** implement diagnostic commands, bounded journal, disk export, and development-world recovery procedure.
- [ ] **RSC-16:** build the terminal for keyboard/mouse; gamepad is not promised for v1 (F11 decided).
- [ ] **RSC-17 (v2):** design minimal creator-bound patterns with persisted latest-known stats and offline behavior.
- [ ] **RSC-18 (v2):** design crafter tiers and clarify standalone execution versus connected-workbench requirements.
- [ ] **RSC-19 (v2):** design full cancellation, dependency preview, job UI, and source lookup.
- [ ] **RSC-20 (v2):** scope vehicle adapters, wireless, and more complex networks independently.
- [ ] **RSC-21:** prepare original assets, metadata, installation instructions, and a package for eventual Nexus distribution.

## Decisions from P0 findings (October 19, 2026)

These follow the code-reading findings in [P0-FINDINGS.md](P0-FINDINGS.md).

- **Unlocked containers:** follow native access exactly. Any network user can reach an unlocked container, as they could in person. Rationale: ACCESS-01 says to follow native access, and a stricter rule would invent a second permission system for physical storage.
- **Crash guarantee (SAVE-02):** accepted. State is consistent after a clean save or exit. After a crash, physical containers (saved with chunks) and RSC data (our own file) each revert to their own last save, so recent physical/digital moves may be lost or duplicated. Rationale: the game offers no shared transaction. Mitigation: save RSC data right after `World.Save` and keep the bounded journal.
- **Residency:** keep job-scoped claim loading even if native workstation catch-up is confirmed. Rationale: outputs are collected promptly, and players see current state.

## Decisions for P1 (October 23, 2026)

Accepted by the project owner after the P0 in-game run. SPECS.md carries the resulting requirements.

- **Wiring rules (P0 follow-up):** only a controller may have a vanilla parent (generator, battery, relay). Every other RSC block may only be wired from an RSC block, and RSC blocks may only have RSC children. Rationale: the network stays a clean, storage-only branch of the wire tree, it never becomes a power-distribution path for vanilla devices, and blue wires mean exactly one thing.
- **F02 - Network conflicts:** reject any wire that would put two controllers on one network, on both the host and the remote-client package path (already prototyped). Re-wiring a branch to another network is allowed when the result has at most one controller; access is rechecked on the next transfer (NET-05). The placement indicator and break-the-controller rule are dropped, because placement never creates a wire. Safety net: if a two-controller network still appears (old save, multiplayer race), both controllers enter a Conflict state that blocks storage access until a wire is removed; nothing is destroyed or dropped. Rationale: no block or item loss, one rule, matches the prototype.
- **F03 - Routing:** priority 0-100, default 50, lower preferred. Deposits go to the lowest number first; within equal priority, a provider already holding the exact item wins; remaining ties use a fixed node-position order. Filters (allow list or block list per interface) control deposits only; withdrawals see every accessible provider. Withdrawals take from the highest number (least preferred) first, with the same fixed tie order. Rationale: predictable, familiar to Refined Storage players, empties overflow first, and avoids "visible but not withdrawable" items.
- **F11 - Priorities and input:** the product priority order above is approved. v1 targets keyboard and mouse; gamepad is not promised, and any navigation the vanilla UI gives for free is a bonus. Revisit after v1.
- **F12 - Transfer budget:** one transfer is one move out of one source slot, up to a full stack, whatever the count. Deposit matching counts each stack moved. The simple controller allows 2 transfers/second (configurable), shared by everyone on the network; players are served round-robin; crafting and internal moves (P3) use the same budget with player requests first. The advanced controller has no gameplay limit, only a configurable per-network technical cap, starting at 20 transfers/second, finalized by the P4 benchmark. Rationale: easy to explain, keeps the simple tier a real progression step, and the advanced tier cannot stall the server.

## P1 implementation notes (October 23, 2026)

Choices made while building the container provider and transfer service. They follow the accepted decisions; change them here if they turn out wrong in play.

- **Which containers an interface serves:** every container in the six blocks touching the interface (multi-block containers resolve to their parent block). A container touching two interfaces counts once. Priority and filters are per interface, so all containers on one interface share them.
- **Eligible containers:** only player-placed containers (`TileEntityComposite.PlayerPlaced`). This keeps the network away from unopened loot and from loot that respawns when a touched world container is emptied. Workstations are excluded; they get their own adapters in P3.
- **Player slot locks** are respected: a locked slot is never filled or emptied by the network.
- **Withdraw size:** one request moves at most one stack. Each container slot it draws from is one transfer; on the simple tier a request may stop early at the budget and report it.
- **Interface settings file:** priority and filter are saved per interface in `<save>/RefinedStorageControl/nodes.dat` (versioned, with a `.bak` of the previous good copy), written right after each world save. Unreadable files are renamed with an `.unreadable-<time>` suffix and the world starts with defaults instead of overwriting them. Removing an interface block clears its settings. A container touching several interfaces uses the settings of the first interface in fixed position order.
- **Configuring:** `rsc net config/priority/filter` on the host console for now; per-player configure permission arrives with the terminal UI. Filter names are exact item names and are validated against the game's item list.
- **Round-robin scheduling:** bulk and backpack deposits queue one request per source slot; the host drains the queue every frame, players taking turns, at each network's budget rate. Single withdrawals run immediately and report when the budget stopped them.
- **First terminal UI (host only):** pressing E on a terminal opens a window with the network's items (search, pages; left click takes a stack, right click takes one) above the player's backpack (click a slot to store it; Store matching / Store all). Pressing E on an interface opens its priority and filter settings (filter built from the held item). Blocks use the `BlockRscNode` class, which keeps the vanilla powered tile entity.
- **Console front end:** `rsc net list/deposit/withdraw` drives the service until the terminal UI exists. Endpoints are containers, not player inventory; player-inventory transfers come with the terminal's network packages.

### Terminal view options (October 23, 2026)

- **Categories:** All, Resources, Weapons & Ammo, Tools, Food & Medical, Armor & Clothing, Building, Science & Books, Other, mapped from the vanilla item `Group` values (crafting-menu variants such as `CF…`, `TC…`, `adv…` included). The category button skips categories with nothing in them.
- **Sort:** Name, Count or Quality, with name then quality as tie-breakers so the order is stable between refreshes.
- **Favorites:** per player, stored on that player's machine (`<user data>/RefinedStorageControl/favorites.txt`) and shared across worlds. A favorite covers every variant of an item and always sorts first. Toggle "Mark favorites", then click items; click the button again to go back to taking items.
- The category and sort choice persist while the game runs; the logic lives in the pure `Source/View/` module with tests.

### Co-op clients (October 23, 2026)

- A client's backpack is owned by the client, so items travel in packages. **Store:** the client removes one stack from its backpack and sends it; the server deposits what fits and returns the rest, which goes back to the same slot when free. **Take:** the client asks only for what fits in its backpack; the server removes it from the network and sends it; anything that no longer fits is dropped at the player's feet.
- The server re-checks every request: the player must be within 8 blocks of a real terminal or interface, and native container access, in-use and power rules apply as for the host.
- Each client has one store in flight; a budget refusal returns the stack and retries the same slot after 0.3 s, so clients share the budget roughly in turn. The host's own bulk stores use the round-robin queue.
- Trust model: like vanilla containers, the server accepts the client's description of the stack it is storing. A modified client could create items; this is the same exposure vanilla co-op already has.
- Known gap: if a client disconnects while a stack is in flight, that one stack can be lost.
- Interface settings for clients: the window asks the server for the current settings and sends changes; the server validates item names and ranges and answers with the stored result.

## Decisions for P2 (decided October 23, 2026)

Accepted by the project owner. All numbers are configurable defaults to tune after playtesting.

- **F01 - Balance:** Wiring 101 gates of 25 (simple parts), 55 (advanced controller and parts) and 55/60/70/80/90/100 (disks 1k-1m). Six disks per cabinet. Power: advanced controller 10 W, interface 2 W, terminal 3 W, drive cabinet 5 W, hub 0 W (a 24-interface, 2-terminal, 2-cabinet base draws about 74 W). Destruction: each disk in a destroyed cabinet survives with 50% chance; a destroyed interface loses its filter settings with 50% chance. Rationale: gates follow existing electrical progression; power is a real but mid-game cost.
- **F04 - Media:** disks are bound to their world (contents live in that world's save and item ids differ between worlds); in another world a disk shows "data unavailable". A cabinet can be picked up only when empty. Rationale: no corrupted cross-world items, no pickup exploits or accidental loss.
- **ACCESS-04 - Ownership:** owner is the first player to insert the disk blank; inserting or removing never changes ownership. The owner can transfer to an allowlisted player; the host can reassign any disk by console command. The allowlist works while the owner is offline. New allowlist entries get deposit + withdraw; craft and configure (including editing the allowlist) are granted separately. Rationale: predictable ownership, owner stays in control, admins can recover abandoned disks.

### P2 implementation notes (October 23, 2026)

- **Build order:** (1) disk store, save file, disk items, cabinet block, power values; (2) cabinet window to insert/remove disks and manage owner/allowlist, host and co-op; (3) disks as providers in deposit/withdraw routing with ACL and power checks; (4) destruction survival rolls, empty-only cabinet pickup, interface filter loss; (5) recipes and Wiring 101 gates.
- **Disk identity:** a disk item carries `rsc.disk` (disk id) and `rsc.world` (world id) in native item metadata. A blank disk has neither; its record and owner are created on first insert. Contents live in `<save>/RefinedStorageControl/disks.dat` with the cabinet slot map; the file's world id is what binds disks to the world.
- **One slot per disk:** the store refuses to install a disk that is already installed anywhere, so a stale copy of a disk item cannot duplicate its contents. Destroyed disks lose their record for good.
- **Ownership transfer:** the previous owner stays on the allowlist with the default deposit + withdraw.
- **Shared save handling:** interface settings and disks both use the .tmp/.bak/.unreadable pattern in `RscSaveFile`.
- **Cabinet window (step 2):** E on a drive cabinet shows its six slots, the selected disk's tier, use, owner and your access, its allowlist with Deposit / Withdraw / Craft / Configure toggles, "Remove from list", "Make owner" (owner only) and "Add player" (known players of this world, default deposit + withdraw), and the backpack (click a disk to insert it into the selected slot or the first free one). Works for the host directly and for co-op clients through `NetPackageRscCabinet` / `NetPackageRscCabinetState`; a refused client insert sends the disk straight back.
- **Who may do what at a cabinet:** anyone in reach may insert a disk into a free slot; a blank disk becomes the inserter's. Taking a disk out and editing its allowlist need the owner or Configure (ACCESS-04: Configure includes editing the allowlist; the access list now enforces that). Making someone else the owner needs the owner. A cabinet works without power or a network; disks only store items on a powered advanced network (step 3).
- **Refused disks:** a disk from another world ("data unavailable") or one whose data was destroyed cannot be installed.
- **Host tools:** `rsc disk list` and `rsc disk owner <diskIdPrefix> <player>`.
- **Disks as storage (step 3):** installed disks join deposit/withdraw routing next to containers through one `StorageProvider` abstraction. Disks count only on an **advanced, powered** network (PROG-05, PWR-02); on a simple network they are ignored. Per player: seeing a disk's items and taking them need **Withdraw**, storing needs **Deposit** (owner has everything). Capacity counts individual items; a withdrawal from a disk is one transfer. A disk stores only exact item keys; withdrawals rebuild the exact item from the key (quality, durability, mods, metadata). Items whose type no longer exists stay recorded but are hidden.
- **Cabinet priority and filter:** a cabinet has its own priority and deposit filter, applying to all its disks, edited through the same settings window as interfaces ("Priority and filter" button in the cabinet window) or `rsc net priority/filter` on the cabinet. Fixed tie order: cabinet position, then slot.
- **Destruction and pickup (step 4):** a cabinet destroyed by damage, an explosion or a collapse rolls each disk once (50% survival); survivors drop intact with their data, the rest lose their records for good. The slot map is cleared before anything drops, so a repeated event cannot drop or delete twice (DISK-06). Every other removal (pickup, admin tools) drops all disks intact. RSC drops last one hour instead of the vanilla 60 seconds.
- **Empty-only pickup (DISK-09):** pickup of a cabinet with disks shows "Remove the disks first". The host checks the store directly; a client asks the server ("Checking the cabinet... try again" on the first attempt, answer trusted for 5 s). If a stale answer still lets a loaded cabinet through, the server drops its disks intact.
- **Settings after destruction (DISK-05):** interface and cabinet settings are tied to their position. When the block is destroyed they are kept for a block rebuilt on the same spot, but the deposit filter is lost with 50% chance; priority is kept. Picking a block up clears its settings, so a block placed there later starts from the defaults.
- **Recipes and gates (step 5):** every RSC block and disk has a workbench recipe from existing materials (forged iron/steel, electrical and mechanical parts, scrap polymers) tagged `learnable`. Wiring 101 unlocks hub, interface and terminal at 25; the simple controller at 25 **and** Advanced Engineering 2; the advanced controller at 55 **and** Advanced Engineering 5; the drive cabinet and 1k disk at 55; disks 10k/100k/250k/500k/1m at 60/70/80/90/100. The "and" is one `RecipeTagUnlocked` effect with an Advanced Engineering requirement. The Wiring 101 page lists them as "Storage Network" (25), "Powered Storage" (55) and one entry per larger disk. Amounts are first-pass balance in `Mod/Config/recipes.xml`.
- **Known gap:** damage a remote co-op client deals with their own tools may be applied on the client, in which case the server only sees the block disappear and treats it as a plain removal (disks drop intact, settings cleared). Zombie, explosion, collapse and host damage run on the server and use the rolls.

### P4 implementation notes (October 24, 2026)

- **Stacking fix:** the game stamps a clock-based seed on every new item and ignores it when stacking. Storage keys now leave the seed out for stackable items, so crafted or looted batches merge; unstackable gear keeps it. Disk entries saved under the old keys are merged on load.
- **Settings file (MOD-03):** `Settings.xml` in the mod folder sets the transfer rates, disk survival and filter loss chances, crafting countdown, largest request, drop lifetime and journal size. Bad values fall back to defaults with a log warning; the host's values govern. Watts, recipes and unlock levels stay in the game XML.
- **Journal (SAVE-03):** transfers, disk installs/removals/ownership, destruction, crafting and admin commands go to the game log and to a bounded journal: in memory for `rsc journal`, and on the host appended every few seconds and at each save to `<save>/RefinedStorageControl/journal.log`, rotating to `.1`. It is a record only and is never replayed.
- **Disk export (SAVE-03):** `rsc disk export <id|all>` writes a readable, tab-separated record of a disk (owner, access list, location, items with exact keys) to `export/`. Nothing imports it automatically, so it cannot duplicate items. It is a host/admin command for now; an in-window export for owners can follow if wanted.
- **Craft inputs and the transfer rate (PROG-04):** each source a craft dispatch takes from now counts as one transfer on the network budget. Dispatch is one step, so it may go past the rate; later transfers then wait for the window. Output collection already used the budget.
- **Final names (approved October 24, 2026):** Storage Controller, Advanced Storage Controller, Storage Relay, Storage Interface, Storage Terminal, Drive Cabinet, each with a description; disks are 1K-1M Storage Disk. Internal block names dropped "Proto" (`rscControllerSimple`, `rscControllerAdvanced`, `rscHub`, `rscInterface`, `rscTerminal`, `rscDriveCabinet`); disk item names are unchanged. Worlds with the old dev blocks lose them, so testing restarts on a new world (ENV-04).
- **Icons and models (October 24, 2026):** `Tools/Art/rsc_art.py` builds all seven models in Blender from primitives (dark steel case, steel corner posts, one accent colour per component: controller cyan, advanced controller deep blue, relay teal, interface amber, terminal green, cabinet purple, disks by tier) and renders the 160 px inventory icons, previews and a lineup. Blocks and disks now use these icons, as do the Wiring 101 entries. Placed blocks still show the relay model: in-game models need a Unity asset bundle (no Unity on this machine); the FBX files in `Art/Models` are ready for that step.
- **Block models (October 24, 2026):** `Tools/Unity/BuildBundle.ps1` exports the Blender models and builds `Mod/Resources/rsc.unity3d` with Unity 2022.3.62 in batch mode (the game is 2022.3.62f2; the editor here is f3, same release). Each block prefab has its pivot at the block centre (the game places model blocks there for every rotation), so the model stands on y = -0.5; it has its `T_Block`-tagged box collider on the prefab root (the game traces a hit back to its block through the root). Bundles store tags as indexes into the building project's tag list, which do not match the game's, so `BlockRscNode` also sets the `T_Block` tag by name whenever a model is activated and a `WireOffset` child near the top where wires attach. Materials are Unity Standard, rebuilt from the Blender material names. `blocks.xml` points each block's `Model` at `#@modfolder:Resources/rsc.unity3d?Assets/RSC/Prefabs/<block>.prefab`; shape, wiring and power stay as before. Needs an in-game check: which way the front faces when placed, height offset, collision and the wire point.
- **Docs:** the README covers install, settings, backup and recovery, update and uninstall. A shorter `README.txt` ships in the package, and `Release/NEXUS.md` is a page draft (not published).

## P3 decisions (accepted October 24, 2026)

- **F05 - Stats and XP (CRAFT-10):** a terminal request uses the requesting player's current effective stats, frozen at dispatch: recipe unlocks, quality tier, and perk effects on ingredient cost and craft time. The requester receives the crafting XP as items complete; if they are offline it is banked and granted at their next login. This matches what they would get crafting at that station by hand.
- **F06 - Station and queue (CRAFT-11):** pick the accessible compatible station with a free queue slot and the shortest estimated remaining queue time, ties in stable position order. One request uses one station. A terminal job is appended behind jobs already queued, including manual ones, and never reorders a station's queue. A requester who disconnects during the countdown has the request cancelled; nothing is consumed.
- **F07 - Power during the countdown (PWR-05):** losing network power cancels any request still counting down, releases its reservations and tells the player. Dispatched jobs carry on natively (PWR-03).
- **F10 - Claims (RUN-05):** the network works anywhere; a land claim is needed only for keeping the base active while players are away. Keepalive covers the claim area containing the controller, only while accepted jobs remain. A station outside that claim still works while players are nearby but is not kept active. If the claim or controller is removed while jobs run, dispatched jobs continue under vanilla rules, keepalive stops, and outputs stay in the station for manual pickup.

### P3 implementation notes (October 24, 2026)

- **Which stations a network uses:** a player-placed workbench, forge or campfire in the six blocks touching an interface, the same rule as containers. The chemistry station and the cement mixer were left out of v1 and work the same way since December 31, 2026. Stations of other mods are left out.
- **Terminal craft mode:** a Craft button on the terminal switches the top grid to recipes the connected stations can make and the player has unlocked; each cell shows how many crafts are possible right now (0 is shown dimmed). Pick a recipe, set the amount (1-999, or Max), press Craft; a countdown with Cancel follows. Search, category and sort work as in storage mode.
- **Where ingredients come from:** the workbench and campfire take them from network storage the requester may craft from: containers by native access, disks by their **craft** permission. Modded items are skipped, as at a station. The forge takes them only from its own input and smelted materials, as it does when used by hand.
- **Reservations:** a countdown reserves the planned network items, forge materials and one queue slot; other requests plan around them. Taking items out by hand is not blocked; if that leaves the request short at dispatch, it is cancelled with "missing ...".
- **Dispatch:** after five seconds everything is checked again (player present, power, station, tool, fuel, queue room, not in use, ingredients). Inputs are found first and then taken all at once, and the queue entry is written in the same step, so a failure takes nothing. A station in use by a player at that moment cancels the request.
- **Native queue entry:** the entry is built like the crafting window's own (requester's tier, ingredient counts, craft time and output count), appended behind every queued job. A fuelled station with fuel is lit, as queueing by hand does. Its crafter field holds a job tag instead of a player id.
- **Attribution and XP:** the station records each finished craft against its crafter field, so job tags keep terminal jobs apart from players' own crafting (a small patch stops the station merging the two). Each second the host moves a job's records into its job: items owed to storage and XP banked for the requester, which is sent to their client (or granted to the host) when they are online.
- **Collection:** owed items go from the station output into storage the requester may deposit to, at the network's transfer rate. Without power, connection or room they wait in the output. A job ends when its queue entry is gone and nothing is owed; items a player took from the output by hand are no longer owed.
- **Keepalive:** at dispatch the job records the land claim whose area holds both the controller and the station. While its queue entry remains, a chunk observer at that claim block (no mesh, no client) keeps the claim area loaded; one observer per claim, released when no queued job needs it. Jobs without such a claim run while players are nearby.
- **Controller or claim removed:** the job is dropped. Its queue entry and records are handed to the requester's player id, so the station gives them the XP on their next visit; finished items stay in the output.
- **Saved state:** `<save>/RefinedStorageControl/jobs.dat` (+ `.bak`) holds dispatched jobs and banked XP, written after each world save. Countdowns are not saved (they have taken nothing).
- **Diagnostics:** `rsc craft jobs` lists countdowns, jobs, keepalive claims and banked XP.
- **Known gaps:** perks are read from the host's copy of the requester; co-op needs a check that it matches the client. Cancelling a terminal job at the station by hand refunds its inputs to that player, as for any queued craft.

## Remaining decisions

### Wire network decision (December 28, 2026)

The owner found the conduit redundant beside the game's wires and retired it; WIRE-01..10 in SPECS replace the
decision below. Accepted choices:

- Wires join all storage blocks. The controller is the only bridge between normal power and the network; a dock
  on its own may keep normal power.
- The relay stays. Storage wires are violet, and their flow stops on power loss.
- They are visible only with the wire tool, like the game's own. A visible, pipe-like connection routed through
  placed "string" points is an idea for later.
- Reach is 15 blocks everywhere, and storage blocks can be clicked in either order.
- Conduits stay in the world after the switch, because other blocks may rest on them.

The game's wire tree is the only record of the network, so nothing has to be kept in step with it, and
blocks that are not loaded still count. The cost is one parent per block: a loop is impossible, and removing a
block separates everything wired after it.

### Conduit branch decision (October 24, 2026)

The owner authorized implementing [CONDUIT-PROPOSAL.md](CONDUIT-PROPOSAL.md)
on `design/storage-conduits`. New worlds use one-voxel adaptive salvage cable
trays with six-face adjacency, world-axis capping and loop support. Mere device
adjacency never connects. Relay IDs remain as optional junction/inspection nodes.
Advanced controllers retain vanilla power inputs and take their component's
aggregate native load; RSC data wires are removed in conduit mode. Simple-tier
transfer behavior and existing storage/crafting/access rules remain unchanged.

Existing RSC saves select legacy mode until explicit local-host conversion.
Connection mode is persisted before idempotent native-wire cleanup; no disks or
inventory are recreated. Preview/confirmation requires finished terminal work,
loaded known networks and a valid conduit graph. Whole-save backup rollback is
required. Never-wired unloaded devices cannot be enumerated by the loaded index.

The first integration uses loaded-node indexing and denies uncertain chunk
frontiers; it adds no keepalive. Normal local conflict placement/face enabling is
rejected. Concurrent native placement can still create Conflict; it is retained
and denies access rather than refunding/destroying blocks. Recipe costs are
provisional. Native power allocation, co-op, migration and performance remain
runtime acceptance gates: see SPECS CON-01..10/A16..A24 and the test guide.

This changes the branch's connection system; it does not approve automation,
wireless scope or close F08/F09/F12. The salvage art changes that preceded this
branch are retained. No public release or push is implied.

Owner-requested placement/fit correction (October 24, 2026): override inherited
relay `StabilitySupport=false` and `HandleFace=Bottom` on RSC blocks. Use centered
1x1x1 root colliders for all six placement faces. Main controller/interface/
terminal/cabinet housings now have exact voxel envelopes and six face-centered
receiving pads; conduit arms reach each boundary. Keep native structural limits,
compact relay art, item IDs and the existing six-face data graph. Blender checks
voxel bounds and Unity validates six flush connector faces before building.

These are refinements, not another round of the original 36 questions. Accepted choices above stay accepted.

- **F08 - Creator stats for v2:** persistent progression only, or temporary buffs too? Who receives XP? What happens if the creator's saved profile becomes unavailable?
- **F09 - Crafter tiers:** are increasing pattern slots and dispatch concurrency sufficient, or is a multiblock desired? What work may a standalone crafter perform while preserving the connected-workbench requirement?

## Acceptance checklist

- [ ] Two players competing for the last item cannot over-withdraw; verify six-player contention as well.
- [ ] Each viewer sees only inventory they may currently access; revocation invalidates later transfers.
- [ ] Full storage and rejected filters never consume the unaccepted source items.
- [ ] The simple controller enforces two stack transfers per second across users and bulk deposits.
- [ ] Priorities, matching-stack preference, exact equipment variants, and six disk capacities behave consistently.
- [ ] An unpowered advanced controller cannot expose usable network storage access.
- [ ] Digital owners can grant deposit, withdraw, craft, and configure independently; physical-container access remains governed by native rules.
- [ ] Finished request products return only to currently accessible eligible storage; full storage leaves them safely in station output.
- [ ] RSC power loss does not stop or duplicate dispatched native station jobs; advanced output collection waits for power and resumes safely.
- [ ] Removing a terminal/controller does not erase independent physical containers or surviving disks.
- [ ] Destruction rolls each disk once and permanently removes only destroyed disk contents.
- [ ] A five-second pre-dispatch cancel leaves no consumed ingredients or stranded reservations.
- [ ] Manual workbench, campfire, and forge jobs preserve native requirements, time, and user-maintained fuel.
- [ ] Two requests may use two stations, while a single request remains on one station.
- [ ] Job-scoped claim activity sustains accepted jobs and releases resources at completion.
- [ ] Host shutdown stops time; save/reload does not duplicate ingredients, outputs, media, or claim observers.
- [ ] Selected three-player scale profile works within measured budgets; six-player support is verified separately.

Validation status: documentation, installed XML, and selected assembly methods inspected. No runtime prototype, playtest, or implementation tests have run.

## M1 first increment: inspection and device names (October 24, 2026)

The owner requested work on the other roadmap improvements after confirming
conduit placement/model fixes. Start M1 on design/storage-conduits with local
inspection and names; do not call M0 closed or start bulk restock mutations.
The naming recommendation is adopted for this increment: native build/claim
permission at the block, plus Configure on every installed disk for cabinets.
In unclaimed space vanilla allows building; naming does not establish ownership.
An empty cabinet requires the same native permission and no disk grant.

Use an Inspect window for all six RSC roles. Keep normal terminal/interface/
cabinet E actions and add hold-E Inspect. Show current host topology/controller,
node-role counts, conduit capped faces and actionable readiness/power reasons.
No inventory read is necessary. Refresh explicitly instead of adding an unmeasured
polling loop. Snapshots may become stale; every rename checks current reach,
block and authority. Remote reply sequence IDs prevent late replies crossing
windows or overwriting a newer refresh. Renaming only alters presentation.

NodeConfig gains Label and WithRouting/WithLabel operations. nodes.dat v2 adds
one string per node; v1 remains readable. Existing host/client/console routing
writers preserve the host label. All removal paths clear labels while preserving
previous routing destruction rules. Back up before downgrading to an older DLL.
Cabinet labels are redacted unless the viewer may configure every installed disk.
No container alias or private contents/owner data is included in this projection.

Built and tested: 411 pure checks, mod compile and XML validation. Tests cover
name normalization/rejection, name-only configs, reset/routing preservation,
v1-to-v2 migration and duplicate default-entry rejection. Native UI, permissions,
save lifecycle and real co-op need gameplay verification; follow M1-TEST-GUIDE.md.
M1 is partial: terminal Network panel/session history, attached-container aliases,
provider-specific diagnostics and aggregate transfer results remain next.

## M1 second increment: terminal network diagnostics

After committing inspection/names as b778ddd, the owner authorized continuation.
Add explicit Storage/Craft/Network tabs. Devices and Providers have six-row,
host-built pages; the Disconnected view keeps session-only node kind/position.
Take an initial device observation on terminal open, refresh on tab/page/actions,
and pause stock/recipe polling while Network is selected. Do not add a diagnostics
polling timer without benchmark evidence. Providers share CollectProviders with
transfers so physical deduplication and the serving interface stay consistent.

Limit observed identity snapshots/history to 512 devices. On larger components
show an incomplete notice, skip provider inspection and avoid new missing-device
inferences. History is public metadata only, survives tab changes and clears on
close; coordinate reuse is not a durable identity for any inventory/authority.
Six page rows may each scan one authorized provider's inventory; this is not a
promise of bounded per-item work or measured runtime performance.

Use current permission/in-use/network checks before reading stock. Deposit-only
disk users get no quantities, capacity, owners or private cabinet names. Show
withdrawable variants/items separately from deposit readiness. Full/filtered
statuses use the held item's exact key when provided; filters never suppress
otherwise valid withdrawal quantities. Without a probe, no-writable-room means
all writable slots lack empty/partial stacks. In-use providers and slot-locked
container stacks are also removed from normal usable-stock listing, aligning
with actual withdrawal paths. Settings details follow naming authority.

Build evidence: 421 automated checks pass, including session history bounds,
reconnection, incomplete membership, reset, and disconnected graph projection.
All native UI/provider ACL/in-use/power tests and actual co-op are still pending.
Next M1 increments: container aliases and aggregate transfer results. M0 gates
remain open and no M2 bulk transfer feature has started.

## M1 implementation complete: final increment

The owner requested "finish m1". All VIS requirements are now built, with runtime
acceptance still pending. Container aliases are edited through the attached
interface's Inspect window and share the device name validator. Native storage
access controls disclosure; storage access plus native build permission and no
native in-use lock control editing. Every request checks current interface role,
reach, adjacency and authority on the host. Native container names remain untouched.

Use a separate aliases.dat (RSCA v1) rather than storing labels in vanilla tile
entities or mixing them with device routing configs. Position/block name locate
a record; a persisted random edit token and native composite add/remove hooks
keep stale editors and replacement blocks from inheriting it. Unload preserves
aliases. Resolve multi-block containers through the existing provider adapter;
shared-interface discovery still uses one physical provider. Keep the existing
whole-save/cross-file crash limitation explicit; these tokens are not M5/M6
transport or durable controller identities.

Terminal transfers now produce host-derived receipts. Bulk requests capture each
selected stack's count/key and wait/retry within the existing budgets. A source
changed before its turn is skipped and counted as unmoved; closing or leaving
reach cancels queued host work, and the client cancels unsent lines. Return paths
remain unchanged, including the known M0 in-flight disconnect gap. A returned
budget-limited stack is retried only if its original slot still holds the exact
expected stack/count; otherwise finish that line as unmoved. No other inventory
action starts during a pending deposit. No automated inventory retries are added
beyond the pre-existing budget retry path.

Pure TransferSummary owns counts and bounded metadata only. It credits a line
once, keeps requested/moved/unmoved totals and groups routes/reasons. TransferReceipt
carries actual host results through NetPackageRscGive. Accepted quantities come
from committed plans, and permission-checked labels are captured at transfer time.
Original withdrawal demand and reported backpack room are separate fields so
partial capacity is reported honestly. Result opens a local readable window, and
the compact status has a detailed tooltip. Reports contain historical action
metadata and are reset on terminal opening; they never authorize another transfer.

Core transfer refusal reasons now distinguish filters, full matching storage,
permissions and native container use. Normal full fallback routing still works.
No pattern automation, loadouts, route redistribution or new transfer cap is added.
All network peers need this DLL/XML set because inspection and item-feedback
package schemas changed. Automated evidence: 447 tests plus compile/XML checks;
native UI, save lifecycle, permission revocation and real-client tests remain
pending. M1 implementation is complete; M1 acceptance and M0 gates are open.


### M0 follow-up: routing configuration authority (October 26, 2026)

Review after M1 found that remote settings edits checked reach/role but not native
build permission or installed disk Configure grants. The host settings backend
and player console also wrote NodeConfigFile directly. All three now call
RoutingSettingsService. Reading settings uses the same permission boundary as
editing; denied responses contain no private settings. Each mutation revalidates
loaded block role, connection-data readiness, native build access and Configure
on every installed cabinet disk. Empty cabinets still need build access; missing
disk records fail closed. Device names and settings share the pure
DeviceConfigurationAccess ACL policy. Power and network connectivity do not gate
metadata edits. Player console coordinate targeting remains available, subject to
current permissions; host/client windows enforce eight-block reach.

Validation: pure policy tests cover mixed ownership, separate grants, all six
slots, live revocation, missing records and claim denial. The build verifies the
game adapter compiles. Native claim behavior and real co-op remain unverified;
see M0-TEST-GUIDE.md. This increment does not change client item transport or close
M0's disconnect-loss/replay, contention or performance gates.


### M0 follow-up: terminal request identity and delivery validation (October 26, 2026)

The old Store handler called DepositItem on every package, and OnGive inserted
items before checking whether a request was pending. Duplicates could therefore
deposit or deliver twice. Store and Take now share a session epoch/increasing id
and a host per-connection TransferRequestSequence. It retains a high-water mark
rather than evicting old ids, so replay memory remains constant per connection.
The client serializes both operations, and TransferReplyGuard checks exact key,
original demand and accepted/returned conservation before consuming delivery
once. Closed/reopened terminal windows preserve pending delivery but suppress
stale action results. A missing local player defers one validated reply in memory.

Budget refusals return zero-accepted/full-source quantities; only after that
reply is delivered can the existing slot/count/lock validation enqueue a fresh
id. Invalid/unmatched replies leave the pending exchange unresolved and never
trigger an automatic refund. Client sends and host receipt outcomes now share
log ids. These records aid manual reconciliation; they never replay inventory.

The native transport defaults to reliable channel zero, and Steam/EOS/LiteNetLib
create a new ClientInfo per connection. Native player inventory snapshots and
world/RSC files save separately. A durable outbox alone cannot identify whether
an unanswered request committed or whether backpack insertion was saved. This
increment therefore closes session-scoped terminal duplicate mutation/delivery
paths, not the disconnect/restart conservation gap. Cabinet disk packages remain
outside the new request gate and need their own follow-up. No claim that M0 or
M2 safety gates are complete. Tests simulate the same pure guards; real co-op,
fault injection and native persistence acceptance remain pending.


### M0 follow-up: cabinet mutation acknowledgements (October 26, 2026)

Cabinet mutations now share terminal session ids, one pending exchange and the
host per-connection high-water replay gate. A cabinet result contains its optional
returned disk and acknowledgement together; even a successful insertion with no
returned disk completes exactly one pending action. The old negative-id Give
path is removed, so arbitrary uncorrelated returns cannot add backpack items.

CabinetReplyGuard validates insert refunds against the exact source item key,
remove deliveries against the selected disk id, and metadata edits against a
no-item outcome. It consumes once before bag insertion/drop. Queries remain
read-only and do not advance replay state. Slot disk ids are disclosed only to
Configure users. Requests to remove/edit/transfer bind to that id; replacing the
disk while a UI is stale causes rejection instead of acting on the replacement.
Host UI applies the same selection check. Source backpack locks are honored.
Disk removal creates the portable item before uninstalling the disk record.

Missing-player replies are deferred in memory; closing/reopening windows retains
item delivery and suppresses old status/views. The new cabinet schemas require
matching peers, with no save migration. All mutations recheck native reach and
current disk ACLs. No new build permission is imposed on cabinet insert/remove;
existing ownership/allowlist rules remain authoritative. This is session-scoped
replay protection; disconnect/restart reconciliation and actual native transport
acceptance remain open before M2. Pure tests are protocol simulations only.


### M0 follow-up: durable intent/outcome evidence (October 26, 2026)

Native PlayerDataFile snapshots bag and buff data in one player record, but
NetPackagePlayerInventory updates bag/inventory snapshots separately, and RSC
provider/world files have their own save boundaries. This remains insufficient
evidence for automatic cross-disconnect refunds. The next foundation is a durable
host request history, not a guess about current item ownership.

TransferRecoveryLog is pure stream logic: world-bound header, chained SHA256
frames, strict intent/outcome ordering, restored user+epoch high-water marks and
bounded recent inspection. TransferRecoveryFile owns the game FileStream and
calls Flush(true) for each append. Intent is flushed before all remote terminal
and cabinet mutations; observed outcome is flushed before sending the existing
correlated response. Requests already in history are never executed again, even
on a fresh connection/host restart. Intent-only rows remain uncertain; no loader
replays inventory. Corrupt or incomplete logs are preserved and fail closed.

Readiness/world-id packages pause new client uploads before source removal when
recovery storage is unavailable or stale. Periodic health checks are not prepare
reservations and cannot prevent every mid-upload IO failure. Such pending work
remains unresolved. Read-only host-local rsc recovery prints recent identities,
quantities and evidence metadata. It has no refund, replay or erase action.
RecoveryFileMb defaults to 64 (4-1024 MB), with request/outcome capacity reserved;
no log rotation/eviction removes replay tombstones. Raise the cap and restart if
full; never delete history to resume. Whole-save backup consistency still applies.

This increment leaves durable client-side removal/delivery proof, escrow and
native atomic reconciliation open. Automated stream tests cover restarts,
replays, partial frames, corruption, world mismatch, size caps and write/flush
failures; they do not prove native co-op or persistence acceptance. Added disk
flush overhead is explicitly part of the pending benchmark. Direct host actions
retain their prior path; the new log wraps remote mutations only.


### M0 follow-up: durable client observations (October 26, 2026)

ClientTransferEvidence uses the same checked append-only stream as the host log,
with two evidence pairs per network request. Send preparation captures request
metadata and raw native backpack bytes before removal; its outcome captures the
post-source backpack before sending. Delivery preparation captures the validated
reply and current backpack (empty if the local player is absent); its outcome
captures the post-insertion/drop backpack. Item returns are still gated by the
in-memory session/request/key/count checks before any durable reply observation.
Deferred observations compare reply bytes only, preserving the original snapshot
while the backpack/player availability changes. Budget retries wait until the
prior observation sequence completed, then get a fresh network request id.

Files are local-user data, partitioned by host world GUID and platform-user hash.
They must be copied/backed up from every client machine, separately from host
saves. ClientRecoveryFileMb defaults to 64 (8-1024 MB); four maximum frames are
reserved before source removal. Existing empty/corrupt files fail closed without
fallback. IO/sequence failures pause future transfers; a failure after removal or
delivery remains uncertain. Recovery errors take priority over the terminal's
pending spinner. Local rscrecovery inspects bounded session cursors; interrupted
sessions produce a local notice after reconnect. All data stays on that client.

The client journal is observational evidence, not escrow or an atomic extension
of PlayerDataFile. Source observation precedes upload, so it is not proof of send;
applied observation follows delivery, so it is not proof of native save. Closing
or restarting never replays old requests or refunds counts. A new epoch can
record independent work, while interrupted old cursors remain for reconciliation.
Automatic ownership resolution, evidence compaction, actual co-op/crash tests
and the new four-client/two-host flush performance cost remain open before M2.
Pure tests cover stage ordering, reload, deferred replies, changed reply refusal,
identity isolation, capacity and each flush boundary; they are not native proof.


### M0 follow-up: read-only phase comparison (October 26, 2026)

Recovery buttons on the terminal/cabinet open a bounded, manually refreshed phase
report. The client captures up to 32 session cursors (interrupted first), sending
only world/epoch/request identities. The host derives the acting user from the
transport sender and looks up that user's cursor; pure projection repeats the
user/epoch check and redacts unrelated metadata. No backpack blobs leave the
client and no live provider read or journal mutation is performed. Host outcome
quantities are exposed only for the exact requested outcome. A later host cursor
is reported as newer history with no substitute operation/amounts.

RecoveryComparison distinguishes missing/unavailable/wrong-world observations,
intent-only uncertainty, absent client application, evidence conflicts and both
sides observing completion. None grants item ownership or implies a native save.
Every page retains the no-mutation/save-uncertainty caveat. New request tokens,
current-world checks and complete identity-list validation reject stale replies
when refreshed, replaced or closed. The UI has only paging and Refresh controls;
it cannot refund, replay, erase or mark records reconciled. Direct host users see
an explanation and the existing host-local inspection command.

This is actionable triage infrastructure rather than automatic recovery. Native
save/delivery proof, operator reconciliation/escrow policy, safe history compaction
and real co-op/crash/performance validation remain open. New package classes mean
all peers update/restart together; no RSCR save format migration is needed.


### Multiplayer spawn fix: defer unmapped disks (October 28, 2026)

Returning-player spawn failed while applying the native backpack blob. Evidence
from the host log and saved configuration/mappings showed an allocation collision:
the six appended RSC item definitions preceded native modifier definitions, moving
unrecorded modifier identities. In the affected save, id 66967 formerly represented
modGunLaserSight but resolved to rscDisk500k. Modifier and ordinary ItemValue wire
layouts differ, so native reading lost alignment and exhausted the saved blob.
Later EntityAlive/EntityPlayer null references followed the incomplete spawn.

The fix prefixes the native leftover-id allocator and stably moves only the six
unmapped RSC disk entries behind other unassigned entries. Explicit mappings are
already assigned outside that list and remain untouched. No hardcoded disk IDs,
world/player-file rewrites, inventory clearing or broad deserialize exception
suppression are introduced. Other mods' relative allocation order stays intact.
This cannot repair already-pinned wrong identities or arbitrary third-party
changes; those need their own evidence. Existing RSC mappings remain authoritative.

Regression checks model baseline native allocation, the old collision, deferred
ordering, existing mapped RSC/native identities and other-mod isolation. Offline
inspection of the affected player's 92-slot main/backup blobs parses every item
and trailing lock/preference/touch field with corrected allocation; the host's
48-slot main/backup blobs also parse. This is targeted offline evidence, not a
successful native multiplayer spawn. Re-test both updated peers on a whole-save
backup; keep the character data intact. The unrelated legacy-format mod warning
was ignored by the loader, and Project Coruscant's metadata transfer completed.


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

### M0 native player-save readback implementation (October 28, 2026)

Terminal spacing accepted by owner. Continue reliability before M2. Applied
client evidence is a memory observation, so the next slice adds a manually armed
player-save checkpoint rather than using it as refund authority. Recovery pages
with application-observed client evidence may request Check player save after an
exact host outcome comparison. Only the authenticated sender's current outcome
may authorize a new checkpoint; queries never select another player or upload a
backpack. They send world/session/request/operation and a 32-byte snapshot hash.

The client sends its CURRENT native player snapshot using the vanilla package;
it never applies old evidence to inventory. Host first checks the primary .ttp
and otherwise waits for the native SavePlayerData postfix. The postfix is not a
success acknowledgement: native Save catches its own errors and GameManager can
invoke events without saving. Read back the exact primary .ttp v62 without Load
or backup fallback, compare raw bag bytes with the expected digest and submitted
bag where present. Append/flush evidence only after a match. The bag hash, file
SHA256 and UTC readback ticks survive restart in separate player-checkpoints.dat
using RSCR v1, world binding and RecoveryFileMb as its independent cap. Preserve
all history; bad/capped checkpoint files cannot authorize recovery.

One pending readback per player, two-second per-user throttle and 128-user bound
limit work; ordinary transfers and native saves with no manual pending check add
no IO. Repeated identical checks do not duplicate records or replace digests.
Newer checkpoint cursors cannot substitute for old requested snapshots. A bag
that changed legitimately may never match; this is not evidence of loss.

This establishes historical player-backpack readback only. Native OS flush
durability, later player saves, provider/disk save boundaries and overflow drops
remain separate. No item ownership is inferred, no automatic refunds/replays,
no source reconstruction or evidence compaction. Guarded reconciliation/escrow
is still required before closing M0 or shipping M2 bulk flows.

### M0 same-host terminal reconnect recovery

Built after d0ab59e, with runtime acceptance deferred by the owner until the next
major milestone. The first mutation-enabled recovery path handles only a lost
terminal reply in a still-running host world. It does not re-execute the original
Store/Take. Host records its outcome first, caches the exact outbound native item
and receipt bytes, then sends the ordinary reply. Cache: 256 user/epoch entries,
16 KiB each, no eviction/replacement by the same or older request; later legitimate
request ids may replace that epoch's cursor. Uncached replies remain uncertain.

A reconnecting player's durable latest phase must be source-observed, with the
matching original prepare record and exact current backpack bytes. Store requires
a changed before/after source; Take requires an unchanged source bag. Prepared,
reply-observed, application-observed, malformed or cabinet phases do not qualify.
Prepare metadata supplies original key/count/source slot, never refund authority.
Source restored by native player-save rollback blocks resume. Do not restore only
an older client evidence file independently of its corresponding player history.

Manual Resume terminal reply asks only for own world/epoch/id/operation. Host
uses transport identity, confirms its exact current outcome and that the original
connection is gone, then consumes the one grant BEFORE returning original bytes.
Repeated clicks/reconnects cannot obtain another grant. Both peers validate
identity; client rechecks the backpack and enough room for the entire original
quantity, then uses the existing durable ReplyObserved -> normal guarded delivery
-> AppliedObserved path. Recovered budget refusals never enqueue a new deposit.
No overflow is intentionally permitted by recovery. The ordinary terminal receipt
codec is reused for the cached body, including exact raw item state; receipt labels
are the player's own historical result, not a fresh inventory/provider query.

A changed bag, failed resumed send, absent player, write/flush error or uncertain
application stops safe automatic progress and preserves evidence. A second lost
grant cannot be retried even if no new reply observation exists. Native host-world
load/shutdown discards the cache, so a host restart cannot claim provider memory
remained committed. This is bounded same-host recovery, not durable escrow or
cross-file crash atomicity. Cabinet recovery, restart/provider ownership and
compaction remain open. No user testing requested before the combined milestone.

### M0 guarded cabinet reconnect exchanges

After 1c11917, expand same-host lost-reply recovery to cabinet Insert/Remove with
shared bounded reply authority. The host caches only the original exchange
position/identity/action/result/disk/message, never CabinetView or its stock/ACL/
owner/candidate data. The envelope includes the DiskStore runtime id and disk
custody version. All peers need the renamed generic resume package classes.
Normal packet bodies and all save versions stay unchanged.

Recovery remains manual through Recovery -> Resume reply. Source-observed
records with the matching original prepare metadata and unchanged current
post-source backpack qualify. Insert requires one uploaded disk key, source slot
and changed before/after source. Remove requires no uploaded key, bag slot -1,
unchanged source, valid cabinet slot and the nonempty selected disk id. Reject
malformed detail fields, prepared/reply/application phases, owner/ACL operations,
other users/worlds and newer/uncertain host outcomes. Conservative preflight and
delivery checks require an empty unlocked backpack slot even for no-item results.

Successful removal may return only the original local disk with its record still
present and uninstalled. Current uninstalled state alone is insufficient: capture
an in-memory custody version and advance it on every install/uninstall/cabinet
removal. A disk installed and removed again cannot revive its old grant. Destroy
invalidates the version; a fresh DiskStore gets a new runtime id. These are live
authority stamps, not durable identity or proof of restart/save atomicity.
Originally rejected blank/foreign/missing carriers return only their original
bytes, not recreated records. A live disk destroyed since capture is refused.

Consume the same single host grant before sending, preserve existing item and
CabinetReplyGuard checks, record ReplyObserved before any insertion, then
AppliedObserved. Insert success has no carrier, refusal returns its exact uploaded
key, Remove success binds selected disk and world. Never call CabinetService
mutation methods during resume. An open cabinet gets a fresh authorized query;
its stale cached view is not applied. Closing/reopening windows cannot discard
an issued item reply, and pending resumes block other terminal/cabinet mutations.

Native tests remain deferred to the next combined milestone at the owner's
request. Scope still excludes host restarts, source/provider save ownership,
uncertain application/lost resumed grants, durable escrow and compaction.

### M0 proof-gated cabinet replies after host restart

Built after 56a2481. The native/RSC cross-file crash limitation remains; enable
only a narrow cabinet path whose provider inventory is in disks.dat. Do not
rebuild generic live grants from evidence. Persist original view-free cabinet
reply bodies separately in cabinet-outbox.dat (RSCR v1). Each original authenticated
user/epoch/id maps deterministically to a separate ledger epoch with identity
validation, so newer exchanges cannot overwrite older grant tombstones. Limit
to 256 retained identities, 16 KiB bodies, and a separate RecoveryFileMb byte cap.
No eviction, backup fallback, automatic refund/replay or compaction is allowed.

Stage after main outcome and before normal send. Original runtime/custody still
valid at World.Save may seal only an exact existing primary disks.dat fingerprint
equal to the live serialized store. Flush primary bytes, hash both streams with
a 64 MiB ceiling, do not rewrite providers at grant time. On orderly shutdown,
save/seal digital state before closing the outbox because the native final save
follows WorldShuttingDown. A changed later primary/live state simply refuses
restart delivery. Never seal old uncheckpointed runtime history on reload.

On restart, require a sealed original reply, exact current main host outcome,
identical current primary AND live provider snapshot, a fresh store runtime,
original disk world/id/record/uninstalled validity and loaded-baseline custody.
An intervening install/remove invalidates custody even when serialized disk
state returns to the same bytes. Preserve original rejected blank/foreign/missing
carrier rules; never resurrect a formerly live destroyed record. Recovered
no-item acknowledgements still cannot install/remove anything or restore views.

A stage intent/outcome precedes a FINAL grant intent. Flush that tombstone BEFORE
returning payload to the network. Both same-host and saved captured cabinet
grants use it. For a live grant before provider seal, close stage explicitly
WITHOUT checkpoint before retiring the grant. A crash/flush failure between
these steps cannot promote that row to restart authority. A grant may have
been lost in transit; a later host start must still refuse to issue it again.
Uncaptured/capped requests have no saved entitlement. IO/corruption pauses
cabinet recovery and preserves files; normal transfers retain existing behavior.

All terminal/cabinet resume requests also need the immutable first native join
backpack digest. Capture the server's admitted PlayerDataFile at entity attachment,
not its later latestPlayerData updates. Match against the client's validated
source snapshot digest in addition to current live bag checks. This blocks
native source rollback followed by moving the restored source elsewhere to
make the current bag look empty. Missing proof is uncertainty, never permission
to recover. No backpack bytes are uploaded, and no historical state is applied.

Recovery shows own saved-cabinet stage/checkpoint/grant status only. New wire
schemas require matching peers. Automated framing/custody/hash/failure tests
do not establish native Steam/save-hook acceptance; the owner deferred those
checks to the combined milestone. Physical/mixed terminal provider persistence,
uncertain application, lost recovered grants and bounded compaction remain M0.


### Terminal provider provenance decision (October 28, 2026)

Physical/mixed restart recovery needs evidence about the providers actually mutated,
not aggregate terminal receipts. Capture before and after live state only for eligible
touched providers and append compact identity plus SHA256 pairs to the host outcome.
Use resolved parent position for containers and disk id/cabinet/slot for digital
providers. Raw native item state must survive fingerprinting; stacking-key seed
normalization is inappropriate here. Disk records use their deterministic serializer.

Bound captures to 16 providers/128 KiB serialized input each side, skip very large
provider indexes before sorting, and retain incomplete status on any skipped/error
capture. Diagnostic limits do not alter routing. The durable host outcome contains
the provenance; no separate file, replay entitlement or new provider writes exist.
Exact hashes stay on host, comparison UI receives only own-request capture counts
and the explicit unproven-native-save caveat. Existing outcomes remain readable.
This supplies future reconciliation inputs; saved chunk/provider readback and a
safe terminal restart delivery protocol remain separate unfinished work.


### Manual digital-provider readback (October 28, 2026)

Proceed with primary disks.dat readback before physical chunk parsing. The disk
store has a pure deterministic decoder; chunk load paths instantiate tile entities
and can hide feature-read failures. A loaded container hash is not a primary-save
readback, so physical providers remain explicitly unverified in this slice.

Check providers derives identities and expected hashes from the authenticated
host outcome, not the client. Open only the existing primary disk file read-only,
hash and parse it under the same sharing handle, and require captured digital
post-state in both primary and live stores, including original cabinet slot and
ACLs. Do not normalize old saved keys or force a save to create matching evidence.
Record request provenance and successful file hash/time separately from mutation
history in provider-checkpoints.dat. All captured digital providers must match;
report partial mixed coverage honestly. Preserve unresolved requests and immutable
successes. A later matching readback does not prove crash atomicity or continued
ownership, and cannot issue/reissue terminal items. Physical readback, terminal
restart delivery, uncertain application and safe compaction remain open.


### Physical primary chunk envelope foundation (October 29, 2026)

Read primary region sectors directly before adding physical container decoding.
RegionFile.Get may create a missing file and native chunk reads instantiate tile
entities, so neither is used by readback. The pure reader handles the inspected
sector format and v47 compressed envelope under strict size/location bounds and
verifies requested coordinates. Preserve native negative index behavior exactly.

Retain original physical provider provenance with chunk envelope hashes/time in
separate physical-chunks.dat. Deduplicate providers sharing a chunk. A manual
check needs all requested captured chunk reads for a historical envelope outcome;
missing/unsupported/locked files stay uncertain. Do not retain chunk bodies or
write any provider. Digital readback remains independent and unchanged.

Envelope evidence is deliberately insufficient for recovery: it does not parse
storage feature contents or verify that the requested container still exists.
UI must continue saying physical contents are unverified. Different chunk reads
are not a common snapshot. Build an isolated container decoder/comparator next;
terminal restart grants, uncertain client application and compaction remain open.


### Restricted physical container content comparison (October 29, 2026)

Add a bounded format walker instead of invoking Chunk.load or native item parsers.
Walk the inspected saved chunk prefix, verify block/TE identity and composite
feature size markers, then parse requested storage grids. Preserve raw item bytes;
classify modifier item ids from the current registry but construct no native item
or TE objects. Entity-bearing chunks, non-composite tile sections, preferences and
unknown/legacy layouts remain unsupported rather than guessed.

Compare every captured physical saved post-state with both original transfer
fingerprints and current accessible/unused live storage. Record physical-chunks.dat
outcome version2 for all-captured matches; version1 remains envelope-only. Existing
historical results are immutable, including v1 results that cannot be upgraded by
repeated clicks. This is partial native format coverage, not completion of M0 or
terminal restart delivery. It does not establish uncaptured/digital persistence,
whole-file integrity, cross-chunk atomicity or current item ownership. Expand native
coverage and validate real save/concurrency/Steam behavior at the combined milestone.


### Saved inventory preferences (October 29, 2026)

Extend the isolated grid decoder to the inspected PreferenceTracker payload instead
of rejecting every grid that carries it. Walk all three optional item arrays with
strict presence flags, a shared 4096-entry bound and the existing item9 boundary
parser. Do not instantiate native preference/player/item objects. Preference
snapshots are bookkeeping, so they do not enter provider inventory counts or the
exact storage fingerprint. Preserve field alignment before grid time/ownership.
Unknown/malformed payloads remain unverified, and all existing saved/live access,
in-use, identity and matching gates stay in place. No new recovery authority or
checkpoint format is introduced. Native entity/non-composite coverage is next.


### Powered neighbors in saved physical-provider chunks (October 29, 2026)

Extend the isolated chunk walker with the exact persistency payload of PoweredBlock
and PowerSource rather than requiring composite-only chunks. Consume TE19 common
fields, powered payload1 wiring/parent/pitch/yaw and local18. In this save stream,
source fuel/battery slots and live toggles are not present. Do not parse network
payload layouts or instantiate native power state to skip them.

Validate bounded field/position/version rules and preserve storage fingerprints
regardless of preceding/following powered nodes. A bad trailing powered record
invalidates the chunk comparison; no early success after finding storage. All
existing saved/live access/conservation/history rules remain intact. This expands
format coverage only, not delivery authority, crash atomicity or M0 completion.
Other TE subclasses and serialized entities remain separate unimplemented cases.


### Auxiliary powered devices in physical provider saves

Expand isolated readback using the inspected persistency writers for traps,
triggers and native lights. Respect inheritance: traps append a second local18
and owner after PoweredBlock; triggers append kind plus motion-only owner after
Powered; lights append fixed local18 settings directly after TE19. Never substitute
network payloads or native lifecycle calls. Device inventory/activity does not
become terminal stock. Malformed later records invalidate the comparison even
when requested storage was already decoded. This is native format coverage only;
no replay authority, cross-file atomicity or new history format is introduced.
Serialized entities and other uninspected layouts remain open.


## M0 recovery completion implementation note

The current approach keeps normal host-authoritative routing and introduces no
automatic refund from historical counts. RecoveryLogFiles compacts each valid
RSCR primary by preserving all identities and latest four phase ids, verifying
the full retained projection and atomically publishing a durably flushed new
chain. .precompact is forensic-only. Recovery -> Maintain logs also works on the
client's own local evidence, and never resets grant/admission state.

TerminalReplyEnvelope and TerminalOutboxFile extend persisted reply custody to
complete digital, physical and mixed terminal transfers. Ordinary-save sealing
requires primary/live original post-state; native region saves are not forced.
A synchronous startup audit retires unproven current replies before remote
mutation readiness. Saved claims additionally recheck the primary/live manifest,
digital custody baseline and the same weakly referenced physical TE instances.
This closes the later-count rollback-wash admission path without loading chunks.
No grant is inferred from provider-checkpoints.dat or physical-chunks.dat alone.

ResumeDispatchCache freezes one response per token/tuple/digest per ClientInfo.
The client may retry that exact dispatch every three seconds with an unchanged
bag. A lost response on that connection need not consume a second claim. This
does not authorize retry after another disconnect/restart or uncertain apply.
Saved entity/station/preference records are bounded pure framing only, never
loaded inventories. Unknown/trader/player/legacy contexts refuse proof.

M0-STATUS.md lists remaining native tests and known holds. Generic native
cross-file atomicity, uncertainty reconciliation and actual loss resolution are
not claimed. The prior owner deferral is not a pass, F12 remains configurable,
and M2 mutation work remains gated until the native safety evidence exists.

## M0 cabinet startup admission parity slice

Cabinet saved replies previously checked current disk state only when claimed.
They now share SavedReplyStartupAdmission with terminal replies: establish proof
at startup, retire unproven current rows before remote mutations, and require
that original admission at claim. Changing another disk back to an old global
snapshot later cannot create authority. Successful maintenance keeps admissions.

Each loaded disk-store runtime owns one admission Attempt. Failed/unavailable
startup prerequisites consume the fresh-proof opportunity; maintenance can retry
retirement but cannot upgrade later matching counts. Terminal receives this
failure-path guard too. A cabinet journal fault pauses new remote mutations;
its existing live/saved grant and current source/disk checks still apply.
No packet, item or world-file format changes. Generic cross-file IO/crash
atomicity and native acceptance are not inferred from these runtime checks.

## M0 recovered-response deferral slice

Normal terminal/cabinet replies already wait for a temporarily missing player,
but resumed replies previously cleared the pending resume before checking for
a player, discarding a one-time host grant during that lifecycle gap.
ResumeReplyInbox now holds one immutable correlated payload, at most 16 KiB,
until the player/backpack is available. Receipt stops new dispatch requests;
the update loop releases it once to the unchanged source/evidence and delivery
guards. UI close preserves pending state. Exact duplicates do not replace it,
conflicting/invalid responses stay held, and stale identities cannot enter it.

This is session-local custody only. Reset clears it; no world/client save or
packet schema changes. Another disconnect, evidence drift, failed application
or grant uncertainty still receives no speculative refund or second claim.
Native lifecycle acceptance remains queued; automated fixtures do not prove it.

## Owner decision: defer M0 testing and start M2

The owner explicitly authorized M2 implementation while deferring M0 native
acceptance. Earlier sequencing gates are overridden for this work; M0 remains
unaccepted and its fault/co-op/performance cases remain queued. Implement the
ROADMAP LOAD-01..07 scope: personal exact-item restock profiles, backpack shortage
preview and explicit bounded withdrawal through existing authoritative routing.
Preserve recovery evidence, access checks, budgets and known SAVE-02 limitations.
Start with profiles, versioned host persistence and a read-only shortage planner;
terminal UI, authenticated co-op endpoints and restock execution follow.

## M2 first slice: profiles, persistence and shortage planning

The owner explicitly deferred M0 acceptance and authorized M2. The new pure
Source/Loadouts module stores reference-only personal profiles, positive edit
revisions and immutable snapshots. Exact keys retain stable item names so a
missing mod or reused numeric id cannot silently select a different item type.
Eligibility for stackable supplies will be enforced by the game adapter; pure
storage does not instantiate items or delete unresolved references.

Defaults MaxLoadoutsPerPlayer=20 and MaxLoadoutLines=40 are host configurable.
Lowering limits preserves existing data and permits existing-line updates/removal.
World metadata bounds prevent unbounded serialization; no transfer budget is
changed. The planner aggregates backpack-only counts and currently accessible
stock supplied by its caller. It reports shortages and a stock bound without
reserving, inserting, withdrawing, dropping, crafting or touching toolbelt slots.

loadouts.dat is RSCL v1, world bound, and saves on ordinary World.Save and early
shutdown. Reads try primary then a validated metadata backup. Invalid originals
stay intact; if neither loads, profiles disable while normal storage continues.
Writes durably flush and validate a separate candidate before publication. A
backup-loaded bad primary is archived without destroying its valid backup.
These metadata files never replace any recovery evidence or grant authority.

This slice has no terminal controls or co-op editing endpoint yet. Next: add the
terminal editor/preview and authenticated actor/reach/eligibility adapters, then
explicit restock execution through existing guarded transfer/routing services.
M0 native tests remain deferred and unaccepted; M2 permission is not a test pass.

## M2 editor/co-op metadata slice

Terminal Loadouts opens a separate spaced editor. Personal profiles support
CRUD, exact supply selection from visible network stock or local backpack,
paged target/held/missing/stock views, and unresolved-line editing/removal.
Six-row lists adapt to a 20 KiB byte budget; complete views cap at 60 KiB.
# state codes are presentation only; actual identity is canonical name/exact key.

The shared pure dispatcher binds every operation to the trusted actor's namespace
and revision. Game packages derive actor from ClientInfo and validate world,
terminal/reach and connection sequence. UI responses also bind window/epoch/id.
Frozen row/name revisions prevent polling from upgrading a stale edit. Metadata
ack loss permits read-only refresh/resynchronization, not automatic replay.

Native inspection confirmed NetPackagePlayerInventory/SavePlayerData update
ClientInfo.latestPlayerData, not the remote EntityPlayer bag. New backpack-only
references therefore use that sender's bounded Bag2/Grid2 snapshot; preference
copies are skipped. This is selection proof only and never replaces immutable
RecoveryAdmission join proof. Unknown/reused type names fail before native
reconstruction, with bounded full item validation afterward. Eligible supplies
exclude quality/equipment/disk/quest/modifier and nonstackable definitions.

No inventory routing, auto-craft or drops are added. Bulk capture and explicit
restock are the remaining implementation slices. Native acceptance is deferred;
compilation and fixtures do not establish rendered UI or actual co-op success.

## M2 editable capture slice

Backpack capture creates a separate private draft, never an immediate persistent
profile or an overwrite of the selected profile. The shared dispatcher receives
eligible backpack counts from a trusted adapter; the client cannot upload a
replacement line list. Targets freeze on capture, aggregate exact variants and
remain editable/removable. Only explicit Save as new loadout publishes all rows
atomically after current quota validation. Discard leaves old profiles intact.

LoadoutDraftSession is bound to world/actor/window and held per ClientInfo with
the existing connection sequence. Nonce/revision checks prevent stale edits;
consumed draft state plus sequence guards prevent repeated publication. Query
can recover confirmation/discard results after a lost acknowledgement. Closing
and reopening abandons drafts, and none are serialized to loadouts.dat.
Remote capture uses current sender native bag data, not the recovery join proof.
The UI has separate profile/review modes with explicit Save/Discard controls.
The response schema adds draft identity/revision, so peers update together.
Native acceptance remains deferred; all operations remain profile metadata.
Restock delivery with no overflow drops and current transfer guards is next.

## M2 restock scheduling foundation

RestockRun is a pure volatile coordinator, separated from profile persistence and
actual inventory custody. RestockSession enforces one active or unresolved run;
the future game adapter owns one session per authenticated actor/world across
window changes. Frozen profile lines produce exact-reference intents from fresh
trusted observations. Intents are bounded by initial/current shortage, current
stock/room and stack size. Per-line initial-shortage caps make runs finite even
if the player consumes supplies during execution. Lines alternate after batches.

Receipt run/sequence correlation and quantity checks credit only actual delivery.
Cancellation cannot discard the outstanding receipt, uncertainty blocks new runs,
and recovered late completion stops rather than silently continuing. The model
never reserves stock, changes profiles, serializes recovery or bypasses existing
shared controller budgets. Next integrate native host/co-op guarded withdrawals,
global pending limits and UI using real durable transfer identities. No new
Restock action is exposed by this foundation slice.

## M2 host restock adapter slice

HostRestockService binds the local authenticated host/world to a persistent-in-
session RestockSession and validates actor-owned profile id/revision. Each step
uses the shared TransferQueue owner scheduling, fresh Observe and synchronous
Withdraw into BagEndpoint. Budget waits reobserve before retry. Cancellation or
window generation changes suppress future steps without reversing delivered
items. Native mutation exceptions retain uncertain state rather than retry.

Budget deferral now yields to other owner turns without changing per-owner FIFO;
frame work is bounded by initial queue size and the existing maximum. XUi exposes
host-only Restock/Cancel, frozen-revision row results and aggregate status.
Remote integration is deliberately next: current ordinary Give drops overflow,
so restock needs retained no-drop delivery plus durable attempt correlation.
There is no new host cross-file/crash recovery claim. Native tests stay deferred.

## M2 retained Take reply application

ClientSession now separates Take delivery from the Store return/drop branch.
RetainedDelivery owns quantity-only remaining/delivered accounting after existing
authenticated guard/evidence admission. The live held payload contributes to
Pending even though its reply guard was consumed. It waits for full remaining
room, applies once, and only then records AppliedObserved. Exact partial remnants
are retained; exceptions or evidence failures remain blocked. Closing a window
cannot discard the held payload or create another Take. Recovery status checks
actual completion rather than guard consumption alone.

Existing client reply evidence remains the durable boundary; the new object is
not inventory serialization or restart replay authority. Deliver intents after
disconnect/crash retain existing uncertainty/manual reconciliation rules. Store/
cabinet returns are unchanged. Next connect remote loadout runs with host-side
shortage validation, shared scheduling and actual-delivery receipts.

## M2 completed implementation: remote restock and applied receipts

RemoteRestockService owns one bounded actor/world session, frozen profile and
window/connection lease. Proposed exact-key batches bind once to the existing
durable Take identity, then enter the shared TransferQueue. Native sender latest
bag snapshots and live provider/room/target/budget checks constrain each dispatch.
The proposal is not inventory. RemoteRestockClient uses ClientSession's normal
prepare/source-observed/guard path and retained no-drop placement. It sends an
applied receipt only after full bag placement and applied evidence. The host's
RestockReceiptBinding validates exact known outcome count and identity once.

Poll/state/application receipt messages use independent per-connection monotonic
sequences and world/window correlation. Lost receipt responses resynchronize via
explicit confirmed identities. Cancellation preserves pending custody; disconnect
or missing heartbeat cancels dispatch. Original Take recovery may retire surviving
metadata by original identity without resuming a run or granting more inventory.
Run status is volatile, not a new save/recovery authority. Existing SAVE-02 limits
remain. Update all peers for new Take fields/packages. LOAD-01..07 implementation
is finished; native/Steam/fault/performance acceptance is still deferred.

## M3 first slice: routing presets and explicit preview

Start M3 authorizes implementation despite deferred M0/M2 native acceptance.
RoutingRule snapshots only existing priority/filter fields with an immutable
canonical name list. RoutingPresetStore adds personal world-bound named versions
and bounded publication. RoutingPresetSerializer is a strict metadata-only RSCP v1
codec; it does not yet create a native save file. RoutingChangePreview freezes
routing before/after and scope, rechecks authority/current routing, preserves
current target label and consumes confirmation before publication. Native adapters
must still use RoutingSettingsService.TryRead/TryApply and DeviceInspection.

Overflow retains normal unfiltered priority-100 semantics. Ammo and Building
Supplies names classify nothing. No category inference, automatic redistribution,
ACL/ownership copying or deposit/withdraw ordering change is introduced. Limits
and the remaining native persistence, co-op/clipboard and UI steps are recorded
in M3-STATUS.md. Native/co-op acceptance remains unrun.

## M3 persistence and native service slice

presets.dat uses validated, world-bound metadata generations with exclusive .tmp,
flushed/revalidated replacement and preserved bad-primary/good-backup recovery.
RoutingPresetFile wires load, dirty World.Save/early shutdown and close while
checking current world/save path. Failure isolates presets, not ordinary storage.
RoutingPresetSession adds a private cross-window clipboard and scoped one-shot
preview; new windows invalidate previews, new contexts start empty.

RoutingPresetService owns trusted list/source-save/copy/prepare/confirm operations
and calls existing RoutingSettingsService/DeviceInspection authority at native
reads/publication. Reach, world, scope, fresh settings and unknown-name checks
remain required. No native inventory, label or access grant is copied. Transport
must derive actor/player from the authenticated connection and keep each session
private. Co-op endpoints and interface/cabinet UI are the next slice.

## M3 host/co-op preset editor integration

PresetProtocol carries bounded commands and private summary/before-after pages,
never uploaded ownership/rules. PresetEditorService captures source natively and
uses RoutingPresetService for staged publication. Native preview stamps bind live
tile entity/block type as well as actor/world/window/target and routing snapshot.
NetPackageRscPresetEdit/State use per-connection monotonic ids and correlated
responses. Private clipboard survives device windows, not connection/world reset.
XUiC_RscPresets is reached through Settings -> Presets for interfaces/cabinets.
Save/replace capture current target; named/paste/Overflow actions stage immutable
review, then explicit Apply publishes routing only. All names are reviewable in
12-row before/after pages. Query timeouts never replay a mutation. Errors clear
old selectable proposals; metadata failures do not become recovery grants.

RULE-01..05 implementation is now present. Native UI/co-op/lifecycle/authority and
regression acceptance remains deferred. M4 is next; not started in this turn.

## M4 first slice: personal targets and explicit manual replenishment

StockTargetStore separates world/actor/controller Guid plans from inventory,
keeps empty revision tombstones and exposes immutable exact-state targets.
StockPreview has no backpack input, counts only authorized stored stock and
shows visible attributable work separately without satisfying shortages.
StockCraftPlan keeps recipe alternatives explicit, rounds by effective batch
and bounds one request by normal caps. StockCraftConfirmation refreshes facts,
consumes before one trusted native request and never auto-replenishes or retries.

Native bindings/persistence/UI are still pending. In particular current CraftJob
records positions and output name/quality: these cannot be blindly attributed to
new durable controller/exact-state plans. Establish identity and reliable new-job
attribution before exposing progress. Signature/readiness are native adapter
outputs, not client grants. Existing manual crafting and recovery remain unchanged.

## M4 second slice: durable metadata adapters

Targets now use RSCK v1 stocktargets.dat with deterministic bounded whole-file
validation, revision tombstones, preserved unresolved exact references and dirty
host lifecycle saves. A validated same-world backup can recover personal plans
only; candidate conflicts and corrupt generations are preserved. This is separate
from inventory and transfer-evidence authority.

ControllerIdentity uses the existing native ChunkCustomData extension channel:
random per-placement Guid, server-only/non-expiring, key and bounded RSCI payload
scoped to world/chunk. Blocks and IDs share native chunk persistence without adding
bytes to powered tile entities. Placement/removal hooks mint/retire; unloading does
not. Legacy missing bindings mint on first M4 resolution. Runtime duplicate/retired
tracking rejects ambiguous reuse; old plans survive as unattached metadata. No
position/label-derived ID or client-supplied Guid establishes permissions.

Source inspection establishes framed custom-data support, not runtime durability.
Verify placement/remove/reset/unload/reload/copy and native read alignment later.
Chunk and target files are not one atomic save; orphaned metadata never authorizes
rebinding or compensation. 8,064 checks cover codecs/files/replacement isolation
and framing fixtures. Native stock/recipe/job attribution and terminal/co-op UI
are next; no keep-stock controls/jobs or recovery changes are introduced.

## M4 third slice: native planning and exact progress metadata

StockService is the native trusted-actor/reach/network/controller scope boundary.
It reads only viewable, non-in-use stored supply references and aggregates long
counts; target edits require current scope/revision and eligible references.
Recipe review lives in the CraftService partial adapter, sharing actual formulas,
station selection and ingredient/reservation checks. Alternatives stay explicit;
a current server signature and original terminal/player/station instances protect
one ordinary Request/countdown after fresh review. Preview is read-only apart from
legacy controller identity metadata assignment; no inventory/reservations move.

New optional CraftOutputAttribution freezes exact eligible output, effective batch,
world and placed-controller Guid at native dispatch. RSCJ v2 writes this metadata;
v1 job/XP readers stay supported and do not guess missing bindings. Identified
countdowns and bound jobs detect loaded controller replacement. Existing native
work continues after RSC detaches, with manual output handling. Ordinary new
requests can remain unbound if identity metadata is unavailable. This is not a
new inventory journal, ownership grant or recovery path; v2 downgrade needs the
matching whole-save/build backup.

Own-only work projection reads actual matching tagged queues/completion records
and jointly caps completions plus owed by present exact output. Pending, legacy and unavailable observations
warn only. Legacy name/position can establish a potential relevant-work warning
at a connected station, never exact output quantity or controller attribution.
No own/other plan reserves stock; uncollected output never satisfies target stock.
8,098 checks include backward job/XP compatibility and exact progress/refusal guards.
Native compilation is not native lifecycle/Steam proof. UI and authenticated bounded
sessions are next; acceptance remains deferred.

## M4 terminal and authenticated co-op completion

Keep stock now opens from the terminal header. The separate window gives targets
and visible stock independent six-row pages, explicit recipe choices, editable
personal quantities and manual batch size, full paged details and a separate
Confirm. Target input keeps the revision/selection captured when typing starts;
stock polling cannot silently rebase edits. Different exact variants use distinct
server selections and scoped variant labels. Recipe details remain fully readable
through paging, not a truncated confirm tooltip. No automatic work is queued.

StockEditorSession and StockEditorService own opaque row/recipe/review tickets per
actor/world/connection/window/current controller, with close/change/lease cleanup.
Native reviews stay on the host and confirmation consumes the editor ticket before
fresh ordinary manual submission. Live registered Sender supplies player/actor;
no client item bytes, crafting signature or actor claim is accepted. New bounded
StockEdit/StockState packages serialize metadata only and gate monotonic commands/
world-window-correlated replies. Lost replies allow Query only, never blind retry.

8,169 pure/codec tests and static XML/control-bounds checks pass. Implementation is
complete; actual UI fonts/scales/interaction, Steam/private scope, replacement/
restart and combined regression acceptance remains deferred. All peers update.
No inventory recovery policy, autonomous jobs or native acceptance claim is added.

## M5 implementation complete: shared supply requests

The owner authorized M5 completion. SupplyBoardStore/Serializer/Files isolate pure
world/controller membership, projects, exact lines, immutable views, revisions,
receipts and quotas. SupplyEditorService/Access bind native controller identity,
reachable live terminal/player and authenticated actor. Native MayConfigure is
required to create; explicit board ownership manages its separate membership list.
Disk access is never inherited. Nonmembers see no project/fulfillment information.

Terminal Supply offers named projects, requester/state, searchable public eligible
material references plus authorized stored variants, exact count lines, membership
management and explicit selected-line contributions. Public references are not
inventory. Existing stored counts do not fulfill requests. Requester-only draft
append preserves receipt line identity; requester/owner cancellation retains all
history and leaves existing items alone. Fulfillment records accepted historical
contributions, so later withdrawals do not reopen a project.

Contribution Prepare durably reserves only request headroom with a stable unique
operation, before source debit. Actor/window/controller/terminal/player-bound
one-use approvals cap a single matching backpack stack. Routing uses existing
DepositCore/Store checks and budgets. Host removes only moved amounts; remote
Store records its existing durable outcome before publishing accepted-only credit.
Returned quantities use shared retained no-drop delivery and prefer the original
slot, preserving ordinary Store retry behavior. Supply attempts do not auto-retry.
Replies/recovery cannot reroute or credit another request. Client trust remains the
existing vanilla-compatible model; this is not a new anti-cheat inventory authority.

Strict checksummed RSCB v1 supplyboards.dat commits metadata after each mutation.
Primary hash/candidate conflicts fail closed; forensic .bak never rolls back
contribution tombstones. Known unused approvals settle zero; interrupted consumed
ones remain visibly held without automatic completion, refund or replay. Native
player/provider/board persistence is not atomic and SAVE-02 is unchanged. Removal
archives the bound board without moving contents; a new controller never inherits
by coordinates. No additional claim residency/keepalive is introduced.

8,787 checks cover pure models/files/protocol and composed routing-result/return
fixtures. Static Supply UI checks cover 61 explicit elements and M4 remains at 50;
source compilation succeeds with existing warnings. Native two-client/permissions/
source/return/identity/save/fault acceptance remains deferred. Current handoff/run:
M5-STATUS.md / M5-TEST-GUIDE.md. M6 Drone Re-Supply is next, not implemented here.


## M6 started: Drone Re-Supply decisions (November 1, 2026)

Owner accepted DRONE-D1..D9 (see SPECS). Rationale: a host-file buffer delivers
with nobody at the destination without adding chunk keepalive, and also makes
arrival independent of unreadable unloaded power, hence D6. Vanilla EntityDrone is
built around a player owner (OwnerID, follow orders, DroneManager, 32-block active
range), hence D3. One block removes a second recipe/model and makes reverse
shipping symmetric (D5). Containers check id-based lock owner/allowlists, so
owner-identity draining (D7) looks possible from code reading; the host debug-menu
bypass in TEFeatureLockable.IsUserAllowed means host-identity results can mislead.
The native spike must prove this with a real offline client before custody design.
Equipment (D9) requires raw ItemValue bytes through every custody stage.

## M6 implementation (December 28, 2026)

The spike confirmed every assumption above, so the design was built as decided. Choices made while building:

- **One hold type.** Bay, flight, incoming cargo and fuel are all `CargoHold`, so the "each item is in one
  place" rule has a single implementation.
- **Fuel is taken at Launch but spent at departure**, so Cancel can return it.
- **No return trip after a delivery.** The courier is free again once its cargo is delivered. Only a recall
  flies back.
- **Saved with the world, not at once.** Writing after each change would leave `logistics.dat` newer than
  the boxes after a crash and copy items. Written together, they go back to about the same moment.
- **Docks may take vanilla power directly**, in wire and conduit worlds, like controllers. Without that a
  remote dock would need a controller just to receive.
- **Dock state reaches clients through the block's `meta2` bits**, so late joiners see it without a package.
- **The first guesses for balance** (20 blocks/s, 10,000 blocks, 5 gas cans per 100 blocks, Wiring 101 level
  70 with Advanced Engineering 4) are settings or XML and wait for play testing.
- **DRONE-D10, the dock's look:** the owner chose a helipad with an olive six-rotor scout from four rendered
  designs. The first build borrowed the interface cabinet and the vanilla drone's meshes, and by-hand testing
  found the dock hard to tell from other RSC blocks. The top is the landing deck, so it carries no conduit pad.

## Beacon-Pad (December 28, 2026)

Owner accepted DRONE-D11..D15: a remote dock without power that calls a drone to the player. Choices made while
building:

- **Loading a far base is possible and cheap to do safely.** A test in the game read, took from and saved a
  network 2,500 blocks away with nobody there, using the same chunk observer that air drops use. M6 avoided this
  on purpose; the pad needs it only while someone browses or a drone loads, so it is a lease that runs out.
- **The pad's storage is a composite block of the game** (storage plus lock), not a cargo hold. The game then
  owns backpack transfers in co-op, and the mod only moves items between that box and a landed drone.
- **A trip is one flight with a landed phase**, not two flights. The return leg reuses the recall path, so
  arrival at home, unloading and recovery needed no new rules.
- **Orders are not saved.** They reserve nothing, so losing one in a restart loses no items.
- **DRONE-D16, the pad's look:** the owner chose an open field case from four rendered designs. It is distinct
  from the dock and from storage blocks, and low enough to step on, so it has its own two colliders.
- **RSCF version 2** appends pads at the end and still reads version 1.
