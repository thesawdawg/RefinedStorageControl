# Option: replace RSC wires with storage conduits

**Superseded on December 28, 2026:** wires replaced conduits, see [WIRE-STATUS.md](WIRE-STATUS.md). Kept as history.

October 24, 2026. Branch: `design/storage-conduits`.
**Implementation authorized October 24, 2026.** The first branch integration is
built; native power, migration, multiplayer and performance acceptance still
require in-game tests. See SPECS CON-01..10/A16..A24 and CONDUIT-TEST-GUIDE.md.
The sketch below preserves the intended direction. Initial differences: paths
must be loaded; concurrent native placement may produce fail-closed Conflict
instead of rejection; never-wired unloaded devices are not discoverable during
conversion preflight. No automatic refunds or block deletion resolve races.

## Recommended experience

Craft a **Storage Conduit**: a rusty steel cable tray holding an insulated bundle,
with improvised brackets and muted blue identification bands. Place a continuous
run from a controller to terminals, interfaces and cabinets. Straight pieces,
elbows, tees and junctions appear automatically from actual connections.

Example: generator -> vanilla power wire -> Advanced Storage Controller ->
placed conduit run -> Storage Interface touching a chest; another conduit branch
reaches the Storage Terminal. No wire-tool operation is needed between RSC blocks.
The interface remains the only attachment to adjacent vanilla storage/stations.

The Simple Storage Controller still provides unpowered physical storage. An
advanced controller takes vanilla electricity and supplies its RSC network's
logical power over the conduit connection. The conduit has no separate power
input and cannot power vanilla machines.

## Concrete scope and choices

| Area | Proposed choice |
|---|---|
| Initial content | One conduit item/block, automatically shaped; no separate elbow/tee inventory items |
| Placement | One conduit occupies one otherwise empty voxel, including vertical runs; a slim center spine and six possible arms stay within that cube |
| Building tradeoff | Conduits cannot share a voxel with walls, floors, other conduits or devices. Surface-mounted/facade placement is deferred |
| Connectivity | Six face neighbors only; no diagonal or through-wall connection. Conduit-to-conduit joins automatically. A conduit arm attaches to an enabled facing port on an adjacent RSC device |
| Device ports | Initially all six faces accept conduit where visually feasible; final art must identify ports. Devices do not connect directly merely because they touch each other |
| Branch isolation | An in-game conduit configuration action can cap individual faces; both facing ports must allow a link. Render capped ends visibly. No new wrench required initially |
| Loops | Allow redundant paths. A loop neither duplicates providers nor increases transfer budgets; breaking one path may leave another working |
| Network validity | Exactly one controller per usable component. Zero is Disconnected; multiple is Conflict and denies storage/crafting dispatch |
| Conflicts | Reject a placement, face-enable action or controller placement that would merge controllers; provide the reason to host and remote clients |
| Relay role | Keep existing Storage Relay IDs as conduit-compatible junction/inspection devices. Ordinary conduit branches do not require a relay; recipe/progression balance is a later choice |
| Costs | No transfer speed or energy cost per conduit segment initially. Preserve existing controller transfer limits and per-device wattage |
| Range | Limited by placed paths and measured graph budgets, not wire length. Choose any count/radius cap only after benchmarking; do not promise unlimited networks |
| New systems | No fluid transport, item entities moving through pipes, remote inventory access, automatic item redistribution or flight/dock mechanics |

The visible cable tray represents data plus internal low-voltage distribution.
It replaces RSC-to-RSC wires; generators and unrelated electrical devices retain
their normal vanilla wiring. This is a proposed revision of NET-02/03/06, not an
exception that can be enabled invisibly within the current wire topology.

## Power: charge the real network load at the controller

Proposed demand for a valid advanced component:

`controller base watts + sum(required watts of every attached RSC device)`

Current defaults produce 20 W for one advanced controller (10), one interface
(2), one terminal (3), one cabinet (5), plus any number of zero-watt relays or
conduits. Include attached devices whether or not this viewer can use their
contents; demand is a property of the physical network, not an ACL-filtered view.

Only the controller appears as the native powered load for these devices.
Do not also register downstream native loads and charge twice. Do not simply
test the existing controller's 10 W `IsPowered` flag while ignoring its new load.
Power is a separate service from topology, and device UI reads its network's
power result. The simple tier remains unpowered with its current device rules.

