# Power Panel

A wall panel that turns traps, lights, doors, switches and power sources on and off. Built on `feat/power-panel`.
The owner chose on December 31, 2026: it finds its devices through Power Alerters, switches each device and named groups,
works by hand and by day and night, and looks like a breaker panel.

## What a player gets

- Wire the panel (`rscPowerPanel`, 2 W) to a storage network. It lists every device on the wires of each power source that an
  alerter of that network touches, through relays and switches, like the Traps page of a monitor (MONITOR-STATUS.md).
- Each device has its own button. Groups have a name of up to 20 letters and turn all their devices on or off.
- A group is switched by hand, is on at night (dusk to dawn), or is on by day. Choosing a time switches it at once. Switching it
  by hand afterwards lasts until the next dusk or dawn.
- Whoever may build at the panel and at the device may switch it, as for the alerter's settings.
- **Fires**: every forge, campfire and chemistry station beside an interface of the network is listed too, with what it does, its order
  and its fuel. This needs no alerter. A fire is lit and put out, alone or in a group.
- **Smelting** of a forge can be turned off, which the game cannot do. The fire then still makes what is ordered, and raw material
  stays as it is.
- **Auto-off** puts a fire out when nothing is ordered and nothing is left to smelt. It is a choice per station, off at first.

The owner asked for the fires on December 31, 2026 and chose the panel as their place, a separate switch for smelting, the chemistry
station too, and only Auto-off to happen by itself. An order from the terminal lights a fire with fuel, as before.

## Rules

- A device is in one group at most, so that no two groups disagree.
- Sources, switch blocks and lights are switched with the game's own state, so their levers and menus agree with the panel.
- The game has no switch for a single trap, door or speaker. The panel **holds it off**: it gets no power and uses none, and
  what is wired behind it still gets its share. The game and the Traps page then see a block without power, and "Off".
- A powered door is open while it has power, so off means closed.
- Sensors and timers set themselves and are not listed. Relays and the storage network's own blocks are not either.
- **What feeds the network itself** is marked. Groups and timers never turn it off, because nothing could turn it on again
  from there. Its own button has to be pressed twice, and the host checks that too.
- **Nothing stays stuck off.** When a panel is gone, what it held off gets its power back, unless another panel reaches it.
- Groups belong to the world, not to the panel. A panel shows those with a device that it reaches, so a moved panel finds them again.
  A device that was destroyed keeps its place in the group for when it is rebuilt; another kind of block there does not take it.
- A network without power switches nothing. Groups that follow the day catch up when it works again.
- Devices are switched in areas that are not loaded too. The lever of a switch block there follows when its area loads, because
  the game takes the switch's state from the block.
- The list has room for 300 devices and says how many are missing.

### Fires

- Stations are those with a fuel slot, as on the monitor's machines page, so stations of other mods are found too.
- A station that a player has open cannot be lit or put out, because that player's game sends the old state when it is closed.
- It is not lit without fuel, beside water, or if Auto-off would put it out again at once.
- A fire that was put out at a panel is no alarm on the machines page, even with an order waiting, until it burns again.
- **The smelting pause is a bit in the station's own block** (`meta2`, which the game does not use there). While a player has a forge open,
  that player's game melts the material, so the host alone could not stop it. The game saves and sends the block.
- The heading in such a forge's own window says "Smelting: off" in red, since that window has no button for it.
- If the panel is gone, or the interface beside the station, smelting works again and Auto-off ends.
- Material of which the forge already holds the most it can does not keep a fire alive.
- Stations are only known where somebody is. A group that follows the day switches those that are loaded at dusk or dawn.

## Code

| Part | Where |
|---|---|
| Groups and what is held off, with the save format (pure) | `Source/View/PanelBoard.cs` |
| Messages between window and host (pure) | `Source/View/PanelView.cs` |
| Host: reach, groups, day and night, and the patch that holds a block off | `Source/Game/Providers/PowerSwitchboard.cs` |
| One class for powered blocks and one for stations | `Source/Game/Providers/PanelTargets.cs` |
| Fire, smelting and Auto-off of a station, and the patch that stops smelting | `Source/Game/Crafting/StationFire.cs` |
| What hangs on which wires, and its state | `Source/Game/Providers/TrapWatch.cs` |
| Save file `power-panels.dat` | `Source/Game/Persistence/PanelFile.cs` |
| Window and packages | `Source/Game/UI/XUiC_RscPowerPanel.cs`, `Source/Game/Net/PanelPackages.cs` |

`GroupMode` and `PanelHold` are saved as numbers, so only append to them. Without the mod every device has power and smelts again.

## Tests

`PanelTests` covers groups, saving and the messages. In the game, the test kit's `rsc-panel` switches single devices, a source, a
switch and a group, lets night fall, restarts, and takes the panel down. `rsc-panel-fire` does the same for the fires. `rsc power panels` prints what each panel reaches, with
the game's own mark (`live` or `dead`) beside what the mod worked out.

A trap that was turned off stays off if its Power Alerter is taken away. Put the alerter back, or take the panel down.

Not tested yet: a second player at the panel or at a forge with smelting turned off, devices in areas that are not loaded, and powered doors.
