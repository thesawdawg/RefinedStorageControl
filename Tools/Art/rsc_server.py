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


def tube(parent, name, points, radius, mat):
    """A smooth cable through the given points."""
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions, curve.resolution_u, curve.bevel_depth, curve.bevel_resolution = "3D", 6, radius, 2
    line = curve.splines.new("BEZIER")
    line.bezier_points.add(len(points) - 1)
    for knot, point in zip(line.bezier_points, points):
        knot.co, knot.handle_left_type, knot.handle_right_type = point, "AUTO", "AUTO"
    curve.materials.append(mat)
    o = bpy.data.objects.new(name, curve)
    bpy.context.scene.collection.objects.link(o)
    o.parent = parent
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
        icon: "core", "core2", "bars", "swap", "prompt" or "helipad".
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
    elif icon == "helipad":
        for x in (-0.027, 0.027):
            box(r, "symbol", (0.019, 0.004, 0.096), (x, y, 0.5), ink, part=part)
        box(r, "symbol", (0.04, 0.004, 0.019), (0, y, 0.5), ink, part=part)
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


def interface(name: str, color: str):
    r = root(name)
    shell(r, "INTERFACE", color)
    badge(r, color, "swap")
    spots = [(-0.27, 0.71), (0, 0.745), (0.27, 0.71), (-0.27, 0.28), (0, 0.24), (0.27, 0.28)]
    for i, (x, z) in enumerate(spots):
        cylinder(r, "collar", 0.074, 0.022, (x, FACE - 0.005, z), steel(), TO_FRONT, 32, 0.005)
        cylinder(r, "jack", 0.054, 0.024, (x, FACE - 0.0065, z), black(), TO_FRONT, 28)
        cylinder(r, "contact", 0.02, 0.026, (x, FACE - 0.0065, z), brass(), TO_FRONT, 14)
        lamp(r, x + (0.1 if x <= 0 else -0.1), z + (0.055 if z > 0.5 else -0.055), color, 0.01, lit=i != 4)
    lead = surface(color, 0, 0.45)
    for x, z in (spots[0], spots[3]):  # one neat patch lead
        cylinder(r, "plug", 0.042, 0.03, (x, -0.482, z), lead, TO_FRONT, 24, 0.005)
    tube(r, "lead", [(-0.27, -0.483, 0.71), (-0.37, -0.483, 0.495), (-0.27, -0.483, 0.28)], 0.015, lead)
    vents(r, 0.33, 0.5, 0.12, 5)
    return r


def terminal(name: str, color: str):
    r = root(name)
    shell(r, "TERMINAL", color)
    badge(r, color, "prompt")
    mono, y = "ShareTechMono-Regular.ttf", FACE - 0.0178
    box(r, "bezel", (0.8, 0.028, 0.232), (0, FACE - 0.001, 0.734), shade(), 0.008)
    box(r, "screen", (0.76, 0.028, 0.196), (0, FACE - 0.003, 0.734), surface("07140C", 0, 0.1, 0, 0), 0.006)
    word(r, "STORAGE 82%", 0.043, (-0.355, y, 0.806), glow(color, 1.8), font=mono, align="LEFT")
    for i, (label, wide) in enumerate((("WOOD", 0.3), ("STEEL", 0.22), ("AMMO", 0.26), ("FOOD", 0.12))):
        z = 0.768 - i * 0.034
        word(r, label, 0.031, (-0.355, y, z), glow(color, 1.4), font=mono, align="LEFT")
        box(r, "level", (wide, 0.0012, 0.016), (-0.22 + wide / 2, y, z), glow(color, 1.1))
    for i in range(3):
        for j in range(3):
            box(r, "slot", (0.042, 0.0012, 0.042), (0.215 + i * 0.054, y, 0.68 + j * 0.054),
                glow(color, 1.1 if (i * j + i) % 3 != 1 else 0.2))
    box(r, "tray", (0.76, 0.014, 0.25), (0, FACE - 0.002, 0.225), black(), 0.006)
    for row in range(4):
        for column in range(12):
            x, z = (column - 5.5) * 0.0585, 0.137 + row * 0.0585
            if row == 0 and 3 <= column <= 8:
                if column == 3:
                    box(r, "space_bar", (0.342, 0.02, 0.044), (0, FACE - 0.011, z), key(), 0.004)
                continue
            lit = (row, column) in ((3, 0), (1, 11))
            box(r, "key", (0.049, 0.02, 0.044), (x, FACE - 0.011, z), glow(color, 0.8) if lit else key(), 0.004)
    for x in (-0.3, 0.3):
        vents(r, x, 0.5, 0.17, 3)
    return r


