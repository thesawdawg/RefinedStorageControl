# Refined Storage Control specification

Current M0 implementation/acceptance: [M0-STATUS.md](M0-STATUS.md).
XFER-36..40 below extend earlier scoped recovery requirements. Earlier notes
that all terminal restart delivery, compaction or entity chunks are unsupported
are historical; uncertainty holds and native acceptance gates remain in force.

Baseline: October 19, 2026. Derived from [the current design and user decisions](RefinedStorage-Design.md). Implementation has not started.

This document organizes confirmed behavior into requirements with stable IDs. The design remains the decision record and detailed plan. Recommendations and unresolved choices are explicitly identified rather than treated as approved defaults. [TODO.md](TODO.md) tracks implementation at milestone level.

## 1. Purpose and release scope

The primary purpose is centralized access to physical and digital storage in 7 Days to Die. Pattern autocrafting is secondary and follows the first release.

| Release | Included |
|---|---|
| v1 | Wired storage networks; simple and powered controller tiers; physical-container interfaces; digital disks; terminal inventory interaction; manual terminal crafting through native workstations |
| v2 | Creator-bound patterns; standalone and machine-connected crafters; tiered crafter progression; full crafting cancellation; dependency previews; job-monitoring UI; source-container lookup |
| Later scope decisions | Vehicle adapters, wireless, complex networks, stock targets, auto-fueling, automatic forge feeding, farming/harvesting/salvage, world construction, turret supply, bulk fluid systems |

The last row is outside v1. Deferral is not a commitment to include every feature in v2. v1 does not automatically manufacture missing intermediate ingredients.

## 2. Platform and integration requirements

| ID | Requirement |
|---|---|
| ENV-01 | Target 7 Days to Die **3.5.0 b16**, Windows PC, solo and Windows player-hosted co-op. |
| ENV-02 | Support up to **six players**. The normal performance benchmark uses three players; it does not lower the supported player count. |
| ENV-03 | Require installation on all participating clients/host and allow EAC to be disabled. Dedicated servers and other operating systems are not first-release requirements. |
| ENV-04 | New saves are acceptable; existing-save support is not required. Development test worlds may be reset. |
| ENV-05 | Prepare for eventual Nexus Mods distribution. Packaging does not itself authorize publishing. |
| MOD-01 | Separate topology, storage providers, permissions, routing/transfers, persistence, power, recipes/stations, crafting, claim activity, content, and UI responsibilities. |
| MOD-02 | Provide extension points for additional containers, recipes/items, and stations without rewriting unrelated core or UI behavior. No specific external-mod compatibility is promised initially. |
| MOD-03 | Keep recipes, progression gates, and balance values data-driven/configurable where appropriate. Use existing game components and ingredients for initial recipes. |

Runtime API inspection has identified integration candidates, not proven their behavior. Native wire behavior, container permissions, workstation queues, portable-media saves, and unattended processing require feasibility prototypes.

## 3. Controllers, wiring, and progression

| ID | Requirement |
|---|---|
| NET-01 | A usable v1 network has exactly one controller. Containers, terminals, hubs, and interfaces join through connected wires. |
| NET-02 | Wire placement and connection interaction resemble vanilla electrical wiring. Wires in a Refined Storage Controller network appear blue. |
| NET-03 | Supply a custom **network-hub** with relay-like connection behavior for extending the network. |
| NET-04 | A wire that would put two controllers on one network is rejected with a tooltip, on the host and for remote clients. Re-wiring a branch to another network is allowed when the result has at most one controller. If a two-controller network still arises (old save, multiplayer race), both controllers enter a **Conflict** state that blocks storage access until a wire is removed; no block or item is destroyed or dropped. Placement never creates wires, so no placement indicator is needed (F02, decided October 23, 2026). |
| NET-06 | Only a controller may be wired from a vanilla power device (generator, battery, relay). Any other RSC block may only be wired from an RSC block, and RSC blocks may only have RSC children. Disallowed wires are rejected like NET-04 (decided October 23, 2026). |
| NET-05 | Detect topology changes, including cable breaks and conflicting connections. Recheck network validity before accepting a transfer; stale UI cannot authorize disconnected access. |
| PROG-01 | Advanced Engineering **rank 2** unlocks Simple Storage Control; **rank 5** unlocks Refined Storage Control. |
| PROG-02 | Gate stage components through **Wiring 101** progression: simple-tier parts at **25**, advanced controller and parts at **55**, disks 1k/10k/100k/250k/500k/1m at **55/60/70/80/90/100** (F01, decided October 23, 2026; values configurable). |
| PROG-03 | Simple Storage Control operates without electricity and exposes connected physical storage. |
| PROG-04 | Simple-controller transfers share a configurable limit of **two completed stack transfers per second per controller** across all users. One transfer is one move out of one source slot, up to a full stack, whatever the count. Deposit-matching counts each stack moved. Players are served round-robin; crafting and internal moves (P3) use the same budget, after player requests (F12, decided October 23, 2026). |
| PROG-06 | Advanced-controller transfers have no gameplay limit, only a configurable per-network technical cap (initially **20 transfers per second**), finalized by the P4 benchmark (F12). |
| PROG-05 | Digital drive providers require the advanced tier and valid power. Connecting them through simple-tier equipment cannot bypass this requirement. |

Network conflicts (F02) and transfer accounting/fairness (F12) were decided October 23, 2026. Measured performance budgets remain part of the P4 benchmark.

## 4. Terminal and physical storage

| ID | Requirement |
|---|---|
| UI-01 | Provide a centralized, searchable terminal for reading quantities, depositing, and withdrawing from eligible connected storage. |
| UI-02 | Include favorites, categories, sorting, and deposit matching. Retain a vanilla 7 Days visual resemblance. |
| UI-03 | Display equipment variants individually. Preserve quality, durability, installed modifications, and other item state when selecting/transferring items. |
| UI-04 | Do not introduce automatic item-type exclusions from v1 storage or bulk deposit. Native item rules, permissions, capacity, and configured filters still apply. |
| PHY-01 | A physical-container interface reads and changes the original container inventory. It does not copy inventory into a controller-owned store. |
| PHY-02 | Cover eligible vanilla container blocks in v1; exclude vehicle and drone inventory adapters. Workstation adapters are specified separately below. |
| PHY-03 | Preserve native/container-provider rules for movement, pickup, and destruction of external containers. |
| PHY-04 | Disconnecting or destroying a terminal/interface/controller does not itself erase the independent contents of an external container. The container's own destruction behavior remains authoritative. |

| ID | Input |
|---|---|
| UI-05 | v1 targets keyboard and mouse. Gamepad support is not promised; revisit after v1 (F11, decided October 23, 2026). |

## 5. Digital storage and destruction

| Tier | Capacity in individual items |
|---|---:|
| 1 | 1,000 |
| 2 | 10,000 |
| 3 | 100,000 |
| 4 | 250,000 |
| 5 | 500,000 |
| 6 | 1,000,000 |

| ID | Requirement |
|---|---|
| DISK-01 | Provide the six capacities above, counted as individual items rather than native stack slots or distinct item types. |
| DISK-02 | Disks retain data when removed and transported. Their contents are usable only while installed in a drive cabinet on a usable advanced network. |
| DISK-03 | Preserve exact stored item state across insertion, extraction, media movement, and supported save/reload operations. |
| DISK-04 | Cabinet destruction rolls survival separately for each installed disk, default **50%** each (configurable). Surviving disks drop intact with contents; destroyed disks and their contents are permanently lost. |
| DISK-05 | Terminal destruction loses no network contents because the terminal owns none. Interface destruction loses its filter settings with a default **50%** chance (configurable) while leaving the underlying container to its native rules. |
| DISK-06 | Apply destruction/drop cleanup once; surviving media must retain their data, and destroyed media must not reappear through a stale reference or repeated event. |

| DISK-07 | A drive cabinet holds **6** disks (F01, decided October 23, 2026). |
| DISK-08 | Disks are bound to the world they were created in. A disk carried into another world shows "data unavailable" and cannot be used there (F04, decided October 23, 2026). |
| DISK-09 | A drive cabinet can be picked up only when it holds no disks; otherwise pickup is refused with "remove the disks first" (F04, decided October 23, 2026). |

## 6. Access and routing

| ID | Requirement |
|---|---|
| ACCESS-01 | Physical storage follows the requesting player's current native container access. Being connected to the same network does not grant additional container permissions. Native access is followed exactly: an unlocked container is reachable by any network user, as it is in person (decided October 19, 2026). The host re-applies the native rule because the game checks it only on the client. |
| ACCESS-02 | Filter displayed inventories per viewer and validate permissions on the host for each mutation. Permission changes invalidate later unauthorized operations. |
| ACCESS-05 | Routing settings reads and edits require native build permission at the current, loaded interface or cabinet. Cabinet-wide settings additionally require Configure on every installed disk; missing authority data denies access. The host rechecks each request, including player console commands, and preserves device labels when applying routing changes. Host/client settings windows require reach within eight blocks; player console diagnostics retain coordinate targeting without bypassing permission checks. Settings may be edited while disconnected/unpowered once world connection data is ready. Invalid requests change nothing. |
| ACCESS-03 | Digital storage uses an **owner plus an explicit per-player allowlist**, with separate **deposit, withdraw, craft, and configure** permissions. Inserting a disk does not make it public. |
| ACCESS-04 | A disk's owner is the player who first inserts it blank into a cabinet; inserting or removing a disk never changes its owner. The owner can transfer ownership to a player already on the disk's allowlist; the host can reassign any disk by console command (covers players who left). The allowlist keeps working while the owner is offline. New allowlist entries get **deposit + withdraw**; craft and configure (which includes editing the allowlist) are granted separately (F04, decided October 23, 2026). Tracked as **RSC-01**. |
| XFER-01 | Terminal store/take packages carry a nonempty session epoch and increasing positive 64-bit request id. A host gate bound to the authenticated transport connection admits each id at most once, before routing/budget mutation; old ids or another epoch on that connection are rejected. The client serializes terminal inventory operations, including takes. Budget store retries use a fresh id after the full prior return. |
| XFER-02 | Before adding terminal reply items, match the pending epoch/id, original requested count, exact item key and conservation totals. Store acceptance plus returned quantity must equal original demand; withdrawal delivery must equal committed moved quantity. A budget return requires zero accepted units. Consume reply authority once before insertion/drop. Reject duplicate, unsolicited, malformed and prior-session terminal replies without touching inventory. UI closure does not revoke delivery of an already pending valid return; stale results do not attach to a newly opened terminal. |
| XFER-03 | A validated terminal reply received while the local player is unavailable is held once in memory and retried when the player exists in the same session. This is not durable escrow or reconnect recovery. No speculative timeout refund/retry is allowed: an unanswered request may already be committed. Log unresolved request identities at shutdown for reconciliation. Cross-disconnect/restart recovery for terminal items and cabinet disks remains open M0 work. |
| XFER-04 | Cabinet Insert/Remove/SetPermissions/Transfer share the terminal connection epoch and request-id sequence, with one pending mutation across cabinet and terminal actions. Every mutation returns one correlated cabinet acknowledgement, including success with no item. A refused Insert returns exactly the original disk; successful Remove returns the selected disk identity; metadata edits and rejected removals return no item. Validate and consume delivery once before insertion/drop. Native slot locks prevent insertion from locked backpack slots. Non-insert mutations carry the selected disk identity, rechecked against the current slot before mutation and current ACL checks. Disk identity in the view is supplied only with Configure authority. Same-session missing-player deferral and stale-window result suppression apply to cabinets too. |
| XFER-05 | Before a remote terminal/cabinet mutation, append and durably flush a world-bound intent to transfers.dat; append and flush its observed outcome before sending the item/result reply. Restore user+epoch request high-water marks from the complete log on host load. Never automatically replay a recorded request or infer item ownership from an intent/outcome alone. Incomplete/corrupt/mismatched logs disable remote mutations without overwriting history or loading an older file. RecoveryFileMb bounds growth (default 64 MB, configurable 4-1024); reserve request/outcome space and stop new uploads near the cap without rotating tombstones. |
| XFER-06 | Clients query host recovery readiness/world id before starting terminal or cabinet mutations, with a three-second heartbeat while using those windows/pending work and a six-second freshness limit. Unavailable/stale readiness leaves unsent backpack sources untouched. A failure after upload can remain uncertain: do not synthesize a refund or clear pending delivery. Read-only inventories/inspection and direct host UI remain available. Local host rsc recovery inspects bounded recent evidence without granting remote players access to another player's records. |
| XFER-07 | Clients durably record request metadata and raw native backpack bytes before source removal/send, observe the post-source backpack before upload, record a validated reply before delivery, and observe the post-delivery backpack after insertion/drop. A two-pair sequence shares host RSCR framing but lives only under local user data, scoped by world id and a SHA256 platform-user filename. Records are evidence, not native-save acknowledgements or escrow; never automatically reconstruct pending requests or refund items after reload. Failure before preparation leaves source untouched; failure after source/delivery can remain uncertain and pauses further client transfers. |
| XFER-08 | ClientRecoveryFileMb is a separate local 8-1024 MB cap (default 64). Reserve four maximum frames before starting; preserve all history on IO/corruption/cap failures. Retain interrupted session cursors after reconnect, show a local warning/status notice, and expose bounded local-only rscrecovery inspection. An applied observation does not prove a native player save or an overflow drop persisted. A new epoch may record independent work without resuming old requests. Back up/migrate each client's evidence folder separately from the whole host save. |
| XFER-09 | Terminal and cabinet headers expose a read-only Recovery screen comparing up to 32 local session cursors with host observations for the authenticated requesting player. Queries contain only world/epoch/request identities, never backpack snapshots or a caller-selected user id. Host results distinguish unavailable, missing, intent-only, recorded outcome, newer cursor and wrong world. A newer cursor is not substituted for the requested outcome; missing evidence never implies rejection/refund authority. |
| XFER-10 | Recovery pages distinguish prepared/source-observed/reply-observed/application-observed client stages, operation or identity conflicts, and host moved/success/returned quantities only for an exact authorized outcome. Matching observations do not prove native player/provider/drop persistence. Manual refresh captures a new bounded snapshot; request tokens, world/id/row validation and close handling discard stale replies. Recovery has no refund, replay, erase, acknowledgement or inventory mutation action, and does not resolve earlier pending requests. |
| SAVE-04 | RSC's new unmapped disk item definitions allocate after native items/modifiers so installing RSC does not reuse unrecorded native modifier identities in returning players' saved bags. Preserve explicit native/RSC name-id mappings and the relative order of non-RSC entries. Do not hardcode ids, erase player data, suppress failed reads or guess migration of already-pinned conflicts. Validate returning-player spawn and existing RSC media separately in native play. |
| ROUTE-01 | Apply provider eligibility and configured filters before destination selection. Exclude inaccessible/disconnected providers and advanced providers lacking power. |
| ROUTE-02 | Give each storage interface/provider a configurable integer priority from **0 to 100**, **default 50**, with lower numbers preferred for deposits. Implement priority fields/configuration under **RSC-02**. |
| ROUTE-03 | Deposits: lowest priority number first; within equal priority, prefer a provider already holding the exact item; remaining ties use a fixed node-position order. Withdrawals: highest priority number (least preferred) first, with the same fixed tie order. |
| ROUTE-05 | Each interface may have an allow list or a block list. Filters control **deposits only**; withdrawals see every accessible provider. |
| ROUTE-04 | Full storage, rejected filters, or invalid destinations leave unaccepted items recoverable at the source. v1 performs no automatic disposal. |

