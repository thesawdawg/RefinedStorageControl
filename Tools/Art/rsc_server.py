"""Geometry of the RSC models: black server-room equipment with light strips and backlit names.

Each builder returns an empty with its pieces as children, standing on z = 0, front facing -Y. Pieces carry a "part"
name when the game or the Unity builder needs to find them later (see rsc_surfaces._merge).
"""
import math
import os

import bmesh
import bpy
from mathutils import Vector

from rsc_surfaces import glow, surface

FONTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fonts")
TO_FRONT = (math.pi / 2, 0, 0)
FACE = -0.465  # the glass that front controls sit on; nothing may pass -0.5
# How a side is turned, for round pieces that lie on it. L and R are the viewer's right and left when facing the block.
TURN = {"R": (0, math.pi / 2, 0), "L": (0, math.pi / 2, 0), "B": TO_FRONT, "T": (0, 0, 0), "D": (0, 0, 0)}
PORT = {"R": 0, "L": 1, "T": 2, "D": 3, "B": 4}


# ---------------------------------------------------------------- materials

def body():
    return surface("3A4046", 0.55, 0.36, 0.25)


def fin():
    return surface("3A4046", 0.55, 0.36)


def shade():
    return surface("2B3036", 0.5, 0.38, 0.2)


def glass():
    return surface("0A0C0E", 0, 0.12, 0, 0)


def black():
    return surface("08090A", 0, 0.35, 0, 0)


def steel():
    return surface("B9BEC2", 1.0, 0.25, 0, 0.1)


def brass():
    return surface("B8904A", 1.0, 0.3)


def key():
    return surface("23282D", 0, 0.45, 0, 0.1)


def lettering(color: str):
    """Backlit lettering: nearly white so it reads in the dark, with a hint of the block's own colour."""
    tint = [round(0.68 * 255 + 0.32 * int(color[i:i + 2], 16)) for i in (0, 2, 4)]
    return glow("%02X%02X%02X" % tuple(tint), 1.6)


# ---------------------------------------------------------------- pieces

def root(name: str):
    empty = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(empty)
    return empty


def _piece(parent, name, bm, loc, rot, mat, bevel, segments, part):
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(mat)
    mesh.shade_smooth()
    mesh.set_sharp_from_angle(angle=0.6)
    o = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(o)
    o.location, o.rotation_euler, o.parent = loc, rot, parent
    if bevel:
        mod = o.modifiers.new("bevel", "BEVEL")
        mod.width, mod.segments, mod.limit_method, mod.harden_normals = bevel, segments, "ANGLE", True
    if part:
        o["part"] = part
    return o


def box(parent, name, size, loc, mat, bevel=0.0, rot=(0, 0, 0), part=None, segments=1):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    return _piece(parent, name, bm, loc, rot, mat, bevel, segments, part)


def cylinder(parent, name, radius, depth, loc, mat, rot=(0, 0, 0), verts=32, bevel=0.0, part=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=verts, radius1=radius, radius2=radius, depth=depth)
    return _piece(parent, name, bm, loc, rot, mat, bevel, 1, part)


def ring(parent, name, radius, thick, loc, mat, rot=(0, 0, 0), part=None, steps=32, sides=8):
    """A torus lying in its own XY plane."""
    bm = bmesh.new()
    rows = []
    for i in range(steps):
        a = math.tau * i / steps
        rows.append([bm.verts.new((math.cos(a) * (radius + thick * math.cos(b)), math.sin(a) * (radius + thick * math.cos(b)),
                                   thick * math.sin(b))) for b in (math.tau * j / sides for j in range(sides))])
    for i, row in enumerate(rows):
        after = rows[(i + 1) % steps]
        for j in range(sides):
            bm.faces.new((row[j], after[j], after[(j + 1) % sides], row[(j + 1) % sides]))
    o = _piece(parent, name, bm, loc, rot, mat, 0, 1, part)
    o.data.shade_smooth()
    return o


def word(parent, text, size, loc, mat, rot=TO_FRONT, font="Rajdhani-Bold.ttf", align="CENTER", part=None):
    """Raised lettering, facing the front unless turned."""
    curve = bpy.data.curves.new("word", "FONT")
    curve.body, curve.size, curve.extrude, curve.resolution_u = text, size, 0.0006, 2
    curve.align_x, curve.align_y = align, "CENTER"
    curve.font = bpy.data.fonts.load(os.path.join(FONTS, font), check_existing=True)
    curve.materials.append(mat)
    o = bpy.data.objects.new("word", curve)
    bpy.context.scene.collection.objects.link(o)
    o.location, o.rotation_euler, o.parent = loc, rot, parent
    if part:
        o["part"] = part
    return o