def monitor(name: str, color: str):
    """A thin panel at the back of its block, so that it hangs on the wall behind it. Monitors side by side join up.

    The game draws on 'screen'. The picture in 'sample' is only for the icon: the Unity builder leaves it out.
    """
    r = root(name)
    front = 0.4
    box(r, "case", (1, 0.07, 1), (0, 0.465, 0.5), body(), 0.008, part="case", segments=2)
    for z in (0.02, 0.98):
        box(r, "rail", (0.98, 0.036, 0.034), (0, front + 0.018, z), shade(), 0.006)
    for x in (-0.483, 0.483):
        box(r, "rail", (0.032, 0.036, 0.98), (x, front + 0.018, 0.5), shade(), 0.006)
        box(r, "light", (0.007, 0.004, 0.84), (x * 0.985, front - 0.001, 0.53), glow(color, 1.6), 0.001)
    box(r, "chin", (0.94, 0.03, 0.062), (0, front + 0.017, 0.066), body(), 0.004)
    word(r, "MONITOR", 0.05, (0, front + 0.0014, 0.066), lettering(color))
    cylinder(r, "led", 0.008, 0.006, (0.41, front + 0.001, 0.066), glow("58E068", 2.2), TO_FRONT, 12)
    for i in range(3):
        box(r, "button", (0.03, 0.008, 0.016), (-0.42 + i * 0.042, front + 0.001, 0.066), key(), 0.002)
    box(r, "screen", (0.932, 0.02, 0.862), (0, front + 0.024, 0.53), glass(), part="screen")

    y = front + 0.0125
    def sample(wide, tall, x, z, tone, light):
        box(r, "mark", (wide, 0.002, tall), (x, y, z), glow(tone, light), part="sample")
    word(r, "STORAGE", 0.09, (-0.42, y, 0.89), glow("3FC4F0", 1.5), align="LEFT", part="sample")
    word(r, "166,231", 0.19, (-0.42, y, 0.74), glow("EEF5FF", 1.5), align="LEFT", part="sample")
    for z, tone, label, part in ((0.55, "D468E0", "DISKS", 0.55), (0.36, "FFA030", "BOXES", 0.8)):
        word(r, label, 0.075, (-0.42, y, z + 0.055), glow(tone, 1.4), align="LEFT", part="sample")
        sample(0.84, 0.055, 0, z - 0.015, tone, 0.18)
        sample(0.84 * part, 0.055, -0.42 + 0.42 * part, z - 0.0152, tone, 1.2)
    for i in range(9):
        tall = 0.05 + 0.1 * abs(math.sin(i * 1.3 + 0.7))
        sample(0.07, tall, -0.385 + i * 0.096, 0.14 + tall / 2, "58E068", 1.1)
    return r