Routing defaults, filter direction, extraction order, and the tie-breaker were decided October 23, 2026 (F03).

## 7. Power behavior

| ID | Requirement |
|---|---|
| PWR-01 | Advanced equipment requires electricity, with consumption scaling by attached interfaces, crafters, and other devices. Defaults (configurable): advanced controller **10 W**, interface **2 W**, terminal **3 W**, drive cabinet **5 W**, hub **0 W** (F01, decided October 23, 2026). |
| PWR-02 | Advanced terminal/storage interaction is inaccessible without power. Automatic network output collection also waits for network power. |
| PWR-03 | An already dispatched native workstation job continues under normal native processing/fuel rules during an RSC outage. Do not cancel, refund, restart, or duplicate it merely because controller power failed. |
| PWR-04 | RSC equipment adds no heat or noise. Do not suppress the native effects of connected generators or workstations. |

| PWR-05 | Losing network power during a request's five-second countdown cancels that request, releases its reservations without consuming anything, and tells the requester (F07, decided October 24, 2026). |

## 8. v1 manual crafting

| ID | Requirement |
|---|---|
| CRAFT-01 | Support manual terminal requests through native **workbench, forge, and campfire** adapters. A connected workbench is required for backpack/general crafting from the terminal. |
| CRAFT-02 | Preserve native recipe unlocks, required stations/tools, effective ingredient costs, quality rules, and processing times. Immediate inputs must already exist in accessible storage or the selected forge's internal material reserves. |
| CRAFT-03 | Fuel remains the user's responsibility. v1 does not automatically refuel stations, smelt raw items into forge reserves, or produce missing intermediate recipes. |
| CRAFT-04 | A request has a **five-second cancellation countdown before ingredients are dispatched**. Cancelling during that window releases reservations without consuming ingredients. Full post-dispatch cancellation is deferred to v2. |
| CRAFT-05 | Use **one compatible station per request**. Separate requests may run on separate stations. Do not automatically split one request across multiple stations. |
| CRAFT-06 | Revalidate access, input availability, native queue capacity, station state, and applicable power at dispatch. Competing requests cannot spend the same inputs. |
| CRAFT-07 | Return finished request products to currently accessible eligible network storage. Leave unaccepted products safely in native station output if capacity/access/power prevents collection. |
| CRAFT-08 | Attribute outputs to the dispatched request; do not collect unrelated manual crafting outputs as if they belonged to it. Retry blocked collection safely when the station/network is available. |
| CRAFT-09 | Persist sufficient internal job state to handle accepted work and claim activity without duplicated inputs or outputs. Deferring the job-monitoring UI does not defer internal job tracking. |
| CRAFT-10 | Use the **requesting player's** current effective stats (unlocks, quality tier, perk cost and time effects), resolved and frozen at dispatch. Crafting XP goes to the requester as items complete; an offline requester's XP is banked and granted at their next login (F05, decided October 24, 2026). |
| CRAFT-11 | Choose the accessible compatible station with a free queue slot and the **shortest estimated remaining queue time**; ties use stable position order. Terminal jobs are appended behind existing jobs and never reorder a station's queue. A requester disconnecting during the countdown cancels the request and releases its reservations (F06, decided October 24, 2026). |

### Required request lifecycle

1. Validate the requested recipe, immediate ingredients, authority, and compatible native station.
2. Reserve ingredients and queue capacity without removing inputs during the countdown.
3. Display the five-second window and permit cancellation.
4. Revalidate and dispatch once to one native station, or reject safely.
5. Track native processing under native timing, tools, reserves, and user-maintained fuel.
6. Collect only attributable outputs into eligible storage; leave blocked outputs in the station.
7. Persist/reconcile request state and release claim activity when native work completes.

Requester stats/XP, station selection, queue coexistence and countdown disconnect/outage behavior are decided in CRAFT-10, CRAFT-11 and PWR-05. Reservations must also account for direct native-container interaction; feasibility work must establish how to prevent or safely reject races at dispatch.

## 9. Unattended processing and persistence

| ID | Requirement |
|---|---|
| RUN-01 | Accepted crafting jobs continue when players leave the base while the host game remains running. v1 does not start stock-maintenance or pattern-generated work. |
| RUN-02 | Start with job-scoped activity for the controller's claimed area. Retain activity only while accepted native crafting work remains; waiting indefinitely for output capacity/power must not retain the claim forever. |
| RUN-03 | No wall-clock production catch-up after the host closes the game. Reopening restores saved state rather than manufacturing shut-down-time output. |
| RUN-04 | Track overlapping job/claim activity correctly and release activity resources on completion, invalidation, or world shutdown. Restore only valid unfinished work after loading. |
| RUN-05 | A land claim is required only for unattended keepalive, not for normal network use. Keepalive covers the claim area containing the controller. Stations outside that claim work while players are nearby but are not kept active. If the claim or controller is removed, dispatched native jobs continue under vanilla rules, keepalive stops, and outputs stay in the station for manual pickup (F10, decided October 24, 2026). |
| SAVE-01 | Host-side inventory mutations and request retries must preserve item totals and exact item identity during normal operation and supported recovery paths. |
| SAVE-02 | Establish save boundaries, versioned media/job records, and interruption-recovery guarantees in P0. Do not promise cross-file crash atomicity without testing available game hooks. Accepted guarantee (October 19, 2026): state is consistent after a clean save or exit. After a crash, physical containers and RSC data each revert to their own last save, so physical/digital moves made after that save may be lost or duplicated. Mitigation: save RSC data immediately after the world save, and keep the SAVE-03 journal. |
| SAVE-03 | Provide structured diagnostics, a bounded transfer/job journal, and owner/admin media export before public release. Recovery tools must not blindly duplicate already committed transfers. |

Claim residency is a chosen prototype strategy, not a validated API result. It stays the chosen strategy even if native workstation catch-up on chunk reload is confirmed (re-confirmed October 19, 2026), so outputs are collected promptly. See [P0-FINDINGS.md](P0-FINDINGS.md). `ChunkManager.AddChunkObserver`/`RemoveChunkObserver` are candidates. Test actual station, fuel, electrical, and world-update behavior rather than equating chunk residency with correct simulation. Claim boundaries, outside stations, claim removal, and controller removal are decided in RUN-05.

## 10. v2 requirements and design boundary

| ID | Requirement |
|---|---|
| AUTO-01 | Players encode recipes they know into patterns. Authorized teammates may use those patterns. |
| AUTO-02 | Patterns retain creator identity and use that creator's latest known crafting statistics, including while offline. Creator progression improvements must be usable without requiring an immutable full-stat copy on every pattern. |
| AUTO-03 | Support standalone and station-connected crafters with tiered progression. Their relationship to the connected-workbench requirement remains F09. |
| AUTO-04 | Do not introduce an item-type exclusion list for automation; recipe, access, resource, and station rules still apply. |
| AUTO-05 | Add full cancellation, dependency previews, job-monitoring UI, and source-container lookup in the v2 scope. |

Proposed, not approved: shared versioned creator-stat records, freezing effective costs at job acceptance, and crafter tiers increasing pattern slots/dispatch concurrency. Exact tier values, multiblocks, temporary buffs, missing creator profiles, and XP attribution remain F08-F09. Do not implement these as implied v1 requirements.

## 11. Acceptance scenarios

| ID | Scenario and expected outcome | Requirements |
|---|---|---|
| A01 | Multiple users contend for the final stack: accepted withdrawals never exceed available stock. Repeat with six clients. | ENV-02, ACCESS-02, SAVE-01 |
| A02 | A user lacks or loses container/disk permission: inaccessible stock is not exposed or transferred. Test digital permissions independently. | ACCESS-01 through ACCESS-05 |
| A03 | Deposit into a full, filtered, disconnected, or unpowered destination: unaccepted items remain at source. A filtered-out item is still visible and withdrawable from the provider that holds it. | ROUTE-01 through ROUTE-05, PWR-02 |
| A04 | Concurrent users and deposit-matching share the simple controller's configured two-transfer/second limit: a partial stack costs one transfer, one player's bulk deposit does not starve another (round-robin), and the advanced controller is limited only by its technical cap. | PROG-04, PROG-06 |
| A05 | Withdraw and reload a damaged, modified item: exact state is preserved and variants stay distinguishable. | UI-03, DISK-03 |
| A06 | Fill each disk to its capacity and reject the next item safely. Mixed-provider routing deposits to the lowest priority number first (matching item preferred within equal priority, then fixed tie order) and withdraws from the highest number first. | DISK-01, ROUTE-02 through ROUTE-05 |
| A07 | Move a disk through supported pickup/save/reload paths: its data survives and is usable only in a valid drive/network. | DISK-02, DISK-03 |
| A08 | Destroy a cabinet: evaluate each disk once, drop survivors intact, and permanently remove destroyed media contents. | DISK-04, DISK-06 |
| A09 | Cancel before the countdown ends or invalidate dispatch: no consumed ingredients or stranded reservations. | CRAFT-04, CRAFT-06 |
| A10 | Request native workbench, forge, and campfire recipes: preserve costs, tools, reserves, time, and manual fueling. | CRAFT-01 through CRAFT-03 |
| A11 | Submit two compatible requests to two stations: each request stays on one station and work may proceed concurrently. | CRAFT-05 |
| A12 | Outputs finish with full storage or failed RSC power: they stay safely in station output; later collection occurs once with current access. | CRAFT-07, CRAFT-08, PWR-02, PWR-03 |
| A13 | Leave the claimed base while work runs: accepted jobs finish correctly; claim activity releases after native work completes. | RUN-01, RUN-02, RUN-04 |
| A14 | Save/close/reopen during supported job/media operations: no duplicated state, no leaked claim activity, and no shut-down-time production. | RUN-03, RUN-04, SAVE-01, SAVE-02 |
| A15 | Wire two controller networks together: the wire is rejected for host and remote client. Move a branch between networks: access follows the new network on the next transfer. Wire a vanilla device into a non-controller RSC block: rejected. Force a two-controller network: both enter Conflict and block access until a wire is removed, with nothing destroyed. Remove a controller: no stale access and no external-storage loss. | NET-01, NET-04 through NET-06, PHY-04 |

Primary performance scenario: **24 storage interfaces, two terminals, two drive cabinets, three players, and one active claimed base**. This is a benchmark target, not a hard limit. Measure stored item variants separately from total item quantity. CPU, memory, response-time, and traffic budgets must be measured and agreed; no numerical performance guarantee exists yet.

## Wire network amendment (December 28, 2026)

The owner retired the conduit and made wires the connection between storage blocks. These requirements replace
NET-02/03/06 where they differ, and the conduit amendment below, which now only describes worlds that were not
switched yet.

