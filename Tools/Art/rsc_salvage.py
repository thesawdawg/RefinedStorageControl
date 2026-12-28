"""Deterministic salvage-era RSC geometry; invoked by rsc_art.py in Blender.

Wear is low-poly geometry and named flat PBR materials so it survives FBX and
the game's Standard shader without relying on Blender-only procedural nodes.
"""
import math
import random
import bpy


def configure(helpers):
    for key in ('root', 'box', 'cylinder', 'torus', 'text', 'material', 'srgb'):
        globals()[key] = helpers[key]


def paint(hex_color, metallic=0.25, roughness=0.8):
    return material('rsc_worn_%s_%g_%g' % (hex_color, metallic, roughness),
                    srgb(hex_color), metallic, roughness)


def steel():
    return paint('555349', 0.7, 0.76)


def rust():
    return paint('75412D', 0.15, 0.95)


def dark():
    return paint('191D19', 0.15, 0.92)


def paper():
    return paint('C1B48A', 0.0, 0.95)


def lamp(color):
    c = srgb(color)
    return material('rsc_glow_%s_0.65' % color, c, 0, 0.5, c, 0.65)


def bolt(r, x, y, z, side=False):
    cylinder(r, 'rusted_washer', 0.019, 0.008, (x, y, z), rust(),
             rot=(0, math.pi / 2, 0) if side else (math.pi / 2, 0, 0), verts=12)
    cylinder(r, 'hex_bolt', 0.012, 0.014,
             (x + (0.005 if side else 0), y - (0 if side else 0.005), z), steel(),
             rot=(0, math.pi / 2, 0) if side else (math.pi / 2, 0, 0), verts=6,
             bevel_width=0.001)


def cable(r, name, points, color='272B25', radius=0.012):
    curve = bpy.data.curves.new(name, 'CURVE')
    curve.dimensions = '3D'
    curve.resolution_u = 4
    curve.bevel_depth = radius
    curve.bevel_resolution = 1
    spline = curve.splines.new('BEZIER')
    spline.bezier_points.add(len(points) - 1)
    for p, co in zip(spline.bezier_points, points):
        p.co = co
        p.handle_left_type = 'AUTO'
        p.handle_right_type = 'AUTO'
    obj = bpy.data.objects.new(name, curve)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(paint(color, 0, 0.85))
    obj.parent = r
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.convert(target='MESH')


def wear(r, seed, front_y, width, height, center_z, side_x=None):
    """Irregular isolated chips on front and right face, no coplanar overlap."""
    rng = random.Random(seed)
    for side in (False, True) if side_x is not None else (False,):
        for i in range(34):
            # Edge-biased damage, with a few scratches across broad panels.
            u = rng.uniform(-width / 2 + 0.025, width / 2 - 0.025)
            v = rng.uniform(-height / 2 + 0.025, height / 2 - 0.025)
            if i < 22:
                u = rng.choice((-1, 1)) * (width / 2 - rng.uniform(0.025, 0.07))
            sx, sz = rng.uniform(0.006, 0.025), rng.uniform(0.006, 0.035)
            vertices = []
            for k in range(5):
                a = 2 * math.pi * k / 5
                a_u = u + math.cos(a) * sx * rng.uniform(0.6, 1)
                a_z = center_z + v + math.sin(a) * sz * rng.uniform(0.6, 1)
                vertices.append((side_x + 0.003, a_u, a_z) if side
                                else (a_u, front_y - 0.003, a_z))
            mesh = bpy.data.meshes.new('paint_chip')
            mesh.from_pydata(vertices, [], [tuple(range(5))])
            mesh.materials.append(rust() if i % 3 else steel())
            obj = bpy.data.objects.new('paint_chip', mesh)
            bpy.context.scene.collection.objects.link(obj)
            obj.parent = r


def label(r, title, x, y, z, width=0.3, size=0.04):
    box(r, 'aged_label', (width, 0.009, 0.07), (x, y, z), paper(), 0.002,
        rot=(0, 0.025, 0))
    text(r, 'stencil_' + title, title, size, (x, y - 0.009, z), dark(), extrude=0.0005)


