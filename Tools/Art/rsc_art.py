"""Builds the RSC block and disk models in Blender and renders their icons.

Run headless from the repo root (Blender 4.2+ / 5.x):

    blender -b --factory-startup -P Tools/Art/rsc_art.py -- <repo root> [--lineup-only]

Outputs:
    Mod/UIAtlases/ItemIconAtlas/<name>.png   160x160 inventory icons (shipped)
    Art/Renders/<name>.png                   512x512 previews
    Art/Renders/lineup.png                   every model side by side
    Art/Models/<name>.fbx                    meshes for the Unity bundle
    Art/rsc_models.blend                     the whole scene

Export/render helpers live here; salvaged-equipment geometry lives in
rsc_salvage.py. Re-running regenerates everything. Blocks fit 1 x 1 x 1 m,
centred on x/y, standing on z = 0, front facing -Y (the game's convention
for a block's front once imported into Unity is set up there).
"""

import math
import os
import sys

import bpy
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ROOT = os.path.abspath(ARGS[0]) if ARGS else os.getcwd()
LINEUP_ONLY = "--lineup-only" in ARGS
# "--only a,b" re-renders and exports just these models, so a change to one does not rewrite every binary file.
ONLY = set(ARGS[ARGS.index("--only") + 1].split(",")) if "--only" in ARGS else None

ICON_DIR = os.path.join(ROOT, "Mod", "UIAtlases", "ItemIconAtlas")
RENDER_DIR = os.path.join(ROOT, "Art", "Renders")
MODEL_DIR = os.path.join(ROOT, "Art", "Models")
TEXTURE_DIR = os.path.join(ROOT, "Art", "Textures")
BLEND_PATH = os.path.join(ROOT, "Art", "rsc_models.blend")


# ---------------------------------------------------------------- helpers

def srgb(hex_color):
    """'4A90E2' -> linear RGB tuple."""
    out = []
    for i in (0, 2, 4):
        c = int(hex_color[i:i + 2], 16) / 255.0
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return tuple(out)


MATERIALS = {}


def material(name, color, metallic=0.7, roughness=0.38, emission=None, strength=0.0):
    if name in MATERIALS:
        return MATERIALS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if emission is not None:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = strength
    MATERIALS[name] = m
    return m


def link(obj, parent):
    obj.parent = parent
    return obj


def bevel(obj, width, segments=3):
    if width > 0:
        mod = obj.modifiers.new("bevel", "BEVEL")
        mod.width = width
        mod.segments = segments
        mod.limit_method = "ANGLE"
    return obj