| ID | Requirement |
|---|---|
| WIRE-01 | Storage blocks connect only through wires made with the game's wire tool. Touching blocks do not connect. New worlds use wires. |
| WIRE-02 | Any storage block passes the connection on. The game's own limits apply: 15 blocks per wire, 9 wires out of a block. The relay stays as a block that only passes the connection on. |
| WIRE-03 | Two storage blocks may be picked in either order. A new wire never takes a block off its network; a loose chain joins as a whole, whichever end is picked. |
| WIRE-04 | A wire between two networks is refused, for the host and for other players, and changes neither. |
| WIRE-05 | An advanced controller is the only storage block that draws normal power, and draws the watts of its whole network. A dock with a wire from normal power runs on its own. Any other wire between storage and normal electrical blocks is refused. |
| WIRE-06 | Storage wires are violet, unlike normal power (yellow), electric fences (blue) and trip wires (magenta). They show only while a player holds the wire tool. The flow stops while the network has no power. |
| WIRE-07 | A network keeps its size and power demand when part of it is not loaded. Storage at blocks that are not loaded is left out until they load. |
| WIRE-08 | A world that uses conduits keeps doing so until its host previews and confirms the switch at a controller. The switch wires every loaded network and lists the blocks that are too far away. It leaves blocks, settings, stock and conduits in place. |
| WIRE-09 | The switch can be repeated at a controller that still touches conduits. It then only makes wires that are missing. |
| WIRE-10 | The conduit has no recipe and is not in the creative menu, but the block remains so that old worlds load. |

## Conduit branch amendment (October 24, 2026)

**Superseded on December 28, 2026** by the wire network amendment above, except in worlds not switched yet. CON-08
(switching from wires to conduits) and the recipe in CON-09 no longer exist.

Owner authorized implementation of [the conduit option](CONDUIT-PROPOSAL.md).
The following requirements override native-wire topology rules NET-01/02/03/06
for **conduit-mode worlds on `design/storage-conduits`**. Legacy worlds retain
those existing rules until explicit conversion. Other permissions, transfers,
crafting, persistence guarantees and open F08/F09/F12 decisions remain in force.

| ID | Requirement |
|---|---|
| CON-01 | Conduit-mode worlds link face-adjacent RSC devices and conduits. Devices pass connections through to their neighbors. Diagonal neighbors are disconnected. One voxel per conduit; corners/junctions are automatic. |
| CON-02 | One controller serves a usable component; loops deduplicate membership. Normal local placement and port opening reject controller conflicts. A conflict from a remote placement race or externally edited save denies access without destroying blocks, deleting inventory or manufacturing refunds. |
| CON-03 | Conduit face caps use six world-axis bits in native saved/replicated block metadata. Host validates reach, current mask, native build/claim authority and conflict checks. Closing a face remains possible to repair Conflict. |
| CON-04 | Vanilla wires supply controllers only; conduit and other RSC devices reject native data wires in conduit mode. Devices retain identifiers and existing pickup/destruction semantics. |
| CON-05 | Native advanced-controller demand equals its base plus connected device watts (current default example 10+2+3+5=20 W). Demand updates invalidate availability until native allocation; no downstream native loads are charged twice. Simple networks remain unpowered; conduits and relays add zero watts. |
| CON-06 | Every transfer/dispatch uses the current host graph, permissions and power. Unknown frontier chunks deny access. This first implementation requires loaded paths and creates no new chunk keepalive. Native crafting outage rules remain unchanged. |
| CON-07 | Save the host-selected connection mode in versioned connections.dat, with backup recovery. Existing RSC data without a mode marker selects legacy. Unrecoverable markers block access rather than silently selecting another mode. Clients receive the server's mode. |
| CON-08 | Host conversion requires UI preflight plus explicit confirmation, no pending/dispatched terminal work, valid conduit components, connected loaded devices and no known unloaded native RSC devices. Persist mode before idempotent native-data-wire cleanup. Preserve vanilla electrical inputs and item/disk identity. Whole-save backup restoration is the rollback path; crash-atomic conversion is not promised. |
| CON-09 | Expose network state/demand via E inspection on controller, relay and conduit; expose face toggles and conversion through hold-E actions. A workbench recipe yields four conduit from 2 forged iron, 1 electrical part and 2 scrap polymers as provisional branch balance. |
| CON-10 | Index loaded RSC blocks through lifecycle callbacks and cache adjacency until invalidated. Stress 100/500/1,000 segments before claiming a supported scale. Never-wired unloaded devices cannot be discovered by this first loaded index; migration guidance must disclose that limitation. |
| CON-11 | RSC blocks use centered full-voxel root colliders and explicitly enable native structural support for six-face placement, including vertical conduit runs. Controllers, interface, terminal and cabinet occupy a 1x1x1 rendered envelope with face-centered receiving pads; conduit ends meet those voxel planes exactly. Preserve worn materials and native structural limits. The relay keeps its compact decorative shape. |

| ID | Branch acceptance scenario | Requirements |
|---|---|---|
| A16 | Build a simple controller/conduit/interface/chest/terminal arrangement and transfer with no native data wires. Device adjacency alone does not connect. | CON-01/04 |
| A17 | Cap world-axis faces across rotations and save/reload; stale duplicate cap requests cannot toggle twice. Claimed-block changes enforce native authority. | CON-03/07 |
| A18 | Break one side of a loop, then its final path; connectivity and access change correctly without duplicate membership/budgets. | CON-01/02/06 |
| A19 | Attempt a two-controller bridge locally and concurrently from actual remote clients; rejected or forced-conflict components never provide access or generate refunds. | CON-02 |
| A20 | Verify real generator/battery/solar demand at 20 W, then 22 W after adding an interface, and below/above available supply. Demand changes invalidate old allocation. | CON-05 |
| A21 | Unload a path/frontier and reload it: deny uncertain access, then restore valid access; no permanent observer appears. Repeat crafting outage cases. | CON-06 |
| A22 | Convert a backed-up legacy world after preflight; preserve IDs and native supply wire, remove old RSC data wires, save/reload without double charging. Refuse active jobs/conflicts/known unloaded devices. | CON-07/08/10 |
| A23 | Damage, aim at, rotate and pick up conduit/junction models; arms/caps match topology. Stack supported vertical risers and branch from every face of every device and conduit; root colliders are exactly one centered voxel and main housings/ports join flush, including upper/lower faces. | CON-01/03/09/11 |
| A24 | Benchmark actual 100/500/1,000-segment runs with the existing provider scenario and real co-op. Pure graph tests alone establish no performance guarantee. | CON-10 |

Gameplay status: these branch scenarios are **awaiting in-game verification**.
Follow [CONDUIT-TEST-GUIDE.md](CONDUIT-TEST-GUIDE.md); do not mark baseline A01-A15
or native power/migration acceptance passed from compile/unit-test results.

## 12. Open decisions

Original F identifiers are preserved from the design. F12 makes existing unresolved transfer-accounting details explicit; it adds no confirmed feature.

| ID | Decision needed | Needed by |
|---|---|---|
| ~~F01~~ | Decided decided October 23, 2026: see PROG-02, PWR-01, DISK-04/05/07 | - |
| ~~F02~~ | Decided October 23, 2026: see NET-04 | - |
| ~~F03~~ | Decided October 23, 2026: see ROUTE-02/03/05 | - |
| ~~F04~~ | Decided decided October 23, 2026: see DISK-08/09 and ACCESS-04 | - |
| ~~F05~~ | Decided October 24, 2026: see CRAFT-10 | - |
| ~~F06~~ | Decided October 24, 2026: see CRAFT-11 | - |
| ~~F07~~ | Decided October 24, 2026: see PWR-05 | - |
| F08 | v2 creator buffs, XP, and missing/offline profile details | P5 pattern design |
| F09 | Crafter tiers/multiblocks and standalone versus workbench execution | P5 crafter design |
| ~~F10~~ | Decided October 24, 2026: see RUN-05 | - |
| ~~F11~~ | Decided October 23, 2026: see UI-05 and the design's product priority order | - |
| F12 | Accounting, fairness and the technical cap decided October 23, 2026 (PROG-04/06). Still open: measured CPU/memory/traffic budgets and the final cap value | P4 benchmark |

Pending proposals must not silently become approved behavior. Record resolutions in the design and update this specification and the affected acceptance scenario together.

## Post-alpha M1: device inspection and names (first increment)

Authorized October 24, 2026 by the owner's request to start roadmap improvements.
This increment implements local inspection and device labels on the current
conduit branch. Later sections record the remaining M1 implementation, now complete;
M1 gameplay acceptance and M0 runtime gates remain open.

| ID | Requirement and implementation status |
|---|---|
| VIS-01 | Every RSC block offers Inspect. Controllers, relays and conduits open it with E; interfaces, terminals and cabinets retain their usual E action and offer Inspect through hold-E. Show the local network state, controller and connected-device summary. Relays never become storage interfaces. Built; runtime checks pending. |
| VIS-02 | Device labels are optional, trimmed 1-40 UTF-16 characters, with control, invisible-format and markup characters rejected. Duplicates are allowed. Default is localized block name and coordinates. Native build/claim permission is required to rename; unclaimed devices follow vanilla build permissions, not invented ownership. Cabinet renaming additionally needs Configure on every installed disk, including the host. Cabinet custom labels are hidden without this authority. Attached-container aliases are implemented in the final M1 increment below. |
| VIS-04 | Inspect shows controller location/name and device counts. The inspected interface/cabinet's deposit priority, filter mode and filter-name count appear only to users meeting its naming authority. No provider stock, owners or allowlist entries are read by this window. Provider status/count/quantity views remain open. |
| VIS-06 | Inspect remains usable during disconnection, conflict, unavailable paths and power failure, with an actionable status and explicit Refresh. Requests are host-validated within 8 blocks; rename authority is checked again on every mutation. Status snapshots grant no inventory access. Detailed transfer rejection reporting remains open. |

Persist labels in nodes.dat format v2; v1 loads unnamed with routing unchanged.
Routing edits preserve labels. Pickup, destruction and other node removal clear
labels even when existing destruction rules retain routing settings. Labels
establish neither identity nor ownership. The file upgrade is forward-only:
back up the whole save before trying an older DLL, which cannot read v2.
Refresh is manual; no new polling or global world scan is introduced. Co-op
requests use the sender's server identity, and clients ignore replies from older
requests or closed inspection windows. All participating installations need the
same updated DLL and XUi files.

| Acceptance | Scenario | Status |
|---|---|---|
| RM-A01 (first increment) | Inspect every block type, unwired legacy devices, a disconnected conduit branch and a powered advanced network. Cut power, refresh and verify the reason; terminal storage must remain denied. Exercise an unavailable path and a conflict on a disposable test save where available. | Automated compile only; gameplay pending |
| RM-A02 (device labels) | Rename, reset, change routing, save/reload, revoke native build permission and cabinet Configure, then retry Rename. Try invalid names and duplicate names. Remove/destroy and replace a device; its label must not return. In co-op, switch rapidly between devices and confirm replies never cross windows. | Validation/migration unit checks passed; host and real co-op pending |

At the first increment, VIS-03, container aliases, provider detail and transfer
summaries were still open; subsequent increments below implement them. RM-A01/RM-A02 are
partially covered here; RM-A03 is not implemented by this increment. Use
[M1-TEST-GUIDE.md](M1-TEST-GUIDE.md) for the exact steps.

### M1 second increment: terminal Network panel

Authorized by "commit and continue" after the first increment. The terminal now
has Storage, Craft and Network tabs. VIS-03 is implemented as manually refreshed,
six-row pages for Devices and Providers, plus Disconnected session history.
History contains only public node kind/position, never cached private names or
stock. It lasts until the terminal closes. Complete membership observations
identify missing devices; incomplete observations cannot infer new removals.
The UI reports truncation after 512 device identities and suppresses provider
diagnostics on larger components rather than claiming completeness. This is a
presentation bound, not the unresolved F12 transfer cap or a performance result.

VIS-04 provider rows report separately labeled variants and quantities that can
be withdrawn. Provider totals include restricted providers; their stock stays
hidden. Enumeration shares the routing service's deduplication/serving-interface
order. Read only the requested provider page, with current native/disk access,
in-use and network availability checks before inspecting contents. A disk with
Deposit but no Withdraw can receive a routing probe but reveals no contents,
capacity, owner or private cabinet alias. Provider priority/filter details use
the first increment's inspection/naming authority.

VIS-06 diagnostics distinguish connection/power/path failures, access denial,
native in-use state, active deposit filters, filter rejection of the held item,
and no writable room. Holding an item and refreshing probes its exact variant;
without a held item, physical fullness means no writable empty slot or room in
an existing stack. Filters affect deposits only; valid withdrawal quantities
remain visible when a deposit filter rejects the probe. Withdraw counts exclude
slot-locked stacks and missing item types. Normal stock listing now also excludes
in-use providers and slot-locked container stacks, matching transfer eligibility.

The Network tab pauses terminal stock/recipe polling; diagnostics add no periodic
inventory queries. Snapshots can become stale until Refresh. Queries revalidate
terminal type, loaded position, sender identity and 8-block reach. Late/closed-
session replies are ignored. No diagnostics action moves items or grants access.

