# Beacon-Pad current handoff

The Beacon-Pad extends M6 (see [M6-STATUS.md](M6-STATUS.md)): a player places it anywhere, picks a Drone Dock
they may use, and its drone brings items and takes others back. It passed in game with one
player and was released in mod pack v2026.12.28. Requirements DRONE-13..18 and decisions DRONE-D11..D16 are in [SPECS.md](SPECS.md).

## How it fits together

| Part | Where |
|---|---|
| Pads, the landed phase, round trips, save format (RSCF v2) | `Source/Logistics/LogisticsStore.cs`, `LogisticsSerializer.cs` (pure) |
| Orders, calls, moving cargo between a landed drone and the pad's box | `Source/Game/Providers/BeaconService.cs` |
| Loading a far-away base on the host | `Source/Game/Providers/RemoteArea.cs` |
| Block, drone on the pad, pickup | `Source/Game/Blocks/BlockRscBeacon.cs` |
| Window | `Source/Game/UI/XUiC_RscBeacon.cs` (the dock window's logic, another layout) |
| Box size, settings | `Mod/Config/loot.xml`, `BeaconWaitMinutes` and `BeaconLoadedAreas` in `Settings.xml` |

Things to know before changing it:

- The pad's storage is one of the game's own lockable boxes. The game moves items between it and a backpack,
  so the mod has no code of its own for that. The host leaves the box alone while a player has it open.
- An order is only a wish list in memory. Items leave storage when the call loads the dock's courier bay, the
  same way a player at the dock loads it. A call that fails puts the bay back into storage.
- `RemoteArea` holds the chunks around a dock for 20 seconds after each use. Looking at stock renews it, so
  closing the window releases the base. Networks that reach beyond that area cannot be browsed.
- A pad's record outlives its block only while a flight still needs it.
- Window clicks reuse the dock's packages. `DockEditorService.Handle` passes them on by block type.
- `rsc dock` works on pads too, with `call` and `sendhome`.

## Tested in the real game, December 28, 2026

Game 3.5.0 b16 under Proton, one player, a world that uses conduits, test kit suites `beacon-trip` and
`beacon-lost`:

- The stock of a base 1,000 blocks away was listed about three seconds after its dock was chosen.
- Ammo and a worn, modded pistol arrived in the pad's box unchanged. They went home with extra scrap, through a
  restart in mid-air and with nobody at the base, and were stored there once.
- An empty drone can be called to send things home. Fuel was charged for both ways each time.
- When the pad was destroyed under an approaching drone, the drone turned back with its cargo. A new pad in the
  same spot knew nothing of it.
- Suites `beacon-look` and `beacon-limits`: the drone lands on the case clear of its lid, and leaves by itself when
  the wait is over (30 seconds in that run). Without enough gas, or without power, nothing takes off, the window
  says why and loaded items are back in storage.
- Used by hand (one player, December 28, 2026): calling, taking, sending back, picking up and cancelling
  all felt right. Long dock rows spilled out of their buttons and now take two lines.
- The pad refuses pickup while a drone is there or something is in its box. Empty, it can be picked up without a
  land claim.

## Not tested

- A second player: the box lock, someone else's dock, the window and the drone on their screen.
- Two calls at once, the limit on loaded areas, loadouts on an order.
- Wire worlds, dedicated servers, crashes, and balance. The gas price was judged a good starting point; a price by weight is
  an open idea.

## Known limits

- While a base is loaded for a call, its area behaves as if a player were near: machines run and quest
  buildings there can be affected.
- Time passes only while the host runs.
- Saves from this version cannot be opened by older builds. Older saves load. All players must update.