def power_alerter(name: str, color: str):
    """A small panel at the back of its block, against the generator or battery bank that it watches.

    The game lights one part of the signal light ('lamp_good', 'lamp_low', 'lamp_out') and as many bars of the
    battery ('level1' to 'level5') as there is power left. Behind each is a dark one that always shows.
    """
    r = root(name)
    front, tower = 0.3, 0.4
    box(r, "mount", (0.7, 0.05, 0.7), (0, 0.475, 0.385), shade(), 0.012, segments=2)
    for x in (-0.31, 0.31):
        for z in (0.075, 0.695):
            cylinder(r, "bolt", 0.018, 0.02, (x, 0.446, z), steel(), TO_FRONT, 6)
    box(r, "case", (0.6, 0.15, 0.62), (0, 0.375, 0.385), body(), 0.022, segments=3)
    box(r, "face", (0.53, 0.012, 0.55), (0, front, 0.385), glass(), 0.005)
    y = front - 0.0066
    word(r, "POWER", 0.13, (0.045, y, 0.59), lettering(color))
    bolt = bmesh.new()
    bolt.faces.new([bolt.verts.new((x, 0, z)) for x, z in ((0.012, 0.055), (-0.03, -0.008), (-0.003, -0.008), (-0.014, -0.055),
                                                         (0.03, 0.012), (0.004, 0.012))])
    _piece(r, "symbol", bolt, (-0.2, y - 0.0006, 0.59), (0, 0, 0), glow(color, 1.6), 0, 1, None)

    # A battery on its side: a steel outline with five bars.
    wide, tall, middle = 0.42, 0.2, 0.405
    for z in (-1, 1):
        box(r, "outline", (wide, 0.014, 0.014), (-0.012, y, middle + z * tall / 2), steel(), 0.003)
    for x in (-1, 1):
        box(r, "outline", (0.014, 0.014, tall + 0.014), (-0.012 + x * wide / 2, y, middle), steel(), 0.003)
    box(r, "pole", (0.024, 0.016, 0.085), (-0.012 + wide / 2 + 0.018, y, middle), steel(), 0.003)
    for i in range(5):
        x = -0.012 + (i - 2) * 0.08
        box(r, "bar", (0.066, 0.006, tall - 0.034), (x, y, middle), key())
        box(r, "bar_light", (0.066, 0.006, tall - 0.034), (x, y - 0.0035, middle), glow(color, 1.3), part="level%d" % (i + 1))
    word(r, "ALERTER", 0.062, (-0.012, y, 0.235), lettering(color))
    for i in range(6):
        box(r, "slot", (0.036, 0.006, 0.05), ((i - 2.5) * 0.062, y + 0.0016, 0.158), shade(), 0.002)

    # A signal light like those on factory machines: green, amber, red from below.
    cylinder(r, "foot", 0.064, 0.03, (0, tower, 0.708), steel(), verts=32, bevel=0.006)
    cylinder(r, "stem", 0.03, 0.04, (0, tower, 0.735), black(), verts=20)
    for i, (part, lit, dark) in enumerate((("lamp_good", "3CF060", "16401F"), ("lamp_low", "FFA818", "4A3410"), ("lamp_out", "FF3020", "4A1512"))):
        z = 0.785 + i * 0.07
        cylinder(r, "lens", 0.05, 0.06, (0, tower, z), surface(dark, 0, 0.2, 0, 0), verts=32)
        cylinder(r, "lens_light", 0.0512, 0.056, (0, tower, z), glow(lit, 1.8), verts=32, part=part)
        cylinder(r, "seam", 0.053, 0.012, (0, tower, z - 0.035), black(), verts=32)
    cylinder(r, "cap", 0.053, 0.022, (0, tower, 0.968), black(), verts=32, bevel=0.008)

    # Its two leads go around the case to whatever stands behind it.
    for x, mat in ((-1, surface("8E1F1B", 0, 0.45, 0.1)), (1, black())):
        tube(r, "lead", [(x * 0.29, 0.38, 0.3), (x * 0.36, 0.36, 0.25), (x * 0.395, 0.39, 0.14), (x * 0.37, 0.455, 0.07)], 0.013, mat)
        box(r, "clamp", (0.05, 0.05, 0.036), (x * 0.365, 0.472, 0.065), brass(), 0.006)
        cylinder(r, "gland", 0.022, 0.03, (x * 0.305, 0.38, 0.3), steel(), (0, math.pi / 2, 0), 16, 0.003)
    return r