Acceptance extensions (runtime pending): RM-A01 now includes tabs, six-row paging,
break/restore history within one opening, outage diagnostics without stock and
incomplete membership without false disconnection. RM-A02 adds current permission
redaction on refreshed provider pages, separate Deposit-only disk checks and
no private aliases in disconnected history. Verify ordinary storage excludes an
in-use container and slot-locked stacks. Test held-item rejection/fullness while
withdrawals remain usable under a deposit filter. Actual remote-client checks
and benchmark measurements remain open; automated evidence is 421 checks plus
compile/XML validation. At this second increment, aliases and VIS-05 remained
open; the final increment below implements them. RM-A03 gameplay remains pending.

### M1 final increment: container aliases and action receipts

Authorized by the owner's "finish m1" request. VIS-01 through VIS-06 are now
implemented; milestone gameplay acceptance is still pending.

VIS-02: Hold E at an interface -> Inspect -> Container aliases. Page through
its attached player-placed composite containers, then Rename or Default name.
Aliases use the existing 1-40 character/markup rules and allow duplicates. Editing
requires current native storage access, native build/claim permission at the
container, an available interface within 8 blocks, and a container not in native
use. Reading a private alias requires native storage access; denied viewers see
a generic container/location. This edits RSC presentation only, never a vanilla
container name, inventory, ownership or routing rule. Shared containers have one
alias regardless of how many interfaces touch them.

Save aliases in versioned aliases.dat with the existing backup/recovery wrapper.
Each record has position, block type, an edit token and a label. Native composite
block add/remove callbacks clear records; unloading does not. Changing block type
invalidates a stale record. A mutation carries the selected container's edit token
so an old window cannot rename a replacement or another container after the
adjacency list shifts. Empty labels restore defaults without inventing ownership.
Include aliases.dat in whole-save backups. The existing non-atomic cross-file
crash-recovery limitation remains; this is not durable dock/controller identity.

VIS-05/06: Each terminal deposit click/bulk action captures requested stack counts
and produces one final summary: accepted units and units unmoved from that
request snapshot. Result opens bounded destination quantities and mixed reasons;
hovering the status also shows the receipt. Withdrawals list source quantities
and backpack destination, retaining the original requested count when backpack
room limits the client request. Source slots changed/locked while queued are left
untouched and counted as unmoved. Later inventory actions wait for the current
deposit action. Closing the terminal cancels unsent/queued work; already committed
transfers stand and any in-flight return follows the existing client protocol.

Budget retries are not final failures or extra accepted transfers. Complete each
summary line once, aggregate repeated destination labels/reasons, and bound detail
rows to eight named routes/reasons plus grouped overflow. Counts use long totals.
Reports use host transfer receipts, never optimistic acceptance. Destination
labels are disclosed only with authority at transfer time; receipts are historical
action metadata, not live inventory access. No per-stack notification is emitted.
Failures distinguish no connected storage, filtered items, full matching storage,
permission denial, native in-use state, network/power failure and changed source.
A full provider that has an acceptable later fallback need not make a fully
fulfilled action fail. Item transfer order, shared budgets and exact keys remain.

Acceptance status: automated alias lifecycle/serialization, invalid name/token,
receipt serialization, duplicate accounting, bounded details, long totals and
mixed/cancelled/retry accounting checks pass (447 total checks). RM-A02 now includes
alias save/reload, lock/claim revocation, native removal/replacement and stale
edit rejection. RM-A03 now includes mixed routed deposits, partial withdrawals,
changed queued stacks and budget retries; every result must reconcile with actual
inventory in host and independent-client playtests. Those gameplay checks remain
pending in M1-TEST-GUIDE.md. M0's in-flight disconnect loss/transport replay and
performance gates are not resolved by receipt deduplication. M2 has not started.

### M0 routing settings authority hardening (October 26, 2026)

The shared host RoutingSettingsService now guards settings reads/writes from the
host UI, co-op packages and player console commands. It uses the same current
native-build and all-installed-disk Configure policy as device naming. This
closes the previous reach-only remote mutation path. Rejected replies expose no
settings and client views clear stale configuration instead of optimistically
showing an unsaved change. Settings payloads with invalid priorities, filter
modes, unknown item names or more than 4096 names are rejected without mutation.
No save or packet schema change is introduced by this increment.

Acceptance: repeat A02 with interface and cabinet routing settings, including a
mixed-owner six-disk cabinet, Configure/claim revocation while the window is open,
empty cabinet, outage, removed/unloaded block, and host versus real client. Repeat
via player console priority/filter commands when console access is enabled. Denied
edits must preserve priority/filter/label across refresh and restart. Automated ACL
policy tests do not constitute native claim/co-op acceptance or resolve the
separate M0 in-flight loss/replay limitation.

### M0 terminal replay protection (October 26, 2026)

XFER-01..03 are implemented with pure request/reply guards and thin game adapters.
The host keeps a constant-size high-water mark per ClientInfo connection using a
weak-key table, shared by terminal store and take handlers. Closing a window never
resets it. The client permits one terminal inventory exchange at a time; pending
withdrawals also block bulk-store clicks. Replies are checked before inventory
insertion, source-slot restoration, overflow drops or result updates. A budget
refusal returns the entire original stack before a fresh attempt is sent.

Packet schemas changed for Store, Take and Give: every peer must update and
restart together. At this terminal increment, cabinet disk returns retained their uncorrelated
path. The cabinet follow-up below replaces that path entirely. No save formats changed. New terminal request/receipt log
ids correlate client sends with host outcomes; the journal remains diagnostic,
never an executable transaction log or proof of client delivery.

Native research: NetPackage defaults to ReliableDelivery=true and Channel=0;
Steam/EOS/LiteNetLib allocate ClientInfo on each connection. NetPackagePlayerInventory
updates separate PlayerDataFile inventory/bag snapshots. NetPackagePlayerData and
GameManager.SaveLocalPlayerData persist native player data separately from RSC
world files. These observations support connection-scoped guards, but cannot prove
atomic player/storage recovery. Full disconnect loss, durable reconciliation and actual native co-op tests remain
open before M2. Cabinet replay protection is implemented in the follow-up below.
Automated tests reproduce duplicate upload/return/withdraw effects with the same
pure guards, including partial/full/rejected transfers, stale sessions, changed
item variants and conservation checks; they are protocol simulations.

### M0 cabinet exchange protection (October 26, 2026)

XFER-04 is built. Cabinet mutation requests use the same host high-water replay
gate and client session/id allocator as terminal inventory transfers. Queries do
not allocate mutation identities. All four mutations have a single acknowledgement
carrying action, success, optional disk item and refreshed cabinet view. The client
validates epoch/id/action and expected item outcome before consuming the reply.
No cabinet uses NetPackageRscGive; uncorrelated item deliveries are rejected.

Insertion reserves its exchange before removing exactly one unlocked backpack
disk. A successful insert has no return; a rejected insert returns the exact
original item key. Removal acknowledges either a failure with no item or success
with the expected disk id. Metadata edits cannot deliver items. Each non-insert
mutation rechecks selected disk id, then current permissions on the host. Host UI
also checks its cached selection against the current slot. Missing/changed disk
selection fails closed. Native removal constructs the disk item before uninstalling
the record, so a missing content definition cannot consume the installed disk.

Cabinet replies wait in memory while the local player is unavailable. Closing or
reopening UI preserves delivery but suppresses stale results. There is no automatic
refund/replay on disconnect. Cabinet request/outcome ids are logged for manual
reconciliation; they are not durable escrow. Cabinet request/state schemas and
cabinet slot projection changed; update/restart every peer together. Save formats
are unchanged. Pure tests cover all reply outcomes, replacement disks, duplicate
requests/deliveries and simulated single-disk conservation. Actual host/co-op,
fault-injection and disconnect/restart acceptance remain pending.

### M0 durable host transfer evidence (October 26, 2026)

XFER-05/06 are built as the next recovery foundation. transfers.dat is a separate
append-only RSCR v1 log, not the rotating journal.log and not an item escrow.
Header: int32 magic 0x52435352, int32 version 1, 16-byte DiskStore.WorldId. Frames
contain int32 payload size, payload and 32-byte SHA256(previous digest + payload),
starting with SHA256(header). Payload: BinaryWriter user string, 16-byte epoch,
int64 request id, bool outcome, operation string, int32 evidence length and bytes.
Evidence v1 stores int32 version, x/y/z, two integer quantities, length-prefixed
canonical item key bytes and a detail string (slot/disk/target/grants or reason).
Intent quantities mean original requested/zero; outcome quantities mean moved
(or cabinet success=1)/returned. No native player-save delivery acknowledgement is
implied. At most 1 MiB evidence is accepted per record; recent inspection is
bounded to 32 rows. File-size bounds also bound retained replay state.

FileStream.Flush(true) completes before a host mutation/result send is authorized.
The ordinary World.Save wrapper does not rewrite this file. Duplicate outcomes,
old requests, another operation's outcome and a later request in an unresolved
same-user/epoch sequence are rejected. New epochs do not rerun old intent records.
A write/flush failure disables the recovery writer; observed mutations with an
unwritten outcome remain uncertain and produce no speculative item reply.

The new readiness packages expose no player records or stock. Every peer must
update/restart together. If no ready response is available, client action status
explains the pause. A readiness response is not a reservation: IO failure between
check/upload/commit can still leave an unanswered pending transfer. This slice
therefore does not close the disconnect/restart item-loss gate, implement client
outboxes, prove native save atomicity or authorize automatic reconciliation.
Outcome evidence records a host observation, not guaranteed persisted provider
state or client delivery. All native fault/co-op and performance acceptance is
still pending. Each intent/outcome adds a durable disk flush; benchmark this cost.

Do not delete/rotate transfers.dat to clear a pause, restore it independently of
player/world/RSC state, or substitute an older .bak. Preserve corrupt/partial
files and restore a whole-save backup for recovery. If only the configured size
limit is reached, preserve history, raise RecoveryFileMb and restart the host.
Checksums detect altered/incomplete frames, not external rollback to an earlier
valid prefix or manual deletion of history. Client IDs are still a vanilla-trust
protocol; a malicious client choosing new IDs is outside the replay guarantee.

### M0 durable client transfer observations (October 26, 2026)

XFER-07/08 are built for terminal Store/Take and cabinet Insert/Remove/permissions/
ownership. Each machine stores its own file at
`<user game data>/RefinedStorageControl/recovery/<world-guid>-<SHA256(platform-user)>.dat`.
The host's transfers.dat remains unchanged; no packet or host-save schema changes.
The shared RSCR v1 framing checks world identity and chained checksums. Client
records are additionally checked against the current player and client operation
tags; a host log cannot be treated as a client file. Existing corrupt/empty client
files are preserved and pause uploads rather than being reset or replaced with
older history. ClientRecoveryFileMb is local, independent of the host log cap.

For network request n, client step 2*n-1 is operation.Send intent/outcome
(prepared request + before-bag / source-observed bag). Step 2*n is
operation.Deliver intent/outcome (validated reply + pre-delivery bag /
applied-observed bag). Paired evidence uses int32 length + first bytes + int32
length + second bytes. Request metadata v1 contains position, amount, source slot,
canonical item key and cabinet selection/target/grants where applicable. Reply
metadata v1 contains returned/requested/moved counts, budget or cabinet-success
flag, and raw ItemValue bytes. Backpack blobs use Bag.Write(Persistency) with no
seed normalization; absent-player reply snapshots are empty. Each record retains
the existing 1 MiB evidence limit. No public inventory snapshot is transmitted.
Two-step ids reject overflow. Four maximum frames are reserved before a source
is touched. Total overhead is four client durable flushes per completed exchange,
plus the existing two host flushes; include this in the pending benchmark.

Source-observed does not prove packet send or native inventory persistence; a
crash between those steps remains uncertain. Reply-observed happens after the
existing request/key/count guard and before consumption or bag/drop mutation.
Repeated matching observations (including missing-player deferral) do not append
or replace the first reply; changed reply bytes are refused. Applied-observed is
written after bag/drop handling and before a budget retry or later exchange. If
that write fails, the in-memory reply guard is already consumed, so the same reply
cannot add items again; new transfers pause and evidence stays unresolved. The
terminal prioritizes recovery faults over its generic pending spinner.

Reload is read-only with respect to inventories. It retains interrupted epochs,
warns locally and never rebuilds old in-flight state. Local rscrecovery displays
up to 32 session cursors, interrupted ones first. New sessions can record their
own independent exchanges; that does not reconcile earlier work. Complete client
records still do not prove provider/player/drop persistence or native save
atomicity. Automatic ownership reconciliation, escrow, cleanup/compaction and
real co-op/crash/performance acceptance remain open before M2.

### M0 host/client phase comparison UI (October 26, 2026)

XFER-09/10 are built. Open a terminal or cabinet and select Recovery in the header.
Each page shows one captured client session cursor, with interrupted cursors first.
Refresh is manual and locally limited to once per two seconds. The host compares
at most 32 identities per query against its loaded index; no journal scan, append,
live inventory access or player snapshot upload occurs. The host binds lookups to
Sender.InternalId and repeats user/epoch filtering in pure projection logic.
Queries outside the current player's known history reveal no other player's rows.