def on(side: str, u: float, v: float, out: float) -> tuple:
    """A point on the right, left, back or top side: `u` across, `v` up, `out` from the block's middle."""
    return {"R": (out, u, v), "L": (-out, -u, v), "B": (-u, out, v), "T": (u, 0.5 - v, out + 0.5)}[side]


def plate(r, side, u, v, width, height, out, thick, mat, bevel=0.0):
    size = {"R": (thick, width, height), "L": (thick, width, height), "B": (width, thick, height), "T": (width, height, thick)}
    return box(r, "plate", size[side], on(side, u, v, out - thick / 2), mat, bevel)


# ---------------------------------------------------------------- shared parts of the full-size blocks

def socket(r, side):
    """A round conduit coupling. Its centre pin ends exactly on the block's boundary, which the Unity builder checks."""
    def at(out):
        return (0, 0, 0.5 - out) if side == "D" else on(side, 0, 0.5, out)
    part, turn = "receiver_face%d" % PORT[side], TURN[side]
    cylinder(r, "ring", 0.098, 0.05, at(0.473), steel(), turn, 40, 0.005, part)
    cylinder(r, "hole", 0.07, 0.05, at(0.4745), black(), turn, 32, 0, part)
    ring(r, "lip", 0.05, 0.007, at(0.4915), steel(), turn, part)
    cylinder(r, "pin", 0.02, 0.05, at(0.475), brass(), turn, 16, 0.003, part)


def shell(r, title: str, color: str):
    """The full-size black case: finned sides, a glass front between two light strips, and couplings."""
    box(r, "core", (0.94, 0.94, 0.96), (0, 0.02, 0.5), shade())
    for side, facing in (("R", math.pi / 2), ("L", -math.pi / 2)):
        for i in range(22):
            u = -0.4 + i * 0.8 / 21
            if abs(u) > 0.15:
                plate(r, side, u, 0.41, 0.016, 0.74, 0.49, 0.03, fin(), 0.003)
        plate(r, side, 0, 0.41, 0.27, 0.74, 0.486, 0.03, body(), 0.006)  # a plain panel for the coupling
        plate(r, side, 0, 0.885, 0.84, 0.15, 0.482, 0.02, glass(), 0.004)
        word(r, title, 0.115, on(side, 0, 0.883, 0.4824), lettering(color), (math.pi / 2, 0, facing))
    for side in "TB":
        plate(r, side, 0, 0.5, 0.9, 0.9, 0.49, 0.03, body(), 0.008)
    for x in (-1, 1):
        for y in (-1, 1):
            box(r, "post", (0.05, 0.05, 1), (x * 0.475, y * 0.475, 0.5), body(), 0.008, segments=2)
        box(r, "light", (0.012, 0.01, 0.8), (x * 0.436, -0.4925, 0.5), glow(color, 2), 0.003)
    for z in (0.0225, 0.9775):
        box(r, "bar", (0.92, 0.06, 0.045), (0, -0.468, z), body(), 0.008, segments=2)
    box(r, "glass", (0.92, 0.04, 0.92), (0, FACE + 0.02, 0.5), glass())
    word(r, title, 0.092, (0, FACE - 0.001, 0.884), lettering(color))
    for side in PORT:
        socket(r, side)


def badge(r, color: str, icon: str, reach: float = FACE):
    """The front coupling's cover: a lit disc with a dark symbol for what the block does.

    Args:
        icon: "core", "core2", "bars", "swap" or "prompt".
        reach: y of the surface it stands on.
    """
    part, ink, y = "receiver_face5", black(), -0.498
    cylinder(r, "ring", 0.106, 0.492 + reach + 0.02, (0, (reach + 0.02 - 0.492) / 2, 0.5), steel(), TO_FRONT, 48, 0.005, part)
    cylinder(r, "cap", 0.09, 0.02, (0, -0.4855, 0.5), glow(color, 0.9), TO_FRONT, 40, 0, part)
    if icon == "bars":
        for i in (-1, 0, 1):
            box(r, "symbol", (0.094, 0.004, 0.019), (0, y, 0.5 + i * 0.034), ink, part=part)
    elif icon == "swap":
        for q in (-1, 1):
            box(r, "symbol", (0.068, 0.004, 0.016), (-q * 0.013, y, 0.5 + q * 0.025), ink, part=part)
            bm = bmesh.new()
            bm.faces.new([bm.verts.new((q * a, -0.002, q * b)) for a, b in ((0.018, -0.024), (0.058, 0), (0.018, 0.024))])
            _piece(r, "symbol", bm, (0, y, 0.5 + q * 0.025), (0, 0, 0), ink, 0, 1, part)
    elif icon == "prompt":
        word(r, ">_", 0.12, (0, -0.4994, 0.503), ink, font="ShareTechMono-Regular.ttf", part=part)
    else:
        spokes = 6 if icon == "core2" else 3
        cylinder(r, "symbol", 0.02, 0.004, (0, y, 0.5), ink, TO_FRONT, 20, 0, part)
        for i in range(24):  # a flat circle, drawn as short bars
            a = math.tau * i / 24
            box(r, "symbol", (0.013, 0.004, 0.0135), (math.cos(a) * 0.046, y, 0.5 + math.sin(a) * 0.046), ink, rot=(0, -a, 0), part=part)
        for i in range(spokes):
            a = math.pi / 2 + i * math.tau / spokes
            box(r, "symbol", (0.034, 0.004, 0.015), (math.cos(a) * 0.063, y, 0.5 + math.sin(a) * 0.063), ink, rot=(0, -a, 0), part=part)