def box(parent, name, size, loc, mat, bevel_width=0.015, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    bevel(o, bevel_width)
    o.data.materials.append(mat)
    for poly in o.data.polygons:
        poly.use_smooth = True
    return link(o, parent)


def cylinder(parent, name, radius, depth, loc, mat, rot=(0, 0, 0), verts=40, bevel_width=0.006):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    bevel(o, bevel_width, 2)
    o.data.materials.append(mat)
    return link(o, parent)


def torus(parent, name, major, minor, loc, mat, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor, location=loc, rotation=rot,
                                     major_segments=48, minor_segments=12)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(mat)
    return link(o, parent)


def text(parent, name, body, size, loc, mat, rot=(math.radians(90), 0, 0), extrude=0.004):
    bpy.ops.object.text_add(location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.data.body = body
    o.data.size = size
    o.data.extrude = extrude
    o.data.align_x = "CENTER"
    o.data.align_y = "CENTER"
    o.data.materials.append(mat)
    return link(o, parent)


def root(name):
    bpy.ops.object.empty_add(type="PLAIN_AXES", location=(0, 0, 0))
    e = bpy.context.active_object
    e.name = name
    return e


# ---------------------------------------------------------------- models
# Keep helpers/export in this module; salvage geometry is shared by all assets.
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rsc_salvage as salvage
import rsc_server as server
import rsc_surfaces as surfaces
salvage.configure(globals())


DISK_TIERS = [
    ("rscDisk1k", "1K", "B0B0B0"),
    ("rscDisk10k", "10K", "60C060"),
    ("rscDisk100k", "100K", "5090E0"),
    ("rscDisk250k", "250K", "A060E0"),
    ("rscDisk500k", "500K", "E0A040"),
    ("rscDisk1m", "1M", "E05050"),
]


BLOCKS = [
    ("rscControllerSimple", lambda n: salvage.controller(n, "4AB0E2", advanced=False)),
    ("rscControllerAdvanced", lambda n: server.controller(n, "4C78FF", advanced=True)),
    ("rscHub", lambda n: salvage.relay(n, "40C0C0")),
    ("rscInterface", lambda n: salvage.interface(n, "E0A040")),
    ("rscTerminal", lambda n: salvage.terminal(n, "60D060")),
    ("rscDriveCabinet", lambda n: salvage.drive_cabinet(n, "C060C0")),
    ("rscConduit", lambda n: salvage.conduit(n, "587B8B")),
    ("rscDroneDock", lambda n: salvage.drone_dock(n, "50F080")),
    ("rscBeaconPad", lambda n: salvage.beacon_pad(n, "50F080")),
]
# Blocks that join no conduit, or show their own arms, and so need not fill their voxel.
COMPACT = {"rscHub", "rscBeaconPad"}

# Models in the server-room look: their surfaces are baked into textures of this size.
TEXTURE_SIZE = {"rscControllerAdvanced": 1024}

# Models that are not blocks: exported for the bundle, without an icon of their own.
PARTS = [
    ("rscDockDrone", lambda n: salvage.dock_drone(n, "F04040")),
]
# Shown standing on the block in its icon and previews: block -> (part, height).
RIDERS = {"rscDroneDock": ("rscDockDrone", salvage.DOCK_DECK)}


# ---------------------------------------------------------------- scene

def setup_scene(size):
    scene = bpy.context.scene
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines else "BLENDER_EEVEE"
    scene.render.resolution_x = size[0]
    scene.render.resolution_y = size[1]
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    try:
        scene.eevee.taa_render_samples = 64
    except AttributeError:
        pass

    world = bpy.data.worlds.new("rsc_world")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.32, 0.34, 0.38, 1.0)
    bg.inputs["Strength"].default_value = 0.9
    scene.world = world

    def light(name, kind, loc, energy, size=2.0, color=(1, 1, 1)):
        data = bpy.data.lights.new(name, kind)
        data.energy = energy
        data.color = color
        if kind == "AREA":
            data.size = size
        obj = bpy.data.objects.new(name, data)
        obj.location = loc
        direction = Vector((0, 0, 0.45)) - Vector(loc)
        obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(obj)

    light("key", "AREA", (2.5, -3.0, 4.0), 900, 3.0, (1.0, 0.97, 0.92))
    light("fill", "AREA", (-3.5, -2.0, 2.0), 350, 4.0, (0.85, 0.9, 1.0))
    light("rim", "AREA", (1.0, 3.5, 3.0), 500, 2.5, (0.8, 0.88, 1.0))

    cam_data = bpy.data.cameras.new("cam")
    cam_data.type = "ORTHO"
    cam = bpy.data.objects.new("cam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    return cam


# The vanilla icons look at blocks from the front-right and a little above.
VIEW_DIR = Vector((1.0, -1.25, 0.95)).normalized()


def hierarchy(obj):
    out = [obj]
    for c in obj.children:
        out.extend(hierarchy(c))
    return out


def world_points(objs):
    pts = []
    depsgraph = bpy.context.evaluated_depsgraph_get()
    for o in objs:
        if o.type not in {"MESH", "FONT"}:
            continue
        ev = o.evaluated_get(depsgraph)
        for corner in ev.bound_box:
            pts.append(ev.matrix_world @ Vector(corner))
    return pts


def frame_camera(cam, objs, margin=1.1, aspect=1.0):
    pts = world_points(objs)
    center = sum(pts, Vector()) / len(pts)
    rot = VIEW_DIR.to_track_quat("Z", "Y")  # camera looks down -Z, so +Z points back at the viewer
    cam.rotation_euler = rot.to_euler()
    inv = rot.to_matrix().inverted()
    local = [inv @ (p - center) for p in pts]
    xs = [p.x for p in local]
    ys = [p.y for p in local]
    mid = Vector(((max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2, 0))
    width = max(xs) - min(xs)
    height = max(ys) - min(ys)
    cam.data.ortho_scale = max(width, height * aspect) * margin
    cam.location = center + rot.to_matrix() @ mid + VIEW_DIR * 10
    cam.data.clip_end = 40


def render(path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def show_only(visible_roots, all_roots):
    for r in all_roots:
        hide = r not in visible_roots
        for o in hierarchy(r):
            o.hide_render = hide


def export_fbx(r):
    os.makedirs(MODEL_DIR, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in hierarchy(r):
        o.select_set(True)
    bpy.context.view_layer.objects.active = r
    with surfaces.textures_unlinked():
        bpy.ops.export_scene.fbx(filepath=os.path.join(MODEL_DIR, r.name + ".fbx"), use_selection=True,
                                 apply_unit_scale=True, use_mesh_modifiers=True, object_types={"EMPTY", "MESH"},
                                 bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL")


def validate_models(roots):
    """Fail before replacing exports if block bounds or mesh geometry regress."""
    depsgraph = bpy.context.evaluated_depsgraph_get()
    bpy.context.view_layer.update()
    for r in roots:
        points = world_points(hierarchy(r))
        lo = Vector(tuple(min(p[i] for p in points) for i in range(3)))
        hi = Vector(tuple(max(p[i] for p in points) for i in range(3)))
        if r.name in {name for name, _ in BLOCKS}:
            assert lo.x >= -0.500001 and hi.x <= 0.500001, (r.name, 'X bounds', lo, hi)
            assert lo.y >= -0.500001 and hi.y <= 0.500001, (r.name, 'Y bounds', lo, hi)
            assert lo.z >= -0.001 and hi.z <= 1.001, (r.name, 'Z bounds', lo, hi)
            if r.name not in COMPACT:
                assert (lo - Vector((-0.5, -0.5, 0))).length < 0.00001, (r.name, 'voxel minimum', lo)
                assert (hi - Vector((0.5, 0.5, 1))).length < 0.00001, (r.name, 'voxel maximum', hi)
        triangles = 0
        for o in hierarchy(r):
            if o.type != 'MESH':
                continue
            ev = o.evaluated_get(depsgraph)
            mesh = ev.to_mesh()
            mesh.calc_loop_triangles()
            triangles += len(mesh.loop_triangles)
            ev.to_mesh_clear()
        print('[rsc_art] checked %s: %d triangles, bounds %s to %s' % (r.name, triangles, lo, hi))


def render_images(r, others, cam):
    """Write one model's shipped icon and its larger preview."""
    show_only([r], others)
    frame_camera(cam, hierarchy(r), margin=1.06)
    for folder, size in ((ICON_DIR, 160), (RENDER_DIR, 512)):
        bpy.context.scene.render.resolution_x = size
        bpy.context.scene.render.resolution_y = size
        render(os.path.join(folder, r.name + ".png"))


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cam = setup_scene((160, 160))

    roots = []
    for name, build in BLOCKS:
        roots.append(build(name))
    for name, label, accent in DISK_TIERS:
        roots.append(salvage.disk(name, label, accent))
    parts = {name: build(name) for name, build in PARTS}
    everything = roots + list(parts.values())
    unknown = (ONLY or set()) - {r.name for r in everything}
    assert not unknown, ("--only names no such model", unknown)

    # Fonts become meshes so they export and bound correctly.
    for r in everything:
        for o in hierarchy(r):
            if o.type == "FONT":
                bpy.ops.object.select_all(action="DESELECT")
                o.select_set(True)
                bpy.context.view_layer.objects.active = o
                bpy.ops.object.convert(target="MESH")

    validate_models(everything)
    if not LINEUP_ONLY:
        for r in everything:
            if ONLY is None or r.name in ONLY:
                if r.name in TEXTURE_SIZE:
                    show_only([r], everything)
                    surfaces.bake(r, TEXTURE_DIR, TEXTURE_SIZE[r.name])
                export_fbx(r)
    for block, (part, height) in RIDERS.items():  # after the exports, which need every model at the origin
        parts[part].parent = next(r for r in roots if r.name == block)
        parts[part].location = (0, 0, height)
    bpy.context.view_layer.update()
    if not LINEUP_ONLY:
        for r in roots:
            if ONLY is None or r.name in ONLY:
                render_images(r, roots, cam)

    # Lineup: blocks in a row, disks in front, on a dark backdrop.
    for i, r in enumerate(roots[:len(BLOCKS)]):
        r.location = ((i - (len(BLOCKS) - 1) / 2) * 1.35, 0, 0)
    for i, r in enumerate(roots[len(BLOCKS):]):
        r.location = ((i - 2.5) * 1.35, -1.6, 0)
    bpy.context.view_layer.update()
    show_only(roots, roots)
    scene = bpy.context.scene
    scene.render.film_transparent = False
    scene.world.node_tree.nodes.get("Background").inputs["Color"].default_value = (0.05, 0.055, 0.065, 1)
    scene.render.resolution_x = 1920
    scene.render.resolution_y = 1080
    frame_camera(cam, [o for r in roots for o in hierarchy(r)], margin=1.04, aspect=1920 / 1080)
    render(os.path.join(RENDER_DIR, "lineup.png"))
    # Exports above use origin-centred roots; save an inspectable lineup scene.
    os.makedirs(os.path.dirname(BLEND_PATH), exist_ok=True)
    for image in bpy.data.images:
        if image.filepath_raw.startswith(TEXTURE_DIR):
            image.filepath_raw = "//Textures/" + os.path.basename(image.filepath_raw)
    # The saved file is public: keep this computer's folder names out of it. A shorter path leaves the tail of the
    # old one in Blender's fixed-size field, so fill the field first.
    for path in ("/" + "x" * 1000, "//"):
        scene.render.filepath = path
        for screen in bpy.data.screens:
            for space in (sp for area in screen.areas for sp in area.spaces if sp.type == "FILE_BROWSER"):
                if space.params:
                    space.params.directory = path.encode()
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print("[rsc_art] done")


main()