The response echoes a random request token and queried world; the window accepts
only its active token, current evidence world and complete matching identity list.
Closed, replaced or refreshed windows ignore old replies. Unavailable or corrupt
history remains unavailable; it does not become a no-record/rejected outcome.
Wrong-world data is not combined. If the host cursor is ahead of the client cursor,
its later operation/quantities are withheld and the requested outcome is marked
unknown in this view. Exact outcomes expose only their own observed quantities.

The comparison is a triage aid, not native save proof or ownership reconciliation.
Host intent plus client reply/application is an evidence conflict; host outcome
plus a missing client application stays uncertain; both observed completion still
retains the save-persistence caveat. No screen controls alter records or inventories.
On the host itself, the screen explains that direct host transfers do not produce
client evidence and points to host-local rsc recovery for remote request records.

New comparison packages and UI require matching peer updates/restart; existing
host/client RSCR files remain unchanged. Automated projection/classification
checks are pure evidence; actual native UI, co-op identity filtering, stale packets,
crash capture and performance acceptance remain pending. Automatic refunds/escrow,
native persistence proof and safe compaction are still open before M2.

### M0 player-save checkpoint slice (October 28, 2026)

| ID | Requirement |
|---|---|
| XFER-11 | Recovery may manually request a player-backpack checkpoint only from a local application-observed row and exact authenticated host outcome. Send only world/epoch/request/operation and SHA256 of the recorded post-application bag. Request an ordinary CURRENT native snapshot; never apply historical inventory. Host reads only primary .ttp version 62, never fallback .bak, and confirms exact saved backpack bytes (and submitted bytes on callback). Save callbacks alone are not proof because native Save catches failures. |
| XFER-12 | Append/flush checkpoint intent and matched bag/file hashes with UTC readback time in world-bound player-checkpoints.dat using RSCR v1. Independently cap with RecoveryFileMb; preserve bad/full history. Identity/operation/digest repeats are idempotent; refuse changed digests, foreign users/worlds and uncertain/future host outcomes. Queries expose only the authenticated sender's exact checkpoint; never substitute a newer cursor. At most one armed check per user, one manual attempt per two seconds and 128 users per host lifetime. |
| XFER-13 | A match proves historical readback of that backpack snapshot only, not native fsync durability, latest player state, provider/disk save or overflow-drop persistence. Mismatch/missing/unavailable is unknown, not loss/refund authority. Checkpoint faults cannot silently clear transfer tombstones or enable recovery. Automatic reconciliation, escrow and compaction remain open. |

Acceptance: with matching updated peers, complete remote Store/Take and cabinet
exchange, open Recovery, Refresh and Check player save on a completed row without
changing the backpack. Refresh after the native snapshot: expect an exact-match
readback. Change a bag item/lock before checking a new row and expect uncertainty,
never a refund. Repeated clicks, stale/newer/foreign requests, absent/corrupt/full
checkpoint files and failed native writes must not claim a new match. Restore
whole-save history across host restart: a match remains historical, not an item
entitlement. Preserve primary/backup player files unchanged by the readback code.

### M0 live terminal reply resume (October 28, 2026)

| ID | Requirement |
|---|---|
| XFER-14 | Recovery offers manual Resume terminal reply only for source-observed terminal Store/Take sessions with matching original prepare metadata and exact live post-source backpack bytes. Recheck evidence, identity, key/count and room for the full original quantity when delivering. Reject prepared/reply/application-observed, malformed, changed/rolled-back bag and cabinet cases. Never reconstruct a source snapshot or retry the original storage mutation. |
| XFER-15 | During one host-world lifetime retain at most 256 latest authenticated user/epoch terminal replies, each at most 16 KiB, after durable outcome and before normal send. Grant the exact raw item/receipt body only to a different connection for the same user after the original connection is removed and an exact current host outcome is verified. Consume the sole grant before sending. No same/older re-cache or duplicate click/reconnect may recreate a grant. Full/oversized/absent caches leave recovery unavailable; normal sends continue. |
| XFER-16 | Clear live reply authority at host-world load/shutdown; never rebuild it from disk evidence alone. Lost resumed delivery, changed bag, failed evidence IO and uncertain application grant no refund or repeated resume. Pending resume blocks other client inventory mutations and survives window close in memory until reply/disconnect. Apply through existing reply/conservation/evidence guards; a recovered budget refusal must not requeue a deposit. This scope does not solve cabinets, provider restart persistence, native save atomicity or safe evidence compaction. |

Native acceptance for XFER-14..16 is deferred to the owner's combined milestone
run. Automated checks establish pure eligibility, snapshot matching, metadata
reconstruction after client-log reload, one-time grant consumption, auth/id/op
isolation, cache bounds, quantity conservation and host-restart refusal. They
are not Steam transport/disk-save acceptance. Existing RSCR versions and normal
transfer packet bodies remain unchanged; both peers need the new package types.

### M0 cabinet reply resume (October 28, 2026)

| ID | Requirement |
|---|---|
| XFER-17 | Recovery -> Resume reply supports source-observed cabinet Insert/Remove alongside terminal Store/Take. Decode original prepare metadata, exact one-item/source-slot/selected-disk/position/detail fields and unchanged live post-source bag. Reject unknown/malformed metadata, wrong source-change direction, prior reply/application observations, ownership/ACL mutations and nonmatching current host outcomes. Recheck at delivery; require an empty unlocked slot for any possible carrier, even if the original result may be no-item. |
| XFER-18 | Retain only cabinet exchange identity/action/result/item/message, never historical CabinetView/stock/owner/allowlist/candidates. Share the existing 256-session/16 KiB reply cache and sole pre-send grant with terminal recovery. Successful remove must return the selected disk in the current world, with its record present, uninstalled and unchanged custody. Bind cabinet envelopes to the current DiskStore runtime id and per-disk custody version; create/install/uninstall/cabinet removal advances it, destroy invalidates it, exhaustion fails closed. Do not serialize these stamps or reconstruct grants after restart. |
| XFER-19 | Resume only original acknowledgement/delivery through existing cabinet guards and durable client reply/application evidence. Successful insertion returns nothing, failed insertion returns only the exact uploaded key, successful removal returns one selected disk. Originally rejected blank/foreign/missing carriers remain unchanged and do not create records; a disk destroyed or moved since live capture cannot be reissued. Never rerun install/remove/ACL/ownership actions or apply historical cabinet views. Query any open cabinet with current authority. Host-restart/lost-grant/uncertain-application recovery remains unsupported. |

Queued acceptance: controlled lost original replies for successful/rejected
Insert/Remove, first-use blank disk ownership and exact disk identity/content
conservation, changed/rolled-back/full/locked bags, repeated clicks/reconnects,
installed/destroyed/install-then-remove disk states, permission revocation with
no historical cabinet-view disclosure, window close/stale response and regular
terminal regression. Run together at the next major milestone, not per slice.
Generic resume package types replace terminal-only names; matching peers and
restart are required. Normal transfer/cabinet packet bodies and save formats
remain unchanged. Automated checks do not establish native Steam acceptance.

### M0 checkpointed cabinet restart delivery (October 28, 2026)

| ID | Requirement |
|---|---|
| XFER-20 | Retain the exact original CabinetInsert/Remove exchange after main outcome and before normal send in world-bound cabinet-outbox.dat (RSCR v1). Independently cap with RecoveryFileMb and 256 total retained original user/epoch/request identities, each body at most 16 KiB. Validate deterministic ledger identities; preserve all prior grant tombstones except entries cleared under XFER-43. Cap/fault cannot recreate authority. No historical CabinetView is stored. Existing save formats remain unchanged. |
| XFER-21 | Seal a staged reply only while original store runtime/custody remains valid and primary disks.dat, flushed/read directly without .bak fallback, hashes identically to the live serialized store. Hash streams with a 64 MiB ceiling. Checkpoint after disk save; orderly shutdown saves/seals digital state before closing its stream. Never promote prior-runtime unsealed history after reload or write provider state at claim time to manufacture a match. |
| XFER-22 | Saved cabinet delivery after host restart requires exact retained checkpoint, unchanged current primary/live provider fingerprint, exact current host outcome, a different disk-store runtime, valid original disk world/id/record/uninstalled state and loaded zero-baseline custody. Preserve original source/reply guards. Durably flush a FINAL grant tombstone before returning bytes. Same-host captured disk grants must also retire the durable entry; a live unsealed stage closes without provider proof first. Lost delivery/flush errors never authorize another grant. |
| XFER-23 | All resume paths require the source snapshot digest to match the FIRST native backpack admitted for that transport ClientInfo, captured at SetClientEntityId. Never replace it from later player saves or window actions. Client sends only a 32-byte digest after validating its durable source phase/current bag. A native-restored upload moved elsewhere after join cannot become recovery-eligible. Missing/mismatched proof refuses without inventory mutation or guessed refunds. |
| XFER-24 | Recovery comparison exposes only the requesting authenticated player's exact outbox stage/checkpoint/grant status, with stale-world/token/id checks unchanged. Grant-issued means delivery uncertain, not native-save completion. Keep physical/mixed terminal restart recovery, general cross-file crash atomicity, uncertain client application, lost resumed-grant retry and evidence compaction open. Native acceptance remains queued for the owner's combined milestone. |

Acceptance queued: controlled lost original cabinet replies through clean host
restart and through crash-before/after provider save/checkpoint/grant flush;
exact current provider hash/live state and loaded custody are required. No saved
grant for absent/changed/rolled-back/corrupt/capped snapshots, unsealed old history,
wrong world/user/id/op, intervening custody cycles or previously issued grants.
Verify same-host grants cannot be issued again after restart. Test original native
join bags with restored sources moved elsewhere: current matching bytes alone
must not pass admission. Normal transfers and terminal live recovery regressions
remain part of the combined run. New resume/comparison wire fields require both
peers updated/restarted. Preserve outbox alongside the whole host save and all
clients' evidence; never restore only an older ledger file.


### M0 terminal provider provenance (October 28, 2026)

- **XFER-25:** Remote terminal Store/Take outcomes retain bounded live provider
  identity and before/after fingerprints for touched eligible storage. Physical
  content fingerprints include ordered raw item state/counts/locks; disk content
  fingerprints include exact deterministic record state. Missing/oversized/failed
  captures explicitly remain incomplete and do not abort normal delivery.
- **XFER-26:** Recovery exposes an authenticated exact-request capture summary;
  provider identities/hashes/contents/ACLs remain host-side. Old no-trailer outcomes
  stay readable. Live fingerprints never establish native provider persistence,
  ownership, refund authority or terminal restart-delivery authority. Crash before
  outcome remains uncertain; no inventory replay is introduced.

Acceptance: single/mixed/deduplicated multi-block providers, exact item metadata,
size/count limits, malformed/legacy evidence and request/world/player isolation;
native save/readback/performance/UI cases queued in M0-TEST-GUIDE.md.


### M0 manual digital-provider readback (October 28, 2026)

- **XFER-27:** Recovery offers a manual exact-own-terminal-outcome provider check.
  Only captured digital provider post-state may be compared against read-only
  primary disks.dat and live state, with world/id/cabinet/slot/record/ACL equality,
  bounded file/input sizes and no backup fallback or forced save. All captured
  digital providers must match before recording a historical checkpoint.
- **XFER-28:** Preserve exact request provenance plus successful file hash/time
  in a separate bounded, durably flushed provider-checkpoints.dat. Existing
  success is immutable; missing/malformed/unsaved/changed state stays uncertain.
  Mixed/partial coverage never implies physical/uncaptured persistence, native
  fsync, current ownership or terminal restart-delivery entitlement. Authenticate
  sender/request/world, bound manual IO, and keep diagnostic faults independent
  of normal transfers. No source replay/provider mutation is introduced.

Acceptance: digital/mixed/physical-only coverage, primary rollback/corruption/
locks/capacity, lifecycle, isolated identities, unchanged inventories and Recovery
layout/performance; native cases queued in M0-TEST-GUIDE.md.


### M0 physical primary chunk envelope foundation (October 29, 2026)

- **XFER-29:** Manual provider checks can read primary chunk envelopes associated
  with captured canonical physical provider positions, using a bounded read-only
  sector adapter with no native world load, backup fallback, file creation or
  forced save. Deduplicate chunks, validate supported headers/coordinates and
  refuse invalid/overlapping/out-of-range allocations or inflation beyond bounds.
- **XFER-30:** Preserve exact request/provider provenance and successful envelope
  coordinates/hashes/time in separate world-bound physical-chunks.dat. Scope
  requests/status to authenticated own exact terminal host outcomes. Bound manual
  IO; preserve uncertain/faulted histories. Envelope readback never establishes
  container existence/content equality, full body integrity, concurrent snapshot,
  native fsync, ownership or terminal restart-delivery permission.

Acceptance: positive/negative coordinates, primary read-only behavior, malformed
format/bounds/overlap/inflation, deduplication, auth/lifecycle/flush isolation and
honest historical UI wording. Actual container decoding/comparison remains open;
native cases stay queued in M0-TEST-GUIDE.md.


### M0 restricted physical content comparison (October 29, 2026)

