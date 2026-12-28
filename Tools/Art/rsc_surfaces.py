"""Painted surfaces for the RSC models, and the step that bakes them into game textures.

A surface is a Blender material with colour drift, smudged gloss, worn edges and dirt in the corners. The game cannot
run those, so `bake` paints them into two images per model and merges each model's many pieces into a few meshes.
Lights stay plain `rsc_glow_<hex>_<strength>` materials, which keeps lettering and lamps sharp at any distance.
"""
import contextlib
import os

import bpy
import numpy
from mathutils import Matrix, Vector

GLOW = "rsc_glow_"
TEXTURED = "rsc_tex_"
LIT = "_glow"  # ends the names of the meshes that hold a part's lights
_made = {}


def _linear(hex_color: str) -> tuple:
    """'4A90E2' -> linear RGB."""
    channels = (int(hex_color[i:i + 2], 16) / 255.0 for i in (0, 2, 4))
    return tuple(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in channels)


class _Graph:
    """Short names for building one material's nodes."""

    def __init__(self, name: str):
        self.material = bpy.data.materials.new(name)
        self.material.use_nodes = True
        self.nodes, self.links = self.material.node_tree.nodes, self.material.node_tree.links
        self.shader = self.nodes["Principled BSDF"]

    def put(self, value, socket) -> None:
        """Feed a socket from another node or with a constant."""
        if isinstance(value, bpy.types.NodeSocket):
            self.links.new(value, socket)
        else:
            socket.default_value = (*value, 1.0) if isinstance(value, tuple) else value

    def math(self, operation: str, a, b):
        node = self.nodes.new("ShaderNodeMath")
        node.operation, node.use_clamp = operation, True
        self.put(a, node.inputs[0])
        self.put(b, node.inputs[1])
        return node.outputs[0]

    def mix(self, factor, a, b):
        node = self.nodes.new("ShaderNodeMix")
        node.data_type = "RGBA"
        for socket, value in ((0, factor), (6, a), (7, b)):
            self.put(value, node.inputs[socket])
        return node.outputs[2]

    def noise(self, scale: float, detail: float):
        node = self.nodes.new("ShaderNodeTexNoise")
        for key, value in (("Scale", scale), ("Detail", detail), ("Roughness", 0.62)):
            node.inputs[key].default_value = value
        self.links.new(self.nodes.new("ShaderNodeTexCoord").outputs["Object"], node.inputs["Vector"])
        return node.outputs[0]


def surface(color: str, metallic: float = 0.0, roughness: float = 0.5, wear: float = 0.0, dirt: float = 0.15,
            bare: str = "9A9EA2"):
    """A painted or bare surface.

    Args:
        color: base colour, hex.
        wear: 0-1, how much paint is rubbed off the edges, showing `bare`.
        dirt: 0-1, how much grime collects where parts meet.
    Returns: the Blender material (one per set of arguments).
    """
    key = (color, metallic, roughness, wear, dirt, bare)
    if key in _made:
        return _made[key]
    g = _Graph("rsc_paint_%s" % color)
    base = _linear(color)
    smudge = g.noise(5, 8)
    paint = g.mix(g.noise(2.4, 6), tuple(c * 0.86 for c in base), tuple(min(1.0, c * 1.1 + 0.004) for c in base))
    rough = g.math("ADD", roughness - 0.07, g.math("MULTIPLY", smudge, 0.16))
    metal = metallic
    if wear:
        rounded, geometry = g.nodes.new("ShaderNodeBevel"), g.nodes.new("ShaderNodeNewGeometry")
        rounded.samples, rounded.inputs["Radius"].default_value = 8, 0.02
        dot = g.nodes.new("ShaderNodeVectorMath")
        dot.operation = "DOT_PRODUCT"
        g.links.new(rounded.outputs[0], dot.inputs[0])
        g.links.new(geometry.outputs["Normal"], dot.inputs[1])
        edge = g.math("MULTIPLY", g.math("SUBTRACT", 1.0, dot.outputs["Value"]), 22.0)
        chips = g.math("MULTIPLY", g.math("SUBTRACT", g.noise(22, 10), 0.60 - wear * 0.17), 16.0)
        worn = g.math("MULTIPLY", edge, chips)
        paint = g.mix(worn, paint, _linear(bare))
        metal = g.math("ADD", metallic, g.math("MULTIPLY", worn, 0.8))
    if dirt:
        corners = g.nodes.new("ShaderNodeAmbientOcclusion")
        corners.samples, corners.inputs["Distance"].default_value = 8, 0.07
        grime = g.math("MULTIPLY", g.math("SUBTRACT", 1.0, corners.outputs["AO"]), g.math("MULTIPLY", smudge, dirt * 2.6))
        paint = g.mix(grime, paint, _linear("2A241C"))
        rough = g.math("ADD", rough, g.math("MULTIPLY", grime, 0.4))
    for name, value in (("Base Color", paint), ("Roughness", rough), ("Metallic", metal)):
        g.put(value, g.shader.inputs[name])
    _made[key] = g.material
    return g.material


