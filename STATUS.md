# Where the work stands

Updated January 1, 2027. Check it against `git log --oneline main..` and `git branch --no-merged main`, and update it with each merge, release or owner test.

## Released

Mod pack 2026.12.31, built from `5b97b54`: everything up to the Surveillance Camera, wires, drones and the earlier milestones.

On `main` but **not released**: the Power Alerter with the monitor's Power page, and half stacks (Shift and right-click in the terminal).

## Built and accepted by the owner, waiting for the merge

The owner played `rsc-traps-feel` on December 31, 2026 and accepted all six turns. They asked for two things: a clear mark on the open tab (done), and
one place for all machines and their materials (last row). They tried both on January 1, 2027 in `rsc-station-pane-feel`:
"this meets my expectations for now and works well".

Each branch builds on the one before, so merging the last brings all of them. They are local until the owner approves a push.

| Mod | Test kit | Adds | Suites |
|---|---|---|---|
| `feat/trap-watch` | `feat/trap-steps` | Traps page: health, power and ammo | `rsc-traps` |
| `feat/machine-watch` | `feat/machine-steps` | Machines page: fuel, orders, molten metal, collectors | `rsc-machines` |
| `feat/power-panel` | `feat/power-panel-steps` | Power Panel: devices, groups, day and night | `rsc-panel` |
| `feat/panel-stations` | `feat/panel-station-steps` | Fires on the panel, which the next branch takes off again; these documents | |
| `feat/terminal-stations` | `feat/terminal-station-steps` | Stations tab in the terminal: fires, smelting, Auto-off | `rsc-stations` |
| `fix/control-gaps` | `fix/control-gap-steps` | Alerts for drones that need help, orders at the chemistry station and cement mixer, no trap stuck off | `rsc-station-orders` |
| `feat/selected-buttons` | `feat/selected-button-steps` | Blue mark on the chosen tab, row or button in every window | the suites of those windows |
| `feat/station-pane` | `feat/station-pane-steps` | Stations tab for all machines: contents, loading, collecting, orders at one machine | `rsc-station-pane`, `rsc-stations` |

## Next, in this order

1. With their go-ahead: merge both stacks to `main` and push.
2. One release with the Power Alerter, half stacks, traps, machines, the panel and the Stations tab: `check.py --all` on the merged `main`, a practice run of
   `release.py`, then ask again before `--publish`.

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
