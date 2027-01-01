# Stations in the terminal

The Stations tab of a storage terminal is the one place for all machines of the network: workstations and collectors beside its interfaces. The owner asked
for the fire controls on December 31, 2026, first at the Power Panel and then here instead (`feat/terminal-stations`), and after playing with them for one
place to manage all machines and their materials (`feat/station-pane`). They chose: a list with the details of one machine beside it; workbench, cement
mixer and collectors as well; loading and collecting, but no automatic refilling; orders here and in the Craft tab.

## What a player gets

- **The list** on the left: every machine with what it does. The chosen one is blue. Two of a kind have the same numbers as on the Machines page.
- **The chosen machine** on the right: fuel and how long it lasts, orders with their time, finished items, and the raw and molten material of a forge.
- **Load**: what the storage has as fuel or raw material for it. Clicks work as in the Storage tab: a stack, one, or half.
- **Collect**: a click on fuel, raw material or finished items puts them back into storage, and "Collect all" takes everything that is finished,
  also from a dew collector, apiary or coop. Molten metal stays in the forge, as in the game.
- **Make**: the recipes of this one machine, what can be made now first. The order goes to this machine and no other. The Craft tab still picks the best one.
- **Fire**: light it or put it out, one by one or all at once.
- **Smelting** of a forge can be turned off, which the game cannot do. The fire then still makes what is ordered, and raw material stays as it is.
- **Auto-off** puts a fire out when nothing is ordered and nothing is left to smelt. It is a choice per station, off at first.
- The Machines page of a monitor shows the same from across the room and warns when fuel runs low. It controls nothing.

Everybody who can use the terminal sees the list. Only a player who may build where a machine stands can change it, and the rights to containers
and disks count as in the Storage tab. An order from the terminal lights a fire with fuel, as before.

## Rules

- Machines are all workstations that a player placed and all collectors, so those of other mods are found too. Orders work only at the five kinds
  that were checked (`Station.Supported`). They are only known where somebody is.
- Items move in one step on the host, through the same `TransferService` as the Storage tab: `MachineSlots` is a `GridEndpoint` on a machine's places.
  A player's game never holds them in between, so nothing can be lost on the way.
- A forge here takes only material that stacks and weighs something. The game would also melt tools and weapons, to nothing.
- A machine that a player has open cannot be changed, because that player's game sends the old state when it is closed.
- It is not lit without fuel, beside water, or if Auto-off would put it out again at once.
- A fire that was put out here is no alarm on the monitors, even with an order waiting, until it burns again.
- **The smelting pause is a bit in the station's own block** (`meta2`, which the game does not use there). While a player has a forge open, that
  player's game melts the material, so the host alone could not stop it. The game saves and sends the block.
- The heading in such a forge's own window says "Smelting: off" in red, since that window has no button for it.
- **Nothing stays stuck.** If the terminal or the interface beside the station is gone, smelting works again and Auto-off ends, unless another
  terminal reaches the station.
- Material of which the forge already holds the most it can does not keep a fire alive.
- The list has room for 100 machines and says how many are missing. Its order stays the same, so that a button does not move under the mouse.

## Code

| Part | Where |
|---|---|
| What players chose, with the save format (pure) | `Source/View/StationMarks.cs`, on `HoldList.cs`, which the Power Panel uses too |
| Messages between the tab and the host (pure) | `Source/View/StationView.cs` |
| Host: one machine, its places and what it takes | `Source/Game/Crafting/Machine.cs` |
| Host: reach, clicks, and what happens by itself | `Source/Game/Crafting/StationControl.cs` |
| Fire, smelting and Auto-off of one station, and the patch that stops smelting | `Source/Game/Crafting/StationFire.cs` |
| What a station does, shared with the monitor | `Source/Game/Crafting/MachineBoard.cs`, `Source/View/MachineReading.cs` |
| Blocks of a network, shared with the Power Panel | `Source/Game/Topology/NetworkReach.cs` |
| Save file `stations.dat` | `Source/Game/Persistence/StationFile.cs` |
| Tab (in `windowRscTerminal`), its talk with the host, packages | `Source/Game/UI/XUiC_RscStations.cs`, `StationPanelSession.cs`, `Source/Game/Net/StationPackages.cs` |
| Recipe, amount and countdown, shared with the Craft tab | `Source/Game/UI/CraftPicker.cs` |

Without the mod every station smelts again.

## Tests

`StationTests` covers saving, a lost terminal and the messages. In the game, the test kit's `rsc-stations` lights, pauses and puts out the
stations one by one and together, restarts, and takes the interface and the terminal away.
`rsc-station-pane` loads, orders and collects at every kind of machine and counts the items, also after a restart. `rsc craft stations` prints what each terminal reaches.

Not there yet: supplies of collectors (such as jars) can be neither seen nor loaded, and an order that already runs is cancelled at the station itself.

Not tested yet: a second player in the tab, a full storage while collecting, or at a forge with smelting turned off.
