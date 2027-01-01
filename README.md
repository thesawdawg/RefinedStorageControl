# Refined Storage Control

A storage-network mod for 7 Days to Die 3.5.0 b16, inspired by Minecraft's Simple Storage Network and Refined Storage. Windows PC, solo and player-hosted co-op (up to six players), EAC disabled.

Centralized storage access is the primary goal. What is released, being tested and planned is in [STATUS.md](STATUS.md).

Worlds built with the older **Storage Conduit** keep working until the host switches them to wires; back up the save
first. See [WIRE-STATUS.md](WIRE-STATUS.md).

## What it does

- **Network:** wire controllers, interfaces, terminals, cabinets and docks to each other in any order. A wire reaches 15 blocks and a block feeds up to 9 others; relays extend it. Storage wires are violet, so they stand out from normal power. A simple controller needs no power and moves 2 stacks per second; an advanced controller takes normal power for the whole network, moves 20 per second and enables disks.
- **Physical storage:** any player-placed container touching an interface joins the network, with its normal lock and access rules. Interfaces have a priority and a deposit filter.
- **Digital storage:** disks from 1k to 1m items go into drive cabinets, with an owner and a per-player access list (deposit, withdraw, craft, configure).
- **Terminal:** search, categories, sorting and favorites; take and store from one window.
- **Crafting:** the terminal's Craft mode queues recipes on a workbench, forge, campfire, chemistry station or cement mixer touching an interface, using the station's own rules. Finished items return to storage, and a land claim keeps the base running while you are away.
- **Stations:** the terminal's Stations tab is one place for every connected forge, campfire, workbench, chemistry station, cement mixer and collector. Choose one to see what is inside, load fuel and raw material from storage, order at it, and collect what is finished. It also lights and puts out fires, pauses smelting, and can put a fire out when nothing is left to do. See [STATIONS.md](STATIONS.md).
- **Planning:** loadouts that restock your backpack, routing presets, personal Keep stock targets, and a supply board where a team posts what a project needs. Nothing is crafted or taken by itself.
- **Drones:** a Drone Dock sends items to another dock, and a Beacon-Pad that you carry calls a drone to you. Docks get a waypoint on the map.
- **Monitor:** a wall screen with pages for stock, alerts, pinned items, drones, crafting, power, traps and machines. Screens next to each other join up to 3x3. A **Surveillance Camera** shows its picture on one.
- **Power:** a **Power Alerter** on a generator, battery bank or solar bank warns when it runs low. A **Power Panel** switches traps, lights, doors and sources one by one or in groups. See [POWER-PANEL.md](POWER-PANEL.md).

## Install

1. Turn off EAC: in the launcher, choose to start the game without EasyAntiCheat.
2. Copy the `RefinedStorageControl` folder into `<7 Days To Die>/Mods/`, so that `Mods/RefinedStorageControl/ModInfo.xml` exists.
3. In co-op, the host and every player need the same version installed.
4. Start a new world. Existing saves load, but the mod is tested only on new ones.

## Settings

`Mods/RefinedStorageControl/Settings.xml` holds the transfer rates, the disk and filter survival chances, the crafting countdown and largest request, the lifetime of dropped items, and the journal size. Each entry explains its range. The host's file decides in co-op. A bad value falls back to its default and is reported in the game log; `rsc settings` in the F1 console shows the values in use.

Block power use, recipes and unlock levels are ordinary game XML in `Config/blocks.xml`, `Config/recipes.xml` and `Config/progression.xml`.

## Backup and recovery

The mod keeps its world data next to the save, in `<save folder>/RefinedStorageControl/`:

| File | Holds |
|---|---|
| `disks.dat` | every disk and its contents, and which cabinet slot each disk is in |
| `nodes.dat`, `aliases.dat` | interface and cabinet priority and filter; names given to devices and containers |
| `connections.dat` | whether the world uses wires or old conduits. The wires themselves are in the game's `power.dat` |
| `jobs.dat` | terminal crafting jobs in progress and XP waiting for its player |
| `logistics.dat` | Drone Docks, Beacon-Pads, routes, and cargo in flight |
| `loadouts.dat`, `presets.dat`, `stocktargets.dat`, `supplyboards.dat` | loadouts, routing presets, Keep stock targets, supply boards |
| `monitors.dat`, `power-panels.dat`, `stations.dat` | what players chose for each monitor; the groups of each Power Panel and what it holds back; smelting and Auto-off of stations |
| `transfers.dat`, `*-outbox.dat`, `*-checkpoints.dat`, `physical-chunks.dat` | records for recovering an interrupted transfer. Never delete them or restore one alone |
| `journal.log` (+ `.1`) | a readable record of transfers, disk changes, crafting and admin commands |

