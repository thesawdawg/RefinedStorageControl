# RSC: server room

December 28, 2026 redesign, chosen by the owner from four looks. It replaces the salvaged workshop equipment of
October 24. The set reads as one family of clean equipment: slate steel cases, black glass fronts and one light
colour per role.

## Shape and materials

- Every device's name and icon is **backlit**, so it can be read in a dark room. Names are near-white with a tint
  of the role colour (`lettering()`); the round badge carries the icon (`badge()`). Cabinet-sized blocks repeat
  the name on both sides.
- Role colours: Controller cyan, Advanced Controller blue, Interface amber, Terminal green, Drive Cabinet violet,
  Relay teal, Dock and Beacon-Pad mint. Disk capacity colours are unchanged.
- Surfaces (`surface()`) are painted procedurally in Blender: edge wear, dirt in corners and a little unevenness.
  They are baked into two images per model, `Art/Textures/<name>_color.png` and `<name>_metal.png` (metallic in
  red, smoothness in alpha). The Unity builder turns them into one Standard material, `rsc_tex_<name>`.
- Lights (`glow()`) are not baked, which keeps lettering sharp at any distance. The Unity builder reads their
  colour and strength from the material name, `rsc_glow_<hex>_<strength>`. They glow but cast no light on other blocks.
- Parts sit apart from the faces behind them; avoid coplanar surfaces.

| Component | Identity |
|---|---|
| Storage Controller | CONTROL: one dial, three lamps, three switches, core icon |
| Advanced Storage Controller | CONTROL II: two dials, two level columns, five switches, denser core icon |
| Storage Interface | INTERFACE: six ports, one amber patch lead, swap-arrows icon |
| Storage Terminal | TERMINAL: green readout, keyboard, prompt icon |
| Drive Cabinet | DRIVES: six numbered trays with activity lights, stacked-bars icon |
| Storage Relay | RELAY: compact case on a bolted plate, named on all four sides, two insulators and a lit jumper |
| Storage Conduit | Steel joint with six arms, a light ring and coupling on each; the game shows the arms in use |
| Drone Dock | DRONE DOCK: helipad on four legs over a black-fronted cabinet, H icon, corner lamps |
| Dock drone | Six-rotor scout with a cargo crate and red strobe; flown by `DockCourier` |
| Beacon-Pad | BEACON-PAD: open field case with orange landing marks, radar screen and a lit CALL button in the lid |
| Storage Monitor | MONITOR: thin wall panel with an ice white edge light; the game draws its picture |
| Power Alerter | POWER: small yellow panel with a five-bar battery and a green, amber and red signal light, two leads to what is behind it |
| Power Panel | POWER: flat coral breaker panel with two columns of breakers, a green or red light on each, a main switch, two conduits on top |
| Six disk tiers | Black-faced cartridges with a lit capacity and colour band |

The lettering uses Rajdhani and Share Tech Mono (SIL Open Font License, in `Tools/Art/fonts`). On the
blocks only the finished letter shapes ship. The monitor's screen writes with Rajdhani in the game, so that font is in
the bundle and its licence is beside it in `Mod/Resources`.

## Reproduction and compatibility

On the conduit branch, main device housings (both controllers, interface,
terminal and cabinet) fit the exact 1x1x1 voxel envelope. Controls are recessed,
and receiving pads are centered on all six faces. Conduit arm ends meet +/-0.5
planes; the relay keeps its smaller silhouette. All root colliders use one
centered voxel, independent of decorative mesh bounds. Blender checks the model
envelope and Unity rejects missing, offset or non-flush connection faces.

The Drone Dock has pads on five faces: its top is the landing deck, 0.1 m below
the voxel's top, with only the corner lamps reaching the full height. The drone
is a separate, collider-free prefab (`PARTS` in `rsc_art.py`). Its blades are named
`rotor_blade` so the mod can spin them, and each turns about its own middle (`pivot`).

The Beacon-Pad joins no conduits and does not fill its voxel. Its colliders follow the parts `case_base` and
`case_lid`, so a player can step on it. The drone stands at `DroneStand`, which the Unity builder places in the
middle of `landing_ring`: slightly forward, so the rear rotor stays clear of the lid.

The Storage Monitor is a panel at the back of its voxel, so panels side by side join into one wall. Its picture is not
part of the model: the Unity builder adds `Screen` over the glass, with the font and the shader from
`Tools/Unity/RscBundle/Assets/Shaders`, and drops the parts named `sample`, which only the icon needs.

The Power Alerter also stays at the back of its voxel. The game lights `lamp_good`, `lamp_low`, `lamp_out` and `level1` to `level5`
by name, each in front of a dark twin; the Unity builder fails if one is missing.

`Tools/Art/rsc_art.py` owns render/export, `rsc_server.py` geometry and `rsc_surfaces.py` surfaces and baking.
A piece's `"part"` names the mesh that it is merged into. The game finds `conduit_arm*`, `conduit_cap*`,
`rotor_blade*`, `case_base`, `case_lid` and `landing_ring` by name, so keep those names.
Use the normal Blender/Unity workflow in [DEVELOPMENT.md](../DEVELOPMENT.md).
All eleven blocks, the dock's drone and six cartridge meshes export as FBX, previews and inventory
icons. The Unity bundle deploys the ten placeable block models and the drone; held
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
