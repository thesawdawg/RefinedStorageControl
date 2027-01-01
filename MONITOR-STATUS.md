# Storage Monitor

The block `rscMonitor` is a wall screen for its network. It is wired like any storage block, costs 3 W at the
controller and only displays. The owner tried it by hand on December 29, 2026, likes it and wants to build on it.
All pages and the large screens were tried on December 30, 2026: "looks and feels good". The menu on E had grown too large
and the game's help text was in the way, so there is now one settings window and a smaller, lower text. The owner tried
those and the camera the same day and likes them.

## What a player gets

- E shows the next page. Hold E for **Settings**, a window with the page, the large screen and the pinned items. It opens at
  the right edge, so the monitor stays in view. All players see the same page. It survives a restart.
- The help text ("E Next page") is small and just above the toolbelt, so that it does not cover the screen.
- **Storage**: items, kinds, how full the disks and boxes are, devices, power and the number of locked stores.
- **Top items**: the eight biggest stocks with their icons.
- **Changes**: the total over the last hour as a line, and the biggest gains and losses since then. The host takes a
  sample every two minutes while the monitor is loaded. The history is not saved, so it starts again with the game.
- **Low stock**: what is below the player's own Keep stock targets for this controller, the emptiest first.
- **Alerts**: disks or boxes that are 90% full, items that are low or have run out, and drones that cannot unload or whose dock has no
  power. Only the docks that the player may use count. While there is an alert, a
  warning sign blinks in the corner of every page. No power and two controllers blink too.
- **Pinned**: up to 16 items that players choose for this monitor (in Settings), such as an ammo
  board by the door. Few items get large rows. An item that ran out is red. The list is shared, the counts are per player.
- **Drones**: each dock the player may use, what its drone carries, where it flies and when it lands. A drone that cannot
  unload or has no power is on top, in red. It lists docks everywhere, not only those on this network, like the map does.
- **Crafting**: what every station beside an interface makes, whoever queued it, with the time until it is done. A
  station that stands still (not burning, in use, output full) is on top, in red.
- **Camera**: the picture of a Surveillance Camera (`rscCamera`) on the same network, about 8 times a second. Each
  monitor shows one camera, chosen in Settings, or all of them in turn for 10 seconds each. A camera that is too far away
  to be loaded shows the last picture that this player saw, darker and with its age, until the game is left.
- **Power**: every generator, battery bank and solar bank that a Power Alerter (`rscPowerAlerter`) on the network touches, with
  fuel or charge, watts in use and available, and the time left. The most urgent is on top. Low sources are also on the
  alerts page. When the network itself has no power, the screen names the source that ran out.
- **Traps**: every powered trap on the wires of those sources, with what it is doing, health, shots left, and how far
  away it is from the monitor and in which direction. The most urgent is on top.
- **Machines**: every forge, campfire, chemistry station, dew collector, apiary and chicken coop beside an interface, with fuel left,
  what it is doing and making, and the molten metal in a forge, or how much is ready to take. The most urgent is on top.