def power_panel(name: str, color: str):
    """A breaker panel at the back of its block, so that it hangs on the wall behind it.

    Two columns of breakers with a light each, under a large main switch. Three of the breakers are off.
    """
    r = root(name)
    front, middle = 0.33, 0.47
    box(r, "mount", (0.86, 0.04, 0.94), (0, 0.48, middle), shade(), 0.01, segments=2)
    box(r, "case", (0.8, 0.14, 0.88), (0, 0.4, middle), body(), 0.02, segments=3)
    box(r, "face", (0.73, 0.012, 0.81), (0, front, middle), glass(), 0.005)
    for x in (-1, 1):
        box(r, "edge", (0.01, 0.006, 0.74), (x * 0.348, front - 0.007, middle), glow(color, 1.5), 0.002)
        for z in (0.045, 0.895):
            cylinder(r, "bolt", 0.014, 0.014, (x * 0.41, 0.457, z), steel(), TO_FRONT, 6)
    y = front - 0.0066

    bolt = bmesh.new()
    bolt.faces.new([bolt.verts.new((x, 0, z)) for x, z in ((0.014, 0.066), (-0.036, -0.01), (-0.004, -0.01), (-0.017, -0.066),
                                                         (0.036, 0.014), (0.005, 0.014))])
    _piece(r, "symbol", bolt, (-0.275, y - 0.0006, 0.805), (0, 0, 0), glow(color, 1.6), 0, 1, None)
    word(r, "POWER", 0.125, (-0.215, y, 0.828), lettering(color), align="LEFT")
    word(r, "PANEL", 0.062, (-0.212, y, 0.756), lettering(color), align="LEFT")

    # The main switch: a lever in a round plate, up for on.
    cylinder(r, "dial", 0.074, 0.016, (0.235, y - 0.004, 0.795), steel(), TO_FRONT, 40, 0.004)
    ring(r, "dial_light", 0.062, 0.004, (0.235, y - 0.0125, 0.795), glow("58E068", 1.8), TO_FRONT)
    cylinder(r, "hub", 0.03, 0.04, (0.235, y - 0.022, 0.795), black(), TO_FRONT, 24, 0.004)
    box(r, "lever", (0.026, 0.02, 0.085), (0.235, y - 0.046, 0.815), surface("B3261C", 0, 0.4, 0.15), 0.006, segments=2)
    box(r, "divider", (0.66, 0.006, 0.007), (0, y - 0.001, 0.7), steel(), 0.001)

    off = {(0, 3), (1, 1), (1, 4)}
    for column in range(2):
        for row in range(5):
            x, z, lit = (-1, 1)[column] * 0.168, 0.632 - row * 0.104, (column, row) not in off
            box(r, "breaker", (0.3, 0.014, 0.084), (x, y - 0.002, z), shade(), 0.005, segments=2)
            box(r, "slot", (0.106, 0.006, 0.05), (x - 0.072, y - 0.0095, z), black(), 0.002)
            side = 0.021 if lit else -0.021
            box(r, "toggle", (0.05, 0.03, 0.04), (x - 0.072 + side, y - 0.021, z), key(), 0.005, (0, 0, side * 7), segments=2)
            box(r, "state", (0.062, 0.005, 0.02), (x + 0.04, y - 0.0105, z), glow("58E068" if lit else "FF4A32", 2.0 if lit else 1.0), 0.002)
            for line, wide in enumerate((0.05, 0.036)):
                box(r, "label", (wide, 0.003, 0.008), (x + 0.108 - (0.05 - wide) / 2, y - 0.0098, z + 0.011 - line * 0.022), surface("AEB6BF", 0, 0.6, 0, 0))

    for i in range(3):
        box(r, "vent", (0.5, 0.006, 0.01), (0, y + 0.0006, 0.095 + i * 0.022), shade())
    # Cables enter from above, through two conduits.
    for x in (-0.2, 0.2):
        cylinder(r, "conduit", 0.034, 0.075, (x, 0.41, 0.945), steel(), verts=24, bevel=0.003)
        cylinder(r, "nut", 0.046, 0.018, (x, 0.41, 0.918), brass(), verts=6, bevel=0.002)
    return r


def drive_cabinet(name: str, color: str):
    r = root(name)
    shell(r, "DRIVES", color)
    badge(r, color, "bars")
    for side in (-1, 1):
        for row in range(3):
            middle = row == 1
            x, z, wide = side * (0.277 if middle else 0.262), 0.165 + row * 0.253, 0.28 if middle else 0.32
            box(r, "bay", (wide, 0.012, 0.215), (x, FACE - 0.001, z), black(), 0.004)
            box(r, "tray", (wide - 0.026, 0.026, 0.19), (x, FACE - 0.007, z), body(), 0.006)
            box(r, "pull", (0.15, 0.014, 0.024), (x, FACE - 0.026, z - 0.05), steel(), 0.005)
            word(r, str(1 + (2 - row) * 2 + (side > 0)), 0.085, (x - 0.085, FACE - 0.0206, z + 0.032), lettering(color))
            for i in range(3):
                box(r, "activity", (0.026, 0.004, 0.013), (x + 0.02 + i * 0.036, FACE - 0.0205, z + 0.038),
                    glow(color, 2) if i < 2 else key())
    return r


