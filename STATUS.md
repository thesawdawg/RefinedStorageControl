# Where the work stands

Updated January 1, 2027. Check it against `git log --oneline main..` and `git branch --no-merged main`, and update it with each merge, release or owner test.

## Released

Mod pack 2026.12.31, built from `5b97b54`: everything up to the Surveillance Camera, wires, drones and the earlier milestones.

On `main` but **not released** yet, all accepted by the owner by hand. Every suite of the test kit passed on it on January 1, 2027.

| Adds | Suites |
|---|---|
| Power Alerter, and the monitor's Power page | `rsc-power` |
| Half stacks: Shift and right-click in the terminal | `rsc-half-stacks` |
| Traps page: health, power and ammo | `rsc-traps` |
| Machines page: fuel, orders, molten metal, collectors | `rsc-machines` |
| Power Panel: devices, groups, day and night | `rsc-panel` |
| Stations tab for all machines: contents, loading, collecting, orders, fires, smelting, Auto-off | `rsc-station-pane`, `rsc-stations` |
| Alerts for drones that need help, orders at the chemistry station and cement mixer, no trap stuck off | `rsc-station-orders`, `rsc-monitor-alerts` |
| Blue mark on the chosen tab, row or button in every window | the suites of those windows |

Nothing waits on a branch.

## Next

One release with all of the above: a practice run of `release.py`, then ask the owner before the backup, `--install` and `--publish`. All players must update together.

## Not tested

- **A second player** at: the Traps, Machines and Power pages, the alerter's light, half stacks, the Power Panel, the Stations tab, a forge with smelting turned off, the
  camera fix of pack 2026.12.31, dock waypoints on their map, the Beacon-Pad.
- Switching devices in areas that are not loaded. Solar banks at night, motion sensors, the apiary and the chicken coop.
- A dedicated server, many monitors on a very large storage, a crash in the middle of a transfer.
- The deferred by-hand acceptance of M0 to M5 (the `*-TEST-GUIDE.md` files). Their scripted suites pass.

## Known problems

- **Co-op freezes** about an hour after an Epic connection starts. A direct connection is the chosen solution, not confirmed yet: see
  [GAME-3.5.md](GAME-3.5.md#co-op-freezes-after-about-an-hour).
- A trap that is destroyed leaves the Traps page without an alert.
- A lost reply to a transfer can stay unresolved after a crash. The mod then holds and reports; it does not guess.

## Ideas that came up, none approved

Keeping fuel topped up by itself (the owner chose loading by hand); loading jars and other supplies into collectors; cancelling an order that already runs; reloading traps from storage; alerts away from a monitor, such as in the terminal; panel groups for the blood moon or to save power; an alert for destroyed traps;
night vision or motion alerts for cameras; "string" points that show a wire as a pipe; gas cost by weight; vehicle storage; removing the conduit code.
