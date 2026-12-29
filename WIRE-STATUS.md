# Wire network current handoff

Storage blocks are joined with the game's wire tool. The Storage Conduit is retired: it can no longer be crafted,
and it only carries anything in an older world that has not been switched yet. Decided by the owner on
December 28, 2026; requirements WIRE-01..10 are in [SPECS.md](SPECS.md). Built on `feat/wire-network`.

## Rules

- Every storage block needs a wire. Blocks that only touch are not connected.
- Any storage block passes the connection on. A wire reaches 15 blocks and a block feeds up to 9 others, which are
  the game's own limits. The Storage Relay is for long runs and extra branches.
- The order in which two storage blocks are clicked does not matter, and a new wire never takes a block off its
  network. Two networks cannot be joined.
- Unplugging a block removes its wire towards the controller, and with it everything wired after the block.
- Normal power goes to an advanced controller, which pays for its whole network. A Drone Dock that stands alone may
  have normal power of its own.
- The wires are violet, and only visible with the wire tool in hand. The flow in them stops while the network has
  no power.

## How it fits together

| Part | Where |
|---|---|
| Which block hangs from which, and the plan for replacing conduits | `Source/Core/WirePlan.cs` (pure) |
| The network, read from the game's wire tree; making a wire | `Source/Game/Topology/WireTopology.cs` |
| Power demand, and the powered flag of each block | `Source/Game/Topology/NetworkPower.cs` |
| Hooks for the wire tool and other players' wires; colours | `Source/Game/Topology/WirePatches.cs`, `RscWirePolicy.cs` |
| Switching an older world | `Source/Game/Topology/WireConversion.cs` |
| Which of the two a world uses | `ConnectionMode.cs`, saved in `<save>/RefinedStorageControl/connections.dat` |

Things to know before changing it:

- The game's wire tree gives a block one parent and has no idea of a network. `WirePlan` turns a loose chain
  around when its far end is connected, so that the controller is always at the top.
- The tree is saved for the whole world in `power.dat`, so a network does not shrink when part of it is not loaded.
- A storage block's powered flag means "my network works", also for a simple network. The game sends that flag to
  every player, and the flow in the wires is drawn from it. The mod asks the game for no watts except at the
  controller.
- The game does not keep a block's parent in its tile entity on the host. Use `WireTopology.ParentOf`.
- The game creates a powered block's tile entity when the wire tool first touches it. `WireTopology.EnsureTile` does
  the same for wires that the mod makes.

## Switching a conduit world

The host holds E on a storage controller and picks "Replace conduits with wires". A window shows what will
happen; after Confirm the mod switches the world and wires every loaded network by itself. Blocks, settings
and contents are not touched. Blocks more than 15 blocks from any other are listed and need a relay. At a
controller that was not loaded, use the same action there afterwards. Old conduits stay where they are, because
other blocks may rest on them.

There is no way back except restoring a backup of the whole save. All players must have this version.

## Tested in the real game, December 28, 2026

Game 3.5.0 b16 under Proton, one player, throwaway worlds, test kit suites `rsc-wires` and `rsc-switch`:

- Touching blocks stay separate. A chain wired back to front joins as a whole. Refused wires change nothing.
- Without power the network stops and so does the flow in its wires; a restart keeps all wires.
- A conduit world with two networks was switched. Stock and power demand were the same before, after, and after a
  restart, and a conduit could then be removed without effect. Repeating the switch made only a missing wire.
- The M2-M6 and Beacon-Pad suites pass on wires.

December 29, 2026: the owner tried wiring, power loss, refusals, the switch, the dock and the Beacon-Pad by hand. A copy
of a long-played world was switched too: 28 conduits became 5 wires, and 181 kinds of items (166,231 in total) and
8 disks were the same before, after Cancel, after the switch and after a restart. The owner looked it over and accepted it.

## Not tested

- A second player. One who is connected during the switch may not see the new wires until they rejoin or the area
  reloads; the network itself works. Switch while nobody else is connected.
- A base with many networks, a dedicated server, a crash during the switch, and a network that is only partly loaded.

## Later

- **Visible connections (owner's idea, December 28, 2026):** an option to place "string" points that always show the
  connection as a pipe-like line, which a player can map out and place along walls. The network itself would not
  change; the points would only give a wire a visible route. Things to settle: a point as a block or as data on
  the wire, how it is drawn for other players and at a distance, and what happens when a point is destroyed.
- Remove the conduit block and the conduit code (`ConduitTopology`, `ConduitVisuals`, `ConduitGraph.Build`, face
  caps, `WireConversion`, the mode in `connections.dat`) once no world needs them. Removing the block deletes any
  conduit still standing. `ConduitTopology.Placement` and `ConduitGraph.Part` are used by wires too.