- **Large screens**: press JOIN in Settings. The largest full rectangle of monitors
  around it, up to 3x3 (the owner's choice), becomes one picture. One wire to any of them is enough for the picture; the others need
  none. Long lists use several columns on a wide picture and more rows on a tall one. If one monitor is lost, the others
  show the page on their own again.
- No signal, no power, two controllers and storage that is not loaded each have their own message.

## Surveillance Camera

- It hangs on a wall or stands on the ground like the game's motion sensor, is wired like any storage block and costs 3 W.
  E opens the game's own window for aiming; only players who may build there can aim it. Its name in Inspect is shown
  on the monitor, such as "Front gate".
- **The model is the game's motion sensor**, copied from the running game and painted there. The mod's bundle holds only
  a collider, because a mod must not ship the game's files. A prefab of its own also keeps its copies out of the game's
  pool of motion sensors. The preview before placing and the camera in the player's hand get the same look.
- **Every game takes its own pictures**, because the world has to be drawn once more for each. One frame draws at most
  one, and only for a camera on a monitor that is near, in view and facing the player. More than three cameras in
  view share the pictures of three. `CameraPicturesPerSecond` in `Settings.xml` changes the rate; each player's own file counts.
- The game does not draw what the player cannot see, such as the room behind a wall. A camera is often in just that room, so
  those parts are shown again while its picture is taken and hidden again after it.
- In first person the game does not draw the player's own body, so players do not see themselves. They do see others.
- `rsc monitor list` also prints each camera's direction and number of pictures.

## Power Alerter

The owner chose on December 31, 2026: it touches its source, warns below a percentage or a time (either one), and shows it with a lamp
of its own and on the monitor, which got a power page.

- Place it right against a source. It reads up to six, one on each side, and needs no wire for its own light: green, steady
  yellow when low, blinking red when it is empty or lasts less than 5 minutes. Five bars show the lowest source.
- It costs 1 W at the controller and never becomes part of the game's own wiring.
- E opens a window with the sources and the two limits: below 25% or less than 30 minutes unless changed. Whoever may
  build there may change them. A name given in Inspect is shown on the monitor.
- The limits are steps in the block's `meta` and `meta2` (4 bits each, 0 is the default), so the game saves and sends them. The
  order of the steps in `PowerLimits` is therefore saved: do not change it.
- Either limit can be set to Never. An empty source is always urgent.
- A warning ends a little above its limit, or it would come and go. A source that the player switched off still
  warns when its fuel is low. A solar bank stores nothing and a source without engine or batteries has nothing to run out, so neither warns.
- The time left uses the average of about 30 seconds, because traps switch on and off. The game takes the watts in use from the stored
  power every 0.16 s; one unit of fuel gives `OutputPerFuel` units. A full generator lasts 100 minutes at 300 W.
- The game runs its electricity for the whole world, so sources are known where nobody is. An alerter that was not
  loaded since the game started is read with the default limits, and without a solar bank that it touches at a far end.

## Traps

The owner chose on December 31, 2026: an alerter follows the wires of its source and lists every trap by itself; it watches
health, power and ammo; no power is an alert only if nobody switched the trap off.

- A trap is a block of the game's classes for turrets (`Ranged`), dart and flame traps (`Launcher`), blade traps (`BladeTrap`) and
  electric fence posts (`ElectricWire`), so traps of other mods that use these classes are found too. Relays, switches, timers,
  sensors and battery banks on the way are followed.
- Yellow: less than 50% health, fewer than 50 shots, or ammo that is not locked in, without which a turret does not fire (shown as Unlocked).
  Red: 25% health or less, no ammo, no power, or a cut wire. Blade traps and fences stop at 25%, which is shown as BROKEN.
- **Off** is never an alert: a switch or timer that is off, or a source that a player turned off. **Armed** waits
  for a motion sensor, pressure plate or trip wire. A trap that is off still warns about its health and ammo.
- **No power** is one alert for all traps together: the source has run dry, a solar bank has no sun, or the source is overloaded.
  `TrapWatch` hands the electricity out once more in the game's order, because blocks that an overloaded source no
  longer reaches keep the game's mark that they have power.
- **Wire cut**: the block that fed the trap is gone. A wire that a player took off leaves both blocks standing, and the trap is then
  just no longer listed. A picked-up relay looks like a destroyed one until the traps are wired again. A restart forgets it.
- A trap that is destroyed leaves the list without an alert, because the game does not tell that from picking it up.
- Power and ammo are known everywhere. Health is only known where somebody is; the last one seen is kept until the restart.
- The alerter's own light is only about its source. The traps are on the monitors.

## Machines

The owner chose on December 31, 2026: machines are found beside an interface, as on the Crafting page; stations that burn fuel and
collectors are listed, the workbench and cement mixer are not; it has a page of its own.

- Stations are those with a fuel slot, and collectors are blocks of the class `Collector`, so machines of other mods are found too.
- Yellow: the fire is on and the fuel lasts less than 10 minutes, or a collector is full. Red: something is queued, but the
  fire is out (NO FUEL or NOT LIT) or the output has no room. A cold station without an order never warns.
- What a collector lacks, such as jars or chicken feed, is shown but is no alert. A coop with several products is full only
  when all of them are.
- The fuel bar is full at one hour or more. Full slots last for days, so a bar of the slots would always look empty.
- The time to a collector's next item follows the speed of the game's day and its settings.
- Machines are only read where the area is loaded; the game itself lets them stand still elsewhere and catches up later.
- Several machines of a kind have a number and the way to them from the monitor.

## Rules

- **Nobody sees what they may not open.** The host makes a report for each player and counts only boxes and disks
  that this player may view. Everything else is one number: locked. Two players can see different numbers on one screen.
- It never moves items. The page is in the block's `meta2` (4 bits, so 16 pages at most) and the number that joined
  monitors share is in `meta` (0 is alone). The numbers in `MonitorPage` and `NodeKind.Monitor` are saved, so only append.
- Pinned items and the choice of camera are in `<save>/RefinedStorageControl/monitors.dat`, by position. Removing the monitor forgets them.
  Every monitor of a large screen keeps the page and these choices, so none is lost with one of them.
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
| Drones and crafting, what players chose for a monitor and its file, which screens join (pure, unit tests) | `Source/View/MonitorActivity.cs`, `MonitorSetup.cs`, `ScreenWall.cs` |
| Host: one report per player and network, one per frame, about every 2 s; sent only when changed and near | `Source/Game/Providers/MonitorService.cs` |
| Queues of the stations | `Source/Game/Crafting/StationBoard.cs` |
| Packages: the report, a player's pin and choice of camera | `Source/Game/Net/MonitorPackage.cs` |
| Joining and splitting | `Source/Game/Blocks/MonitorWall.cs` |
| Settings window | `Source/Game/UI/XUiC_RscMonitorSettings.cs` |
| Moves the game's help text out of the way (Harmony patch) | `Source/Game/UI/MonitorPrompt.cs` |
| Pages | `Source/Game/UI/MonitorScreen.cs` |
| Text, boxes and icons as three meshes | `Source/Game/UI/ScreenPainter.cs` |
| Camera: block, model and aiming, pictures | `Source/Game/Blocks/BlockRscCamera.cs`, `Source/Game/UI/CameraHead.cs`, `CameraFeeds.cs` |
| Power: reading, limits, time left (pure, unit tests) | `Source/View/PowerReading.cs` |
| Power: host reads the sources once a second; package, lamp, window | `Source/Game/Providers/PowerWatch.cs`, `Source/Game/Net/PowerPackage.cs`, `Source/Game/UI/PowerLamp.cs`, `XUiC_RscPower.cs` |
| Traps: what counts as urgent (pure, unit tests); following the wires on the host | `Source/View/TrapReading.cs`, `Source/Game/Providers/TrapWatch.cs` |
| Machines: what counts as urgent (pure, unit tests); reading them on the host | `Source/View/MachineReading.cs`, `Source/Game/Crafting/MachineBoard.cs` |
| Block, pages by E | `Source/Game/Blocks/BlockRscMonitor.cs` |

`rsc monitor list` (F1, host) prints each loaded monitor with its page, state and the text on its screen.
`rsc power list` prints each Power Alerter with its limits, its sources and what is lit on it.
`rsc power traps` prints the traps of each alerter with their state, health, shots and position.

## Tests

`rsc-monitor` in the test kit covers the first three pages, a stranger's lock, power loss, a restart and removal with
one player. `rsc-monitor-alerts` covers low stock, running out, restocking and a restart. `rsc-monitor-pages` covers
pinned items, a flight, a crafting order and large screens. `rsc-camera` covers two cameras, choosing
and taking turns, aiming, night, a camera out of reach, the preview before placing, a restart and removal. `rsc-power` covers a
generator, battery bank and solar bank, both limits, an alert, running out, a restart and removal. `rsc-traps` covers
five traps behind a relay, a switch and a pressure plate: ammo, damage, overload, a source turned off and run dry, a cut wire and a restart. `rsc-machines` covers a forge, campfire, chemistry station and dew collector:
fuel, metal, stops, a full collector, two of a kind and a restart. The unit tests cover full
storage and storage that is not loaded. Not tested: a second player, a dedicated server, and the cost of many monitors on a very large storage.
