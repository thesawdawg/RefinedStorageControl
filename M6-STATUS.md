# M6 current handoff

M6 Drone Re-Supply is on `main`: the Drone Dock block, exact cargo,
flights, recall, recovery, the dock window and co-op packages. It passed in game with one player
and was released in mod pack v2026.12.28. It has not been played with a second player yet. Start testing with [M6-TEST-GUIDE.md](M6-TEST-GUIDE.md).

Requirements: DRONE-01..12 and the accepted decisions DRONE-D1..D9 are in [SPECS.md](SPECS.md).

## How it fits together

| Part | Where |
|---|---|
| Rules: cargo slots, docks, routes, flights, recovery, save format, window messages | `Source/Logistics/` (pure) |
| One-second host step: flights, loading, unloading, what clients see | `Source/Game/Providers/DockService.cs` |
| Window requests and permissions | `Source/Game/Providers/DockEditorService.cs` |
| Items to cargo and back, what may fly | `Source/Game/Providers/DockCargo.cs` |
| Save file `logistics.dat` (RSCF v2; v1 loads) with a `.bak` | `Source/Game/Persistence/LogisticsFile.cs` |
| Block, drone on the pad | `Source/Game/Blocks/BlockRscDock.cs`, `DockCourier.cs` |
| Window, packages, console | `XUiC_RscDock.cs`, `DockPackages.cs`, `DockCommands.cs` (`rsc dock`) |
| Dock waypoints: who sees which | `LogisticsStore.MarksFor`, `Source/Logistics/DockMarks.cs` (pure), `DockMarkService.cs` (host) |
| Dock waypoints on the local map | `Source/Game/UI/DockWaypoints.cs` |
| Dock IDs, one per placement | `Source/Game/Topology/BlockIdentity.cs` (shared with controllers) |

Things to know before changing it:

- Every item is in exactly one hold: courier bay, flight, incoming cargo or storage. `CargoHold.MoveTo`
  is the only way between holds.
- `logistics.dat` is written with the world, not after each change. After a crash, boxes, disks and
  cargo then go back to about the same moment. SAVE-02 still applies: they are separate files.
- A dock record outlives its block while cargo or a flight still needs it. Recovery moves that cargo
  into another dock's incoming cargo.
- Clients see a dock's state through the block's `meta2` bits (`DockService.Look`).
- Anything added to a block's model that moves far from it needs the tag `NoOcclude`. The game sizes a group
  of blocks once, when the model appears. A drone 30 blocks up made that group a tall box, and a player
  standing inside it saw none of its blocks.
- `rsc dock` runs the same code as the window, so the scripted tests cover the window's actions.
- Dock waypoints are the game's own `Waypoint` with `IsSaved = false`, so player files never hold them. The host
  sends a player the whole list whenever it changes. Tracking and the compass choice are therefore forgotten on
  leaving the world, and a waypoint deleted from the list comes back at the next join.

## Tested in the real game, December 28, 2026

Game 3.5.0 b16 under Proton, with the test kit suites `m6-dock` and `m6-dock-away`, one player, a world
that uses conduits:

- A stack of ammo and a worn, modded pistol flew from an advanced network to a stand-alone dock and
  were stored in the box beside it with the same quality, wear and mod. One gas can was used.
- A restart in mid-air finished the flight once. A recall brought the cargo home.
- Cargo arrived 2,500 blocks away with nobody there, waited through a restart, and was stored when the
  player came back.
- Without power, incoming cargo waited. After its dock was destroyed, a new dock in the same spot had no
  route and no cargo until Recover, which worked once.
- A box locked by someone else was refused, and the cargo could still be taken by hand.
- December 29, suite `m6-dock-map`: a new dock appeared in the map's Waypoints list, followed two renames, stayed
  tracked through one, and went when its dock was destroyed. After a restart it was back once, and still listed
  700 blocks away. The owner then named, tracked, placed and broke docks by hand (`m6-dock-map-feel`) and had
  nothing to change. Not tested: a second player's map.

The unit tests cover the same rules plus damaged files, revoked routes and full buffers.

## Not tested

- A second player: window, permissions, the drone on their screen, players' own docks as sources.
- A crash, a dedicated server, long flights and many docks at once.
- Balance: recipe, unlock level, fuel, speed and range are first guesses.

## Known limits

- A dock powered through its network cannot charge its courier while its chunk is unloaded. A dock with its
  own wire can. Flights already in the air continue either way.
- Unlocked boxes beside a dock are open to everyone, as in the base game.
- A map shows at most 400 docks per player.
- A dock waypoint shared with the game's Share button becomes a normal waypoint of the other player. It does not
  follow the dock.