**Blocking prototype:** prove that dynamic controller demand reaches the native
generator/battery allocation, including demand increases beyond supply, branch
removal, save/reload and power-state refresh timing. Pause access while demand is
being recalculated or its supply result is not authoritative. No undercharged
network should remain usable for one refresh. If supported native hooks cannot
do this reliably, revisit electrical distribution before approving conduits.

Keep native station power/fuel rules separate. Accepted crafting keeps running
under current rules during RSC outages; pending countdowns cancel, and output
collection waits. Conflict components deny access regardless of electrical state;
prototype a bounded conservative load policy without counting a device twice.

## Placement, damage and live changes

1. Preview a proposed block or face change against **all** affected neighbors.
   Checking only one edge is insufficient when a piece bridges several branches.
2. On the host, revalidate build authority, occupied space and the merged
   component immediately before accepting. Concurrent changes are serialized.
3. Commit or reject with native inventory/refund semantics exactly once; verify
   the actual block-placement hooks before promising a particular refund API.
4. Invalidate component membership and power immediately, update nearby visual
   arms, then publish a new topology revision. Old terminal snapshots cannot
   authorize transfers or crafting dispatch.

Breaking a conduit only disconnects graph edges. Existing container contents,
surviving disks and native station jobs are independent of it. Apply native
damage/support and land-claim pickup rules; no permanent invulnerability.
Destruction that causes a conflict through another mod or an old save must yield
Conflict without destroying blocks or cargo. Replacing a broken piece restores
only valid connections, with no automatic bypass of access checks.

## Engineering sketch grounded in the current code

| Existing area | Proposed adaptation |
|---|---|
| `Source/Core/NetworkRegistry.cs` | Reuse undirected component queries and conflict semantics. Add a pure conduit adjacency projection or introduce a topology-only conduit role. Avoid making every conduit a storage provider |
| `Source/Game/Topology/ServerTopology.cs` | Add an explicit conduit topology source alongside the existing native wire projection during development; expose one selected mode through the same registry contract |
| `Source/Game/Topology/RscWirePolicy.cs` and wire patches | In conduit mode permit vanilla electrical input to controllers only, reject RSC data wires and retain unrelated vanilla behavior. Disable blue data-wire rendering for that mode |
| `Source/Game/Blocks/BlockRscNode.cs` | Keep existing interaction/destruction behavior; move RSC device power presentation behind a network-power service rather than depending on each device's native wire parent |
| `Source/Game/Providers/TransferService.cs` | Replace direct controller `PowerItem.IsPowered` gating with authoritative aggregated network-power status. Preserve access, routing, budgets and exact item behavior |
| Crafting/keepalive | Revalidate the same selected topology/power service; preserve current native job lifecycle and job-scoped claim activity |
| Persistence | Version conduit face masks and world connection-mode metadata. World blocks remain the source of truth for placement; persist only the graph index needed for reconstruction/unloaded discovery, not a second inventory |
| Client packages/UI | Replicate status/revisions and rejection reasons. Clients never author graph membership, electrical availability or completed transfers |
| Art/Unity | Generate arm/junction variants from the salvage pipeline; retain root colliders, runtime block tag and block-center conventions |

A conduit run may contain many more nodes than the current roughly 30-device
graph target. Use an incremental per-chunk index and dirty-component rebuilds;
optionally compress contiguous conduit runs into edges between devices/junctions.
Do not scan the entire world or native power dictionary on every transfer. Measure
long runs, loops, simultaneous edits and several terminals before selecting caps.

Unloaded topology requires explicit treatment: maintain last-known graph data,
but mark uncertain components unverified until relevant blocks/versions can be
validated. Fail closed for new transfers/dispatch when validity is uncertain.
Cached membership never authorizes access to an unloaded provider. Initial
prototype may require loaded paths and report that limitation. Add no global
chunk observer or permanent base keepalive merely to make conduits work.

## Compatibility and migration

Prototype first in a new test world. Keep accepted wire behavior unchanged by
default; connection mode is host-selected and saved per world. During development
only one topology source is authoritative in a world. Never union native wires
and conduit edges, and never let a client select a different mode.

For a later migration release, prefer explicit manual conversion:

