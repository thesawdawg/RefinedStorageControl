# Power Panel

A wall panel that turns traps, lights, doors, switches and power sources on and off. Built on `feat/power-panel`.
The owner chose on December 31, 2026: it finds its devices through Power Alerters, switches each device and named groups,
works by hand and by day and night, and looks like a breaker panel. Fires and smelting were on it for a short time and moved to the
terminal, where the owner wants them: see [STATIONS.md](STATIONS.md).

## What a player gets

- Wire the panel (`rscPowerPanel`, 2 W) to a storage network. It lists every device on the wires of each power source that an
  alerter of that network touches, through relays and switches, like the Traps page of a monitor (MONITOR-STATUS.md).
- Each device has its own button. Groups have a name of up to 20 letters and turn all their devices on or off.
- A group is switched by hand, is on at night (dusk to dawn), or is on by day. Choosing a time switches it at once. Switching it
  by hand afterwards lasts until the next dusk or dawn.
- Whoever may build at the panel and at the device may switch it, as for the alerter's settings.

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
  The same happens when the panel no longer reaches it, such as without its Power Alerter, while it still hangs on a source.
  A device without any source stays off, so that a trap does not start while a player lays its wires anew.
- Groups belong to the world, not to the panel. A panel shows those with a device that it reaches, so a moved panel finds them again.
  A device that was destroyed keeps its place in the group for when it is rebuilt; another kind of block there does not take it.
- A network without power switches nothing. Groups that follow the day catch up when it works again.
- Devices are switched in areas that are not loaded too. The lever of a switch block there follows when its area loads, because
  the game takes the switch's state from the block.
- The list has room for 300 devices and says how many are missing.

## Code

| Part | Where |
|---|---|
| Groups and what is held off, with the save format (pure) | `Source/View/PanelBoard.cs` |
| Messages between window and host (pure) | `Source/View/PanelView.cs` |
| Host: reach, switching, day and night, and the patch that holds a block off | `Source/Game/Providers/PowerSwitchboard.cs` |
| What hangs on which wires, and its state | `Source/Game/Providers/TrapWatch.cs` |
| Save file `power-panels.dat` | `Source/Game/Persistence/PanelFile.cs` |
| Window and packages | `Source/Game/UI/XUiC_RscPowerPanel.cs`, `Source/Game/Net/PanelPackages.cs` |

`GroupMode` is saved as a number, so only append to it. Without the mod, or without its save file, every device has power again.

## Tests

`PanelTests` covers groups, saving and the messages. In the game, the test kit's `rsc-panel` switches single devices, a source, a
switch and a group, lets night fall, restarts, and takes the panel down. `rsc power panels` prints what each panel reaches, with
the game's own mark (`live` or `dead`) beside what the mod worked out.

Not tested yet: a second player at the panel, and devices in areas that are not loaded.