def relay(name: str, color: str):
    r = root(name)
    box(r, "foot", (0.62, 0.62, 0.05), (0, 0, 0.025), shade(), 0.01, segments=2)
    for x in (-0.25, 0.25):
        for y in (-0.25, 0.25):
            cylinder(r, "bolt", 0.02, 0.02, (x, y, 0.055), steel(), verts=6)
    box(r, "case", (0.42, 0.42, 0.32), (0, 0, 0.21), body(), 0.025, segments=3)
    for facing, (x, y) in ((0, (0, -1)), (math.pi / 2, (1, 0)), (math.pi, (0, 1)), (-math.pi / 2, (-1, 0))):
        box(r, "nameplate", (0.34, 0.006, 0.2), (x * 0.211, y * 0.211, 0.215), glass(), 0.002, rot=(0, 0, facing))
        word(r, "RELAY", 0.12, (x * 0.2145, y * 0.2145, 0.25), lettering(color), (math.pi / 2, 0, facing))
        for i in (-1, 0, 1):
            along = i * 0.08
            box(r, "lamp", (0.05, 0.008, 0.016), (x * 0.213 - y * along, y * 0.213 + x * along, 0.155), glow(color, 2), rot=(0, 0, facing))
    for x in (-0.12, 0.12):
        for i in range(4):
            cylinder(r, "rib", 0.066 - 0.007 * i, 0.026, (x, 0, 0.392 + i * 0.041), steel(), verts=28, bevel=0.007)
        cylinder(r, "insulator", 0.036, 0.18, (x, 0, 0.45), black(), verts=20)
        cylinder(r, "stud", 0.02, 0.07, (x, 0, 0.555), brass(), verts=14)
    tube(r, "jumper", [(-0.12, 0, 0.575), (0, 0, 0.625), (0.12, 0, 0.575)], 0.012, glow(color, 0.8))
    return r


# In the order of ConduitGraph's faces.
SIDES = ((1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, 1, 0), (0, -1, 0))


def conduit(name: str, color: str):
    """A joint with six arms and six closing plates; the game shows only those in use (ConduitVisuals)."""
    r = root(name)
    box(r, "joint", (0.24, 0.24, 0.24), (0, 0, 0.5), body(), 0.025, segments=3)
    for axis in ("T", "R", "B"):
        cylinder(r, "eye_rim", 0.05, 0.248, (0, 0, 0.5), steel(), TURN[axis], 28, 0.003)
        cylinder(r, "eye", 0.032, 0.252, (0, 0, 0.5), glow(color, 1.5), TURN[axis], 24)
    for f, side in enumerate(SIDES):
        direction = Vector(side)
        turn = direction.to_track_quat("Z", "Y").to_euler()

        def along(distance):
            return tuple(direction * distance + Vector((0, 0, 0.5)))
        arm = "conduit_arm%d_tray" % f
        cylinder(r, "pipe", 0.055, 0.37, along(0.305), body(), turn, 24, 0, arm)
        for distance in (0.142, 0.29):
            cylinder(r, "clamp", 0.076, 0.03, along(distance), steel(), turn, 28, 0.004, arm)
        ring(r, "light_ring", 0.056, 0.006, along(0.38), glow(color, 1.5), turn, arm, 24, 6)
        cylinder(r, "coupling", 0.092, 0.05, along(0.475), steel(), turn, 36, 0.005, arm)
        cylinder(r, "closing_plate", 0.085, 0.018, along(0.137), steel(), turn, 28, 0.004, "conduit_cap%d" % f)
    return r


DOCK_DECK = 0.9  # height the drone stands at; BlockRscDock.Deck is this minus the block's centre


