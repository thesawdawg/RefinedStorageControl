# Stations in the terminal

The Stations tab of a storage terminal shows every forge, campfire and chemistry station of the network and controls their fires. Built on
`feat/terminal-stations`. The owner asked for the controls on December 31, 2026, first at the Power Panel and then here instead. They chose a tab of its
own, all three stations, one button pair for all fires in place of groups and day or night, and to keep the monitor's Machines page.

## What a player gets

- A row for every station that burns fuel beside an interface of the network: what it does, how long its fuel lasts, its order, and the
  molten metal of a forge. Two of a kind have the same numbers as on the Machines page.
- **Fire**: light it or put it out, one by one or all at once.
- **Smelting** of a forge can be turned off, which the game cannot do. The fire then still makes what is ordered, and raw material stays as it is.
- **Auto-off** puts a fire out when nothing is ordered and nothing is left to smelt. It is a choice per station, off at first.
- The Machines page of a monitor shows the same from across the room and warns when fuel runs low. It controls nothing.

Everybody who can use the terminal sees the list. Only a player who may build where a station stands can change it. An order from the terminal
lights a fire with fuel, as before.

## Rules

- Stations are those with a fuel slot, so stations of other mods are found too. They are only known where somebody is.
- A station that a player has open cannot be lit or put out, because that player's game sends the old state when it is closed.
- It is not lit without fuel, beside water, or if Auto-off would put it out again at once.
- A fire that was put out here is no alarm on the monitors, even with an order waiting, until it burns again.
- **The smelting pause is a bit in the station's own block** (`meta2`, which the game does not use there). While a player has a forge open, that
  player's game melts the material, so the host alone could not stop it. The game saves and sends the block.
- The heading in such a forge's own window says "Smelting: off" in red, since that window has no button for it.
- **Nothing stays stuck.** If the terminal or the interface beside the station is gone, smelting works again and Auto-off ends, unless another
  terminal reaches the station.
- Material of which the forge already holds the most it can does not keep a fire alive.
- The list has room for 100 stations and says how many are missing. Its order stays the same, so that a button does not move under the mouse.

## Code

| Part | Where |
|---|---|
| What players chose, with the save format (pure) | `Source/View/StationMarks.cs`, on `HoldList.cs`, which the Power Panel uses too |
| Messages between the tab and the host (pure) | `Source/View/StationView.cs` |
| Host: reach, clicks, and what happens by itself | `Source/Game/Crafting/StationControl.cs` |
| Fire, smelting and Auto-off of one station, and the patch that stops smelting | `Source/Game/Crafting/StationFire.cs` |
| What a station does, shared with the monitor | `Source/Game/Crafting/MachineBoard.cs`, `Source/View/MachineReading.cs` |
| Blocks of a network, shared with the Power Panel | `Source/Game/Topology/NetworkReach.cs` |
| Save file `stations.dat` | `Source/Game/Persistence/StationFile.cs` |
| Tab and packages | `Source/Game/UI/StationPanelSession.cs` (in `windowRscTerminal`), `Source/Game/Net/StationPackages.cs` |

Without the mod every station smelts again.

## Tests

`StationTests` covers saving, a lost terminal and the messages. In the game, the test kit's `rsc-stations` lights, pauses and puts out the
stations one by one and together, restarts, and takes the interface and the terminal away. `rsc craft stations` prints what each terminal reaches.

Not tested yet: a second player in the tab, or at a forge with smelting turned off.