def shell(r, color='505747'):
    # Exact voxel envelope; recess the service face so existing controls remain
    # visible without protruding into the next cell. Skin/paint chips are 3 mm
    # apart, and frame rails and port faces meet the actual +/-0.5 boundaries.
    box(r, 'salvaged_case', (0.994, 0.897, 0.994), (0, 0.0485, 0.5), paint(color), 0.008)
    for x in (-0.48, 0.48):
        for y in (-0.48, 0.48):
            box(r, 'angle_iron', (0.04, 0.04, 1.0), (x, y, 0.5), steel(), 0.002)
        for z in (0.12, 0.88):
            bolt(r, x, -0.47, z)
    for z in (0.02, 0.98):
        box(r, 'front_rim', (0.92, 0.1, 0.04), (0, -0.45, z), steel(), 0.002)
    wear(r, r.name, -0.4, 0.93, 0.94, 0.5, 0.497)
    for i in range(6):
        box(r, 'cooling_louvre', (0.008, 0.46, 0.025),
            (0.495, 0, 0.27 + i * 0.065), dark(), 0.001)
    sockets(r)


def sockets(r):
    """Face-centered receiving pads end exactly on every voxel boundary."""
    for f, direction in enumerate(((1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, 1, 0), (0, -1, 0))):
        axis = next(i for i, v in enumerate(direction) if v)
        size = [0.19, 0.19, 0.19]
        size[axis] = 0.012
        pos = [v * 0.494 for v in direction]
        pos[2] += 0.5
        box(r, 'receiver_face%d' % f, tuple(size), tuple(pos), steel(), 0)
        if f == 5:  # bridge the recessed front service panel to the voxel face
            box(r, 'front_receiver_neck', (0.16, 0.094, 0.16), (0, -0.447, 0.5), dark(), 0.003)


def meter(r, x, y, z, accent, size=0.14):
    cylinder(r, 'meter_bezel', size, 0.035, (x, y, z), steel(),
             rot=(math.pi / 2, 0, 0), verts=32)
    cylinder(r, 'yellowed_dial', size * 0.85, 0.01, (x, y - 0.023, z), paper(),
             rot=(math.pi / 2, 0, 0), verts=32)
    for i in range(7):
        a = math.pi * (0.15 + i * 0.115)
        box(r, 'dial_tick', (0.008, 0.005, 0.022),
            (x + math.cos(a) * size * 0.65, y - 0.032, z + math.sin(a) * size * 0.65),
            dark(), 0, rot=(0, math.pi / 2 - a, 0))
    box(r, 'red_needle', (0.009, 0.006, size * 0.8),
        (x + size * 0.14, y - 0.037, z + size * 0.24), paint('A04E36'),
        0, rot=(0, 0.5, 0))
    cylinder(r, 'indicator', 0.018, 0.016, (x + size + 0.04, y, z), lamp(accent),
             rot=(math.pi / 2, 0, 0), verts=12)


def controller(name, accent, advanced):
    r = root(name)
    shell(r, '424D48' if advanced else '63634E')
    box(r, 'service_door', (0.78, 0.035, 0.78), (0, -0.425, 0.5), paint('525B50'), 0.008)
    meter(r, -0.2, -0.46, 0.73, accent, size=0.13)
    label(r, 'RSC / MK-II' if advanced else 'RSC / MK-I', 0, -0.454, 0.92, 0.43)
    for x in (-0.27, 0.27):
        for z in (0.22, 0.77):
            bolt(r, x, -0.452, z)
    box(r, 'fuse_recess', (0.36, 0.025, 0.16), (-0.05, -0.455, 0.31), dark(), 0.003)
    for i in range(3):
        box(r, 'ceramic_fuse', (0.065, 0.025, 0.095),
            (-0.16 + i * 0.11, -0.48, 0.31), paper(), 0.004)
    box(r, 'repair_patch', (0.23, 0.018, 0.15), (0.23, -0.45, 0.12), rust(), 0.003,
        rot=(0, 0.09, 0))
    cable(r, 'external_power_lead', [(0.3, -0.46, 0.67), (0.37, -0.47, 0.49),
                                   (0.33, -0.47, 0.25)], '77452E')
    wear(r, name + '_door', -0.444, 0.68, 0.65, 0.49)
    if advanced:
        for i in range(3):
            cylinder(r, 'front_capacitor', 0.045, 0.07,
                     (0.23, -0.45, 0.64 + i * 0.1), dark(),
                     rot=(math.pi / 2, 0, 0), verts=16)
            torus(r, 'capacitor_band', 0.034, 0.006,
                  (0.23, -0.49, 0.64 + i * 0.1), paint(accent), rot=(math.pi / 2, 0, 0))
    return r