def glow(color: str, strength: float):
    """A light. The Unity builder reads colour and strength from the material's name.

    In the renders it is dimmer than its name says: they have no bloom, and a light that is too strong for a picture
    changes colour (orange turns yellow).
    """
    name = "%s%s_%g" % (GLOW, color, strength)
    if name not in _made:
        g = _Graph(name)
        light = _linear(color)
        for key, value in (("Base Color", tuple(c * 0.05 for c in light)), ("Roughness", 0.5), ("Emission Color", light),
                           ("Emission Strength", min(0.92, strength))):
            g.put(value, g.shader.inputs[key])
        _made[name] = g.material
    return _made[name]


def _merge(root) -> list:
    """Replace a model's pieces with one mesh per part, and one more for that part's lights.

    A piece belongs to the part named by its "part" property, else to "body". Parts of pieces with "pivot" set turn
    about their own middle; the rest share the model's origin.
    """
    graph = bpy.context.evaluated_depsgraph_get()
    groups, turning = {}, {}
    pieces = [o for o in root.children_recursive if o.type == "MESH"]
    for piece in pieces:
        mesh = bpy.data.meshes.new_from_object(piece.evaluated_get(graph), preserve_all_data_layers=True, depsgraph=graph)
        mesh.transform(piece.matrix_world)
        lit = piece.material_slots[0].material.name.startswith(GLOW)
        name = piece.get("part", "body") + (LIT if lit else "")
        copy = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(copy)
        groups.setdefault(name, []).append(copy)
        turning[name] = piece.get("pivot", False)
    for piece in pieces:
        bpy.data.objects.remove(piece)
    merged = []
    for name, objects in groups.items():
        _select(objects)
        if len(objects) > 1:
            bpy.ops.object.join()
        whole = bpy.context.view_layer.objects.active
        whole.name, whole.parent = name, root
        if turning[name]:  # the game spins this part about its own middle
            corners = [Vector(c) for c in whole.bound_box]
            middle = (min(corners, key=sum) + max(corners, key=sum)) / 2
            whole.data.transform(Matrix.Translation(-middle))
            whole.location = middle
        merged.append(whole)
    return merged


def _select(objects: list) -> None:
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]


def _unwrap(objects: list) -> None:
    """One UV layout for all parts. Players look at the front, so it gets more of the image."""
    for o in objects:
        while o.data.uv_layers:
            o.data.uv_layers.remove(o.data.uv_layers[0])
        o.data.uv_layers.new(name="UVMap")
    _select(objects)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.0, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    for o in objects:
        uv = o.data.uv_layers[0].data
        for face in o.data.polygons:
            if face.normal.y < -0.7:
                for i in face.loop_indices:
                    uv[i].uv = uv[i].uv * 1.7
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, scale=True, shape_method="AABB", margin_method="FRACTION", margin=0.003)
    bpy.ops.object.mode_set(mode="OBJECT")


