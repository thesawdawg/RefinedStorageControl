# Developer guide

How to set up a new machine, build, test, change the art and release. Agents start with [AGENTS.md](AGENTS.md). Where the work
stands is in [STATUS.md](STATUS.md).

## 1. Prerequisites

| Tool | Version used | Needed for |
|---|---|---|
| 7 Days to Die | 3.5.0 b16 (Steam; Windows, or Proton on Linux) | game assemblies to compile against; running the mod |
| .NET SDK | 6.0.4xx or later; 10 on Linux | `Tools/Build.ps1` (`dotnet build`) |
| .NET Framework 4.8 Developer Pack (targeting pack) | 4.8 | compiling the net48 mod and tests (Visual Studio's .NET desktop workload also installs it) |
| PowerShell | 7.x (`pwsh`) | build scripts |
| Python | 3.11+ | `Tools/check_repo.py` and the test kit; not part of the build |
| Blender | 5.3 (4.2+ works) | icons, previews and FBX models (`Tools/Art`) |
| Unity | **2022.3.62** with Windows Build Support, plus an activated licence (Personal is fine) | the model bundle (`Tools/Unity`). Must match the game's Unity minor release: 3.5 b16 ships 2022.3.62f2; 2022.3.62f3 has been used successfully. Check `UnityPlayer.dll` → Properties → Details after a game update. |
| ilspycmd | 8.2.0.7535 (optional) | decompiling the game for research (`Investigation/`) |
| git | any | GitHub remote `origin` (thesawdawg/RefinedStorageControl), branch `main` |

You only need Blender and Unity to change the art: the icons and `Mod/Resources/rsc.unity3d` are committed, so a code-only machine just needs the game, the .NET SDK and PowerShell.

On Linux, `BuildBundle.ps1` looks for Unity in `~/Unity/Hub/Editor` and Blender on the `PATH`. Install Unity with `unity install 2022.3.62f2 --changeset 7670c08855a9 -m windows-mono`. If the editor reports a missing `libxml2.so.2` (Ubuntu 26 no longer has it), put copies of `libxml2.so.2`, `libicuuc.so.74` and `libicudata.so.74` from an Ubuntu 24.04 package or snap in `~/Unity/compat-libs`; the script uses them for Unity only.

## 2. Set up a new machine

1. Install the game and run it once.
2. Clone the repo **inside the game's Mods folder**:
   ```
   cd "<Steam>\steamapps\common\7 Days To Die\Mods"
   git clone https://github.com/thesawdawg/RefinedStorageControl.git
   git -C RefinedStorageControl checkout main
   ```
   `Tools/Build.ps1` finds the game two folders up. A clone elsewhere works with `-GameRoot "<game folder>"`. The repo root has no `ModInfo.xml`, so the game never loads the dev tree itself (keep it that way).
   On Linux, run the game through Proton and keep the clone outside the Steam folder:
   `pwsh ./Tools/Build.ps1 -GameRoot "<game folder>" -Install`. This needs the .NET 10 SDK;
   the tests run on .NET 10 there, and the .NET Framework targeting pack comes from NuGet.
   The mod uses the game's own `Mods/0_TFP_Harmony`; do not package another 0Harmony.dll.
3. Build and install the dev copy:
   ```
   pwsh ./Tools/Build.ps1 -Install
   ```
   Expect `PASS: N checks passed.` and `Installed: ...\Mods\RefinedStorageControl_Dev`.
4. Start the game with EAC off, then make a new Creative world. Check the log for `[RSC] Refined Storage Control ... initialized` and `[RSC] Harmony patches applied`.
5. Optional, for game research (the decompile is not committed):
   ```
   dotnet tool install ilspycmd --version 8.2.0.7535 --tool-path .tools
   .tools\ilspycmd -p -o Investigation\AssemblyCSharp "..\..\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
   ```
   The game's Assembly-CSharp is publicized, so private members show as public with `[PublicizedFrom]`, and mod code may use them.
6. Optional, for art: install Blender and Unity (see section 1), sign in to Unity Hub, and activate a licence once.

## 3. Everyday workflow

| Task | Command |
|---|---|
| Build, unit tests, package | `pwsh ./Tools/Build.ps1` |
| Build, test and create a Nexus upload ZIP | `pwsh ./Tools/Package.ps1 alpha-1` → `Artifacts/RefinedStorageControl-alpha-1.zip` |
| ...and install to `Mods/RefinedStorageControl_Dev` | `pwsh ./Tools/Build.ps1 -Install` (close the game first: the DLL is locked while it runs) |
| Change icons/models (Blender only) | `"<Blender>\blender.exe" -b --factory-startup -P Tools/Art/rsc_art.py -- .` |
| Change models and rebuild the game bundle | `pwsh ./Tools/Unity/BuildBundle.ps1` (runs Blender, then Unity in batch mode; `-SkipBlender` reuses `Art/Models`; `-Only rscDroneDock,rscDockDrone` re-exports just those models) |
| Unit tests without the game | `dotnet run --project Tests/RefinedStorageControl.Tests.csproj` |
| Check that files are safe to publish | `python3 Tools/check_repo.py --commits origin/main..HEAD` |
| In-game diagnostics (F1) | `rsc` lists everything. Most useful: `rsc net list x y z`, `rsc disk list`, `rsc craft jobs`, `rsc craft stations`, `rsc dock list`, `rsc monitor list`, `rsc power list`, `rsc power traps`, `rsc power panels`, `rsc journal 50`, `rsc settings` |

**Logs:** `%AppData%\7DaysToDie\logs\output_log_client__*.txt` (newest file). RSC lines start with `[RSC]`.

`Package.ps1` takes one positional version label, validates the ZIP contents,
and prints its SHA256 checksum. The ZIP contains a single `RefinedStorageControl/`
folder, ready to extract into `Mods`. Re-running a label replaces that ZIP after
verification. The label names the archive; it does not change `Mod/ModInfo.xml`
or assembly versions. Update those separately when required. Packaging uses the
committed model bundle, does not install into the game, and does not upload to Nexus.

**Where the mod keeps world data:** `<save>/RefinedStorageControl/`, file by file in the [README](README.md#backup-and-recovery). On Linux
the game's data is under `steamapps/compatdata/251570/pfx/drive_c/users/steamuser/AppData/Roaming/7DaysToDie`.

**After a rename of block names**, old worlds lose those blocks; use a new world (ENV-04 allows it).

## 4. How the code is organised

See [AGENTS.md](AGENTS.md) for the folder map. The rules that matter most:

- **Purity boundary:** everything outside `Source/Game/` is pure C# with no game or Unity types. `Tests/` compiles all of `Source/` except `Source/Game/`, so a game type there breaks the test build. Put logic in the pure modules and unit-test it; keep `Source/Game/` thin.
- **Host authority:** every mutation happens on the host/server; clients send packages (`Source/Game/Net/`) and the server re-validates.
- **Network packages:** the game finds packages by class name, so names must be unique. Write primitives through `((BinaryWriter)_bw)`, because the game's `PooledBinaryWriter` has span overloads net48 can't resolve.
- **Game references:** `Source/RefinedStorageControl.csproj` references Assembly-CSharp, UnityEngine.CoreModule, UnityEngine.PhysicsModule, Unity.Addressables, LogLibrary and InControl, all with `Private=false`. The build refuses to package any game assembly.
- **XML and localization:** mod XML lives in `Mod/Config/` (validated by the build). The game reads only `Config/Localization.csv`, with the header `Key,File,Type,UsedInMainMenu,NoTranslate,english`.
- **Settings:** balance values live in `Mod/Settings.xml` (`Source/Config/RscSettings.cs` defines names, ranges and defaults).

## 5. Decisions and documents

- [ROADMAP.md](ROADMAP.md) specifies proposed post-alpha milestones, dependencies,
  defaults and acceptance scenarios. It is a planning document; promote accepted
  milestone requirements into SPECS and the design before implementation.
- [SPECS.md](SPECS.md) holds the requirements, with IDs (NET-, ROUTE-, DISK-, CRAFT-, RUN-, ...), acceptance scenarios A01-A15 and the open-decision table (F-ids).
- [RefinedStorage-Design.md](RefinedStorage-Design.md) is the decision record and implementation notes for each phase. It's the source of truth when something is unclear.
- [TODO.md](TODO.md) holds the milestone checklists. Items are marked "built; awaiting in-game checks" until the owner tests them.
- **Rule:** a decision is never hard-coded until the owner accepts it. When accepted, record it in the design doc **and** SPECS (with the date), and update the affected acceptance scenarios in the same change. Still open: F08/F09 (v2) and the F12 cap value (benchmark).
- Since December 2026 a feature has one document of its own, such as [POWER-PANEL.md](POWER-PANEL.md): what the owner chose, the rules, where the
  code is and what is not tested. SPECS covers M0 to M6, wires and the Beacon-Pad. The `*-TEST-GUIDE.md` files are the older by-hand runs;
  new by-hand tests are `*-feel` suites of the test kit.

## 6. Testing in the game

The unit tests cover only the pure code. Everything in `Source/Game/` is tested by the **test kit**, a separate private repository
(`7dtd-testkit`) that belongs beside this one in the same folder. It starts the real game with its own saves, settings and offline
login, plays a suite (JSON) and reports pass or fail. Its README lists every step. From the kit's folder:

| When | Command |
|---|---|
| While changing things | `python3 testkit.py --dev suites/rsc-panel.json --project projects/refined-storage-control.json` |
| To see that a build works | `python3 testkit.py suites/rsc-panel.json --no-user --jobs 2 --mod ../RefinedStorageControl/Artifacts/RefinedStorageControl` |
| The owner tries it | the same with a `*-feel` suite, without `--no-user`, and nothing else running |
| Before a merge | `python3 check.py projects/refined-storage-control.json` |
| Before a release | `python3 check.py projects/refined-storage-control.json --all`, then `release.py` |

| Area | Suites |
|---|---|
| Wires, power, switching an older world | `rsc-wires`, `rsc-switch`, `rsc-joined` |
| Terminal, loadouts, presets, Keep stock, Supply | `rsc-half-stacks`, `m2-loadouts`, `m3-presets`, `m4-keep-stock`, `m5-supply` |
| Drone Dock, Beacon-Pad | `m6-*`, `beacon-*` |
| Monitor, camera | `rsc-monitor*`, `rsc-camera` |
| Power Alerter, traps, machines | `rsc-power`, `rsc-traps`, `rsc-machines` |
| Power Panel | `rsc-panel` |
| Stations tab, orders at a station | `rsc-stations`, `rsc-station-pane`, `rsc-station-orders` |

A new feature gets a scripted suite for its core path and a restart, and a turn for the owner in a `*-feel` suite. Give a feature an
`rsc` console command that prints its state: a suite can check that far more reliably than a picture. Look at the
screenshots and search the logs for ` ERR ` and ` EXC ` even after a pass.

## 7. Art pipeline

The current visual direction is server room: slate steel, black fronts and backlit
names and icons. See [Art/ART-DIRECTION.md](Art/ART-DIRECTION.md)
for component identities, export constraints and the in-game review checklist.
Geometry lives in `Tools/Art/rsc_server.py`, painted surfaces and texture baking in
`rsc_surfaces.py`; `rsc_art.py` validates block bounds and renders/exports the assets.

1. `Tools/Art/rsc_art.py` builds every model from primitives in Blender, so there are no hand-edited `.blend` files to merge. Each component has one light colour (see the `BLOCKS` and `DISK_TIERS` tables). A full run takes about three minutes. It writes:
   - `Mod/UIAtlases/ItemIconAtlas/<name>.png`: 160×160 icons (shipped; blocks and items use `CustomIcon=<name>`)
   - `Art/Renders/`: 512 px previews and `lineup.png`
   - `Art/Models/<name>.fbx`, plus `Art/rsc_models.blend`
   - `Art/Textures/<name>_color.png` and `_metal.png`: the baked surfaces
2. `Tools/Unity/BuildBundle.ps1` runs `RscBundleBuilder.Build` in `Tools/Unity/RscBundle` and writes `Mod/Resources/rsc.unity3d`. `blocks.xml` uses `Model=#@modfolder:Resources/rsc.unity3d?Assets/RSC/Prefabs/<block>.prefab`.
3. Commit the regenerated PNGs, textures, FBX files, blend file and bundle together with the script change.

Game conventions that the builder already handles, learned the hard way:

| Convention | Why it matters |
|---|---|
| Prefab pivot at the **block centre**; the model stands on y = -0.5 | The game places a model block's pivot at the block centre for every rotation. A pivot at the model's base made models float half a block. |
| Collider on the **prefab root** | A hit is traced back to its block by comparing against the root transform; a child collider left blocks impossible to interact with. |
| `T_Block` tag set **at runtime** (`BlockRscNode.OnBlockEntityTransformBeforeActivated`) | Bundles store tags as indexes into the building project's tag list, which don't match the game's. |
| Child named `WireOffset` | It's where wires attach (`TileEntityPowered.BlockTransform`). |
| Prefab name equals the asset name in the path | The game logs "Model has a wrong name" otherwise. |
| No coplanar faces between parts | Overlapping surfaces flicker (z-fighting); see the top plates in `rsc_art.py`. |
| Unity minor release matches the game | Bundles from a newer Unity generally don't load in an older player. |

## 8. Other gotchas found during development

- **Item identity:** stackable items are keyed without their seed (`ItemKeys.FromItemValue`). The game stamps a clock-based seed on every new item and ignores it when stacking; keying on it split crafted batches into separate slots.
- **Wire rules:** only a controller, or a dock on its own, may take vanilla power, and RSC blocks never feed vanilla devices (NET-06). The host sees the reason as a swapped tooltip.
- **Blocks that were never wired** have no power item, so they aren't on any network. They have no tile entity either, because the game creates it when the wire tool first touches the block: never require one from a terminal, interface or cabinet; use `ConduitTopology.Placement` to tell whether a block was replaced or reloaded.
- **Pickup** uses the vanilla land-claim rule (only inside your own claim). Cabinets with disks refuse pickup.
- **Station attribution:** terminal jobs tag their queue entries with a negative crafter id (`CraftTags`), and a Harmony patch keeps those records from merging with players' own crafting.
- **Who does the work in an open window:** while a player has a workstation open, that player's game runs it, not the host. A rule for it has to reach every
  game, for example as a bit in the block (`StationFire`). Changing it on the host meanwhile is lost when the window closes.
- **Areas that are not loaded:** electricity is known for the whole world on the host, blocks and stations only near players. Treat "not loaded" as unknown, never as gone.
- **Wide blocks** (forge, chemistry station, dew collector) overwrite their neighbours when a test places them. Leave room.
- **Patches on hot paths** run for every powered block several times a second. Ask one cheap question first (`PanelBoard.AnyOff`).
- **The shell on Windows:** the Bash tool's heredocs mishandle some quoting, and `python -c` is unreliable through the pyenv shim. Write helper scripts to a file and run them with `python -I <file> <args>`.

## 9. Git and commits

- `main` holds the work that passed in game. New work goes on its own branch from `main`. Merging is the owner's decision, after they
  tried it in game. History is linear: rebase, then `merge --ff-only`. The remote is `origin` on GitHub. Pushing, opening PRs and
  publishing need the owner's go-ahead each time. `develop` and `game-3.5` are older lines, fully contained in `main`.
- **Checks on GitHub** (`.github/workflows/checks.yml`) run on every push: the unit tests, valid XML, and `Tools/check_repo.py`, which refuses built or game files and private data. GitHub has no copy of the game, so `Source/Game` is not compiled there. This repository is public and a push is public at once, so run `python3 Tools/check_repo.py --commits main..HEAD` before pushing.
- **Before a merge**, the test kit's `check.py` runs those checks, builds the branch once and plays the suites that fit the changed files. It needs the game, so it never runs on GitHub. Do not connect a self-hosted runner to this public repository: a stranger's pull request could run code on that PC.
- **A release** uses the test kit's `release.py` after `check.py --all` passed on the merged `main`: it backs up, installs and publishes exactly the build that was tested, and refuses any other. Without `--install` or `--publish` it only practises. Both flags need the owner's go-ahead each time. The release text links the commit that was built, so later packs are not listed here.
- Keep build output out of git (`bin/`, `obj/`, `Artifacts/`, Unity `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Assets/RSC/`, `BundleOut/`, `*.blend1`, `Investigation/`, `.tools/`).
- One logical change per commit, with the message explaining why. Agent commits end with the co-author line the harness provides.