def relay(name, accent):
    r = root(name)
    box(r, 'mounting_plate', (0.64, 0.64, 0.055), (0, 0, 0.0275), rust(), 0.006)
    box(r, 'junction_case', (0.37, 0.37, 0.34), (0, 0, 0.24), paint('626858'), 0.008)
    for x in (-0.25, 0.25):
        bolt(r, x, -0.29, 0.07)
    for x in (-0.24, 0.24):
        cylinder(r, 'ceramic_insulator', 0.064, 0.14, (x, 0, 0.46), paper(), verts=16)
        for z in (0.41, 0.45, 0.49):
            torus(r, 'insulator_rib', 0.068, 0.014, (x, 0, z), paper())
        cylinder(r, 'terminal_stud', 0.025, 0.05, (x, 0, 0.55), steel(), verts=8)
    cable(r, 'jumper', [(-0.24, 0, 0.58), (-0.12, 0, 0.67),
                       (0.12, 0, 0.67), (0.24, 0, 0.58)], '554B35')
    label(r, 'LINK', 0, -0.2, 0.25, 0.24, 0.04)
    cylinder(r, 'status_lamp', 0.022, 0.015, (0, -0.2, 0.13), lamp(accent),
             rot=(math.pi / 2, 0, 0), verts=12)
    wear(r, name, -0.185, 0.35, 0.3, 0.24)
    return r


def interface(name, accent):
    r = root(name)
    shell(r, '766B44')
    box(r, 'patch_panel', (0.69, 0.035, 0.62), (0, -0.423, 0.49), paint('686958'), 0.007)
    label(r, 'PATCH / I-O', 0, -0.45, 0.85, 0.43)
    for row in range(2):
        for col in range(3):
            x, z = (col - 1) * 0.2, 0.27 + row * 0.46
            cylinder(r, 'socket_mount', 0.067, 0.025, (x, -0.457, z), steel(),
                     rot=(math.pi / 2, 0, 0), verts=8)
            cylinder(r, 'rubber_socket', 0.044, 0.03, (x, -0.474, z), dark(),
                     rot=(math.pi / 2, 0, 0), verts=16)
    cable(r, 'patch_lead', [(-0.2, -0.48, 0.73), (-0.3, -0.48, 0.46),
                          (0.12, -0.48, 0.18), (0.2, -0.48, 0.27)], 'AA7A36', 0.014)
    box(r, 'painted_id_strip', (0.46, 0.012, 0.05), (0, -0.45, 0.14), paint(accent), 0.002)
    for x in (-0.29, 0.29):
        bolt(r, x, -0.45, 0.74)
    wear(r, name + '_panel', -0.442, 0.66, 0.59, 0.49)
    return r


HAZARD = 'D9A520'
DOCK_DECK = 0.9  # height the drone stands at; BlockRscDock.Deck is this minus the block's centre