1. With the game closed, back up the whole save, including RSC data; retain a
   package that can reopen that backup.
2. Inspect the old network and record device/disk IDs and stock totals. Resolve
   queued jobs/countdowns before switching; refuse a switch while unresolved
   jobs depend on the former topology.
3. Build equivalent conduit runs while still in legacy mode; these remain inert
   for data. Preserve the vanilla supply wire to each advanced controller.
4. Use an explicit host/admin conversion action with a proposed-component report.
   Validate conflicts, loads, old-device support and unresolved/unloaded paths.
   If preflight fails, leave the world in legacy mode.
5. Switch the saved mode and invalidate every session/reservation. Detach obsolete
   RSC-to-RSC electrical links through a validated native cleanup operation before
   enabling aggregate load, preventing old links from charging devices twice.
6. Recheck transfers, power demand, stock and disk access, then clean-save.

Do not automatically turn wire spans into blocks: spans may cross terrain,
occupied cells or unsupported routes. Do not rename current item/block IDs or
recreate disks to migrate. This conversion and native-wire cleanup need their
own crash/interruption tests; no transactional cross-file migration is promised.
Rollback after conversion is restoration of the complete pre-conversion backup,
not switching a setting after inventory has changed. A longer-term legacy-mode
support period is a release decision, not permanent dual-network support.

## Smallest useful prototype

- [ ] C0: pure six-face adjacency tests: straight, corner, tee, loop, split,
  zero/two controllers, capped ports and simultaneous bridge operations.
- [ ] C1: one new conduit block in Creative; connect existing devices through
  placed blocks, demonstrate a physical-container deposit/withdraw with no RSC
  wire, and inspect disconnected/Conflict states from UI.
- [ ] C2: dynamic controller demand prototype; test supply below/at/above demand,
  branch addition/removal and power loss during countdown/output collection.
- [ ] C3: automatic shapes, sound/collision/support, all rotations, face capping,
  remote placement and destruction; no irreversible art or ID migration first.
- [ ] C4: persist/reload and unload/reload; real two-client contention and
  simultaneous edits; benchmark 100, 500 and 1,000 conduit segments alongside the
  existing 24-interface scenario. These are test sizes, not supported limits.
- [ ] C5: migration preflight and cleanup on a backup copy, with interrupted
  conversion, failed validation and rollback rehearsed before any public switch.

**Go/no-go:** adopt conduits only if real electrical demand, stale-graph rejection,
clean-save item conservation and co-op placement pass. Prefer reverting the
experiment to removing existing guarantees to make its visuals work.

## Proposed acceptance scenarios

| ID | Required result |
|---|---|
| CON-A01 | Build a branching conduit network with no RSC wires; interface-attached storage works. Adjacent devices alone and diagonals never connect |
| CON-A02 | Reject a bridge touching two controller components, including placement of the second controller and enabling a capped face. Concurrent client actions cannot produce usable multi-controller access |
| CON-A03 | Break a path, then break one side of a loop. The first isolates its branch; the loop preserves connectivity until its final path is removed; providers and budgets are never duplicated |
| CON-A04 | Add devices so aggregate wattage exceeds generator output. Access blocks using real native allocation; removal reduces demand; no double charging or stale powered grace window |
| CON-A05 | Repeat permissions, disk portability, full storage, exact variants and crafting outage cases A01-A14 using conduit topology; retain item totals and native station rules |
| CON-A06 | Save/reload with capped faces and unknown chunks. Loaded topology rebuilds correctly; uncertain/disconnected paths cannot authorize stale operations or keep chunks alive indefinitely |
| CON-A07 | Convert a backed-up legacy network, including preflight rejection and old-wire cleanup. Stock/disk identity survives and native electrical demand is correct; rollback restores the complete backup |
| CON-A08 | Place/rotate/damage/pick up straight and junction pieces in real co-op. Root collisions and targeting work; rejected placement neither consumes nor duplicates a conduit |

## Decisions before promotion to SPECS

Recommended package: single-voxel adaptive cable trays, capped faces, permitted
loops, controller-aggregated native wattage, preserved relay IDs and explicit
world-mode migration. Still to approve: this connection model, progression/costs,
legacy support duration and the measured graph cap. Native dynamic-load and
unloaded-path behavior remain prototype questions, not accepted capabilities.