def drone_dock(name: str, color: str):
    """Helipad on legs over a slim cabinet. The top is the landing deck, so it has no conduit coupling."""
    r = root(name)
    white, yellow = surface("D8D6C8", 0, 0.6, 0, 0.1), surface("D9A520", 0, 0.45, 0.35, 0.2)
    box(r, "case", (0.74, 0.74, 0.76), (0, 0, 0.42), body(), 0.01, segments=2)
    for x in (-1, 1):
        for y in (-1, 1):
            box(r, "leg", (0.06, 0.06, 0.82), (x * 0.45, y * 0.45, 0.41), steel(), 0.004)
            box(r, "foot", (0.1, 0.1, 0.025), (x * 0.45, y * 0.45, 0.0125), steel(), 0.004)
            cylinder(r, "lamp_base", 0.032, 0.03, (x * 0.44, y * 0.44, 0.92), steel(), verts=16)
            # The lamps end exactly on the top of the voxel.
            cylinder(r, "corner_lamp", 0.022, 0.07, (x * 0.44, y * 0.44, 0.965), glow(color, 1.6), verts=16)
    box(r, "deck", (1.0, 1.0, 0.07), (0, 0, 0.855), surface("16191B", 0, 0.7, 0.2, 0.2), 0.004)
    for i in range(10):
        paint, p = black() if i % 2 else yellow, -0.45 + i * 0.1
        for q in (-0.47, 0.47):
            box(r, "hazard", (0.1, 0.06, 0.02), (p, q, 0.9), paint)
            if abs(p) < 0.44:
                box(r, "hazard", (0.06, 0.1, 0.02), (q, p, 0.9), paint)
    ring(r, "pad_circle", 0.33, 0.014, (0, 0, 0.892), white, steps=48)
    for x in (-0.11, 0.11):
        box(r, "pad_h", (0.055, 0.34, 0.012), (x, 0, 0.894), white)
    box(r, "pad_h", (0.165, 0.055, 0.012), (0, 0, 0.894), white)

    front = -0.385
    box(r, "front", (0.66, 0.03, 0.68), (0, front + 0.015, 0.42), glass(), 0.004)
    for x in (-1, 1):
        box(r, "light", (0.012, 0.01, 0.6), (x * 0.312, front - 0.002, 0.42), glow(color, 2), 0.003)
    word(r, "DRONE DOCK", 0.098, (0, front - 0.001, 0.695), lettering(color))
    badge(r, color, "helipad", front)
    box(r, "panel", (0.44, 0.012, 0.13), (0, front - 0.002, 0.2), shade(), 0.004)
    for i, lit in enumerate((color, "FFB03A", color)):
        cylinder(r, "pilot", 0.022, 0.02, ((i - 1) * 0.12, front - 0.01, 0.2), glow(lit, 2), TO_FRONT, 20, 0.004)
    for side in "RLB":
        cylinder(r, "neck", 0.075, 0.13, on(side, 0, 0.5, 0.42), black(), TURN[side], 28)
        socket(r, side)
    socket(r, "D")
    return r


def dock_drone(name: str, color: str):
    """Six-rotor scout carrying a crate, standing on z=0. DockCourier spins the parts named 'rotor_blade'."""
    r = root(name)
    for x in (-0.15, 0.15):
        box(r, "skid", (0.022, 0.36, 0.022), (x, 0, 0.012), steel(), 0.004)
        for y in (-0.09, 0.09):
            box(r, "skid_leg", (0.016, 0.016, 0.1), (x * 0.92, y, 0.06), steel())
    box(r, "cargo_crate", (0.22, 0.28, 0.11), (0, 0, 0.085), shade(), 0.008, segments=2)
    box(r, "cargo_strap", (0.226, 0.03, 0.116), (0, 0, 0.085), surface("D9A520", 0, 0.5), 0.003)
    cylinder(r, "hull", 0.165, 0.08, (0, 0, 0.19), body(), verts=6, bevel=0.012)
    cylinder(r, "dome", 0.07, 0.05, (0, 0, 0.245), glass(), verts=24, bevel=0.015)
    cylinder(r, "strobe", 0.018, 0.03, (0, 0, 0.275), glow(color, 2.2), verts=12)
    box(r, "camera", (0.09, 0.05, 0.06), (0, -0.165, 0.17), black(), 0.006)
    cylinder(r, "camera_lens", 0.02, 0.03, (0, -0.19, 0.17), glow(color, 1.5), TO_FRONT, 16)
    for i in range(6):
        a = (i + 0.5) * math.pi / 3
        x, y = math.cos(a) * 0.32, math.sin(a) * 0.32
        box(r, "arm", (0.32, 0.035, 0.026), (x / 2, y / 2, 0.21), body(), 0.004, rot=(0, 0, a))
        cylinder(r, "motor", 0.03, 0.05, (x, y, 0.225), steel(), verts=16, bevel=0.003)
        for turn in (0.4, 0.4 + math.pi / 2):
            blade = box(r, "blade", (0.218, 0.026, 0.006), (x, y, 0.258), black(), rot=(0, 0, turn), part="rotor_blade%d" % i)
            blade["pivot"] = True
    return r