- **XFER-31:** For supported saved composite storage sections, isolated bounded
  decoding can compare slot order/counts/locks/raw item state against captured
  post-transfer fingerprints. Validate block/position/size/type identity and fail
  closed on unsupported contexts. Native chunk/TE/feature/item instantiation or
  historical inventory writes are forbidden for this diagnostic.
- **XFER-32:** Promote physical evidence to historical content-match status only
  when ALL captured physical providers match in primary AND currently accessible,
  unused live state. Preserve immutable legacy envelope-only records. A match
  excludes uncaptured/digital state, cross-file atomicity, current ownership and
  terminal restart-delivery authority. Record native coverage gaps explicitly.

Current supported context: inspected v47 entity-free chunk with composite-only
TEs, TE19/composite18/storage20/grid2/item9 and no grid preferences. Unsupported
native contexts and in-game acceptance remain open in M0-TEST-GUIDE.md.


### M0 saved preference coverage (October 29, 2026)

- **XFER-33:** Modern saved storage-grid preferences can be validated/skipped using
  the inspected player-id/toolbelt/equipment/bag format with bounded total entries,
  item nesting and exact field boundaries. Preference copies are never storage
  stock, fingerprint inputs or native player/inventory mutations. Malformed or
  unsupported preference data must prevent physical content promotion, leaving
  normal transfers and other recovery diagnostics independent.

Acceptance: absent/empty/all-present preferences, equipment nulls, metadata items,
shared count cap, truncation/flags/unknown formats, unchanged stock/fingerprints
and following grid-field alignment. Native acceptance remains queued. Preference
presence alone is no longer unsupported; entity/non-composite gaps remain open.


### M0 powered-neighbor native coverage (October 29, 2026)

- **XFER-34:** Inspected modern saved PoweredBlock/PowerSource neighbors may be
  skipped in isolated physical readback using exact TE19/powered1/local18 field
  boundaries and bounded wires. Validate identity/presence/version/flags, create
  no native power or inventory objects, and never treat wire/power/fuel fields
  as stored stock. Unknown/truncated layouts must refuse content promotion even
  when preceding storage was decoded. Existing saved/live and history rules hold.

Acceptance: powered/source neighbors before/after storage, all known power enum
values, maximum wire count, preferences composition, malformed versions/flags/
positions and truncation. Actual native/co-op/performance acceptance remains
queued; other non-composite types and entity-bearing chunks remain unsupported.


### M0 auxiliary saved native devices

- **XFER-35:** Isolated physical readback may skip inspected modern ranged/melee
  trap, trigger and light records with exact inheritance/version/owner/enum/field
  framing. Their state must never be restored or counted as storage stock. Reject
  malformed/unknown/truncated layouts, including trailing records after storage.
  Existing comparison, auth, bounds, immutable history and no-delivery rules hold.

Acceptance: neighbor ordering, trap inheritance markers, all trigger variants,
optional owners, native light framing, truncation/flags/lengths/versions and
preference composition. Native acceptance remains queued for the milestone.


### M0 maintenance and guarded terminal restart recovery

- **XFER-36:** Verified evidence compaction retains every identity/high-water mark,
  original pending intent and latest four phase ids with all original bytes.
  Flush/verify a distinct candidate, then atomically replace the primary. Keep
  previous generation forensic-only. Corruption/interrupted publication cannot
  invoke backup fallback or clear tombstones. Expose Maintenance in Recovery.
- **XFER-37:** A recovered response may retry only the original token and exact
  world/epoch/id/op/source digest on its original authenticated connection. Cache
  immutable response bytes, reserve before claiming and never invoke a claim
  twice. Connection/world reset, altered requests and bounded-cache exhaustion
  grant no new authority. No cross-connection retry of a retired grant.
- **XFER-38:** Isolated physical readback may skip inspected EntityCreationData38
  nonplayer/drop/falling/tree/drone framing and workstation50/queue2/recipe1/
  completion1/sleeper18 records. Bound counts/strings/blobs/nesting, validate all
  framing and reject unsupported/truncated layouts. Never instantiate entities,
  stations or recipes, or count their copied inventories as provider stock.
- **XFER-39:** A separate terminal-outbox.dat may retain exact original Store/Take
  response bytes only for complete known provider footprints or an original host
  outcome proving zero movement. Seal only exact primary/live provider post-state
  after ordinary saves. Before new remote mutations, audit the loaded world and
  durably retire unproven current replies; later gameplay cannot create admission.
  Saved claims require exact current host outcome, original source/join proof,
  immutable startup admission, unchanged primary/live post-state, loaded digital
  custody baseline and the same physical provider instances. Durable one-time
  retirement precedes any response; no routing mutation is replayed.
- **XFER-40:** Surface limits explicitly: at most 256 retained outbox identities,
  16-provider complete footprints and 16 KiB envelopes, configured file caps,
  unsupported/unloaded startup contexts and uncertain application. Compaction
  grants no authority and erases only the outbox identities allowed by XFER-43. SAVE-02 cross-file uncertainty
  stays held; native co-op/fault/performance evidence is required before M2.

Acceptance: all automated projection/corruption/atomic-publication, original
client source/reply phase retention, same-token retry/callback-once, native-frame
fixture and startup rollback/replacement/mixed-provider cases pass. Execute the
new combined native matrix before declaring M0 accepted. A later matching count,
provider reload, new transport or maintenance cannot revive a retired reply.

### M0 cabinet startup admission parity

- **XFER-41:** Audit saved cabinet replies before enabling new remote mutations,
  using their original exact host outcome, checkpoint, primary/live disk snapshot
  and loaded custody baseline. Durably retire unproven current replies; matching
  later gameplay cannot create eligibility. Claims require immutable startup
  admission plus the existing fresh state/source checks and one-time grant.
  Preserve successful admission through maintenance. If the initial audit or
  its prerequisites fail, same-runtime retries may finish retirement only; they
  must not reevaluate either cabinet or terminal eligibility from later state.
  Cabinet recovery storage must be ready before new remote mutations proceed.

Acceptance: both cabinet actions, valid and absent/mismatched checkpoints,
retirement/compaction/reload, foreign/superseded/uncertain host identities,
retirement flush and proof exceptions, unavailable initial prerequisites and
same-runtime maintenance after failure. Terminal uses the same failed-attempt
rule. Native fault/co-op acceptance stays pending; SAVE-02 still applies.

### Outbox capacity

- **XFER-43:** Terminal and cabinet outboxes may clear an entry, including its
  grant tombstone, only when the durable host log holds a later request id for
  the same user and session. Every claim needs that exact current host request
  and host ids only increase, so a cleared entry could never be claimed. Clear on
  open from 128 retained entries, and when a reply arrives at the 256 limit. Use
  the existing verified atomic replacement and keep the previous file. Host log
  identities are never cleared. Each session's latest reply stays, so the limit
  now applies to sessions rather than to every transfer.

### M0 recovered-response player availability

- **XFER-42:** A correlated recovered terminal/cabinet response received while
  the local player or initialized backpack is unavailable must remain pending
  in one immutable, bounded 16 KiB session inbox. Stop dispatch retries once a
  response is retained. When available, consume the inbox once and revalidate
  the original source/evidence, item identity, capacity and conservation through
  existing delivery guards before inventory application. Closing UI cannot
  discard it. Exact duplicates cannot replace it; conflicting/invalid payloads
  hold delivery; foreign identities cannot populate it. Session reset clears
  the buffer with no refund or cross-connection replay authority.

Acceptance: all four exchange types, missing player, delayed availability,
immutable copies, exact duplicates, stale token/world/epoch/id, single consume,
conflicts, invalid/max-size/empty payloads and composed dispatch-cache fixtures.
Native lifecycle/transport tests remain pending; volatile deferral does not
prove cross-disconnect durability or resolve uncertain application.

## Owner decision: defer M0 testing and start M2

The owner explicitly authorized M2 implementation while deferring M0 native
acceptance. Earlier sequencing gates are overridden for this work; M0 remains
unaccepted and its fault/co-op/performance cases remain queued. Implement the
ROADMAP LOAD-01..07 scope: personal exact-item restock profiles, backpack shortage
preview and explicit bounded withdrawal through existing authoritative routing.
Preserve recovery evidence, access checks, budgets and known SAVE-02 limitations.
Start with profiles, versioned host persistence and a read-only shortage planner;
terminal UI, authenticated co-op endpoints and restock execution follow.

## M2 loadout requirements and first foundation slice

The owner authorized ROADMAP LOAD-01..07 while deferring M0 testing. M0 is not
accepted and no generic SAVE-02 crash/refund guarantee is added.

| ID | Required behavior | Current implementation |
|---|---|---|
| LOAD-01 | Personal named profiles with create/rename/duplicate/delete and zero-target removal; 20 profiles/40 lines by configurable default. | Core, terminal editor and authenticated endpoint built; native acceptance pending. |
| LOAD-02 | Stackable supplies only; exact variants, no equipment/disks/substitution. | Exact names/keys and native supply/ownership/stock eligibility checks built; native acceptance pending. |
| LOAD-03 | Show target, backpack held, missing and accessible stock without reservation. | Planner, local backpack and authorized network stock UI built; native acceptance pending. |
| LOAD-04 | Explicit withdrawal of shortages only; no auto-craft, overflow drops or surplus clearing. | Host/remote implementation complete; native/co-op acceptance deferred. |
| LOAD-05 | Revalidate access, reach, topology, power, counts and stock per transfer; share budgets/fairness and stop pending work on close/disconnect. | Queued host/remote dispatch implemented; native/co-op/fault/performance acceptance deferred. |
| LOAD-06 | Repeated clicks/retries cannot duplicate restocks; cancellation preserves completed transfers. | Frozen runs, exact durable/application receipts and cancellation implemented; native/co-op acceptance deferred. |
| LOAD-07 | Host profiles per world/stable player identity; private edits; versioned reference-only saves; unresolved mods preserved/skipped. | RSCL v1 persistence and authenticated endpoint built; native acceptance pending. |

Foundation details: positive per-profile edit revision; immutable snapshots;
1-40 character names following existing label validation; exact item bytes plus
canonical item name prevent numeric-id reuse from silently substituting types.
The host must derive the actor from authenticated identity, never a payload field.
Lower configured limits preserve saved profiles and existing-line edits/removal;
new additions and duplicates obey current limits.

Technical bounds: 100 profiles/player, 200 lines/profile, 1,024 players, 4,096
profiles and 16,384 total lines per file; 16 KiB/item key, 8 MiB reference budget
and 16 MiB input file bound. Normal configurable defaults remain 20/40. These are
metadata bounds, not F12 transfer decisions. The preview saturates aggregate
counts; AvailableForShortage is a stock estimate, not proof of backpack room.
Only the caller's backpack and currently accessible stock enter the planner;
unknown references offer zero stock. No inventory/provider mutation is performed.

Profiles load from world-matching primary or metadata backup. If both fail,
preserve both and disable only profiles. Save validates/flushed temporary data
before atomic publication; an existing temporary file is preserved/refused.
When recovering a bad primary from backup, do not overwrite that good backup
with the bad primary on the next save. These metadata backups never authorize
inventory grants and do not change recovery-journal backup rules.

Acceptance: private owners, immutable snapshots, stale edits, independent copies,
zero removal, configured/world bounds, lowered limits, stable type/variant keys,
partial/surplus/unresolved stock, overflow-safe counts, deterministic round-trip,
wrong-world/version/duplicate/truncated/oversized metadata and real filesystem
publication/backup/conflict fixtures. Native UI, co-op and restock checks remain
pending; no console commands are introduced as a substitute for that UI.

### M2 editor and co-op metadata acceptance

LOAD-01/02/03/07 now include a separate terminal-header Loadouts editor and two
new request/view packages. Each metadata request uses a connection epoch and
increasing id; each response binds world, window, epoch and exact current id.
Private actor identity comes only from authenticated ClientInfo (or host-local
platform identity), never request data. Require the existing terminal role,
current world and reach <=8 blocks. Current provider/power/access/in-use/locks
filter stock. New references require current stock or the sender's native latest
Bag2/Grid2 snapshot, bounded to 1 MiB and 4,096 slots with no preference stock.
This snapshot confers metadata selection only, never recovery/inventory grants.

Quality gear, armor, modifiers, quest equipment, disks and nonstackable definitions
are excluded. Check canonical type name before native reconstruction, then validate
all item framing. Existing unresolved lines remain editable/removable by private
profile id, frozen revision and original index. No item is transferred by these
packages. Preview estimates refresh every two seconds and reserve nothing.

Wire body <=60 KiB; profile list <=100; row lists <=6 each and <=20 KiB per list.
Variable byte-budget pages retain exact keys and use explicit next offsets.
UI line selection and the first name keystroke retain the original revision.
Stale/duplicate metadata replies cannot overwrite a newer window. If an ack is
lost, Refresh after five seconds resynchronizes without replaying the mutation.

Acceptance: shared dispatcher private/stale edits and source denials; connection
replay; bounded/truncated/corrupt command/view codecs; maximum-size pages; canonical
type/gear exclusions; pure native-bag fixture framing. All pass automated checks.
Native rendering, permission drift, actual co-op, save/reload and large-packet
transport remain queued. Bulk backpack capture and restock execution are next.

