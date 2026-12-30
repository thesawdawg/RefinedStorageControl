# Storage Monitor

The block `rscMonitor` is a wall screen for its network. It is wired like any storage block, costs 3 W at the
controller and only displays. The owner tried it by hand on December 29, 2026, likes it and wants to build on it.

## What a player gets

- E shows the next page; hold E to pick one. All players see the same page. It survives a restart.
- **Storage**: items, kinds, how full the disks and boxes are, devices, power and the number of locked stores.
- **Top items**: the eight biggest stocks with their icons.
- **Changes**: the total over the last hour as a line, and the biggest gains and losses since then. The host takes a
  sample every two minutes while the monitor is loaded. The history is not saved, so it starts again with the game.
- **Low stock**: what is below the player's own Keep stock targets for this controller, the emptiest first.
- **Alerts**: disks or boxes that are 90% full, and items that are low or have run out. While there is an alert, a
  warning sign blinks in the corner of every page. No power and two controllers blink too.
- No signal, no power, two controllers and storage that is not loaded each have their own message.

## Rules

- **Nobody sees what they may not open.** The host makes a report for each player and counts only boxes and disks
  that this player may view. Everything else is one number: locked. Two players can see different numbers on one screen.
- It never moves items and saves nothing of its own. The page is in the block's `meta2`. The numbers in `MonitorPage`
  and `NodeKind.Monitor` are saved, so only append to them.
- While part of the network is not loaded, the screen says so and takes no sample. Otherwise it would look like a loss.
- For the same reason, low stock raises no alert while part of the network is not loaded.
- Low stock uses the same comparison as the Keep stock window (`StockPreview`), so variants of an item count apart.
  One difference: a box that somebody has open still counts here, or opening it would raise an alert.
- Slots that the owner locked in a box are left out, as in the terminal.

## Code

| Part | File |
|---|---|
| What a screen shows, its bytes, the history (pure, unit tests) | `Source/View/MonitorReport.cs` |
| Host: one report per player and network, one per frame, about every 2 s; sent only when changed and near | `Source/Game/Providers/MonitorService.cs` |
| Package to the players | `Source/Game/Net/MonitorPackage.cs` |
| Pages | `Source/Game/UI/MonitorScreen.cs` |
| Text, boxes and icons as three meshes | `Source/Game/UI/ScreenPainter.cs` |
| Block, pages by E | `Source/Game/Blocks/BlockRscMonitor.cs` |

`rsc monitor list` (F1, host) prints each loaded monitor with its page, state and the text on its screen.

## Tests

`rsc-monitor` in the test kit covers the first three pages, a stranger's lock, power loss, a restart and removal with
one player. `rsc-monitor-alerts` covers low stock, running out, restocking and a restart. The unit tests cover full
storage and storage that is not loaded. Not tested: a second player, a dedicated server, and the cost of many monitors on a very large storage.
