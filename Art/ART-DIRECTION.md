# RSC: salvaged workshop equipment

October 24, 2026 redesign. The visual story is surviving electronics rebuilt
from industrial scrap: dependable storage assembled by a resourceful survivor.

## Shape and materials

- Muted olive and grey sheet steel, rusted washers, chipped paint, aged paper
  labels, brass contacts, exposed cables and mismatched replacement panels.
- Use bright accents sparingly as pilot lights or painted identification. Keep
  capacity colors and device roles readable at inventory-icon resolution.
- Wear is deterministic, low-poly surface geometry with named PBR materials.
  Blender procedural textures are not required in game. The Unity builder reads
  `rsc_worn_<hex>_<metallic>_<roughness>` and recreates Standard materials.
- Chips and labels sit above faces with separation; avoid coplanar surfaces.
  Do not damage functional silhouettes just to add visual noise.

| Component | New visual identity |
|---|---|
| Storage Controller | Olive fuse box, analog dial, ceramic fuses, external repair lead |
| Advanced Storage Controller | Upgraded field controller with capacitor bank and blue indicator |
| Storage Relay | Compact rusty mounting plate, ceramic insulators and jumper cable |
| Storage Interface | Six-port salvaged patch panel, amber patch cable and ID strip |
| Storage Terminal | Repaired CRT, green phosphor readout, mismatched keys, tape and equipment crate |
| Drive Cabinet | Six numbered removable trays, worn steel frame, individual pilot lamps |
| Six disk tiers | Reclaimed metal cartridges, colored capacity bands, paper labels and brass contacts |
| Storage Conduit (experimental branch) | Steel cable tray, bundled insulation, rusty brackets and visible brass face caps; runtime enables the six authored arms from actual adjacency |
| Drone Dock | Helipad on four legs over a slim grey cabinet: hazard-striped edge, painted H, green corner lamps |
| Dock drone | Olive six-rotor scout with a cargo crate, black dome and red strobe; stands on the deck, flown by `DockCourier` |
| Beacon-Pad | Open grey field case: orange landing marks in the base, green screen, knobs and aerial in the lid |

## Reproduction and compatibility

On the conduit branch, main device housings (both controllers, interface,
terminal and cabinet) fit the exact 1x1x1 voxel envelope. Controls are recessed,
and receiving pads are centered on all six faces. The CRT remains a battered
green-screen console inside the full-size case. Conduit arm ends meet +/-0.5
planes; the relay keeps its smaller silhouette. All root colliders use one
centered voxel, independent of decorative mesh bounds. Blender checks the model
envelope and Unity rejects missing, offset or non-flush connection faces.

The Drone Dock has pads on five faces: its top is the landing deck, 0.1 m below
the voxel's top, with only the corner lamps reaching the full height. The drone
is a separate, collider-free prefab (`PARTS` in `rsc_art.py`). Its blades are named
`rotor_blade` so the mod can spin them.

The Beacon-Pad joins no conduits and does not fill its voxel. Its colliders follow the parts `case_base` and
`case_lid`, so a player can step on it. The drone stands at `DroneStand`, which the Unity builder places in the
middle of `landing_ring`: slightly forward, so the rear rotor stays clear of the lid.

`Tools/Art/rsc_art.py` owns render/export; `Tools/Art/rsc_salvage.py` owns geometry.
Use the normal Blender/Unity workflow in [DEVELOPMENT.md](../DEVELOPMENT.md).
All nine blocks, the dock's drone and six cartridge meshes export as FBX, previews and inventory
icons. The Unity bundle deploys the nine placeable block models and the drone; held
and dropped disk items retain their vanilla model until item-prefab integration
is separately implemented and tested. Their new cartridge geometry is available
in the Blender scene and FBX files, and their inventory icons are updated.

Block IDs, recipes, storage behavior, root colliders, runtime block tag and wire
attachment conventions remain unchanged. Blender validates block geometry fits
within one block and reports evaluated triangle counts before exporting. FBX
export errors fail the run instead of leaving stale models silently packaged.

## In-game review

After rebuilding the bundle and installing with the game closed, check all six
blocks in daylight and at night, in every placement rotation. Aim at each block,
use applicable E actions, connect wires, and verify adjacent-container discovery
through the interface. Check controller top bounds, relay floor alignment and
surface flicker. Review all disk icons at native inventory size. Existing saves
should retain device identity because no XML block/item identifiers changed.

Blender renders and a successful bundle build establish asset-generation results;
collision, interaction, lighting and performance still require game testing.