### M2 editable backpack capture acceptance

LOAD-01/03/07 now include Capture backpack as a volatile review stage. Gather
supported supply references and aggregate exact variants from backpack only;
never toolbelt, equipment or preference copies. Remote capture reads only the
authenticated sender's bounded native latest bag snapshot. Targets are frozen
at capture, independently editable and removable; later bag changes do not
recapture. Eligibility filtering remains the current supply adapter's job.

Bind the private draft to world/actor/connection/window, nonce and positive
revision. Saved-profile edits are blocked while reviewing, and draft mutation
cannot change references or persistent profiles. Discard/new window/disconnect/
world reset abandons unsaved state. Explicit Save as new loadout validates all
current quotas, uniqueness and reference bounds before one atomic profile
publication. Failures retain the draft with no partial profile or overwritten
old profile. Confirmation consumes the draft; a lost ack can resynchronize by
query without republishing. Existing connection replay and response guards apply.

Permit review above the configured line limit up to 200 distinct supply kinds;
refuse larger captures, more than 4,096 source slots, empty supported captures
or aggregate targets beyond positive int range, without silent truncation.
No inventory transfer/crafting/drop is performed. Draft fields extend the view
schema; all peers update. RSCL profile file format remains v1.

Acceptance: aggregation/variant ordering, immutable targets, source drift,
revision/session isolation, atomic profile/line/name quota failures, explicit
save/discard, duplicate/lost acknowledgements, draft codec and persistence tests
pass in the 1,900-check suite. Native rendering/co-op/save acceptance is pending;
LOAD-04..06 restock delivery remains unimplemented.

### M2 restock coordinator foundation

LOAD-04..06 have a pure execution model, not native delivery integration yet.
Freeze the selected profile revision for each explicit run. Propose one exact
supply batch at a time from fresh shortage/stock/room/stack observations and visit
lines round-robin. Shared-budget deferral produces no pending attempt. Cap total
delivery per line to its first observed shortage, so ongoing player consumption
cannot turn Restock into automatic replenishment. Future profile edits affect
future runs only. Filled/partial/blocked/cancelled results retain exact confirmed
counts and never imply inventory recovery permission.

Only a matching outstanding run/sequence receipt may credit actual delivery, at
most the requested count. Duplicate/stale receipts are inert. Cancellation must
stop new work without forgetting in-flight custody; uncertainty blocks new runs
until the existing recovery path establishes the outcome. A late/recovered
receipt retains delivered counts and ends the cancelled operation. Native adapters
must preserve one session per authenticated actor/world and use existing durable
transfer IDs, shared budgets/fairness and global pending gates. Observations and
pure run IDs alone grant no storage or player-inventory authority.

Pure fixtures cover bounded batches, live count drift, line fairness, partial
stock/room, budget wait, blocked lines, duplicate/wrong receipts, cancel/late ack,
uncertainty and finite consumption. Native adapter/UI integration and RM-A04/A05
remain pending; M0 testing remains deferred.

### M2 host restock integration status

LOAD-04..06 now have host/solo UI and queued synchronous delivery, pending native
acceptance. Validate the actor-owned profile revision, freeze targets, and use
backpack-only holdings and exact reference variants. Recheck live world/window/
terminal/reach, topology/power, access/in-use stock, counts and room for every
queued dispatch and budget retry. Reuse TransferService.Withdraw and the shared
controller budget. Yield exhausted-budget owner turns while preserving owner
FIFO; bound frame attempts. Cancel/close stops future work and retains actual
completed counts; native mutation uncertainty blocks rather than replays.

Expose Restock backpack, Cancel restock and per-line/aggregate delivery results
to the local host. Remote controls remain absent until co-op delivery can retain
an in-flight overflow without dropping or crediting undelivered items. Ordinary
remote Take behavior is not a compliant restock transport. No new journal/profile
format or durable host SAVE-02 guarantee is introduced. Current suite: 7,473
checks plus static layout/localization checks; native RM-A04/A05 remain pending.

### M2 retained delivery prerequisite for remote restock

LOAD-04's no-overflow-drop requirement now has a co-op Take application path.
After authenticated reply validation and durable reply observation, retain the
payload as one pending delivery; wait for full remaining backpack capacity before
insertion. Never mark application at source debit, reply receipt or guard
consumption. Credit application only after all items enter the backpack. Track
unexpected partial insertion by exact remainder; replayed replies cannot create
another held payload. Mutation/evidence uncertainty blocks further work rather
than guessing an outcome or refund. Close does not discard retained items.

Use existing reply evidence and identity checks. No new inventory custody file,
wire/file schema, startup grant or replay of Deliver intents is introduced.
Disconnected/crashed retained delivery stays subject to current SAVE-02/manual
reconciliation limits. Store and cabinet return behavior is unchanged. Remote
restock UI, host shortage validation and actual-application progress correlation
remain pending. 7,500 checks pass, including pure quantity/evidence fixtures;
native/co-op/no-drop acceptance remains open.

### M2 completion record: LOAD-01 through LOAD-07 implemented

Remote Restock is now integrated with bounded private command/state messages,
authenticated actor/world/profile revision, one frozen host run and one bound
Take per proposal. The existing durable Take journal and reply guard remain the
inventory admission boundary. Queued withdrawal revalidates current native sender
backpack, connection/window lease, reach, topology/power, provider permissions/
in-use, stock, room and controller budget. Batches share owner turns and preserve
per-owner ordering. Remote server EntityPlayer.bag is never the bag authority.

Application credit requires the exact bound epoch/id and full known outcome,
not a proposal, source debit or received reply. The client emits it only after
full retained placement and applied evidence. Duplicate/late receipts are inert;
missing receipt responses can be polled/retried without another withdrawal.
In-flight target changes also constrain retained application. Zero-room results
end a blocked line rather than continuously proposing the same unfillable batch.

Cancel/close/known disconnect or a six-second heartbeat lease stops dispatch;
already committed custody remains deliverable. Native/journal uncertainty blocks
new work rather than creating compensation. A proven original Take recovered
through existing M0 gates may acknowledge a surviving binding by original durable
identity; this conveys metadata progress only, never a grant/replay of inventory.
All receipts retain the existing client-owned inventory trust model.

Take's wire schema changes; all peers update together. RSCL v1 and recovery file
formats/grants remain unchanged. Implementation is complete; native RM-A04/A05,
UI/co-op/fault/performance acceptance is deferred, not passed. 7,536 checks plus
static layout/localization validation pass. Current authoritative handoff and
combined test run are at the tops of M2-STATUS.md and M2-TEST-GUIDE.md.

Room heartbeats bind to the pending durable transfer and may reduce its queued
capacity but never raise it above admission. Full placement rechecks live room
and target capacity independently; remote snapshots remain point-in-time inputs.

## M3 started: RULE-01 through RULE-05 foundation

Owner authorization: Start M3 after M2 implementation. Deferred M0/M2 acceptance
is not a pass. M3 starts with immutable priority/filter snapshots, private per-
world/player libraries with revisions/quotas, bounded world-bound RSCP v1 codec
and explicit one-target before/after confirmation. Names are suggestions only;
Overflow is unfiltered priority 100 with normal equal-priority matching/ties.

A snapshot contains explicit canonical item names/mode/priority only, no label,
ACL, owner or quantities. Apply revalidates trusted authority before reading the
target, requires matching actor/world/target and unchanged routing, preserves
latest label and consumes confirmation before publisher invocation. Native adapters
still must verify role/reach/Configure and resolve or refuse missing item names.
The pure types never authorize native settings or move inventory themselves.

Bounds: 20 presets/player, 1,024 owners/4,096 presets/world, 8 MiB accounted
metadata, up to 4,096 explicit names and 48 KiB/rule. Refuse oversized snapshots
whole. Unknown names persist in metadata without instantiation or substitution.
RSCP reader rejects unknown version/world, malformed counts/text, duplicate ids,
trailing or truncated data. Native file lifecycle/UI/co-op integration remains
pending. Current status and acceptance plan: M3-STATUS.md, M3-TEST-GUIDE.md.

### M3 persistence, clipboard and native service integration

RULE-01/05 now have presets.dat host lifecycle and a trusted native service layer.
Load after disk world binding; save dirty metadata on World.Save/early shutdown;
reject cross-world/path writes. Primary/validated metadata backup recovery must
preserve invalid generations, orphan/existing .tmp and known-good backups. Flush
and validate a new exclusive candidate before publication. Unreadable libraries
or save failures do not disable normal storage/recovery. No inventory/journal
backup fallback is introduced.

A per-actor/world/connection RoutingPresetSession keeps clipboard across device
windows but invalidates prior preview on window change. Recopying does not mutate
reviewed after-values. The native RoutingPresetService revalidates reach and
existing Configure/native authority on source capture, preview and publication;
unknown selections are preserved in libraries but refused by native application,
never silently omitted. Labels, disk ACLs/owners and contents are not copied.
Callers must supply authenticated actor/player and connection-private context.
UI/co-op endpoints remain pending. Native lifecycle/permission tests are deferred.

### M3 implementation complete: RULE-01 through RULE-05

Host and authenticated co-op preset UI is integrated at interface/cabinet Settings
-> Presets. Personal saved snapshots support current-source capture/replace,
rename/delete, connection-private copy/paste, saved/Overflow preview and explicit
Apply/Discard. Before/after priority/mode/counts and complete sorted explicit
selections are paginated twelve per column, with twenty summaries and 60 KiB
frames. Names grant no classification. Overflow keeps ordinary priority-100 ties.

Sender-derived actor/player and world/epoch/window/request correlation bind RPCs;
monotonic command sequences span windows. Uploaded rules/owners are not inputs.
Native authority/reach/role and item names are revalidated. Stale routing and
replaced/reloaded live tile entity/block type invalidate confirmation. Labels,
ACL/owner and inventory remain outside routing snapshots/publication. A consumed
confirmation cannot repeat; lost replies permit queries, not automatic mutations.
Close/discard/window/world changes clear appropriate preview/session state.

New packages/window require complete same builds on every peer. RSCP metadata
format is unchanged. Current evidence: 7,982 automated checks including protocol,
full pagination and prior file/session fixtures; static layout/localization
validation passes. Native UI/Steam/permission/save lifecycle/target replacement
and regressions remain deferred. Current handoff/test run are at the tops of
M3-STATUS.md and M3-TEST-GUIDE.md. No M0/M2 acceptance or recovery guarantees change.

## M4 started: STOCK-01 through STOCK-05 pure foundation

Owner direction continue to m4 authorizes this milestone after M3 implementation;
deferred native acceptance is not a pass. Personal world/actor/controller Guid
sets hold exact M2 item targets with revision/tombstone protection and quotas.
The native chunk-backed controller binding adapter is now built; lifecycle
acceptance is pending. Never substitute coordinates, labels or NodeId hashing
for instance identity or native permissions.

Shortage uses currently accessible STORED quantities only. Backpack and pending/
uncollected output do not count. Viewer-visible work may provide separate own
attributable output and a relevance warning, not stock/reservation/exclusivity.
Unknown references remain unresolved. All candidate exact-output recipes remain
explicit choices. Rounded-up goal and bounded manual batch use long arithmetic;
current request cap and readiness still apply. Explicit smaller batches are allowed.

Confirmation refreshes scope/revision, shortage/work, selected recipe/batch and
native review signature before one ordinary manual request. Publication consumes
the confirmation even if its outcome throws; never recursively replenish or auto-
retry/compensate. Native permission/unlock/tools/fuel/cost/station/reserve/countdown
checks remain required at actual request. Pure CanSubmit/signature is no authority.

Fixed first-slice bounds: 64 scopes/player, 64 lines/scope, 1,024 owners/4,096
scopes/16,384 lines/world, 8 MiB accounted reference metadata; empty scopes retain
revisions. Target persistence and controller chunk metadata are now implemented;
native planning and terminal/co-op controls are also implemented. Native identity,
permission, crafting-effects and lifecycle acceptance remains open. See
M4-STATUS.md and M4-TEST-GUIDE.md; native tests remain deferred.

### STOCK-01 persistence and placed-instance binding

Host stocktargets.dat uses bounded RSCK v1 world/actor/controller-Guid/revision/
exact-reference records. Validate the entire file before publication. Preserve
unknown references and empty revision tombstones; reject wrong-world, duplicate,
invalid, oversized and trailing data. Validated metadata-only backup fallback is
allowed; conflicting candidates and invalid generations remain preserved. Save
only dirty plans, never use a plan file to reconstruct inventory or authority.

Native placed-controller IDs are random Guids stored in server-only, non-expiring
ChunkCustomData under a world/chunk-scoped key and validated RSCI v1 payload.
Bound payload below native UInt16 framing; preserve powered tile-entity format.
New placement mints an ID, removal retires it, unload/state changes preserve it;
legacy missing bindings mint on first use. Replacement never inherits plans by
position. Invalid/duplicate/copied bindings fail closed. Native save/reload/reset
acceptance is outstanding. Plan file/chunk metadata are not crash-atomic; orphaned
metadata grants no reassignment, job/retry/refund or inventory. Authentication,
current network/stock permissions and SAVE-02 remain unchanged.