def drone_dock(name, accent):
    """Helipad on legs over a slim cabinet. The top face is the landing deck, so it has no conduit pad."""
    r = root(name)
    white = paint('D8D6C8', 0, 0.9)
    yellow = paint(HAZARD, 0.1, 0.8)
    box(r, 'dock_case', (0.74, 0.74, 0.76), (0, 0, 0.42), paint('3E4542'), 0.012)
    for x in (-1, 1):
        for y in (-1, 1):
            box(r, 'dock_leg', (0.06, 0.06, 0.82), (x * 0.45, y * 0.45, 0.41), steel(), 0.004)
            box(r, 'dock_foot', (0.1, 0.1, 0.025), (x * 0.45, y * 0.45, 0.0125), steel(), 0.004)
            cylinder(r, 'lamp_base', 0.032, 0.03, (x * 0.44, y * 0.44, 0.92), steel(), verts=12)
            # The lamps end exactly on the top of the voxel.
            cylinder(r, 'corner_lamp', 0.022, 0.07, (x * 0.44, y * 0.44, 0.965), lamp(accent), verts=12)
    box(r, 'deck', (1.0, 1.0, 0.07), (0, 0, 0.855), paint('2A2D2C', 0.1, 0.95), 0.004)
    for i in range(10):
        mat = dark() if i % 2 else yellow
        p = -0.45 + i * 0.1
        for q in (-0.47, 0.47):
            box(r, 'hazard', (0.1, 0.06, 0.02), (p, q, 0.9), mat, 0)
            if abs(p) < 0.44:
                box(r, 'hazard', (0.06, 0.1, 0.02), (q, p, 0.9), mat, 0)
    torus(r, 'pad_circle', 0.33, 0.014, (0, 0, 0.892), white)
    for x in (-0.11, 0.11):
        box(r, 'pad_h', (0.055, 0.34, 0.012), (x, 0, 0.894), white, 0)
    box(r, 'pad_h', (0.165, 0.055, 0.012), (0, 0, 0.894), white, 0)
    box(r, 'dock_panel', (0.5, 0.02, 0.3), (0, -0.375, 0.27), paint('565D58'), 0.006)
    for i in range(5):
        box(r, 'panel_stripe', (0.05, 0.006, 0.05), (-0.2 + i * 0.1, -0.388, 0.38), dark() if i % 2 else yellow, 0)
    label(r, 'RSC / AIR', 0, -0.376, 0.7, 0.4)
    for x, color in ((-0.12, accent), (0, 'E0A040'), (0.12, accent)):
        cylinder(r, 'pilot', 0.02, 0.02, (x, -0.392, 0.24), lamp(color), rot=(math.pi / 2, 0, 0), verts=12)
    wear(r, name, -0.374, 0.7, 0.7, 0.42, 0.372)
    for x, y in ((1, 0), (-1, 0), (0, 1), (0, -1)):  # pads stand off the slim cabinet on short necks
        box(r, 'port_neck', (0.138 if x else 0.15, 0.138 if y else 0.15, 0.15), (x * 0.419, y * 0.419, 0.5), dark(), 0.003)
        box(r, 'receiver_face', (0.012 if x else 0.19, 0.012 if y else 0.19, 0.19), (x * 0.494, y * 0.494, 0.5), steel(), 0)
    box(r, 'receiver_face', (0.19, 0.19, 0.012), (0, 0, 0.006), steel(), 0)
    return r


def beacon_pad(name, accent):
    """Open field case for a called drone: landing deck in the base, controls and aerial in the lid.

    'case_base' and 'case_lid' become the block's colliders, and the drone stands in the middle of 'landing_ring'.
    """
    r = root(name)
    case, trim, black = paint('2F3432', 0.1, 0.85), paint('D86A24', 0.1, 0.75), dark()
    front, lean, y = (math.pi / 2, 0, 0), (-0.14, 0, 0), -0.05
    box(r, 'case_base', (0.96, 0.86, 0.1), (0, y, 0.05), case, 0.025)
    box(r, 'deck', (0.86, 0.76, 0.02), (0, y, 0.106), paint('555B57', 0.3, 0.9), 0.004)
    for sx in (-1, 1):
        for sy in (-1, 1):
            box(r, 'corner_mark', (0.12, 0.022, 0.008), (sx * 0.35, y + sy * 0.349, 0.118), trim, 0)
            box(r, 'corner_mark', (0.022, 0.098, 0.008), (sx * 0.399, y + sy * 0.289, 0.118), trim, 0)
    torus(r, 'landing_ring', 0.2, 0.008, (0, y, 0.116), trim)
    # Leaning back keeps the lid clear of the drone's rear rotor.
    box(r, 'case_lid', (0.96, 0.05, 0.5), (0, 0.44, 0.33), case, 0.02, rot=lean)
    box(r, 'lid_panel', (0.86, 0.02, 0.4), (0, 0.412, 0.335), paint('454B48', 0.1, 0.95), 0.006, rot=lean)
    box(r, 'screen_bezel', (0.38, 0.012, 0.24), (-0.2, 0.404, 0.36), black, 0.006, rot=lean)
    box(r, 'screen', (0.34, 0.015, 0.2), (-0.2, 0.398, 0.36), lamp(accent), 0.004, rot=lean)
    for i in range(3):
        cylinder(r, 'knob', 0.028, 0.03, (0.1 + i * 0.1, 0.4, 0.42), steel(), rot=front, verts=16)
    label(r, 'CALL HOME', 0.2, 0.39, 0.29, 0.28)
    cylinder(r, 'aerial', 0.008, 0.36, (0.43, 0.475, 0.7), steel(), verts=8)
    cylinder(r, 'aerial_tip', 0.018, 0.03, (0.43, 0.475, 0.89), lamp('F04040'), verts=12)
    for x in (-0.3, 0.3):
        box(r, 'latch', (0.09, 0.03, 0.05), (x, -0.485, 0.06), steel(), 0.006)
        box(r, 'hinge', (0.12, 0.05, 0.03), (x, 0.4, 0.085), steel(), 0.006)
    box(r, 'handle', (0.22, 0.02, 0.03), (0, -0.49, 0.06), trim, 0.006)
    return r