def beacon_pad(name: str, color: str):
    """Open field case for a called drone: landing deck in the base, controls and aerial in the lid.

    'case_base' and 'case_lid' become the block's colliders, and the drone stands in the middle of 'landing_ring'.
    """
    r = root(name)
    trim, y, lean = surface("E8742A", 0, 0.45, 0.25), -0.05, -0.14
    box(r, "case_base", (0.96, 0.86, 0.1), (0, y, 0.05), body(), 0.02, part="case_base", segments=3)
    box(r, "deck", (0.86, 0.76, 0.02), (0, y, 0.106), surface("1A1E21", 0, 0.6, 0.2, 0.2), 0.004)
    for sx in (-1, 1):
        for sy in (-1, 1):
            box(r, "corner_mark", (0.12, 0.022, 0.008), (sx * 0.35, y + sy * 0.349, 0.118), trim)
            box(r, "corner_mark", (0.022, 0.098, 0.008), (sx * 0.399, y + sy * 0.289, 0.118), trim)
    ring(r, "landing_ring", 0.2, 0.008, (0, y, 0.116), trim, part="landing_ring", steps=40)

    def lid(u, v, out):
        """A point on the leaning lid: across, up and out from its middle."""
        return (u, 0.44 - math.sin(lean) * v - math.cos(lean) * out, 0.33 + math.cos(lean) * v - math.sin(lean) * out)
    flat, facing = (lean, 0, 0), (math.pi / 2 + lean, 0, 0)
    # Leaning back keeps the lid clear of the drone's rear rotor.
    box(r, "case_lid", (0.96, 0.05, 0.5), (0, 0.44, 0.33), body(), 0.02, flat, "case_lid", 3)
    box(r, "lid_panel", (0.86, 0.02, 0.4), lid(0, 0, 0.022), glass(), 0.004, flat)
    word(r, "BEACON-PAD", 0.088, lid(0, 0.135, 0.0325), lettering(color), facing)
    box(r, "bezel", (0.38, 0.012, 0.22), lid(-0.2, -0.06, 0.033), shade(), 0.005, flat)
    box(r, "screen", (0.35, 0.012, 0.19), lid(-0.2, -0.06, 0.0345), surface("07140C", 0, 0.1, 0, 0), 0, flat)
    ring(r, "radar", 0.07, 0.003, lid(-0.28, -0.06, 0.0405), glow(color, 1.4), facing, steps=32, sides=6)
    ring(r, "radar", 0.035, 0.003, lid(-0.28, -0.06, 0.0405), glow(color, 1.4), facing, steps=24, sides=6)
    cylinder(r, "blip", 0.01, 0.004, lid(-0.255, -0.03, 0.0405), glow("FF5A3C", 2), facing, 12)
    for i, wide in enumerate((0.13, 0.09, 0.11)):
        box(r, "readout", (wide, 0.003, 0.016), lid(-0.175 + wide / 2, -0.015 - i * 0.045, 0.0405), glow(color, 1.4), 0, flat)
    for i in range(3):
        cylinder(r, "knob", 0.03, 0.026, lid(0.12 + i * 0.1, -0.02, 0.043), steel(), facing, 24, 0.005)
        cylinder(r, "knob_light", 0.01, 0.028, lid(0.12 + i * 0.1, -0.02, 0.0435), glow(color, 1.5), facing, 12)
    box(r, "call_button", (0.26, 0.02, 0.06), lid(0.22, -0.115, 0.038), glow(color, 0.9), 0.004, flat)
    word(r, "CALL", 0.062, lid(0.22, -0.115, 0.0482), black(), facing)
    cylinder(r, "aerial", 0.008, 0.36, (0.43, 0.475, 0.7), steel(), verts=10)
    cylinder(r, "aerial_tip", 0.018, 0.03, (0.43, 0.475, 0.89), glow("F04040", 2), verts=12)
    for x in (-0.3, 0.3):
        box(r, "latch", (0.09, 0.03, 0.05), (x, -0.485, 0.06), steel(), 0.005)
        box(r, "hinge", (0.12, 0.05, 0.03), (x, 0.4, 0.085), steel(), 0.005)
    box(r, "handle", (0.22, 0.02, 0.03), (0, -0.49, 0.06), trim, 0.005)
    return r


def disk(name: str, label: str, color: str):
    r = root(name)
    box(r, "cartridge", (0.62, 0.11, 0.44), (0, 0, 0.22), body(), 0.018, segments=3)
    box(r, "face", (0.55, 0.012, 0.36), (0, -0.056, 0.23), glass(), 0.005)
    box(r, "capacity_stripe", (0.55, 0.014, 0.075), (0, -0.0565, 0.365), glow(color, 1), 0.003)
    word(r, label, 0.21, (0, -0.0625, 0.21), lettering(color))
    for i in range(9):
        box(r, "contact", (0.03, 0.07, 0.016), ((i - 4) * 0.055, 0, 0.004), brass())
    return r