# ---------------------------------------------------------------- controls

def gauge(r, x, z, size, color, value):
    """A round dial. `value` is 0-1."""
    def arm(angle, distance, wide, tall, out, mat):
        box(r, "mark", (wide, 0.002, tall), (x + math.cos(angle) * distance, FACE - out, z + math.sin(angle) * distance), mat,
            rot=(0, -angle, 0))
    cylinder(r, "bezel", size, 0.03, (x, FACE - 0.008, z), steel(), TO_FRONT, 40, 0.005)
    cylinder(r, "dial", size * 0.86, 0.03, (x, FACE - 0.0095, z), glass(), TO_FRONT, 40)
    for i in range(11):
        arm(math.radians(210 - i * 24), size * 0.68, size * (0.2 if i % 5 == 0 else 0.12), size * 0.045, 0.025,
            glow(color if i > 7 else "E8F2F6", 1.2))
    arm(math.radians(210 - value * 240), size * 0.3, size * 0.7, size * 0.06, 0.027, glow("FF5A3C", 1.2))
    cylinder(r, "hub", size * 0.11, 0.008, (x, FACE - 0.027, z), steel(), TO_FRONT, 16)


def lamp(r, x, z, color, radius=0.017, lit=True):
    cylinder(r, "socket", radius * 1.45, 0.016, (x, FACE - 0.004, z), steel(), TO_FRONT, 20, 0.003)
    cylinder(r, "lamp", radius, 0.02, (x, FACE - 0.008, z), glow(color, 2.2) if lit else key(), TO_FRONT, 16, 0.004)


def switches(r, z, count, color, gap=0.105):
    box(r, "bay", (gap * count + 0.03, 0.012, 0.17), (0, FACE - 0.002, z), black(), 0.004)
    for i in range(count):
        x = (i - (count - 1) / 2) * gap
        box(r, "switch", (0.066, 0.02, 0.12), (x, FACE - 0.01, z), key(), 0.005)
        box(r, "switch_light", (0.03, 0.024, 0.045), (x, FACE - 0.016, z + (0.022 if i != 1 else -0.022)), glow(color, 1), 0.004)


def vents(r, x, z, width, count):
    for i in range(count):
        box(r, "slot", (width, 0.006, 0.014), (x, FACE - 0.0005, z + (i - (count - 1) / 2) * 0.034), shade())


# ---------------------------------------------------------------- models

def controller(name: str, color: str, advanced: bool):
    r = root(name)
    title = "CONTROL II" if advanced else "CONTROL"
    shell(r, title, color)
    badge(r, color, "core2" if advanced else "core")
    if advanced:
        for x, value, cells in ((-0.27, 0.72, 6), (0.27, 0.55, 5)):
            gauge(r, x, 0.69, 0.108, color, value)
            for i in range(8):
                box(r, "cell", (0.09, 0.012, 0.02), (math.copysign(0.31, x), FACE - 0.005, 0.34 + i * 0.03),
                    glow(color, 1.5) if i < cells else key(), 0.003)
        switches(r, 0.185, 5, color)
    else:
        gauge(r, -0.25, 0.685, 0.11, color, 0.6)
        for i in range(3):
            lamp(r, 0.13 + i * 0.09, 0.75, color, lit=i < 2)
        vents(r, 0.22, 0.65, 0.23, 3)
        switches(r, 0.23, 3, color)
        for x in (-0.31, 0.31):
            vents(r, x, 0.23, 0.13, 5)
    return r