def dock_drone(name, accent):
    """Six-rotor scout carrying a crate, standing on z=0. DockCourier spins the parts named 'rotor_blade'."""
    r = root(name)
    olive, light, black = paint('4C5637'), paint('626C48'), dark()
    for x in (-0.15, 0.15):
        box(r, 'skid', (0.022, 0.36, 0.022), (x, 0, 0.012), black, 0.005)
        for y in (-0.09, 0.09):
            box(r, 'skid_leg', (0.016, 0.016, 0.1), (x * 0.92, y, 0.06), black, 0.002)
    box(r, 'cargo_crate', (0.22, 0.28, 0.11), (0, 0, 0.085), light, 0.008)
    box(r, 'cargo_strap', (0.226, 0.03, 0.116), (0, 0, 0.085), black, 0.004)
    cylinder(r, 'hull', 0.165, 0.08, (0, 0, 0.19), olive, verts=6, bevel_width=0.015)
    cylinder(r, 'dome', 0.07, 0.05, (0, 0, 0.245), black, verts=24, bevel_width=0.02)
    cylinder(r, 'strobe', 0.018, 0.03, (0, 0, 0.275), lamp(accent), verts=12)
    box(r, 'camera', (0.09, 0.05, 0.06), (0, -0.165, 0.17), black, 0.008)
    cylinder(r, 'camera_lens', 0.02, 0.03, (0, -0.19, 0.17), lamp(accent), rot=(math.pi / 2, 0, 0), verts=14)
    for i in range(6):
        a = (i + 0.5) * math.pi / 3
        x, y = math.cos(a) * 0.32, math.sin(a) * 0.32
        box(r, 'arm', (0.32, 0.035, 0.026), (x / 2, y / 2, 0.21), olive, 0.005, rot=(0, 0, a))
        cylinder(r, 'motor', 0.03, 0.05, (x, y, 0.225), steel(), verts=14)
        cylinder(r, 'motor_ring', 0.034, 0.012, (x, y, 0.245), light, verts=14)
        for turn in (0.4, 0.4 + math.pi / 2):
            box(r, 'rotor_blade', (0.218, 0.026, 0.006), (x, y, 0.258), paint('22261E', 0.1, 0.8), 0.001, rot=(0, 0, turn))
    return r


def terminal(name, accent):
    r = root(name)
    # Same battered CRT identity in a voxel-sized console enclosure. Keep the
    # central port clear between the upper display and lower keyboard.
    shell(r, '545C49')
    label(r, 'FIELD TERMINAL', 0, -0.45, 0.95, 0.59, 0.045)
    box(r, 'crt_case', (0.86, 0.07, 0.33), (0, -0.44, 0.77), paint('777967'), 0.012)
    box(r, 'crt_bezel', (0.78, 0.016, 0.285), (0, -0.48, 0.77), dark(), 0.009)
    box(r, 'phosphor_glass', (0.58, 0.009, 0.24), (-0.065, -0.492, 0.77),
        paint('172E22', 0.05, 0.35), 0.025)
    for j in range(5):
        box(r, 'green_text_line', (0.32 - (j % 3) * 0.06, 0.006, 0.008),
            (-0.1, -0.497, 0.85 - j * 0.035), lamp(accent), 0)
    for z in (0.7, 0.83):
        cylinder(r, 'crt_knob', 0.026, 0.018, (0.32, -0.489, z), steel(),
                 rot=(math.pi / 2, 0, 0), verts=12)
    box(r, 'keyboard_tray', (0.76, 0.03, 0.2), (0, -0.452, 0.23), steel(), 0.005)
    for row in range(3):
        for col in range(10):
            box(r, 'mismatched_key', (0.047, 0.018, 0.04),
                (-0.28 + col * 0.062, -0.479, 0.17 + row * 0.057),
                paper() if (col + row) % 4 else dark(), 0.003)
    box(r, 'duct_tape', (0.1, 0.005, 0.1), (-0.31, -0.497, 0.72),
        paint('777B65', 0, 0.97), 0.001, rot=(0, -0.22, 0))
    wear(r, name + '_crt', -0.475, 0.82, 0.29, 0.77)
    return r