### STOCK-02 through STOCK-05 native review boundary

StockService binds host-derived actor/player, live reachable terminal, current
powered network and native controller identity to private targets. Stock is current
viewable/non-in-use provider inventory only, accumulated without int overflow;
never backpack, pending or station output. New references must be eligible and
visible in storage; existing unresolved lines may be removed. RPC/UI integration
is implemented; a supplied Guid/signature is never authority.

Native recipe reviews reuse actual effective crafting formulas, compatible station
selection, reservation and ingredient/tool/fuel/queue checks. List exact-output
alternatives explicitly, including blockers. Review the rounded/capped requested
batch; revalidate server facts, scope/revision, exact output and original player/
terminal/station instances before one consumed ordinary manual Request. Continuous
countdown/fuel amounts do not themselves expire a valid review. No preview-time
reservation, recursive crafting, auto retry or extra dispatch path is introduced.

RSCJ v2 adds optional progress-only world/controller Guid/exact output/effective
batch at dispatch; read v1 jobs/XP without inventing attribution. Identified pending
requests cancel on controller identity change; bound active jobs stop RSC tracking
on a loaded controller mismatch, leaving native work/output for manual handling.
Metadata failure does not block new unbound ordinary manual requests. Unsupported
outputs retain existing collection behavior and have no exact keep-stock progress.
Own-only projection uses matching live queue tags/completion state plus owed capped
by present exact output. Unknown/pending/in-use/unloaded work is warning-only;
legacy hints need current station relevance. Other actors' private jobs stay hidden.
None of this is stored stock, exclusive fulfillment, a native save checkpoint or
inventory recovery authority. v2 saves require this or newer readers; rollback
requires the matching whole save/build. Native/Steam acceptance is outstanding.

### STOCK-01 through STOCK-05 terminal/co-op integration

M4 implementation is complete; native/Steam acceptance remains deferred. Terminal
Keep stock edits personal per-controller targets from eligible visible stored
references, shows stored/shortage and separate own outstanding/warnings, and
requires explicit recipe selection, Review and Confirm into ordinary manual
crafting. Six-row target/stock/recipe pages and full detail pages do not truncate
acceptance data; duplicate exact variants remain separate selections.

Host-owned row/recipe/review tickets carry no client item/actor/signature authority.
Validate live registered Sender, player/terminal/reach, current world/network/
controller/revision and permissions. Scope context to authenticated connection/
window/world/player/terminal, clear reviews on changes/close/15-second idle lease,
and remove confirmation tickets before publication. Freeze edit revision when
numeric typing begins. Mutations have no automatic retry; Query alone resyncs
uncertain replies. Bounded strict 32 KiB messages, complete pages, monotonic ids
and response window/epoch/world/id matching reject forged/stale frames.

All peers update for StockEdit/StockState and rscStock window. Static tests and
Tools/Check-StockUi.py do not prove native layout, actor permissions, Steam or save
atomicity. Test run is queued in M4-TEST-GUIDE.md; existing SAVE-02 limits stand.

## M5 adopted and implemented: TEAM-01 through TEAM-06

Owner direction to complete M5 authorizes its roadmap requirements. Implementation
is present; native/Steam/permission/lifecycle/fault acceptance remains deferred.

| ID | Implemented behavior |
|---|---|
| TEAM-01 | Personal requester/project title and exact material/count lines on a shared world/placed-controller board; Open, In progress, Fulfilled, Cancelled. |
| TEAM-02 | Explicit board owner and separate member allowlist; creation requires resolved native modification authority at the current controller. Only members see projects/activity; membership grants no storage/craft permission. |
| TEAM-03 | Explicit selected-request-line contribution from one matching unlocked backpack stack, pre-debit durable allowance cap, existing deposit routing, accepted-only receipt credit once; failed/excess quantities remain or return without drops. |
| TEAM-04 | Historical accepted deposits satisfy a project, not reserved stock. Later withdrawals do not reopen it; authorized visible network stock is informational only. |
| TEAM-05 | Requester cancels own request; owner cancels any and manages membership. Host checks current membership/network/reach/identity, stable request/operation IDs and permanent receipts. |
| TEAM-06 | M4 random native placed-controller binding, removal archive/unavailable state, no board reassignment by position/label and no inventory mutation from archive. |

Material selection combines server-defined public eligible stackable catalog
references with currently viewable stored exact variants, with search/paging.
Catalog entries grant no items; displayed stock obeys viewer permissions. Members
create an empty named Open project and its requester appends up to 16 exact lines
before contribution activity. Started/receipt-bearing lines are not rewritten or
reindexed. Existing stock is never contribution credit. No additional keepalive.

The host durably records a unique pending operation/headroom before approval. One
use routes via normal deposit permissions/filters/priority/capacity/in-use/power/
budget checks. Remote Store uploads carry an opaque permit; its existing intent,
accepted/returned outcome, one-time replies and evidence path stay authoritative
for inventory custody. Credit follows actual accepted routing, after the remote
outcome is durable. Retry/recovered replies never route or credit again. Host
contributions remove only accepted quantities. Source debit is capped before
removal so excess never leaves its slot. All Store remainders now use retained
no-drop placement; application evidence requires full return placement. Preserve
ordinary original-slot budget retry behavior; supply contributions never auto-retry.

Known unused approvals settle zero on close/revocation/expiry/clean shutdown.
Interrupted consumed operations remain pending/held, not guessed accepted credit,
refunds, cleared receipts or automatic rerouting. RSCB v1 supplyboards.dat persists
all membership/requests/closed history/operations with checksum/world validation,
exclusive flushed/readback-validated candidate and primary hash conflict checks.
No old-backup fallback or candidate promotion is allowed for this replay boundary.
Failure pauses M5 without resetting data or expanding inventory recovery guarantees.
Native player/provider/board saves are not one atomic transaction; SAVE-02 stands.

Native RPCs bind live registered Sender, private connection/window/world, monotonic
ids and response correlation. Dirty field revisions stay frozen; only Query
resynchronizes timeouts. Only the current explicit Prepare response triggers local
source custody; generic refresh never does. Nonmember frames omit request/member/
activity data and actual board revision. All peers update for Supply packages and
the new Store permit field. Fixed quotas and full test plan: M5-STATUS.md and
M5-TEST-GUIDE.md. 8,787 automated checks and static layout checks are not Steam proof.


## M6 Drone Re-Supply

Owner accepted DRONE-D1..D9 on November 1, 2026. The native spike passed on December 28, 2026, and the
requirements below were then built with those decisions applied. [M6-STATUS.md](M6-STATUS.md) lists what
was tested in the game; co-op acceptance is still open.

| ID | Requirement |
|---|---|
| DRONE-01 | Docks and flights have their own IDs. A route exists only after someone who may configure the destination accepts the source while standing there. It is tied to both dock IDs and its own approval ID; coordinates and names never create one. |
| DRONE-02 | A dock has an owner and a list of players who may use it. Listed players can send from it and take its cargo; only the owner can change its setup. Accepting a route allows delivery into the incoming cargo and nothing else. It shows no remote stock. |
| DRONE-03 | The courier bay is the manifest: Launch sends exactly what is in it. Loading a list reports what storage could not supply. Distance, time and fuel are shown before launch. Nothing is reserved. |
| DRONE-04 | Loading uses the host's transfer service with the player's current permissions and the shared transfer limit. Items that were loaded stay in the bay until they are sent or put back. |
| DRONE-05 | Each item is in exactly one place: storage, courier bay, flight, incoming cargo or recovery. The visible drone holds nothing. |
| DRONE-06 | Incoming cargo goes into the local network, or into boxes beside a dock without one, as the dock's owner and under the rules that apply at that moment. |
| DRONE-07 | A full destination takes what fits and the rest waits on the courier. Delivered items are never counted again. Incoming cargo can be taken by hand at the dock. |
| DRONE-08 | Cancel before departure returns cargo and fuel to the courier bay. Recall brings back what is still on board; the fuel is spent. |
| DRONE-09 | Without power a dock neither charges nor stores incoming cargo; flights in the air continue. After a route is withdrawn, its flight waits and can be recalled. |
| DRONE-10 | Docks, routes, cargo, phase and remaining time are saved and continue once after loading. Time passes only while the host runs. SAVE-02 limits stay. |
| DRONE-11 | A dock with cargo or flights cannot be picked up. If it is destroyed, its owner, the sender or an admin can recover the cargo once at another dock they own. A new dock in the same spot starts empty and without routes. |
| DRONE-12 | The dock window covers setup, loading, launch, progress, recall and recovery, and gives the reason when something waits. Every change of place is written to the journal with the dock or flight ID. |
| DRONE-13 | A player can place a Beacon-Pad anywhere, without power or a land claim, and call the drone of any dock they own or may send from. It is a round trip: the ordered items come out, and what the player packs goes back. |
| DRONE-14 | The pad's window lists that dock's storage as it is now, filtered by the player's own permissions. This is the one exception to "no remote stock" in DRONE-02. The host loads the dock's area for it, at most `BeaconLoadedAreas` at once; 0 turns calls off. |
| DRONE-15 | A landed drone puts its cargo into the pad's box and waits `BeaconWaitMinutes`. On Send home or when the time is up it takes the box's unlocked contents, up to its slots, and flies home. What does not fit stays in the box. |
| DRONE-16 | The dock pays fuel for both ways before departure. Cancel before departure returns cargo and fuel; Recall in the air brings the cargo back. A call that cannot load ends with a reason and puts loaded items back. |
| DRONE-17 | Only the player who placed a pad can pick it up, with an empty box and no drone on its way. The box starts locked and uses the game's own lock and code. |
| DRONE-18 | One drone per pad and one flight per dock. If the pad is destroyed before landing, the drone turns back; if afterwards, it flies home with what is on board. A new pad in the same spot starts empty. Pads and trips are saved. |
| DRONE-19 | Every dock is a waypoint on the map of its owner and of each player with access to it, and of nobody else. It appears with the dock, follows its name, and goes when the dock or the access goes. The host sends the list, so it is right for docks in unloaded areas too. |

Acceptance scenarios RM-A11..A15 are in [ROADMAP.md](ROADMAP.md).

Accepted decisions:

| ID | Accepted decision | Amends |
|---|---|---|
| DRONE-D1 | A short native spike precedes the custody design. Other native tests stay deferred, not passed. | Feasibility gate |
| DRONE-D2 | The destination buffer lives in a host save file, so cargo can arrive while the base is unloaded. It drains into containers/disks once the base is next loaded. | Unloaded-bases row, DRONE-07 |
| DRONE-D3 | The courier is dock-side visuals plus host-simulated travel: no entity, no vanilla EntityDrone, no second cargo copy. | Courier/Travel rows |
| DRONE-D4 | The crafted dock includes its courier, behind an Advanced Engineering gate. Each launch costs a consumable from source storage plus power, scaled by distance. All values configurable. | Range and cost row |
| DRONE-D5 | One dock block: any powered dock can receive; it can also send when on an advanced RSC network. | Endpoint progression row |
| DRONE-D6 | Cargo enters the buffer given room and a valid route, regardless of dock power. Draining needs power. | DRONE-07, DRONE-09 |
| DRONE-D7 | Draining uses the dock owner's stored identity under current Deposit rules. The sender gains nothing; denied cargo stays in the buffer with a visible reason. | DRONE-06 |
| DRONE-D8 | Starting limits: 8 courier slots, 16 buffer slots, one active shipment per source dock, all configurable. | Limits row (values kept) |
| DRONE-D9 | Cargo includes exact-state equipment as well as stackable supplies. Storage disks and nested cargo containers stay excluded. M6 needs its own eligibility rule, not the M2 check. | Cargo row |
| DRONE-D10 | The dock is a one-block helipad with its own six-rotor scout drone, distinct from the interface cabinet and the vanilla drone. Its top is the landing deck, so conduit pads are on the other five faces only. | Dock look |
| DRONE-D11 | Beacon-Pads show live stock. The host loads the area around the dock while a player browses and while the drone loads. | DRONE-02, no chunk keepalive in the M6 design |
| DRONE-D12 | The drone waits up to 10 minutes on the pad, then goes home with what is on board. | DRONE-08 |
| DRONE-D13 | The pad is reusable and carried: its owner can pick it up anywhere, without a land claim. | DRONE-11 for pads |
| DRONE-D14 | The dock's storage pays the fuel for both ways up front. | DRONE-D4 |
| DRONE-D15 | The pad's storage is one of the game's own boxes with 16 slots; the drone carries its usual 8. | DRONE-D8 |
| DRONE-D16 | The pad is an open field case with the landing deck in its base and the controls in its lid. | Pad look |
| DRONE-D17 | Dock waypoints start on the map only, not on the compass. Beacon-Pads get none. | DRONE-19 |

Known limit: cargo moves between native region files and the shipment file, which
are not saved together. SAVE-02 applies; no crash-conservation guarantee is
claimed. Dock identity follows the M4 chunk-backed pattern and resolves only while
its chunk is loaded, so an unloaded dock's route or destruction is confirmed at
next load. Results: M6-STATUS.md.