def _bake_channel(objects: list, channel: str, size: int, color: bool):
    """Paint one shader input into an image by showing it as light, which needs no lamps and no samples to settle."""
    image = bpy.data.images.new("bake_" + channel, size, size)
    image.colorspace_settings.name = "sRGB" if color else "Non-Color"
    undo = []
    for m in {slot.material for o in objects for slot in o.material_slots}:
        nodes, links = m.node_tree.nodes, m.node_tree.links
        target, light = nodes.new("ShaderNodeTexImage"), nodes.new("ShaderNodeEmission")
        target.image = image
        nodes.active = target
        source = nodes["Principled BSDF"].inputs[channel]
        if source.is_linked:
            links.new(source.links[0].from_socket, light.inputs[0])
        else:
            v = source.default_value
            light.inputs[0].default_value = tuple(v) if hasattr(v, "__len__") else (v, v, v, 1.0)
        output = next(n for n in nodes if n.type == "OUTPUT_MATERIAL")
        links.new(light.outputs[0], output.inputs[0])
        undo.append((m, target, light, output))
    _select(objects)
    bpy.ops.object.bake(type="EMIT", margin=6, margin_type="EXTEND", use_clear=True)
    for m, target, light, output in undo:
        m.node_tree.links.new(m.node_tree.nodes["Principled BSDF"].outputs[0], output.inputs[0])
        m.node_tree.nodes.remove(target)
        m.node_tree.nodes.remove(light)
    return image


def _use_gpu() -> None:
    preferences = bpy.context.preferences.addons["cycles"].preferences
    for kind in ("OPTIX", "CUDA", "HIP", "METAL"):
        try:
            preferences.compute_device_type = kind
        except TypeError:
            continue
        preferences.get_devices()
        found = [d for d in preferences.devices if d.type == kind]
        if found:
            for d in preferences.devices:
                d.use = d.type == kind
            bpy.context.scene.cycles.device = "GPU"
            return


@contextlib.contextmanager
def textures_unlinked():
    """Hide image links from the FBX exporter, which writes this computer's folder names into the public files.

    Unity does not need them: it finds a model's images by name.
    """
    cut = []
    for m in bpy.data.materials:
        if m.name.startswith(TEXTURED):
            socket = m.node_tree.nodes["Principled BSDF"].inputs["Base Color"]
            cut.append((m.node_tree.links, socket.links[0].from_socket, socket))
            m.node_tree.links.remove(socket.links[0])
    try:
        yield
    finally:
        for links, source, socket in cut:
            links.new(source, socket)


def bake(root, folder: str, size: int) -> list:
    """Merge a finished model and paint its surfaces into `<name>_color.png` and `<name>_metal.png`.

    The second image holds metallic in red and smoothness in alpha, as Unity's Standard shader wants. Everything else
    must be hidden from rendering, or its shadow ends up in the corners' dirt.

    Returns: the model's new objects.
    """
    scene = bpy.context.scene
    engine, samples = scene.render.engine, scene.cycles.samples
    scene.render.engine, scene.cycles.samples = "CYCLES", 16
    _use_gpu()
    objects = _merge(root)
    # Told apart by material: Blender numbers the names that several models share ("body_glow.001").
    painted = [o for o in objects if not o.data.materials[0].name.startswith(GLOW)]
    _unwrap(painted)
    color = _bake_channel(painted, "Base Color", size, True)
    metal, rough = (_bake_channel(painted, c, size, False) for c in ("Metallic", "Roughness"))
    pixels, gloss = (numpy.empty(size * size * 4, dtype=numpy.float32) for _ in range(2))
    metal.pixels.foreach_get(pixels)
    rough.pixels.foreach_get(gloss)
    pixels[3::4] = 1.0 - gloss[0::4]
    metal.alpha_mode = "CHANNEL_PACKED"
    metal.pixels.foreach_set(pixels)
    metal.update()
    os.makedirs(folder, exist_ok=True)
    g = _Graph(TEXTURED + root.name)
    for image, suffix in ((color, "color"), (metal, "metal")):
        file = "%s_%s.png" % (root.name, suffix)
        image.filepath_raw, image.file_format = os.path.join(folder, file), "PNG"
        image.save()
        image.name = file
        node = g.nodes.new("ShaderNodeTexImage")
        node.image = image
        if suffix == "color":
            g.links.new(node.outputs[0], g.shader.inputs["Base Color"])
        else:
            split = g.nodes.new("ShaderNodeSeparateColor")
            g.links.new(node.outputs[0], split.inputs[0])
            g.links.new(split.outputs[0], g.shader.inputs["Metallic"])
            g.links.new(g.math("SUBTRACT", 1.0, node.outputs[1]), g.shader.inputs["Roughness"])
    bpy.data.images.remove(rough)
    for o in painted:
        o.data.materials.clear()
        o.data.materials.append(g.material)
        for face in o.data.polygons:
            face.material_index = 0
    scene.render.engine, scene.cycles.samples = engine, samples
    return objects