def drive_cabinet(name, accent):
    r = root(name)
    shell(r, '50584F')
    label(r, 'ARCHIVE / RSC', 0, -0.421, 0.86, 0.55)
    for col in range(2):
        for row in range(3):
            x, z = (col - 0.5) * 0.54, 0.2 + row * 0.22
            box(r, 'drive_recess', (0.32, 0.024, 0.19), (x, -0.415, z), dark(), 0.004)
            box(r, 'salvaged_drive_tray', (0.286, 0.03, 0.16), (x, -0.435, z),
                paint('6B6A57' if row % 2 else '4F5954'), 0.004)
            box(r, 'tray_pull', (0.14, 0.024, 0.018), (x, -0.463, z - 0.044), steel(), 0.002)
            label(r, '%02d' % (1 + col + row * 2), x - 0.04, -0.459, z + 0.024, 0.1, 0.029)
            cylinder(r, 'drive_lamp', 0.013, 0.01, (x + 0.1, -0.462, z + 0.035),
                     lamp(accent), rot=(math.pi / 2, 0, 0), verts=10)
            bolt(r, x + 0.115, -0.459, z - 0.045)
    box(r, 'rear_repair_plate', (0.3, 0.016, 0.2), (0.18, 0.49, 0.78), rust(), 0.003)
    return r


def disk(name, label_text, accent):
    r = root(name)
    box(r, 'cartridge', (0.62, 0.12, 0.44), (0, 0, 0.22), steel(), 0.009)
    box(r, 'painted_cover', (0.57, 0.012, 0.37), (0, -0.066, 0.235), paint('565F50'), 0.005)
    box(r, 'capacity_stripe', (0.48, 0.01, 0.09), (0, -0.077, 0.31), paint(accent), 0.001)
    label(r, label_text, 0, -0.083, 0.22, 0.4, 0.07)
    text(r, 'serial', 'RSC / SALVAGED', 0.026, (0, -0.079, 0.12), paper(), extrude=0.0005)
    for x in (-0.25, 0.25):
        bolt(r, x, -0.079, 0.075)
        bolt(r, x, -0.079, 0.38)
    for i in range(7):
        box(r, 'brass_contact', (0.035, 0.09, 0.02),
            (-0.18 + i * 0.06, 0, 0.01), paint('A18B4F', 0.8, 0.6), 0.001)
    wear(r, name, -0.073, 0.55, 0.35, 0.235)
    return r


def conduit(name, accent):
    """Six authored arms; the runtime enables only connected world faces."""
    r = root(name)
    box(r, 'junction_box', (0.24, 0.24, 0.24), (0, 0, 0.5), paint('545F50'), 0.008)
    for f, direction in enumerate(((1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, 1, 0), (0, -1, 0))):
        axis = next(i for i, v in enumerate(direction) if v)
        point = [v * 0.3 for v in direction]
        point[2] += 0.5
        size = [0.13, 0.13, 0.13]
        size[axis] = 0.4
        box(r, 'conduit_arm%d_tray' % f, tuple(size), tuple(point), steel(), 0.004)
        for off in (-0.034, 0.034):
            pos = list(point)
            pos[(axis + 1) % 3] += off
            rotation = (0, math.pi / 2, 0) if axis == 0 else (math.pi / 2, 0, 0) if axis == 1 else (0, 0, 0)
            cylinder(r, 'conduit_arm%d_cable' % f, 0.019, 0.4, tuple(pos),
                     paint('343E38') if off < 0 else paint('586F78'), rot=rotation, verts=10,
                     bevel_width=0.001)
        for distance in (0.19, 0.42):
            bandpos = [v * distance for v in direction]
            bandpos[2] += 0.5
            bandsize = [0.155, 0.155, 0.155]
            bandsize[axis] = 0.022
            box(r, 'conduit_arm%d_bracket' % f, tuple(bandsize), tuple(bandpos), rust(), 0.002)
        cappos = [v * 0.137 for v in direction]
        cappos[2] += 0.5
        capsize = [0.19, 0.19, 0.19]
        capsize[axis] = 0.018
        box(r, 'conduit_cap%d' % f, tuple(capsize), tuple(cappos), paint('A1874E'), 0.003)
    return r
