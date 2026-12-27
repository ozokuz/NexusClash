"""The Clankers' roster: everything build_models.py doesn't make for them. See rosters.py.

Their buildings are plate on dark skirts, with rivets, black and yellow edges and lit slits. The
game's camera sees roofs and, at the start of a match, backs, so each has its own shape on top: a
cog with a head on it, a gantry over a line of Robots, a furnace, a row of shells.
"""

import bmesh
import bpy
from build_models import C, COLORS, GLOW, PI, SN, ball, box, circle, cone, limb, mat, model, path, ring
from mathutils import Vector

# These are final: build_models.py has muted its own already.
COLORS.update({
    "plate": "7b8388", "platedark": "565e65", "roof": "3b4148", "belt": "1f2024", "brass": "a07c3a", "copper": "8a5238",
    "firebrick": "6b483b", "soot": "2f2c2d", "ore": "6b5638", "hazard": "a87a2c", "shelltip": "7a3026",
})
# A lamp_ becomes a mesh of its own, which goes dark without power. Pale, so that no light looks like a Side's colour.
GLOW.update({"lamp_pale": "bfb08a", "glow_pale": "bfb08a", "lamp_amber": "e8871c", "lamp_red": "d0350f"})


# --- Parts
def solid(m, near, far):
    """A solid between two outlines of as many points. The game draws only the outside of a face, so all are turned out."""
    n = len(near)
    faces = [tuple(range(n)), tuple(range(n, 2 * n))]
    faces += [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    me = bpy.data.meshes.new("solid")
    me.from_pydata([Vector(p) for p in (*near, *far)], [], faces)
    whole = bmesh.new()
    whole.from_mesh(me)
    bmesh.ops.recalc_face_normals(whole, faces=whole.faces)
    whole.to_mesh(me)
    whole.free()
    o = bpy.data.objects.new("solid", me)
    bpy.context.scene.collection.objects.link(o)
    me.materials.append(mat(m))


def extrude(m, outline, x0, x1):
    """A solid with the outline [(y, z), ...] between x0 and x1."""
    solid(m, *([(x, y, z) for y, z in outline] for x in (x0, x1)))


def vault(m, x, z, r, y0, y1, n=8):
    """Half a barrel that lies along y."""
    arc = [(x + r * C(i * PI / n), z + r * SN(i * PI / n)) for i in range(n + 1)]
    solid(m, *([(a, y, b) for a, b in arc] for y in (y0, y1)))


def cog(m, x, y, z, r, h, teeth=12, tooth=0.2):
    """A cog that lies flat."""
    cone(m, (x, y, z + h / 2), r, r * 0.98, h, n=teeth * 2)
    for px, py, t in circle(teeth, r + tooth * 0.4, 0):
        box(m, (x + px, y + py, z + h / 2), (tooth, r * 2.6 / teeth, h * 0.92), rot=(0, 0, t), top=0.92)


def hazard(x, y, z, length, wide=0.16, h=0.07, turned=False, n=None):
    """A black and yellow edge along x, or along y if turned."""
    n = n or max(3, round(length / 0.24))
    step = length / n
    for i in range(n):
        d = (i + 0.5) * step - length / 2
        at, size = ((x, y + d, z), (wide, step, h)) if turned else ((x + d, y, z), (step, wide, h))
        box("hazard" if i % 2 else "black", at, size)


def slits(x, y, z, n, w=0.16, h=0.3, gap=0.28, turned=False, m="lamp_pale"):
    """Lit slits in dark frames on a wall that faces along y, or along x if turned."""
    whole = n * gap + 0.1
    box("dark", (x, y, z), (0.07, whole, h + 0.16) if turned else (whole, 0.07, h + 0.16))
    for i in range(n):
        d = (i - (n - 1) / 2) * gap
        box(m, (x, y + d, z) if turned else (x + d, y, z), (0.11, w, h) if turned else (w, 0.11, h))


def grille(x, y, z, w, h, n=4, turned=False):
    box("dark", (x, y, z), (0.06, w, h) if turned else (w, 0.06, h))
    for i in range(n):
        at = z - h / 2 + (i + 0.5) * h / n
        box("grey", (x, y, at), (0.12, w * 0.88, h / n * 0.45) if turned else (w * 0.88, 0.12, h / n * 0.45))


def banner(x, y, top, w, h, way):
    """Cloth in the Side's colour with a cog on it, on a wall that faces `way`, an angle round z."""
    ox, oy = C(way), SN(way)
    box("dark", (x, y, top), (0.09, w * 1.16, 0.08), rot=(0, 0, way))
    box("side_color", (x + ox * 0.02, y + oy * 0.02, top - h / 2), (0.05, w, h), rot=(0, 0, way))
    at = (x + ox * 0.03, y + oy * 0.03, top - h * 0.45)
    limb("dark", at, (at[0] + ox * 0.03, at[1] + oy * 0.03, at[2]), w * 0.3, n=8)
    limb("plate", at, (at[0] + ox * 0.045, at[1] + oy * 0.045, at[2]), w * 0.16, n=8)


def stack(x, y, z, top, r=0.2, m="roof"):
    cone(m, (x, y, (z + top) / 2), r * 1.12, r * 0.92, top - z, n=10)
    cone("side_color", (x, y, top - 0.32), r * 1.04, r * 1.02, 0.14, n=10)
    cone("soot", (x, y, top), r * 1.12, r * 1.12, 0.12, n=10)
    cone("black", (x, y, top + 0.065), r * 0.78, r * 0.78, 0.02, n=10)


def lamp(x, y, z, r=0.08, m="lamp_amber"):
    cone("dark", (x, y, z), r * 1.2, r, r, n=6)
    ball(m, (x, y, z + r), r, sub=1)


def insulator(x, y, z):
    """Where wires reach a building, with the lamp that shows whether they bring any power."""
    cone("dark", (x, y, z + 0.04), 0.12, 0.1, 0.08, n=8)
    limb("platedark", (x, y, z), (x, y, z + 0.4), 0.035, n=5)
    for dz in (0.16, 0.26):
        cone("firebrick", (x, y, z + dz), 0.09, 0.07, 0.06, n=8)
    ball("lamp_amber", (x, y, z + 0.46), 0.1, sub=1)


def robot(x, y, z, stage, k=1.0):
    """A Robot on the line: 1 its tracks, 2 with its body, 3 with its head."""
    for s in (1, -1):
        box("dark", (x + 0.19 * k * s, y, z + 0.11 * k), (0.15 * k, 0.56 * k, 0.22 * k), top=0.8)
        for d in (-0.16, 0.0, 0.16):
            limb("steel", (x + 0.25 * k * s, y + d * k, z + 0.1 * k), (x + 0.285 * k * s, y + d * k, z + 0.1 * k), 0.07 * k, n=7)
    box("grey", (x, y, z + 0.2 * k), (0.3 * k, 0.4 * k, 0.1 * k))
    if stage < 2:
        limb("copper", (x, y, z + 0.2 * k), (x, y, z + 0.38 * k), 0.06 * k)
        return
    cone("steel", (x, y, z + 0.45 * k), 0.24 * k, 0.28 * k, 0.42 * k, n=9)
    cone("side_color", (x, y, z + 0.61 * k), 0.29 * k, 0.29 * k, 0.11 * k, n=9)
    for s in (1, -1):
        path("grey", [(x + 0.27 * k * s, y, z + 0.58 * k), (x + 0.38 * k * s, y - 0.06 * k, z + 0.42 * k), (x + 0.34 * k * s, y - 0.24 * k, z + 0.36 * k)], 0.045 * k, n=5)
    if stage < 3:
        cone("dark", (x, y, z + 0.67 * k), 0.12 * k, 0.12 * k, 0.05 * k, n=8)
        return
    head(x, y, z + 0.68 * k, 0.3 * k)


def head(x, y, z, w, eye="glow_pale"):
    """A Robot's head, `w` wide, that stands on z and looks to the front."""
    cone("dark", (x, y, z + w * 0.07), w * 0.34, w * 0.34, w * 0.16, n=8)
    box("steel", (x, y, z + w * 0.48), (w, w * 0.86, w * 0.7), top=0.9)
    box("dark", (x, y - w * 0.42, z + w * 0.55), (w * 0.8, w * 0.06, w * 0.24))
    for s in (1, -1):
        ball(eye, (x + w * 0.2 * s, y - w * 0.45, z + w * 0.55), (w * 0.1, w * 0.05, w * 0.09), sub=1)
        limb("grey", (x + w * 0.46 * s, y, z + w * 0.48), (x + w * 0.58 * s, y, z + w * 0.48), w * 0.17, n=8)


# --- Buildings
@model(None)
def clankers_hq():
    """An armoured keep under a cog as wide as itself, with a head on it that looks over the base."""
    box("dark", (0, 0, 0.15), (3.86, 3.86, 0.3), top=0.96)
    turn = PI / 8
    cone("platedark", (0, 0, 0.55), 1.84, 1.8, 0.5, rot=(0, 0, turn), n=8)
    cone("plate", (0, 0, 1.2), 1.72, 1.6, 0.9, rot=(0, 0, turn), n=8)
    cone("side_color", (0, 0, 1.7), 1.66, 1.66, 0.13, rot=(0, 0, turn), n=8)
    cone("roof", (0, 0, 1.82), 1.7, 1.6, 0.14, rot=(0, 0, turn), n=8)
    # A tower at each corner that holds it up.
    for sx in (1, -1):
        for sy in (1, -1):
            x, y = 1.42 * sx, 1.42 * sy
            box("platedark", (x, y, 0.75), (0.86, 0.86, 1.2), top=0.86)
            box("plate", (x, y, 1.6), (0.7, 0.7, 0.55), top=0.96)
            box("roof", (x, y, 1.92), (0.84, 0.84, 0.12))
            for i in (-1, 1):
                box("hazard", (x + 0.345 * sx, y + 0.19 * i, 1.6), (0.05, 0.14, 0.3))
                box("hazard", (x + 0.19 * i, y + 0.345 * sy, 1.6), (0.14, 0.05, 0.3))
    # A hatch on the front towers and vents on their sides to the yard.
    for s in (1, -1):
        cone("platedark", (1.42 * s, -1.42, 2.0), 0.26, 0.24, 0.08, n=8)
        for y in (-1.42, 1.42):
            grille(1.42 * s, y + (0.41 if y > 0 else -0.41), 0.72, 0.46, 0.44, 3)
    # The gate, with its shutter half up, and a ramp.
    box("platedark", (0, -1.66, 0.78), (1.42, 0.34, 1.0), top=0.94)
    box("black", (0, -1.81, 0.68), (0.96, 0.08, 0.8))
    for i in range(3):
        box("grey", (0, -1.86, 1.04 - i * 0.12), (0.92, 0.04, 0.09))
    hazard(0, -1.84, 1.24, 1.3, wide=0.1, h=0.14)
    box("grey", (0, -1.72, 0.29), (1.0, 0.36, 0.05), rot=(0.1, 0, 0))
    # On the other walls banners between lit slits, and what the generator breathes with.
    banner(0, 1.6, 1.52, 0.56, 1.0, PI / 2)
    for x in (-0.56, 0.56):
        slits(x, 1.5, 1.2, 1, turned=False)
    for s in (1, -1):
        banner(1.6 * s, 0.0, 1.52, 0.56, 1.0, 0 if s > 0 else PI)
        for y in (-0.56, 0.56):
            slits(1.5 * s, y, 1.2, 1, turned=True)
        slits(0.52 * s, -1.52, 1.42, 1, h=0.18)
        path("copper", [(0.5 * s, 1.7, 0.3), (0.5 * s, 1.72, 0.62), (0.98 * s, 1.6, 0.66), (1.05 * s, 1.5, 0.66)], 0.075)
    # The cog and the head.
    cone("dark", (0, 0, 1.95), 1.0, 0.96, 0.16, n=12)
    cog("steel", 0, 0, 2.02, 1.2, 0.24, teeth=12, tooth=0.26)
    cone("side_color", (0, 0, 2.27), 1.06, 1.04, 0.05, n=24)
    cone("platedark", (0, 0, 2.29), 0.84, 0.82, 0.07, n=16)
    for px, py, t in circle(8, 0.95, PI / 8):
        ball("steel", (px, py, 2.3), (0.055, 0.055, 0.03), sub=1)
    w = 1.02
    head(0, 0, 2.3, w)
    box("side_color", (0, 0.02, 3.17), (0.26, 0.86, 0.09), top=0.86)  # A crest from brow to neck.
    grille(0, 0.43, 2.76, 0.62, 0.36)
    box("dark", (0, -0.45, 2.5), (0.42, 0.05, 0.09))
    # A dish on one tower, a mast on another, lamps on the last two.
    x, y = 1.42, 1.42
    limb("grey", (x, y, 1.95), (x, y, 2.4), 0.07)
    limb("plate", (x - 0.02, y + 0.02, 2.38), (x + 0.12, y - 0.12, 2.52), 0.08, 0.4, n=10)
    limb("roof", (x + 0.115, y - 0.115, 2.515), (x + 0.125, y - 0.125, 2.525), 0.34, n=10)
    limb("steel", (x + 0.1, y - 0.1, 2.5), (x + 0.28, y - 0.28, 2.68), 0.025, n=4)
    ball("glow_red", (x + 0.28, y - 0.28, 2.68), 0.05, sub=1)
    x = -1.42
    limb("grey", (x, y, 1.95), (x, y, 3.3), 0.05, 0.025, n=5)
    for z, d in ((2.65, 0.26), (2.95, 0.18)):
        limb("grey", (x - d, y, z), (x + d, y, z), 0.022, n=4)
    ball("glow_red", (x, y, 3.32), 0.075, sub=1)
    for s in (1, -1):
        lamp(1.42 * s, -1.42, 2.06, 0.12, "glow_amber")


@model(None)
def clankers_robot_factory():
    """A hall with a saw-tooth roof, and beside it the line on which Robots get a body and a head."""
    box("dark", (0, 0, 0.12), (3.86, 3.86, 0.24), top=0.97)
    # The hall: four bays, each with its glass to the back.
    x0, x1, y0, y1 = -0.28, 1.78, -1.7, 1.7
    pitch = (y1 - y0) / 4
    box("platedark", ((x0 + x1) / 2, 0, 0.44), (x1 - x0 + 0.1, y1 - y0 + 0.1, 0.42))
    box("plate", ((x0 + x1) / 2, 0, 1.03), (x1 - x0, y1 - y0, 0.8))
    for i in range(4):
        low = y0 + i * pitch
        high = low + pitch - 0.05
        extrude("plate", [(low, 1.42), (high, 1.42), (high, 2.1), (low, 1.55)], x0, x1)
        extrude("roof", [(low - 0.05, 1.56), (high + 0.04, 2.13), (high + 0.04, 2.21), (low - 0.05, 1.64)], x0 - 0.06, x1 + 0.06)
        box("side_color", ((x0 + x1) / 2, high + 0.0, 2.2), (x1 - x0 + 0.16, 0.16, 0.09))
        for j in range(3):
            box("lamp_pale", (x0 + 0.42 + j * 0.61, high + 0.02, 1.8), (0.5, 0.05, 0.4))
        for x in (x0 + 0.115, x0 + 0.725, x0 + 1.335, x1 - 0.115):
            box("dark", (x, high + 0.03, 1.8), (0.09, 0.07, 0.48))
        # Ribs between the bays.
        for x in (x0 - 0.02, x1 + 0.02):
            box("platedark", (x, low + 0.02, 0.92), (0.1, 0.14, 1.2))
    slits(x1 + 0.0, 0.42, 1.06, 2, turned=True)
    slits(x1 + 0.0, -1.27, 1.06, 2, turned=True)
    grille(x1 + 0.02, -0.42, 0.98, 0.56, 0.5, turned=True)
    path("copper", [(x1 + 0.02, 1.3, 1.36), (x1 + 0.1, 1.3, 1.3), (x1 + 0.1, 1.3, 0.24)], 0.06)
    insulator(x1 - 0.2, y1 - 0.04, 2.24)
    # A roller door to the front, with the Side's sign over it.
    fx = (x0 + x1) / 2
    box("dark", (fx, y0 - 0.03, 0.74), (1.3, 0.12, 0.98))
    for i in range(5):
        box("grey", (fx, y0 - 0.1, 0.38 + i * 0.18), (1.14, 0.05, 0.12))
    box("side_color", (fx, y0 - 0.08, 1.36), (1.3, 0.1, 0.2))
    hazard(fx, y0 - 0.1, 0.26, 1.5, wide=0.2, h=0.06)
    grille(fx, y1 + 0.04, 0.82, 1.1, 0.5)
    # The line, from the back to the front.
    lx = -1.1
    box("platedark", (lx, 0, 0.34), (1.02, 3.6, 0.22))
    box("belt", (lx, 0, 0.47), (0.8, 3.62, 0.06))
    for i in range(12):
        box("grey", (lx, -1.68 + i * 0.305, 0.485), (0.8, 0.05, 0.05))
    for s in (1, -1):
        hazard(lx + 0.46 * s, 0, 0.49, 3.6, wide=0.12, h=0.07, turned=True, n=14)
    robot(lx, 1.12, 0.51, 1, 1.12)
    robot(lx, 0.02, 0.51, 2, 1.12)
    robot(lx, -1.1, 0.51, 3, 1.12)
    # The gantry, whose hook brings the next head, and an arm on the wall that welds.
    for y in (0.72, -0.62):
        for x in (lx - 0.66, lx + 0.66):
            box("hazard", (x, y, 1.42), (0.15, 0.15, 2.4))
            box("black", (x, y, 0.6), (0.17, 0.17, 0.18))
            box("black", (x, y, 1.9), (0.17, 0.17, 0.16))
        box("hazard", (lx, y, 2.6), (1.62, 0.17, 0.2))
        for x in (lx - 0.42, lx, lx + 0.42):
            box("black", (x, y, 2.6), (0.16, 0.18, 0.21))
    for x in (lx - 0.56, lx + 0.56):
        box("grey", (x, 0.05, 2.75), (0.09, 1.9, 0.1))
    box("platedark", (lx, 0.02, 2.82), (1.26, 0.36, 0.14))
    cone("side_color", (lx, 0.02, 2.95), 0.19, 0.17, 0.16, n=10)
    limb("black", (lx, 0.02, 2.8), (lx, 0.02, 1.98), 0.025, n=4)
    head(lx, 0.02, 1.62, 0.34)
    path("hazard", [(x0, 0.45, 1.3), (x0 - 0.22, 0.4, 1.5), (x0 - 0.5, 0.22, 1.2)], 0.07, 0.05)
    limb("steel", (x0 - 0.5, 0.22, 1.2), (x0 - 0.58, 0.16, 1.08), 0.05, 0.0, n=5)
    ball("glow_amber", (x0 - 0.58, 0.16, 1.07), 0.05, sub=1)


@model(None)
def clankers_turret():
    """An armoured drum on four feet. All that lies above 1.08 turns."""
    for px, py, t in circle(4, 0.74, PI / 4):
        box("dark", (px, py, 0.1), (0.44, 0.5, 0.2), rot=(0, 0, t), top=0.86)
        box("platedark", (px * 0.92, py * 0.92, 0.36), (0.42, 0.34, 0.42), rot=(0, 0, t), top=0.7)
        ball("steel", (px * 1.1, py * 1.1, 0.22), (0.07, 0.07, 0.05), sub=1)
    cone("dark", (0, 0, 0.16), 0.94, 0.9, 0.24, rot=(0, 0, PI / 8), n=8)
    cone("plate", (0, 0, 0.52), 0.86, 0.72, 0.56, rot=(0, 0, PI / 8), n=8)
    for i in range(8):
        t = i * PI / 4
        if i % 2 == 0:
            box("platedark", (0.75 * C(t), 0.75 * SN(t), 0.5), (0.09, 0.36, 0.34), rot=(0, -0.24, t))
            box("glow_amber", (0.79 * C(t), 0.79 * SN(t), 0.54), (0.06, 0.2, 0.07), rot=(0, -0.24, t))
    cone("side_color", (0, 0, 0.85), 0.78, 0.78, 0.13, rot=(0, 0, PI / 8), n=8)
    cone("roof", (0, 0, 0.94), 0.74, 0.68, 0.1, rot=(0, 0, PI / 8), n=8)
    for px, py, t in circle(12, 0.6, 0):
        box("hazard" if round(t / (PI / 6)) % 2 else "black", (px, py, 1.0), (0.12, 0.3, 0.04), rot=(0, 0, t))
    # The head: a wedge of plate with two long barrels, a drum of Ammo and a red eye.
    cone("dark", (0, 0, 1.15), 0.44, 0.42, 0.12, n=12)
    extrude("steel", [(-0.52, 1.24), (0.46, 1.2), (0.58, 1.42), (0.42, 1.82), (-0.18, 1.84), (-0.6, 1.52)], -0.33, 0.33)
    for s in (1, -1):
        extrude("platedark", [(-0.44, 1.28), (0.4, 1.26), (0.48, 1.44), (0.36, 1.72), (-0.14, 1.74), (-0.5, 1.5)], 0.33 * s - 0.06, 0.33 * s + 0.06)
        limb("dark", (0.17 * s, -0.4, 1.5), (0.17 * s, -0.72, 1.5), 0.12, 0.1, n=8)
        limb("grey", (0.17 * s, -0.7, 1.5), (0.17 * s, -1.22, 1.5), 0.065, n=8)
        limb("side_color", (0.17 * s, -1.02, 1.5), (0.17 * s, -1.12, 1.5), 0.095, n=8)
        limb("black", (0.17 * s, -1.16, 1.5), (0.17 * s, -1.34, 1.5), 0.1, n=8)
    box("side_color", (0, 0.12, 1.85), (0.24, 0.58, 0.06))
    box("roof", (0, 0.5, 1.62), (0.5, 0.2, 0.3), rot=(0.3, 0, 0))
    ball("glow_red", (0, -0.42, 1.7), (0.1, 0.07, 0.07), sub=1)
    # The drum hangs on its left, with a belt to the breech.
    limb("brass", (0.4, 0.14, 1.52), (0.7, 0.14, 1.52), 0.25, n=10)
    limb("dark", (0.5, 0.14, 1.52), (0.58, 0.14, 1.52), 0.265, n=10)
    limb("dark", (0.69, 0.14, 1.52), (0.73, 0.14, 1.52), 0.1, n=8)
    box("brass", (0.3, -0.12, 1.78), (0.26, 0.16, 0.06), rot=(0, 0.35, 0))
    limb("grey", (-0.26, 0.36, 1.75), (-0.3, 0.42, 2.4), 0.022, 0.014, n=4)
    ball("glow_amber", (-0.3, 0.42, 2.41), 0.045, sub=1)


@model(None)
def clankers_metal_factory():
    """A blast furnace with its hot stoves, a hoist that feeds it, and the moulds it is tapped into."""
    box("soot", (0, 0, 0.12), (3.86, 3.86, 0.24), top=0.97)
    x, y = -0.4, 0.42
    cone("platedark", (x, y, 0.42), 1.22, 1.18, 0.4, n=14)
    cone("firebrick", (x, y, 0.95), 1.08, 0.98, 0.7, n=14)
    cone("firebrick", (x, y, 1.62), 0.98, 0.72, 0.7, n=14)
    for z, r in ((0.64, 1.12), (1.28, 1.03), (1.94, 0.76)):
        cone("platedark", (x, y, z), r, r, 0.1, n=14)
    for px, py, t in circle(7, 1.0, 0.2):
        box("platedark", (x + px, y + py, 0.95), (0.12, 0.14, 0.66), rot=(0, -0.13, t))
    ring("copper", (x, y, 1.02), 1.26, 0.09, n=18)
    # Its mouth: a broad collar in the Side's colour round the fire.
    cone("roof", (x, y, 2.12), 0.72, 0.88, 0.3, n=14)
    cone("side_color", (x, y, 2.25), 1.0, 0.96, 0.14, n=14)
    cone("roof", (x, y, 2.3), 0.72, 0.7, 0.08, n=14)
    cone("lamp_red", (x, y, 2.33), 0.62, 0.62, 0.04, n=14)
    ball("lamp_amber", (x, y, 2.33), (0.38, 0.38, 0.08), sub=2)
    # The stoves, with the pipe that brings them the gas.
    for sy in (1.38, 0.62):
        cone("plate", (1.34, sy, 1.12), 0.36, 0.36, 1.8, n=12)
        ball("side_color", (1.34, sy, 2.02), (0.37, 0.37, 0.27))
        for z in (0.5, 1.2, 1.9):
            cone("platedark", (1.34, sy, z), 0.385, 0.385, 0.09, n=12)
        slits(1.34, sy - 0.35, 0.8, 1, w=0.14, h=0.16, m="lamp_amber")
    path("copper", [(x + 0.58, y + 0.5, 2.2), (0.35, 1.05, 2.62), (1.34, 1.0, 2.5), (1.34, 1.0, 1.5)], 0.12, n=8)
    path("copper", [(1.34, 0.4, 0.5), (1.1, 0.1, 0.5), (0.8, 0.3, 0.9)], 0.1, n=7)
    stack(0.52, 1.6, 0.2, 3.1, 0.2)
    cone("side_color", (0.52, 1.6, 2.4), 0.225, 0.22, 0.24, n=10)
    # The hoist: a skip of ore on rails from the bin up to the mouth.
    a, b = Vector((-1.6, -1.45, 0.5)), Vector((-0.78, -0.12, 2.42))
    aside = Vector((0.85, -0.52, 0)) * 0.2
    for s in (1, -1):
        limb("hazard", a + aside * s, b + aside * s, 0.05, n=4)
    for i in range(7):
        p = a.lerp(b, (i + 0.5) / 7)
        limb("black", p + aside, p - aside, 0.03, n=4)
    for t in (0.45, 0.8):
        p = a.lerp(b, t)
        for s in (1, -1):
            limb("platedark", p + aside * s, (p.x + aside.x * s, p.y + aside.y * s, 0.2), 0.04, n=4)
    p = a.lerp(b, 0.62)
    box("roof", (p.x, p.y, p.z + 0.17), (0.36, 0.42, 0.28), rot=(0.86, 0, -0.55), top=1.2)
    ball("ore", (p.x - 0.03, p.y - 0.05, p.z + 0.32), (0.16, 0.18, 0.1), sub=1)
    box("platedark", (-1.5, -1.45, 0.38), (0.72, 0.72, 0.34), top=1.1)
    for dx, dy, dz, r in ((-0.14, -0.12, 0.58, 0.2), (0.16, 0.06, 0.6, 0.19), (-0.06, 0.18, 0.56, 0.18), (0.08, -0.2, 0.55, 0.15)):
        ball("ore", (-1.5 + dx, -1.45 + dy, dz), (r, r, r * 0.8), rot=(dx * 9, dy * 9, 0), sub=1)
    # The tap, the channel and the moulds, half under a roof with an edge in the Side's colour.
    fy = y - 1.12
    box("roof", (x, fy, 0.5), (0.6, 0.36, 0.6), top=0.8)
    box("glow_red", (x, fy - 0.19, 0.42), (0.26, 0.06, 0.26))
    box("roof", (x, -1.2, 0.27), (0.34, 1.1, 0.08))
    box("glow_amber", (x, -1.2, 0.31), (0.16, 1.1, 0.03))
    box("roof", (0.55, -1.5, 0.27), (1.9, 0.34, 0.08))
    box("glow_amber", (0.4, -1.5, 0.31), (1.6, 0.15, 0.03))
    for mx in (0.42, 0.84, 1.26):
        box("roof", (mx, -1.02, 0.3), (0.34, 0.72, 0.14))
        box("glow_red" if mx < 1 else "steel", (mx, -1.02, 0.37), (0.22, 0.58, 0.03))
        box("glow_amber" if mx < 1 else "roof", (mx, -1.4, 0.32), (0.1, 0.12, 0.03))
    for px, py in ((0.24, -0.5), (1.78, -0.5), (1.78, -1.28), (0.24, -1.28)):
        box("platedark", (px, py, 0.72), (0.12, 0.12, 1.0 if py < -1 else 1.24))
    insulator(1.6, -0.55, 1.52)
    extrude("roof", [(-1.36, 1.2), (-0.36, 1.5), (-0.36, 1.58), (-1.36, 1.28)], 0.12, 1.88)
    extrude("side_color", [(-1.42, 1.17), (-1.28, 1.21), (-1.28, 1.33), (-1.42, 1.29)], 0.1, 1.9)
    extrude("side_color", [(-1.3, 1.27), (-0.36, 1.55), (-0.36, 1.61), (-1.3, 1.33)], 0.72, 1.28)  # A stripe over the roof.
    for ix, iz in ((1.4, 0.3), (1.64, 0.3), (1.52, 0.42)):
        box("steel", (ix, -1.73, iz), (0.2, 0.3, 0.12), top=0.8)


@model(None)
def clankers_munitions_factory():
    """Two vaults behind a row of shells taller than they are."""
    box("dark", (0, 0, 0.12), (3.86, 3.86, 0.24), top=0.97)
    y0, y1 = -0.35, 1.76
    for i, vx in enumerate((-0.92, 0.92)):
        vault("plate", vx, 0.5, 0.86, y0, y1)
        box("platedark", (vx, (y0 + y1) / 2, 0.38), (1.8, y1 - y0 + 0.08, 0.32))
        for y in (y0 + 0.02, 0.33, 1.08, y1 - 0.02):
            vault("platedark", vx, 0.5, 0.91, y - 0.07, y + 0.07)
        vault("side_color", vx, 0.5, 0.925, 0.58, 0.83)
        for y in (y1 + 0.02, y0 - 0.02):
            s = 1 if y > 0 else -1
            box("dark", (vx, y, 0.78), (0.74, 0.1, 0.82))
            for k in (-1, 1):
                box("grey", (vx + 0.17 * k, y + 0.05 * s, 0.76), (0.3, 0.06, 0.74))
            box("lamp_amber", (vx, y + 0.05 * s, 1.24), (0.34, 0.06, 0.07))
    # Vents on the ridges, a stack and a duct in the valley.
    for vx in (-0.92, 0.92):
        for y in (0.05, 1.2):
            cone("roof", (vx, y, 1.44), 0.15, 0.15, 0.22, n=8)
            cone("dark", (vx, y, 1.57), 0.24, 0.1, 0.1, n=8)
    stack(0, 1.36, 0.3, 2.55, 0.19)
    path("copper", [(0, 1.2, 1.12), (0, -0.48, 1.12), (0, -0.62, 0.5)], 0.12, n=8)
    insulator(0.92, y1 - 0.12, 1.4)
    # The shells on their plinth.
    box("platedark", (0, -1.12, 0.36), (3.5, 0.86, 0.26))
    hazard(0, -1.57, 0.4, 3.5, wide=0.08, h=0.16)
    hazard(0, -0.67, 0.5, 3.5, wide=0.08, h=0.05)
    for i in range(4):
        shell(-1.29 + i * 0.86, -1.12, 0.48, 0.33, 1.95, banded=i % 2 == 0)
    # A blast wall at each end of the row.
    for s in (1, -1):
        box("side_color", (1.72 * s, -1.12, 0.62), (0.09, 0.7, 0.44))


def shell(x, y, z, r, h, banded=True):
    """A shell that stands on its base."""
    cone("copper", (x, y, z + 0.05), r * 1.08, r * 1.08, 0.1, n=12)
    cone("brass", (x, y, z + h * 0.32), r, r * 0.96, h * 0.6, n=12)
    cone("copper", (x, y, z + h * 0.6), r * 1.0, r * 1.0, 0.09, n=12)
    tip = "shelltip" if banded else "roof"
    cone(tip, (x, y, z + h * 0.71), r * 0.94, r * 0.72, h * 0.2, n=12)
    cone(tip, (x, y, z + h * 0.88), r * 0.72, r * 0.16, h * 0.16, n=12)
    cone("steel", (x, y, z + h * 0.98), r * 0.18, r * 0.06, h * 0.06, n=8)


# --- Units. Sizes are the ones in the game. What stays within 0.25 m of the middle is the body; arms, packs, tools and
# the gun may reach further. The Worker is a barrel on tracks with two arms, the Combat robot a gun that walks.
@model(None)
def clankers_worker():
    """A barrel on tracks with a pack on its back, a pick in one hand and a claw for a parcel in the other."""
    for s in (1, -1):
        box("dark", (0.13 * s, 0, 0.085), (0.1, 0.33, 0.17), top=0.8)
        for y in (-0.09, 0.0, 0.09):
            limb("steel", (0.17 * s, y, 0.075), (0.198 * s, y, 0.075), 0.045, n=7)
        box("hazard", (0.13 * s, 0, 0.175), (0.085, 0.24, 0.02))
    cone("dark", (0, 0, 0.2), 0.12, 0.12, 0.08, n=8)
    cone("steel", (0, 0, 0.37), 0.165, 0.21, 0.3, n=10)
    cone("platedark", (0, 0, 0.275), 0.187, 0.193, 0.045, n=10)
    cone("platedark", (0, 0, 0.48), 0.222, 0.225, 0.05, n=10)
    cone("side_color", (0, 0, 0.535), 0.235, 0.21, 0.06, n=10)
    cone("roof", (0, 0, 0.575), 0.18, 0.15, 0.04, n=10)
    grille(0, -0.19, 0.39, 0.17, 0.14, 3)
    # A head that looks up from its work, with a lamp on its brow and an aerial.
    head(0, -0.03, 0.585, 0.25)
    box("side_color", (0, -0.02, 0.805), (0.09, 0.2, 0.035), top=0.8)
    limb("dark", (0, -0.13, 0.775), (0, -0.165, 0.775), 0.045, 0.05, n=8)
    ball("glow_pale", (0, -0.165, 0.775), (0.038, 0.02, 0.038), sub=1)
    limb("grey", (0.1, 0.06, 0.76), (0.115, 0.09, 0.96), 0.012, 0.008, n=4)
    ball("glow_amber", (0.115, 0.09, 0.97), 0.024, sub=1)
    # The pack: two cells under a lid with a stripe in the Side's colour, which shows from behind.
    box("platedark", (0, 0.25, 0.42), (0.34, 0.14, 0.3), top=0.92)
    box("roof", (0, 0.25, 0.59), (0.35, 0.17, 0.05), top=0.85)
    box("side_color", (0, 0.25, 0.597), (0.13, 0.175, 0.05), top=0.88)
    for s in (1, -1):
        limb("copper", (0.085 * s, 0.325, 0.3), (0.085 * s, 0.325, 0.54), 0.052, n=8)
        limb("brass", (0.085 * s, 0.325, 0.54), (0.085 * s, 0.325, 0.565), 0.03, n=6)
    box("hazard", (0, 0.325, 0.33), (0.3, 0.12, 0.035))
    # Yellow upper arms, so that it reads as a machine for work.
    for s in (1, -1):
        ball("platedark", (0.265 * s, 0.0, 0.5), 0.075, sub=1)
    path("hazard", [(0.28, 0, 0.5), (0.36, -0.06, 0.4)], 0.05, 0.045)
    path("grey", [(0.36, -0.06, 0.4), (0.3, -0.27, 0.36)], 0.042, 0.036)
    ball("platedark", (0.36, -0.06, 0.4), 0.056, sub=1)
    limb("platedark", (0.31, -0.24, 0.36), (0.292, -0.3, 0.36), 0.065, n=7)
    for dx, dz in ((0.055, 0.04), (-0.055, 0.04), (0.0, -0.06)):
        path("steel", [(0.292 + dx, -0.3, 0.36 + dz), (0.285 + dx * 1.5, -0.37, 0.36 + dz * 1.5), (0.275 + dx * 0.4, -0.43, 0.36 + dz * 0.4)], 0.024, 0.014, n=4)
    path("hazard", [(-0.28, 0, 0.5), (-0.37, -0.04, 0.42)], 0.05, 0.045)
    path("grey", [(-0.37, -0.04, 0.42), (-0.35, -0.22, 0.5)], 0.042, 0.036)
    ball("platedark", (-0.37, -0.04, 0.42), 0.056, sub=1)
    ball("platedark", (-0.35, -0.23, 0.5), 0.06, sub=1)
    # A pick as large as itself, its head across the shaft so that both points show from above.
    limb("roof", (-0.345, -0.18, 0.2), (-0.36, -0.29, 0.86), 0.024, n=5)
    box("platedark", (-0.36, -0.292, 0.86), (0.1, 0.09, 0.09))
    path("steel", [(-0.36, -0.29, 0.875), (-0.24, -0.3, 0.865), (-0.12, -0.31, 0.79)], 0.042, 0.008, n=4)
    path("steel", [(-0.36, -0.29, 0.875), (-0.48, -0.28, 0.865), (-0.58, -0.27, 0.8)], 0.042, 0.03, n=4)


@model(None)
def clankers_combat_robot():
    """A gun on two bent legs. The simulation shoots from the middle, 0.67 m up, so there the barrel lies."""
    for s in (1, -1):
        box("dark", (0.135 * s, -0.045, 0.03), (0.1, 0.2, 0.06), top=0.8)
        box("steel", (0.135 * s, -0.09, 0.065), (0.085, 0.09, 0.04), top=0.8)
        path("grey", [(0.135 * s, -0.01, 0.07), (0.14 * s, 0.12, 0.24), (0.12 * s, 0.0, 0.42)], 0.034, 0.042)
        ball("hazard", (0.14 * s, 0.12, 0.24), 0.056, sub=1)
        limb("copper", (0.105 * s, 0.03, 0.12), (0.11 * s, 0.09, 0.36), 0.018, n=5)
    limb("dark", (-0.16, 0.0, 0.42), (0.16, 0.0, 0.42), 0.07, n=8)
    # The hull: a wedge that points where it shoots, with armoured cheeks.
    extrude("platedark", [(-0.19, 0.5), (-0.1, 0.44), (0.17, 0.44), (0.215, 0.56), (0.19, 0.74), (-0.04, 0.8), (-0.21, 0.66)], -0.115, 0.115)
    for s in (1, -1):
        extrude("steel", [(-0.13, 0.52), (0.1, 0.48), (0.135, 0.58), (0.12, 0.7), (-0.02, 0.75), (-0.14, 0.64)], *sorted((0.11 * s, 0.17 * s)))
        extrude("platedark", [(-0.1, 0.56), (0.08, 0.53), (0.1, 0.6), (0.09, 0.67), (-0.02, 0.705), (-0.105, 0.64)], *sorted((0.165 * s, 0.2 * s)))
        box("side_color", (0.19 * s, -0.005, 0.6), (0.036, 0.17, 0.045), rot=(-0.12, 0, 0))
    # Its roof is an arrow in the Side's colour, known from above.
    solid("side_color", *([(0.0, -0.17, z - 0.03), (0.15, 0.04, z), (0.15, 0.18, z - 0.04), (0.0, 0.13, z - 0.02), (-0.15, 0.18, z - 0.04), (-0.15, 0.04, z)] for z in (0.755, 0.835)))
    cone("roof", (0, 0.045, 0.835), 0.055, 0.045, 0.05, n=8)
    # One eye beside the gun.
    box("dark", (0.078, -0.185, 0.71), (0.075, 0.05, 0.06), rot=(-0.35, 0, 0))
    ball("glow_red", (0.078, -0.21, 0.715), (0.024, 0.016, 0.02), sub=1)
    # The gun.
    limb("dark", (0, -0.16, 0.67), (0, -0.28, 0.67), 0.1, 0.085, n=9)
    limb("grey", (0, -0.26, 0.67), (0, -0.6, 0.67), 0.066, n=8)  # Thick enough to hide the start of a tracer.
    limb("side_color", (0, -0.42, 0.67), (0, -0.49, 0.67), 0.08, n=8)
    limb("black", (0, -0.57, 0.67), (0, -0.7, 0.67), 0.088, 0.08, n=8)
    for z, r in ((0.59, 0.02), (0.75, 0.016)):
        limb("steel", (0, -0.2, z), (0, -0.42, z), r, n=5)
    # Its Ammo: a drum on the left with a belt to the breech, and shells in a rack on its back.
    limb("brass", (0.19, 0.12, 0.7), (0.32, 0.12, 0.7), 0.11, n=10)
    for x in (0.2, 0.31):
        limb("dark", (x - 0.012, 0.12, 0.7), (x + 0.012, 0.12, 0.7), 0.12, n=10)
    path("brass", [(0.25, 0.04, 0.79), (0.2, -0.05, 0.81), (0.1, -0.1, 0.77)], 0.028, n=4)
    box("dark", (-0.02, 0.24, 0.56), (0.22, 0.1, 0.16))
    for x in (-0.09, -0.02, 0.05):
        limb("brass", (x, 0.255, 0.52), (x, 0.255, 0.68), 0.03, n=6)
        limb("shelltip", (x, 0.255, 0.68), (x, 0.255, 0.74), 0.028, 0.006, n=6)
    # An exhaust on the other side.
    path("roof", [(-0.17, 0.12, 0.6), (-0.23, 0.17, 0.62), (-0.23, 0.18, 0.86)], 0.035, n=6)
    limb("black", (-0.23, 0.18, 0.855), (-0.23, 0.18, 0.87), 0.026, n=6)