Each `.dat` file, except the recovery records, keeps a `.bak` of the previous save. Back up the whole save folder, including this subfolder, while the game is closed.

- **Disk export:** `rsc disk export <id>` (or `all`) writes a readable list of a disk's owner, access list and items to `RefinedStorageControl/export/`. It is a record only; nothing is imported automatically.
- **Journal:** `rsc journal [lines] [text]` shows recent events, for example `rsc journal 50 craft`.
- **After a crash:** each file returns to its last save independently, so items moved between containers and disks after the last save may be lost or duplicated. Saving before risky actions limits this.
- **Unreadable files:** an unreadable file is renamed with an `.unreadable-<time>` suffix and the world starts with defaults instead of overwriting it.

## Update

Close the game, save a copy of your `Settings.xml` if you changed it, replace the mod folder, then put your settings back. The world files are versioned and read by newer builds.

## Uninstall

Remove `Mods/RefinedStorageControl`. Worlds that used the mod lose its blocks and disk items, and **everything stored on disks is lost**. Move items back into ordinary containers first. Items in containers stay where they are.

## Console commands (F1)

| Command | Use |
|---|---|
| `rsc net list x y z` / `rsc net config x y z` | items reachable through the network of a block; an interface's priority, filter and containers |
| `rsc disk list` / `rsc disk owner <id> <player>` / `rsc disk export <id\|all>` | disks, ownership, export |
| `rsc craft jobs` / `stations` | crafting countdowns, jobs, keepalive and banked XP; the fires that each terminal reaches |
| `rsc dock list` / `rsc monitor list` | docks and flights; monitors, their pages and the text on them |
| `rsc power list` / `traps` / `panels` | Power Alerters and sources; traps on their wires; what each Power Panel reaches and its groups |
| `rsc journal [lines] [text]` | recent events |
| `rsc settings` | values in use |

## Building from source

`pwsh ./Tools/Build.ps1` builds, runs the test harness and packages `Artifacts/RefinedStorageControl`; `-Install` also copies it to `Mods/RefinedStorageControl_Dev`. See [AGENTS.md](AGENTS.md).

## Documents

- [Where the work stands](STATUS.md): released, waiting, not tested, next.
- [Developer guide](DEVELOPMENT.md): setup, build, testing, art, releases, pitfalls. Agents start with [AGENTS.md](AGENTS.md).
- One document per feature: [wires](WIRE-STATUS.md), [monitor, camera and power](MONITOR-STATUS.md), [Power Panel](POWER-PANEL.md), [stations](STATIONS.md), [drones](M6-STATUS.md), [Beacon-Pad](BEACON-STATUS.md), [game 3.5 and hosting](GAME-3.5.md).
- [Specification](SPECS.md), [design and decisions](RefinedStorage-Design.md), [checklist](TODO.md), [older roadmap](ROADMAP.md).
- Kept for history: [notes from October to December](HISTORY.md), `M0` to `M5` status and test guides, `P0` to `P3`, `CONDUIT-*`, [research](RefinedStorage-Research.md), [questionnaire](RefinedStorage-Questions.md).

## Personal keep-stock planning (M4)

Open the terminal and choose Keep stock. Select visible stored supplies, save a
personal target, select an exact-output recipe and Review the shortage batch.
Read every detail page and Confirm once to submit normal manual crafting. Target
0 removes a line; Crafts 0 uses the capped shortage batch. Stock excludes backpack
and pending/uncollected output. Personal plans reserve nothing and never start
jobs automatically.

## Co-op supply board (M5)

Terminal -> Supply lets a board owner add members and members post named material
projects. Search material references, add exact item/count lines and explicitly
Contribute a matching backpack stack. Membership grants no storage access. Only
accepted deposits count; fulfilled requests reserve nothing and stay fulfilled
after later withdrawals. Failed/excess items stay or return without drops, with
retained delivery if backpack space changes. There is no automatic contribution,
crafting or keepalive.
