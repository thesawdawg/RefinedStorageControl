# Storage Monitor

The block `rscMonitor` is a wall screen for its network. It is wired like any storage block, costs 3 W at the
controller and only displays. The owner tried it by hand on December 29, 2026, likes it and wants to build on it.
All pages and the large screens were tried on December 30, 2026: "looks and feels good". The menu on E had grown too large
and the game's help text was in the way, so there is now one settings window and a smaller, lower text.

## What a player gets

- E shows the next page. Hold E for **Settings**, a window with the page, the large screen and the pinned items. It opens at
  the right edge, so the monitor stays in view. All players see the same page. It survives a restart.
- The help text ("E Next page") is small and just above the toolbelt, so that it does not cover the screen.
- **Storage**: items, kinds, how full the disks and boxes are, devices, power and the number of locked stores.
- **Top items**: the eight biggest stocks with their icons.
- **Changes**: the total over the last hour as a line, and the biggest gains and losses since then. The host takes a
  sample every two minutes while the monitor is loaded. The history is not saved, so it starts again with the game.
- **Low stock**: what is below the player's own Keep stock targets for this controller, the emptiest first.
- **Alerts**: disks or boxes that are 90% full, and items that are low or have run out. While there is an alert, a
  warning sign blinks in the corner of every page. No power and two controllers blink too.
- **Pinned**: up to 16 items that players choose for this monitor (in Settings), such as an ammo
  board by the door. Few items get large rows. An item that ran out is red. The list is shared, the counts are per player.
- **Drones**: each dock the player may use, what its drone carries, where it flies and when it lands. A drone that cannot
  unload or has no power is on top, in red. It lists docks everywhere, not only those on this network, like the map does.
- **Crafting**: what every station beside an interface makes, whoever queued it, with the time until it is done. A
  station that stands still (not burning, in use, output full) is on top, in red.
- **Large screens**: press JOIN in Settings. The largest full rectangle of monitors
  around it, up to 8 on a side, becomes one picture. One wire to any of them is enough for the picture; the others need
  none. Long lists use several columns on a wide picture and more rows on a tall one. If one monitor is lost, the others
  show the page on their own again.
- No signal, no power, two controllers and storage that is not loaded each have their own message.

## Rules

- **Nobody sees what they may not open.** The host makes a report for each player and counts only boxes and disks
  that this player may view. Everything else is one number: locked. Two players can see different numbers on one screen.
- It never moves items. The page is in the block's `meta2` (4 bits, so 16 pages at most) and the number that joined
  monitors share is in `meta` (0 is alone). The numbers in `MonitorPage` and `NodeKind.Monitor` are saved, so only append.
- Pinned items are names in `<save>/RefinedStorageControl/monitors.dat`, by position. Removing the monitor forgets them.
  Every monitor of a large screen keeps the page and the pins, so none is lost with one of them.
- Times are sent as a moment on the host's clock, and each game counts down by itself. Otherwise every report would
  differ from the last one and be sent every two seconds.
- While part of the network is not loaded, the screen says so and takes no sample. Otherwise it would look like a loss.
- For the same reason, low stock raises no alert while part of the network is not loaded.
- Low stock uses the same comparison as the Keep stock window (`StockPreview`), so variants of an item count apart.
  One difference: a box that somebody has open still counts here, or opening it would raise an alert.
- Slots that the owner locked in a box are left out, as in the terminal.

## Code

| Part | File |
|---|---|
| What a screen shows, its bytes, the history (pure, unit tests) | `Source/View/MonitorReport.cs` |
| Drones and crafting, pinned items and their file, which screens join (pure, unit tests) | `Source/View/MonitorActivity.cs`, `MonitorPins.cs`, `ScreenWall.cs` |
| Host: one report per player and network, one per frame, about every 2 s; sent only when changed and near | `Source/Game/Providers/MonitorService.cs` |
| Queues of the stations | `Source/Game/Crafting/StationBoard.cs` |
| Packages: the report, and a player's pin | `Source/Game/Net/MonitorPackage.cs` |
| Joining and splitting | `Source/Game/Blocks/MonitorWall.cs` |
| Settings window | `Source/Game/UI/XUiC_RscMonitorSettings.cs` |
| Moves the game's help text out of the way (Harmony patch) | `Source/Game/UI/MonitorPrompt.cs` |
| Pages | `Source/Game/UI/MonitorScreen.cs` |
| Text, boxes and icons as three meshes | `Source/Game/UI/ScreenPainter.cs` |
| Block, pages by E | `Source/Game/Blocks/BlockRscMonitor.cs` |

`rsc monitor list` (F1, host) prints each loaded monitor with its page, state and the text on its screen.

## Tests

`rsc-monitor` in the test kit covers the first three pages, a stranger's lock, power loss, a restart and removal with
one player. `rsc-monitor-alerts` covers low stock, running out, restocking and a restart. `rsc-monitor-pages` covers
pinned items, a flight, a crafting order and large screens. The unit tests cover full
storage and storage that is not loaded. Not tested: a second player, a dedicated server, and the cost of many monitors on a very large storage.
