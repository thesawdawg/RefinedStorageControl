# RefinedStorageControl

A 7 Days to Die mod (game 3.5.0 b16, C# net48, Harmony): a wired storage network with terminals, digital disks, crafting, drones,
monitors and power control. Made for solo play and co-op hosted by a player. Several parts of a real co-op world depend on it, so lost items
or a broken save are the worst outcome.

## Start here

1. [STATUS.md](STATUS.md): what is released, what waits on which branch, what is not tested, what comes next. **Update it when that changes.**
2. [DEVELOPMENT.md](DEVELOPMENT.md): setup, build, testing in the game, art, releases, pitfalls.
3. The document of the part that you change, from the table below.

| Before you change | Read |
|---|---|
| Wires, network, power demand | [WIRE-STATUS.md](WIRE-STATUS.md) |
| Monitor, camera, Power Alerter, traps and machines pages | [MONITOR-STATUS.md](MONITOR-STATUS.md) |
| Power Panel, groups | [POWER-PANEL.md](POWER-PANEL.md) |
| Stations tab: all machines, their contents, orders and fires | [STATIONS.md](STATIONS.md) |
| Drone Dock, waypoints / Beacon-Pad | [M6-STATUS.md](M6-STATUS.md) / [BEACON-STATUS.md](BEACON-STATUS.md) |
| Transfers, replies, recovery files | [M0-STATUS.md](M0-STATUS.md), and the notes on that file in [HISTORY.md](HISTORY.md) |
| Loadouts, presets, Keep stock, Supply | [M2](M2-STATUS.md), [M3](M3-STATUS.md), [M4](M4-STATUS.md), [M5](M5-STATUS.md) |
| Blocks' look, models, icons | [Art/ART-DIRECTION.md](Art/ART-DIRECTION.md) |
| Hosting, Linux, co-op freezes, game 3.5 | [GAME-3.5.md](GAME-3.5.md) |

[SPECS.md](SPECS.md) has the requirements with IDs and [RefinedStorage-Design.md](RefinedStorage-Design.md) the decisions behind M0 to M6. [TODO.md](TODO.md) is the checklist,
[ROADMAP.md](ROADMAP.md) the older plan. HISTORY.md holds dated notes: what it calls "current" or "next" is not.

## Commands

```
pwsh ./Tools/Build.ps1 -GameRoot "<game folder>"               # build, unit tests, package; wait for "0 Error(s)" and "PASS"
dotnet run --project Tests/RefinedStorageControl.Tests.csproj  # unit tests only, without the game
python3 Tools/check_repo.py --commits origin/main..HEAD        # before every push
```

`-GameRoot` is only needed when the clone is not inside the game's `Mods` folder. The result is `Artifacts/RefinedStorageControl`. Tests in the
real game come from the separate `7dtd-testkit` repository: see "Testing in the game" in DEVELOPMENT.md. A green build proves nothing about `Source/Game/`.

## Needs the owner's go-ahead, each time

- Merging to `main`, pushing, pull requests, publishing. This repository is **public**: a push is public at once.
- `Build.ps1 -Install` and `release.py --install` or `--publish`, which change the owner's real game.
- Rewriting history or deleting branches and backups.

An earlier "yes" covers only what it was given for. Work on a branch from `main` and commit there freely in small Conventional Commits.

## Rules that must hold

- **Purity:** everything outside `Source/Game/` is plain C# without game or Unity types. `Tests/` compiles all of it, so a game type there breaks the
  build. Put rules, formats and messages there, with unit tests, and keep `Source/Game/` thin.
- **Host authority:** only the host changes anything. A client sends a request, and the host takes the player from `Sender`, never from the payload, and checks reach,
  permission and the current state again.
- **Packages:** the game finds them by class name, so names are unique. Write primitives through `(BinaryWriter)bw`. Every size read from
  the network or a file has a limit. Changing one means that all players must update.
- **Saved numbers:** only append to `NodeKind`, `MonitorPage`, `GroupMode`, the lists in `StationMarks` and the steps in `PowerLimits`. `MonitorPage` has room for 16 (12 used).
- **Save files:** use `RscSaveFile`, with a version number. An unreadable file is kept and reported, never overwritten. A new file goes
  into the README's table.
- **Recovery files** (`transfers`, `*-outbox`, `*-checkpoints`, `physical-chunks`): never delete, rotate, restore alone or relax a check to clear an error. A
  reply or grant is given out once. When unsure, hold and report; never guess a refund.
- **Nothing stays stuck:** whatever a block holds back in the game, such as a trap without power, ends when that block is gone.
- **Never ship or commit** the game's files, its decompiled code, or build output. No names of players or worlds, account IDs, addresses or
  local paths either, also not in pictures and binary files.
- **No `ModInfo.xml` at the root.** A clone may sit in the game's `Mods` folder, and the game would load the source tree.
- **No self-hosted runner** on this repository: a stranger's pull request could run code on that PC.
- Decisions still open in SPECS (F08, F09, the F12 cap) stay configurable or unbuilt until the owner accepts them.

## Layout

| Folder | What |
|---|---|
| `Source/Core` | Network registry, wire plan, IDs |
| `Source/Storage`, `Access`, `Routing` | Disks, access lists, budgets, filters and order of deposits |
| `Source/Crafting`, `Loadouts`, `Stock`, `Supply` | Crafting plans and jobs, loadouts, Keep stock, supply boards |
| `Source/Logistics` | Docks, Beacon-Pads, flights, cargo |
| `Source/View` | What terminals, monitors and panels show, and their messages |
| `Source/Config`, `Diagnostics` | Settings.xml values, journal |
| `Source/Game/Blocks`, `UI`, `Net` | Blocks, windows and screens, packages |
| `Source/Game/Providers` | Host services and console commands |
| `Source/Game/Crafting` | Machines: orders, readings, contents, fire |
| `Source/Game/Topology`, `Persistence` | Wires and power; save files and hooks |
| `Source/Game/Prototypes` | Old `rsc proto` experiments, development only |
| `Tests` | Console test program for everything outside `Source/Game` |
| `Mod` | What ships: XML, texts, icons, `Settings.xml`, the model bundle, the players' `README.txt` |
| `Art`, `Tools/Art`, `Tools/Unity` | Models made by script in Blender, packed by Unity. The results are committed |
| `Artifacts`, `Investigation` | Build output and decompiled game code. Never committed |

Adding a block touches: `NodeKind`, `RscBlocks.cs`, `NodeConfigFile.cs`, a block class if needed, `blocks.xml`, `recipes.xml`, `progression.xml`, `Localization.csv`, the art
scripts and the bundle, a console command, a suite in the test kit, `Mod/README.txt`, README.md and STATUS.md. Use the newest block as a pattern.

## What the owner expects

- Ask about real choices before building, with a few options and a recommendation. Settle the rest yourself.
- Few tests: the core path and the failure that would do real damage. The owner judges looks and feel by hand.
- Windows: the open tab and every chosen row or button are marked through `ChosenButtons` (never by greying them out), no text over the edge of a button, no large option wheels, help texts that do not cover anything. A new block must be visible before it is placed.
- Say plainly what was not tested. One player in the kit is not co-op.
- Comments say why. Public members have a summary. Texts for players are short and simple.
