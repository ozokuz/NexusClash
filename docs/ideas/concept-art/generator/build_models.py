"""Builds the low-poly concept models: a .glb and a preview render for each.

blender -b --factory-startup --python docs/ideas/concept-art/generator/build_models.py [-- name ...]

It writes new Blender files to out/. rosters.py adds the rest of a Faction's roster to its file.

Models face -Y in Blender, which is +Z in Godot, like the game's Robots.
The material named "side_color" is the part to recolour per Side.
"""

import math
import random
import sys
from pathlib import Path

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
PI = math.pi
MODELS = {}
_mats = {}

COLORS = {
    "side_color": "22c7d6", "white": "f2efe6", "black": "17161c", "dark": "33323d",
    "grey": "8d929c", "steel": "a9bccf", "gold": "e8b23c", "red": "c8402f", "wine": "7a1f3a",
    "brown": "7b4a2b", "fur": "9a6236", "furlight": "c99763", "wood": "a9713f", "woodlight": "d9a86c",
    "bark": "5e4330", "leaf": "5fae4b", "leafdark": "2f7a46", "moss": "6d8f3c", "stone": "7f8791",
    "stonedark": "565c68", "stonelight": "a9afb5", "skin": "e0a985", "skindark": "a56f4e",
    "orange": "e07b2f", "clay": "c4693f", "claydark": "8f4527", "claylight": "e39a68",
    "purple": "6a3fa0", "violet": "2c1a4a", "pink": "e58aa8", "flesh": "b5566a", "fleshdark": "743247",
    "bone": "e6d9b8", "navy": "2b3f6b", "rat": "8a8086", "cloth": "d8c9a4", "teal": "2c7f86",
    "water": "4aa8d8", "demon": "b8342f", "silk": "e9e6f2",
}
GLOW = {"glow_amber": "ffb545", "glow_violet": "b06bff", "glow_green": "9dff7a", "glow_blue": "7fe3ff",
        "glow_red": "ff5533"}
GHOST = {"ghost": "8fdcff"}


def mat(name):
    if name in _mats:
        return _mats[name]
    code = COLORS.get(name) or GLOW.get(name) or GHOST[name]
    rgb = [(int(code[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4)]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n = m.node_tree.nodes["Principled BSDF"]
    n.inputs["Base Color"].default_value = (*rgb, 1)
    n.inputs["Roughness"].default_value = 0.4 if name in ("steel", "gold", "water") else 0.85
    if name in GLOW:
        n.inputs["Emission Color"].default_value = (*rgb, 1)
        n.inputs["Emission Strength"].default_value = 0.75
    if name in GHOST:
        n.inputs["Alpha"].default_value = 0.35 if name in ("ghost", "glass") else 0.62
        n.inputs["Emission Color"].default_value = (*rgb, 1)
        n.inputs["Emission Strength"].default_value = 0.4
    _mats[name] = m
    return m


def model(height):
    """Registers a model. `height` is its final height in metres."""
    def wrap(fn):
        MODELS[fn.__name__] = (fn, height)
        return fn
    return wrap


def _finish(m, loc, rot):
    o = bpy.context.object
    o.location, o.rotation_euler = loc, rot
    o.data.materials.clear()
    o.data.materials.append(mat(m))
    return o


def _twice(fn, mir, loc, rot):
    fn(loc, rot)
    if mir:
        fn((-loc[0], loc[1], loc[2]), (rot[0], -rot[1], -rot[2]))


def box(m, loc, size, rot=(0, 0, 0), top=1.0, mir=False):
    """A box centred on loc. `top` scales its upper face."""
    def one(at, r):
        bpy.ops.mesh.primitive_cube_add(size=1)
        o = _finish(m, at, r)
        for v in o.data.vertices:
            k = top if v.co.z > 0 else 1
            v.co = (v.co.x * size[0] * k, v.co.y * size[1] * k, v.co.z * size[2])
    _twice(one, mir, loc, rot)


def cone(m, loc, r1, r2, h, rot=(0, 0, 0), n=8, mir=False):
    """A cylinder or cone centred on loc: radius r1 below, r2 above."""
    def one(at, r):
        bpy.ops.mesh.primitive_cone_add(vertices=n, radius1=r1, radius2=r2, depth=h)
        _finish(m, at, r)
    _twice(one, mir, loc, rot)


def ball(m, loc, size, rot=(0, 0, 0), sub=2, mir=False):
    size = (size,) * 3 if isinstance(size, (int, float)) else size
    def one(at, r):
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub, radius=1)
        o = _finish(m, at, r)
        for v in o.data.vertices:
            v.co = [v.co[i] * size[i] for i in range(3)]
    _twice(one, mir, loc, rot)


def ring(m, loc, big, small, rot=(0, 0, 0), n=16, mir=False):
    def one(at, r):
        bpy.ops.mesh.primitive_torus_add(major_radius=big, minor_radius=small,
                                         major_segments=n, minor_segments=5)
        _finish(m, at, r)
    _twice(one, mir, loc, rot)


def limb(m, a, b, r1, r2=None, n=6, mir=False):
    """A tapered rod from point a to point b."""
    r2 = r1 if r2 is None else r2
    for s in ((1, -1) if mir else (1,)):
        p, q = Vector((a[0] * s, a[1], a[2])), Vector((b[0] * s, b[1], b[2]))
        bpy.ops.mesh.primitive_cone_add(vertices=n, radius1=r1, radius2=r2, depth=(q - p).length)
        _finish(m, (p + q) / 2, (q - p).to_track_quat("Z", "Y").to_euler())


def path(m, pts, r1, r2=None, n=6, mir=False):
    r2 = r1 if r2 is None else r2
    k = len(pts) - 1
    for i in range(k):
        limb(m, pts[i], pts[i + 1], r1 + (r2 - r1) * i / k, r1 + (r2 - r1) * (i + 1) / k, n, mir)
        if i:
            r = (r1 + (r2 - r1) * i / k) * 1.02
            ball(m, pts[i], r, sub=1, mir=mir)


def shard(m, loc, r, h, rot=(0, 0, 0), n=5):
    """A crystal with a point at both ends."""
    bpy.ops.mesh.primitive_cone_add(vertices=n, radius1=r, radius2=0, depth=h * 0.65)
    o = _finish(m, loc, rot)
    for v in o.data.vertices:
        v.co.z += h * 0.325
    bpy.ops.mesh.primitive_cone_add(vertices=n, radius1=0, radius2=r, depth=h * 0.35)
    o = _finish(m, loc, rot)
    for v in o.data.vertices:
        v.co.z -= h * 0.175


def eyes(m, x, y, z, r):
    ball(m, (x, y, z), r, sub=1, mir=True)


def human(skin, body, legs, left, right, w=1.0, robe=False, sleeves=None, head=0.2, hz=1.68, boots="dark"):
    """A standing figure about 1.9 high. `left` and `right` are hand positions."""
    if robe:
        cone(body, (0, 0, 0.5), 0.42 * w, 0.2 * w, 1.0, n=8)
    else:
        limb(legs, (0.13 * w, 0, 0.8), (0.16 * w, 0, 0.12), 0.12 * w, 0.09 * w, mir=True)
        box(boots, (0.16 * w, -0.05, 0.07), (0.19 * w, 0.32, 0.14), mir=True)
    box(body, (0, 0, 1.1), (0.42 * w, 0.28 * w, 0.62), top=1.25)
    limb(skin, (0, 0, 1.4), (0, 0, 1.55), 0.08 * w)
    ball(skin, (0, -0.02, hz), (head, head, head * 1.12))
    for hand in (left, right):
        s = 1 if hand is left else -1
        sh = (0.3 * w * s, 0, 1.33)
        el = ((sh[0] + hand[0]) / 2 + 0.08 * s, (sh[1] + hand[1]) / 2 + 0.06, (sh[2] + hand[2]) / 2 - 0.06)
        path(sleeves or body, [sh, el, hand], 0.1 * w, 0.075 * w)
        ball(skin, hand, 0.085 * w, sub=1)


# --- Tailwrights --------------------------------------------------------------

def beaver(z=0.0, w=1.0, fur="fur", left=(0.5, -0.35, 0.75), right=(-0.5, -0.35, 0.75)):
    ball(fur, (0, 0, z + 0.62), (0.42 * w, 0.38 * w, 0.5))
    ball("furlight", (0, -0.12 * w, z + 0.58), (0.31 * w, 0.3 * w, 0.4))
    ball(fur, (0, -0.05, z + 1.25), (0.32, 0.31, 0.29))
    ball("furlight", (0, -0.31, z + 1.17), (0.2, 0.15, 0.13))
    ball("black", (0, -0.46, z + 1.23), (0.07, 0.05, 0.05), sub=1)
    box("white", (0, -0.41, z + 1.04), (0.13, 0.05, 0.13))
    eyes("black", 0.14, -0.29, z + 1.34, 0.045)
    ball(fur, (0.24, 0.02, z + 1.48), (0.09, 0.05, 0.09), sub=1, mir=True)
    ball("bark", (0.2 * w, -0.14, z + 0.09), (0.15, 0.25, 0.09), sub=1, mir=True)
    limb(fur, (0.32 * w, -0.02, z + 0.9), left, 0.11, 0.09)
    limb(fur, (-0.32 * w, -0.02, z + 0.9), right, 0.11, 0.09)
    ball("bark", left, 0.1, sub=1)
    ball("bark", right, 0.1, sub=1)
    box("bark", (0, 0.72, z + 0.2), (0.44, 0.78, 0.09), rot=(0.25, 0, 0))
    for i in range(3):
        box("brown", (0, 0.5 + i * 0.2, z + 0.2 + i * 0.05), (0.42, 0.03, 0.05), rot=(0.25, 0, 0))


@model(1.3)
def tailwrights_grandmother_bramble():
    beaver(w=1.12, left=(0.55, -0.36, 0.8), right=(-0.62, -0.3, 0.95))
    cone("side_color", (0, 0, 0.97), 0.5, 0.27, 0.28, n=9)
    box("brown", (0, -0.42, 0.6), (0.5, 0.05, 0.62), rot=(-0.1, 0, 0), top=0.8)
    ring("bark", (0, 0, 0.56), 0.47, 0.045, n=12)
    for x, m_ in ((0.12, "steel"), (0.2, "woodlight"), (-0.16, "steel")):
        limb("wood", (x, -0.48, 0.5), (x, -0.5, 0.66), 0.028, n=5)
        limb(m_, (x, -0.5, 0.66), (x, -0.52, 0.8), 0.022, n=4)
    ball("white", (0, 0.1, 1.52), (0.2, 0.2, 0.11), sub=1)
    ring("gold", (0.14, -0.34, 1.34), 0.085, 0.015, (PI / 2, 0, 0), 10, True)
    limb("woodlight", (-0.62, -0.3, 0.0), (-0.62, -0.3, 1.5), 0.05)
    limb("wood", (-0.62, -0.66, 1.55), (-0.62, 0.09, 1.55), 0.21, n=8)
    for y in (-0.57, 0.0):
        limb("steel", (-0.62, y - 0.035, 1.55), (-0.62, y + 0.035, 1.55), 0.225, n=8)
    for i in range(3):
        box("woodlight" if i % 2 else "wood", (0.12, 0.42 + i * 0.07, 0.98), (0.16, 0.05, 1.0), rot=(0, 0.35 - i * 0.12, 0))
    box("steel", (0.57, -0.62, 0.84), (0.03, 0.5, 0.2), rot=(0.1, 0, 0), top=0.75)
    box("woodlight", (0.57, -0.32, 0.84), (0.07, 0.14, 0.2))


@model(1.35)
def tailwrights_skip_quicktail():
    limb("bark", (-0.95, 0, 0.27), (0.95, 0, 0.27), 0.27, n=10)
    for x in (-0.95, 0.95):
        limb("woodlight", (x - 0.02, 0, 0.27), (x + 0.02, 0, 0.27), 0.23, n=10)
    limb("bark", (-0.5, -0.1, 0.45), (-0.62, -0.28, 0.68), 0.07, 0.05)
    beaver(z=0.45, w=0.8, fur="furlight", left=(0.42, -0.42, 1.55), right=(-0.42, -0.42, 1.15))
    cone("side_color", (0, 0, 1.36), 0.34, 0.22, 0.2, n=9)
    for x in (0.13, -0.13):
        box("side_color", (x, -0.3, 1.18), (0.06, 0.05, 0.42), rot=(-0.15, 0, 0))
    ring("bark", (0, 0, 0.98), 0.34, 0.04, n=10)
    cone("side_color", (0, 0.03, 2.03), 0.24, 0.19, 0.12, n=8)
    limb("woodlight", (-0.72, -0.45, 0.83), (0.75, -0.42, 1.94), 0.04)
    box("steel", (0.62, -0.42, 2.12), (0.34, 0.06, 0.36), rot=(0, -0.65, 0), top=1.5)
    box("dark", (0.72, -0.42, 1.92), (0.16, 0.12, 0.2), rot=(0, -0.65, 0))
    for x, y, r in ((0.7, -0.5, 0.3), (0.35, -0.62, -0.5), (-0.2, -0.55, 0.9), (-0.75, -0.6, 0.1)):
        box("woodlight", (x, y, 0.03), (0.2, 0.08, 0.04), rot=(0, 0, r))


@model(2.3)
def tailwrights_dam():
    box("moss", (0, 0.6, 0.05), (4.4, 1.9, 0.1))
    box("water", (0, -0.95, 0.05), (4.3, 1.3, 0.08))
    for row, z in enumerate((0.3, 0.68, 1.06, 1.44)):
        limb("wood" if row % 2 else "bark", (-2.0, 0.1 + row * 0.05, z), (2.0, 0.1 + row * 0.05, z), 0.21, n=8)
        for s in (1, -1):
            limb("woodlight", (2.0 * s, 0.1 + row * 0.05, z), (2.03 * s, 0.1 + row * 0.05, z), 0.17, n=8)
    for x in (-1.55, -0.5, 0.5, 1.55):
        limb("bark", (x, -0.18, 0), (x, -0.08, 1.95), 0.12, 0.1)
        cone("woodlight", (x, -0.07, 2.05), 0.1, 0, 0.22, n=6)
    for x in (-1.85, -1.1, 0, 1.1, 1.85):
        limb("wood", (x, -0.1, 0.35), (x, -0.95, 0.8), 0.08, 0.075, n=6)
        limb("woodlight", (x, -0.95, 0.8), (x, -1.18, 0.92), 0.075, 0, n=6)
    box("wood", (0, 0.62, 1.42), (4.0, 0.75, 0.1))
    for x in (-1.8, 0, 1.8):
        limb("bark", (x, 0.9, 0), (x, 0.9, 1.4), 0.08)
    for x in (-1.0, 1.0):
        box("side_color", (x, -0.24, 1.2), (0.55, 0.05, 0.85), top=1)
    for x, w in ((-1.0, 0.75), (1.0, 0.75)):
        box("woodlight", (x, 0.2, 1.8), (w, 0.08, 0.5))


@model(2.4)
def tailwrights_workshop():
    box("bark", (0, 0, 0.06), (3.0, 2.5, 0.12))
    for x in (-1.3, 1.3):
        for y in (-0.9, 1.0):
            limb("wood", (x, y, 0.1), (x, y, 1.75 if y < 0 else 2.0), 0.1, 0.09)
    limb("woodlight", (-1.5, -0.9, 1.75), (1.5, -0.9, 1.75), 0.09)
    limb("woodlight", (-1.5, 1.0, 2.0), (1.5, 1.0, 2.0), 0.09)
    box("side_color", (0, -0.55, 2.12), (3.3, 1.45, 0.1), rot=(0.45, 0, 0))
    box("side_color", (0, 0.72, 2.12), (3.3, 1.45, 0.1), rot=(-0.45, 0, 0))
    limb("bark", (-1.75, 0.08, 2.44), (1.75, 0.08, 2.44), 0.09)
    box("wood", (0, 1.0, 0.95), (2.6, 0.1, 1.7))
    box("woodlight", (0.1, -0.45, 0.62), (1.8, 0.6, 0.12))
    for x in (-0.65, 0.85):
        box("bark", (x, -0.45, 0.35), (0.12, 0.5, 0.5))
    limb("bark", (-0.95, -0.45, 0.88), (0.35, -0.45, 0.88), 0.2, n=8)
    limb("woodlight", (0.35, -0.45, 0.88), (0.38, -0.45, 0.88), 0.17, n=8)
    limb("steel", (0.62, -0.48, 0.85), (0.62, -0.42, 0.85), 0.42, n=14)
    for a in range(10):
        t = a * PI / 5
        box("steel", (0.62 + 0.43 * math.cos(t), -0.45, 0.85 + 0.43 * math.sin(t)), (0.1, 0.05, 0.1), rot=(0, -t, 0))
    limb("dark", (0.62, -0.55, 0.85), (0.62, -0.35, 0.85), 0.09)
    for i in range(4):
        box("woodlight" if i % 2 else "wood", (-1.0, -1.35, 0.18 + i * 0.1), (0.95, 0.34 - i * 0.03, 0.08), rot=(0, 0, 0.05 * (i % 3)))
    for x, z in ((1.0, 0.2), (1.36, 0.2), (1.18, 0.48)):
        limb("bark", (x, -1.55, z), (x, -0.95, z), 0.17, n=8)
        limb("woodlight", (x, -1.58, z), (x, -1.55, z), 0.14, n=8)
    ball("glow_amber", (-1.3, -1.02, 1.45), 0.1, sub=1)


# --- Sylvaen ------------------------------------------------------------------

@model(1.4)
def sylvaren_ithrenne_rootspeaker():
    human("skin", "leafdark", "bark", (0.45, -0.3, 1.0), (-0.52, -0.3, 1.15), w=0.9, robe=True)
    for a in range(9):
        t = a * 2 * PI / 9
        box("leaf", (0.36 * math.cos(t), 0.36 * math.sin(t), 0.22), (0.2, 0.05, 0.4), rot=(0.2, 0, t + PI / 2), top=0.3)
    box("side_color", (0, -0.2, 0.85), (0.2, 0.06, 0.95), rot=(-0.17, 0, 0))
    cone("side_color", (0, 0, 1.36), 0.33, 0.13, 0.16, n=8)
    ball("orange", (0, 0.09, 1.7), (0.23, 0.2, 0.27))
    box("orange", (0, 0.22, 1.3), (0.3, 0.08, 0.6), top=1.1)
    cone("skin", (0.27, 0.0, 1.72), 0.05, 0, 0.26, rot=(0, 1.1, 0), n=4, mir=True)
    eyes("glow_green", 0.08, -0.2, 1.7, 0.03)
    path("bark", [(0.12, 0, 1.88), (0.24, 0.02, 2.1), (0.22, 0, 2.36)], 0.04, 0.02, mir=True)
    path("bark", [(0.24, 0.02, 2.1), (0.42, 0, 2.26)], 0.03, 0.015, mir=True)
    for x, z in ((0.23, 2.4), (0.44, 2.3)):
        ball("leaf", (x, 0, z), 0.075, sub=1, mir=True)
    path("bark", [(-0.52, -0.3, 0), (-0.5, -0.3, 1.2), (-0.62, -0.3, 1.85), (-0.45, -0.3, 2.1), (-0.32, -0.3, 1.95)], 0.055, 0.035)
    shard("glow_green", (-0.47, -0.3, 1.85), 0.08, 0.3)
    ball("glow_green", (0.45, -0.32, 1.17), 0.07, sub=1)


@model(1.35)
def sylvaren_caelith_last_arrow():
    human("skin", "leafdark", "brown", (0.62, -0.42, 1.3), (-0.3, -0.35, 1.3), w=0.85)
    cone("side_color", (0, 0.05, 1.42), 0.36, 0.2, 0.24, n=8)
    cone("side_color", (0, 0.05, 1.78), 0.26, 0.05, 0.46, rot=(-0.25, 0, 0), n=7)
    ball("dark", (0, -0.08, 1.69), (0.17, 0.15, 0.17), sub=1)
    eyes("glow_green", 0.07, -0.22, 1.7, 0.03)
    box("side_color", (0, 0.24, 0.92), (0.5, 0.06, 1.0), rot=(0.12, 0, 0), top=0.65)
    path("woodlight", [(0.62, -0.05, 0.35), (0.62, -0.38, 0.75), (0.62, -0.47, 1.3), (0.62, -0.38, 1.85), (0.62, -0.05, 2.25)], 0.035)
    limb("white", (0.62, -0.05, 0.35), (-0.3, -0.33, 1.3), 0.008, n=3)
    limb("white", (0.62, -0.05, 2.25), (-0.3, -0.33, 1.3), 0.008, n=3)
    limb("glow_green", (-0.3, -0.35, 1.3), (0.95, -0.55, 1.3), 0.018, n=4)
    limb("glow_green", (0.95, -0.55, 1.3), (1.12, -0.58, 1.3), 0.06, 0, n=4)
    limb("brown", (0.16, 0.34, 0.95), (-0.2, 0.34, 1.5), 0.1, n=6)
    for i in range(3):
        limb("leaf", (-0.2 - i * 0.03, 0.31 + i * 0.03, 1.5), (-0.3 - i * 0.05, 0.31 + i * 0.03, 1.68), 0.022, n=4)


@model(3.6)
def sylvaren_ancient_hall():
    cone("moss", (0, 0, 0.05), 1.9, 1.75, 0.14, n=12)
    cone("bark", (0, 0, 1.0), 0.85, 0.5, 2.0, n=9)
    for a in range(7):
        t = a * 2 * PI / 7
        path("bark", [(0.6 * math.cos(t), 0.6 * math.sin(t), 0.7), (1.1 * math.cos(t), 1.1 * math.sin(t), 0.25), (1.65 * math.cos(t + .15), 1.65 * math.sin(t + .15), 0.05)], 0.2, 0.05)
    for x, y, z in ((0.85, 0.1, 2.5), (-0.9, 0.2, 2.6), (0.1, 0.6, 2.8)):
        limb("bark", (0, 0, 1.7), (x, y, z), 0.24, 0.12)
    for x, y, z, r, c in ((0, 0, 3.25, 1.0, "leaf"), (1.0, 0.1, 2.75, 0.68, "leafdark"), (-1.05, 0.2, 2.85, 0.72, "leafdark"), (0.1, 0.8, 2.9, 0.75, "leaf"), (0.35, -0.55, 2.95, 0.55, "leaf")):
        ball(c, (x, y, z), (r, r, r * 0.75))
    box("glow_amber", (0, -0.75, 0.5), (0.36, 0.08, 0.75), rot=(0.17, 0, 0), top=0.65)
    ring("side_color", (0, -0.75, 0.62), 0.36, 0.06, (PI / 2 + 0.17, 0, 0), 10)
    for x, y, z in ((0.45, -0.45, 1.35), (-0.4, -0.5, 1.5), (0.1, -0.56, 1.72)):
        ball("glow_amber", (x, y, z), (0.1, 0.07, 0.13), sub=1)
    ring("woodlight", (0, 0, 1.18), 0.92, 0.07, n=14)
    for x in (-1.15, 1.15):
        limb("silk", (x, -0.35, 2.4), (x, -0.35, 2.0), 0.01, n=3)
        ball("glow_green", (x, -0.35, 1.9), 0.11, sub=1)
    box("side_color", (-0.95, -0.72, 1.9), (0.3, 0.03, 0.6), top=1)


# --- Underkarn ----------------------------------------------------------------

def dwarf(body, beard, left, right):
    limb("dark", (0.2, 0, 0.45), (0.22, 0, 0.1), 0.16, 0.14, mir=True)
    box("stonedark", (0.22, -0.06, 0.09), (0.27, 0.42, 0.18), mir=True)
    box(body, (0, 0, 0.75), (0.68, 0.46, 0.68), top=1.2)
    box("brown", (0, 0, 0.5), (0.72, 0.5, 0.12))
    box("gold", (0, -0.26, 0.5), (0.18, 0.05, 0.16))
    ball("skin", (0, -0.08, 1.25), (0.25, 0.24, 0.24))
    ball("skin", (0, -0.33, 1.22), (0.07, 0.08, 0.06), sub=1)
    eyes("black", 0.1, -0.3, 1.31, 0.03)
    if beard:
        cone(beard, (0, -0.27, 0.92), 0.05, 0.27, 0.55, rot=(-0.12, 0, 0), n=7)
    for h in (left, right):
        s = 1 if h is left else -1
        path(body, [(0.42 * s, 0, 1.0), ((0.5 * s + h[0]) / 2 + 0.08 * s, h[1] / 2 + 0.05, (1 + h[2]) / 2), h], 0.16, 0.12)
        ball("brown", h, 0.13, sub=1)


@model(1.2)
def underkarn_thane_brunhild():
    dwarf("steel", None, (0.68, -0.4, 0.75), (-0.68, -0.32, 0.95))
    box("side_color", (0, -0.27, 0.62), (0.36, 0.06, 0.75), rot=(-0.06, 0, 0))
    path("orange", [(0.22, -0.18, 1.2), (0.26, -0.32, 0.95), (0.2, -0.36, 0.6)], 0.085, 0.05, mir=True)
    ring("gold", (0.23, -0.35, 0.72), 0.07, 0.025, n=7, mir=True)
    cone("steel", (0, -0.03, 1.46), 0.29, 0.12, 0.27, n=8)
    ring("gold", (0, -0.03, 1.36), 0.28, 0.035, n=10)
    path("bone", [(0.25, -0.03, 1.45), (0.45, -0.03, 1.55), (0.5, -0.05, 1.78)], 0.075, 0.015, mir=True)
    ball("steel", (0.48, 0, 1.1), (0.23, 0.23, 0.18), sub=1, mir=True)
    limb("brown", (-0.68, -0.32, 0.15), (-0.68, -0.32, 1.65), 0.05)
    box("stonedark", (-0.68, -0.32, 1.72), (0.36, 0.72, 0.38))
    box("glow_blue", (-0.68, -0.32, 1.72), (0.38, 0.36, 0.1))
    limb("side_color", (0.76, -0.5, 0.75), (0.8, -0.58, 0.75), 0.46, n=8)
    limb("gold", (0.79, -0.57, 0.75), (0.84, -0.67, 0.75), 0.17, 0.08, n=8)
    box("wine", (0, 0.32, 0.7), (0.7, 0.06, 0.95), rot=(0.15, 0, 0), top=0.85)


@model(1.15)
def underkarn_old_dregg():
    dwarf("brown", "white", (0.6, -0.42, 0.85), (-0.62, -0.3, 0.9))
    cone("side_color", (0, -0.04, 1.44), 0.3, 0.2, 0.22, n=8)
    limb("glow_amber", (0, -0.24, 1.48), (0, -0.36, 1.48), 0.09)
    ring("gold", (0.1, -0.31, 1.31), 0.08, 0.025, (PI / 2, 0, 0), 8, True)
    limb("wood", (0, 0.45, 0.6), (0, 0.45, 1.25), 0.28, n=9)
    for z in (0.7, 1.15):
        limb("steel", (0, 0.45, z - 0.03), (0, 0.45, z + 0.03), 0.3, n=9)
    path("cloth", [(0, 0.45, 1.25), (0.05, 0.42, 1.48), (0.2, 0.4, 1.58)], 0.02)
    ball("glow_red", (0.22, 0.4, 1.6), 0.05, sub=1)
    limb("woodlight", (-0.62, -0.3, 0.2), (-0.62, -0.3, 1.5), 0.045)
    path("steel", [(-0.62, -0.75, 1.36), (-0.62, -0.5, 1.5), (-0.62, -0.3, 1.52), (-0.62, -0.05, 1.5), (-0.62, 0.15, 1.36)], 0.05, 0.05)
    limb("dark", (0.6, -0.42, 0.85), (0.6, -0.45, 0.68), 0.012, n=4)
    cone("glow_amber", (0.6, -0.45, 0.5), 0.1, 0.1, 0.2, n=6)
    cone("dark", (0.6, -0.45, 0.63), 0.13, 0.05, 0.08, n=6)
    cone("dark", (0.6, -0.45, 0.38), 0.13, 0.13, 0.05, n=6)


@model(2.4)
def underkarn_tunnel_gate():
    ball("stonedark", (0, 0.75, 0.2), (1.9, 1.35, 1.7), sub=2)
    ball("moss", (0.2, 0.95, 0.75), (1.35, 1.0, 1.25), sub=1)
    box("black", (0, -0.42, 0.72), (1.1, 0.5, 1.45))
    box("stonelight", (0.8, -0.55, 0.85), (0.48, 0.65, 1.7), top=0.85, mir=True)
    box("stonelight", (0, -0.55, 1.85), (2.2, 0.75, 0.42), top=0.9)
    box("stone", (0, -0.55, 2.18), (1.3, 0.6, 0.28), top=0.7)
    box("side_color", (0, -0.95, 1.85), (0.75, 0.05, 0.26))
    box("side_color", (0.8, -0.9, 0.9), (0.26, 0.06, 0.95), rot=(-0.06, 0, 0), mir=True)
    box("gold", (0.8, -0.93, 1.05), (0.16, 0.06, 0.16), rot=(0, PI / 4, 0), mir=True)
    for i in range(3):
        box("stone", (0, -1.0 - i * 0.24, 0.17 - i * 0.055), (1.5 + i * 0.2, 0.26, 0.24 - i * 0.05))
    for i in range(2):
        ball("glow_amber", (0.42 - i * 0.84, -0.72, 1.25), 0.1, sub=1)
    limb("steel", (0.18, -0.65, 0.08), (0.18, -1.7, 0.08), 0.03, n=4, mir=True)
    for x, y, r in ((1.6, -0.6, 0.32), (-1.65, -0.45, 0.38), (-1.35, -0.95, 0.2)):
        ball("stone", (x, y, r * 0.6), r, sub=1)
    shard("glow_blue", (1.45, 0.1, 0.9), 0.12, 0.55, (0.2, 0.6, 0))
    shard("glow_blue", (1.2, 0.2, 1.2), 0.1, 0.4, (0.1, 0.4, 0))


# --- Torrin -------------------------------------------------------------------

@model(2.5)
def torrin_mount_aldra():
    box("stonedark", (0.2, 0, 0.42), (0.3, 0.36, 0.85), rot=(0, -0.05, 0), top=0.85, mir=True)
    box("stone", (0, 0, 1.35), (0.66, 0.5, 1.15), top=1.2)
    box("stonelight", (0.12, -0.22, 1.5), (0.4, 0.14, 0.7), rot=(0, 0.12, 0), top=0.8)
    box("stone", (0, -0.05, 2.2), (0.42, 0.42, 0.62), top=0.8)
    box("stonedark", (0, -0.22, 2.36), (0.42, 0.14, 0.12))
    eyes("glow_amber", 0.1, -0.27, 2.25, 0.05)
    box("stonelight", (0, -0.28, 2.12), (0.1, 0.12, 0.22), top=0.6)
    for s in (1, -1):
        box("stonedark", (0.52 * s, 0, 1.72), (0.3, 0.38, 0.44), rot=(0, 0.2 * s, 0))
        box("stone", (0.6 * s, -0.06, 1.2), (0.22, 0.26, 0.62), rot=(0.1, 0, 0), top=1.1)
        box("stonedark", (0.62 * s, -0.12, 0.72), (0.3, 0.32, 0.42), rot=(0.1, 0, 0), top=0.9)
    box("moss", (0, 0.02, 1.95), (0.84, 0.56, 0.1), top=0.8)
    box("moss", (0.52, 0, 1.98), (0.3, 0.38, 0.07), rot=(0, 0.2, 0), mir=True)
    path("bark", [(0.02, 0, 2.5), (0.06, 0, 2.8), (0.0, 0, 3.0)], 0.05, 0.03)
    ball("leaf", (0, 0, 3.12), (0.36, 0.34, 0.26), sub=1)
    ball("leafdark", (0.2, 0.05, 2.98), (0.2, 0.2, 0.15), sub=1)
    box("side_color", (0, -0.28, 1.12), (0.3, 0.06, 0.5), top=1.2)
    ring("side_color", (0.6, -0.06, 1.2), 0.2, 0.045, n=8, mir=True)


@model(0.95)
def torrin_pebble():
    ball("stonelight", (0, 0, 0.62), (0.46, 0.4, 0.42), sub=1)
    ball("stone", (0.22, -0.02, 0.15), (0.17, 0.2, 0.17), sub=1, mir=True)
    limb("stone", (0.4, 0, 0.72), (0.66, -0.12, 1.08), 0.12, 0.1)
    ball("stonedark", (0.69, -0.13, 1.16), 0.15, sub=1)
    limb("stone", (-0.4, 0, 0.7), (-0.6, -0.25, 0.42), 0.12, 0.1)
    ball("stonedark", (-0.62, -0.28, 0.36), 0.15, sub=1)
    eyes("glow_amber", 0.15, -0.36, 0.74, 0.075)
    box("dark", (0, -0.4, 0.53), (0.2, 0.05, 0.07))
    box("white", (0.04, -0.42, 0.55), (0.06, 0.04, 0.05))
    ring("side_color", (0, 0, 0.4), 0.42, 0.06, n=10)
    box("side_color", (0.2, -0.42, 0.3), (0.14, 0.04, 0.26), rot=(0.2, 0, 0.3))
    limb("leafdark", (0, 0, 1.0), (0.03, 0, 1.22), 0.025, n=4)
    ball("leaf", (0.12, 0, 1.25), (0.13, 0.06, 0.04), (0, -0.4, 0), sub=1)
    ball("leaf", (-0.07, 0, 1.27), (0.12, 0.06, 0.04), (0, 0.5, 0), sub=1)
    ball("stone", (0.75, -0.18, 1.42), (0.17, 0.15, 0.08), sub=1)


@model(2.3)
def torrin_seated_giant():
    cone("moss", (0, 0, 0.03), 1.75, 1.7, 0.08, n=14)
    for a in range(9):
        t = a * 2 * PI / 9 + 0.35
        if abs(math.sin(t) + 1) > 0.25:
            h = 0.7 + 0.25 * (a % 3)
            box("stonelight" if a % 2 else "stone", (1.5 * math.cos(t), 1.5 * math.sin(t), h / 2), (0.32, 0.22, h), rot=(0, 0.06 * (a % 3 - 1), t + PI / 2), top=0.8)
    box("stone", (0, 0.25, 0.95), (0.95, 0.65, 1.2), top=1.12)
    box("stone", (0, 0.1, 1.85), (0.55, 0.52, 0.6), rot=(0.15, 0, 0), top=0.8)
    box("stonedark", (0, -0.16, 1.98), (0.52, 0.14, 0.1))
    eyes("glow_amber", 0.13, -0.2, 1.87, 0.04)
    for s in (1, -1):
        box("stonedark", (0.42 * s, -0.4, 0.35), (0.38, 0.95, 0.4), rot=(0, 0, 0.25 * s))
        box("stonedark", (0.62 * s, 0.15, 1.3), (0.34, 0.42, 0.5))
        box("stone", (0.62 * s, -0.2, 0.92), (0.26, 0.7, 0.3), rot=(0.55, 0, 0))
        box("stonedark", (0.45 * s, -0.55, 0.72), (0.32, 0.32, 0.28))
    box("moss", (0, 0.27, 1.57), (1.1, 0.72, 0.1), top=0.8)
    ball("orange", (0, -0.75, 0.85), (0.32, 0.28, 0.28), sub=1)
    shard("glow_amber", (0.1, -0.78, 1.0), 0.09, 0.4, (0, 0.3, 0))
    shard("glow_amber", (-0.13, -0.72, 1.02), 0.08, 0.32, (0, -0.4, 0))
    box("side_color", (0, -0.12, 1.2), (0.45, 0.08, 0.45))
    limb("bark", (0.1, 0.1, 2.1), (0.15, 0.1, 2.4), 0.05)
    ball("leaf", (0.15, 0.1, 2.52), (0.34, 0.3, 0.22), sub=1)


# --- Silkbound ----------------------------------------------------------------

def spider_legs(m, z, reach, knee, r, front=-0.1):
    for i, a in enumerate((-0.95, -0.35, 0.3, 0.95)):
        x, y = math.cos(a), math.sin(a)
        path(m, [(0.15, front + i * 0.09, z), (reach * 0.55 * x, front + reach * 0.6 * y, knee), (reach * x, front + reach * y * 1.1, 0.02)], r, r * 0.35, n=5, mir=True)


@model(1.45)
def silkbound_matriarch_velisse():
    ball("violet", (0, 0.75, 0.85), (0.5, 0.65, 0.48))
    for y, s in ((0.6, 0.16), (0.9, 0.13)):
        shard("side_color", (0, y, 1.3), s, 0.14, n=4)
    ball("dark", (0, 0.05, 0.68), (0.28, 0.32, 0.22))
    spider_legs("dark", 0.68, 1.15, 1.1, 0.07)
    limb("violet", (0, -0.05, 0.75), (0, -0.08, 1.3), 0.15, 0.2)
    cone("side_color", (0, -0.08, 1.42), 0.29, 0.13, 0.2, n=8)
    ball("silk", (0, -0.12, 1.7), (0.17, 0.17, 0.2))
    ball("black", (0, -0.03, 1.77), (0.19, 0.17, 0.2))
    eyes("glow_red", 0.07, -0.28, 1.73, 0.028)
    eyes("glow_red", 0.11, -0.24, 1.8, 0.018)
    for i, h in enumerate((0.3, 0.38, 0.3)):
        cone("gold", ((i - 1) * 0.13, -0.06, 1.98 + h / 4), 0.045, 0, h, rot=(0, (i - 1) * 0.35, 0), n=4)
    path("violet", [(0.24, -0.08, 1.33), (0.5, -0.2, 1.15), (0.52, -0.5, 1.35)], 0.06, 0.04, mir=True)
    ball("silk", (0.52, -0.54, 1.37), 0.05, sub=1, mir=True)
    for i in range(3):
        limb("silk", (0.52, -0.54, 1.3 + i * 0.05), (-0.52, -0.54, 1.42 - i * 0.05), 0.008, n=3)


@model(1.5)
def silkbound_dapper_longlegs():
    spider_legs("dark", 1.0, 1.0, 1.75, 0.04)
    ball("dark", (0, 0.35, 1.05), (0.28, 0.36, 0.27))
    box("white", (0, -0.15, 1.18), (0.26, 0.24, 0.5), top=1.15)
    box("side_color", (0.12, -0.17, 1.17), (0.16, 0.28, 0.52), rot=(0, 0.1, 0), mir=True)
    box("wine", (0.06, -0.31, 1.4), (0.11, 0.05, 0.09), rot=(0, 0.3, 0), mir=True)
    ball("dark", (0, -0.17, 1.65), (0.2, 0.19, 0.2))
    eyes("white", 0.08, -0.33, 1.68, 0.045)
    ring("gold", (0.08, -0.37, 1.68), 0.06, 0.012, (PI / 2, 0, 0), 10)
    path("white", [(0.02, -0.37, 1.57), (0.12, -0.38, 1.54), (0.18, -0.36, 1.6)], 0.022, 0.01, mir=True)
    cone("black", (0, -0.15, 1.82), 0.29, 0.29, 0.035, n=10)
    cone("black", (0, -0.15, 2.03), 0.17, 0.2, 0.4, n=10)
    cone("side_color", (0, -0.15, 1.88), 0.18, 0.183, 0.07, n=10)
    path("dark", [(-0.2, -0.17, 1.35), (-0.45, -0.3, 1.2), (-0.5, -0.55, 1.35)], 0.045, 0.035)
    path("dark", [(0.2, -0.17, 1.35), (0.42, -0.35, 1.15), (0.2, -0.45, 1.1)], 0.045, 0.035)
    limb("bark", (-0.5, -0.7, 0.85), (-0.5, -0.5, 1.6), 0.025)
    ball("gold", (-0.5, -0.49, 1.64), 0.05, sub=1)


@model(3.0)
def silkbound_spindle():
    cone("stonedark", (0, 0, 0.12), 0.95, 0.85, 0.24, n=8)
    for a in range(6):
        t = a * PI / 3 + PI / 6
        path("dark", [(0.9 * math.cos(t), 0.9 * math.sin(t), 0.1), (0.62 * math.cos(t), 0.62 * math.sin(t), 1.1), (0.14 * math.cos(t), 0.14 * math.sin(t), 2.0)], 0.09, 0.05, n=5)
    for z, r in ((0.5, 0.78), (0.95, 0.67), (1.4, 0.45)):
        ring("silk", (0, 0, z), r, 0.02, n=6)
    ball("silk", (0, 0, 0.85), (0.38, 0.38, 0.55))
    limb("wood", (0, 0, 1.9), (0, 0, 2.8), 0.1, 0.07)
    limb("silk", (0, 0, 2.1), (0, 0, 2.5), 0.3, 0.3, n=9)
    for z in (2.06, 2.54):
        limb("side_color", (0, 0, z - 0.04), (0, 0, z + 0.04), 0.42, n=9)
    shard("glow_violet", (0, 0, 2.95), 0.12, 0.45)
    pts = [(0.3, 0, 2.35), (1.2, -0.1, 2.2), (2.2, -0.2, 2.2), (3.0, -0.3, 2.35)]
    for i in range(3):
        limb("silk", pts[i], pts[i + 1], 0.03, n=4)
    limb("silk", (1.6, -0.14, 2.2), (1.6, -0.14, 1.95), 0.015, n=3)
    ball("violet", (1.6, -0.1, 1.72), (0.17, 0.22, 0.2), sub=1)
    ball("dark", (1.6, -0.32, 1.72), 0.12, sub=1)
    for s in (1, -1):
        for y in (-0.3, -0.15, 0.0):
            path("dark", [(1.6, y, 1.75), (1.6 + 0.28 * s, y, 1.92), (1.6 + 0.36 * s, y, 1.6)], 0.02, 0.01, n=4)


# --- Ratline Union ------------------------------------------------------------

def rat(body, legs, left, right, w=1.0):
    human("rat", body, legs, left, right, w=w, hz=1.64, head=0.19)
    limb("rat", (0, -0.1, 1.62), (0, -0.42, 1.55), 0.15, 0.05, n=7)
    ball("pink", (0, -0.44, 1.56), 0.045, sub=1)
    box("white", (0, -0.36, 1.46), (0.06, 0.03, 0.08))
    limb("rat", (0.17, 0.05, 1.78), (0.21, 0.02, 1.8), 0.15, n=9, mir=True)
    limb("pink", (0.175, 0.03, 1.785), (0.2, 0.0, 1.8), 0.1, n=9, mir=True)
    eyes("black", 0.09, -0.21, 1.7, 0.032)
    path("pink", [(0, 0.12, 0.8), (0.1, 0.5, 0.45), (0.3, 0.8, 0.3), (0.55, 0.85, 0.42)], 0.05, 0.015)


@model(1.2)
def ratline_conductor_marguerite():
    rat("navy", "dark", (0.45, -0.38, 1.0), (-0.55, -0.2, 1.78), w=0.95)
    cone("navy", (0, 0, 0.8), 0.33, 0.22, 0.4, n=8)
    for z in (0.95, 1.1, 1.25):
        ball("gold", (0.09, -0.19, z), 0.03, sub=1, mir=True)
    cone("navy", (0, 0, 1.88), 0.17, 0.23, 0.16, n=9)
    cone("side_color", (0, 0, 1.82), 0.185, 0.19, 0.06, n=9)
    box("black", (0, -0.2, 1.8), (0.26, 0.16, 0.025), rot=(0.2, 0, 0))
    box("side_color", (0.3, 0, 1.4), (0.18, 0.22, 0.05), mir=True)
    limb("woodlight", (-0.55, -0.2, 1.6), (-0.55, -0.2, 2.4), 0.02)
    box("side_color", (-0.79, -0.2, 2.22), (0.46, 0.02, 0.32), rot=(0, 0.1, 0))
    limb("gold", (0.45, -0.43, 1.05), (0.45, -0.48, 1.05), 0.12, n=10)
    limb("white", (0.45, -0.475, 1.05), (0.45, -0.487, 1.05), 0.095, n=10)
    path("gold", [(0.45, -0.42, 0.95), (0.3, -0.32, 0.82), (0.1, -0.22, 0.95)], 0.012)


@model(1.3)
def ratline_big_tony():
    rat("brown", "navy", (0.6, -0.3, 0.95), (-0.62, -0.32, 1.1), w=1.4)
    box("side_color", (0, -0.2, 1.18), (0.15, 0.06, 0.46), top=1.6)
    for s in (0.13, -0.05):
        path("pink", [(0, 0.15, 0.8), (-0.2 - s, 0.55, 0.5 + s), (-0.55 - s, 0.75, 0.55 + s * 2)], 0.05, 0.015)
    cone("dark", (0, -0.02, 1.86), 0.25, 0.17, 0.1, n=9)
    box("dark", (0, -0.23, 1.8), (0.24, 0.16, 0.03), rot=(0.2, 0, 0))
    limb("woodlight", (-0.62, -0.32, 0.1), (-0.62, -0.32, 2.3), 0.04)
    box("cloth", (-0.62, -0.38, 2.15), (0.85, 0.06, 0.58))
    for x in (-0.84, -0.62, -0.4):
        box("red", (x, -0.42, 2.22), (0.07, 0.03, 0.28), top=1.5)
        box("red", (x, -0.42, 2.0), (0.08, 0.03, 0.08))
    for i in range(4):
        cone("steel", (-0.95 + i * 0.22, -0.36, 2.52), 0.035, 0, 0.18, n=4)
    ring("steel", (0.6, -0.33, 0.8), 0.17, 0.045, (PI / 2, 0, 0), 9)
    box("steel", (0.6, -0.33, 0.6), (0.14, 0.07, 0.16))


@model(2.0)
def ratline_halt_and_engine():
    box("stone", (0, 0.9, 0.12), (3.6, 1.0, 0.24))
    box("wood", (0, 1.25, 0.85), (2.0, 0.6, 1.2))
    box("side_color", (0, 1.1, 1.6), (2.6, 1.3, 0.22), rot=(0.12, 0, 0), top=0.9)
    limb("bark", (1.1, 0.6, 0.2), (1.1, 0.6, 1.55), 0.05, mir=True)
    box("glow_amber", (0.55, 0.94, 0.95), (0.34, 0.04, 0.4), mir=True)
    limb("stonelight", (1.55, 1.1, 0.2), (1.55, 1.1, 2.0), 0.13, 0.11, n=8)
    limb("white", (1.55, 0.93, 2.05), (1.55, 1.27, 2.05), 0.28, n=10)
    limb("dark", (1.55, 0.92, 2.05), (1.55, 0.92, 2.22), 0.02, n=4)
    limb("dark", (1.55, 0.92, 2.05), (1.66, 0.92, 2.05), 0.02, n=4)
    for i in range(12):
        box("bark", (-2.1 + i * 0.38, -0.35, 0.04), (0.16, 0.95, 0.08))
    limb("steel", (-2.3, -0.65, 0.12), (2.3, -0.65, 0.12), 0.035, n=4)
    limb("steel", (-2.3, -0.05, 0.12), (2.3, -0.05, 0.12), 0.035, n=4)
    box("dark", (-0.1, -0.35, 0.38), (1.9, 0.58, 0.14))
    limb("teal", (-0.95, -0.35, 0.72), (0.3, -0.35, 0.72), 0.3, n=9)
    limb("gold", (-0.98, -0.35, 0.72), (-0.9, -0.35, 0.72), 0.31, n=9)
    box("side_color", (0.55, -0.35, 0.88), (0.6, 0.62, 0.95))
    box("dark", (0.55, -0.35, 1.4), (0.76, 0.74, 0.08))
    box("glow_amber", (0.55, -0.67, 1.08), (0.3, 0.03, 0.26))
    cone("dark", (-0.65, -0.35, 1.18), 0.08, 0.15, 0.4, n=8)
    ball("gold", (-0.15, -0.35, 1.05), 0.12, sub=1)
    ball("glow_amber", (-1.02, -0.35, 0.95), 0.08, sub=1)
    for x in (-0.75, -0.2, 0.5):
        for y in (-0.66, -0.04):
            limb("red", (x, y - 0.03, 0.29), (x, y + 0.03, 0.29), 0.2, n=10)
    cone("red", (-1.12, -0.35, 0.24), 0.3, 0.12, 0.3, n=4)
    for x, z, r in ((-0.62, 1.55, 0.16), (-0.45, 1.8, 0.21), (-0.2, 2.05, 0.25)):
        ball("white", (x, -0.35, z), r, sub=1)


# --- Nullborn -----------------------------------------------------------------

@model(1.7)
def nullborn_the_unmaker():
    ball("black", (0, 0, 1.35), 0.38)
    ring("glow_violet", (0, 0, 1.35), 0.6, 0.035, (1.2, 0.3, 0), 24)
    ring("purple", (0, 0, 1.35), 0.78, 0.05, (1.2, 0.3, 0), 24)
    shard("violet", (0, 0.05, 0.55), 0.3, 0.9, (PI, 0, 0))
    for a in range(6):
        t = a * PI / 3 + 0.3
        shard("violet" if a % 2 else "black", (0.36 * math.cos(t), 0.36 * math.sin(t), 0.6 + 0.07 * (a % 3)), 0.11, 0.7, (PI + 0.25 * math.sin(t), -0.25 * math.cos(t), 0))
    for s in (1, -1):
        shard("black", (0.62 * s, -0.05, 1.7), 0.18, 0.7, (0, 0.6 * s, 0))
        shard("violet", (0.92 * s, -0.2, 1.05), 0.13, 0.7, (PI - 0.3, 0.2 * s, 0))
        for i in range(3):
            shard("glow_violet", (0.92 * s + (i - 1) * 0.09, -0.32, 0.6), 0.03, 0.25, (PI - 0.2, 0, 0), 4)
    ball("glow_violet", (0, -0.33, 1.4), (0.09, 0.09, 0.16), sub=1)
    for i in range(5):
        shard("side_color", ((i - 2) * 0.2, 0.12, 1.92 - abs(i - 2) * 0.09), 0.055, 0.42, (0, (i - 2) * 0.25, 0), 4)
    for a in range(5):
        t = a * 2 * PI / 5
        ball("stone", (0.95 * math.cos(t), 0.95 * math.sin(t), 0.25 + 0.12 * (a % 2)), 0.09, sub=1)


@model(1.05)
def nullborn_little_nothing():
    cone("purple", (0, 0, 0.02), 0.62, 0.55, 0.05, n=14)
    cone("black", (0, 0, 0.04), 0.48, 0.45, 0.05, n=14)
    cone("violet", (0, 0, 0.55), 0.34, 0.15, 0.62, n=8)
    limb("black", (0.1, 0, 0.3), (0.12, 0, 0.05), 0.07, mir=True)
    ball("black", (0, -0.02, 1.08), (0.29, 0.27, 0.28))
    eyes("glow_violet", 0.11, -0.25, 1.1, 0.055)
    path("black", [(0.15, 0, 0.78), (0.36, -0.08, 0.82), (0.48, -0.12, 1.05)], 0.055, 0.045)
    path("black", [(-0.15, 0, 0.78), (-0.33, -0.12, 0.62), (-0.42, -0.16, 0.45)], 0.055, 0.045)
    box("side_color", (0, 0, 0.84), (0.34, 0.3, 0.09))
    box("side_color", (0.13, 0.16, 0.66), (0.1, 0.04, 0.34), rot=(0.2, 0, 0.2))
    path("silk", [(0.48, -0.12, 1.05), (0.53, -0.12, 1.4), (0.46, -0.12, 1.65)], 0.01, n=3)
    ball("black", (0.46, -0.12, 1.93), (0.24, 0.24, 0.28))
    ring("glow_violet", (0.46, -0.12, 1.93), 0.29, 0.02, (PI / 2, 0, 0), 18)
    ball("fur", (-0.44, -0.18, 0.32), (0.09, 0.08, 0.11), sub=1)
    ball("fur", (-0.44, -0.2, 0.47), 0.075, sub=1)
    ball("fur", (-0.38, -0.19, 0.55), 0.03, sub=1)
    ball("fur", (-0.5, -0.19, 0.55), 0.03, sub=1)


@model(1.9)
def nullborn_devoured_deposit():
    cone("stonedark", (0, 0, 0.03), 1.75, 1.6, 0.08, n=11)
    cone("purple", (0, 0, 0.06), 1.3, 1.25, 0.06, n=13)
    cone("black", (0, 0, 0.08), 1.12, 1.1, 0.06, n=13)
    for a in range(8):
        t = a * PI / 4 + 0.2
        shard("violet" if a % 2 else "black", (1.3 * math.cos(t), 1.3 * math.sin(t), 0.35), 0.16, 0.85 + 0.3 * (a % 3), (-0.45 * math.sin(t), 0.45 * math.cos(t), 0))
    for a in range(3):
        t = a * 2 * PI / 3 + 0.9
        shard("side_color", (1.05 * math.cos(t), 1.05 * math.sin(t), 0.3), 0.09, 0.6, (-0.3 * math.sin(t), 0.3 * math.cos(t), 0))
    shard("glow_violet", (0, 0, 1.15), 0.24, 1.1)
    ring("glow_violet", (0, 0, 0.75), 0.6, 0.025, (0.2, 0.1, 0), 20)
    for x, y, z, r in ((0.55, -0.35, 1.0, 0.16), (-0.6, -0.1, 1.3, 0.13), (-0.25, 0.45, 1.6, 0.1), (0.4, 0.3, 1.75, 0.08)):
        ball("orange", (x, y, z), r, sub=1)
        ball("stone", (x + r, y, z - r), r * 0.7, sub=1)


# --- The Monoliths ------------------------------------------------------------

@model(4.2)
def monoliths_the_strider():
    for sx, sy, ky in ((0.55, -0.5, -1.0), (0.6, 0.5, 1.05)):
        path("fleshdark", [(sx * 0.7, sy * 0.7, 3.0), (sx * 2.0, ky, 3.45), (sx * 1.7, ky * 1.1, 1.6), (sx * 1.85, ky * 1.05, 0.08)], 0.2, 0.09, mir=True)
        ball("bone", (sx * 2.0, ky, 3.5), 0.2, sub=1, mir=True)
        cone("bone", (sx * 1.85, ky * 1.05, 0.12), 0.2, 0.08, 0.24, n=6, mir=True)
    ball("flesh", (0, 0, 3.05), (0.85, 1.15, 0.62))
    ball("fleshdark", (0, 0.05, 2.75), (0.6, 0.85, 0.5))
    for y, h in ((-0.6, 0.75), (-0.1, 1.05), (0.4, 0.85), (0.8, 0.55)):
        box("stone", (0, y, 3.55 + h / 3), (0.42, 0.26, h), rot=(-0.15, 0, 0), top=0.6)
        box("side_color", (0, y - 0.14, 3.55 + h / 3), (0.16, 0.05, h * 0.55), rot=(-0.15, 0, 0))
        box("stonedark", (0.45, y + 0.05, 3.45), (0.24, 0.24, h * 0.6), rot=(0, 0.35, 0), top=0.6, mir=True)
    limb("flesh", (0, -0.9, 3.0), (0, -1.45, 2.65), 0.4, 0.3, n=8)
    ball("fleshdark", (0, -1.6, 2.55), (0.36, 0.42, 0.32))
    ball("glow_amber", (0, -1.93, 2.65), 0.14, sub=1)
    eyes("glow_amber", 0.22, -1.86, 2.7, 0.07)
    path("bone", [(0.2, -1.8, 2.38), (0.3, -2.1, 2.2), (0.12, -2.25, 2.05)], 0.08, 0.02, mir=True)
    ball("glow_red", (0, 0, 2.32), (0.26, 0.3, 0.26), sub=1)
    path("fleshdark", [(0.35, 0, 2.6), (0.32, 0, 2.2), (0.05, 0, 2.05)], 0.05, 0.03, mir=True)


@model(3.8)
def monoliths_the_cradle():
    cone("stonedark", (0, 0, 0.1), 2.0, 1.8, 0.22, n=9)
    box("stone", (0, 0.15, 1.9), (1.05, 0.8, 3.6), top=0.6)
    box("stonedark", (0, -0.27, 1.7), (0.55, 0.3, 2.7), top=0.6)
    box("side_color", (0, -0.4, 2.75), (0.2, 0.1, 0.9))
    ball("glow_red", (0, -0.5, 1.55), (0.3, 0.2, 0.38), sub=2)
    for a, z in ((0.5, 2.0), (-0.4, 2.1), (0.8, 1.1), (-0.9, 1.0)):
        limb("fleshdark", (0, -0.5, 1.55), (a, -0.3, z), 0.06, 0.03, mir=False)
    for x, y, z, r in ((0.75, -0.1, 1.3, 0.42), (-0.7, -0.05, 2.0, 0.36), (0.5, 0.1, 2.6, 0.27)):
        ball("flesh", (x, y, z), (r, r, r * 1.1))
        ring("fleshdark", (x * 1.05, y - r * 0.85, z), r * 0.4, 0.05, (PI / 2, 0, 0), 9)
        ball("glow_amber", (x * 1.05, y - r * 0.85, z), r * 0.3, sub=1)
    for i in range(3):
        path("bone", [(-0.45, 0.1, 0.8 + i * 0.35), (-1.0, -0.2, 0.9 + i * 0.35), (-0.75, -0.75, 0.8 + i * 0.35)], 0.07, 0.02)
    for a in range(7):
        t = a * 2 * PI / 7 + 0.2
        path("fleshdark", [(0.5 * math.cos(t), 0.5 * math.sin(t), 0.7), (1.15 * math.cos(t), 1.15 * math.sin(t), 0.35), (1.8 * math.cos(t + .2), 1.8 * math.sin(t + .2), 0.15)], 0.18, 0.05)
    for x, y in ((1.35, -0.8), (-1.25, -0.95), (-1.5, 0.3)):
        ball("bone", (x, y, 0.42), (0.2, 0.2, 0.28), sub=1)


@model(1.35)
def monoliths_the_rider():
    human("skindark", "cloth", "fleshdark", (0.42, -0.35, 1.05), (-0.55, -0.3, 1.2), w=0.92)
    cone("side_color", (0, 0.03, 1.4), 0.36, 0.18, 0.24, n=8)
    cone("cloth", (0, 0, 0.72), 0.34, 0.2, 0.45, n=7)
    ball("bone", (0, -0.05, 1.72), (0.22, 0.25, 0.22), sub=1)
    box("bone", (0, -0.25, 1.62), (0.2, 0.16, 0.2), top=1.25)
    eyes("glow_amber", 0.085, -0.27, 1.73, 0.035)
    path("bone", [(0.16, 0, 1.85), (0.34, 0.1, 2.0), (0.32, -0.02, 2.22)], 0.045, 0.012, mir=True)
    limb("bark", (-0.55, -0.3, 0.05), (-0.55, -0.3, 2.1), 0.035)
    path("bone", [(-0.55, -0.3, 2.05), (-0.4, -0.35, 2.28), (-0.62, -0.42, 2.45)], 0.05, 0.01)
    ball("glow_red", (-0.55, -0.3, 2.05), 0.07, sub=1)
    ball("flesh", (0.42, -0.4, 1.15), (0.12, 0.12, 0.14), sub=1)
    path("fleshdark", [(0.42, -0.38, 1.05), (0.3, -0.3, 0.85), (0.12, -0.2, 0.95)], 0.03, 0.02)
    box("fleshdark", (0, 0.26, 0.95), (0.55, 0.05, 1.0), rot=(0.12, 0, 0), top=0.7)


@model(1.2)
def monoliths_the_hatchling():
    for y, k in ((-0.28, -0.42), (0.3, 0.5)):
        path("fleshdark", [(0.25, y, 0.75), (0.62, k, 0.85), (0.58, k, 0.05)], 0.1, 0.055, mir=True)
        ball("bone", (0.58, k - 0.03, 0.06), (0.1, 0.13, 0.07), sub=1, mir=True)
    ball("flesh", (0, 0.05, 0.75), (0.42, 0.52, 0.36))
    ball("flesh", (0, -0.52, 0.95), (0.33, 0.32, 0.3))
    ball("glow_amber", (0, -0.8, 1.02), 0.13, sub=2)
    ball("black", (0, -0.91, 1.03), 0.05, sub=1)
    eyes("glow_amber", 0.2, -0.75, 1.12, 0.06)
    box("fleshdark", (0, -0.78, 0.8), (0.3, 0.12, 0.05))
    box("bone", (0.08, -0.84, 0.84), (0.05, 0.04, 0.08), mir=True)
    for y, h in ((-0.1, 0.32), (0.18, 0.42), (0.42, 0.26)):
        box("stone", (0, y, 1.08 + h / 4), (0.2, 0.13, h), rot=(-0.15, 0, 0), top=0.55)
        box("side_color", (0, y - 0.07, 1.08 + h / 4), (0.08, 0.03, h * 0.5), rot=(-0.15, 0, 0))
    cone("bone", (0.02, -0.45, 1.3), 0.23, 0.08, 0.17, rot=(-0.2, 0.2, 0), n=7)
    path("fleshdark", [(0, 0.5, 0.75), (0, 0.8, 0.8), (0.12, 0.95, 1.05)], 0.1, 0.03)


# --- Afterimage ---------------------------------------------------------------

def anya(coat, hair, dx=0.0, dy=0.0, ghost=False, pose=0):
    left, right = (((0.42, -0.4, 1.15), (-0.45, -0.4, 1.05)), ((0.6, -0.1, 1.7), (-0.5, -0.35, 1.0)))[pose]
    before = set(bpy.context.scene.objects)
    human("skin", coat, "dark", left, right, w=0.88, head=0.18)
    cone(coat, (0, 0.03, 0.68), 0.36, 0.2, 0.5, n=8)
    ball(hair, (0, 0.05, 1.76), (0.21, 0.2, 0.18))
    box(hair, (0, 0.17, 1.58), (0.32, 0.1, 0.32), top=1.1)
    box("side_color", (0, -0.02, 1.43), (0.36, 0.3, 0.1))
    eyes("glow_blue", 0.07, -0.19, 1.69, 0.028)
    for o in set(bpy.context.scene.objects) - before:
        o.location.x += dx
        o.location.y += dy
        if ghost:
            o.data.materials[0] = mat("ghost")


@model(1.3)
def afterimage_yesterdays_anya():
    anya("navy", "brown")
    limb("steel", (-0.45, -0.3, 1.05), (-0.45, -0.95, 1.12), 0.05, n=6)
    ring("glow_blue", (-0.45, -0.75, 1.1), 0.1, 0.02, (PI / 2 - 0.1, 0, 0), 10)
    box("brown", (-0.45, -0.38, 0.95), (0.06, 0.12, 0.2))
    limb("gold", (0.42, -0.45, 1.2), (0.42, -0.5, 1.2), 0.12, n=10)
    limb("glow_blue", (0.42, -0.495, 1.2), (0.42, -0.51, 1.2), 0.09, n=10)
    box("side_color", (0.1, 0.33, 1.4), (0.12, 0.45, 0.06), rot=(-0.3, 0, 0.2))
    anya("navy", "brown", dx=0.62, dy=0.45, ghost=True)
    anya("navy", "brown", dx=1.15, dy=0.85, ghost=True)


@model(1.35)
def afterimage_tomorrows_anya():
    anya("white", "white", pose=1)
    box("steel", (0, -0.03, 1.15), (0.44, 0.32, 0.4), top=1.2)
    ball("glow_blue", (0, -0.2, 1.2), 0.08, sub=1)
    box("glow_blue", (0, -0.17, 1.69), (0.3, 0.06, 0.07))
    limb("steel", (-0.5, -0.35, 0.95), (-0.5, -0.38, 1.1), 0.04)
    limb("glow_blue", (-0.5, -0.4, 1.12), (-0.62, -0.85, 1.95), 0.04, 0.012, n=4)
    ring("gold", (0.6, -0.12, 1.95), 0.24, 0.03, (PI / 2, 0, 0), 14)
    limb("gold", (0.6, -0.12, 1.95), (0.6, -0.12, 2.12), 0.015, n=4)
    limb("gold", (0.6, -0.12, 1.95), (0.73, -0.12, 1.95), 0.015, n=4)
    ring("side_color", (0, 0.25, 1.75), 0.42, 0.025, (PI / 2, 0, 0), 20)
    anya("white", "white", dx=-1.0, dy=-0.35, ghost=True, pose=1)


@model(2.6)
def afterimage_loop_recorder():
    cone("stonedark", (0, 0, 0.1), 1.35, 1.25, 0.2, n=10)
    cone("navy", (0, 0, 0.27), 1.05, 0.95, 0.16, n=10)
    ring("steel", (0, 0, 1.6), 1.05, 0.13, (PI / 2, 0, 0), 20)
    ring("glow_blue", (0, 0, 1.6), 0.88, 0.035, (PI / 2, 0, 0), 24)
    for a in range(12):
        t = a * PI / 6
        box("side_color" if a % 3 == 0 else "gold", (1.05 * math.sin(t), -0.13, 1.6 + 1.05 * math.cos(t)), (0.09, 0.08, 0.2), rot=(0, t, 0))
    limb("gold", (0, 0, 1.6), (0, 0, 2.3), 0.035, 0.015)
    limb("gold", (0, 0, 1.6), (0.42, 0, 1.4), 0.045, 0.02)
    ball("glow_blue", (0, 0, 1.6), 0.13, sub=1)
    box("steel", (0.95, 0, 0.55), (0.26, 0.4, 0.75), rot=(0, 0.3, 0), top=0.7, mir=True)
    for s in (1, -1):
        limb("navy", (0.62 * s, -0.75, 0.55), (0.62 * s, -0.68, 0.55), 0.3, n=12)
        limb("white", (0.62 * s, -0.77, 0.55), (0.62 * s, -0.74, 0.55), 0.11, n=6)
    limb("side_color", (-0.62, -0.72, 0.24), (0.62, -0.72, 0.24), 0.02, n=4)


# --- The Gambit ---------------------------------------------------------------

def base(m, r=0.5):
    cone(m, (0, 0, 0.08), r, r * 0.95, 0.16, n=12)
    cone("side_color", (0, 0, 0.19), r * 0.88, r * 0.84, 0.07, n=12)
    cone(m, (0, 0, 0.29), r * 0.8, r * 0.5, 0.14, n=12)


@model(1.45)
def gambit_the_black_queen():
    base("black", 0.52)
    cone("dark", (0, 0, 0.75), 0.4, 0.15, 0.85, n=10)
    cone("black", (0, 0, 1.3), 0.14, 0.24, 0.34, n=10)
    ring("gold", (0, 0, 1.15), 0.16, 0.03, n=12)
    cone("side_color", (0, 0, 1.5), 0.33, 0.12, 0.1, n=10)
    ball("stonelight", (0, -0.02, 1.72), (0.17, 0.17, 0.2))
    eyes("glow_red", 0.065, -0.17, 1.74, 0.028)
    cone("black", (0, 0.02, 1.93), 0.17, 0.27, 0.2, n=8)
    for a in range(8):
        t = a * PI / 4
        ball("gold", (0.26 * math.cos(t), 0.02 + 0.26 * math.sin(t), 2.07), 0.045, sub=1)
    ball("side_color", (0, 0.02, 2.1), 0.09, sub=1)
    path("black", [(0.24, 0, 1.4), (0.48, -0.12, 1.2), (0.5, -0.42, 1.1)], 0.065, 0.045, mir=True)
    limb("gold", (-0.5, -0.42, 0.95), (-0.5, -0.46, 1.2), 0.035)
    limb("steel", (-0.5, -0.46, 1.2), (-0.62, -0.7, 2.15), 0.05, 0.005, n=4)
    ring("gold", (-0.5, -0.46, 1.2), 0.1, 0.02, (0.25, 0, 0), 8)
    limb("white", (0.5, -0.46, 1.04), (0.5, -0.46, 1.1), 0.09, n=8)
    cone("white", (0.5, -0.46, 1.2), 0.08, 0.035, 0.18, n=8)
    ball("white", (0.5, -0.46, 1.33), 0.065, sub=1)
    box("wine", (0, 0.3, 0.75), (0.5, 0.05, 1.2), rot=(0.16, 0, 0), top=0.65)


@model(1.35)
def gambit_the_kings_fool():
    base("white", 0.46)
    human("white", "side_color", "white", (0.62, -0.15, 1.5), (-0.55, -0.35, 1.0), w=0.82, sleeves="gold")
    box("gold", (-0.1, 0, 1.1), (0.19, 0.25, 0.63), top=1.25)
    for x in (-0.24, -0.08, 0.08, 0.24):
        cone("wine", (x, -0.1, 0.83), 0, 0.09, 0.22, n=4)
    box("wine", (0, -0.17, 1.7), (0.3, 0.05, 0.07))
    eyes("white", 0.07, -0.2, 1.7, 0.03)
    path("red", [(-0.08, -0.2, 1.62), (0, -0.215, 1.57), (0.08, -0.2, 1.62)], 0.015)
    for s, c in ((1, "side_color"), (-1, "gold")):
        path(c, [(0.08 * s, 0.02, 1.84), (0.28 * s, 0.03, 2.05), (0.46 * s, 0, 1.92)], 0.14, 0.04)
        ball("gold", (0.49 * s, 0, 1.85), 0.055, sub=1)
    path("wine", [(0, 0.06, 1.85), (0, 0.2, 2.1), (0, 0.4, 2.02)], 0.14, 0.04)
    ball("gold", (0, 0.43, 1.96), 0.055, sub=1)
    box("white", (0.64, -0.17, 1.72), (0.22, 0.22, 0.22), rot=(0.4, 0.3, 0.2))
    for d in ((0.62, -0.29, 1.74), (0.69, -0.28, 1.67)):
        ball("black", d, 0.025, sub=1)
    limb("bark", (-0.55, -0.35, 0.45), (-0.55, -0.35, 1.4), 0.025)
    box("bone", (-0.55, -0.38, 1.53), (0.13, 0.26, 0.3), rot=(0.35, 0, 0), top=0.7)
    box("bone", (-0.55, -0.52, 1.52), (0.1, 0.22, 0.12))


@model(1.6)
def gambit_walking_rook():
    for y in (-0.28, 0.3):
        limb("stonedark", (0.3, y, 0.5), (0.36, y, 0.12), 0.14, 0.12, mir=True)
        box("stone", (0.36, y - 0.04, 0.08), (0.28, 0.36, 0.16), mir=True)
    cone("stonedark", (0, 0, 0.55), 0.6, 0.55, 0.22, n=10)
    cone("side_color", (0, 0, 0.69), 0.55, 0.52, 0.08, n=10)
    cone("stonelight", (0, 0, 1.15), 0.48, 0.4, 0.85, n=10)
    cone("stone", (0, 0, 1.65), 0.42, 0.56, 0.2, n=10)
    for a in range(6):
        t = a * PI / 3 + PI / 6
        box("stone", (0.47 * math.cos(t), 0.47 * math.sin(t), 1.86), (0.17, 0.3, 0.26), rot=(0, 0, t))
    box("black", (0.16, -0.42, 1.28), (0.1, 0.06, 0.2), mir=True)
    eyes("glow_amber", 0.16, -0.44, 1.28, 0.04)
    box("bark", (0, -0.46, 0.92), (0.28, 0.06, 0.36))
    for x in (-0.07, 0.0, 0.07):
        limb("steel", (x, -0.5, 0.76), (x, -0.5, 1.08), 0.012, n=4)
    limb("wood", (0, 0, 1.7), (0, 0, 2.5), 0.025)
    box("side_color", (0.22, 0, 2.33), (0.42, 0.02, 0.28))
    box("stonedark", (0.52, 0, 1.2), (0.2, 0.3, 0.5), top=1.2, mir=True)


# --- Kilnborn -----------------------------------------------------------------

@model(1.4)
def kilnborn_mother_terracotta():
    cone("clay", (0, 0, 0.42), 0.3, 0.52, 0.65, n=10)
    cone("clay", (0, 0, 0.98), 0.52, 0.2, 0.5, n=10)
    cone("claydark", (0, 0, 0.07), 0.34, 0.3, 0.14, n=10)
    ring("side_color", (0, 0, 0.75), 0.525, 0.045, n=14)
    for a in range(10):
        t = a * PI / 5
        box("claylight", (0.485 * math.cos(t), 0.485 * math.sin(t), 0.6), (0.1, 0.1, 0.1), rot=(PI / 4, 0, t))
    limb("clay", (0, 0, 1.2), (0, 0, 1.38), 0.12)
    ball("claylight", (0, -0.02, 1.58), (0.23, 0.21, 0.25))
    eyes("black", 0.085, -0.21, 1.6, 0.03)
    path("claydark", [(-0.05, -0.23, 1.49), (0.05, -0.23, 1.49)], 0.015)
    cone("claydark", (0, 0.03, 1.82), 0.2, 0.14, 0.14, n=9)
    ball("claydark", (0, 0.03, 1.97), (0.17, 0.17, 0.14), sub=1)
    for s in (1, -1):
        path("clay", [(0.33 * s, 0, 1.12), (0.68 * s, -0.1, 0.95), (0.42 * s, -0.55, 0.9)], 0.11, 0.08)
        ball("claydark", (0.4 * s, -0.58, 0.9), 0.11, sub=1)
    ball("claylight", (0, -0.62, 0.95), (0.25, 0.2, 0.17), sub=1)
    ball("claylight", (0, -0.62, 1.17), 0.11, sub=1)
    eyes("black", 0.04, -0.72, 1.18, 0.018)
    for x, y in ((0.6, -0.5), (-0.65, -0.35), (0.65, 0.3), (-0.5, 0.5)):
        box("claydark", (x, y, 0.05), (0.18, 0.13, 0.07), rot=(0.2, 0.1, x * 3))


@model(1.35)
def kilnborn_crackle():
    box("claydark", (0.21, 0, 0.32), (0.27, 0.34, 0.62), top=0.85, mir=True)
    box("clay", (0, 0, 0.98), (0.68, 0.45, 0.75), top=1.25)
    box("claylight", (0, -0.05, 1.56), (0.42, 0.4, 0.4), top=0.88)
    box("black", (0.1, -0.25, 1.6), (0.1, 0.04, 0.07), mir=True)
    eyes("glow_amber", 0.1, -0.265, 1.6, 0.032)
    box("black", (0, -0.25, 1.45), (0.16, 0.04, 0.04))
    path("glow_amber", [(-0.3, -0.25, 1.32), (-0.1, -0.265, 1.12), (0.06, -0.262, 1.2), (0.2, -0.25, 0.85), (0.12, -0.24, 0.64)], 0.022, n=4)
    path("glow_amber", [(-0.1, -0.265, 1.12), (-0.2, -0.25, 0.8)], 0.02, n=4)
    path("glow_amber", [(0.05, -0.262, 1.74), (-0.02, -0.265, 1.62), (0.03, -0.262, 1.52)], 0.018, n=4)
    box("clay", (0.55, 0, 1.2), (0.3, 0.36, 0.36), rot=(0, 0.15, 0), mir=True)
    limb("clay", (0.6, 0, 1.1), (0.68, -0.2, 0.75), 0.13, 0.11)
    box("claydark", (0.7, -0.25, 0.62), (0.28, 0.28, 0.28))
    limb("glow_amber", (-0.6, 0, 1.05), (-0.63, -0.05, 0.97), 0.09)
    limb("clay", (-0.98, -0.35, 1.2), (-1.3, -0.5, 1.32), 0.12, 0.12)
    box("claydark", (-1.45, -0.57, 1.37), (0.28, 0.26, 0.26), rot=(0.1, 0.3, 0.2))
    for i in range(3):
        ball("glow_amber", (-0.7 - i * 0.09, -0.12 - i * 0.08, 1.05 + i * 0.05), 0.03, sub=1)
    box("side_color", (0, -0.02, 0.63), (0.7, 0.48, 0.1))
    box("side_color", (0.12, -0.26, 0.46), (0.18, 0.04, 0.3))
    ring("glow_amber", (0.64, -0.1, 0.93), 0.125, 0.015, (0.5, 0, 0), 8)


@model(2.6)
def kilnborn_kiln():
    cone("stonedark", (0, 0, 0.1), 1.5, 1.4, 0.2, n=12)
    cone("claydark", (0, 0, 0.75), 1.15, 1.05, 1.1, n=12)
    cone("clay", (0, 0, 1.6), 1.05, 0.5, 0.65, n=12)
    cone("claydark", (0, 0, 2.3), 0.38, 0.28, 0.85, n=10)
    ring("side_color", (0, 0, 1.3), 1.08, 0.08, n=14)
    ring("side_color", (0, 0, 2.68), 0.31, 0.06, n=10)
    box("black", (0, -1.0, 0.6), (0.72, 0.35, 0.85), top=0.75)
    box("glow_amber", (0, -1.08, 0.5), (0.5, 0.25, 0.5), top=0.5)
    for a in range(7):
        t = PI * a / 6
        box("claylight", (0.47 * math.cos(t), -1.12, 0.72 + 0.45 * math.sin(t)), (0.17, 0.2, 0.2), rot=(0, -t + PI / 2, 0))
    box("wood", (0, -1.6, 0.42), (0.8, 0.6, 0.08))
    box("bark", (0.33, -1.6, 0.2), (0.07, 0.5, 0.42), mir=True)
    for x in (-0.24, 0.05):
        cone("claylight", (x, -1.6, 0.62), 0.1, 0.13, 0.3, n=8)
        ball("claylight", (x, -1.6, 0.86), 0.1, sub=1)
    for i in range(5):
        limb("woodlight", (1.35, -0.7 + (i % 3) * 0.2, 0.15 + (i // 3) * 0.17), (1.9, -0.6 + (i % 3) * 0.2, 0.15 + (i // 3) * 0.17), 0.09, n=6)
    ball("clay", (-1.5, -0.55, 0.2), (0.45, 0.4, 0.32), sub=1)
    for x, z, r in ((0.05, 3.0, 0.2), (0.22, 3.28, 0.26)):
        ball("grey", (x, 0, z), r, sub=1)


# --- The Registry -------------------------------------------------------------

@model(1.5)
def registry_counsellor_malphas():
    human("demon", "black", "black", (0.5, -0.38, 1.12), (-0.48, -0.42, 1.2), w=0.98)
    box("side_color", (0, -0.16, 1.15), (0.16, 0.1, 0.52), top=1.3)
    box("white", (0, -0.17, 1.33), (0.12, 0.1, 0.18), top=1.6)
    cone("wine", (0, -0.23, 1.2), 0.05, 0.03, 0.3, n=4)
    cone("black", (0, 0.05, 0.7), 0.33, 0.21, 0.5, n=8)
    path("bone", [(0.13, -0.02, 1.84), (0.3, 0.02, 1.98), (0.36, 0.0, 2.22), (0.26, -0.04, 2.4)], 0.07, 0.012, mir=True)
    eyes("glow_amber", 0.075, -0.2, 1.71, 0.03)
    ring("gold", (0.075, -0.23, 1.71), 0.055, 0.01, (PI / 2, 0, 0), 9, True)
    cone("black", (0, -0.2, 1.5), 0, 0.07, 0.2, n=5)
    cone("demon", (0.24, 0, 1.72), 0.045, 0, 0.2, rot=(0, 1.2, 0), n=4, mir=True)
    path("demon", [(0, 0.15, 0.8), (-0.15, 0.5, 0.45), (-0.4, 0.75, 0.5), (-0.55, 0.7, 0.75)], 0.045, 0.025)
    cone("demon", (-0.6, 0.68, 0.85), 0.1, 0, 0.2, rot=(0, -0.5, 0), n=4)
    box("cloth", (0.5, -0.5, 0.95), (0.42, 0.03, 0.75), rot=(-0.15, 0, 0))
    for i in range(5):
        box("dark", (0.5, -0.56 + i * 0.02, 1.2 - i * 0.12), (0.3 - 0.05 * (i % 2), 0.02, 0.025), rot=(-0.15, 0, 0))
    limb("cloth", (0.27, -0.42, 1.34), (0.73, -0.42, 1.34), 0.05)
    limb("cloth", (0.27, -0.56, 0.56), (0.73, -0.56, 0.56), 0.06)
    ball("glow_red", (0.62, -0.56, 0.68), 0.05, sub=1)
    limb("white", (-0.48, -0.45, 1.15), (-0.62, -0.5, 1.75), 0.06, 0.01, n=4)
    limb("gold", (-0.45, -0.44, 1.02), (-0.48, -0.45, 1.16), 0.004, 0.025, n=4)


@model(1.4)
def registry_temptation():
    human("pink", "wine", "wine", (0.55, -0.42, 1.2), (-0.36, -0.12, 0.98), w=0.85, robe=True, sleeves="pink")
    ball("black", (0, 0.07, 1.74), (0.23, 0.2, 0.23))
    path("black", [(0, 0.2, 1.7), (0.05, 0.3, 1.35), (-0.04, 0.32, 1.0)], 0.13, 0.05)
    path("black", [(0.09, -0.02, 1.88), (0.2, 0.0, 2.02), (0.16, -0.08, 2.14)], 0.05, 0.01, mir=True)
    eyes("glow_amber", 0.075, -0.2, 1.7, 0.03)
    path("red", [(-0.04, -0.21, 1.6), (0.05, -0.21, 1.61)], 0.016)
    ring("side_color", (0, 0, 0.93), 0.215, 0.05, n=10)
    box("side_color", (0.1, -0.29, 0.55), (0.12, 0.04, 0.72), rot=(-0.22, 0, 0))
    cone("gold", (0, 0, 1.42), 0.22, 0.12, 0.1, n=8)
    ball("red", (0.55, -0.46, 1.37), 0.12, sub=2)
    limb("bark", (0.55, -0.46, 1.47), (0.57, -0.46, 1.56), 0.012, n=4)
    ball("leaf", (0.62, -0.46, 1.54), (0.06, 0.03, 0.02), sub=1)
    for s in (1, -1):
        path("violet", [(0.12 * s, 0.18, 1.3), (0.62 * s, 0.4, 1.85), (1.0 * s, 0.45, 1.5)], 0.04, 0.02)
        for tip in ((0.95, 1.15), (0.68, 0.98), (0.38, 0.95)):
            limb("violet", (0.62 * s, 0.4, 1.85), (tip[0] * s, 0.42, tip[1]), 0.025, 0.01, n=4)
        for i in range(3):
            box("wine", ((0.32 + i * 0.22) * s, 0.42, 1.36 + 0.05 * i), (0.24, 0.02, 0.62), rot=(0, (0.35 - 0.3 * i) * s, 0), top=0.7)
    path("pink", [(0, 0.2, 0.7), (-0.2, 0.6, 0.35), (-0.55, 0.6, 0.35)], 0.035, 0.02)
    cone("pink", (-0.65, 0.6, 0.38), 0.08, 0, 0.18, rot=(0, -1.4, 0), n=4)


@model(2.7)
def registry_pact_office():
    box("stonedark", (0, 0, 0.12), (2.7, 2.3, 0.24))
    box("black", (0, 0, 0.33), (2.4, 2.0, 0.2))
    box("wine", (0, 0.2, 1.2), (2.0, 1.4, 1.6))
    for x in (-0.95, -0.4, 0.4, 0.95):
        limb("stonelight", (x, -0.75, 0.42), (x, -0.75, 1.9), 0.13, 0.1, n=8)
        box("stonelight", (x, -0.75, 1.93), (0.32, 0.32, 0.1))
    box("stonedark", (0, -0.1, 2.08), (2.5, 2.0, 0.2))
    bpy.ops.mesh.primitive_cylinder_add(vertices=3, radius=1, depth=1.9)
    o = _finish("black", (0, -0.1, 2.42), (PI / 2, 0, 0))
    for v in o.data.vertices:
        v.co = (v.co.x * 1.4, v.co.y * 0.52, v.co.z)
    ring("side_color", (0, -1.07, 2.42), 0.2, 0.05, (PI / 2, 0, 0), 5)
    ball("glow_red", (0, -1.08, 2.42), 0.1, sub=1)
    box("glow_red", (0, -0.52, 0.85), (0.5, 0.06, 0.95))
    box("glow_amber", (0.68, -0.52, 1.25), (0.22, 0.05, 0.5), mir=True)
    box("side_color", (0.68, -0.9, 1.35), (0.26, 0.04, 0.85), mir=True)
    path("bone", [(0.9, -0.1, 2.15), (1.3, -0.1, 2.5), (1.15, -0.1, 3.05)], 0.16, 0.02, mir=True)
    for i in range(3):
        box("stone", (0, -1.15 - i * 0.2, 0.26 - i * 0.09), (1.2 + i * 0.2, 0.22, 0.18 - i * 0.04))
    for i in range(6):
        box("cloth", (1.45 + 0.03 * (i % 2), -0.9, 0.28 + i * 0.07), (0.34, 0.42, 0.06), rot=(0, 0, 0.2 * (i % 3)))


C, SN = math.cos, math.sin
COLORS.update({"goblin": "84a83f", "orc": "5d8748", "toad": "8c9a3a", "toadlight": "cfd08a", "bee": "f2b632", "beedark": "3b2a1e",
    "ice": "bfe6f5", "feather": "262a36", "featherlight": "4a5168", "rabbit": "d8c7b0", "shell": "5c6b3a", "tort": "9fae62", "mush": "c9483c",
    "storm": "6f7f9c", "stormlight": "b4c2d8", "horse": "8d5c3c", "kobold": "b9562f", "dragon": "a8322f", "bat": "4b3b4f", "octo": "d0647c",
    "paper": "efe6cf", "cat": "e0913f", "owl": "8b6a48", "owllight": "d9c09a", "rust": "9b5a3a", "nano": "5a6472", "wolf": "5b5f6b"})
GLOW.update({"flame": "ff7a26", "flameyellow": "ffd04a", "glow_pink": "ff8ad8"})
GHOST.update({"slime": "58d67a", "slimeblue": "5aa7f0", "slimepink": "f08ac0", "spirit": "b9ffe9", "dream": "c5a5ff", "glass": "a9e4ff", "cloud": "dfe8f5"})


def small(skin, body, legs, left, right, w=1.0, head=0.3, sleeves=None, robe=False):
    """A big-headed figure about 1.5 high; head centre at z 1.2."""
    if robe:
        cone(body, (0, 0, 0.35), 0.36 * w, 0.22 * w, 0.7, n=8)
    else:
        limb(legs, (0.12 * w, 0, 0.45), (0.14 * w, 0, 0.08), 0.1 * w, 0.085 * w, mir=True)
        box("dark", (0.14 * w, -0.05, 0.05), (0.17 * w, 0.28, 0.1), mir=True)
    box(body, (0, 0, 0.65), (0.4 * w, 0.3 * w, 0.5), top=1.1)
    ball(skin, (0, -0.02, 1.2), (head, head * 0.95, head))
    for h in (left, right):
        s = 1 if h is left else -1
        path(sleeves or body, [(0.22 * w * s, 0, 0.82), ((0.22 * w * s + h[0]) / 2 + 0.05 * s, h[1] / 2 + 0.04, (0.82 + h[2]) / 2 - 0.05), h], 0.085 * w, 0.065 * w)
        ball(skin, h, 0.075 * w, sub=1)


def bird(body, belly, beak, w=1.0, z=0.0, beaklen=0.35, feet=True):
    """A standing bird 1.55 high; head centre at z 1.25, no wings."""
    ball(body, (0, 0.02, z + 0.65), (0.36 * w, 0.33 * w, 0.52))
    ball(belly, (0, -0.1, z + 0.6), (0.28 * w, 0.27 * w, 0.42))
    ball(body, (0, -0.03, z + 1.25), (0.26, 0.25, 0.25))
    limb(beak, (0, -0.22, z + 1.22), (0, -0.24 - beaklen, z + 1.17), 0.08, 0.01, n=5)
    if feet:
        limb(beak, (0.13, 0, z + 0.25), (0.14, 0, z + 0.05), 0.035, mir=True)
        box(beak, (0.14, -0.08, z + 0.03), (0.18, 0.28, 0.05), top=0.7, mir=True)


def wing(m, s, pts, y=0.1):
    """Feathers fanning from the shoulder to each tip."""
    for p in pts:
        limb(m, (0.3 * s, y, 0.95), (p[0] * s, y + p[1], p[2]), 0.09, 0.03, n=4)


def sheet(m, *pts):
    """A thin two-sided panel through the given points."""
    n = Vector((0, 0, 0))
    for a, b in zip(pts, pts[1:] + pts[:1]):
        n += Vector(a).cross(Vector(b))
    n = n.normalized() * 0.005  # The sides must not share a plane, or they shade each other black.
    for flip in (1, -1):
        me = bpy.data.meshes.new("sheet")
        me.from_pydata([Vector(p) + n * flip for p in pts][::flip], [], [list(range(len(pts)))])
        o = bpy.data.objects.new("sheet", me)
        bpy.context.scene.collection.objects.link(o)
        me.materials.append(mat(m))


def disc(m, loc, r, h=0.1, n=12):
    cone(m, loc, r, r * 0.93, h, n=n)


def circle(n, r, off=0.0):
    return [(r * C(i * 2 * PI / n + off), r * SN(i * 2 * PI / n + off), i * 2 * PI / n + off) for i in range(n)]


def tophat(m, band, z, r=0.2, y=0.0):
    cone(m, (0, y, z), r * 1.6, r * 1.6, 0.03, n=10)
    cone(m, (0, y, z + r), r * 0.9, r * 1.05, r * 2, n=10)
    cone(band, (0, y, z + 0.05), r * 0.95, r * 0.96, 0.08, n=10)


def crown(z, r, y=0.0, m="gold"):
    ring(m, (0, y, z), r, 0.03, n=10)
    for x, yy, t in circle(6, r, PI / 6):
        cone(m, (x, y + yy, z + 0.08), 0.045, 0, 0.17, n=4)


def flames(x, y, z, k=1.0):
    for dx, dy, h, r in ((0, 0, 0.75, 0.22), (0.17, 0.05, 0.5, 0.15), (-0.16, 0.06, 0.55, 0.15), (0.03, -0.15, 0.42, 0.13)):
        cone("flame", (x + dx * k, y + dy * k, z + h * k / 2), r * k, 0, h * k, n=6)
    cone("flameyellow", (x, y - 0.2 * k, z + 0.17 * k), 0.12 * k, 0, 0.35 * k, n=6)


# --- Clankers
@model(1.2)
def clankers_foreman_01():
    box("dark", (0.3, 0, 0.15), (0.2, 0.75, 0.3), top=0.8, mir=True)
    for y in (-0.22, 0, 0.22):
        limb("steel", (0.38, y, 0.14), (0.42, y, 0.14), 0.1, n=8, mir=True)
    cone("steel", (0, 0, 0.68), 0.36, 0.42, 0.75, n=10)
    ring("side_color", (0, 0, 0.55), 0.4, 0.05, n=12)
    box("side_color", (0, -0.4, 0.85), (0.34, 0.06, 0.24))
    ball("glow_amber", (0.09, -0.44, 0.88), 0.045, sub=1, mir=True)
    cone("grey", (0, 0, 1.12), 0.12, 0.12, 0.15)
    box("steel", (0, 0, 1.33), (0.46, 0.38, 0.32), top=0.9)
    eyes("glow_blue", 0.11, -0.2, 1.36, 0.07)
    box("dark", (0, -0.2, 1.23), (0.24, 0.03, 0.05))
    cone("bee", (0, 0, 1.55), 0.3, 0.15, 0.17, n=9)
    cone("bee", (0, -0.05, 1.475), 0.36, 0.34, 0.035, n=10)
    path("grey", [(0.42, 0, 0.92), (0.65, -0.1, 0.75), (0.5, -0.45, 0.85)], 0.06)
    path("grey", [(-0.42, 0, 0.92), (-0.68, -0.08, 0.8), (-0.6, -0.35, 1.05)], 0.06)
    box("wood", (0.42, -0.52, 0.95), (0.36, 0.04, 0.46), rot=(-0.3, 0, 0))
    box("white", (0.42, -0.55, 0.95), (0.29, 0.03, 0.37), rot=(-0.3, 0, 0))
    path("steel", [(-0.6, -0.35, 0.95), (-0.62, -0.4, 1.4)], 0.045)
    box("steel", (-0.62, -0.4, 1.45), (0.2, 0.09, 0.12))


@model(1.35)
def clankers_bulwark():
    box("dark", (0.27, 0, 0.3), (0.3, 0.42, 0.6), top=0.8, mir=True)
    box("steel", (0.27, -0.06, 0.08), (0.36, 0.56, 0.16), mir=True)
    box("steel", (0, 0, 1.05), (0.95, 0.55, 0.95), top=1.1)
    limb("grey", (0, -0.28, 1.05), (0, -0.42, 1.05), 0.44, n=12)
    limb("side_color", (0, -0.41, 1.05), (0, -0.46, 1.05), 0.36, n=12)
    limb("dark", (0, -0.45, 1.05), (0, -0.5, 1.05), 0.12, n=8)
    for a in range(3):
        t = a * PI / 3
        limb("grey", (0.28 * C(t), -0.48, 1.05 + 0.28 * SN(t)), (-0.28 * C(t), -0.48, 1.05 - 0.28 * SN(t)), 0.03, n=4)
    box("grey", (0, -0.05, 1.63), (0.38, 0.36, 0.22), top=0.8)
    box("glow_red", (0, -0.23, 1.63), (0.27, 0.03, 0.06))
    box("steel", (0.75, 0, 1.35), (0.42, 0.55, 0.42), top=0.85, mir=True)
    limb("dark", (0.78, 0, 1.15), (0.82, -0.1, 0.7), 0.13, mir=True)
    box("steel", (0.84, -0.18, 0.6), (0.34, 0.46, 0.5), mir=True)
    for i in range(3):
        box("bee", (0.84, -0.42, 0.45 + i * 0.16), (0.35, 0.02, 0.07), rot=(0, 0.4, 0), mir=True)


@model(1.1)
def clankers_drop_turret():
    for x, y, t in circle(3, 0.55, -PI / 2):
        path("dark", [(0, 0, 0.55), (x * 0.7, y * 0.7, 0.45), (x, y, 0.05)], 0.07)
        disc("steel", (x, y, 0.04), 0.15, 0.08, 6)
    cone("side_color", (0, 0, 0.6), 0.28, 0.33, 0.2, n=10)
    box("steel", (0, 0, 0.92), (0.5, 0.55, 0.4), top=0.8)
    limb("dark", (0.11, -0.2, 0.92), (0.11, -0.85, 0.92), 0.055, n=8, mir=True)
    limb("side_color", (0.11, -0.78, 0.92), (0.11, -0.9, 0.92), 0.08, n=8, mir=True)
    ball("glow_red", (0, -0.27, 1.05), 0.06, sub=1)
    limb("bee", (0.25, 0.05, 0.85), (0.5, 0.05, 0.85), 0.17, n=8)
    limb("grey", (-0.15, 0.15, 1.1), (-0.15, 0.15, 1.5), 0.015, n=4)
    ball("glow_amber", (-0.15, 0.15, 1.52), 0.04, sub=1)


# --- Elarans
@model(1.35)
def elarans_captain_maren():
    human("skindark", "steel", "brown", (0.55, -0.32, 1.05), (-0.55, -0.35, 1.0))
    box("side_color", (0, -0.17, 1.0), (0.26, 0.06, 0.65))
    ball("steel", (0.36, 0, 1.38), (0.17, 0.19, 0.14), sub=1, mir=True)
    ball("bark", (0, 0.06, 1.78), (0.22, 0.2, 0.18))
    ball("bark", (0, 0.22, 1.85), 0.1, sub=1)
    eyes("black", 0.075, -0.2, 1.7, 0.027)
    box("side_color", (0, 0.22, 0.95), (0.62, 0.05, 1.0), rot=(0.15, 0, 0), top=0.7)
    ring("brown", (0, 0, 0.83), 0.25, 0.045, n=10)
    box("wood", (0.22, -0.16, 0.77), (0.1, 0.1, 0.16))
    limb("steel", (-0.22, -0.18, 0.55), (-0.22, -0.18, 0.85), 0.03, n=5)
    box("side_color", (0.62, -0.46, 1.0), (0.5, 0.08, 0.7), top=1.15, rot=(0, 0, 0.2))
    box("gold", (0.63, -0.52, 1.03), (0.12, 0.05, 0.5), rot=(0, 0, 0.2))
    limb("brown", (-0.55, -0.3, 0.98), (-0.55, -0.45, 1.05), 0.035)
    box("gold", (-0.55, -0.47, 1.06), (0.26, 0.05, 0.05))
    limb("steel", (-0.55, -0.48, 1.07), (-0.62, -0.95, 1.7), 0.055, 0.01, n=4)


@model(1.45)
def elarans_archmage_ysolde():
    human("skin", "navy", "navy", (0.5, -0.4, 1.2), (-0.5, -0.32, 1.15), w=0.9, robe=True)
    box("side_color", (0, -0.22, 0.75), (0.2, 0.05, 1.1), rot=(-0.18, 0, 0))
    cone("side_color", (0, 0, 1.4), 0.34, 0.13, 0.15, n=8)
    ball("white", (0, 0.06, 1.72), (0.22, 0.19, 0.22))
    path("white", [(0, 0.2, 1.65), (0.02, 0.28, 1.2)], 0.11, 0.04)
    eyes("glow_violet", 0.07, -0.2, 1.68, 0.03)
    cone("navy", (0, 0.02, 1.86), 0.42, 0.38, 0.035, n=11)
    path("navy", [(0, 0.02, 1.86), (0.02, 0.05, 2.15), (0.16, 0.12, 2.4)], 0.21, 0.02, n=8)
    ring("gold", (0, 0.02, 1.91), 0.2, 0.025, n=10)
    limb("wood", (-0.5, -0.32, 0), (-0.5, -0.32, 1.85), 0.035)
    path("gold", [(-0.5, -0.32, 1.8), (-0.66, -0.32, 2.0), (-0.58, -0.32, 2.25)], 0.03, 0.015)
    path("gold", [(-0.5, -0.32, 1.8), (-0.34, -0.32, 2.0), (-0.42, -0.32, 2.25)], 0.03, 0.015)
    shard("glow_violet", (-0.5, -0.32, 2.05), 0.1, 0.38)
    shard("glow_violet", (0.5, -0.42, 1.4), 0.07, 0.22)
    ring("glow_violet", (0.5, -0.42, 1.4), 0.16, 0.012, (0.3, 0.2, 0))


@model(2.2)
def elarans_mana_well():
    disc("stone", (0, 0, 0.08), 1.6, 0.16, 12)
    cone("stonelight", (0, 0, 0.42), 0.95, 0.85, 0.6, n=12)
    cone("glow_violet", (0, 0, 0.74), 0.72, 0.72, 0.05, n=12)
    for x, y, t in circle(4, 1.05, PI / 4):
        box("stonelight", (x, y, 1.05), (0.24, 0.24, 1.8), top=0.8)
        box("side_color", (x, y, 1.45), (0.25, 0.25, 0.14))
        limb("wood", (x, y, 1.95), (0, 0, 2.6), 0.06)
    cone("side_color", (0, 0, 2.45), 1.4, 0.05, 0.8, n=4, rot=(0, 0, 0))
    shard("glow_violet", (0, 0, 1.35), 0.22, 0.85)
    for x, y, t in circle(5, 1.3, 0.3):
        shard("violet" if t > 3 else "glow_violet", (x, y, 0.3), 0.09, 0.45, (0.2 * SN(t), 0.2 * C(t), 0))


# --- Snaggletooths
def goblin(body, legs, left, right, w=1.0):
    small("goblin", body, legs, left, right, w=w)
    cone("goblin", (0.44, 0, 1.25), 0.11, 0, 0.42, rot=(0, 1.35, 0), n=4, mir=True)
    limb("goblin", (0, -0.28, 1.17), (0, -0.52, 1.1), 0.07, 0.03)
    eyes("glow_amber", 0.12, -0.27, 1.27, 0.06)
    box("dark", (0, -0.29, 1.03), (0.22, 0.04, 0.05))
    cone("bone", (0.06, -0.31, 1.07), 0.025, 0, 0.09, n=4, mir=True)


@model(1.6)
def snaggletooths_boss_grizzik():
    for s in (1, -1):
        path("rust", [(0.35 * s, 0.1, 0.8), (0.55 * s, -0.25, 0.55), (0.5 * s, 0.1, 0.12)], 0.12, 0.09)
        box("dark", (0.5 * s, 0, 0.07), (0.3, 0.6, 0.14))
    box("rust", (0, 0.05, 1.05), (0.95, 0.75, 0.55), top=1.15)
    box("grey", (0.2, -0.38, 1.0), (0.4, 0.06, 0.4), rot=(0, 0.15, 0))
    box("side_color", (-0.22, -0.38, 1.1), (0.36, 0.05, 0.34), rot=(0, -0.12, 0))
    before = set(bpy.data.objects)
    goblin("brown", "brown", (0.3, -0.35, 0.8), (-0.3, -0.35, 0.8))
    for o in set(bpy.data.objects) - before:
        o.location.z += 0.72
    cone("steel", (0, 0, 2.2), 0.28, 0.1, 0.2, n=7)
    cone("bone", (0.2, 0, 2.3), 0.05, 0, 0.3, rot=(0, 0.5, 0), n=4, mir=True)
    limb("dark", (0.7, 0.45, 1.4), (0.7, -0.35, 1.5), 0.17, n=8)
    limb("red", (0.7, -0.3, 1.5), (0.7, -0.55, 1.53), 0.12, 0.01, n=8)
    path("grey", [(-0.55, 0, 1.2), (-0.9, -0.2, 1.0), (-0.85, -0.6, 1.05)], 0.1)
    limb("steel", (-0.85, -0.62, 1.05), (-0.85, -0.68, 1.05), 0.28, n=10)
    for a in range(6):
        t = a * PI / 3
        limb("steel", (-0.85 + 0.25 * C(t), -0.65, 1.05 + 0.25 * SN(t)), (-0.85 + 0.38 * C(t + .3), -0.65, 1.05 + 0.38 * SN(t + .3)), 0.05, 0, n=4)
    limb("dark", (0.25, 0.45, 1.2), (0.25, 0.55, 1.85), 0.08)
    ball("grey", (0.27, 0.57, 2.0), 0.14, sub=1)


@model(1.05)
def snaggletooths_auntie_fizz():
    goblin("purple", "purple", (0.48, -0.35, 1.0), (-0.42, -0.3, 0.6), w=1.15)
    box("side_color", (0, -0.19, 0.62), (0.34, 0.05, 0.42))
    ring("gold", (0.12, -0.3, 1.27), 0.09, 0.02, (PI / 2, 0, 0), 8, True)
    ball("orange", (0, 0.08, 1.45), (0.24, 0.22, 0.16), sub=1)
    for s in (-0.18, 0, 0.18):
        cone("orange", (s, 0.05, 1.62), 0.09, 0, 0.35, rot=(0, s * 2.5, 0), n=5)
    ball("dark", (0.5, -0.4, 1.2), 0.17)
    path("cloth", [(0.5, -0.4, 1.36), (0.56, -0.4, 1.46), (0.66, -0.4, 1.5)], 0.02)
    ball("flame", (0.68, -0.4, 1.52), 0.055, sub=1)
    for i in range(3):
        limb("red", (-0.2 + i * 0.12, 0.28, 0.45), (-0.2 + i * 0.12, 0.28, 0.9), 0.055, n=6)
    box("brown", (0, 0.27, 0.66), (0.5, 0.15, 0.07))
    cone("wood", (-0.44, -0.35, 0.42), 0.13, 0.17, 0.25, n=7)
    ball("red", (-0.44, -0.35, 0.57), 0.08, sub=1)


@model(2.4)
def snaggletooths_scrap_workshop():
    disc("bark", (0, 0, 0.05), 1.7, 0.1, 10)
    box("rust", (0, 0.2, 0.75), (1.9, 1.3, 1.3), rot=(0, 0.04, 0.05))
    box("side_color", (0.1, 0.1, 1.55), (2.3, 1.7, 0.1), rot=(0.1, 0.12, 0))
    box("grey", (-0.5, 0, 1.68), (0.9, 1.4, 0.07), rot=(0.05, -0.12, 0.2))
    for x, z, m, r in ((-0.6, 0.9, "steel", 0.2), (0.6, 0.6, "wood", -0.15), (0.55, 1.1, "grey", 0.1)):
        box(m, (x, -0.5, z), (0.6, 0.06, 0.4), rot=(0, r, 0))
    box("black", (-0.05, -0.49, 0.5), (0.45, 0.06, 0.8))
    path("dark", [(0.6, 0.5, 1.5), (0.65, 0.5, 2.1), (0.9, 0.5, 2.3), (0.9, 0.5, 2.6)], 0.14)
    ball("grey", (0.95, 0.5, 2.85), 0.2, sub=1)
    ring("steel", (-1.1, -0.3, 0.75), 0.42, 0.08, (0, PI / 2, 0), 10)
    for a in range(8):
        t = a * PI / 4
        box("steel", (-1.1, -0.3 + 0.52 * C(t), 0.75 + 0.52 * SN(t)), (0.14, 0.13, 0.13), rot=(t, 0, 0))
    for x, y, m in ((1.2, -0.8, "steel"), (1.0, -1.0, "rust"), (1.35, -0.55, "grey"), (1.2, -0.75, "side_color")):
        box(m, (x, y, 0.22), (0.4, 0.3, 0.25), rot=(x, y, x * 3))
    limb("bark", (-0.7, 0.3, 1.6), (-0.7, 0.3, 2.4), 0.04)
    ball("bone", (-0.7, 0.3, 2.45), 0.17, sub=1)
    eyes("black", 0, 0, -1, 0.01)


# --- Unresting
def skull(z, y=-0.02, r=0.2):
    ball("bone", (0, y, z), (r, r, r))
    box("bone", (0, y - 0.09, z - r * 0.9), (r * 0.95, r * 0.9, r * 0.6), top=1.15)
    ball("black", (r * 0.4, y - r * 0.82, z + 0.01), (r * 0.27, r * 0.2, r * 0.28), sub=1, mir=True)
    eyes("glow_green", r * 0.4, y - r * 1.0, z + 0.01, r * 0.12)


@model(1.4)
def unresting_marshal_oswin():
    human("bone", "navy", "cloth", (0.5, -0.3, 1.0), (-0.5, -0.2, 1.75), head=0.12)
    skull(1.7)
    cone("navy", (0, 0.02, 0.75), 0.32, 0.22, 0.45, n=8)
    box("side_color", (0, -0.17, 1.12), (0.09, 0.07, 0.68), rot=(0, 0.6, 0))
    for z in (1.0, 1.15, 1.3):
        ball("gold", (0.15, -0.17, z), 0.025, sub=1, mir=True)
    box("gold", (0.34, 0, 1.42), (0.22, 0.26, 0.06), mir=True)
    box("navy", (0, 0.0, 1.92), (0.62, 0.2, 0.16), top=0.6)
    box("side_color", (0, -0.1, 1.98), (0.09, 0.05, 0.13))
    limb("steel", (-0.5, -0.2, 1.7), (-0.75, -0.55, 2.5), 0.035, 0.01, n=4)
    ring("gold", (-0.5, -0.2, 1.72), 0.09, 0.02, n=8)
    box("paper", (0.5, -0.36, 1.05), (0.28, 0.03, 0.34), rot=(-0.4, 0, 0))
    box("navy", (0, 0.24, 0.85), (0.55, 0.04, 1.1), rot=(0.12, 0, 0), top=0.8)


@model(1.45)
def unresting_sister_pallor():
    human("bone", "dark", "dark", (0.5, -0.42, 1.1), (-0.5, -0.42, 1.1), w=0.88, robe=True, head=0.12)
    skull(1.68, r=0.18)
    cone("dark", (0, 0.06, 1.78), 0.29, 0.1, 0.42, n=8)
    box("dark", (0, 0.18, 1.35), (0.52, 0.09, 0.85), top=0.75)
    box("white", (0, -0.15, 1.38), (0.34, 0.1, 0.18))
    box("side_color", (0, -0.24, 0.72), (0.14, 0.04, 1.15), rot=(-0.19, 0, 0))
    for i in range(4):
        path("spirit", [(0.5, -0.42, 1.1), (0.3 - i * 0.2, -0.6, 1.15 + 0.1 * (i % 2)), (-0.5, -0.42, 1.1)], 0.025)
    ball("glow_green", (0, -0.62, 1.2), 0.1, sub=1)
    for x, y in ((0.55, 0.2), (-0.55, 0.1)):
        cone("white", (x, y, 0.15), 0.06, 0.055, 0.3)
        cone("glow_amber", (x, y, 0.36), 0.03, 0, 0.12)


@model(2.4)
def unresting_mausoleum():
    disc("moss", (0, 0, 0.04), 1.9, 0.08, 11)
    box("stonedark", (0, 0.35, 0.2), (1.9, 1.7, 0.25))
    box("stone", (0, 0.4, 1.0), (1.5, 1.3, 1.4), top=0.95)
    cone("stonedark", (0, 0.4, 1.98), 1.25, 0.1, 0.6, n=4, rot=(0, 0, PI / 4))
    box("black", (0, -0.27, 0.85), (0.6, 0.06, 1.05), top=0.8)
    box("glow_green", (0, -0.3, 0.6), (0.4, 0.04, 0.5), top=0.7)
    box("stonelight", (0.5, -0.3, 0.95), (0.18, 0.2, 1.3), mir=True)
    box("side_color", (0.5, -0.42, 1.1), (0.14, 0.03, 0.7), mir=True)
    ball("bone", (0, -0.35, 1.6), 0.15, sub=1)
    for x, y, r in ((-1.2, -0.7, 0.1), (1.15, -0.8, -0.12), (-0.55, -1.1, -0.05), (0.6, -1.2, 0.1)):
        box("stonelight", (x, y, 0.3), (0.32, 0.12, 0.52), rot=(0.05, r, 0), top=0.85)
        box("bark", (x, y - 0.35, 0.07), (0.34, 0.5, 0.08))
    path("bark", [(1.4, 0.4, 0), (1.35, 0.4, 0.9), (1.55, 0.35, 1.5)], 0.1, 0.04)
    path("bark", [(1.35, 0.4, 0.9), (1.1, 0.35, 1.4)], 0.05, 0.02)
    path("bone", [(-0.55, -1.45, 0.08), (-0.5, -1.45, 0.42)], 0.035)


# --- Mycelate
def cap(m, z, r, h, spots=6, y=0.0, x=0.0):
    ball(m, (x, y, z), (r, r, h))
    cone("cloth", (x, y, z - h * 0.35), r * 0.75, r * 0.93, 0.08, n=11)
    for px, py, t in circle(spots, r * 0.68, 0.3):
        ball("white", (x + px, y + py, z + h * 0.7), (r * 0.14, r * 0.14, r * 0.08), sub=1)


@model(1.4)
def mycelate_the_eldest_cap():
    for x, y, t in circle(6, 0.4, 0.3):
        path("bone", [(x * 0.4, y * 0.4, 0.4), (x, y, 0.15), (x * 1.6, y * 1.6, 0.03)], 0.1, 0.03)
    cone("cloth", (0, 0, 0.7), 0.34, 0.24, 0.9, n=9)
    cap("mush", 1.4, 0.75, 0.36, 7)
    eyes("black", 0.1, -0.27, 0.98, 0.045)
    path("white", [(0, -0.27, 0.86), (0.02, -0.34, 0.6), (0, -0.33, 0.35)], 0.13, 0.03)
    box("white", (0.1, -0.29, 1.07), (0.12, 0.06, 0.04), rot=(0, 0.2, 0), mir=True)
    path("bone", [(0.26, 0, 0.8), (0.5, -0.15, 0.65), (0.55, -0.35, 0.8)], 0.06, 0.05)
    path("bone", [(-0.26, 0, 0.8), (-0.52, -0.1, 0.7), (-0.6, -0.35, 0.85)], 0.06, 0.05)
    limb("bark", (-0.6, -0.38, 0), (-0.6, -0.38, 1.25), 0.035)
    cap("side_color", 1.28, 0.15, 0.1, 3, -0.38, -0.6)
    ring("side_color", (0, 0, 0.48), 0.32, 0.05, n=11)
    for x, y, h in ((0.75, 0.2, 0.25), (-0.7, 0.35, 0.18), (0.5, -0.6, 0.15)):
        limb("bone", (x, y, 0), (x, y, h), 0.035)
        ball("mush", (x, y, h), (0.11, 0.11, 0.08), sub=1)


@model(1.4)
def mycelate_mother_morel():
    cone("violet", (0, 0, 0.45), 0.42, 0.18, 0.9, n=9)
    for x, y, t in circle(9, 0.4):
        limb("violet", (x * 0.6, y * 0.6, 0.4), (x * 1.2, y * 1.2, 0.02), 0.06, 0.02)
    cone("bone", (0, 0, 1.05), 0.17, 0.24, 0.4, n=8)
    ball("bone", (0, -0.02, 1.42), (0.18, 0.17, 0.2))
    eyes("glow_green", 0.07, -0.18, 1.43, 0.035)
    cone("bark", (0, 0.03, 1.8), 0.3, 0.06, 0.65, n=9)
    for k, z in enumerate((1.6, 1.78, 1.95)):
        for x, y, t in circle(6, 0.26 - k * 0.07, k * 0.5):
            ball("black", (x, y + 0.03, z), 0.05, sub=1)
    path("bone", [(0.22, 0, 1.18), (0.5, -0.1, 1.05), (0.5, -0.45, 1.2)], 0.05, 0.035, mir=True)
    for i in range(3):
        limb("glow_green", (0.45 + i * 0.05, -0.46, 1.2), (0.42 + i * 0.09, -0.68, 1.28), 0.02, 0, n=4, mir=True)
    ring("side_color", (0, 0, 0.88), 0.2, 0.045, n=10)
    box("side_color", (0, -0.3, 0.5), (0.13, 0.03, 0.7), rot=(-0.26, 0, 0))
    for x, y, z in ((0.55, 0.3, 0.5), (-0.6, 0.1, 0.75), (0.35, -0.6, 0.35), (-0.35, -0.55, 0.55), (-0.5, 0.4, 1.3)):
        ball("glow_green", (x, y, z), 0.035, sub=1)


@model(2.3)
def mycelate_spore_hall():
    disc("purple", (0, 0, 0.04), 2.0, 0.08, 13)
    for x, y, t in circle(8, 1.2, 0.2):
        path("bone", [(x * 0.4, y * 0.4, 0.15), (x, y, 0.1), (x * 1.6, y * 1.6, 0.05)], 0.09, 0.03)
    cone("cloth", (0, 0, 0.75), 0.75, 0.55, 1.4, n=11)
    cap("mush", 1.65, 1.3, 0.6, 9)
    box("glow_amber", (0, -0.68, 0.5), (0.36, 0.08, 0.7), top=0.6, rot=(0.12, 0, 0))
    ring("side_color", (0, 0, 1.1), 0.63, 0.07, n=12)
    ball("glow_amber", (0.38, -0.5, 1.0), 0.09, sub=1, mir=True)
    for x, y, h, r in ((1.3, -0.6, 0.7, 0.45), (-1.3, -0.4, 0.9, 0.5), (-0.95, -1.05, 0.4, 0.28)):
        cone("cloth", (x, y, h / 2), 0.17, 0.12, h, n=8)
        cap("side_color" if h > 0.8 else "mush", h, r, r * 0.5, 5, y, x)


# --- Combhold
def bee(body_w=1.0, z=0.0):
    for i, (y, r, m) in enumerate(((0.22, 0.3, "bee"), (0.42, 0.33, "beedark"), (0.62, 0.29, "bee"), (0.8, 0.2, "beedark"))):
        ball(m, (0, y, z + 0.72 - i * 0.09), (r * body_w, 0.18, r * body_w))
    limb("beedark", (0, 0.92, z + 0.4), (0, 1.12, z + 0.25), 0.06, 0)
    ball("bee", (0, -0.02, z + 0.85), (0.27, 0.25, 0.3))
    ball("bee", (0, -0.1, z + 1.3), (0.24, 0.22, 0.23))
    ball("black", (0.13, -0.24, z + 1.33), (0.09, 0.07, 0.12), sub=1, mir=True)
    path("beedark", [(0.08, -0.15, z + 1.5), (0.16, -0.25, z + 1.72)], 0.022, mir=True)
    ball("beedark", (0.16, -0.26, z + 1.74), 0.045, sub=1, mir=True)
    limb("beedark", (0.12, 0, z + 0.62), (0.17, -0.05, 0.06), 0.06, mir=True)
    box("beedark", (0.17, -0.1, 0.05), (0.14, 0.26, 0.1), mir=True)
    for up in (0.55, 0.1):
        ball("glass", (0.52, 0.28, z + 1.1 + up * 0.4), (0.42, 0.03, 0.19), (0, -0.3 - up, 0.35), mir=True)


@model(1.35)
def combhold_queen_amberlyn():
    bee(1.15)
    crown(1.52, 0.17, -0.08)
    ball("white", (0, -0.05, 1.07), (0.33, 0.28, 0.11), sub=1)
    cone("side_color", (0, 0.05, 0.62), 0.42, 0.25, 0.5, n=9)
    path("beedark", [(0.24, -0.05, 0.95), (0.45, -0.25, 0.85), (0.4, -0.5, 1.0)], 0.05)
    path("beedark", [(-0.24, -0.05, 0.95), (-0.48, -0.2, 0.9), (-0.52, -0.42, 1.05)], 0.05)
    limb("gold", (-0.52, -0.42, 0.55), (-0.52, -0.42, 1.55), 0.028)
    limb("glow_amber", (-0.52, -0.38, 1.65), (-0.52, -0.46, 1.65), 0.14, n=6)
    limb("gold", (-0.52, -0.39, 1.65), (-0.52, -0.45, 1.65), 0.18, n=6)
    cone("glow_amber", (0.4, -0.53, 1.13), 0.07, 0.1, 0.16, n=6)


@model(1.3)
def combhold_sir_bumble():
    bee(1.2)
    cone("steel", (0, -0.09, 1.47), 0.27, 0.12, 0.2, n=8)
    path("side_color", [(0, -0.05, 1.55), (0, 0.1, 1.75), (0, 0.32, 1.65)], 0.08, 0.03)
    box("steel", (0, -0.2, 0.86), (0.42, 0.14, 0.4), top=1.15)
    box("side_color", (0, -0.28, 0.86), (0.12, 0.03, 0.4))
    path("beedark", [(0.26, -0.05, 0.95), (0.5, -0.3, 0.85)], 0.055)
    limb("gold", (0.52, -0.36, 0.85), (0.55, -0.43, 0.85), 0.36, n=6)
    limb("side_color", (0.54, -0.42, 0.85), (0.56, -0.46, 0.85), 0.28, n=6)
    path("beedark", [(-0.26, -0.05, 0.95), (-0.5, -0.2, 0.9), (-0.52, -0.4, 0.95)], 0.055)
    limb("wood", (-0.52, 0.35, 0.75), (-0.52, -0.95, 1.15), 0.035)
    limb("steel", (-0.52, -0.95, 1.15), (-0.52, -1.3, 1.26), 0.075, 0, n=5)
    cone("side_color", (-0.52, -0.88, 1.13), 0.09, 0.05, 0.1, rot=(1.27, 0, 0))


@model(2.1)
def combhold_hex_hive():
    cells = [(0, 0, 1.5, "bee")] + [(1.02 * C(a * PI / 3 + PI / 6), 1.02 * SN(a * PI / 3 + PI / 6), h, m) for a, h, m in ((0, 0.9, "orange"), (1, 1.25, "bee"), (2, 1.0, "orange"), (3, 0.7, "bee"), (4, 0.5, "orange"), (5, 0.6, "bee"))]
    for i, (x, y, h, m) in enumerate(cells):
        cone(m, (x, y, h / 2), 0.58, 0.55, h, n=6)
        cone("beedark", (x, y, h + 0.02), 0.6, 0.57, 0.09, n=6)
        cone("glow_amber" if i % 2 == 0 else "gold", (x, y, h + 0.06), 0.42, 0.42, 0.06, n=6)
    cone("side_color", (0, 0, 1.85), 0.62, 0.05, 0.6, n=6)
    limb("beedark", (0, -0.47, 1.1), (0, -0.54, 1.1), 0.2, n=6)
    limb("glow_amber", (0, -0.53, 1.1), (0, -0.56, 1.1), 0.13, n=6)
    limb("side_color", (0.88, -1.06, 0.28), (0.88, -1.09, 0.28), 0.17, n=6)
    ball("bee", (0.9, -0.6, 1.35), (0.13, 0.17, 0.12), sub=1)
    ball("beedark", (0.9, -0.5, 1.35), (0.12, 0.1, 0.11), sub=1)
    ball("glass", (1.02, -0.55, 1.5), (0.14, 0.05, 0.05), (0, -0.6, 0), sub=1)
    ball("glass", (0.78, -0.55, 1.5), (0.14, 0.05, 0.05), (0, 0.6, 0), sub=1)


# --- Windhoof
def centaur(coat, skin, top, left, right, tail="bark"):
    ball(coat, (0, 0.35, 0.95), (0.3, 0.62, 0.3))
    for y in (-0.1, 0.78):
        path(coat, [(0.17, y, 0.85), (0.19, y - 0.04, 0.45), (0.19, y + 0.03, 0.12)], 0.1, 0.055, mir=True)
        cone("dark", (0.19, y + 0.02, 0.06), 0.085, 0.06, 0.12, mir=True)
    path(tail, [(0, 0.92, 1.05), (0, 1.15, 0.95), (0, 1.22, 0.5)], 0.09, 0.04)
    limb(skin, (0, -0.1, 1.05), (0, -0.12, 1.4), 0.2, 0.19)
    box(top, (0, -0.12, 1.55), (0.44, 0.28, 0.42), top=1.15)
    ball(skin, (0, -0.15, 1.98), (0.18, 0.18, 0.21))
    eyes("black", 0.07, -0.32, 2.0, 0.025)
    for h in (left, right):
        s = 1 if h is left else -1
        path(skin, [(0.27 * s, -0.12, 1.68), ((0.27 * s + h[0]) / 2 + 0.07 * s, -0.12 + h[1] / 3, (1.6 + h[2]) / 2), h], 0.08, 0.065)
        ball(skin, h, 0.075, sub=1)


@model(1.75)
def windhoof_khanra_swiftmane():
    centaur("horse", "skindark", "side_color", (0.5, -0.45, 1.6), (-0.5, -0.3, 1.45), "black")
    path("black", [(0, -0.08, 2.18), (0, 0.12, 2.15), (0, 0.22, 1.8), (0.03, 0.3, 1.5)], 0.11, 0.05)
    box("side_color", (0, 0.4, 1.12), (0.64, 0.6, 0.3), top=0.9)
    box("gold", (0, 0.4, 0.98), (0.66, 0.62, 0.05))
    limb("wood", (-0.5, 0.6, 1.25), (-0.5, -1.3, 1.65), 0.03)
    limb("steel", (-0.5, -1.3, 1.65), (-0.5, -1.65, 1.72), 0.07, 0, n=4)
    box("side_color", (-0.5, -1.05, 1.45), (0.02, 0.35, 0.25))
    ring("cloth", (0.52, -0.5, 1.72), 0.18, 0.025, (0.4, 0.3, 0), 12)
    ring("cloth", (0.54, -0.5, 1.68), 0.15, 0.025, (0.5, 0.2, 0), 12)
    ball("gold", (0.28, -0.12, 1.75), (0.13, 0.15, 0.09), sub=1, mir=True)


@model(1.75)
def windhoof_old_tamsin():
    centaur("cloth", "skin", "brown", (0.45, -0.4, 1.55), (-0.5, -0.35, 1.5), "white")
    cone("side_color", (0, -0.12, 2.12), 0.4, 0.36, 0.035, n=10)
    cone("side_color", (0, -0.12, 2.22), 0.2, 0.15, 0.2, n=9)
    path("white", [(0.08, 0.0, 2.05), (0.1, 0.06, 1.7)], 0.07, 0.04, mir=True)
    limb("wood", (-0.35, 0.45, 1.42), (0.35, 0.45, 1.42), 0.14, n=8)
    limb("side_color", (-0.4, 0.68, 1.4), (0.4, 0.68, 1.4), 0.13, n=8)
    box("brown", (0.36, 0.45, 0.95), (0.18, 0.42, 0.36), mir=True)
    path("dark", [(0.36, 0.8, 1.2), (0.36, 0.95, 1.35)], 0.02)
    ball("steel", (0.36, 0.2, 1.25), 0.1, sub=1)
    limb("bark", (-0.5, -0.38, 0.0), (-0.5, -0.38, 2.1), 0.03)
    cone("glow_amber", (-0.5, -0.38, 1.95), 0.08, 0.08, 0.16, n=6)
    cone("dark", (-0.5, -0.38, 2.07), 0.12, 0.02, 0.1, n=6)
    limb("gold", (0.45, -0.42, 1.6), (0.45, -0.75, 1.68), 0.04, 0.06, n=8)


@model(2.1)
def windhoof_packed_house():
    box("wood", (0, 0, 0.6), (1.2, 2.2, 0.14))
    for y in (-0.75, 0.75):
        for s in (1, -1):
            ring("bark", (0.72 * s, y, 0.45), 0.4, 0.05, (0, PI / 2, 0), 12)
            limb("bark", (0.64 * s, y, 0.45), (0.8 * s, y, 0.45), 0.09)
            for a in range(3):
                t = a * PI / 3
                limb("woodlight", (0.72 * s, y + 0.37 * C(t), 0.45 + 0.37 * SN(t)), (0.72 * s, y - 0.37 * C(t), 0.45 - 0.37 * SN(t)), 0.025, n=4)
    limb("cloth", (0, 0, 0.67), (0, 0, 1.35), 0.68, 0.7, n=10)
    cone("side_color", (0, 0, 1.72), 0.82, 0.08, 0.75, n=10)
    cone("gold", (0, 0, 1.38), 0.75, 0.72, 0.08, n=10)
    box("brown", (0, -0.66, 0.98), (0.35, 0.08, 0.6), top=0.8)
    for x, z in ((-0.35, 0.8), (0.4, 0.82)):
        box("woodlight", (x, 0.88, z), (0.4, 0.35, 0.32), rot=(0, 0, x))
    limb("bark", (0.3, -1.1, 0.6), (0.25, -2.0, 0.5), 0.045, mir=True)
    limb("bark", (0, 0, 2.05), (0, 0, 2.5), 0.025)
    box("side_color", (0.2, 0, 2.38), (0.38, 0.02, 0.2))


# --- Brineguard
@model(1.65)
def brineguard_admiral_octavia():
    for s in (1, -1):
        path("steel", [(0.28 * s, 0, 0.75), (0.42 * s, -0.15, 0.45), (0.38 * s, 0, 0.1)], 0.13, 0.11)
        box("dark", (0.38 * s, -0.06, 0.07), (0.3, 0.5, 0.14))
    ball("teal", (0, 0, 1.0), (0.52, 0.45, 0.42))
    ring("gold", (0, 0, 1.32), 0.4, 0.06, n=14)
    ball("glass", (0, 0, 1.6), (0.42, 0.42, 0.42))
    ball("octo", (0, 0.02, 1.62), (0.25, 0.25, 0.28))
    eyes("white", 0.1, -0.2, 1.62, 0.07)
    eyes("black", 0.1, -0.265, 1.62, 0.035)
    box("navy", (0, 0.0, 1.92), (0.46, 0.18, 0.12), top=0.6)
    box("side_color", (0, -0.43, 1.02), (0.3, 0.06, 0.3))
    for i, (x, z, y) in enumerate(((0.75, 1.35, -0.35), (0.95, 0.95, -0.35), (0.8, 0.6, -0.45))):
        path("octo", [(0.42, 0, 1.1 - i * 0.12), (x * 1.05, 0, z - 0.05), (x, y, z)], 0.075, 0.05, mir=True)
        limb("dark", (x, y + 0.08, z), (x, y - 0.35, z), 0.05, n=7, mir=True)
        limb("gold", (x, y - 0.32, z), (x, y - 0.38, z), 0.065, n=7, mir=True)


@model(0.95)
def brineguard_doctor_mimsy():
    for i, (x, y, t) in enumerate(circle(8, 0.55, PI / 8)):
        path("octo", [(x * 0.3, y * 0.3, 0.4), (x * 0.85, y * 0.85, 0.22), (x * 1.25, y * 1.25, 0.06), (x * 1.4, y * 1.4, 0.16)], 0.1, 0.03)
    ball("octo", (0, 0, 0.5), (0.27, 0.27, 0.25))
    ball("octo", (0, 0.05, 0.95), (0.36, 0.36, 0.4))
    eyes("white", 0.15, -0.24, 0.8, 0.09)
    eyes("black", 0.15, -0.32, 0.8, 0.045)
    ring("gold", (0.15, -0.32, 0.8), 0.1, 0.015, (PI / 2, 0, 0), 10)
    tophat("black", "side_color", 1.28, 0.17, 0.05)
    box("side_color", (0.08, -0.27, 0.52), (0.12, 0.05, 0.1), rot=(0, 0.3, 0), mir=True)
    box("brown", (0.75, -0.4, 0.3), (0.32, 0.2, 0.24))
    box("white", (0.75, -0.51, 0.3), (0.1, 0.02, 0.1), rot=(0, PI / 4, 0))
    path("octo", [(-0.2, -0.1, 0.5), (-0.55, -0.3, 0.7), (-0.6, -0.4, 1.0)], 0.08, 0.05)
    limb("steel", (-0.6, -0.4, 0.95), (-0.6, -0.45, 1.35), 0.025)
    ring("steel", (-0.6, -0.45, 1.42), 0.08, 0.025, (PI / 2, 0, 0), 6)
    ball("furlight", (0, 0, 0), 0.01, sub=1)


@model(1.8)
def brineguard_tidepool():
    disc("stonedark", (0, 0, 0.1), 1.8, 0.2, 13)
    for i, (x, y, t) in enumerate(circle(10, 1.45)):
        ball("stone" if i % 2 else "stonelight", (x, y, 0.3), (0.42, 0.38, 0.3), sub=1)
    cone("water", (0, 0, 0.32), 1.25, 1.25, 0.08, n=14)
    cone("steel", (0, 0.3, 0.9), 0.45, 0.42, 1.2, n=10)
    ball("glass", (0, 0.3, 1.65), 0.48)
    ball("glow_blue", (0, 0.3, 1.6), 0.22, sub=1)
    ring("side_color", (0, 0.3, 1.45), 0.46, 0.07, n=12)
    for s in (1, -1):
        path("gold", [(0.4 * s, 0.3, 0.9), (0.95 * s, 0.2, 0.95), (1.05 * s, -0.1, 0.3)], 0.08)
    for x, y, m in ((-0.7, -0.6, "pink"), (0.75, -0.65, "orange"), (-1.2, 0.5, "octo")):
        for i in range(4):
            limb(m, (x, y, 0.3), (x + 0.16 * C(i * 1.6), y + 0.16 * SN(i * 1.6), 0.75), 0.05, 0.03)
    ball("octo", (0.15, -0.7, 0.42), (0.2, 0.2, 0.2), sub=1)
    eyes("black", 0, 0, 0.05, 0.01)
    ball("white", (0.09, -0.88, 0.46), 0.045, sub=1)
    ball("white", (0.22, -0.88, 0.46), 0.045, sub=1)


# --- Echoveil
def bat(body, robe=True):
    if robe:
        cone(body, (0, 0, 0.5), 0.34, 0.2, 1.0, n=8)
    ball("bat", (0, 0, 1.05), (0.28, 0.24, 0.32))
    ball("bat", (0, -0.03, 1.5), (0.24, 0.23, 0.23))
    cone("bat", (0.19, 0.02, 1.85), 0.14, 0, 0.52, rot=(0, 0.3, 0), n=4, mir=True)
    cone("pink", (0.19, -0.04, 1.83), 0.08, 0, 0.38, rot=(0, 0.3, 0), n=4, mir=True)
    ball("bat", (0, -0.24, 1.43), (0.11, 0.09, 0.08), sub=1)
    ball("pink", (0, -0.33, 1.46), 0.035, sub=1)
    cone("white", (0.05, -0.29, 1.36), 0, 0.022, 0.09, n=4, mir=True)


@model(1.5)
def echoveil_duchess_noctelle():
    bat("wine")
    eyes("glow_red", 0.1, -0.23, 1.54, 0.04)
    ball("silk", (0, -0.04, 1.28), (0.3, 0.26, 0.1), sub=1)
    box("side_color", (0, -0.23, 0.95), (0.18, 0.05, 0.5), rot=(-0.12, 0, 0))
    crown(1.7, 0.13, -0.02)
    for s in (1, -1):
        path("bat", [(0.24 * s, 0.05, 1.2), (0.75 * s, 0.1, 1.75), (1.2 * s, 0.12, 1.55)], 0.055, 0.03)
        for x, z in ((1.22, 0.85), (0.9, 0.7), (0.55, 0.65)):
            limb("bat", (0.75 * s, 0.1, 1.75), (x * s, 0.12, z), 0.028, 0.012, n=4)
        pts = [(0.24, 0.05, 1.2), (0.55, 0.12, 0.65), (0.9, 0.12, 0.7), (1.22, 0.12, 0.85), (1.2, 0.12, 1.55)]
        for i, (p, q) in enumerate(zip(pts, pts[1:])):
            sheet("wine" if i % 2 else "purple", (0.75 * s, 0.1, 1.75), (p[0] * s, *p[1:]), (q[0] * s, *q[1:]))


@model(1.35)
def echoveil_brother_sonar():
    bat("cloth")
    box("side_color", (0, -0.17, 1.54), (0.42, 0.14, 0.09))
    path("side_color", [(0.05, 0.22, 1.52), (0.12, 0.38, 1.3)], 0.045, 0.02, mir=True)
    ring("brown", (0, 0, 0.78), 0.27, 0.035, n=10)
    for x, y, t in circle(9, 0.27):
        ball("wood", (x, y - 0.03, 1.24 - 0.06 * (y < 0)), 0.045, sub=1)
    path("bat", [(0.24, 0, 1.12), (0.48, -0.15, 0.95), (0.35, -0.45, 1.05)], 0.065, 0.05)
    path("bat", [(-0.24, 0, 1.12), (-0.48, -0.15, 0.95), (-0.5, -0.4, 1.05)], 0.065, 0.05)
    limb("wood", (-0.5, -0.42, 0), (-0.5, -0.42, 1.75), 0.03)
    for a, b in ((0.0, 0.0), (0.18, 0.06)):
        cone("gold", (-0.5 + a, -0.42, 1.55 - b), 0.1, 0.05, 0.14, n=8)
    limb("gold", (-0.5, -0.42, 1.68), (-0.28, -0.42, 1.62), 0.018, n=4)
    for i, r in enumerate((0.12, 0.2, 0.28)):
        ring("glow_blue", (0.35, -0.5 - i * 0.12, 1.08), r, 0.012, (PI / 2, 0, 0), 14)


@model(2.8)
def echoveil_belfry():
    disc("stonedark", (0, 0, 0.08), 1.2, 0.16, 9)
    box("stone", (0, 0, 1.0), (1.1, 1.1, 1.9), top=0.82)
    box("black", (0, -0.52, 0.5), (0.4, 0.12, 0.75), top=0.75)
    for x in (0.38, -0.38):
        for y in (0.38, -0.38):
            box("stonedark", (x, y, 2.35), (0.16, 0.16, 0.85))
    cone("violet", (0, 0, 3.15), 0.95, 0.03, 0.95, n=4, rot=(0, 0, PI / 4))
    box("side_color", (0, 0, 1.98), (1.05, 1.05, 0.1))
    cone("gold", (0, 0, 2.38), 0.27, 0.12, 0.42, n=10)
    ball("dark", (0, 0, 2.15), 0.08, sub=1)
    for i, r in enumerate((0.55, 0.75)):
        ring("glow_blue", (0, 0, 2.38), r + 0.1, 0.018, n=18)
    for x, y in ((0.3, -0.62), (-0.28, -0.6)):
        ball("bat", (x, y, 1.55), (0.1, 0.09, 0.2), sub=1)
        cone("bat", (x + 0.05, y, 1.34), 0, 0.04, 0.12, n=4)
        cone("bat", (x - 0.05, y, 1.34), 0, 0.04, 0.12, n=4)
    box("side_color", (0, -0.52, 1.3), (0.26, 0.05, 0.6))


# --- Facetborn
@model(1.5)
def facetborn_vertex():
    shard("glow_blue", (0, 0, 1.0), 0.3, 1.0)
    for x, y, t in circle(4, 0.3, PI / 4):
        shard("glass", (x, y, 0.45), 0.15, 0.85, (PI + 0.25 * SN(t), -0.25 * C(t), 0))
    shard("ice", (0, -0.02, 1.65), 0.2, 0.55, n=6)
    box("glow_violet", (0, -0.17, 1.66), (0.18, 0.04, 0.05))
    for s in (1, -1):
        shard("side_color", (0.42 * s, 0, 1.3), 0.17, 0.62, (0, 0.7 * s, 0))
        shard("ice", (0.6 * s, -0.2, 0.9), 0.1, 0.6, (PI - 0.4, 0, 0))
    ring("glow_blue", (0, 0.1, 1.35), 0.85, 0.02, (PI / 2, 0, 0), 3)
    for a in range(3):
        t = a * 2 * PI / 3
        shard("side_color", (0.85 * C(t), 0.1, 1.35 + 0.85 * SN(t) * -1), 0.09, 0.26)


@model(1.45)
def facetborn_the_flawed_one():
    for s in (1, -1):
        shard("purple", (0.24 * s, 0, 0.35), 0.2, 0.8, (PI, 0.1 * s, 0))
    shard("violet", (0, 0, 0.95), 0.42, 1.0, (0.1, 0, 0), 6)
    shard("purple", (0.22, 0.05, 1.15), 0.26, 0.9, (0, 0.4, 0))
    shard("violet", (0, -0.12, 1.55), 0.2, 0.5, (0.2, 0, 0))
    eyes("glow_red", 0.08, -0.29, 1.58, 0.04)
    path("glow_red", [(-0.2, -0.36, 1.2), (0, -0.41, 1.0), (-0.08, -0.4, 0.88), (0.12, -0.34, 0.7)], 0.025, n=4)
    shard("purple", (-0.55, -0.1, 1.2), 0.2, 0.7, (0.2, -0.7, 0))
    shard("glow_red", (-0.75, -0.4, 0.8), 0.13, 0.9, (PI - 0.5, 0, 0))
    shard("violet", (0.62, -0.15, 1.05), 0.13, 0.6, (PI - 0.3, 0.3, 0))
    shard("side_color", (0, 0.32, 1.3), 0.15, 0.85, (-0.5, 0, 0))
    shard("side_color", (-0.25, 0.3, 1.2), 0.11, 0.6, (-0.5, -0.4, 0))
    for x, y, z in ((0.8, 0.1, 1.5), (0.65, -0.4, 1.7), (-0.7, 0.2, 1.75), (0.4, -0.5, 0.25), (0.9, -0.2, 0.7)):
        shard("purple", (x, y, z), 0.06, 0.2, (x, y, z))


@model(1.4)
def facetborn_facet_formation():
    pts = circle(3, 1.15, -PI / 2)
    for i, (x, y, t) in enumerate(pts):
        shard(("ice", "glow_blue", "ice")[i], (x, y, 0.75), 0.24, 1.0, n=6)
        shard("side_color", (x, y, 1.35), 0.12, 0.35)
        for a in range(3):
            shard("glass", (x + 0.22 * C(a * 2.1), y + 0.22 * SN(a * 2.1), 0.3), 0.1, 0.5, (PI, 0, 0))
        nx, ny, _ = pts[(i + 1) % 3]
        for z in (0.35, 0.8, 1.2):
            limb("glow_blue", (x, y, z), (nx, ny, z), 0.018, n=4)
    cone("glass", (0, 0, 0.75), 1.05, 1.05, 0.9, n=3, rot=(0, 0, PI))


# --- Cogwick
def gnome(body, left, right, hat="side_color", beard="white"):
    small("skin", body, "brown", left, right, w=0.95, head=0.26)
    ball("skin", (0, -0.29, 1.17), 0.075, sub=1)
    eyes("black", 0.09, -0.25, 1.24, 0.03)
    if hat:
        path(hat, [(0, 0, 1.36), (0.02, 0.03, 1.7), (0.1, 0.1, 1.95)], 0.28, 0.02, n=8)
    if beard:
        cone(beard, (0, -0.2, 0.92), 0.03, 0.2, 0.42, rot=(-0.15, 0, 0), n=7)


def gear(m, loc, r, d=0.1, n=8):
    x, y, z = loc
    limb(m, (x, y - d / 2, z), (x, y + d / 2, z), r, n=12)
    for a in range(n):
        t = a * 2 * PI / n
        box(m, (x + r * 1.08 * C(t), y, z + r * 1.08 * SN(t)), (r * 0.35, d, r * 0.35), rot=(0, -t, 0))
    limb("dark", (x, y - d / 2 - 0.02, z), (x, y + d / 2 + 0.01, z), r * 0.3, n=8)


@model(1.05)
def cogwick_professor_pim():
    gnome("teal", (0.45, -0.35, 0.95), (-0.42, -0.35, 0.75))
    ring("gold", (0.09, -0.26, 1.24), 0.075, 0.018, (PI / 2, 0, 0), 8, True)
    ring("brown", (0, 0, 0.48), 0.24, 0.04, n=9)
    gear("gold", (0.45, -0.4, 1.17), 0.14, 0.06)
    limb("steel", (-0.42, -0.35, 0.65), (-0.42, -0.6, 1.0), 0.03)
    box("steel", (-0.42, -0.62, 1.04), (0.18, 0.06, 0.12))
    box("brown", (0, 0.3, 0.72), (0.4, 0.24, 0.46))
    path("steel", [(0.12, 0.35, 0.95), (0.3, 0.4, 1.35), (0.45, 0.2, 1.6)], 0.025)
    ball("glow_amber", (0.46, 0.17, 1.6), 0.07, sub=1)
    limb("paper", (-0.18, 0.35, 0.8), (-0.24, 0.35, 1.25), 0.05)


@model(1.15)
def cogwick_tilda_tock():
    gnome("pink", (0.52, -0.15, 1.0), (-0.52, -0.2, 0.95), hat=None, beard=None)
    cone("side_color", (0, 0, 0.36), 0.62, 0.2, 0.6, n=12)
    ring("gold", (0, 0, 0.1), 0.6, 0.035, n=14)
    for x, y, t in circle(6, 0.4, 0.26):
        limb("gold", (x * 1.02, y * 1.02, 0.36), (x * 1.12, y * 1.12, 0.36), 0.08, n=8)
    ball("orange", (0, 0.05, 1.32), (0.27, 0.24, 0.2))
    ball("orange", (0.2, 0.05, 1.5), 0.13, sub=1, mir=True)
    ring("gold", (0, 0.08, 0.72), 0.02, 0.02)
    limb("gold", (0, 0.15, 0.72), (0, 0.42, 0.72), 0.03)
    ring("gold", (0.1, 0.46, 0.72), 0.1, 0.03, (PI / 2, 0, 0), 9, True)
    for x in (0.7, 0.95, -0.75):
        ball("steel", (x, -0.45, 0.09), (0.08, 0.13, 0.08), sub=1)
        ball("steel", (x + 0.05, -0.53, 0.17), 0.035, sub=1)
        ball("steel", (x - 0.05, -0.53, 0.17), 0.035, sub=1)
        path("gold", [(x, -0.33, 0.1), (x + 0.03, -0.22, 0.2)], 0.012)


@model(1.9)
def cogwick_stomper():
    for s in (1, -1):
        path("steel", [(0.45 * s, 0.05, 1.0), (0.62 * s, -0.25, 0.65), (0.55 * s, 0.05, 0.18)], 0.13, 0.12)
        gear("gold", (0.66 * s, -0.3, 0.65), 0.16, 0.1)
        box("dark", (0.55 * s, -0.05, 0.1), (0.42, 0.72, 0.2), top=0.85)
    ball("wood", (0, 0.05, 1.3), (0.68, 0.58, 0.5))
    for z, r in ((1.1, 0.64), (1.5, 0.64)):
        ring("steel", (0, 0.05, z), r, 0.05, n=14)
    box("side_color", (0, -0.5, 1.2), (0.5, 0.12, 0.34))
    for x in (-0.2, 0.2):
        ball("skin", (x, -0.05, 1.86), 0.15, sub=1)
        path("side_color" if x > 0 else "red", [(x, -0.05, 1.95), (x + 0.02, 0.0, 2.2)], 0.15, 0.01, n=7)
        cone("white", (x, -0.16, 1.75), 0.02, 0.1, 0.16, n=6)
    limb("dark", (0.8, 0.2, 1.4), (0.8, -0.75, 1.4), 0.13, 0.15, n=9)
    limb("gold", (0.8, -0.7, 1.4), (0.8, -0.8, 1.4), 0.19, n=9)
    path("steel", [(-0.6, 0, 1.4), (-0.95, -0.1, 1.35), (-0.95, -0.5, 1.2)], 0.08)
    gear("steel", (-0.95, -0.55, 1.2), 0.24, 0.05, 10)
    limb("dark", (-0.3, 0.45, 1.6), (-0.3, 0.55, 2.1), 0.08)
    ball("white", (-0.3, 0.57, 2.25), 0.13, sub=1)


# --- Gorrakai
def orc(body, legs, left, right, w=1.35):
    human("orc", body, legs, left, right, w=w, sleeves="orc", head=0.21, hz=1.66)
    box("orc", (0, -0.12, 1.55), (0.3, 0.22, 0.16))
    cone("bone", (0.1, -0.25, 1.64), 0.035, 0.005, 0.16, n=5, mir=True)
    cone("orc", (0.27, 0, 1.7), 0.06, 0, 0.24, rot=(0, 1.2, 0), n=4, mir=True)
    eyes("glow_amber", 0.085, -0.2, 1.73, 0.028)


@model(1.5)
def gorrakai_warmother_ursha():
    orc("brown", "dark", (0.8, -0.35, 1.0), (-0.75, -0.35, 1.2))
    path("red", [(0, 0.05, 1.86), (0, 0.18, 1.95), (0, 0.3, 1.6), (0, 0.32, 1.2)], 0.12, 0.05)
    ball("cloth", (0, 0.05, 1.42), (0.55, 0.3, 0.15), sub=1)
    box("side_color", (0, -0.22, 0.78), (0.32, 0.06, 0.55), top=1.2)
    ring("gold", (0, 0, 0.9), 0.33, 0.05, n=10)
    for s, x in ((1, 0.8), (-1, -0.75)):
        z = 1.0 if s > 0 else 1.2
        limb("wood", (x, -0.2, z - 0.25), (x, -0.6, z + 0.55), 0.04)
        box("steel", (x, -0.72, z + 0.45), (0.06, 0.4, 0.42), rot=(-0.45, 0, 0), top=1.4)
    box("red", (0.1, -0.21, 1.69), (0.05, 0.03, 0.2), rot=(0, 0.3, 0))
    for i in range(5):
        ball("bone", (-0.2 + i * 0.1, -0.24 - 0.02 * (2 - abs(i - 2)), 1.36 - 0.03 * (2 - abs(i - 2))), 0.04, sub=1)


@model(1.45)
def gorrakai_skarn_one_drum():
    orc("dark", "brown", (0.62, -0.62, 1.35), (-0.6, -0.55, 1.5), w=1.2)
    limb("wood", (0, -0.35, 0.95), (0, -0.85, 1.05), 0.36, 0.4, n=11)
    limb("cloth", (0, -0.85, 1.05), (0, -0.88, 1.055), 0.38, n=11)
    for t in (0.38, 0.8):
        limb("side_color", (0, -t - 0.0, 0.95 + t * 0.12), (0, -t - 0.05, 0.96 + t * 0.12), 0.42, n=11)
    path("brown", [(0.3, -0.45, 1.15), (0.3, -0.05, 1.45), (0.1, 0.2, 1.4), (-0.3, 0.05, 1.15)], 0.035)
    for s, x, z in ((1, 0.62, 1.35), (-1, -0.6, 1.5)):
        limb("bone", (x, -0.55, z - 0.05), (x * 0.65, -0.95, z + 0.15), 0.035)
        ball("bone", (x * 0.62, -0.98, z + 0.16), 0.09, sub=1)
    for i in range(4):
        cone("side_color", (0, -0.05 + i * 0.09, 1.93 - i * 0.05), 0.06, 0, 0.3, rot=(-0.2 - i * 0.25, 0, 0), n=4)


@model(2.6)
def gorrakai_moot_stone():
    disc("bark", (0, 0, 0.05), 1.9, 0.1, 11)
    box("stonedark", (0, 0.3, 1.35), (0.95, 0.55, 2.6), rot=(0.04, 0.03, 0), top=0.65)
    for i in range(3):
        box("glow_red", (0, -0.0 + i * 0.01, 1.0 + i * 0.5), (0.4 - i * 0.07, 0.1, 0.07), rot=(0, 0.5 - i * 0.5, 0))
        box("glow_red", (0, -0.0 + i * 0.01, 1.0 + i * 0.5), (0.07, 0.1, 0.34 - i * 0.04), rot=(0, 0.2 * i, 0))
    for s in (1, -1):
        path("bone", [(0.75 * s, 0.1, 0.05), (1.15 * s, 0.05, 0.9), (0.85 * s, 0.0, 1.7)], 0.14, 0.03)
        limb("wood", (1.35 * s, -0.4, 0), (1.35 * s, -0.4, 1.9), 0.05)
        box("side_color", (1.35 * s, -0.46, 1.35), (0.45, 0.03, 0.8), top=1)
        ball("bone", (1.35 * s, -0.4, 1.98), 0.15, sub=1)
    ring("stone", (0, -0.85, 0.15), 0.35, 0.1, n=9)
    flames(0, -0.85, 0.12, 0.9)
    box("steel", (0.45, -0.5, 0.5), (0.05, 0.1, 0.9), rot=(0, 0.25, 0))


# --- Blackquill
def crow(w=0.95):
    bird("feather", "featherlight", "bee", w=w, beaklen=0.38)
    eyes("white", 0.11, -0.23, 1.3, 0.045)
    eyes("black", 0.11, -0.265, 1.3, 0.025)
    for i in (-1, 0, 1):
        limb("feather", (0, 0.25, 0.5), (0.15 * i, 0.75, 0.25), 0.09, 0.03, n=4)


@model(1.3)
def blackquill_captain_jackdaw():
    crow()
    box("side_color", (0, 0.03, 0.78), (0.74, 0.62, 0.36), top=0.85)
    box("cloth", (0, -0.25, 0.78), (0.2, 0.12, 0.38))
    ring("brown", (0, 0, 0.58), 0.35, 0.045, n=10)
    box("gold", (0, -0.36, 0.58), (0.12, 0.04, 0.1))
    box("black", (0, 0, 1.5), (0.7, 0.42, 0.1), top=0.8)
    cone("black", (0, 0.02, 1.6), 0.25, 0.17, 0.2, n=8)
    path("side_color", [(0.2, 0.05, 1.58), (0.32, 0.2, 1.85), (0.3, 0.42, 1.85)], 0.05, 0.02)
    box("black", (-0.11, -0.265, 1.3), (0.14, 0.03, 0.1))
    wing("feather", 1, ((0.75, -0.2, 0.8), (0.7, -0.1, 0.6), (0.6, 0, 0.45)))
    wing("feather", -1, ((0.7, -0.45, 1.2), (0.72, -0.35, 1.0), (0.65, -0.2, 0.75)))
    limb("steel", (-0.72, -0.38, 1.2), (-0.8, -0.8, 1.85), 0.045, 0.01, n=4)
    ring("gold", (-0.72, -0.4, 1.23), 0.1, 0.02, (0.6, 0, 0), 8)
    path("steel", [(0.72, -0.12, 0.8), (0.74, -0.35, 0.78), (0.86, -0.42, 0.88), (0.74, -0.45, 1.0)], 0.03)


@model(1.25)
def blackquill_madam_corvina():
    crow(0.9)
    cone("wine", (0, 0.03, 0.55), 0.48, 0.28, 0.75, n=9)
    box("side_color", (0, -0.03, 0.95), (0.62, 0.56, 0.12), top=0.8)
    cone("wine", (0, 0, 1.48), 0.4, 0.37, 0.03, n=11)
    cone("wine", (0, 0, 1.56), 0.19, 0.16, 0.15, n=9)
    limb("side_color", (0.12, 0.05, 1.58), (0.32, 0.25, 1.95), 0.06, 0.01, n=4)
    for x, y, t in circle(7, 0.24):
        ball("white", (x, y - 0.05, 1.03), 0.045, sub=1)
    wing("feather", 1, ((0.6, -0.4, 1.0), (0.65, -0.25, 0.8), (0.6, -0.05, 0.6)))
    wing("feather", -1, ((0.6, -0.4, 0.95), (0.65, -0.25, 0.75), (0.6, -0.05, 0.55)))
    for i in range(5):
        limb("gold", (0.6, -0.45, 1.0), (0.6 + 0.3 * C(0.5 + i * 0.5), -0.47, 1.0 + 0.3 * SN(0.5 + i * 0.5)), 0.05, 0.05, n=4)
    limb("gold", (-0.6, -0.45, 0.98), (-0.6, -0.5, 0.98), 0.12, n=9)
    shard("glow_blue", (-0.6, -0.47, 1.18), 0.07, 0.22)
    small_crow = (0.55, 0.2, 1.45)
    ball("feather", small_crow, (0.1, 0.14, 0.11), sub=1)
    ball("feather", (0.55, 0.08, 1.57), 0.07, sub=1)
    limb("bee", (0.55, 0.02, 1.57), (0.55, -0.1, 1.55), 0.025, 0)


@model(2.9)
def blackquill_crows_nest():
    disc("bark", (0, 0, 0.05), 1.4, 0.1, 10)
    box("wood", (0, 0.1, 0.6), (1.5, 1.1, 1.0), top=1.15)
    box("bark", (0, 0.1, 1.13), (1.9, 1.45, 0.1))
    box("black", (0, -0.5, 0.5), (0.42, 0.1, 0.75))
    box("glow_amber", (0.5, -0.52, 0.65), (0.24, 0.08, 0.24), mir=True)
    limb("bark", (0, 0.2, 1.1), (0, 0.2, 3.5), 0.09, 0.05)
    cone("wood", (0, 0.2, 2.65), 0.32, 0.42, 0.35, n=9)
    limb("bark", (-0.85, 0.2, 2.2), (0.85, 0.2, 2.2), 0.04)
    box("dark", (0, 0.15, 1.75), (1.4, 0.04, 0.8), top=1.1)
    box("side_color", (0, 0.12, 1.75), (0.35, 0.03, 0.35), rot=(0, PI / 4, 0))
    box("side_color", (0.22, 0.2, 3.35), (0.4, 0.02, 0.24))
    for x, y in ((-0.9, -0.7), (-0.6, -0.9), (0.85, -0.75)):
        box("woodlight", (x, y, 0.22), (0.34, 0.34, 0.32), rot=(0, 0, x))
    ball("gold", (0.85, -0.75, 0.42), (0.16, 0.16, 0.08), sub=1)
    ball("feather", (0, 0.15, 2.95), (0.15, 0.2, 0.16), sub=1)
    ball("feather", (0, 0.0, 3.1), 0.1, sub=1)
    limb("bee", (0, -0.08, 3.1), (0, -0.25, 3.08), 0.035, 0)


# --- Gilded Mire
def toad(z=0.0, w=1.0, x=0.0):
    ball("toad", (0, 0, z + 0.5), (0.5 * w, 0.42 * w, 0.45))
    ball("toadlight", (0, -0.12, z + 0.45), (0.4 * w, 0.35 * w, 0.36))
    ball("toad", (0, -0.08, z + 0.98), (0.42, 0.34, 0.24))
    box("dark", (0, -0.4, z + 0.93), (0.5, 0.04, 0.03))
    ball("toad", (0.22, -0.12, z + 1.2), 0.12, sub=1, mir=True)
    ball("glow_amber", (0.22, -0.2, z + 1.22), 0.085, sub=1, mir=True)
    ball("black", (0.22, -0.275, z + 1.22), (0.05, 0.02, 0.025), sub=1, mir=True)


@model(1.6)
def gilded_baron_bogsworth():
    before = set(bpy.data.objects)
    toad(0.75, 1.15)
    for o in set(bpy.data.objects) - before:
        o.location.y += 0.05
    tophat("black", "gold", 2.05, 0.17)
    box("side_color", (0.24, -0.35, 1.25), (0.3, 0.14, 0.5), rot=(0, 0.15, 0), mir=True)
    ring("gold", (-0.22, -0.26, 1.97), 0.1, 0.015, (PI / 2, 0, 0), 10)
    ball("toad", (0.3, -0.55, 0.85), (0.2, 0.35, 0.12), sub=1, mir=True)
    box("wine", (0, 0.08, 0.72), (1.2, 1.0, 0.14))
    box("gold", (0, 0.55, 1.2), (1.2, 0.12, 1.1), top=0.8)
    box("wine", (0, 0.48, 1.2), (0.95, 0.06, 0.85), top=0.8)
    box("gold", (0.6, 0.1, 0.92), (0.12, 0.85, 0.3), mir=True)
    limb("wood", (0.7, -1.0, 0.65), (0.7, 1.1, 0.65), 0.05, mir=True)
    for s in (1, -1):
        for y in (-0.85, 0.95):
            ball("toad", (0.7 * s, y, 0.38), (0.17, 0.15, 0.2), sub=1)
            ball("toad", (0.7 * s, y - 0.05, 0.58), 0.13, sub=1)
            box("dark", (0.7 * s, y - 0.05, 0.07), (0.28, 0.3, 0.14))
    path("toad", [(-0.5, -0.05, 1.4), (-0.78, -0.25, 1.4), (-0.75, -0.45, 1.65)], 0.09, 0.06)
    limb("gold", (-0.75, -0.46, 1.78), (-0.75, -0.51, 1.78), 0.14, n=10)


@model(1.25)
def gilded_lady_croakwell():
    path("toad", [(0.22, 0, 0.55), (0.4, -0.12, 0.35), (0.25, 0, 0.08)], 0.12, 0.07, mir=True)
    ball("toad", (0.25, -0.15, 0.05), (0.13, 0.25, 0.05), sub=1, mir=True)
    before = set(bpy.data.objects)
    toad(0.35, 0.72)
    del before
    box("side_color", (0, 0.03, 0.95), (0.62, 0.52, 0.42), top=0.9)
    box("white", (0, -0.26, 1.0), (0.2, 0.08, 0.32))
    path("toad", [(0.32, 0, 1.05), (0.6, -0.1, 0.95), (0.62, -0.35, 1.1)], 0.07, 0.055)
    path("toad", [(-0.32, 0, 1.05), (-0.58, -0.2, 1.0), (-0.55, -0.5, 1.15)], 0.07, 0.055)
    limb("steel", (-0.55, -0.52, 1.15), (-0.45, -1.3, 1.5), 0.022, 0.006, n=4)
    ball("gold", (-0.55, -0.55, 1.16), 0.08, sub=1)
    box("paper", (0.64, -0.4, 1.2), (0.26, 0.03, 0.36), rot=(-0.2, 0, 0.1))
    box("red", (0.64, -0.43, 1.12), (0.08, 0.02, 0.08))
    cone("black", (0, 0.02, 1.62), 0.4, 0.38, 0.03, n=10)
    cone("black", (0, 0.02, 1.71), 0.2, 0.18, 0.16, n=9)
    path("side_color", [(0.15, 0.05, 1.7), (0.35, 0.25, 1.9), (0.45, 0.45, 1.8)], 0.06, 0.02)
    path("wine", [(0, 0.28, 1.1), (0, 0.42, 0.6)], 0.25, 0.3, n=4)


@model(2.3)
def gilded_counting_house():
    disc("water", (0, 0, 0.04), 1.9, 0.08, 13)
    for x in (-0.8, 0.8):
        for y in (-0.6, 0.7):
            limb("bark", (x, y, 0), (x, y, 0.55), 0.09)
    box("wood", (0, 0.05, 0.55), (2.1, 1.8, 0.12))
    box("cloth", (0, 0.15, 1.1), (1.5, 1.15, 1.0))
    box("side_color", (0, 0.15, 1.75), (1.9, 1.55, 0.35), top=0.55)
    ball("gold", (0, 0.15, 2.0), (0.45, 0.4, 0.35))
    limb("gold", (0, 0.15, 2.3), (0, 0.15, 2.6), 0.05, 0)
    box("brown", (0, -0.44, 0.95), (0.42, 0.06, 0.7))
    limb("gold", (0, -0.47, 1.0), (0, -0.51, 1.0), 0.12, n=10)
    box("glow_amber", (0.5, -0.44, 1.1), (0.26, 0.05, 0.36), mir=True)
    for i, (x, y, n) in enumerate(((0.75, -0.65, 6), (0.55, -0.75, 3), (-0.75, -0.65, 4))):
        cone("gold", (x, y, 0.61 + n * 0.035), 0.12, 0.12, n * 0.07, n=9)
    for x, y in ((-1.4, -0.7), (1.45, 0.4), (-1.35, 0.6)):
        disc("leaf", (x, y, 0.1), 0.26, 0.03, 9)
    ball("pink", (-1.4, -0.7, 0.18), (0.1, 0.1, 0.09), sub=1)


# --- Aeonshell
def tortoise(shell_z=0.95):
    limb("tort", (0.22, 0, 0.5), (0.26, 0, 0.08), 0.15, 0.13, mir=True)
    ball("tort", (0.26, -0.08, 0.08), (0.17, 0.22, 0.08), sub=1, mir=True)
    ball("shell", (0, 0.18, shell_z), (0.55, 0.42, 0.58))
    ball("toadlight", (0, -0.1, shell_z - 0.02), (0.4, 0.25, 0.48))
    for a in range(5):
        t = a * 2 * PI / 5 + PI / 2
        ball("leafdark", (0.32 * C(t), 0.48, shell_z + 0.35 * SN(t)), (0.15, 0.09, 0.15), sub=1)
    limb("tort", (0, -0.12, shell_z + 0.35), (0, -0.3, shell_z + 0.6), 0.13, 0.12)
    ball("tort", (0, -0.35, shell_z + 0.72), (0.2, 0.23, 0.19))
    eyes("black", 0.12, -0.5, shell_z + 0.77, 0.035)


@model(1.5)
def aeonshell_elder_mossback():
    tortoise()
    ball("moss", (0, 0.25, 1.35), (0.46, 0.35, 0.24), sub=1)
    limb("bark", (0.1, 0.3, 1.5), (0.14, 0.32, 1.8), 0.04)
    ball("leaf", (0.15, 0.32, 1.92), (0.27, 0.25, 0.2), sub=1)
    path("white", [(0, -0.5, 1.58), (0, -0.52, 1.3), (0.02, -0.45, 1.0)], 0.12, 0.02)
    box("white", (0.12, -0.52, 1.84), (0.13, 0.05, 0.05), rot=(0, 0.25, 0), mir=True)
    path("tort", [(0.42, -0.05, 1.1), (0.65, -0.2, 0.95), (0.55, -0.5, 1.0)], 0.1, 0.08)
    path("tort", [(-0.42, -0.05, 1.1), (-0.65, -0.2, 0.95), (-0.6, -0.45, 1.1)], 0.1, 0.08)
    limb("bark", (-0.6, -0.48, 0), (-0.6, -0.48, 1.75), 0.04)
    cone("glass", (-0.6, -0.48, 1.85), 0.12, 0.02, 0.18, n=8)
    cone("glass", (-0.6, -0.48, 2.03), 0.02, 0.12, 0.18, n=8)
    cone("glow_amber", (-0.6, -0.48, 1.81), 0.09, 0.03, 0.1, n=8)
    disc("gold", (-0.6, -0.48, 1.75), 0.15, 0.03, 8)
    disc("gold", (-0.6, -0.48, 2.13), 0.15, 0.03, 8)
    ring("side_color", (0, 0.05, 0.82), 0.5, 0.05, n=12)


@model(1.25)
def aeonshell_tempest_tock():
    tortoise()
    limb("gold", (0, 0.55, 0.95), (0, 0.62, 0.95), 0.38, n=12)
    limb("white", (0, 0.61, 0.95), (0, 0.65, 0.95), 0.32, n=12)
    ring("side_color", (0, -0.36, 1.77), 0.2, 0.045, n=10)
    path("side_color", [(0.05, -0.15, 1.75), (0.2, 0.2, 1.8), (0.3, 0.6, 1.72)], 0.045, 0.02)
    path("side_color", [(-0.05, -0.15, 1.75), (0.05, 0.25, 1.72), (0.1, 0.65, 1.62)], 0.045, 0.02)
    ring("steel", (0.12, -0.52, 1.72), 0.08, 0.02, (PI / 2, 0, 0), 9, True)
    path("tort", [(0.42, -0.05, 1.1), (0.7, 0.05, 0.95), (0.75, -0.2, 0.75)], 0.09, 0.07)
    path("tort", [(-0.42, -0.05, 1.1), (-0.6, -0.35, 1.05), (-0.45, -0.6, 1.15)], 0.09, 0.07)
    limb("dark", (0.3, 0.6, 0.35), (0.3, 0.85, 0.35), 0.1, 0.14, mir=True)
    flames(0.3, 0.9, 0.25, 0.4)
    flames(-0.3, 0.9, 0.25, 0.4)
    ring("glow_blue", (0.26, 0, 0.06), 0.24, 0.025, n=12, mir=True)
    limb("gold", (-0.45, -0.62, 1.2), (-0.45, -0.67, 1.2), 0.11, n=10)


@model(2.6)
def aeonshell_hourglass_vault():
    disc("stone", (0, 0, 0.12), 1.35, 0.24, 8)
    disc("shell", (0, 0, 0.32), 1.1, 0.18, 8)
    cone("glass", (0, 0, 0.95), 0.75, 0.12, 1.05, n=12)
    cone("glass", (0, 0, 2.0), 0.12, 0.75, 1.05, n=12)
    cone("glow_amber", (0, 0, 0.62), 0.62, 0.2, 0.4, n=12)
    cone("glow_amber", (0, 0, 1.95), 0.08, 0.42, 0.55, n=12)
    limb("glow_amber", (0, 0, 0.8), (0, 0, 1.7), 0.02, n=5)
    disc("shell", (0, 0, 2.62), 1.0, 0.18, 8)
    ball("shell", (0, 0, 2.7), (0.75, 0.75, 0.38))
    for x, y, t in circle(4, 0.88, PI / 4):
        limb("gold", (x, y, 0.35), (x, y, 2.6), 0.07)
        box("side_color", (x, y, 1.45), (0.18, 0.18, 0.3))
    box("dark", (0, -1.0, 0.3), (0.5, 0.3, 0.3))
    ball("gold", (0.9, -0.9, 0.3), (0.2, 0.2, 0.1), sub=1)
    box("paper", (-0.85, -0.95, 0.28), (0.3, 0.35, 0.08), rot=(0, 0, 0.4))


# --- Cinderhoard
@model(2.0)
def cinderhoard_vexarra():
    ball("dragon", (0, 0.2, 0.95), (0.45, 0.75, 0.45))
    ball("orange", (0, 0.05, 0.85), (0.34, 0.65, 0.38))
    for y, k in ((-0.3, -0.45), (0.65, 0.7)):
        path("dragon", [(0.32, y, 0.8), (0.55, k + 0.1, 0.55), (0.48, k - 0.05, 0.08)], 0.16, 0.09, mir=True)
        ball("dark", (0.48, k - 0.15, 0.06), (0.14, 0.2, 0.06), sub=1, mir=True)
    path("dragon", [(0, -0.4, 1.15), (0, -0.7, 1.6), (0, -0.85, 1.95)], 0.24, 0.15, n=8)
    ball("dragon", (0, -0.95, 2.05), (0.22, 0.27, 0.2))
    box("dragon", (0, -1.25, 1.98), (0.24, 0.36, 0.16), top=0.8)
    ball("flame", (0, -1.45, 1.95), 0.05, sub=1)
    eyes("glow_amber", 0.15, -1.1, 2.12, 0.05)
    path("bone", [(0.12, -0.85, 2.2), (0.22, -0.6, 2.4), (0.2, -0.45, 2.6)], 0.055, 0.01, mir=True)
    path("dragon", [(0, 0.85, 0.95), (0.1, 1.35, 0.7), (0.4, 1.7, 0.45), (0.75, 1.75, 0.5)], 0.22, 0.04)
    shard("side_color", (0.88, 1.75, 0.52), 0.12, 0.35, (0, PI / 2, 0), 4)
    for i in range(6):
        cone("side_color", (0, -0.45 + i * 0.25, 1.42 - 0.02 * abs(i - 3) + 0.12 * (i == 0)), 0.07, 0, 0.22, n=4)
    for s in (1, -1):
        path("dragon", [(0.3 * s, 0.1, 1.25), (1.0 * s, 0.3, 2.1), (1.75 * s, 0.4, 1.75)], 0.08, 0.03)
        for x, y, z in ((1.75, 0.8, 0.95), (1.25, 0.9, 0.95), (0.75, 0.8, 1.05)):
            limb("dragon", (1.0 * s, 0.3, 2.1), (x * s, y, z), 0.035, 0.012, n=4)
        pts = [(0.3, 0.1, 1.25), (0.75, 0.8, 1.05), (1.25, 0.9, 0.95), (1.75, 0.8, 0.95), (1.75, 0.4, 1.75)]
        for p, q in zip(pts, pts[1:]):
            sheet("orange", (1.0 * s, 0.3, 2.1), (p[0] * s, *p[1:]), (q[0] * s, *q[1:]))


@model(0.95)
def cinderhoard_skitch():
    small("kobold", "brown", "kobold", (0.4, -0.38, 0.85), (-0.42, -0.35, 0.8), w=0.85, head=0.24)
    box("kobold", (0, -0.32, 1.12), (0.22, 0.3, 0.16), top=0.8)
    cone("bone", (0.13, 0.08, 1.45), 0.05, 0, 0.28, rot=(-0.4, 0.3, 0), n=5, mir=True)
    eyes("glow_amber", 0.12, -0.22, 1.27, 0.045)
    ring("gold", (0.12, -0.26, 1.27), 0.065, 0.013, (PI / 2, 0, 0), 9, True)
    path("kobold", [(0, 0.12, 0.45), (0.05, 0.5, 0.25), (0.3, 0.75, 0.3)], 0.1, 0.02)
    box("side_color", (0, -0.17, 0.66), (0.3, 0.04, 0.42), top=1.1)
    box("wine", (0.42, -0.45, 0.95), (0.36, 0.06, 0.42), rot=(-0.5, 0, 0))
    box("paper", (0.42, -0.49, 0.97), (0.3, 0.04, 0.35), rot=(-0.5, 0, 0))
    limb("white", (-0.42, -0.37, 0.8), (-0.52, -0.42, 1.25), 0.05, 0.01, n=4)
    ball("cloth", (0, 0.32, 0.8), (0.28, 0.22, 0.3), sub=1)
    ball("gold", (0.05, 0.35, 1.08), (0.15, 0.13, 0.08), sub=1)
    for x, y in ((0.4, 0.2), (-0.45, 0.1), (-0.3, -0.5)):
        disc("gold", (x, y, 0.02), 0.07, 0.03, 8)


@model(2.0)
def cinderhoard_the_hoard():
    disc("stonedark", (0, 0, 0.06), 1.9, 0.12, 11)
    for x, y, z, r in ((0, 0.2, 0.2, 1.1), (0.75, -0.2, 0.1, 0.7), (-0.8, -0.1, 0.1, 0.75), (0, -0.6, 0.05, 0.7)):
        ball("gold", (x, y, z), (r, r * 0.9, r * 0.6))
    for i in range(16):
        t = i * 2.4
        r = 0.5 + 0.075 * i
        limb("bee", (r * C(t), r * SN(t), 0.72 - i * 0.035), (r * C(t) + 0.03, r * SN(t), 0.76 - i * 0.035), 0.1, n=8)
    shard("glow_red", (0.45, -0.55, 0.62), 0.12, 0.35, (0.3, 0.5, 0))
    shard("glow_blue", (-0.6, -0.5, 0.6), 0.11, 0.35, (0.3, -0.5, 0))
    shard("glow_green", (0.1, -0.9, 0.5), 0.1, 0.3, (0.5, 0, 0))
    limb("steel", (-0.3, 0.3, 0.6), (-0.6, 0.4, 1.65), 0.05, 0.05, n=4)
    box("gold", (-0.57, 0.39, 1.5), (0.35, 0.06, 0.06), rot=(0, -0.28, 0))
    box("brown", (0.75, 0.35, 0.65), (0.6, 0.42, 0.4), rot=(0.1, 0.15, 0.3))
    box("bark", (0.75, 0.55, 0.98), (0.6, 0.1, 0.42), rot=(-0.3, 0.15, 0.3))
    for s in (1, -1):
        path("stone", [(1.45 * s, 0.5, 0), (1.5 * s, 0.45, 1.3), (0.95 * s, 0.4, 2.0)], 0.25, 0.1)
        box("side_color", (1.42 * s, 0.15, 1.1), (0.3, 0.03, 0.75))
    ball("bone", (0, 0.35, 1.0), 0.2, sub=1)


# --- Rimefolk
def penguin(w=1.0):
    bird("feather", "white", "orange", w=1.1 * w, beaklen=0.2)
    ball("white", (0.1, -0.17, 1.27), (0.1, 0.1, 0.12), sub=1, mir=True)
    eyes("black", 0.1, -0.26, 1.3, 0.035)


def flipper(s, tip):
    path("feather", [(0.34 * s, 0, 0.95), ((0.34 + tip[0]) / 2 * s + 0.05 * s, tip[1] / 2, (0.95 + tip[2]) / 2), (tip[0] * s, tip[1], tip[2])], 0.1, 0.05)


@model(1.4)
def rimefolk_emperor_augustin():
    penguin(1.1)
    crown(1.5, 0.19, -0.03)
    ball("bee", (0, -0.12, 1.02), (0.25, 0.2, 0.1), sub=1)
    box("side_color", (0, 0.32, 0.6), (0.85, 0.08, 1.15), rot=(0.2, 0, 0), top=0.65)
    ball("white", (0, 0.05, 1.05), (0.42, 0.36, 0.11), sub=1)
    flipper(1, (0.6, -0.35, 0.8))
    flipper(-1, (0.62, -0.38, 0.95))
    limb("wood", (-0.62, -0.42, 0), (-0.62, -0.42, 1.9), 0.035)
    box("ice", (-0.62, -0.42, 1.7), (0.42, 0.05, 0.32), top=1.3)
    limb("ice", (-0.62, -0.42, 1.85), (-0.62, -0.42, 2.25), 0.07, 0, n=5)
    box("side_color", (0.62, -0.46, 0.75), (0.4, 0.06, 0.55), top=1.15)
    shard("ice", (0.62, -0.51, 0.75), 0.1, 0.3, n=4)


@model(0.8)
def rimefolk_pip_snowdrift():
    disc("ice", (0, 0, 0.04), 1.05, 0.08, 11)
    ball("feather", (0, 0.1, 0.38), (0.34, 0.6, 0.29))
    ball("white", (0, 0.05, 0.3), (0.29, 0.55, 0.22))
    ball("feather", (0, -0.55, 0.62), (0.24, 0.23, 0.23))
    ball("white", (0.1, -0.7, 0.64), (0.09, 0.09, 0.11), sub=1, mir=True)
    eyes("black", 0.1, -0.79, 0.67, 0.033)
    limb("orange", (0, -0.75, 0.6), (0, -0.98, 0.57), 0.07, 0.01, n=5)
    path("feather", [(0.3, 0, 0.45), (0.65, 0.2, 0.5), (0.85, 0.45, 0.6)], 0.09, 0.04, mir=True)
    ring("steel", (0.1, -0.75, 0.8), 0.08, 0.022, (1.2, 0, 0), 9, True)
    ring("side_color", (0, -0.4, 0.5), 0.23, 0.06, (1.0, 0, 0), 11)
    path("side_color", [(0.1, -0.2, 0.65), (0.2, 0.3, 0.85), (0.15, 0.75, 0.8)], 0.055, 0.03)
    limb("orange", (0.13, 0.6, 0.35), (0.16, 0.9, 0.4), 0.05, 0.07, mir=True)
    for x, y, r in ((0.6, 0.7, 0.13), (-0.6, 0.75, 0.16), (0.25, 1.0, 0.12), (-0.25, 1.05, 0.14), (0.75, 0.15, 0.09)):
        ball("white", (x, y, r + 0.05), r, sub=1)


@model(1.9)
def rimefolk_ice_fort():
    disc("white", (0, 0, 0.05), 1.95, 0.1, 13)
    ball("ice", (0, 0.2, 0.15), (1.2, 1.1, 1.15))
    for z, r in ((0.45, 1.18), (0.8, 1.02), (1.08, 0.75)):
        ring("white", (0, 0.2, z), r * 0.97, 0.025, n=16)
    limb("ice", (0, -0.7, 0.35), (0, -1.25, 0.35), 0.5, n=10)
    limb("dark", (0, -1.2, 0.33), (0, -1.27, 0.33), 0.36, n=10)
    for x, y, t in circle(9, 1.65, 0.9):
        if y > -1.35:
            box("ice", (x, y, 0.42), (0.4, 0.3, 0.75), rot=(0, 0, t + PI / 2), top=0.85)
    limb("wood", (0, 0.2, 1.2), (0, 0.2, 2.0), 0.03)
    box("side_color", (0.27, 0.2, 1.85), (0.5, 0.02, 0.3))
    for s in (1, -1):
        shard("glow_blue", (0.75 * s, -1.15, 0.5), 0.13, 0.75)
        box("side_color", (1.05 * s, -0.75, 0.9), (0.25, 0.03, 0.45))
    for i in range(3):
        ball("white", (1.2 + (i % 2) * 0.22, -0.95 - i * 0.05, 0.17 + (i == 2) * 0.17), 0.13, sub=1)


# --- Pyrekin
@model(1.4)
def pyrekin_ashka_neverout():
    limb("flame", (0.1, 0, 0.75), (0.2, -0.1, 0.1), 0.12, 0.05, mir=True)
    cone("flame", (0, 0, 1.0), 0.2, 0.26, 0.6, n=8)
    cone("flameyellow", (0, -0.14, 1.0), 0.1, 0.14, 0.45, n=6)
    ball("flameyellow", (0, -0.03, 1.5), (0.18, 0.17, 0.2))
    eyes("black", 0.07, -0.18, 1.52, 0.03)
    for i, (x, h) in enumerate(((0, 0.8), (0.12, 0.55), (-0.12, 0.6), (0.2, 0.35), (-0.2, 0.35))):
        path("flame", [(x * 0.7, 0.03, 1.55), (x * 1.2, 0.12, 1.55 + h * 0.55), (x * 1.1, 0.3, 1.55 + h)], 0.1, 0.0)
    path("flame", [(0.24, 0, 1.2), (0.5, -0.05, 1.05), (0.55, -0.35, 1.2)], 0.075, 0.05)
    path("flame", [(-0.24, 0, 1.2), (-0.5, -0.1, 1.1), (-0.55, -0.4, 1.15)], 0.075, 0.05)
    for s, a in ((0.55, 0.3), (-0.55, -0.25)):
        limb("black", (s, -0.38, 1.1), (s, -0.42, 1.25), 0.035)
        limb("flameyellow", (s, -0.42, 1.25), (s + a, -0.8, 1.95), 0.06, 0.005, n=4)
    ring("side_color", (0, 0, 0.78), 0.22, 0.05, n=10)
    box("side_color", (0, -0.2, 0.6), (0.15, 0.04, 0.35))
    for x, y, z in ((0.5, 0.2, 0.4), (-0.45, 0.3, 0.7), (0.3, 0.4, 1.7), (-0.3, -0.4, 0.25)):
        ball("flameyellow", (x, y, z), 0.035, sub=1)


@model(1.25)
def pyrekin_old_hearth():
    for x, y, t in circle(9, 0.62):
        ball("stone" if int(t * 3) % 2 else "stonedark", (x, y, 0.15), (0.24, 0.21, 0.18), sub=1)
    for t in (0.3, 1.4, 2.5):
        limb("bark", (0.5 * C(t), 0.5 * SN(t), 0.15), (-0.35 * C(t), -0.35 * SN(t), 0.4), 0.1, 0.09)
    ball("flame", (0, 0, 0.8), (0.42, 0.38, 0.5))
    ball("flameyellow", (0, -0.12, 0.72), (0.31, 0.3, 0.38))
    for x, h in ((0, 0.7), (0.2, 0.45), (-0.2, 0.5)):
        path("flame", [(x, 0, 1.1), (x * 1.3 + 0.05, 0.03, 1.15 + h * 0.55), (x * 1.1 - 0.03, 0.02, 1.15 + h)], 0.17, 0.0)
    eyes("black", 0.12, -0.4, 0.85, 0.045)
    path("bark", [(-0.1, -0.415, 0.64), (0, -0.425, 0.655), (0.1, -0.415, 0.64)], 0.018)
    box("grey", (0.12, -0.41, 0.96), (0.14, 0.04, 0.045), rot=(0, 0.2, 0), mir=True)
    path("flame", [(0.36, 0, 0.85), (0.62, -0.15, 0.8), (0.62, -0.35, 1.0)], 0.09, 0.05)
    path("flame", [(-0.36, 0, 0.85), (-0.62, -0.15, 0.75), (-0.58, -0.38, 0.9)], 0.09, 0.05)
    limb("wood", (0.62, -0.38, 0.8), (0.62, -0.38, 1.25), 0.04)
    ball("flameyellow", (0.62, -0.38, 1.33), 0.1, sub=1)
    ring("side_color", (0, 0, 0.35), 0.5, 0.05, n=12)


@model(2.3)
def pyrekin_ember_forge():
    disc("black", (0, 0, 0.06), 1.6, 0.12, 9)
    cone("stonedark", (0, 0, 0.6), 1.05, 0.65, 1.0, n=8)
    cone("dark", (0, 0, 1.25), 0.6, 0.95, 0.4, n=8)
    ring("side_color", (0, 0, 1.43), 0.93, 0.07, n=12)
    flames(0, 0, 1.35, 1.7)
    for x, y, t in circle(4, 0.88, PI / 4):
        box("glow_red", (x * 0.98, y * 0.98, 0.5), (0.13, 0.13, 0.55), rot=(0, 0, t))
    for x, y, t in circle(3, 1.35, -PI / 6):
        path("black", [(x, y, 0), (x * 1.05, y * 1.05, 0.8), (x * 0.8, y * 0.8, 1.5)], 0.14, 0.03)
    for i in range(4):
        limb("bark", (-0.45 + i * 0.3, -1.25, 0.2), (-0.45 + i * 0.3, -1.55, 0.18), 0.12, n=7)
    limb("bark", (-0.3, -1.4, 0.38), (0.3, -1.4, 0.38), 0.1)


# --- Gelatinate
def slime(m, z, w, h):
    ball(m, (0, 0, z), (w, w * 0.92, h))
    disc(m, (0, 0, 0.05), w * 1.08, 0.1, 12)


@model(1.5)
def gelatinate_big_glorp():
    slime("slime", 0.75, 0.85, 0.72)
    eyes("white", 0.25, -0.7, 0.95, 0.15)
    eyes("black", 0.25, -0.83, 0.96, 0.075)
    path("dark", [(-0.25, -0.77, 0.58), (0, -0.82, 0.6), (0.25, -0.77, 0.58)], 0.035)
    box("white", (0.13, -0.81, 0.62), (0.08, 0.05, 0.08))
    for x, y, z, r in ((0.35, 0.1, 0.7, 0.2), (-0.38, 0.05, 0.6, 0.17), (0, 0.25, 1.0, 0.16)):
        ball("leafdark", (x, y, z), r, sub=1)
        ball("white", (x - 0.05, y - r, z + 0.03), 0.04, sub=1)
        ball("white", (x + 0.07, y - r, z + 0.03), 0.04, sub=1)
    box("wood", (-0.1, -0.1, 0.35), (0.25, 0.12, 0.2), rot=(0.4, 0.6, 0))
    ball("slime", (0.95, -0.2, 0.75), (0.2, 0.25, 0.2), sub=1)
    ball("slime", (-0.95, -0.25, 0.85), (0.2, 0.25, 0.2), sub=1)
    cone("side_color", (0, 0, 1.5), 0.3, 0.22, 0.14, n=9)
    cone("side_color", (0, -0.03, 1.44), 0.4, 0.38, 0.04, n=10)
    for x, y in ((0.9, -0.7), (-1.0, 0.4)):
        ball("slime", (x, y, 0.08), (0.18, 0.15, 0.08), sub=1)


@model(1.35)
def gelatinate_duchess_aspic():
    cone("slimepink", (0, 0, 0.45), 0.55, 0.2, 0.9, n=12)
    for x, y, t in circle(10, 0.52):
        ball("slimepink", (x, y, 0.1), 0.15, sub=1)
    cone("slimepink", (0, 0, 1.05), 0.17, 0.26, 0.4, n=9)
    ball("slimepink", (0, -0.02, 1.48), (0.22, 0.21, 0.24))
    eyes("black", 0.08, -0.2, 1.5, 0.035)
    path("wine", [(-0.05, -0.215, 1.4), (0.05, -0.215, 1.41)], 0.014)
    ball("slimepink", (0, 0.05, 1.75), (0.18, 0.17, 0.15), sub=1)
    crown(1.72, 0.17, 0.02)
    path("slimepink", [(0.25, 0, 1.18), (0.5, -0.1, 1.0), (0.5, -0.4, 1.1)], 0.07, 0.05, mir=True)
    ring("side_color", (0, 0, 0.88), 0.22, 0.05, n=10)
    ball("side_color", (0, -0.24, 0.88), 0.07, sub=1)
    disc("white", (0.5, -0.45, 1.12), 0.13, 0.03, 9)
    cone("white", (0.5, -0.45, 1.19), 0.05, 0.085, 0.1, n=8)
    for z, x, y in ((0.5, 0.15, -0.2), (0.35, -0.2, -0.15), (0.3, 0.1, 0.1)):
        ball("red", (x, y, z), 0.07, sub=1)
    path("wood", [(-0.5, -0.45, 1.05), (-0.5, -0.48, 1.35)], 0.015)
    for i in range(5):
        limb("silk", (-0.5, -0.48, 1.3), (-0.5 + 0.25 * C(0.6 + i * 0.5), -0.48, 1.3 + 0.25 * SN(0.6 + i * 0.5)), 0.03, 0.045, n=4)


@model(2.0)
def gelatinate_mixing_vat():
    disc("slime", (0, 0, 0.04), 1.7, 0.07, 13)
    cone("steel", (0, 0, 0.75), 0.75, 0.95, 1.3, n=12)
    ring("side_color", (0, 0, 1.38), 0.95, 0.09, n=14)
    ring("dark", (0, 0, 0.6), 0.83, 0.05, n=14)
    ball("slime", (0, 0, 1.4), (0.85, 0.85, 0.42))
    ball("slimeblue", (0.35, -0.2, 1.75), (0.3, 0.28, 0.27), sub=2)
    eyes("black", 0, 0, 1.4, 0.01)
    ball("black", (0.27, -0.46, 1.78), 0.045, sub=1)
    ball("black", (0.43, -0.46, 1.78), 0.045, sub=1)
    path("dark", [(-0.75, 0.3, 0.9), (-1.2, 0.2, 1.0), (-1.25, 0.1, 2.0), (-0.55, 0.05, 2.15), (-0.5, 0.05, 1.8)], 0.1)
    for x, y, m, r in ((1.1, -0.7, "slime", 0.32), (-0.9, -0.95, "slimepink", 0.27), (0.2, -1.2, "slimeblue", 0.24)):
        ball(m, (x, y, r * 0.75), (r, r, r * 0.85))
        ball("black", (x - 0.08, y - r * 0.9, r * 0.95), 0.04, sub=1)
        ball("black", (x + 0.08, y - r * 0.9, r * 0.95), 0.04, sub=1)
    box("glow_amber", (0, -0.88, 0.75), (0.3, 0.1, 0.3))


# --- Nine Courts
def cat(fur, body, legs, left, right, robe=False):
    small(fur, body, legs, left, right, w=0.9, head=0.28, robe=robe)
    cone(fur, (0.17, 0, 1.48), 0.12, 0, 0.27, rot=(0, 0.25, 0), n=4, mir=True)
    cone("pink", (0.17, -0.05, 1.46), 0.065, 0, 0.18, rot=(0, 0.25, 0), n=4, mir=True)
    ball("white", (0, -0.27, 1.11), (0.12, 0.07, 0.08), sub=1)
    ball("pink", (0, -0.34, 1.15), 0.03, sub=1)
    eyes("glow_green", 0.11, -0.26, 1.24, 0.05)
    for z in (1.08, 1.12):
        limb("white", (0.09, -0.3, 1.11), (0.4, -0.3, z), 0.008, n=3, mir=True)


@model(1.2)
def ninecourts_lord_whiskerton():
    cat("grey", "side_color", "white", (0.45, -0.2, 0.9), (-0.42, -0.42, 0.95))
    path("grey", [(0, 0.15, 0.45), (0.2, 0.5, 0.5), (0.3, 0.6, 0.95), (0.2, 0.6, 1.2)], 0.07, 0.05)
    ball("white", (0, -0.16, 0.9), (0.2, 0.12, 0.1), sub=1)
    box("black", (0, 0, 1.45), (0.66, 0.5, 0.05))
    cone("black", (0, 0.02, 1.54), 0.23, 0.2, 0.16, n=8)
    path("red", [(0.15, 0.05, 1.55), (0.35, 0.2, 1.75), (0.5, 0.4, 1.65)], 0.06, 0.02)
    box("wine", (0, 0.2, 0.65), (0.6, 0.04, 0.75), rot=(0.25, 0, 0), top=0.65)
    limb("steel", (-0.42, -0.45, 0.95), (-0.35, -1.15, 1.4), 0.02, 0.005, n=4)
    ball("gold", (-0.42, -0.47, 0.96), 0.075, sub=1)
    box("dark", (0.14, -0.08, 0.22), (0.2, 0.24, 0.3), mir=True)
    ring("gold", (0.11, -0.3, 1.24), 0.075, 0.012, (PI / 2, 0, 0), 10)


@model(1.1)
def ninecourts_granny_marmalade():
    cat("cat", "purple", "purple", (0.42, -0.42, 0.75), (-0.42, -0.42, 0.75), robe=True)
    path("cat", [(0, 0.2, 0.3), (0.3, 0.45, 0.15), (0.6, 0.2, 0.15), (0.65, -0.1, 0.2)], 0.08, 0.06)
    cone("side_color", (0, 0.03, 1.0), 0.42, 0.2, 0.28, n=9)
    cone("side_color", (0, 0.06, 1.42), 0.25, 0.15, 0.16, n=8)
    ring("gold", (0, 0.02, 1.36), 0.24, 0.025, n=11)
    for x in (-0.2, 0, 0.2):
        ball("gold", (x, -0.24 + abs(x) * 0.3, 1.34), 0.035, sub=1)
    ball("glass", (0, -0.62, 0.78), 0.21)
    ball("glow_violet", (0, -0.62, 0.78), 0.1, sub=1)
    cone("gold", (0, -0.62, 0.55), 0.16, 0.1, 0.1, n=8)
    cone("wine", (0, -0.62, 0.25), 0.42, 0.36, 0.5, n=9)
    for x, r in ((0.27, 0.3), (-0.27, -0.3)):
        box("paper", (x, -0.72, 0.52), (0.12, 0.18, 0.01), rot=(0, 0, r))


@model(2.4)
def ninecourts_cat_tower():
    disc("wine", (0, 0, 0.06), 1.3, 0.12, 12)
    for x, y, h, r in ((0, 0.2, 2.2, 0.5), (0.65, -0.2, 1.3, 0.42), (-0.65, -0.15, 0.8, 0.45)):
        limb("cloth", (x, y, 0.1), (x, y, h), 0.17, n=9)
        for k in range(int(h * 4)):
            ring("furlight", (x, y, 0.2 + k * 0.24), 0.175, 0.02, n=9)
        disc("side_color", (x, y, h), r, 0.12, 11)
    box("wine", (-0.65, -0.15, 1.15), (0.6, 0.6, 0.55), top=0.9)
    limb("black", (-0.65, -0.4, 1.12), (-0.65, -0.47, 1.12), 0.19, n=10)
    ball("glow_green", (-0.71, -0.49, 1.15), 0.03, sub=1)
    ball("glow_green", (-0.59, -0.49, 1.15), 0.03, sub=1)
    ball("cat", (0.65, -0.2, 1.45), (0.3, 0.24, 0.14))
    ball("cat", (0.45, -0.38, 1.47), 0.13, sub=1)
    cone("cat", (0.38, -0.36, 1.6), 0.05, 0, 0.1, n=4)
    cone("cat", (0.52, -0.36, 1.6), 0.05, 0, 0.1, n=4)
    path("cat", [(0.9, -0.2, 1.42), (1.05, -0.4, 1.25), (1.0, -0.45, 1.0)], 0.05, 0.03)
    ball("gold", (0, 0.2, 2.5), 0.2)
    crown(2.62, 0.17, 0.2)
    limb("silk", (0.3, -0.05, 2.2), (0.3, -0.15, 1.85), 0.01, n=3)
    ball("red", (0.3, -0.15, 1.8), 0.08, sub=1)
    ball("red", (0.2, -0.95, 0.24), 0.16, sub=1)


# --- Masquerade
@model(1.45)
def masquerade_the_impresario():
    human("black", "wine", "black", (0.6, -0.35, 1.45), (-0.55, -0.35, 1.1), w=0.92)
    box("white", (0, -0.17, 1.2), (0.16, 0.05, 0.4), top=1.4)
    ball("white", (0, -0.12, 1.68), (0.17, 0.12, 0.2))
    ball("black", (0.07, -0.22, 1.71), (0.045, 0.03, 0.03), sub=1, mir=True)
    path("red", [(-0.09, -0.235, 1.62), (0, -0.25, 1.57), (0.09, -0.235, 1.62)], 0.014)
    tophat("black", "side_color", 1.86, 0.18)
    box("side_color", (0, 0.24, 0.9), (0.95, 0.05, 1.3), rot=(0.12, 0, 0), top=0.5)
    cone("wine", (0, 0.03, 0.72), 0.32, 0.2, 0.4, n=8)
    limb("black", (-0.55, -0.35, 1.05), (-0.62, -0.75, 1.5), 0.02)
    limb("white", (-0.61, -0.7, 1.45), (-0.63, -0.8, 1.56), 0.025)
    for i in range(4):
        box("paper", (0.5 + i * 0.09, -0.42, 1.6 + 0.03 * (i in (1, 2))), (0.14, 0.01, 0.22), rot=(0, -0.45 + i * 0.3, 0))
        ball("red", (0.5 + i * 0.09, -0.43, 1.6), 0.025, sub=1)


@model(1.35)
def masquerade_nobody():
    human("dark", "grey", "dark", (0.35, -0.4, 1.2), (-0.45, -0.25, 0.95), w=0.88, sleeves="grey")
    cone("grey", (0, 0.02, 0.72), 0.36, 0.2, 0.6, n=8)
    cone("dark", (0, 0.04, 1.76), 0.27, 0.08, 0.42, n=8)
    ball("white", (0, -0.13, 1.68), (0.16, 0.1, 0.2))
    ring("side_color", (0, 0, 1.43), 0.19, 0.06, n=9)
    for i, (x, y, z, m, t) in enumerate(((0.38, -0.52, 1.3, "gold", 0), (0.75, -0.2, 1.75, "side_color", 0.4), (-0.7, -0.1, 1.7, "red", -0.4), (0.7, 0.1, 0.8, "purple", 0.6), (-0.75, -0.2, 0.75, "leaf", -0.5))):
        ball(m, (x, y, z), (0.13, 0.05, 0.17), (0, t, 0))
        ball("black", (x - 0.05, y - 0.05, z + 0.03), 0.03, sub=1)
        ball("black", (x + 0.05, y - 0.05, z + 0.03), 0.03, sub=1)
    ring("silk", (0, 0, 1.25), 0.85, 0.008, (0.5, 0, 0), 24)


@model(1.9)
def masquerade_mimic_chest():
    disc("moss", (0, 0, 0.04), 1.6, 0.08, 11)
    box("wood", (0, 0, 0.55), (1.8, 1.15, 0.8))
    before = set(bpy.data.objects)
    limb("wood", (-0.9, 0, 0), (0.9, 0, 0), 0.6, n=10)
    for x in (-0.85, 0, 0.85):
        limb("side_color", (x - 0.07, 0, 0), (x + 0.07, 0, 0), 0.63, n=10)
    for o in set(bpy.data.objects) - before:
        o.location.z += 1.4
        o.location.y += 0.28
    box("wine", (0, -0.05, 1.0), (1.6, 0.95, 0.2))
    for x in (-0.85, 0.85):
        box("side_color", (x, 0, 0.55), (0.14, 1.2, 0.84))
    for i in range(8):
        cone("white", (-0.75 + i * 0.215, -0.55, 1.06), 0.08, 0, 0.25, n=4)
        cone("white", (-0.75 + i * 0.215, -0.3, 1.2), 0, 0.075, 0.22, n=4)
    path("pink", [(0.1, -0.2, 1.05), (0.12, -0.7, 0.95), (0.18, -0.85, 0.45), (0.2, -1.15, 0.15)], 0.2, 0.14, n=6)
    eyes("glow_amber", 0.35, -0.28, 1.6, 0.14)
    eyes("black", 0.35, -0.4, 1.6, 0.055)
    box("gold", (-0.35, -0.59, 0.65), (0.26, 0.06, 0.3))
    for x, y in ((-0.7, -1.0), (0.75, -0.9), (-0.95, -0.8)):
        disc("gold", (x, y, 0.1), 0.1, 0.03, 8)


# --- Tempestari
def djinn(skin, top, left, right, w=1.0, z=0.0):
    for i in range(6):
        t = i * 1.3
        ball("storm" if i % 2 else "stormlight", (0.1 * C(t), 0.1 * SN(t), 0.1 + i * 0.15), (0.12 + i * 0.045, 0.12 + i * 0.045, 0.12))
    box(skin, (0, 0, 1.25), (0.46 * w, 0.3 * w, 0.55), top=1.35)
    box(top, (0, 0, 1.02), (0.5 * w, 0.34 * w, 0.13))
    ball(skin, (0, -0.03, 1.8), (0.21, 0.2, 0.22))
    eyes("glow_blue", 0.08, -0.21, 1.83, 0.035)
    for h in (left, right):
        s = 1 if h is left else -1
        path(skin, [(0.34 * w * s, 0, 1.45), ((0.34 * w * s + h[0]) / 2 + 0.12 * s, h[1] / 2 + 0.05, (1.45 + h[2]) / 2), h], 0.12 * w, 0.085 * w)
        ring("gold", (h[0], h[1] + 0.03, h[2]), 0.1 * w, 0.03, n=8)
        ball(skin, h, 0.095 * w, sub=1)


@model(1.5)
def tempestari_zephyrine():
    djinn("stormlight", "side_color", (0.65, -0.3, 1.75), (-0.65, -0.2, 1.2), w=0.8)
    box("side_color", (0, -0.03, 1.4), (0.42, 0.3, 0.2), top=1.1)
    path("white", [(0, 0.05, 1.95), (0.15, 0.3, 2.05), (0.5, 0.5, 1.95), (0.85, 0.55, 2.1)], 0.17, 0.02)
    path("side_color", [(0.65, -0.3, 1.8), (0.3, -0.1, 2.3), (-0.4, 0.1, 2.3), (-0.75, -0.05, 1.8), (-0.65, -0.2, 1.25)], 0.05, 0.05)
    ball("gold", (0, -0.2, 1.95), 0.04, sub=1)
    for x, z, r in ((-0.1, 2.65, 0.22), (0.15, 2.68, 0.25), (0.38, 2.62, 0.17), (-0.32, 2.6, 0.15)):
        ball("white", (x, 0, z), (r * 1.1, r, r * 0.75), sub=1)
    for i in range(3):
        ring("glow_blue", (0, 0, 0.3 + i * 0.25), 0.4 + i * 0.08, 0.015, (0.15, 0.1 * i, 0), 16)


@model(1.8)
def tempestari_thunder_uncle_bazhir():
    djinn("storm", "side_color", (0.95, -0.25, 1.2), (-0.95, -0.35, 1.8), w=1.7)
    ball("storm", (0, 0, 1.2), (0.52, 0.42, 0.35))
    path("white", [(0, -0.15, 1.65), (0, -0.26, 1.4), (0.03, -0.32, 1.1)], 0.18, 0.02)
    ball("white", (0.1, -0.22, 1.74), (0.12, 0.05, 0.05), (0, 0.3, 0), sub=1, mir=True)
    ball("side_color", (0, 0, 1.99), (0.27, 0.26, 0.17))
    ring("side_color", (0, 0, 1.93), 0.23, 0.06, n=11)
    shard("glow_blue", (0, -0.27, 2.02), 0.05, 0.16)
    path("glow_amber", [(-0.95, -0.35, 1.9), (-1.05, -0.4, 2.2), (-0.88, -0.4, 2.25), (-1.0, -0.42, 2.65)], 0.05, 0.02, n=4)
    path("glow_amber", [(-0.95, -0.35, 1.7), (-0.85, -0.4, 1.45), (-1.02, -0.4, 1.4), (-0.92, -0.42, 1.0)], 0.05, 0.01, n=4)
    ball("gold", (0, 0, 0.08), (0.24, 0.17, 0.11))
    path("gold", [(0.2, 0, 0.1), (0.42, 0, 0.14), (0.5, 0, 0.22)], 0.06, 0.03)
    ring("gold", (-0.28, 0, 0.1), 0.09, 0.02, (PI / 2, 0, 0), 8)


@model(3.0)
def tempestari_lightning_rod():
    disc("storm", (0, 0, 0.1), 1.2, 0.2, 9)
    cone("stormlight", (0, 0, 0.6), 0.75, 0.35, 0.9, n=8)
    ball("glow_blue", (0, 0, 1.2), 0.32)
    for x, y, t in circle(4, 0.55, PI / 4):
        path("gold", [(x, y, 0.8), (x * 1.0, y * 1.0, 1.3), (0, 0, 1.75)], 0.045)
        ball("gold", (x * 1.7, y * 1.7, 0.45), 0.15, sub=1)
        limb("gold", (x * 1.7, y * 1.7, 0.1), (x * 1.7, y * 1.7, 0.45), 0.04)
    limb("gold", (0, 0, 1.6), (0, 0, 2.7), 0.06, 0.02)
    for z, r in ((1.85, 0.22), (2.1, 0.17), (2.35, 0.12)):
        ring("side_color", (0, 0, z), r, 0.03, n=10)
    path("glow_amber", [(0, 0, 2.7), (0.14, -0.05, 2.9), (-0.03, -0.05, 2.97), (0.12, 0, 3.25)], 0.045, 0.045, n=4)
    for x, y, z, r in ((0, 0, 3.55, 0.5), (0.55, 0.05, 3.48, 0.38), (-0.55, 0, 3.48, 0.4), (0.2, 0.2, 3.75, 0.38), (-0.25, -0.1, 3.72, 0.34)):
        ball("storm", (x, y, z), (r, r * 0.85, r * 0.7))


# --- Athenaeum
def owl(w=1.0, body="owl"):
    ball(body, (0, 0.02, 0.62), (0.42 * w, 0.36 * w, 0.52))
    ball("owllight", (0, -0.13, 0.58), (0.32 * w, 0.28 * w, 0.42))
    ball(body, (0, -0.02, 1.25), (0.34, 0.3, 0.28))
    ball("owllight", (0.14, -0.22, 1.27), (0.16, 0.1, 0.17), sub=2, mir=True)
    eyes("glow_amber", 0.14, -0.3, 1.27, 0.085)
    eyes("black", 0.14, -0.375, 1.27, 0.04)
    cone("bee", (0, -0.35, 1.16), 0, 0.05, 0.14, n=4)
    cone(body, (0.24, -0.05, 1.53), 0.09, 0, 0.26, rot=(0, 0.45, 0), n=4, mir=True)
    box("bee", (0.15, -0.12, 0.05), (0.18, 0.3, 0.09), top=0.7, mir=True)


@model(1.3)
def athenaeum_headmistress_strixelle():
    owl(0.95)
    box("dark", (0, 0.05, 0.75), (0.84, 0.68, 0.6), top=0.7)
    box("side_color", (0.14, -0.29, 0.8), (0.12, 0.05, 0.6), rot=(0, 0.12, 0), mir=True)
    box("dark", (0, 0, 1.55), (0.68, 0.68, 0.04), rot=(0, 0, PI / 4))
    cone("dark", (0, 0, 1.5), 0.25, 0.22, 0.12, n=8)
    path("side_color", [(0, 0, 1.58), (0.38, -0.2, 1.57), (0.4, -0.22, 1.3)], 0.015, 0.03)
    ring("gold", (0.14, -0.38, 1.27), 0.11, 0.014, (PI / 2, 0, 0), 11, True)
    wing("owl", 1, ((0.6, -0.4, 0.9), (0.65, -0.25, 0.75), (0.6, -0.1, 0.55)))
    wing("owl", -1, ((0.62, -0.42, 1.0), (0.66, -0.25, 0.8), (0.6, -0.1, 0.6)))
    box("wine", (0.58, -0.48, 0.95), (0.36, 0.12, 0.46), rot=(0.1, 0, 0.1))
    box("gold", (0.58, -0.55, 0.97), (0.14, 0.02, 0.14), rot=(0, PI / 4, 0))
    limb("wood", (-0.62, -0.42, 0.85), (-0.75, -0.9, 1.6), 0.02, 0.01)


@model(1.1)
def athenaeum_hoot_the_unready():
    owl(0.85, "furlight")
    path("side_color", [(-0.3, -0.05, 0.98), (0, -0.27, 0.93), (0.3, -0.05, 0.98), (0, 0.27, 0.98), (-0.3, -0.05, 0.98)], 0.07)
    box("side_color", (0.12, -0.33, 0.72), (0.13, 0.05, 0.42), rot=(0, 0.1, 0))
    box("dark", (0.1, 0.0, 1.55), (0.6, 0.6, 0.04), rot=(0.1, 0.25, 0.5))
    box("brown", (0, 0.38, 0.72), (0.5, 0.26, 0.55))
    limb("paper", (0.12, 0.4, 0.95), (0.22, 0.42, 1.4), 0.05)
    limb("paper", (-0.1, 0.4, 0.95), (-0.14, 0.45, 1.3), 0.05)
    wing("furlight", 1, ((0.62, -0.35, 0.85), (0.62, -0.15, 0.65)))
    wing("furlight", -1, ((0.62, -0.35, 0.9), (0.62, -0.15, 0.65)))
    for i, (m, r) in enumerate((("wine", 0.1), ("teal", -0.12), ("bee", 0.05), ("navy", -0.08), ("leafdark", 0.12))):
        box(m, (0.62, -0.42, 0.92 + i * 0.095), (0.34, 0.26, 0.085), rot=(0, 0, r))
    for x, y, z in ((-0.65, -0.5, 1.2), (-0.5, -0.65, 0.4), (0.15, -0.7, 0.2), (-0.8, 0.1, 1.5)):
        box("paper", (x, y, z), (0.2, 0.01, 0.26), rot=(x, z, y))
    limb("white", (-0.62, -0.38, 0.9), (-0.7, -0.42, 1.25), 0.04, 0.005, n=4)


@model(2.6)
def athenaeum_library():
    disc("moss", (0, 0, 0.05), 1.7, 0.1, 12)
    for i, (m, w, r) in enumerate((("wine", 1.9, 0.0), ("teal", 1.75, 0.12), ("navy", 1.6, -0.08))):
        z = 0.32 + i * 0.44
        box(m, (0, 0.1, z), (w, 1.5, 0.42), rot=(0, 0, r))
        box("paper", (0.05, 0.05, z), (w - 0.06, 1.46, 0.3), rot=(0, 0, r))
        box("gold", (-w / 2 + 0.03, 0.1, z), (0.1, 1.0, 0.36), rot=(0, 0, r))
    cone("cloth", (0, 0.1, 1.85), 0.55, 0.5, 0.75, n=8)
    for x, y, t in circle(8, 0.53, PI / 8):
        limb("stonelight", (x, y + 0.1, 1.5), (x, y + 0.1, 2.2), 0.06)
    ball("side_color", (0, 0.1, 2.25), (0.62, 0.62, 0.45))
    limb("gold", (0.0, -0.1, 2.5), (0.25, -0.65, 2.85), 0.1, 0.13, n=8)
    box("bark", (0, -0.72, 0.4), (0.42, 0.1, 0.7), top=0.8)
    box("glow_amber", (0, -0.42, 1.8), (0.22, 0.05, 0.35))
    limb("white", (1.2, -0.7, 0.1), (1.35, -0.7, 1.2), 0.1, 0.01, n=4)
    cone("black", (1.18, -0.7, 0.2), 0.17, 0.12, 0.25, n=8)


# --- Larderfolk
def halfling(body, legs, left, right, hair="brown", w=1.05):
    small("skin", body, legs, left, right, w=w, head=0.27)
    ball(hair, (0, 0.06, 1.3), (0.28, 0.25, 0.23), sub=1)
    ball("skin", (0, -0.29, 1.17), 0.045, sub=1)
    eyes("black", 0.1, -0.26, 1.23, 0.03)
    ball("pink", (0.15, -0.24, 1.13), (0.05, 0.03, 0.035), sub=1, mir=True)
    ball("skin", (0.15, -0.1, 0.05), (0.12, 0.22, 0.07), sub=1, mir=True)


@model(1.1)
def larderfolk_chef_odo():
    halfling("white", "brown", (0.5, -0.3, 0.9), (-0.52, -0.3, 0.75), w=1.3)
    ball("white", (0, -0.05, 0.62), (0.35, 0.31, 0.3))
    box("side_color", (0, -0.32, 0.55), (0.4, 0.06, 0.45))
    cone("white", (0, 0.02, 1.5), 0.21, 0.23, 0.2, n=9)
    ball("white", (0, 0.02, 1.68), (0.31, 0.29, 0.17))
    path("brown", [(0.02, -0.3, 1.11), (0.14, -0.3, 1.08), (0.2, -0.27, 1.14)], 0.03, 0.01, mir=True)
    limb("wood", (0.5, -0.32, 0.7), (0.52, -0.42, 1.5), 0.03)
    ball("wood", (0.52, -0.43, 1.55), (0.1, 0.06, 0.13), sub=1)
    ball("dark", (0, 0.5, 0.75), (0.4, 0.36, 0.38))
    ring("dark", (0, 0.5, 1.02), 0.33, 0.05, n=12)
    cone("orange", (0, 0.5, 1.03), 0.3, 0.3, 0.05, n=11)
    limb("cloth", (0.1, 0.45, 1.05), (0.15, 0.45, 1.2), 0.05)
    limb("dark", (-0.52, -0.35, 0.75), (-0.6, -0.7, 0.8), 0.03)
    limb("dark", (-0.62, -0.88, 0.8), (-0.62, -0.88, 0.85), 0.2, n=10)
    ball("bee", (-0.62, -0.88, 0.87), (0.08, 0.08, 0.04), sub=1)


@model(1.05)
def larderfolk_rosie_underhedge():
    halfling("leafdark", "bark", (0.45, -0.35, 0.75), (-0.4, -0.4, 0.85), hair="orange", w=0.95)
    path("orange", [(0.2, 0.1, 1.2), (0.3, 0.05, 0.9)], 0.08, 0.04, mir=True)
    cone("side_color", (0, 0.04, 0.88), 0.34, 0.2, 0.2, n=8)
    path("side_color", [(0, 0.05, 1.33), (0, 0.15, 1.65), (0.1, 0.35, 1.65)], 0.28, 0.03, n=7)
    limb("wood", (-0.4, -0.42, 0.85), (-0.4, -0.45, 1.05), 0.03)
    path("wood", [(-0.4, -0.45, 1.05), (-0.52, -0.46, 1.25)], 0.03)
    path("wood", [(-0.4, -0.45, 1.05), (-0.28, -0.46, 1.25)], 0.03)
    path("silk", [(-0.52, -0.46, 1.25), (-0.4, -0.7, 1.15), (-0.28, -0.46, 1.25)], 0.012)
    path("cloth", [(0.45, -0.38, 0.75), (0.5, -0.4, 0.45)], 0.015)
    ball("rabbit", (0.5, -0.4, 0.35), (0.09, 0.09, 0.15), sub=1)
    for x, y, m in ((0.85, 0.1, "furlight"), (-0.85, 0.05, "wolf")):
        ball(m, (x, y, 0.38), (0.15, 0.32, 0.16), sub=1)
        ball(m, (x, y - 0.38, 0.52), (0.13, 0.16, 0.13), sub=1)
        limb(m, (x, y - 0.48, 0.49), (x, y - 0.64, 0.46), 0.06, 0.04)
        for dx in (-0.09, 0.09):
            limb(m, (x + dx, y - 0.2, 0.3), (x + dx, y - 0.2, 0), 0.04)
            limb(m, (x + dx, y + 0.22, 0.3), (x + dx, y + 0.22, 0), 0.04)
            ball("bark", (x + dx * 1.2, y - 0.35, 0.58), (0.035, 0.05, 0.09), sub=1)
        path(m, [(x, y + 0.3, 0.45), (x, y + 0.48, 0.65)], 0.035, 0.015)


@model(1.9)
def larderfolk_kitchen_hill():
    ball("moss", (0, 0.4, 0.0), (1.75, 1.4, 1.25))
    disc("moss", (0, 0, 0.04), 1.95, 0.08, 13)
    cone("woodlight", (0, -0.7, 0.62), 0.62, 0.62, 0.45, rot=(PI / 2, 0, 0), n=14)
    limb("side_color", (0, -0.9, 0.6), (0, -0.98, 0.6), 0.5, n=14)
    ball("gold", (0, -1.0, 0.6), 0.055, sub=1)
    limb("glow_amber", (0.95, -0.62, 0.7), (0.95, -0.72, 0.68), 0.22, n=10)
    limb("glow_amber", (-0.95, -0.62, 0.7), (-0.95, -0.72, 0.68), 0.22, n=10)
    ring("woodlight", (0.95, -0.7, 0.69), 0.23, 0.04, (PI / 2, 0, 0), 11, True)
    for x, y, h in ((0.55, 0.4, 0.6), (-0.6, 0.5, 0.45)):
        cone("stone", (x, y, 1.1 + h / 2), 0.17, 0.14, h + 0.3, n=8)
        ball("white", (x + 0.05, y, 1.5 + h), 0.16, sub=1)
        ball("white", (x + 0.18, y, 1.75 + h), 0.21, sub=1)
    box("wood", (1.15, -1.2, 0.35), (0.7, 0.4, 0.06))
    for x in (0.9, 1.4):
        box("bark", (x, -1.2, 0.17), (0.06, 0.34, 0.34))
    ball("orange", (1.05, -1.2, 0.44), (0.15, 0.13, 0.08), sub=1)
    ball("wood", (1.32, -1.2, 0.43), (0.1, 0.1, 0.07), sub=1)
    for i in range(4):
        ball("orange" if i % 2 else "leaf", (-1.4 + i * 0.22, -1.1 - i * 0.05, 0.16), 0.13, sub=1)


# --- Thistledown
def rabbit(fur, body, legs, left, right):
    small(fur, body, legs, left, right, w=0.85, head=0.25)
    path(fur, [(0.1, 0.03, 1.4), (0.15, 0.06, 1.7), (0.2, 0.12, 1.95)], 0.085, 0.045, mir=True)
    path("pink", [(0.1, -0.03, 1.42), (0.15, -0.01, 1.68), (0.19, 0.06, 1.88)], 0.04, 0.02, mir=True)
    ball(fur, (0.06, -0.24, 1.12), (0.08, 0.07, 0.06), sub=1, mir=True)
    ball("pink", (0, -0.3, 1.16), 0.03, sub=1)
    box("white", (0, -0.27, 1.05), (0.07, 0.03, 0.08))
    ball("white", (0, 0.24, 0.5), 0.12, sub=1)
    ball(fur, (0.14, -0.12, 0.06), (0.1, 0.26, 0.07), sub=1, mir=True)


@model(1.3)
def thistledown_general_clover():
    rabbit("rabbit", "side_color", "white", (0.42, -0.3, 0.7), (-0.42, -0.3, 1.0))
    eyes("black", 0.12, -0.23, 1.25, 0.04)
    for z in (0.55, 0.68, 0.8):
        ball("gold", (0.08, -0.17, z), 0.022, sub=1, mir=True)
    box("gold", (0.23, 0, 0.9), (0.18, 0.2, 0.05), mir=True)
    box("side_color", (0, 0.2, 0.55), (0.42, 0.04, 0.7), rot=(0.2, 0, 0), top=0.8)
    limb("wood", (-0.42, -0.32, 0.1), (-0.42, -0.32, 1.95), 0.022)
    box("side_color", (-0.68, -0.32, 1.75), (0.5, 0.02, 0.34))
    for a in range(4):
        t = a * PI / 2 + PI / 4
        ball("leaf", (-0.68 + 0.07 * C(t), -0.34, 1.75 + 0.07 * SN(t)), (0.055, 0.015, 0.055), sub=1)
    limb("steel", (0.42, -0.34, 0.65), (0.5, -0.8, 1.15), 0.035, 0.008, n=4)


@model(0.75)
def thistledown_hazelnut_the_dread():
    ball("white", (0, 0.15, 0.36), (0.3, 0.42, 0.32))
    ball("white", (0, -0.27, 0.65), (0.24, 0.25, 0.22))
    path("white", [(0.09, -0.2, 0.82), (0.15, -0.1, 1.1), (0.22, 0.05, 1.28)], 0.08, 0.04, mir=True)
    path("pink", [(0.09, -0.26, 0.85), (0.15, -0.17, 1.08), (0.21, -0.02, 1.22)], 0.038, 0.02, mir=True)
    eyes("glow_red", 0.13, -0.45, 0.7, 0.06)
    ball("pink", (0, -0.53, 0.63), 0.03, sub=1)
    cone("white", (0.05, -0.49, 0.5), 0, 0.04, 0.18, n=4, mir=True)
    ball("white", (0, 0.6, 0.38), 0.13, sub=1)
    ball("white", (0.2, -0.25, 0.09), (0.1, 0.2, 0.09), sub=1, mir=True)
    ball("white", (0.27, 0.3, 0.15), (0.13, 0.28, 0.15), sub=1, mir=True)
    ring("side_color", (0, -0.17, 0.47), 0.2, 0.045, (0.5, 0, 0), 11)
    for x, y, r in ((0.6, -0.4, 0.3), (-0.65, 0.2, -0.4), (-0.5, -0.55, 1.2), (0.6, 0.5, 2)):
        limb("bone", (x - 0.12 * C(r), y - 0.12 * SN(r), 0.05), (x + 0.12 * C(r), y + 0.12 * SN(r), 0.05), 0.03)
        ball("bone", (x + 0.13 * C(r), y + 0.13 * SN(r), 0.05), 0.045, sub=1)
        ball("bone", (x - 0.13 * C(r), y - 0.13 * SN(r), 0.05), 0.045, sub=1)
    ball("bone", (0.75, -0.05, 0.12), 0.12, sub=1)
    ball("black", (0.71, -0.16, 0.14), 0.03, sub=1)
    ball("black", (0.79, -0.16, 0.14), 0.03, sub=1)


@model(1.6)
def thistledown_warren():
    disc("moss", (0, 0, 0.04), 1.9, 0.08, 13)
    for x, y, r, h in ((0, 0.3, 1.1, 1.05), (1.0, -0.1, 0.65, 0.6), (-1.0, 0, 0.7, 0.7)):
        ball("moss", (x, y, 0), (r, r * 0.95, h))
    for x, y, z, r in ((0, -0.68, 0.38, 0.32), (1.0, -0.66, 0.24, 0.22), (-1.0, -0.65, 0.26, 0.23)):
        limb("bark", (x, y + 0.1, z), (x, y - 0.06, z), r * 1.15, n=11)
        limb("black", (x, y, z), (x, y - 0.08, z), r * 0.9, n=11)
    ball("glow_amber", (-0.05, -0.77, 0.4), 0.03, sub=1)
    ball("glow_amber", (0.08, -0.77, 0.4), 0.03, sub=1)
    ball("rabbit", (0.35, 0.1, 1.15), (0.15, 0.14, 0.15), sub=1)
    path("rabbit", [(0.3, 0.1, 1.25), (0.27, 0.12, 1.5)], 0.04, 0.025)
    path("rabbit", [(0.4, 0.1, 1.25), (0.43, 0.12, 1.5)], 0.04, 0.025)
    limb("wood", (-0.35, 0.3, 0.9), (-0.35, 0.3, 1.8), 0.03)
    box("side_color", (-0.1, 0.3, 1.65), (0.5, 0.02, 0.28))
    for i, (x, y) in enumerate(((-0.5, -1.2), (-0.2, -1.35), (0.45, -1.3), (0.75, -1.15), (1.5, 0.6), (-1.45, 0.75))):
        limb("leafdark", (x, y, 0.05), (x, y, 0.3), 0.015, n=4)
        for a in range(3):
            ball("leaf", (x + 0.07 * C(a * 2.1), y + 0.07 * SN(a * 2.1), 0.31), (0.065, 0.065, 0.02), sub=1)


# --- The Lingering
@model(1.5)
def lingering_the_lady_in_the_lamp():
    cone("spirit", (0, 0, 0.55), 0.12, 0.3, 0.7, n=8)
    path("spirit", [(0, 0, 0.3), (0.15, 0.15, 0.12), (0.4, 0.25, 0.06)], 0.13, 0.02)
    cone("spirit", (0, 0, 1.05), 0.27, 0.19, 0.5, n=8)
    ball("spirit", (0, -0.02, 1.5), (0.18, 0.17, 0.21))
    path("spirit", [(0, 0.08, 1.65), (0.05, 0.25, 1.3), (0.2, 0.4, 0.9)], 0.2, 0.04)
    eyes("white", 0.07, -0.18, 1.52, 0.035)
    path("spirit", [(0.2, 0, 1.22), (0.45, -0.25, 1.2), (0.5, -0.45, 1.4)], 0.06, 0.04)
    path("spirit", [(-0.2, 0, 1.22), (-0.42, -0.1, 0.95), (-0.45, -0.3, 0.8)], 0.06, 0.04)
    path("dark", [(0.5, -0.47, 1.4), (0.5, -0.52, 1.5), (0.5, -0.6, 1.42)], 0.018)
    cone("glow_amber", (0.5, -0.6, 1.18), 0.11, 0.11, 0.25, n=6)
    cone("dark", (0.5, -0.6, 1.36), 0.15, 0.04, 0.12, n=6)
    disc("dark", (0.5, -0.6, 1.03), 0.15, 0.05, 6)
    ring("side_color", (0, 0, 0.88), 0.27, 0.035, n=10)
    box("side_color", (0.1, -0.27, 0.68), (0.09, 0.02, 0.4))


@model(1.6)
def lingering_old_clatter():
    ball("spirit", (0, 0, 1.0), (0.5, 0.45, 0.55))
    ball("spirit", (0, -0.1, 1.65), (0.28, 0.26, 0.27))
    eyes("glow_green", 0.1, -0.32, 1.68, 0.05)
    box("black", (0, -0.35, 1.53), (0.2, 0.05, 0.06))
    box("wood", (0.1, -0.42, 1.0), (0.5, 0.08, 0.65), rot=(0.1, 0.3, 0))
    ball("gold", (0.22, -0.48, 1.0), 0.04, sub=1)
    box("wood", (-0.55, 0, 1.35), (0.45, 0.4, 0.06), rot=(0, -0.5, 0.2))
    for x in (-0.72, -0.4):
        limb("bark", (x, 0.1, 1.35), (x - 0.1, 0.1, 1.75), 0.03)
    cone("dark", (0, 0, 1.95), 0.23, 0.16, 0.28, n=9)
    limb("side_color", (0.42, 0.1, 1.3), (0.75, 0, 1.55), 0.17, 0.2, n=8)
    ring("bark", (-0.35, -0.35, 0.7), 0.27, 0.05, (1.2, 0.3, 0), 10)
    path("spirit", [(0.4, 0, 1.15), (0.8, -0.2, 0.95), (0.85, -0.5, 1.1)], 0.13, 0.09)
    path("spirit", [(-0.4, 0, 1.15), (-0.85, -0.2, 0.9), (-0.8, -0.5, 0.9)], 0.13, 0.09)
    limb("dark", (0.85, -0.5, 0.95), (0.88, -0.6, 1.4), 0.03)
    limb("dark", (0.89, -0.6, 1.58), (0.89, -0.65, 1.58), 0.2, n=10)
    path("spirit", [(0, 0, 0.6), (0.1, 0.1, 0.3), (0.35, 0.15, 0.1)], 0.32, 0.03)
    for x, y, z in ((0.55, -0.5, 0.35), (-0.6, -0.3, 0.25), (0.6, 0.4, 0.55)):
        box("stone", (x, y, z), 3 * (0.15,), rot=(x, y, z))
    box("side_color", (-0.8, -0.55, 1.05), (0.1, 0.12, 0.25), rot=(0.2, 0.2, 0))


@model(2.4)
def lingering_possessed_tree():
    for x, y, t in circle(5, 0.35, 0.4):
        path("bark", [(x * 0.5, y * 0.5, 0.5), (x * 1.6, y * 1.6, 0.35), (x * 2.2, y * 2.2, 0.03)], 0.14, 0.04)
    path("bark", [(0, 0, 0.35), (0.06, 0, 1.0), (-0.03, 0, 1.75)], 0.38, 0.26, n=8)
    ball("glow_green", (0.14, -0.3, 1.35), (0.08, 0.06, 0.1), sub=1, mir=True)
    box("black", (0, -0.36, 1.05), (0.34, 0.08, 0.14), top=0.6)
    box("glow_green", (0, -0.38, 1.04), (0.22, 0.07, 0.05))
    path("bark", [(0.2, 0, 1.55), (0.75, -0.2, 1.75), (1.05, -0.5, 1.4)], 0.14, 0.07)
    path("bark", [(-0.2, 0, 1.5), (-0.8, -0.15, 1.8), (-1.0, -0.4, 2.2)], 0.14, 0.07)
    for x, y, z in ((1.05, -0.5, 1.4), (-1.0, -0.4, 2.2)):
        for a in (-0.4, 0, 0.4):
            limb("bark", (x, y, z), (x + a * 0.5, y - 0.25, z + (0.12 if z > 2 else -0.15)), 0.04, 0.008, n=4)
    for x, y, z, r in ((0, 0, 2.2, 0.55), (0.5, 0.1, 2.0, 0.38), (-0.5, 0.15, 2.05, 0.38)):
        ball("leafdark", (x, y, z), (r, r * 0.9, r * 0.7), sub=1)
    path("spirit", [(0, 0.1, 2.3), (0.3, 0.1, 2.75), (0.1, 0.1, 3.05)], 0.25, 0.02)
    ball("spirit", (0.1, 0, 2.62), 0.24, sub=1)
    ring("side_color", (0.02, 0, 0.72), 0.38, 0.05, n=10)


# --- Somnari
@model(1.5)
def somnari_the_lullaby():
    path("dream", [(0, 0, 1.2), (0.12, 0.1, 0.7), (-0.05, 0.2, 0.35), (0.25, 0.3, 0.08)], 0.26, 0.03, n=8)
    ball("dream", (0, 0, 1.2), (0.27, 0.22, 0.3))
    ball("silk", (0, -0.03, 1.62), (0.2, 0.18, 0.22))
    path("purple", [(-0.12, -0.2, 1.64), (-0.075, -0.21, 1.62), (-0.03, -0.205, 1.64)], 0.012)
    path("purple", [(0.12, -0.2, 1.64), (0.075, -0.21, 1.62), (0.03, -0.205, 1.64)], 0.012)
    ball("purple", (0, -0.21, 1.53), 0.03, sub=1)
    path("navy", [(0, 0.05, 1.78), (-0.2, 0.2, 1.7), (-0.4, 0.35, 1.3), (-0.6, 0.4, 0.9)], 0.2, 0.03)
    ring("glow_amber", (0, 0.12, 1.75), 0.38, 0.025, (PI / 2, 0, 0), 20)
    path("dream", [(0.25, 0, 1.35), (0.5, -0.2, 1.2), (0.35, -0.5, 1.3)], 0.07, 0.045)
    path("dream", [(-0.25, 0, 1.35), (-0.5, -0.2, 1.15), (-0.25, -0.5, 1.1)], 0.07, 0.045)
    path("gold", [(-0.2, -0.55, 0.95), (0.2, -0.55, 0.95), (0.42, -0.55, 1.5), (0.1, -0.55, 1.35), (-0.25, -0.55, 1.45), (-0.2, -0.55, 0.95)], 0.03)
    for i in range(5):
        limb("silk", (-0.12 + i * 0.08, -0.55, 0.96), (-0.12 + i * 0.11, -0.55, 1.42), 0.006, n=3)
    ring("side_color", (0, 0, 1.0), 0.26, 0.04, n=10)
    for x, z in ((0.65, 1.7), (0.8, 1.35), (-0.7, 1.55)):
        ball("glow_violet", (x, -0.35, z), (0.05, 0.03, 0.04), sub=1)
        limb("glow_violet", (x + 0.045, -0.35, z), (x + 0.045, -0.35, z + 0.18), 0.01, n=4)


@model(1.3)
def somnari_the_thing_under_the_bed():
    box("wood", (0, 0.1, 1.0), (1.5, 2.1, 0.12))
    box("white", (0, 0.1, 1.13), (1.4, 2.0, 0.17))
    box("side_color", (0, -0.2, 1.23), (1.46, 1.4, 0.1))
    box("silk", (0, 0.85, 1.28), (0.8, 0.4, 0.15))
    box("wood", (0, 1.13, 1.3), (1.55, 0.1, 0.8))
    for x in (-0.7, 0.7):
        for y in (-0.9, 1.1):
            limb("bark", (x, y, 0), (x, y, 1.0), 0.06)
    ball("violet", (0, 0.1, 0.45), (0.72, 0.95, 0.5))
    for x, z, r in ((-0.25, 0.6, 0.13), (0.22, 0.65, 0.15), (0, 0.78, 0.07), (-0.48, 0.72, 0.06), (0.5, 0.5, 0.07)):
        ball("glow_amber", (x, -0.78, z), r, sub=1)
        ball("black", (x, -0.78 - r * 0.85, z), r * 0.4, sub=1)
    for i in range(7):
        cone("white", (-0.36 + i * 0.12, -0.82, 0.32), 0.05, 0, 0.15, n=4)
        cone("white", (-0.36 + i * 0.12, -0.84, 0.44), 0, 0.045, 0.12, n=4)
    path("violet", [(0.6, -0.4, 0.4), (1.05, -0.75, 0.4), (0.85, -1.3, 0.1)], 0.13, 0.08, mir=True)
    for a in (-0.15, 0, 0.15):
        limb("violet", (0.85 + a * 0.5, -1.3, 0.1), (0.85 + a, -1.55, 0.05), 0.05, 0.01, n=4, mir=True)
    ball("fur", (0.25, 0.75, 1.42), 0.1, sub=1)
    ball("fur", (0.25, 0.75, 1.55), 0.08, sub=1)


@model(2.2)
def somnari_the_sleeper():
    for x, y, r in ((0, 0, 1.0), (0.95, 0.1, 0.7), (-0.95, 0.05, 0.75), (0.5, -0.6, 0.6), (-0.5, -0.65, 0.6), (0, 0.75, 0.7)):
        ball("stormlight", (x, y, r * 0.35), (r, r * 0.85, r * 0.42))
    box("wood", (0, 0.05, 0.68), (1.1, 1.8, 0.16))
    box("gold", (0, 1.0, 1.1), (1.2, 0.1, 1.0), top=0.7)
    box("silk", (0, 0.6, 0.85), (0.8, 0.4, 0.18))
    ball("skin", (0, 0.5, 1.05), (0.19, 0.2, 0.18))
    path("side_color", [(0, 0.6, 1.12), (0.1, 0.85, 1.22), (0.35, 0.85, 1.05)], 0.17, 0.03)
    ball("white", (0.37, 0.85, 1.03), 0.06, sub=1)
    ball("side_color", (0, -0.15, 0.83), (0.56, 0.8, 0.27))
    path("white", [(-0.08, 0.32, 1.02), (0.0, 0.25, 0.97), (0.08, 0.32, 1.02)], 0.03)
    for x, z, r in ((0.3, 1.45, 0.07), (0.45, 1.7, 0.11)):
        ball("dream", (x, 0.3, z), r, sub=1)
    for x, z, r in ((0.4, 2.2, 0.42), (0.8, 2.15, 0.3), (0.0, 2.15, 0.3), (0.5, 2.45, 0.3)):
        ball("dream", (x, 0.3, z), (r, r * 0.6, r * 0.75))
    path("glow_amber", [(0.25, -0.0, 2.35), (0.45, 0.0, 2.42), (0.5, 0.0, 2.2), (0.35, 0.0, 2.05)], 0.05, 0.02)
    for x, y in ((-1.2, -0.3), (1.25, -0.2)):
        limb("gold", (x, y, 0.4), (x, y, 1.5), 0.03)
        ball("glow_violet", (x, y, 1.6), 0.13, sub=1)


# --- Greyfall
def nano(x, y, z, r, k):
    box(("nano", "steel", "grey")[k % 3], (x, y, z), 3 * (r,), rot=(0.3 * k, 0.5 * k, 0.2 * k))


@model(1.45)
def greyfall_consensus():
    for s in (1, -1):
        for i in range(5):
            nano(0.17 * s + 0.02 * (i % 2), 0, 0.1 + i * 0.17, 0.2, i)
    for i in range(14):
        nano(0.22 * C(i * 2.4), 0.13 * SN(i * 2.4), 0.95 + i * 0.045, 0.21, i)
    ball("white", (0, -0.03, 1.78), (0.19, 0.17, 0.23))
    ball("black", (0.07, -0.17, 1.81), (0.04, 0.03, 0.05), sub=1, mir=True)
    path("grey", [(-0.06, -0.19, 1.67), (0.06, -0.19, 1.67)], 0.012)
    ring("side_color", (0, 0, 1.52), 0.22, 0.05, n=9)
    ball("glow_blue", (0, -0.24, 1.25), 0.08, sub=1)
    for i in range(6):
        nano(0.36 + i * 0.055, -i * 0.08, 1.38 - i * 0.02, 0.15 - i * 0.01, i)
        nano(-0.36 - i * 0.03, -i * 0.03, 1.38 - i * 0.12, 0.15 - i * 0.01, i + 1)
    for i in range(12):
        nano(0.75 + 0.2 * C(i * 2), -0.5 + 0.2 * SN(i * 2), 1.35 + i * 0.07, 0.075, i)
        nano(0.5 * C(i * 1.7), 0.45 * SN(i * 1.7), 0.05 + 0.03 * (i % 3), 0.09, i)


@model(1.45)
def greyfall_dissent():
    for s in (1, -1):
        for i in range(5):
            shard("dark", (0.2 * s, 0.03 * i, 0.12 + i * 0.17), 0.12, 0.35, (0.3 * i, 0.3 * s, 0), 4)
    for i in range(12):
        shard("dark" if i % 3 else "nano", (0.2 * C(i * 2.4), 0.12 * SN(i * 2.4), 0.95 + i * 0.045), 0.13, 0.45, (0.5 * SN(i), 0.6 * C(i * 2.4), 0), 4)
    shard("dark", (0, -0.05, 1.72), 0.2, 0.5, (0.25, 0, 0), 5)
    box("glow_red", (0, -0.24, 1.7), (0.22, 0.05, 0.05), rot=(0, 0.15, 0))
    for i in range(5):
        shard("dark", (0.35 + i * 0.09, -i * 0.12, 1.35 - i * 0.05), 0.09, 0.32, (0.8, 0.6, 0), 4)
        shard("dark", (-0.35 - i * 0.07, -i * 0.07, 1.35 - i * 0.12), 0.09, 0.32, (0.4, -0.5, 0), 4)
    limb("glow_red", (0.75, -0.55, 1.12), (0.85, -1.2, 1.5), 0.06, 0, n=4)
    for i in range(6):
        shard("side_color" if i % 2 else "dark", (-0.25 + i * 0.1, 0.25, 1.35 + 0.1 * (2.5 - abs(i - 2.5))), 0.06, 0.55, (-0.7, (i - 2.5) * 0.3, 0), 4)
    for i in range(9):
        shard("dark", (0.6 * C(i * 1.4), 0.5 * SN(i * 1.4), 0.1 + 0.18 * i), 0.035, 0.12, (i, i, 0), 4)


@model(2.5)
def greyfall_dissolving_tower():
    disc("dark", (0, 0, 0.06), 1.4, 0.12, 6)
    for i in range(30):
        z = i // 4
        a = (i % 4) * PI / 2 + PI / 4
        if not (z > 4 and i % 4 == 0):
            box(("nano", "steel", "grey")[(i * 7) % 3], (0.33 * C(a), 0.33 * SN(a), 0.35 + z * 0.33), (0.45, 0.45, 0.32))
    box("side_color", (0, 0, 1.2), (0.98, 0.98, 0.09))
    box("side_color", (0, 0, 2.05), (0.96, 0.96, 0.07))
    box("glow_blue", (0, -0.47, 0.62), (0.3, 0.06, 0.5))
    ball("glow_blue", (0, 0, 2.85), 0.18, sub=1)
    for i in range(34):
        t = i * 0.35
        r = 0.55 + i * 0.022
        nano(r * C(t), r * SN(t), 2.6 - i * 0.07, 0.17 - i * 0.002, i)
    for x, y in ((0.95, -0.95), (-1.05, -0.75)):
        nano(x, y, 0.35, 0.28, 1)
        nano(x, y - 0.05, 0.58, 0.18, 2)
        for a in range(4):
            limb("nano", (x, y, 0.35), (x + 0.28 * C(a * 1.57 + 0.8), y + 0.28 * SN(a * 1.57 + 0.8), 0.08), 0.04)
        ball("glow_blue", (x, y - 0.17, 0.58), 0.04, sub=1)


# --- Fablefolk
@model(1.3)
def fablefolk_the_narrator():
    path("dark", [(0.18, 0, 0.55), (0.25, -0.05, 0.3), (0.2, 0, 0.08)], 0.055, mir=True)
    box("brown", (0.2, -0.08, 0.05), (0.18, 0.34, 0.1), mir=True)
    for s in (1, -1):
        box("wine", (0.33 * s, 0.08, 1.1), (0.72, 0.07, 1.1), rot=(0, 0, 0.4 * s))
        box("paper", (0.31 * s, 0.0, 1.1), (0.64, 0.12, 1.0), rot=(0, 0, 0.4 * s))
        for i in range(3):
            box("grey", (0.36 * s, -0.075 + 0.02, 0.92 - i * 0.12), (0.4, 0.08, 0.025), rot=(0, 0, 0.4 * s))
        ball("white", (0.24 * s, -0.1, 1.32), (0.13, 0.06, 0.15), (0, 0, 0.4 * s), sub=2)
        ball("black", (0.23 * s, -0.17, 1.3), 0.05, sub=1)
        ring("gold", (0.24 * s, -0.17, 1.32), 0.15, 0.018, (PI / 2, 0, 0.4 * s), 12)
        box("bark", (0.26 * s, -0.12, 1.53), (0.2, 0.05, 0.04), rot=(0, -0.3 * s, 0.4 * s))
    path("bark", [(-0.16, -0.12, 1.1), (0, -0.09, 1.06), (0.16, -0.12, 1.1)], 0.03)
    path("dark", [(0.62, 0.0, 1.05), (0.85, -0.15, 0.95), (0.85, -0.4, 1.1)], 0.045)
    path("dark", [(-0.62, 0.0, 1.05), (-0.88, -0.1, 1.15), (-0.88, -0.35, 1.4)], 0.045)
    limb("white", (-0.88, -0.38, 1.3), (-1.0, -0.4, 1.95), 0.07, 0.01, n=4)
    cone("black", (0.85, -0.42, 1.2), 0.1, 0.07, 0.15, n=8)
    box("side_color", (0.03, 0.0, 0.5), (0.1, 0.05, 0.4), rot=(0, 0.1, 0))


@model(1.25)
def fablefolk_red():
    human("skin", "cloth", "brown", (0.5, -0.35, 0.85), (-0.45, -0.35, 1.15), w=0.8)
    cone("red", (0, 0.03, 1.0), 0.45, 0.17, 0.85, n=9)
    cone("red", (0, 0.06, 1.75), 0.29, 0.05, 0.5, rot=(-0.2, 0, 0), n=8)
    ball("skin", (0, -0.12, 1.67), (0.16, 0.13, 0.19))
    eyes("black", 0.065, -0.24, 1.69, 0.025)
    path("bark", [(0.12, -0.2, 1.75), (0.15, -0.22, 1.5)], 0.045, 0.03, mir=True)
    box("side_color", (0, -0.3, 1.38), (0.14, 0.05, 0.1))
    cone("woodlight", (0.5, -0.4, 0.62), 0.14, 0.19, 0.2, n=9)
    ring("wood", (0.5, -0.4, 0.75), 0.17, 0.02, (PI / 2, 0, 0), 12)
    ball("red", (0.46, -0.43, 0.74), 0.06, sub=1)
    ball("white", (0.55, -0.37, 0.74), 0.07, sub=1)
    limb("wood", (-0.45, -0.37, 0.7), (-0.45, -0.42, 1.75), 0.03)
    box("steel", (-0.56, -0.42, 1.6), (0.24, 0.05, 0.12), rot=(0, 0.1, 0))
    box("steel", (-0.69, -0.42, 1.59), (0.08, 0.05, 0.32), rot=(0, 0.1, 0))
    cone("cloth", (0, 0, 0.65), 0.36, 0.25, 0.35, n=9)


@model(1.6)
def fablefolk_big_bad_wolf():
    human("wolf", "wolf", "wolf", (0.7, -0.5, 1.1), (-0.7, -0.45, 1.0), w=1.35, head=0.2, hz=1.7)
    ball("wolf", (0, 0.02, 1.25), (0.42, 0.32, 0.38))
    box("wolf", (0, -0.32, 1.64), (0.2, 0.42, 0.15), top=0.85)
    box("dark", (0, -0.36, 1.54), (0.17, 0.34, 0.05))
    ball("black", (0, -0.54, 1.7), 0.05, sub=1)
    for i in range(3):
        cone("white", (0.085, -0.28 - i * 0.1, 1.53), 0, 0.028, 0.09, n=4, mir=True)
    cone("wolf", (0.14, 0.03, 1.98), 0.09, 0, 0.28, rot=(0, 0.2, 0), n=4, mir=True)
    eyes("glow_amber", 0.09, -0.19, 1.78, 0.04)
    ball("white", (0, 0.05, 1.86), (0.24, 0.2, 0.13), sub=1)
    ring("silk", (0, 0.02, 1.8), 0.22, 0.04, n=12)
    ball("side_color", (0.0, -0.17, 1.93), (0.08, 0.04, 0.05), sub=1)
    cone("silk", (0, 0.02, 0.75), 0.42, 0.3, 0.55, n=9)
    ring("side_color", (0, 0.02, 0.5), 0.41, 0.04, n=11)
    for s, y, z in ((1, -0.5, 1.1), (-1, -0.45, 1.0)):
        for a in (-0.08, 0, 0.08):
            limb("bone", ((0.7 + a) * s, y - 0.05, z), ((0.7 + a * 1.3) * s, y - 0.24, z - 0.06), 0.028, 0, n=4)
    path("wolf", [(0, 0.2, 0.75), (0.15, 0.6, 0.6), (0.4, 0.85, 0.7)], 0.1, 0.05)


# --- The Quiet Signal
@model(1.45)
def signal_channel_zero():
    human("dark", "navy", "dark", (0.45, -0.38, 1.0), (-0.5, -0.38, 1.3), w=0.92, head=0.1)
    box("brown", (0, 0.02, 1.8), (0.62, 0.42, 0.5))
    box("black", (0, -0.2, 1.82), (0.48, 0.05, 0.38))
    for i, m in enumerate(("white", "bee", "glow_blue", "leaf", "pink", "red", "navy")):
        box(m, (-0.186 + i * 0.062, -0.235, 1.83), (0.062, 0.03, 0.32))
    path("steel", [(0.05, 0.05, 2.05), (0.3, 0.05, 2.45)], 0.015, mir=True)
    ball("glow_red", (0.3, 0.05, 2.46), 0.04, sub=1, mir=True)
    box("side_color", (0, -0.17, 1.18), (0.1, 0.05, 0.45), top=0.6)
    box("white", (0, -0.165, 1.28), (0.2, 0.04, 0.24), top=1.3)
    cone("navy", (0, 0.02, 0.75), 0.3, 0.2, 0.4, n=8)
    limb("dark", (-0.5, -0.4, 1.2), (-0.5, -0.42, 1.42), 0.03)
    ball("steel", (-0.5, -0.42, 1.48), 0.075, sub=1)
    path("dark", [(0, 0.22, 1.7), (0.2, 0.5, 0.9), (0.5, 0.6, 0.05), (0.9, 0.4, 0.04)], 0.025)
    for i, r in enumerate((0.15, 0.25)):
        ring("glow_blue", (-0.5, -0.6 - i * 0.1, 1.48), r, 0.012, (PI / 2, 0, 0), 14)


@model(1.45)
def signal_the_hum():
    for i in range(11):
        z = 0.12 + i * 0.165
        r = 0.16 + 0.24 * abs(SN(i * 0.75 + 0.4))
        ring("glow_blue" if i % 2 else "side_color", (0.03 * SN(i * 2), 0, z), r, 0.028, (0.12 * SN(i), 0.12 * C(i), 0), 18)
    limb("dream", (0, 0, 0.1), (0, 0, 1.75), 0.12, 0.15, n=8)
    ball("dream", (0, 0, 1.85), (0.24, 0.22, 0.26))
    ball("black", (0.085, -0.19, 1.88), (0.04, 0.03, 0.055), sub=1, mir=True)
    ball("black", (0, -0.21, 1.74), (0.05, 0.03, 0.065), sub=1)
    for s in (1, -1):
        for i in range(3):
            ring("glow_blue", ((0.4 + i * 0.17) * s, 0, 1.85), 0.12 + i * 0.09, 0.013, (0, PI / 2, 0), 16)


@model(2.0)
def signal_hidden_relay():
    disc("moss", (0, 0, 0.04), 1.5, 0.08, 11)
    box("cloth", (0, 0.1, 0.65), (1.5, 1.2, 1.15))
    box("wood", (0, 0.1, 1.42), (1.8, 1.5, 0.5), top=0.35)
    box("bark", (0, -0.52, 0.45), (0.36, 0.06, 0.75))
    box("glow_amber", (0.48, -0.51, 0.75), (0.26, 0.05, 0.3), mir=True)
    box("stone", (0.5, 0.35, 1.75), (0.25, 0.25, 0.55))
    for a in range(4):
        t = a * PI / 2 + PI / 4
        path("dark", [(-0.3, -0.12, 1.72), (-0.3 + 0.22 * C(t), -0.12 + 0.22 * SN(t), 1.78), (-0.3 + 0.32 * C(t), -0.12 + 0.32 * SN(t), 1.48)], 0.03)
    ball("dark", (-0.3, -0.12, 1.75), (0.16, 0.16, 0.11), sub=1)
    ball("glow_red", (-0.3, -0.27, 1.77), 0.045, sub=1)
    limb("steel", (-0.3, -0.12, 1.8), (-0.3, -0.12, 2.2), 0.02)
    cone("side_color", (-0.3, -0.16, 2.25), 0.05, 0.26, 0.14, rot=(0.7, 0, 0), n=11)
    for i, r in enumerate((0.16, 0.27, 0.38)):
        ring("glow_blue", (-0.3, -0.35 - i * 0.12, 2.42 + i * 0.12), r, 0.012, (0.7, 0, 0), 16)
    path("dark", [(-0.3, -0.1, 1.72), (-0.72, -0.35, 1.3), (-0.77, -0.45, 0.6), (-0.77, -0.5, 0.08)], 0.018)


# --- Hero homes. One per Hero, built at true size. The ring on the doorstep is where the Hero appears.

def home(fn):
    MODELS[fn.__name__] = (fn, None)
    HOMES.append(fn.__name__)
    return fn


HOMES = []


def spawn(y=-1.55, r=0.55, slab="stonedark", glow="glow_amber", z=0.0):
    disc(slab, (0, y, z + 0.05), r * 1.32, 0.1, 8)
    disc("dark", (0, y, z + 0.11), r * 0.9, 0.03, 12)
    ring("side_color", (0, y, z + 0.12), r, 0.05, n=16)
    for x, yy, _ in circle(4, r * 1.14, PI / 4):
        box(glow, (x, y + yy, z + 0.12), (0.1, 0.1, 0.07), rot=(0, 0, PI / 4))


def prism(m, loc, w, d, h, turn=0.0):
    """A pitched roof: ridge along Y, or along X with turn=PI/2. loc is the middle of its underside."""
    me = bpy.data.meshes.new("prism")
    p = [(-w / 2, -d / 2, 0), (w / 2, -d / 2, 0), (0, -d / 2, h), (-w / 2, d / 2, 0), (w / 2, d / 2, 0), (0, d / 2, h)]
    me.from_pydata([Vector(q) for q in p], [], [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)])
    o = bpy.data.objects.new("prism", me)
    bpy.context.scene.collection.objects.link(o)
    o.location, o.rotation_euler = loc, (0, 0, turn)
    me.materials.append(mat(m))


def door(y, w=0.85, h=1.5, frame="wood", x=0.0, z=0.0, t=0.09, inside="black"):
    """A dark opening in a pointed frame."""
    q = [(-w / 2, 0), (w / 2, 0), (w / 2, h * 0.7), (w * 0.28, h * 0.92), (0, h), (-w * 0.28, h * 0.92), (-w / 2, h * 0.7)]
    sheet("black" if inside.startswith("glow") else inside, *[(x + a, y, z + b) for a, b in q])
    if inside.startswith("glow"):  # A light deep inside, not a glowing door.
        sheet(inside, *[(x + a * 0.42, y - 0.02, z + 0.02 + b * 0.5) for a, b in q])
    path(frame, [(x + a, y, z + b) for a, b in q[1:] + q[:1]], t, n=6)


def win(x, y, z, w=0.24, h=0.34, m="glow_amber", frame="dark", side=False):
    s = (0.05, w, h) if side else (w, 0.05, h)
    f = (0.03, w + 0.1, h + 0.1) if side else (w + 0.1, 0.03, h + 0.1)
    box(frame, (x, y, z), f)
    box(m, (x, y, z), s)


def flag(x, y, z, w=0.4, h=0.75, pole=None, m="side_color"):
    """A hanging banner; `pole` adds a mast down to that height."""
    if pole is not None:
        limb("dark", (x, y + 0.04, pole), (x, y + 0.04, z + 0.12), 0.035)
    limb("dark", (x - w * 0.6, y, z), (x + w * 0.6, y, z), 0.025, n=5)
    sheet(m, (x - w / 2, y - 0.02, z), (x + w / 2, y - 0.02, z), (x + w / 2, y - 0.02, z - h), (x, y - 0.02, z - h * 0.78), (x - w / 2, y - 0.02, z - h))


def steps(m, y, w, n=3, d=0.22, h=0.12):
    for i in range(n):
        box(m, (0, y - i * d, (n - i) * h / 2), (w, d * 1.05, (n - i) * h))


def gearwheel(m, loc, r, turn=0.0, n=9):
    """A gear facing -Y."""
    limb(m, (loc[0], loc[1] - 0.05, loc[2]), (loc[0], loc[1] + 0.05, loc[2]), r, n=14)
    for i in range(n):
        t = i * 2 * PI / n + turn
        box(m, (loc[0] + r * 1.08 * C(t), loc[1], loc[2] + r * 1.08 * SN(t)), (r * 0.3, 0.1, r * 0.3), rot=(0, -t, 0))
    limb("dark", (loc[0], loc[1] - 0.08, loc[2]), (loc[0], loc[1] + 0.02, loc[2]), r * 0.3, n=8)


@home
def clankers_switch_room():
    box("dark", (0, 0.2, 0.08), (2.7, 2.2, 0.16))
    box("grey", (0, 0.35, 1.05), (2.2, 1.6, 1.8), top=0.9)
    box("stonedark", (0, 0.35, 2.02), (2.2, 1.65, 0.16))
    door(-0.5, 0.95, 1.55, "steel", z=0.12)
    for s in (-1, 1):
        box("dark", (0.82 * s, -0.5, 1.0), (0.42, 0.14, 1.3))
        for i in range(4):
            box("glow_blue" if (i + s) % 3 else "glow_amber", (0.82 * s, -0.59, 0.55 + i * 0.3), (0.26, 0.04, 0.1))
        path("dark", [(1.0 * s, 0.2, 2.0), (1.35 * s, 0.1, 1.8), (1.35 * s, -0.2, 0.6), (1.2 * s, -0.7, 0.1)], 0.06)
    box("side_color", (0, -0.5, 1.85), (1.5, 0.08, 0.24))
    limb("steel", (0.55, 0.5, 2.05), (0.95, 0.35, 2.85), 0.07)
    ball("red", (0.97, 0.34, 2.92), 0.16, sub=1)
    box("dark", (0.55, 0.5, 2.15), (0.4, 0.5, 0.2))
    limb("grey", (-0.6, 0.6, 2.0), (-0.6, 0.6, 2.7), 0.16, n=8)
    ring("steel", (-0.6, 0.6, 2.6), 0.17, 0.04, n=8)
    spawn(-1.35, glow="glow_blue")


@home
def clankers_blast_dock():
    box("dark", (0, 0.2, 0.08), (3.1, 2.3, 0.16))
    for s in (-1, 1):
        box("steel", (1.05 * s, 0.2, 1.15), (0.7, 1.7, 2.1), top=0.88)
        box("side_color", (1.05 * s, -0.66, 1.2), (0.3, 0.06, 1.2))
        for i in range(3):
            limb("dark", (1.42 * s, 0.2, 0.5 + i * 0.6), (1.52 * s, 0.2, 0.5 + i * 0.6), 0.16, n=6)
        box("dark", (0.62 * s, -0.35, 1.0), (0.16, 0.3, 0.24))
    box("stonedark", (0, 0.3, 2.35), (2.9, 1.5, 0.45), top=0.9)
    for i in range(6):
        box("gold" if i % 2 else "black", (-1.15 + i * 0.46, -0.5, 2.3), (0.44, 0.1, 0.24), rot=(0, 0.35, 0))
    box("grey", (0, 0.85, 1.1), (1.5, 0.2, 2.0))
    box("black", (0, 0.7, 1.05), (1.15, 0.1, 1.75))
    box("glow_red", (0, 0.2, 2.1), (0.5, 0.2, 0.05))
    limb("steel", (-0.3, 0.3, 2.5), (-0.3, 0.3, 3.0), 0.05)
    ball("glow_red", (-0.3, 0.3, 3.05), 0.1, sub=1)
    spawn(-1.4, 0.62, "dark", "glow_red")


@home
def elarans_captains_quarters():
    box("stone", (0, 0.25, 0.12), (2.6, 2.1, 0.24))
    box("cloth", (0, 0.35, 0.95), (2.2, 1.6, 1.5))
    for x in (-1.05, -0.5, 0.5, 1.05):
        box("wood", (x, -0.47, 0.95), (0.12, 0.08, 1.5))
    box("wood", (0, -0.47, 1.68), (2.3, 0.1, 0.14))
    prism("navy", (0, 0.35, 1.7), 2.7, 2.1, 1.05)
    door(-0.52, 0.8, 1.45, "stone", z=0.1)
    win(-0.78, -0.47, 1.1)
    win(0.78, -0.47, 1.1)
    box("stone", (0.75, 0.8, 2.4), (0.36, 0.36, 1.2))
    flag(0, -0.74, 2.45, 0.5, 0.75)
    limb("wood", (-1.5, -0.4, 0), (-1.5, -0.4, 1.1), 0.05)
    limb("wood", (-1.5, 0.5, 0), (-1.5, 0.5, 1.1), 0.05)
    limb("wood", (-1.5, -0.5, 1.0), (-1.5, 0.6, 1.0), 0.05)
    for y in (-0.25, 0.1, 0.4):
        limb("steel", (-1.62, y, 0.1), (-1.5, y, 1.6), 0.03, n=5)
        cone("steel", (-1.49, y, 1.68), 0.07, 0, 0.2, n=4)
    ball("side_color", (1.3, -0.5, 0.5), (0.3, 0.07, 0.36), sub=1)
    spawn(-1.35)


@home
def elarans_mana_spire():
    disc("stonedark", (0, 0.2, 0.1), 1.35, 0.2, 8)
    disc("stone", (0, 0.2, 0.25), 1.1, 0.14, 8)
    cone("stone", (0, 0.3, 1.35), 0.85, 0.5, 2.1, n=8)
    ring("gold", (0, 0.3, 2.35), 0.6, 0.07, n=8)
    cone("navy", (0, 0.3, 2.85), 0.62, 0.12, 0.9, n=8)
    shard("glow_blue", (0, 0.3, 3.55), 0.2, 0.75)
    door(-0.47, 0.8, 1.55, "gold", z=0.25, inside="glow_blue")
    for i, (x, y, t) in enumerate(circle(5, 1.05, 0.5)):
        shard("glow_blue", (x, 0.3 + y, 1.5 + (i % 2) * 0.5), 0.1, 0.42, rot=(0.2, 0.2, t))
    ring("gold", (0, 0.3, 1.75), 1.05, 0.025, (0.15, 0.1, 0), 18)
    for s in (-1, 1):
        box("stone", (1.0 * s, -0.6, 0.7), (0.24, 0.24, 1.1), top=0.75)
        ball("glow_blue", (1.0 * s, -0.6, 1.36), 0.12, sub=1)
        flag(0.62 * s, -0.44, 2.05, 0.26, 0.8)
    spawn(-1.45, glow="glow_blue")


@home
def tailwrights_masters_lodge():
    box("bark", (0, 0.3, 0.08), (2.9, 2.2, 0.16))
    for i in range(6):
        z = 0.3 + i * 0.25
        for y in (-0.55, 1.15):
            if y < 0 and i < 5:
                for s in (-1, 1):
                    limb("wood" if i % 2 else "bark", (0.5 * s, y, z), (1.45 * s, y, z), 0.13, n=7)
            else:
                limb("wood", (-1.45, y, z), (1.45, y, z), 0.13, n=7)
        for s in (-1, 1):
            limb("bark" if i % 2 else "wood", (1.2 * s, -0.75, z + 0.12), (1.2 * s, 1.35, z + 0.12), 0.13, n=7)
    prism("wood", (0, 0.3, 1.8), 3.2, 2.4, 1.05)
    prism("woodlight", (0, -0.94, 1.85), 2.5, 0.08, 0.8)
    door(-0.6, 0.85, 1.5, "woodlight", z=0.1)
    limb("woodlight", (1.75, -0.5, 0), (1.45, -0.5, 2.5), 0.08)
    limb("bark", (1.42, -0.95, 2.6), (1.42, -0.05, 2.6), 0.32, n=8)
    for y in (-0.85, -0.15):
        limb("steel", (1.42, y - 0.05, 2.6), (1.42, y + 0.05, 2.6), 0.34, n=8)
    box("side_color", (0, -1.0, 2.2), (0.5, 0.06, 0.4))
    for i in range(3):
        box("woodlight", (-1.75, -0.2, 0.12 + i * 0.12), (0.4, 1.3, 0.1), rot=(0, 0, 0.05 * i))
    win(-0.95, -0.69, 1.0, 0.22, 0.24)
    spawn(-1.5, slab="wood")


@home
def tailwrights_log_flume():
    box("bark", (0, 0.3, 0.06), (2.6, 2.4, 0.12))
    for x in (-0.75, 0.75):
        for y in (-0.1, 1.2):
            limb("wood", (x, y, 0), (x * 0.8, y * 0.9 + 0.05, 2.5), 0.12, 0.1)
    for a, b in (((-0.75, -0.1, 0.3), (0.62, -0.05, 2.1)), ((0.75, 1.2, 0.3), (-0.62, 1.1, 2.1)), ((0.75, -0.1, 0.3), (0.62, 1.1, 2.1))):
        limb("woodlight", a, b, 0.06)
    box("woodlight", (0, 0.55, 2.45), (1.7, 1.6, 0.12))
    prism("side_color", (0, 0.6, 3.1), 1.9, 1.7, 0.6)
    for x in (-0.7, 0.7):
        for y in (0, 1.2):
            limb("wood", (x, y, 2.45), (x, y, 3.15), 0.06)
    box("wood", (0, -0.75, 1.42), (0.9, 2.75, 0.1), rot=(0.9, 0, 0))
    for s in (-1, 1):
        box("bark", (0.45 * s, -0.75, 1.52), (0.1, 2.75, 0.24), rot=(0.9, 0, 0))
    limb("bark", (0, -0.2, 2.35), (0, 0.65, 2.75), 0.24, n=9)
    limb("woodlight", (0, -0.24, 2.33), (0, -0.2, 2.35), 0.2, n=9)
    for x, z in ((1.15, 0.22), (1.5, 0.22), (1.32, 0.52)):
        limb("bark", (x, 0, z), (x, 1.2, z), 0.18, n=8)
        limb("woodlight", (x, -0.03, z), (x, 0, z), 0.15, n=8)
    spawn(-1.75, slab="wood")


@home
def sylvaren_mother_seed():
    cone("moss", (0, 0.2, 0.06), 1.6, 1.45, 0.16, n=11)
    for i in range(8):
        if i == 6:
            continue
        t = i * PI / 4
        path("leafdark" if i % 2 else "leaf", [(0.55 * C(t), 0.3 + 0.55 * SN(t), 0.1), (1.05 * C(t), 0.3 + 1.05 * SN(t), 0.9), (0.95 * C(t), 0.3 + 0.95 * SN(t), 1.8), (0.35 * C(t), 0.3 + 0.35 * SN(t), 2.7)], 0.36, 0.06, n=5)
    ball("glow_green", (0, 0.4, 1.0), (0.42, 0.42, 0.65))
    for i in range(6):
        t = i * PI / 3 + 0.3
        path("bark", [(0.9 * C(t), 0.3 + 0.9 * SN(t), 0.35), (1.35 * C(t), 0.3 + 1.35 * SN(t), 0.18), (1.75 * C(t + 0.2), 0.3 + 1.6 * SN(t + 0.2), 0.03)], 0.13, 0.03)
    path("bark", [(0, 0.3, 2.6), (0.12, 0.3, 3.0), (0.45, 0.25, 3.25)], 0.07, 0.03)
    ball("glow_green", (0.5, 0.24, 3.15), 0.12, sub=1)
    for s in (-1, 1):
        sheet("side_color", (0.5 * s, -0.78, 1.7), (0.85 * s, -0.62, 1.7), (0.85 * s, -0.68, 0.8), (0.5 * s, -0.86, 0.95))
    spawn(-1.5, slab="moss", glow="glow_green")


@home
def sylvaren_last_watch():
    cone("moss", (0, 0.2, 0.06), 1.5, 1.35, 0.14, n=11)
    path("bark", [(0, 0.45, 0), (0.05, 0.45, 1.3), (-0.05, 0.5, 2.6), (0.1, 0.5, 3.4)], 0.5, 0.22, n=8)
    for i in range(5):
        t = i * 2 * PI / 5 + 0.3
        path("bark", [(0.3 * C(t), 0.45 + 0.3 * SN(t), 0.45), (0.8 * C(t), 0.45 + 0.8 * SN(t), 0.16), (1.2 * C(t), 0.45 + 1.1 * SN(t), 0.04)], 0.18, 0.05)
    disc("woodlight", (0, 0.4, 2.25), 1.05, 0.12, 9)
    for x, y, t in circle(9, 0.98):
        limb("wood", (x, 0.4 + y, 2.25), (x, 0.4 + y, 2.65), 0.035, n=5)
    ring("wood", (0, 0.4, 2.66), 0.98, 0.035, n=9)
    for x, y, z, r, c in ((0, 0.6, 3.9, 0.85, "leaf"), (0.7, 0.3, 3.6, 0.55, "leafdark"), (-0.7, 0.5, 3.65, 0.6, "leafdark")):
        ball(c, (x, y, z), (r, r, r * 0.7))
    door(-0.08, 0.62, 1.45, "side_color", z=0.05)
    path("bark", [(-0.75, -0.45, 2.3), (-0.95, -0.55, 2.9), (-0.8, -0.6, 3.4)], 0.045)
    limb("silk", (-0.75, -0.45, 2.3), (-0.8, -0.6, 3.4), 0.01, n=3)
    limb("glow_green", (-0.78, -0.5, 2.85), (-1.5, -1.2, 2.8), 0.025, n=4)
    for i in range(6):
        t = -1.1 - i * 0.42
        box("woodlight", (0.62 * C(t) * 1.1, 0.45 + 0.62 * SN(t) * 1.1, 0.35 + i * 0.32), (0.45, 0.2, 0.06), rot=(0, 0, t))
    flag(0.55, -0.5, 2.2, 0.36, 0.8)
    spawn(-1.35, slab="moss", glow="glow_green")


@home
def underkarn_oath_forge():
    box("stonedark", (0, 0.3, 0.1), (3.0, 2.3, 0.2))
    box("stone", (0, 0.35, 0.95), (1.9, 1.7, 1.6), top=0.72)
    box("stonelight", (0, 0.35, 1.95), (2.9, 1.5, 0.55))
    cone("stonelight", (-1.75, 0.35, 1.98), 0.36, 0.05, 0.8, rot=(0, -PI / 2, 0), n=4)
    box("stonedark", (0, 0.35, 2.27), (2.5, 1.3, 0.1))
    door(-0.56, 0.9, 1.4, "gold", z=0.15, inside="glow_red")
    for s in (-1, 1):
        box("stone", (1.05 * s, -0.55, 0.75), (0.36, 0.36, 1.3), top=0.8)
        box("glow_amber", (1.05 * s, -0.55, 1.5), (0.24, 0.24, 0.22))
        box("gold", (0.7 * s, -0.41, 1.95), (0.16, 0.05, 0.34))
    box("side_color", (0, -0.42, 1.95), (0.9, 0.06, 0.38))
    limb("wood", (0.5, 0.4, 2.3), (0.9, 0.4, 3.15), 0.07)
    box("steel", (0.93, 0.4, 3.2), (0.8, 0.36, 0.36), rot=(0, 0.45, 0))
    cone("stonedark", (-0.7, 0.7, 2.6), 0.24, 0.2, 0.7, n=6)
    ball("glow_red", (-0.7, 0.7, 2.96), 0.15, sub=1)
    spawn(-1.45, slab="stone", glow="glow_red")


@home
def underkarn_deep_shaft():
    cone("stonedark", (0, 0.4, 0.3), 1.6, 1.1, 0.6, n=9)
    for s in (-1, 1):
        limb("wood", (0.85 * s, -0.5, 0.1), (0.35 * s, 0.25, 3.0), 0.12)
        limb("wood", (0.85 * s, 1.2, 0.3), (0.35 * s, 0.45, 3.0), 0.12)
        limb("wood", (0.72 * s, -0.32, 0.9), (0.6 * s, 1.0, 1.5), 0.06)
    limb("wood", (-0.75, -0.3, 1.75), (0.75, -0.3, 1.75), 0.08)
    ring("steel", (0, 0.35, 3.0), 0.42, 0.06, (0, PI / 2, 0), 12)
    limb("dark", (-0.5, 0.35, 3.0), (0.5, 0.35, 3.0), 0.07)
    limb("dark", (0, -0.08, 3.0), (0, -0.08, 1.6), 0.02, n=4)
    box("dark", (0, -0.1, 0.62), (0.95, 0.7, 0.08))
    for x in (-0.44, 0.44):
        for y in (-0.42, 0.22):
            limb("steel", (x, y, 0.6), (x, y, 1.6), 0.03, n=5)
    prism("side_color", (0, -0.1, 1.6), 1.1, 0.8, 0.3)
    box("black", (0, 0.35, 0.62), (0.9, 0.9, 0.03))
    ball("glow_amber", (0, -0.1, 1.45), 0.1, sub=1)
    steps("stone", -0.72, 1.0, 4, 0.18, 0.14)
    for x, y, r in ((1.35, -0.55, 0.2), (1.55, -0.2, 0.26), (1.2, -0.85, 0.15)):
        ball("rust", (x, y, r * 0.7), r, sub=1)
    box("wood", (-1.4, -0.45, 0.35), (0.5, 0.65, 0.35), top=1.2)
    ball("red", (-1.4, -0.45, 0.55), (0.2, 0.26, 0.12), sub=1)
    spawn(-1.85, slab="stone")


@home
def snaggletooths_walker_shed():
    disc("bark", (0, 0.3, 0.05), 1.75, 0.1, 9)
    for s, h in ((-1, 2.2), (1, 1.95)):
        limb("bark", (1.15 * s, -0.5, 0), (1.05 * s, -0.5, h), 0.11)
        limb("wood", (1.15 * s, 1.1, 0), (1.05 * s, 1.1, h), 0.1)
        box("rust", (1.18 * s, 0.3, 0.95), (0.08, 1.6, 1.5), rot=(0, 0.05 * s, 0))
    box("grey", (0, 0.3, 2.15), (2.7, 2.0, 0.08), rot=(0.08, 0.1, 0))
    box("rust", (0.55, 0.1, 2.25), (1.2, 1.2, 0.07), rot=(0.05, 0.1, 0.25))
    box("rust", (0, 1.1, 1.0), (2.2, 0.08, 1.8))
    box("side_color", (-0.55, -0.62, 1.85), (0.85, 0.05, 0.42), rot=(0, -0.12, 0))
    path("steel", [(0.9, 1.0, 2.1), (0.9, 1.0, 3.1), (0.5, -0.1, 3.3), (0.45, -0.3, 3.2)], 0.08)
    limb("dark", (0.45, -0.3, 3.2), (0.45, -0.3, 2.55), 0.02, n=4)
    ring("steel", (0.45, -0.3, 2.45), 0.11, 0.035, (PI / 2, 0, 0), 8)
    gearwheel("steel", (-1.35, -0.45, 0.5), 0.36, 0.2)
    for x in (-0.4, 0.4):
        box("dark", (x, 0.35, 0.2), (0.28, 0.6, 0.25))
        limb("steel", (x, 0.45, 0.3), (x * 0.8, 0.5, 1.1), 0.08)
    box("rust", (0, 0.5, 1.35), (0.8, 0.5, 0.55), top=1.1)
    ball("bone", (-1.05, -0.5, 2.35), 0.18, sub=1)
    for x, y, m in ((1.55, -0.6, "steel"), (1.4, -0.95, "rust")):
        box(m, (x, y, 0.18), (0.4, 0.3, 0.22), rot=(x, y, x))
    spawn(-1.45, 0.6, "bark", "glow_red")


@home
def snaggletooths_bang_hut():
    disc("bark", (0, 0.3, 0.05), 1.55, 0.1, 9)
    for i in range(7):
        t = i * 2 * PI / 7 - PI / 2
        if i == 0:
            continue
        x, y = 0.95 * C(t), 0.35 + 0.95 * SN(t)
        cone("red" if i % 2 else "wood", (x, y, 0.55), 0.36, 0.36, 1.0, n=8)
        for z in (0.25, 0.85):
            ring("dark", (x, y, z), 0.37, 0.03, n=8)
    cone("rust", (0, 0.35, 1.45), 1.5, 0.35, 0.85, n=7)
    cone("dark", (0, 0.35, 2.05), 0.3, 0.42, 0.5, n=8)
    ball("dark", (0, 0.35, 2.62), 0.5)
    path("cloth", [(0, 0.35, 3.1), (0.1, 0.3, 3.3), (0.32, 0.25, 3.4)], 0.035)
    flames(0.36, 0.25, 3.35, 0.35)
    for s in (-1, 1):
        limb("wood", (0.48 * s, -0.75, 0), (0.44 * s, -0.7, 1.35), 0.09)
    limb("wood", (-0.6, -0.72, 1.35), (0.6, -0.72, 1.3), 0.09)
    box("side_color", (0, -0.85, 1.55), (0.7, 0.05, 0.35), rot=(0.2, 0.08, 0))
    ball("glow_red", (0, 0.35, 0.6), 0.25, sub=1)
    cone("wood", (-1.45, -0.65, 0.22), 0.2, 0.26, 0.4, n=7)
    for i in range(4):
        limb("red", (-1.5 + 0.07 * i, -0.65, 0.35), (-1.55 + 0.1 * i, -0.68, 0.75), 0.05, n=6)
    spawn(-1.45, slab="bark", glow="glow_red")


@home
def unresting_officers_tomb():
    box("stonedark", (0, 0.3, 0.12), (2.7, 2.3, 0.24))
    box("stone", (0, 0.3, 1.0), (2.1, 1.7, 1.55))
    box("stonelight", (0, 0.3, 1.85), (2.5, 2.05, 0.18))
    prism("stone", (0, 0.3, 1.93), 2.5, 2.0, 0.6)
    for s in (-1, 1):
        cone("stonelight", (0.75 * s, -0.68, 1.0), 0.15, 0.12, 1.55, n=7)
        limb("wood", (1.3 * s, -0.7, 0.2), (0.95 * s, -0.75, 2.3), 0.04)
        box("steel", (0.93 * s, -0.75, 2.45), (0.1, 0.03, 0.45), rot=(0, -0.16 * s, 0), top=0.3)
    door(-0.6, 0.8, 1.45, "stonedark", z=0.2, inside="glow_green")
    box("stonelight", (0, 0.3, 2.7), (0.5, 0.5, 0.36))
    cone("navy", (0, 0.3, 2.98), 0.34, 0.42, 0.16, n=9)
    cone("dark", (0, 0.3, 3.1), 0.42, 0.3, 0.14, n=9)
    box("gold", (0, -0.03, 2.98), (0.14, 0.05, 0.14), rot=(0, PI / 4, 0))
    sheet("side_color", (-0.28, -0.73, 2.12), (0.28, -0.73, 2.12), (0.28, -0.73, 1.78), (-0.28, -0.73, 1.78))
    ball("bone", (1.35, -1.0, 0.18), 0.18, sub=1)
    spawn(-1.5, slab="stone", glow="glow_green")


@home
def unresting_mourning_house():
    box("stonedark", (0, 0.35, 0.08), (2.4, 2.4, 0.16))
    box("stonedark", (0, 0.5, 1.0), (1.5, 1.7, 1.8))
    prism("dark", (0, 0.5, 1.9), 1.85, 1.95, 1.2)
    box("stonedark", (0, -0.35, 1.7), (0.95, 0.7, 3.2), top=0.9)
    cone("dark", (0, -0.35, 3.8), 0.72, 0, 1.0, rot=(0, 0, PI / 4), n=4)
    box("black", (0, -0.4, 2.85), (0.5, 0.75, 0.55))
    cone("gold", (0, -0.4, 2.8), 0.2, 0.09, 0.32, n=8)
    door(-0.72, 0.72, 1.55, "stone", z=0.1, inside="black")
    for s in (-1, 1):
        win(0.77 * s, 0.5, 1.1, 0.35, 0.75, "glow_green", side=True)
        cone("bone", (0.85 * s, -0.9, 0.3), 0.07, 0.06, 0.5, n=6)
        cone("flame", (0.85 * s, -0.9, 0.64), 0.05, 0, 0.16, n=5)
        sheet("side_color", (0.36 * s, -0.74, 2.4), (0.54 * s, -0.72, 2.4), (0.54 * s, -0.8, 0.9), (0.36 * s, -0.82, 1.1))
        path("bark", [(1.15 * s, 0.6, 0), (1.2 * s, 0.6, 0.9), (1.45 * s, 0.5, 1.5)], 0.08, 0.03)
        path("bark", [(1.2 * s, 0.6, 0.9), (1.0 * s, 0.4, 1.4)], 0.05, 0.02)
    ring("glow_green", (0, -0.73, 2.2), 0.2, 0.03, (PI / 2, 0, 0), 10)
    spawn(-1.5, slab="stone", glow="glow_green")


@home
def mycelate_elder_ring():
    disc("moss", (0, 0.2, 0.06), 1.75, 0.12, 12)
    for i in range(7):
        t = -PI / 2 + (i + 1) * 2 * PI / 8
        x, y = 1.3 * C(t), 0.25 + 1.25 * SN(t)
        h = 0.7 + 0.45 * (i % 3) + (0.9 if i == 3 else 0)
        limb("bone", (x, y, 0), (x * 0.95, y, h), 0.13, 0.1)
        cap("mush" if i % 2 else "orange", h, 0.42 + 0.1 * (i % 2) + (0.3 if i == 3 else 0), 0.36, x=x * 0.95, y=y, spots=5)
    cone("bark", (0, 0.35, 0.35), 0.55, 0.45, 0.6, n=9)
    disc("woodlight", (0, 0.35, 0.67), 0.42, 0.04, 9)
    ball("glow_green", (0, 0.35, 0.85), (0.22, 0.22, 0.14), sub=1)
    ring("side_color", (0, 0.35, 0.5), 0.52, 0.05, n=9)
    for i in range(6):
        t = i * PI / 3
        path("bone", [(0.5 * C(t), 0.35 + 0.5 * SN(t), 0.15), (0.95 * C(t + 0.2), 0.3 + 0.9 * SN(t + 0.2), 0.13)], 0.045, 0.03)
    spawn(-1.35, slab="moss", glow="glow_green")


@home
def mycelate_rot_cellar():
    cone("bark", (0, 0.35, 0.3), 1.6, 1.15, 0.6, n=10)
    cone("bone", (0, 0.4, 1.1), 0.75, 0.6, 1.1, n=9)
    for j, (z, r) in enumerate(((1.6, 0.95), (2.0, 0.85), (2.4, 0.68), (2.8, 0.46))):
        cone("brown", (0, 0.4, z), r, r * 0.82, 0.42, n=9)
        for x, y, t in circle(9 - j, r * 0.95, j * 0.3):
            ball("black", (x, 0.4 + y, z), (0.13, 0.13, 0.15), sub=1)
    cone("brown", (0, 0.4, 3.2), 0.4, 0, 0.5, n=9)
    door(-0.42, 0.75, 1.45, "bark", z=0.1, inside="glow_green")
    steps("bark", -0.6, 0.9, 2, 0.25, 0.12)
    for x, y, h, r in ((-1.15, -0.45, 0.6, 0.3), (1.2, -0.3, 0.8, 0.36), (1.35, 0.7, 0.5, 0.28)):
        limb("bone", (x, y, 0.1), (x, y, h), 0.08)
        cap("purple", h, r, 0.22, spots=4, x=x, y=y)
    for x, z in ((-0.55, 1.35), (0.6, 1.2)):
        limb("glow_green", (x, -0.3, z), (x, -0.32, z - 0.5), 0.05, 0.02, n=5)
    flag(-1.0, -0.75, 1.55, 0.4, 0.8, pole=0.1)
    spawn(-1.5, slab="bark", glow="glow_green")


@home
def combhold_queen_cell():
    cone("bark", (0, 0.4, 0.1), 1.5, 1.3, 0.2, n=6)
    for s in (-1, 1):
        path("gold", [(1.15 * s, 0.4, 0.1), (1.25 * s, 0.4, 1.5), (0.85 * s, 0.4, 2.7), (0, 0.4, 3.15)], 0.16, 0.12, n=6)
    for z, r in ((2.75, 0.45), (2.3, 0.68), (1.85, 0.8), (1.4, 0.74), (0.95, 0.55)):
        cone("bee", (0, 0.4, z), r, r * 1.02, 0.47, n=6)
        ring("gold", (0, 0.4, z - 0.22), r, 0.05, n=6)
    door(-0.36, 0.72, 1.45, "gold", z=0.35, inside="glow_amber")
    steps("gold", -0.62, 0.9, 3, 0.2, 0.11)
    crown(3.25, 0.34, 0.4)
    for x, y, z in ((-0.95, -0.35, 0.35), (1.0, -0.25, 0.35), (1.15, 0.9, 0.35)):
        cone("bee", (x, y, z), 0.3, 0.3, 0.5, n=6)
        cone("glow_amber", (x, y, z + 0.24), 0.21, 0.21, 0.06, n=6)
    flag(-0.98, 0.2, 2.2, 0.3, 0.9)
    flag(0.98, 0.2, 2.2, 0.3, 0.9)
    spawn(-1.55, slab="gold")


@home
def combhold_wax_gate():
    cone("bark", (0, 0.3, 0.08), 1.75, 1.6, 0.16, n=6)
    for s in (-1, 1):
        cone("bee", (0.95 * s, 0.25, 1.2), 0.5, 0.42, 2.2, n=6)
        cone("gold", (0.95 * s, 0.25, 2.4), 0.55, 0.5, 0.2, n=6)
        cone("beedark", (0.95 * s, 0.25, 2.85), 0.46, 0, 0.8, n=6)
        for z in (0.7, 1.5):
            ring("beedark", (0.95 * s, 0.25, z), 0.49, 0.06, n=6)
        limb("steel", (0.62 * s, -0.4, 0.1), (0.62 * s, -0.4, 2.0), 0.04)
        cone("steel", (0.62 * s, -0.4, 2.2), 0.1, 0, 0.45, n=5)
    box("bee", (0, 0.3, 1.95), (1.2, 0.7, 0.5))
    door(-0.08, 0.85, 1.55, "gold", z=0.12)
    cone("side_color", (0, -0.12, 2.0), 0.3, 0.3, 0.1, rot=(PI / 2, 0, 0), n=6)
    cone("gold", (0, -0.18, 2.0), 0.18, 0.18, 0.08, rot=(PI / 2, 0, 0), n=6)
    box("bee", (0, 1.0, 0.8), (1.6, 0.8, 1.5), top=0.85)
    for x in (-0.35, 0.05, 0.38):
        limb("glow_amber", (x, -0.08, 1.75), (x, -0.08, 1.5 - abs(x) * 0.5), 0.05, 0.03, n=5)
    spawn(-1.35, slab="gold")


@home
def windhoof_sky_tent():
    disc("moss", (0, 0.35, 0.05), 1.85, 0.1, 12)
    cone("cloth", (0, 0.45, 0.8), 1.4, 1.35, 1.45, n=12)
    cone("cloth", (0, 0.45, 1.95), 1.6, 0.35, 0.9, n=12)
    for z in (0.5, 1.45):
        ring("side_color", (0, 0.45, z), 1.42, 0.06, n=12)
    ring("wood", (0, 0.45, 2.42), 0.36, 0.07, n=10)
    for i in range(6):
        t = i * PI / 3
        limb("wood", (0.3 * C(t), 0.45 + 0.3 * SN(t), 2.4), (0.45 * C(t + 0.4), 0.45 + 0.45 * SN(t + 0.4), 2.85), 0.035)
    door(-0.98, 1.2, 1.95, "wood", z=0.05)
    for s in (-1, 1):
        sheet("horse", (0.2 * s, -1.05, 2.0), (0.75 * s, -1.02, 1.8), (0.85 * s, -0.98, 0.1), (0.62 * s, -1.08, 1.0))
        limb("wood", (1.65 * s, -0.75, 0), (1.65 * s, -0.75, 2.6), 0.05)
        sheet("side_color", (1.65 * s, -0.75, 2.55), (1.65 * s, -0.75, 1.95), (2.15 * s, -0.7, 2.2))
        path("bark", [(1.65 * s, -0.75, 2.6), (1.55 * s, -0.75, 2.85), (1.65 * s, -0.75, 3.0)], 0.03)
    spawn(-1.75, 0.66, "bark")


@home
def windhoof_far_road_wagon():
    disc("moss", (0, 0.3, 0.04), 1.8, 0.08, 11)
    box("wood", (0, 0.45, 0.85), (1.9, 1.7, 0.2))
    for s in (-1, 1):
        for y in (-0.15, 1.05):
            ring("bark", (1.08 * s, y, 0.55), 0.46, 0.07, (0, PI / 2, 0), 12)
            for a in range(4):
                t = a * PI / 4
                limb("wood", (1.08 * s, y - 0.44 * C(t), 0.55 - 0.44 * SN(t)), (1.08 * s, y + 0.44 * C(t), 0.55 + 0.44 * SN(t)), 0.03, n=5)
        box("side_color", (0.93 * s, 0.45, 1.2), (0.08, 1.7, 0.5))
    for i in range(4):
        y = -0.35 + i * 0.53
        path("bark", [(-0.95, y, 1.4), (-0.85, y, 2.1), (0, y, 2.55), (0.85, y, 2.1), (0.95, y, 1.4)], 0.045)
    for a, b in (((-0.95, 1.4), (-0.85, 2.1)), ((-0.85, 2.1), (0, 2.55)), ((0, 2.55), (0.85, 2.1)), ((0.85, 2.1), (0.95, 1.4))):
        sheet("cloth", (a[0], -0.3, a[1]), (b[0], -0.3, b[1]), (b[0], 1.2, b[1]), (a[0], 1.2, a[1]))
    sheet("black", (-0.8, 0.0, 0.95), (0.8, 0.0, 0.95), (0.8, 0.0, 2.05), (0, 0.0, 2.45), (-0.8, 0.0, 2.05))
    box("wood", (0, -0.8, 0.5), (1.1, 1.2, 0.08), rot=(0.72, 0, 0))
    limb("wood", (1.45, -0.7, 0), (1.45, -0.7, 2.0), 0.05)
    for z, r in ((1.9, 0.1), (1.6, -0.15), (1.3, 0.2)):
        box("woodlight", (1.45, -0.75, z), (0.75, 0.05, 0.2), rot=(0, r, 0))
    ball("glow_amber", (-1.05, -0.5, 1.55), 0.12, sub=1)
    for x, y in ((-1.4, -0.5), (-1.6, 0.0)):
        cone("wood", (x, y, 0.28), 0.22, 0.22, 0.5, n=8)
    spawn(-1.75, 0.66, "bark")


@home
def torrin_old_seat():
    cone("moss", (0, 0.5, 0.08), 2.4, 2.2, 0.18, n=11)
    for s in (-1, 1):
        box("stone", (1.35 * s, 0.3, 1.6), (0.75, 0.9, 3.1), rot=(0, -0.05 * s, 0.1 * s), top=0.8)
        box("side_color", (1.32 * s, -0.17, 1.8), (0.3, 0.05, 1.3))
        ball("moss", (1.3 * s, 0.3, 3.15), (0.45, 0.5, 0.16), sub=1)
    box("stonedark", (0, 0.35, 3.5), (3.7, 1.05, 0.6), rot=(0, 0.03, 0), top=0.92)
    box("stone", (0, 1.4, 1.5), (2.3, 0.5, 2.8), top=0.85)
    box("stonelight", (0, 0.85, 0.5), (1.6, 0.9, 0.85))
    sheet("black", (-0.9, 1.1, 0.9), (0.9, 1.1, 0.9), (0.9, 1.1, 2.6), (-0.9, 1.1, 2.6))
    for x, z in ((-0.35, 2.1), (0.35, 2.1)):
        box("glow_amber", (x, 1.05, z), (0.26, 0.05, 0.13))
    path("bark", [(0.9, 0.4, 3.75), (1.0, 0.4, 4.2), (0.8, 0.4, 4.5)], 0.08, 0.05)
    ball("leaf", (0.8, 0.4, 4.7), (0.55, 0.5, 0.35))
    for x, y, r in ((-2.0, -0.6, 0.3), (2.05, -0.5, 0.36)):
        ball("stonedark", (x, y, r * 0.6), r, sub=1)
    spawn(-1.35, 1.0, "stone")


@home
def torrin_pebble_nest():
    cone("moss", (0, 0.3, 0.06), 1.8, 1.6, 0.14, n=11)
    for i in range(8):
        t = -PI / 2 + (i + 0.5) * PI / 4
        if i in (0, 7):
            continue
        r = 0.42 + 0.1 * (i % 3)
        ball("stone" if i % 2 else "stonedark", (1.15 * C(t), 0.35 + 1.1 * SN(t), r * 0.75), (r, r, r * 1.15), rot=(i, i, 0), sub=1)
        ball("stonelight", (1.0 * C(t + 0.3), 0.4 + 0.95 * SN(t + 0.3), 1.05), 0.28, rot=(0, i, i), sub=1)
    box("stone", (0, 0.85, 1.65), (2.3, 1.2, 0.4), rot=(0.2, 0.06, 0.05), top=0.85)
    ball("moss", (-0.3, 0.85, 1.92), (0.7, 0.45, 0.14), sub=1)
    path("leafdark", [(0.4, 0.8, 1.85), (0.45, 0.75, 2.3)], 0.05)
    for s in (-1, 1):
        ball("leaf", (0.45 + 0.2 * s, 0.75, 2.4), (0.24, 0.1, 0.09), rot=(0, -0.5 * s, 0), sub=1)
    ball("woodlight", (0, 0.35, 0.18), (0.75, 0.65, 0.14), sub=1)
    ball("glow_amber", (0, 0.65, 0.75), 0.12, sub=1)
    for x in (-1.35, 1.35):
        box("side_color", (x, -0.55, 0.62), (0.34, 0.1, 0.5))
        box("stonelight", (x, -0.45, 0.55), (0.5, 0.2, 1.05), top=0.7)
    for x, z in ((0.9, 0.1), (1.05, 0.24)):
        disc("stonelight", (x, -1.0, z), 0.18, 0.12, 8)
    spawn(-1.25, 0.6, "stone")


@home
def brineguard_dry_dock():
    box("stonedark", (0, 0.3, 0.1), (3.0, 2.4, 0.2))
    box("water", (0, 0.45, 0.22), (1.7, 1.7, 0.06))
    for s in (-1, 1):
        for y in (-0.5, 1.2):
            limb("rust", (1.2 * s, y, 0.1), (1.1 * s, y, 2.7), 0.1)
        limb("steel", (1.18 * s, -0.5, 0.9), (1.12 * s, 1.2, 2.3), 0.05)
        path("steel", [(1.15 * s, 0.4, 1.5), (0.8 * s, 0.4, 1.55), (0.62 * s, 0.1, 1.3)], 0.08)
        box("dark", (0.6 * s, 0.05, 1.25), (0.14, 0.3, 0.24))
    box("rust", (0, 0.35, 2.75), (2.7, 2.1, 0.16))
    limb("steel", (0, 0.4, 2.7), (0, 0.4, 2.1), 0.07)
    ball("glass", (0, 0.4, 1.95), 0.32)
    ring("gold", (0, 0.4, 1.72), 0.3, 0.06, n=10)
    box("steel", (0, 0.45, 1.15), (0.75, 0.55, 0.95), top=1.15)
    box("side_color", (0, -0.75, 2.5), (1.5, 0.06, 0.4))
    limb("rust", (0.8, 0.9, 2.8), (0.8, 0.9, 3.4), 0.22, n=9)
    path("dark", [(0.8, 0.9, 3.4), (0.8, 0.6, 3.6), (0.2, 0.4, 3.5), (0, 0.4, 2.8)], 0.06)
    for x in (-0.9, 0.9):
        ball("glow_blue", (x, -0.62, 2.55), 0.1, sub=1)
    steps("stone", -0.95, 1.2, 1, 0.3, 0.12)
    spawn(-1.65, 0.62, "stone", "glow_blue")


@home
def brineguard_big_jar():
    disc("stonedark", (0, 0.3, 0.07), 1.5, 0.14, 10)
    cone("teal", (0, 0.4, 0.45), 0.85, 1.1, 0.65, n=11)
    cone("glass", (0, 0.4, 1.35), 1.08, 0.95, 1.2, n=11)
    cone("water", (0, 0.4, 1.0), 0.95, 0.95, 0.5, n=11)
    cone("teal", (0, 0.4, 2.1), 0.98, 0.6, 0.35, n=11)
    ring("gold", (0, 0.4, 2.3), 0.62, 0.08, n=11)
    disc("rust", (0.3, 0.45, 2.55), 0.66, 0.12, 10)
    ball("gold", (0.32, 0.45, 2.7), 0.13, sub=1)
    path("octo", [(-0.35, 0.2, 2.2), (-0.7, -0.05, 2.5), (-0.95, -0.15, 2.2), (-0.85, -0.3, 1.9)], 0.11, 0.04)
    path("octo", [(-0.1, 0.0, 2.25), (0.1, -0.35, 2.45), (0.35, -0.55, 2.2)], 0.1, 0.04)
    ball("glow_amber", (0.35, 0.1, 1.45), 0.1, sub=1)
    ball("glow_amber", (-0.1, 0.05, 1.45), 0.1, sub=1)
    limb("teal", (0, -0.4, 0.42), (0, -1.15, 0.3), 0.34, 0.38, n=10)
    limb("black", (0, -1.14, 0.3), (0, -1.17, 0.3), 0.3, n=10)
    ring("gold", (0, -1.15, 0.36), 0.36, 0.05, (PI / 2, 0, 0), 12)
    box("side_color", (0, -0.68, 0.98), (0.7, 0.05, 0.36), rot=(-0.15, 0, 0))
    for x, y in ((1.2, -0.4), (-1.25, -0.35)):
        cone("stone", (x, y, 0.25), 0.16, 0.1, 0.4, n=6)
        path("mush", [(x, y, 0.4), (x + 0.1, y, 0.7), (x - 0.05, y, 0.95)], 0.06, 0.03)
    spawn(-1.75, 0.5, "stone", "glow_blue")


@home
def echoveil_night_roost():
    disc("stonedark", (0, 0.3, 0.07), 1.6, 0.14, 9)
    for s in (-1, 1):
        path("stonedark", [(1.2 * s, 0.3, 0), (1.3 * s, 0.3, 1.4), (0.95 * s, 0.3, 2.7), (0, 0.3, 3.5)], 0.3, 0.16, n=6)
        path("dark", [(1.3 * s, 0.35, 1.6), (1.85 * s, 0.6, 2.3), (1.7 * s, 0.7, 3.1)], 0.1, 0.02, n=5)
        sheet("purple", (1.28 * s, 0.35, 1.5), (1.85 * s, 0.6, 2.3), (1.7 * s, 0.7, 3.1), (0.9 * s, 0.35, 2.8))
        sheet("side_color", (0.95 * s, 0.05, 2.6), (0.45 * s, 0.0, 3.0), (0.4 * s, -0.02, 1.4), (0.75 * s, 0.0, 0.9), (1.1 * s, 0.02, 1.2))
    limb("wood", (-0.95, 0.3, 2.55), (0.95, 0.3, 2.55), 0.07)
    for x, k in ((-0.55, 0.8), (0.5, 0.7)):
        cone("bat", (x, 0.35, 2.15), 0.06 * k, 0.17 * k, 0.75 * k, n=6)
        ball("bat", (x, 0.35, 1.8), 0.12, sub=1)
    ball("glow_violet", (0, 0.3, 2.2), 0.17, sub=1)
    limb("dark", (0, 0.3, 2.35), (0, 0.3, 3.4), 0.02, n=4)
    shard("glow_violet", (0, 0.3, 3.75), 0.14, 0.6)
    box("black", (0, 0.75, 1.0), (1.7, 0.1, 1.8))
    spawn(-1.0, 0.6, "stone", "glow_violet")


@home
def echoveil_bell_cell():
    disc("stone", (0, 0.35, 0.08), 1.5, 0.16, 8)
    cone("stone", (0, 0.45, 0.75), 1.05, 1.0, 1.25, n=8)
    ball("stonedark", (0, 0.45, 1.35), (1.05, 1.05, 0.55))
    door(-0.6, 0.72, 1.45, "wood", z=0.1)
    for s in (-1, 1):
        limb("wood", (0.95 * s, 0.45, 1.3), (0.85 * s, 0.45, 3.1), 0.09)
    limb("wood", (-1.15, 0.45, 3.1), (1.15, 0.45, 3.1), 0.1)
    prism("side_color", (0, 0.45, 3.12), 0.95, 2.5, 0.35, PI / 2)
    cone("gold", (0, 0.45, 2.55), 0.5, 0.22, 0.75, n=10)
    ring("gold", (0, 0.45, 2.2), 0.5, 0.06, n=10)
    ball("dark", (0, 0.45, 2.12), 0.12, sub=1)
    limb("wood", (1.0, -0.75, 1.2), (0.3, 0.0, 2.35), 0.07)
    limb("dark", (0.7, -0.4, 1.8), (0.7, 0.3, 3.05), 0.015, n=4)
    for i, r in enumerate((0.75, 1.0)):
        ring("glow_violet", (0, 0.45, 2.45), r, 0.015, n=20)
    for x in (-1.2, 1.2):
        cone("bone", (x, -0.6, 0.32), 0.06, 0.05, 0.35, n=6)
        cone("flame", (x, -0.6, 0.57), 0.045, 0, 0.14, n=5)
    spawn(-1.4, slab="stone", glow="glow_violet")


@home
def facetborn_three_corners():
    cone("stonedark", (0, 0.3, 0.08), 1.75, 1.65, 0.16, n=6)
    pts = [(0, 1.35), (-1.2, -0.45), (1.2, -0.45)]
    for x, y in pts:
        shard("glow_blue", (x, y, 1.0), 0.32, 2.3)
        cone("stone", (x, y, 0.22), 0.5, 0.34, 0.3, n=6)
    top = (0, 0.15, 3.1)
    for i, (x, y) in enumerate(pts):
        limb("ice", (x, y, 2.2), top, 0.06, n=5)
        x2, y2 = pts[(i + 1) % 3]
        limb("ice", (x, y, 2.2), (x2, y2, 2.2), 0.05, n=5)
        if i != 1:
            sheet("glass", (x, y, 2.2), (x2, y2, 2.2), top)
    shard("glow_blue", top, 0.24, 0.8)
    shard("ice", (0, 0.3, 1.2), 0.2, 0.9)
    ring("side_color", (0, 0.3, 1.25), 0.45, 0.05, (0.3, 0.2, 0), 6)
    for x in (-1.2, 1.2):
        box("side_color", (x, -0.8, 0.45), (0.34, 0.06, 0.45))
    spawn(-1.35, 0.6, "stone", "glow_blue")


@home
def facetborn_cracked_geode():
    disc("stonedark", (0, 0.3, 0.06), 1.6, 0.12, 9)
    for s in (-1, 1):
        for a, r in ((0, 0.85), (1, 0.75), (2, 0.6)):
            ball("stonedark" if a % 2 else "stone", (s * (0.95 + 0.08 * a), 0.35 + 0.4 * (a - 1), 0.65 + 0.45 * a), (r * 0.72, r * 0.8, r), rot=(a, 0.3 * s, a), sub=1)
        for i in range(6):
            shard("glow_violet" if i % 3 else "glow_blue", (0.62 * s, 0.05 + 0.18 * (i % 3), 0.45 + i * 0.27), 0.11, 0.6, rot=(0.2 * (i - 3), -s * (1.2 - 0.15 * i), 0))
    box("black", (0, 0.75, 0.95), (1.0, 0.1, 1.7))
    ball("stonedark", (0.1, 0.9, 1.1), (0.9, 0.5, 1.15), sub=1)
    for x, y, h, t in ((0.15, 0.6, 1.3, 0.1), (-0.25, 0.65, 0.95, -0.25), (0.4, 0.7, 0.8, 0.4)):
        shard("purple", (x, y, 2.05), 0.16, h, rot=(0, t, 0))
    for x, y, t in ((1.5, -0.65, 1.2), (-1.45, -0.75, -1.0), (1.2, -1.0, 0.6)):
        shard("glow_violet", (x, y, 0.2), 0.1, 0.45, rot=(0, t, 0))
    sheet("side_color", (-1.5, -0.35, 1.5), (-1.0, -0.42, 1.65), (-1.0, -0.5, 0.7), (-1.45, -0.42, 0.8))
    spawn(-1.15, 0.6, "stone", "glow_violet")


@home
def cogwick_crooked_laboratory():
    disc("stone", (0, 0.3, 0.07), 1.5, 0.14, 9)
    box("wood", (0, 0.4, 0.75), (1.6, 1.5, 1.25))
    box("cloth", (0.12, 0.38, 1.8), (1.75, 1.6, 0.95), rot=(0, 0.07, 0.05))
    prism("side_color", (0.2, 0.38, 2.28), 2.1, 1.9, 0.9)
    box("stonedark", (0.75, 0.75, 2.9), (0.32, 0.32, 1.1), rot=(0, 0.14, 0))
    limb("rust", (-0.55, 0.5, 2.5), (-0.75, 0.2, 3.35), 0.14, 0.2, n=9)
    limb("glass", (-0.75, 0.2, 3.35), (-0.78, 0.15, 3.42), 0.19, n=9)
    door(-0.38, 0.72, 1.25, "gold", z=0.1)
    gearwheel("gold", (0.62, -0.47, 1.85), 0.3)
    gearwheel("steel", (0.22, -0.47, 2.12), 0.17, 0.3, 7)
    win(-0.42, -0.45, 1.8, 0.3, 0.36)
    path("rust", [(0.85, 0.2, 0.4), (1.25, 0.2, 0.5), (1.25, 0.2, 1.6), (1.0, 0.2, 1.7)], 0.08)
    ball("rust", (1.25, 0.2, 0.75), 0.24, sub=1)
    box("wood", (-1.2, -0.5, 0.35), (0.5, 0.45, 0.45))
    gearwheel("steel", (-1.2, -0.55, 0.65), 0.16, 0, 7)
    spawn(-1.25, 0.5, "stone")


@home
def cogwick_music_box():
    box("wood", (0, 0.45, 0.4), (2.4, 1.7, 0.8))
    for z in (0.08, 0.76):
        box("gold", (0, 0.45, z), (2.5, 1.8, 0.1))
    box("wood", (0, 1.35, 1.65), (2.4, 0.14, 1.75), rot=(-0.12, 0, 0))
    box("wine", (0, 1.24, 1.65), (2.05, 0.05, 1.4), rot=(-0.12, 0, 0))
    ring("gold", (0, 1.2, 1.7), 0.5, 0.05, (PI / 2 - 0.12, 0, 0), 14)
    disc("gold", (0, 0.4, 0.88), 0.62, 0.1, 14)
    cone("side_color", (0, 0.4, 1.2), 0.42, 0.08, 0.55, n=10)
    ball("cloth", (0, 0.4, 1.68), 0.12, sub=1)
    for s in (-1, 1):
        limb("cloth", (0, 0.4, 1.48), (0.3 * s, 0.35, 1.85), 0.035)
    limb("steel", (1.25, 0.45, 0.45), (1.6, 0.45, 0.45), 0.05)
    ring("gold", (1.75, 0.45, 0.62), 0.17, 0.05, (PI / 2, 0, 0), 9)
    ring("gold", (1.75, 0.45, 0.28), 0.17, 0.05, (PI / 2, 0, 0), 9)
    limb("steel", (-0.75, -0.45, 0.4), (-0.75, -0.35, 0.4), 0.22, n=12)
    limb("steel", (0.75, -0.45, 0.4), (0.75, -0.35, 0.4), 0.22, n=12)
    steps("wood", -0.55, 0.8, 4, 0.16, 0.2)
    for x in (-1.1, 1.1):
        cone("gold", (x, -0.3, 1.0), 0.07, 0.05, 0.36, n=6)
        ball("glow_amber", (x, -0.3, 1.25), 0.1, sub=1)
    spawn(-1.75, 0.55, "wood")


@home
def gorrakai_tusk_hall():
    disc("bark", (0, 0.4, 0.06), 1.9, 0.12, 9)
    box("bark", (0, 0.5, 0.75), (2.1, 2.0, 1.3))
    prism("wood", (0, 0.5, 1.35), 2.8, 2.5, 1.3)
    prism("bark", (0, -0.7, 1.45), 2.2, 0.12, 1.0)
    for s in (-1, 1):
        path("bone", [(1.0 * s, -0.85, 0), (1.35 * s, -0.95, 1.0), (1.05 * s, -1.0, 2.0), (0.35 * s, -0.95, 2.6)], 0.2, 0.04, n=7)
        limb("wood", (0.2 * s, -0.8, 2.45), (-0.45 * s, -0.8, 3.2), 0.07)
        for y in (0.2, 1.0):
            cone("bone", (1.15 * s, y, 1.7), 0.08, 0, 0.45, rot=(0, 0.8 * s, 0), n=5)
        limb("wood", (1.55 * s, -0.95, 0), (1.55 * s, -0.95, 1.1), 0.07)
        flames(1.55 * s, -0.95, 1.05, 0.45)
    door(-0.78, 0.95, 1.6, "wood", z=0.05)
    ball("bone", (0, -0.95, 2.05), (0.28, 0.2, 0.3), sub=1)
    box("black", (0.1, -1.13, 2.08), (0.1, 0.05, 0.09), mir=True)
    flag(-0.72, -0.82, 1.55, 0.36, 0.8)
    flag(0.72, -0.82, 1.55, 0.36, 0.8)
    spawn(-1.6, 0.62, "bark", "glow_red")


@home
def gorrakai_great_drum():
    disc("bark", (0, 0.35, 0.06), 1.75, 0.12, 9)
    cone("red", (0, 0.45, 1.05), 1.2, 1.2, 1.7, n=12)
    cone("bone", (0, 0.45, 1.95), 1.28, 1.22, 0.14, n=12)
    for z in (0.28, 1.82):
        ring("wood", (0, 0.45, z), 1.24, 0.08, n=12)
    for i in range(12):
        if i in (8, 9):
            continue
        a, b = i * PI / 6 + 0.1, (i + 0.5) * PI / 6 + 0.1
        limb("cloth", (1.24 * C(a), 0.45 + 1.24 * SN(a), 1.8), (1.24 * C(b), 0.45 + 1.24 * SN(b), 0.3), 0.025, n=4)
        limb("cloth", (1.24 * C(b), 0.45 + 1.24 * SN(b), 0.3), (1.24 * C(a + PI / 6), 0.45 + 1.24 * SN(a + PI / 6), 1.8), 0.025, n=4)
    door(-0.78, 0.85, 1.55, "bark", z=0.08)
    for s in (-1, 1):
        limb("wood", (1.5 * s, 0.6, 0.1), (0.35 * s, 0.3, 3.0), 0.1)
        ball("bone", (0.32 * s, 0.29, 3.05), 0.22, sub=1)
        path("bone", [(1.2 * s, -0.7, 0.1), (1.6 * s, -0.8, 0.7), (1.5 * s, -0.85, 1.3)], 0.1, 0.02)
    limb("wood", (-0.7, 0.42, 2.55), (0.7, 0.42, 2.55), 0.05)
    flag(0, 0.36, 2.55, 0.55, 0.55)
    spawn(-1.45, 0.6, "bark", "glow_red")


@home
def blackquill_wrecked_prow():
    disc("stonedark", (0, 0.3, 0.05), 1.7, 0.1, 9)
    for z, w, y0 in ((0.4, 0.75, -0.55), (0.8, 0.95, -0.75), (1.2, 1.1, -0.95), (1.6, 1.2, -1.15)):
        for s in (-1, 1):
            if z < 1.5:
                limb("bark" if z in (0.4, 1.2) else "wood", (0.5 * s, y0 * 0.55, z), (w * s, 0.35, z), 0.17, n=6)
            else:
                limb("wood", (0, y0, z + 0.05), (w * s, 0.35, z), 0.17, n=6)
            limb("wood", (w * s, 0.35, z), (w * s, 1.35, z), 0.17, n=6)
    box("woodlight", (0, 0.65, 1.72), (2.2, 1.5, 0.08))
    limb("bark", (0, -1.0, 1.7), (0, -1.75, 2.35), 0.1, 0.05)
    limb("bark", (0.1, 0.8, 1.7), (0.3, 0.8, 3.7), 0.09, 0.06)
    limb("bark", (-0.55, 0.75, 3.1), (1.0, 0.75, 3.2), 0.05)
    sheet("side_color", (-0.5, 0.72, 3.08), (0.95, 0.72, 3.18), (0.85, 0.62, 2.1), (0.25, 0.6, 2.3), (-0.35, 0.62, 2.0))
    ball("feather", (0, -1.22, 1.95), (0.16, 0.22, 0.2), sub=1)
    limb("gold", (0, -1.4, 1.95), (0, -1.65, 1.88), 0.07, 0.01, n=5)
    sheet("black", (-0.42, -0.36, 0.08), (0.42, -0.36, 0.08), (0.42, -0.5, 1.45), (-0.42, -0.5, 1.45))
    for x in (-0.95, 0.95):
        ball("glow_amber", (x, -0.15, 1.95), 0.1, sub=1)
    ring("steel", (1.3, -0.35, 0.6), 0.16, 0.05, (PI / 2, 0, 0), 8)
    path("steel", [(1.3, -0.35, 0.45), (1.3, -0.35, 0.1), (1.6, -0.4, 0.25)], 0.05)
    spawn(-1.35, 0.55, "stone")


@home
def blackquill_back_room():
    disc("stonedark", (0, 0.3, 0.05), 1.6, 0.1, 9)
    box("stonedark", (0, 0.45, 0.85), (1.8, 1.4, 1.5))
    box("bark", (0, 0.45, 1.95), (2.1, 1.7, 0.75))
    prism("dark", (0, 0.45, 2.3), 2.4, 2.0, 0.9)
    door(-0.3, 0.7, 1.4, "wood", z=0.08)
    sheet("side_color", (-0.34, -0.42, 1.2), (0.02, -0.42, 1.25), (-0.1, -0.44, 0.5), (-0.32, -0.42, 0.2))
    limb("wood", (0.75, -0.35, 1.75), (0.75, -0.95, 1.75), 0.04)
    for x, y in ((0.75, -0.85), (0.62, -0.78), (0.88, -0.78)):
        ball("gold", (x, y, 1.52), 0.1, sub=1)
    win(-0.6, -0.42, 1.95, 0.4, 0.4, "glow_amber")
    win(0.15, -0.42, 1.95, 0.3, 0.3, "black")
    for x, y, t in circle(9, 0.42):
        limb("bark", (0.5 + x, 0.5 + y, 3.0), (0.5 + 0.42 * C(t + 0.9), 0.5 + 0.42 * SN(t + 0.9), 3.12), 0.06, n=5)
    ball("gold", (0.5, 0.5, 3.05), (0.3, 0.3, 0.12), sub=1)
    box("wood", (-1.25, -0.35, 0.3), (0.5, 0.4, 0.45))
    box("wood", (-1.2, -0.3, 0.7), (0.35, 0.3, 0.3), rot=(0, 0, 0.4))
    shard("glow_violet", (-1.2, -0.3, 1.0), 0.08, 0.3)
    spawn(-1.2, 0.52, "stone")


@home
def gilded_lily_manor():
    disc("water", (0, 0.3, 0.05), 1.9, 0.1, 12)
    disc("leafdark", (0, 0.35, 0.16), 1.55, 0.12, 12)
    for i in range(6):
        t = i * PI / 3 + PI / 6
        cone("gold", (1.0 * C(t), 0.4 + 0.95 * SN(t), 1.0), 0.09, 0.09, 1.6, n=7)
    for i in range(10):
        t = i * PI / 5
        ball("pink" if i % 2 else "white", (0.95 * C(t), 0.4 + 0.95 * SN(t), 2.05), (0.42, 0.2, 0.42), rot=(0, -0.5, t), sub=1)
    ball("pink", (0, 0.4, 2.2), (0.9, 0.9, 0.35))
    cone("gold", (0, 0.4, 2.65), 0.3, 0.12, 0.35, n=8)
    ball("glow_amber", (0, 0.4, 2.95), 0.17, sub=1)
    box("wine", (0, 0.65, 0.55), (0.8, 0.6, 0.65))
    box("wine", (0, 0.95, 1.1), (0.9, 0.15, 0.9))
    box("gold", (0, 0.95, 1.58), (0.95, 0.18, 0.1))
    box("side_color", (0, -0.75, 0.25), (0.8, 1.3, 0.03))
    flag(-0.9, -0.42, 1.75, 0.32, 0.85)
    flag(0.9, -0.42, 1.75, 0.32, 0.85)
    disc("leaf", (1.5, -1.0, 0.13), 0.36, 0.05, 9)
    spawn(-1.5, 0.66, "leafdark")


@home
def gilded_debt_office():
    box("stonedark", (0, 0.35, 0.1), (2.5, 2.0, 0.2))
    box("stone", (0, 0.45, 1.0), (2.1, 1.5, 1.65), top=0.94)
    box("moss", (0, 0.45, 1.95), (2.4, 1.8, 0.2))
    box("stone", (0, 0.45, 2.3), (1.5, 1.2, 0.55))
    cone("gold", (0, 0.45, 2.75), 0.85, 0.3, 0.4, n=8)
    limb("steel", (0, -0.34, 0.95), (0, -0.2, 0.95), 0.72, n=16)
    ring("dark", (0, -0.35, 0.95), 0.68, 0.07, (PI / 2, 0, 0), 16)
    box("black", (0, -0.42, 0.75), (0.66, 0.1, 1.1))
    limb("steel", (0.72, -0.85, 0.95), (0.78, -0.72, 0.95), 0.6, n=14)
    ring("gold", (0.68, -0.95, 0.95), 0.2, 0.035, (PI / 2 + 0.2, 0, 0.9), 8)
    box("side_color", (0, -0.42, 1.95), (1.3, 0.06, 0.26))
    limb("gold", (0, 0.45, 2.9), (0, 0.45, 3.4), 0.04)
    limb("gold", (-0.5, 0.45, 3.35), (0.5, 0.45, 3.25), 0.03)
    for x, z in ((-0.5, 3.0), (0.5, 2.9)):
        cone("gold", (x, 0.45, z), 0.06, 0.2, 0.1, n=8)
        limb("gold", (x, 0.45, z), (x, 0.45, z + 0.33), 0.01, n=3)
    for x, z in ((-1.35, 0.1), (-1.2, 0.17), (-1.4, 0.24)):
        disc("gold", (x, -0.5, z), 0.22, 0.07, 9)
    win(-0.8, -0.32, 1.45, 0.24, 0.28)
    spawn(-1.45, 0.52, "stone")


@home
def aeonshell_shell_house():
    disc("moss", (0, 0.35, 0.06), 1.8, 0.12, 12)
    cone("tort", (0, 0.45, 0.6), 1.35, 1.3, 1.0, n=10)
    ball("shell", (0, 0.45, 1.05), (1.6, 1.5, 1.2))
    for i in range(6):
        t = i * PI / 3 + PI / 6
        cone("bark", (1.05 * C(t), 0.45 + 1.0 * SN(t), 1.75), 0.34, 0.26, 0.14, rot=(0.6 * -SN(t), 0.6 * C(t), t), n=6)
    cone("bark", (0, 0.45, 2.24), 0.45, 0.35, 0.14, n=6)
    box("stone", (0, -0.85, 0.85), (1.35, 0.5, 1.65))
    door(-1.13, 0.9, 1.5, "wood", z=0.05)
    box("glow_amber", (0.85, -0.78, 1.0), (0.2, 0.1, 0.26), mir=True)
    cone("gold", (0, 0.45, 2.42), 0.3, 0.24, 0.2, n=8)
    cone("glass", (0, 0.45, 2.7), 0.22, 0.05, 0.36, n=8)
    cone("glass", (0, 0.45, 3.05), 0.05, 0.22, 0.36, n=8)
    cone("glow_amber", (0, 0.45, 2.62), 0.16, 0.02, 0.18, n=8)
    cone("gold", (0, 0.45, 3.3), 0.26, 0.3, 0.12, n=8)
    box("side_color", (0, -1.12, 1.78), (0.8, 0.05, 0.28))
    spawn(-1.75, 0.6, "moss")


@home
def aeonshell_quick_clock():
    disc("stone", (0, 0.35, 0.07), 1.4, 0.14, 9)
    box("wood", (0, 0.45, 1.0), (1.3, 1.1, 1.8), top=0.85)
    box("woodlight", (0, 0.45, 2.35), (1.5, 1.2, 1.1))
    box("gold", (0, 0.45, 1.82), (1.4, 1.15, 0.1))
    ball("shell", (0, 0.45, 2.95), (0.95, 0.8, 0.55))
    limb("cloth", (0, -0.2, 2.35), (0, -0.14, 2.35), 0.46, n=14)
    ring("gold", (0, -0.2, 2.35), 0.48, 0.05, (PI / 2, 0, 0), 14)
    limb("dark", (0, -0.23, 2.35), (0.05, -0.23, 2.68), 0.025, n=4)
    limb("dark", (0, -0.23, 2.35), (0.25, -0.23, 2.28), 0.03, n=4)
    door(-0.12, 0.72, 1.45, "gold", z=0.1)
    for s in (-1, 1):
        limb("steel", (0.95 * s, 0.35, 0.1), (0.95 * s, 0.35, 1.5), 0.03)
        gearwheel("gold", (0.95 * s, 0.35, 1.7), 0.26, 0.3 * s)
        for i in range(3):
            limb("side_color", (0.95 * s, 0.5 + 0.1 * i, 2.7 - i * 0.3), ((1.65 - 0.12 * i) * s, 0.8, 2.85 - i * 0.3), 0.05, 0.01, n=4)
    ball("glow_amber", (0, 0.45, 3.55), 0.12, sub=1)
    spawn(-1.05, 0.55, "stone")


@home
def cinderhoard_volcano_nest():
    cone("stonedark", (0, 0.5, 0.75), 2.1, 1.35, 1.5, n=10)
    for i in range(8):
        t = -PI / 2 + (i + 0.5) * PI / 4
        if i in (0, 7):
            continue
        cone("dark", (1.35 * C(t), 0.5 + 1.3 * SN(t), 1.75), 0.32, 0.05, 1.0 + 0.4 * (i % 2), rot=(-0.3 * SN(t), 0.3 * C(t), 0), n=5)
    cone("glow_red", (0, 0.5, 1.5), 1.1, 1.05, 0.06, n=10)
    ball("gold", (0, 0.65, 1.5), (0.8, 0.7, 0.35))
    for x, y in ((0.5, 0.2), (-0.45, 0.25)):
        ball("rust", (x, y, 1.75), (0.18, 0.18, 0.24), sub=1)
    for x, z0 in ((-0.9, 1.3), (1.05, 1.2)):
        path("glow_red", [(x * 0.9, -0.65, z0), (x * 1.05, -1.05, 0.65), (x * 1.1, -1.35, 0.1)], 0.08, 0.05, n=5)
    door(-1.12, 1.15, 1.35, "dark", z=0.05, t=0.16, inside="glow_red")
    for s in (-1, 1):
        path("bone", [(0.75 * s, -1.2, 0), (0.95 * s, -1.4, 0.9), (0.7 * s, -1.45, 1.6)], 0.13, 0.02)
        limb("wood", (1.55 * s, -1.05, 0), (1.55 * s, -1.05, 2.1), 0.05)
        sheet("side_color", (1.55 * s, -1.08, 2.05), (1.55 * s, -1.08, 1.4), (2.05 * s, -1.08, 1.75))
    spawn(-2.1, 0.75, "dark", "glow_red")


@home
def cinderhoard_tax_vault():
    disc("stonedark", (0, 0.3, 0.05), 1.45, 0.1, 8)
    box("wood", (0, 0.45, 0.6), (2.0, 1.3, 1.05))
    limb("wood", (-1.0, 0.45, 1.12), (1.0, 0.45, 1.12), 0.65, n=10)
    for x in (-0.95, 0, 0.95):
        limb("gold", (x - 0.07, 0.45, 1.12), (x + 0.07, 0.45, 1.12), 0.69, n=10)
        if x:
            box("gold", (x, -0.22, 0.6), (0.14, 0.05, 1.05))
    door(-0.24, 0.62, 1.05, "gold", z=0.05)
    box("steel", (0, -0.28, 1.32), (0.4, 0.14, 0.3))
    limb("dark", (0, 0.45, 1.75), (0, 0.45, 2.35), 0.05)
    limb("gold", (-0.55, 0.45, 2.3), (0.55, 0.45, 2.3), 0.04)
    for s in (-1, 1):
        cone("gold", (0.55 * s, 0.45, 2.0), 0.08, 0.24, 0.12, n=8)
        limb("gold", (0.55 * s, 0.45, 2.05), (0.55 * s, 0.45, 2.3), 0.012, n=3)
    for i, (x, y) in enumerate(((1.2, -0.35), (1.35, 0.0), (-1.2, -0.4))):
        for j in range(3 + i):
            disc("gold", (x + 0.02 * j, y, 0.13 + j * 0.07), 0.18, 0.06, 8)
    flag(-0.55, -0.3, 1.45, 0.32, 0.6)
    box("paper", (0.62, -0.28, 0.75), (0.3, 0.03, 0.42), rot=(0, 0.1, 0))
    spawn(-1.05, 0.48, "stone", "glow_red")


@home
def rimefolk_winter_throne():
    cone("ice", (0, 0.35, 0.1), 1.8, 1.65, 0.2, n=9)
    box("white", (0, 0.5, 0.4), (1.9, 1.5, 0.45), top=0.9)
    box("ice", (0, 0.95, 1.3), (1.2, 0.35, 1.7))
    for x, h in ((-0.85, 1.7), (-0.5, 2.35), (0, 3.0), (0.5, 2.4), (0.85, 1.75)):
        cone("ice", (x, 1.05, 0.5 + h / 2), 0.26, 0.02, h, n=5)
    box("side_color", (0, 0.76, 1.3), (0.7, 0.04, 1.1))
    for s in (-1, 1):
        box("ice", (0.7 * s, 0.45, 0.85), (0.22, 0.8, 0.5))
        cone("ice", (1.35 * s, -0.5, 0.8), 0.24, 0.02, 1.4, n=5)
        cone("ice", (1.55 * s, 0.1, 0.55), 0.2, 0.02, 0.9, n=5)
        ball("glow_blue", (0.7 * s, 0.1, 1.2), 0.11, sub=1)
    steps("ice", -0.4, 1.1, 3, 0.22, 0.14)
    ball("white", (1.1, 0.9, 0.3), (0.5, 0.4, 0.2), sub=1)
    spawn(-1.4, 0.6, "ice", "glow_blue")


@home
def rimefolk_slide_house():
    disc("ice", (0, 0.3, 0.05), 1.75, 0.1, 11)
    ball("white", (0, 0.65, 0.55), (1.15, 1.05, 1.25))
    for z, r in ((0.35, 1.14), (0.75, 1.13), (1.15, 1.0)):
        ring("ice", (0, 0.65, z), r, 0.025, n=16)
    limb("white", (0, -0.05, 0.42), (0, -0.62, 0.42), 0.55, n=10)
    limb("black", (0, -0.6, 0.42), (0, -0.65, 0.42), 0.42, n=10)
    path("ice", [(0.1, 0.65, 1.75), (0.85, 0.2, 1.6), (1.35, -0.3, 1.1), (1.3, -0.85, 0.55), (0.75, -1.25, 0.2)], 0.24, 0.26, n=6)
    for a, b in (((0.85, 0.0, 1.85), (1.55, -0.45, 1.3)), ((1.55, -0.45, 1.3), (1.5, -1.0, 0.75))):
        limb("side_color", a, b, 0.05)
    box("white", (0, 0.65, 1.8), (0.6, 0.6, 0.2))
    limb("wood", (-0.15, 0.75, 1.8), (-0.15, 0.75, 2.7), 0.035)
    sheet("side_color", (-0.15, 0.75, 2.65), (-0.15, 0.75, 2.2), (0.4, 0.72, 2.43))
    for x, y, r in ((-1.25, -0.4, 0.26), (-1.0, -0.65, 0.2), (-1.12, -0.5, 0.52)):
        ball("white", (x, y, r if r < 0.5 else 0.5), 0.2, sub=1)
    ball("glow_blue", (-0.62, -0.2, 0.85), 0.1, sub=1)
    spawn(-1.3, 0.5, "ice", "glow_blue")


@home
def pyrekin_relighting_brazier():
    disc("dark", (0, 0.35, 0.08), 1.5, 0.16, 8)
    disc("stonedark", (0, 0.35, 0.22), 1.15, 0.14, 8)
    for i in range(3):
        t = i * 2 * PI / 3 + PI / 2
        path("dark", [(0.95 * C(t), 0.35 + 0.95 * SN(t), 0.25), (0.6 * C(t), 0.35 + 0.6 * SN(t), 1.0), (0.85 * C(t), 0.35 + 0.85 * SN(t), 1.75)], 0.11, n=5)
    cone("rust", (0, 0.35, 1.6), 0.4, 1.0, 0.55, n=10)
    ring("gold", (0, 0.35, 1.88), 1.0, 0.07, n=10)
    flames(0, 0.35, 1.8, 2.0)
    for s in (-1, 1):
        box("stonedark", (1.15 * s, -0.55, 0.65), (0.32, 0.32, 1.2), top=0.75)
        flames(1.15 * s, -0.55, 1.2, 0.5)
        sheet("side_color", (0.98 * s, -0.73, 1.05), (1.3 * s, -0.73, 1.05), (1.3 * s, -0.75, 0.4), (0.98 * s, -0.75, 0.4))
    ball("glow_red", (0, 0.35, 0.4), (0.35, 0.35, 0.2), sub=1)
    steps("stonedark", -0.75, 0.9, 1, 0.3, 0.14)
    spawn(-1.35, 0.6, "dark", "glow_red")


@home
def pyrekin_first_fireplace():
    disc("stonedark", (0, 0.3, 0.06), 1.6, 0.12, 9)
    for s in (-1, 1):
        for i in range(4):
            box("stone" if i % 2 else "stonelight", (0.95 * s, 0.4, 0.3 + i * 0.36), (0.55, 1.1 - 0.05 * i, 0.38), rot=(0, 0, 0.06 * (i % 3 - 1)))
    box("wood", (0, 0.3, 1.72), (2.7, 1.3, 0.22))
    box("stone", (0, 0.45, 2.3), (1.5, 0.95, 1.0), top=0.7)
    box("stonedark", (0, 0.45, 3.1), (0.85, 0.65, 0.75))
    box("stonelight", (0, 0.45, 3.5), (1.05, 0.8, 0.12))
    box("black", (0, 0.85, 0.85), (1.4, 0.15, 1.5))
    for a in (0.5, -0.5):
        limb("bark", (-0.5 * C(a), 0.45 - 0.5 * SN(a), 0.2), (0.5 * C(a), 0.45 + 0.5 * SN(a), 0.25), 0.1)
    flames(0, 0.5, 0.25, 1.2)
    cone("stonedark", (0, 0.45, 3.65), 0.2, 0.26, 0.2, n=7)
    box("side_color", (0, -0.36, 1.72), (1.3, 0.05, 0.3))
    for x, m in ((-0.95, "gold"), (0.95, "bone")):
        cone(m, (x, 0.1, 1.95), 0.12, 0.08, 0.25, n=7)
    limb("bark", (-1.5, -0.6, 0.18), (-0.95, -0.85, 0.18), 0.16, n=8)
    limb("bark", (1.5, -0.6, 0.18), (0.95, -0.85, 0.18), 0.16, n=8)
    spawn(-1.25, 0.58, "stone")


@home
def gelatinate_overflow_tank():
    disc("dark", (0, 0.35, 0.07), 1.7, 0.14, 10)
    cone("steel", (0, 0.5, 0.4), 1.2, 1.15, 0.55, n=12)
    cone("slime", (0, 0.5, 1.4), 1.05, 1.08, 1.7, n=12)
    for i in range(6):
        t = i * PI / 3 + PI / 6
        limb("steel", (1.12 * C(t), 0.5 + 1.12 * SN(t), 0.4), (1.12 * C(t), 0.5 + 1.12 * SN(t), 2.3), 0.07)
    ring("steel", (0, 0.5, 2.3), 1.14, 0.09, n=12)
    ball("slime", (0, 0.5, 2.3), (0.95, 0.95, 0.45))
    for t, l in ((-1.0, 1.2), (-2.3, 0.8), (0.3, 1.0)):
        path("slime", [(1.0 * C(t), 0.5 + 1.0 * SN(t), 2.45), (1.25 * C(t), 0.5 + 1.25 * SN(t), 2.2), (1.25 * C(t), 0.5 + 1.25 * SN(t), 2.2 - l)], 0.2, 0.13)
    path("rust", [(1.1, 0.9, 0.5), (1.6, 0.9, 0.6), (1.6, 0.9, 2.6), (0.5, 0.7, 2.9), (0.4, 0.65, 2.6)], 0.11)
    limb("steel", (0, -0.6, 0.65), (0, -0.85, 0.6), 0.48, n=12)
    limb("slime", (0, -0.83, 0.6), (0, -0.87, 0.6), 0.4, n=12)
    ring("side_color", (0, -0.85, 0.6), 0.46, 0.06, (PI / 2, 0, 0), 14)
    box("side_color", (0, -0.68, 1.55), (0.7, 0.05, 0.4))
    spawn(-1.6, 0.68, "dark", "glow_green")


@home
def gelatinate_jelly_mould():
    disc("white", (0, 0.35, 0.08), 1.65, 0.1, 14)
    ring("gold", (0, 0.35, 0.13), 1.6, 0.05, n=16)
    for z, r, m in ((0.45, 1.15, "slimepink"), (1.05, 0.95, "slimeblue"), (1.6, 0.7, "slimepink")):
        cone(m, (0, 0.45, z), r, r * 0.88, 0.58, n=12)
        for i in range(10):
            t = i * PI / 5 + 0.2
            if z < 0.5 and abs(t - 3 * PI / 2) < 0.45:
                continue
            limb(m, (r * 0.98 * C(t), 0.45 + r * 0.98 * SN(t), z - 0.28), (r * 0.86 * C(t), 0.45 + r * 0.86 * SN(t), z + 0.28), 0.15, 0.12)
    ball("slimeblue", (0, 0.45, 2.05), (0.45, 0.45, 0.3))
    crown(2.3, 0.3, 0.45)
    ball("red", (0, 0.45, 2.42), 0.14, sub=1)
    door(-0.78, 0.7, 1.1, "gold", z=0.1, inside="wine")
    for s in (-1, 1):
        limb("steel", (1.45 * s, -0.6, 0.1), (1.45 * s, -0.55, 1.4), 0.04)
        ball("steel", (1.45 * s, -0.55, 1.6), (0.17, 0.05, 0.26), sub=1)
        sheet("side_color", (1.3 * s, -0.64, 1.2), (1.6 * s, -0.64, 1.2), (1.6 * s, -0.66, 0.6), (1.3 * s, -0.66, 0.6))
    spawn(-1.95, 0.56, "white", "glow_pink")


@home
def silkbound_silk_cradle():
    disc("stonedark", (0, 0.35, 0.06), 1.7, 0.12, 9)
    for i in range(6):
        t = i * PI / 3 + PI / 6
        path("dark", [(1.5 * C(t), 0.45 + 1.4 * SN(t), 0), (1.6 * C(t), 0.45 + 1.5 * SN(t), 1.6), (1.0 * C(t), 0.45 + 0.95 * SN(t), 2.7)], 0.13, 0.03, n=5)
        limb("silk", (1.55 * C(t), 0.45 + 1.45 * SN(t), 1.5), (0.6 * C(t), 0.45 + 0.6 * SN(t), 1.1), 0.025, n=4)
        limb("silk", (1.05 * C(t), 0.45 + 1.0 * SN(t), 2.6), (0.45 * C(t), 0.45 + 0.45 * SN(t), 1.9), 0.02, n=4)
        u = t + PI / 3
        limb("silk", (1.58 * C(t), 0.45 + 1.48 * SN(t), 1.5), (1.58 * C(u), 0.45 + 1.48 * SN(u), 1.5), 0.02, n=4)
        limb("silk", (1.3 * C(t), 0.45 + 1.22 * SN(t), 2.2), (1.3 * C(u), 0.45 + 1.22 * SN(u), 2.2), 0.02, n=4)
    cone("silk", (0, 0.45, 0.55), 0.95, 0.65, 0.95, n=10)
    ball("silk", (0, 0.45, 1.45), (0.68, 0.68, 0.8))
    cone("silk", (0, 0.45, 2.35), 0.35, 0.05, 0.6, n=8)
    door(-0.42, 0.72, 1.45, "silk", z=0.08, inside="violet")
    for x, z in ((0.5, 1.75), (-0.45, 1.95), (0.1, 2.05)):
        ball("glow_violet", (x, -0.05, z), 0.08, sub=1)
    spawn(-1.45, 0.6, "stone", "glow_violet")


@home
def silkbound_tailors_loft():
    disc("stonedark", (0, 0.35, 0.05), 1.5, 0.1, 9)
    for x in (-0.75, 0.75):
        for y in (-0.15, 1.05):
            limb("dark", (x * 1.15, y, 0), (x, y, 1.5), 0.08)
    box("wood", (0, 0.45, 1.55), (1.95, 1.6, 0.14))
    box("purple", (0, 0.45, 2.15), (1.6, 1.3, 1.1))
    prism("dark", (0, 0.45, 2.7), 1.95, 1.65, 0.75)
    door(-0.22, 0.6, 1.0, "gold", z=1.62)
    win(-0.55, -0.22, 2.2)
    win(0.55, -0.22, 2.2)
    for i in range(3):
        limb("silk", (-0.32 + i * 0.32, -0.35, 1.5), (-0.32 + i * 0.32, -1.2, 0.15), 0.025, n=4)
    for i in range(5):
        z = 0.35 + i * 0.25
        y = -1.2 + (z - 0.15) * 0.63
        limb("silk", (-0.36, y, z), (0.36, y, z), 0.03, n=4)
    cone("wood", (0.95, 0.0, 1.95), 0.18, 0.18, 0.08, n=9)
    cone("silk", (0.95, 0.0, 2.15), 0.13, 0.13, 0.35, n=9)
    cone("wood", (0.95, 0.0, 2.35), 0.18, 0.18, 0.08, n=9)
    limb("steel", (-1.05, -0.2, 1.7), (-1.2, -0.25, 2.9), 0.03, 0.01, n=5)
    ring("steel", (-1.03, -0.19, 1.62), 0.06, 0.02, (PI / 2, 0, 0), 8)
    flag(0, -0.4, 1.45, 0.4, 0.5)
    ball("glow_violet", (0, 0.45, 1.3), 0.12, sub=1)
    spawn(-1.45, 0.52, "stone", "glow_violet")


@home
def ninecourts_ninth_cushion():
    disc("stone", (0, 0.35, 0.08), 1.65, 0.16, 8)
    for x in (-1.0, 1.0):
        for y in (-0.35, 1.2):
            limb("red", (x, y, 0.15), (x, y, 2.0), 0.09)
            ball("gold", (x, y, 2.05), 0.13, sub=1)
    for k, z, h in ((1.0, 2.15, 0.45), (0.62, 2.7, 0.45)):
        cone("navy", (0, 0.42, z + h / 2), 1.85 * k, 0.75 * k, h, rot=(0, 0, PI / 4), n=4)
        for s in (-1, 1):
            for y in (-0.88, 1.72):
                limb("gold", (1.3 * k * s, 0.42 + (y - 0.42) * k, z), (1.55 * k * s, 0.42 + (y - 0.42) * k * 1.18, z + 0.22), 0.05, 0.02, n=5)
    ball("gold", (0, 0.42, 3.2), 0.15, sub=1)
    ball("side_color", (0, 0.45, 0.42), (0.75, 0.65, 0.26))
    ball("wine", (0, 0.45, 0.72), (0.58, 0.5, 0.2))
    for s in (-1, 1):
        for y in (0.0, 0.9):
            ball("gold", (0.68 * s, y, 0.45), 0.07, sub=1)
        sheet("silk", (1.0 * s, -0.38, 2.0), (0.55 * s, -0.4, 2.0), (0.85 * s, -0.4, 1.1), (1.0 * s, -0.38, 0.4))
    box("wood", (0, 1.25, 1.1), (1.8, 0.06, 1.7))
    ring("gold", (0, 1.2, 1.3), 0.4, 0.05, (PI / 2, 0, 0), 14)
    spawn(-1.3, 0.55, "stone")


@home
def ninecourts_fortune_tent():
    disc("stonedark", (0, 0.35, 0.05), 1.55, 0.1, 10)
    for i in range(8):
        t0, t1 = i * PI / 4 + PI / 8, (i + 1) * PI / 4 + PI / 8
        a, b = (1.15 * C(t0), 0.45 + 1.1 * SN(t0)), (1.15 * C(t1), 0.45 + 1.1 * SN(t1))
        m = "wine" if i % 2 else "purple"
        if i != 5:
            sheet(m, (*a, 0.05), (*b, 0.05), (b[0], b[1], 1.5), (a[0], a[1], 1.5))
        sheet("purple" if i % 2 else "wine", (a[0] * 1.15, 0.45 + (a[1] - 0.45) * 1.15, 1.4), (b[0] * 1.15, 0.45 + (b[1] - 0.45) * 1.15, 1.4), (0, 0.45, 2.65))
    ring("gold", (0, 0.45, 1.42), 1.28, 0.05, n=8)
    limb("gold", (0, 0.45, 2.6), (0, 0.45, 2.95), 0.04)
    path("gold", [(0.12, 0.45, 3.4), (-0.12, 0.45, 3.3), (-0.17, 0.45, 3.12), (-0.05, 0.45, 2.97), (0.14, 0.45, 2.98)], 0.03, 0.05)
    for s in (-1, 1):
        sheet("side_color", (0.02 * s, -0.66, 1.45), (0.5 * s, -0.62, 1.45), (0.62 * s, -0.62, 0.08), (0.42 * s, -0.68, 0.6))
        limb("dark", (1.3 * s, -0.5, 0), (1.3 * s, -0.5, 1.2), 0.035)
        ball("glow_pink", (1.3 * s, -0.5, 1.3), 0.13, sub=1)
    disc("wood", (0, 0.35, 0.45), 0.36, 0.08, 9)
    limb("wood", (0, 0.35, 0.05), (0, 0.35, 0.42), 0.08)
    ball("glow_violet", (0, 0.35, 0.68), 0.19)
    spawn(-1.25, 0.52, "stone", "glow_pink")


@home
def masquerade_little_theatre():
    box("wood", (0, 0.45, 0.22), (2.7, 1.9, 0.44))
    box("wine", (0, 1.25, 1.35), (2.4, 0.12, 1.9))
    for s in (-1, 1):
        cone("gold", (1.15 * s, -0.35, 1.3), 0.14, 0.11, 1.75, n=8)
        path("red", [(1.0 * s, -0.25, 2.2), (0.75 * s, -0.28, 1.5), (0.98 * s, -0.25, 0.9), (0.95 * s, -0.25, 0.5)], 0.17, 0.13)
    box("gold", (0, -0.3, 2.25), (2.7, 0.3, 0.2))
    prism("wine", (0, -0.3, 2.35), 2.7, 0.3, 0.8)
    for x in (-0.75, -0.25, 0.25, 0.75):
        ball("red", (x, -0.42, 2.12), (0.28, 0.08, 0.2), sub=1)
    ball("white", (-0.2, -0.5, 2.62), (0.18, 0.08, 0.24), rot=(0, -0.2, 0), sub=1)
    ball("black", (0.2, -0.5, 2.6), (0.18, 0.08, 0.24), rot=(0, 0.2, 0), sub=1)
    box("wine", (0, 0.45, 2.3), (2.3, 1.5, 0.12))
    for i in range(6):
        ball("glow_amber", (-1.1 + i * 0.44, -0.55, 0.5), 0.07, sub=1)
    box("side_color", (0, -0.52, 0.25), (2.2, 0.05, 0.22))
    disc("dark", (0, 0.35, 0.46), 0.42, 0.04, 12)
    steps("wood", -0.62, 0.9, 3, 0.2, 0.14)
    spawn(-1.5, 0.56, "wood")


@home
def masquerade_spare_door():
    disc("stonedark", (0, 0.25, 0.05), 1.45, 0.1, 8)
    box("stone", (0, 0.4, 0.16), (1.6, 0.9, 0.14))
    for s in (-1, 1):
        box("cloth", (0.68 * s, 0.4, 1.2), (0.26, 0.3, 2.1))
    box("cloth", (0, 0.4, 2.35), (1.75, 0.36, 0.28))
    prism("cloth", (0, 0.4, 2.48), 1.7, 0.36, 0.36)
    sheet("black", (-0.55, 0.42, 0.22), (0.55, 0.42, 0.22), (0.55, 0.42, 2.2), (-0.55, 0.42, 2.2))
    box("side_color", (0.88, -0.02, 1.2), (0.09, 0.95, 1.95), rot=(0, 0, 0.5))
    ball("gold", (0.98, -0.42, 1.15), 0.07, sub=1)
    ball("white", (0, 0.2, 2.66), (0.15, 0.06, 0.2), sub=1)
    limb("dark", (-1.15, -0.1, 0), (-1.15, -0.1, 1.9), 0.04)
    path("dark", [(-1.15, -0.1, 1.9), (-1.05, -0.2, 2.1), (-0.85, -0.3, 2.0)], 0.035)
    box("glow_amber", (-0.85, -0.3, 1.85), (0.2, 0.2, 0.26))
    for i in range(3):
        cone("dark", (-1.05 + i * 0.05, 0.62 - i * 0.02, 1.15 + 0.02 * i), 0.24 - i * 0.03, 0.05, 0.5, n=6)
    limb("wood", (-1.0, 0.62, 0), (-1.0, 0.62, 1.8), 0.04)
    box("brown", (1.2, 0.55, 0.32), (0.6, 0.35, 0.42))
    box("brown", (1.2, 0.55, 0.65), (0.5, 0.3, 0.2))
    box("glow_violet", (0, 0.44, 1.2), (0.9, 0.02, 0.05))
    spawn(-1.05, 0.55, "stone", "glow_violet")


@home
def ratline_signal_box():
    disc("stonedark", (0, 0.35, 0.05), 1.65, 0.1, 9)
    box("rust", (0, 0.5, 0.75), (1.6, 1.3, 1.35))
    box("wood", (0, 0.5, 1.5), (2.0, 1.7, 0.12))
    box("wood", (0, 0.5, 1.75), (1.75, 1.4, 0.4))
    box("glow_amber", (0, 0.5, 2.15), (1.6, 1.25, 0.42))
    for x in (-0.82, -0.27, 0.27, 0.82):
        for y in (-0.15, 1.15):
            box("wood", (x, y, 2.15), (0.09, 0.09, 0.45))
    prism("side_color", (0, 0.5, 2.36), 1.95, 2.2, 0.6, PI / 2)
    door(-0.2, 0.68, 1.3, "wood", z=0.08)
    for i in range(6):
        box("wood", (1.15, -0.35 + i * 0.22, 0.2 + i * 0.25), (0.5, 0.2, 0.06))
    limb("dark", (-1.3, -0.2, 0), (-1.3, -0.2, 3.1), 0.06)
    box("red", (-0.95, -0.24, 2.9), (0.75, 0.04, 0.2), rot=(0, -0.4, 0))
    box("white", (-0.75, -0.27, 2.98), (0.12, 0.03, 0.2), rot=(0, -0.4, 0))
    ball("glow_red", (-1.3, -0.3, 2.75), 0.1, sub=1)
    limb("cloth", (0.45, -0.22, 1.72), (0.45, -0.28, 1.72), 0.2, n=12)
    limb("dark", (0.45, -0.3, 1.72), (0.45, -0.3, 1.86), 0.015, n=4)
    spawn(-1.3, 0.52, "stone", "glow_red")


@home
def ratline_union_hall():
    disc("stonedark", (0, 0.35, 0.05), 1.7, 0.1, 9)
    box("rust", (0, 0.5, 0.95), (2.2, 1.6, 1.75))
    for i in range(3):
        prism("dark", (-0.73 + i * 0.73, 0.5, 1.82), 0.73, 1.6, 0.42)
    box("rust", (0, -0.28, 2.0), (1.3, 0.16, 0.7))
    box("stonelight", (0, -0.28, 2.38), (1.45, 0.24, 0.1))
    ball("cloth", (0, -0.42, 2.02), (0.2, 0.09, 0.22), sub=1)
    ring("gold", (0, -0.4, 2.02), 0.28, 0.035, (PI / 2, 0, 0), 12)
    door(-0.36, 0.95, 1.5, "wood", z=0.06)
    for s in (-1, 1):
        win(0.82 * s, -0.32, 1.1, 0.34, 0.5)
        limb("wood", (1.45 * s, -0.55, 0), (1.4 * s, -0.5, 1.95), 0.045)
        box("side_color", (1.4 * s, -0.55, 1.75), (0.6, 0.05, 0.42), rot=(0, 0.08 * s, 0))
        flag(0.92 * s, -0.4, 1.95, 0.3, 0.45)
    limb("dark", (0.85, 1.0, 1.8), (0.85, 1.0, 3.1), 0.17, 0.14, n=8)
    ring("rust", (0.85, 1.0, 3.0), 0.17, 0.04, n=8)
    cone("wood", (-1.35, -0.75, 0.3), 0.24, 0.26, 0.5, n=8)
    flames(-1.35, -0.75, 0.5, 0.4)
    spawn(-1.35, 0.55, "stone", "glow_red")


@home
def tempestari_wind_gate():
    disc("stone", (0, 0.35, 0.07), 1.55, 0.14, 9)
    ring("gold", (0, 0.45, 1.75), 1.25, 0.11, (PI / 2, 0, 0), 20)
    ring("stormlight", (0, 0.45, 1.75), 1.0, 0.05, (PI / 2, 0.0, 0.35), 18)
    box("stone", (0, 0.45, 0.35), (1.1, 0.7, 0.5), top=0.8)
    for i in range(6):
        t = i * PI / 3 + 0.2
        a, b = (1.3 * C(t), 1.75 + 1.3 * SN(t)), (1.95 * C(t + 0.3), 1.75 + 1.85 * SN(t + 0.3))
        if b[1] > 0.3:
            sheet("side_color", (a[0], 0.45, a[1]), (b[0], 0.55, b[1]), (1.3 * C(t + 0.5), 0.45, 1.75 + 1.3 * SN(t + 0.5)))
    for r, y in ((0.75, 0.4), (0.5, 0.35), (0.25, 0.3)):
        ring("cloud", (0, y + 0.1, 1.75), r, 0.07, (PI / 2, 0, 0), 14)
    ball("glow_blue", (0, 0.4, 1.75), 0.13, sub=1)
    for x, z, s in ((-1.2, 0.35, 0.36), (1.25, 0.32, 0.4), (0.9, 0.25, 0.3)):
        ball("cloud", (x, -0.15, z), (s * 1.3, s, s * 0.8))
    steps("stone", -0.1, 0.9, 3, 0.2, 0.13)
    spawn(-1.15, 0.6, "stone", "glow_blue")


@home
def tempestari_great_lamp():
    disc("stonedark", (0, 0.35, 0.06), 1.75, 0.12, 10)
    cone("gold", (0, 0.45, 0.35), 0.85, 0.5, 0.5, n=12)
    ball("gold", (0, 0.45, 1.1), (1.3, 0.95, 0.62))
    path("gold", [(-1.1, 0.45, 1.15), (-1.7, 0.45, 1.3), (-2.05, 0.45, 1.75)], 0.28, 0.12, n=8)
    path("gold", [(1.1, 0.45, 1.4), (1.65, 0.45, 1.6), (1.75, 0.45, 1.05), (1.15, 0.45, 0.8)], 0.08)
    ring("side_color", (0, 0.45, 1.15), 1.12, 0.07, n=14)
    cone("gold", (0, 0.45, 1.8), 0.6, 0.18, 0.4, n=10)
    ball("gold", (0, 0.45, 2.1), 0.17, sub=1)
    door(-0.52, 0.85, 1.5, "side_color", z=0.1, inside="glow_blue")
    for i, (x, z, r) in enumerate(((-2.1, 2.1, 0.2), (-2.0, 2.45, 0.3), (-1.7, 2.85, 0.4), (-1.15, 3.15, 0.45), (-0.55, 3.2, 0.36))):
        ball("cloud", (x, 0.45, z), (r * 1.2, r, r * 0.85))
    path("glow_blue", [(-1.4, 0.2, 2.85), (-1.2, 0.2, 2.55), (-1.35, 0.2, 2.45), (-1.1, 0.2, 2.1)], 0.05, 0.02, n=4)
    for x in (-0.5, 0, 0.5):
        shard("glow_blue", (x, -0.32 - (0.12 if not x else 0), 1.72), 0.07, 0.2)
    spawn(-1.35, 0.68, "stone", "glow_blue")


@home
def athenaeum_heads_office():
    disc("stone", (0, 0.35, 0.07), 1.45, 0.14, 8)
    z = 0.14
    for w, d, h, m, r in ((2.0, 1.6, 0.42, "wine", 0.05), (1.8, 1.5, 0.36, "navy", -0.08), (1.85, 1.45, 0.4, "leafdark", 0.1), (1.6, 1.35, 0.38, "brown", -0.05), (1.65, 1.3, 0.34, "wine", 0.06)):
        box(m, (0, 0.5, z + 0.03), (w, d, 0.06), rot=(0, 0, r))
        box("paper", (0.04, 0.5, z + h / 2), (w * 0.93, d * 0.93, h - 0.08), rot=(0, 0, r))
        box(m, (0, 0.5, z + h - 0.03), (w, d, 0.06), rot=(0, 0, r))
        box(m, (0, 0.5 + d / 2, z + h / 2), (w, 0.06, h), rot=(0, 0, r))
        z += h
    door(-0.36, 0.7, 1.45, "gold", z=0.1)
    box("wood", (0, 0.5, z + 0.35), (1.1, 1.0, 0.7))
    prism("side_color", (0, 0.5, z + 0.7), 1.45, 1.3, 0.6)
    ring("gold", (0, -0.02, z + 0.38), 0.2, 0.04, (PI / 2, 0, 0), 12)
    box("glow_amber", (0, 0.0, z + 0.38), (0.28, 0.03, 0.28), rot=(0, PI / 4, 0))
    ball("owl", (0.0, 0.0, z + 1.42), (0.13, 0.12, 0.18), sub=1)
    for s in (-1, 1):
        limb("dark", (1.2 * s, -0.5, 0.1), (1.2 * s, -0.5, 1.2), 0.04)
        box("glow_amber", (1.2 * s, -0.5, 1.35), (0.18, 0.18, 0.24))
    flag(-0.68, -0.4, 1.85, 0.3, 0.7)
    flag(0.68, -0.4, 1.85, 0.3, 0.7)
    spawn(-1.15, 0.52, "stone")


@home
def athenaeum_late_desk():
    disc("stone", (0, 0.35, 0.05), 1.65, 0.1, 9)
    for x in (-0.95, 0.95):
        for y in (0.0, 1.0):
            limb("bark", (x, y, 0), (x, y, 1.4), 0.09, 0.11)
    box("wood", (0, 0.5, 1.45), (2.3, 1.35, 0.14))
    box("wood", (0, 1.0, 0.9), (1.9, 0.08, 1.0))
    door(-0.05, 0.75, 1.25, "side_color", z=0.05)
    zz = 1.52
    for i, m in enumerate(("wine", "navy", "leafdark", "brown", "wine", "navy")):
        box(m, (0.65 + 0.05 * (i % 3 - 1), 0.55, zz + 0.08), (0.75, 0.55, 0.16), rot=(0, 0, 0.25 * (i % 3 - 1)))
        zz += 0.16
    sheet("paper", (-0.95, 0.15, 1.54), (-0.05, 0.1, 1.54), (0.0, 0.75, 1.6), (-0.9, 0.8, 1.6))
    path("dark", [(-0.8, 0.95, 1.5), (-0.9, 0.95, 2.3), (-0.55, 0.7, 2.75)], 0.045)
    cone("side_color", (-0.45, 0.62, 2.7), 0.36, 0.12, 0.3, rot=(0.4, 0.2, 0), n=9)
    ball("glow_amber", (-0.43, 0.55, 2.55), 0.13, sub=1)
    cone("dark", (0.05, 0.25, 1.62), 0.12, 0.09, 0.2, n=7)
    limb("white", (0.05, 0.25, 1.65), (0.3, 0.2, 2.3), 0.02, 0.07, n=4)
    for x, y, t in ((-1.35, -0.3, 0.3), (1.35, -0.45, -0.5), (1.1, -0.85, 1.0)):
        box("paper", (x, y, 0.12), (0.32, 0.42, 0.02), rot=(0, 0.05, t))
    spawn(-1.1, 0.5, "stone")


@home
def nullborn_missing_monument():
    disc("violet", (0, 0.35, 0.06), 1.75, 0.12, 9)
    box("dark", (0, 0.5, 0.3), (1.5, 1.2, 0.4), top=0.9)
    box("dark", (0, 0.55, 0.95), (0.95, 0.75, 0.9), top=0.92)
    box("violet", (0.15, 0.5, 1.75), (0.55, 0.6, 0.4), rot=(0.2, 0.3, 0.2))
    for x, y, z, r in ((-0.55, 0.4, 1.9, 0.24), (0.7, 0.6, 2.15, 0.2), (-0.25, 0.7, 2.45, 0.27), (0.4, 0.3, 2.7, 0.18), (-0.7, 0.6, 2.85, 0.13)):
        box("dark", (x, y, z), (r, r, r * 1.4), rot=(x * 2, y * 3, z))
    box("dark", (0.05, 0.55, 3.15), (0.75, 0.6, 0.4), rot=(0.05, -0.08, 0.1), top=0.2)
    ball("black", (0, 0.4, 2.2), 0.36)
    ring("glow_violet", (0, 0.4, 2.2), 0.55, 0.045, (0.9, 0.3, 0), 18)
    ring("glow_violet", (0, 0.4, 2.2), 0.8, 0.02, (0.9, 0.3, 0), 18)
    for s in (-1, 1):
        cone("dark", (1.3 * s, -0.25, 0.75), 0.24, 0.03, 1.4, rot=(0, -0.2 * s, 0), n=5)
        sheet("side_color", (1.12 * s, -0.5, 0.95), (1.4 * s, -0.5, 0.95), (1.45 * s, -0.55, 0.35), (1.15 * s, -0.55, 0.35))
    limb("glow_violet", (-0.5, -0.12, 0.52), (0.5, -0.12, 0.52), 0.025, n=4)
    spawn(-1.15, 0.65, "dark", "glow_violet")


@home
def nullborn_empty_playhouse():
    disc("violet", (0, 0.35, 0.05), 1.45, 0.1, 9)
    for x in (-0.8, 0.8):
        for y in (-0.15, 1.05):
            limb("dark", (x, y, 0), (x, y, 1.35), 0.06, n=4)
        limb("dark", (x, -0.15, 1.35), (x, 1.05, 1.35), 0.06, n=4)
        limb("dark", (x, -0.15, 0.08), (x, 1.05, 0.08), 0.06, n=4)
    for y in (-0.15, 1.05):
        limb("dark", (-0.8, y, 1.35), (0.8, y, 1.35), 0.06, n=4)
        limb("dark", (-0.95, y, 1.25), (0, y, 2.2), 0.06, n=4)
        limb("dark", (0.95, y, 1.25), (0, y, 2.2), 0.06, n=4)
    limb("dark", (0, -0.15, 2.2), (0, 1.05, 2.2), 0.06, n=4)
    box("black", (0, 0.45, 0.72), (1.35, 0.95, 1.2))
    prism("black", (0, 0.45, 1.36), 1.5, 1.0, 0.72)
    for x in (-0.22, 0.22):
        ball("glow_violet", (x, -0.06, 0.85), (0.07, 0.04, 0.1), sub=1)
    limb("dark", (1.25, 0.2, 0), (1.25, 0.2, 1.9), 0.05)
    limb("dark", (1.25, 0.2, 1.85), (1.25, -0.7, 1.85), 0.05)
    for y in (-0.6, -0.2):
        limb("steel", (1.25, y, 1.85), (1.25, y, 0.65), 0.012, n=3)
    box("side_color", (1.25, -0.4, 0.62), (0.26, 0.55, 0.05))
    ball("glow_violet", (-1.1, -0.45, 0.24), 0.18, sub=1)
    box("side_color", (0, -0.24, 1.62), (0.42, 0.04, 0.3))
    spawn(-0.95, 0.5, "dark", "glow_violet")


@home
def larderfolk_cook_house():
    disc("moss", (0, 0.35, 0.05), 1.75, 0.1, 11)
    cone("dark", (0, 0.5, 0.8), 0.95, 1.2, 1.0, n=12)
    ring("grey", (0, 0.5, 1.32), 1.2, 0.09, n=12)
    for i in range(3):
        t = i * 2 * PI / 3 + PI / 6
        limb("dark", (0.8 * C(t), 0.5 + 0.8 * SN(t), 0.4), (1.05 * C(t), 0.5 + 1.05 * SN(t), 0), 0.1)
    cone("woodlight", (0, 0.5, 1.75), 1.35, 0.65, 0.75, n=12)
    cone("woodlight", (0, 0.5, 2.3), 0.65, 0.1, 0.4, n=12)
    ball("wood", (0, 0.5, 2.6), 0.16, sub=1)
    door(-0.55, 0.72, 1.2, "wood", z=0.06)
    win(-0.62, -0.38, 0.95, 0.2, 0.24)
    win(0.62, -0.38, 0.95, 0.2, 0.24)
    path("stone", [(0.85, 0.9, 1.6), (0.9, 0.9, 2.5)], 0.17, n=6)
    cone("dark", (0.9, 0.9, 2.6), 0.24, 0.1, 0.15, n=6)
    limb("wood", (-1.35, 0.2, 0.05), (-0.95, 0.35, 2.5), 0.06)
    ball("wood", (-0.93, 0.36, 2.6), (0.2, 0.1, 0.26), sub=1)
    box("side_color", (0, -0.68, 1.5), (0.8, 0.05, 0.3), rot=(-0.3, 0, 0))
    for x, m in ((1.2, "orange"), (1.4, "leaf"), (1.3, "red")):
        ball(m, (x, -0.55 + 0.1 * (x - 1.2), 0.42), 0.12, sub=1)
    cone("wood", (1.3, -0.52, 0.2), 0.24, 0.3, 0.32, n=8)
    spawn(-1.25, 0.5, "stone")


@home
def larderfolk_hedge_den():
    disc("moss", (0, 0.35, 0.05), 1.75, 0.1, 11)
    for i in range(9):
        t = -PI / 2 + (i + 1) * 2 * PI / 10
        r = 0.55 + 0.08 * (i % 3)
        ball("leafdark" if i % 2 else "leaf", (1.05 * C(t), 0.5 + 0.95 * SN(t), 0.6), (r, r, r * 1.15), sub=1, rot=(0, 0, i))
    for x, y, z, r in ((-0.45, 0.4, 1.35, 0.65), (0.5, 0.5, 1.4, 0.68), (0, 0.85, 1.6, 0.7)):
        ball("leaf", (x, y, z), (r, r, r * 0.7), sub=1)
    door(-0.42, 0.66, 1.15, "bark", z=0.05, t=0.08)
    for x, y, z in ((-0.95, -0.35, 1.0), (0.9, -0.3, 1.15), (0.35, -0.12, 1.6), (-0.45, -0.18, 1.65), (1.25, 0.0, 0.7)):
        ball("red", (x, y, z), 0.08, sub=1)
    limb("wood", (0.95, -0.7, 0), (0.95, -0.7, 1.3), 0.05)
    limb("wood", (1.65, -0.7, 0), (1.65, -0.7, 1.25), 0.05)
    limb("wood", (0.85, -0.7, 1.2), (1.75, -0.7, 1.2), 0.035)
    for x in (1.1, 1.3, 1.5):
        ball("fur", (x, -0.72, 0.92), (0.08, 0.06, 0.2), sub=1)
        limb("cloth", (x, -0.7, 1.08), (x, -0.7, 1.2), 0.012, n=3)
    ball("bark", (-1.25, -0.6, 0.4), (0.36, 0.42, 0.42))
    limb("black", (-1.25, -0.98, 0.32), (-1.25, -1.02, 0.32), 0.2, n=9)
    box("side_color", (0, -0.62, 1.38), (0.62, 0.05, 0.26), rot=(0, 0.06, 0))
    ball("glow_amber", (0.5, -0.55, 0.95), 0.08, sub=1)
    spawn(-1.15, 0.48, "moss")


@home
def thistledown_starting_burrow():
    cone("moss", (0, 0.5, 0.35), 1.85, 1.2, 0.7, n=11)
    ball("leaf", (0, 0.55, 0.75), (1.25, 1.1, 0.65))
    limb("bark", (0, -0.35, 0.68), (0, -0.62, 0.66), 0.72, n=10)
    limb("black", (0, -0.6, 0.62), (0, -0.66, 0.62), 0.58, n=10)
    ring("wood", (0, -0.63, 0.65), 0.66, 0.08, (PI / 2, 0, 0), 12)
    for s in (-1, 1):
        limb("wood", (1.05 * s, -0.95, 0), (1.05 * s, -0.95, 2.35), 0.06)
        for x in (0.86, 1.24):
            limb("rabbit", (1.05 * s, -0.95, 2.3), (x * s, -0.95, 2.85), 0.07, 0.03, n=5)
    limb("wood", (-1.05, -0.95, 2.2), (1.05, -0.95, 2.2), 0.05)
    for i in range(6):
        x = -0.85 + i * 0.34
        sheet("side_color" if i % 2 else "white", (x - 0.15, -0.97, 2.18), (x + 0.15, -0.97, 2.18), (x, -0.97, 1.82))
    for x, y in ((1.35, 0.1), (-1.3, 0.3)):
        limb("bark", (x, y, 0.3), (x, y - 0.12, 0.65), 0.28, 0.26, n=8)
        ball("black", (x, y - 0.18, 0.55), (0.2, 0.06, 0.2), sub=1)
    limb("leafdark", (0.3, 0.6, 1.3), (0.35, 0.6, 1.8), 0.04)
    for a in range(3):
        t = a * 2 * PI / 3
        ball("leafdark", (0.35 + 0.13 * C(t), 0.6 + 0.13 * SN(t), 1.85), (0.13, 0.13, 0.05), sub=1)
    ball("glow_amber", (0.62, -0.75, 1.3), 0.09, sub=1)
    spawn(-1.5, 0.56, "bark")


@home
def thistledown_bone_burrow():
    cone("bark", (0, 0.45, 0.3), 1.7, 1.15, 0.6, n=10)
    ball("bone", (0, 0.35, 0.95), (0.95, 0.85, 0.8))
    box("bone", (0, -0.35, 0.55), (1.0, 0.55, 0.5), top=1.15)
    for s in (-1, 1):
        ball("black", (0.38 * s, -0.4, 1.05), (0.22, 0.12, 0.24), sub=1)
        ball("glow_red", (0.38 * s, -0.5, 1.03), 0.05, sub=1)
        path("bone", [(0.45 * s, 0.35, 1.55), (0.6 * s, 0.3, 2.2), (0.55 * s, 0.2, 2.9)], 0.22, 0.07, n=6)
        cone("bone", (0.13 * s, -0.62, 0.5), 0.09, 0.11, 0.5, n=4)
        limb("wood", (1.25 * s, -0.7, 0), (1.2 * s, -0.7, 1.35), 0.05)
        ball("bone", (1.2 * s, -0.72, 1.45), (0.14, 0.14, 0.16), sub=1)
    box("black", (0, -0.58, 0.2), (0.75, 0.2, 0.42))
    sheet("side_color", (-1.4, -0.75, 1.2), (-1.02, -0.75, 1.2), (-1.05, -0.77, 0.6), (-1.35, -0.77, 0.7))
    sheet("side_color", (1.4, -0.75, 1.2), (1.02, -0.75, 1.2), (1.05, -0.77, 0.6), (1.35, -0.77, 0.7))
    for x, y, t in ((0.95, -1.05, 0.5), (-0.9, -1.15, -0.6), (1.45, -0.2, 1.1)):
        limb("bone", (x - 0.17 * C(t), y - 0.17 * SN(t), 0.07), (x + 0.17 * C(t), y + 0.17 * SN(t), 0.07), 0.04)
    spawn(-1.35, 0.46, "bark", "glow_red")


@home
def kilnborn_first_kiln():
    disc("claydark", (0, 0.4, 0.07), 1.75, 0.14, 11)
    cone("clay", (0, 0.5, 0.75), 1.3, 1.2, 1.3, n=12)
    ball("clay", (0, 0.5, 1.35), (1.2, 1.2, 0.95))
    cone("claydark", (0, 0.5, 2.45), 0.5, 0.36, 0.7, n=9)
    ring("claylight", (0, 0.5, 2.78), 0.38, 0.07, n=9)
    flames(0, 0.5, 2.6, 0.7)
    for z in (0.45, 1.3):
        ring("claydark", (0, 0.5, z), 1.29, 0.06, n=12)
    door(-0.72, 0.9, 1.5, "claylight", z=0.08, t=0.13, inside="glow_red")
    for s in (-1, 1):
        ball("claylight", (0.42 * s, -0.52, 1.8), (0.09, 0.05, 0.12), sub=1)
        path("clay", [(1.2 * s, 0.1, 1.4), (1.5 * s, -0.35, 1.1), (1.15 * s, -0.8, 0.75), (0.8 * s, -0.95, 0.7)], 0.17, 0.13)
    for x, y, k in ((1.45, -0.2, 1.0), (-1.5, -0.1, 0.8)):
        ball("claylight", (x, y, 0.35 * k), (0.24 * k, 0.24 * k, 0.3 * k), sub=1)
        cone("claylight", (x, y, 0.68 * k), 0.12 * k, 0.17 * k, 0.12, n=8)
    box("side_color", (0, -0.62, 1.95), (0.7, 0.06, 0.26), rot=(0.35, 0, 0))
    spawn(-1.5, 0.58, "claydark", "glow_red")


@home
def kilnborn_mending_shed():
    disc("claydark", (0, 0.35, 0.06), 1.6, 0.12, 9)
    cone("clay", (0, 0.5, 0.55), 0.7, 1.2, 0.9, n=10)
    cone("clay", (0, 0.5, 1.45), 1.2, 0.75, 0.95, n=10)
    cone("claydark", (0, 0.5, 2.05), 0.7, 0.62, 0.3, n=10)
    ring("clay", (0, 0.5, 2.25), 0.75, 0.1, n=10)
    for pts in ([(-0.95, -0.2, 0.9), (-0.75, -0.42, 1.25), (-0.85, -0.2, 1.6), (-0.5, -0.32, 1.9)], [(0.95, -0.25, 0.75), (0.7, -0.5, 1.1), (0.95, -0.18, 1.3), (0.6, -0.35, 1.75)], [(0.7, -0.5, 1.1), (0.5, -0.6, 1.4)]):
        path("gold", pts, 0.045, n=5)
    door(-0.55, 0.72, 1.4, "gold", z=0.08, t=0.07)
    ball("glow_amber", (0, 0.5, 2.3), (0.45, 0.45, 0.15), sub=1)
    box("wood", (1.3, -0.45, 0.42), (0.65, 0.45, 0.08))
    for x in (1.05, 1.55):
        limb("wood", (x, -0.45, 0), (x, -0.45, 0.4), 0.05)
    box("clay", (1.25, -0.48, 0.58), (0.26, 0.2, 0.22), rot=(0, 0, 0.3))
    cone("gold", (1.5, -0.4, 0.54), 0.08, 0.1, 0.14, n=7)
    limb("wood", (-1.25, -0.35, 0), (-1.25, -0.35, 2.3), 0.05)
    flag(-1.25, -0.42, 2.2, 0.42, 0.75)
    for x, y in ((-1.1, -0.8), (-1.35, -0.65)):
        box("claylight", (x, y, 0.16), (0.22, 0.07, 0.18), rot=(0.3, 0.6, x))
    spawn(-1.25, 0.54, "claydark")


@home
def lingering_lonely_lighthouse():
    cone("stonedark", (0, 0.4, 0.2), 1.55, 1.15, 0.4, n=8)
    cone("stonelight", (0, 0.45, 1.5), 0.78, 0.48, 2.3, n=9)
    for z, r in ((1.0, 0.71), (1.8, 0.62)):
        cone("wine", (0, 0.45, z), r, r - 0.04, 0.34, n=9)
    disc("dark", (0, 0.45, 2.7), 0.72, 0.1, 9)
    for x, y, t in circle(6, 0.42):
        limb("dark", (x, 0.45 + y, 2.75), (x, 0.45 + y, 3.3), 0.03, n=4)
    ball("spirit", (0, 0.45, 3.0), 0.34)
    ball("glow_green", (0, 0.45, 3.0), 0.16, sub=1)
    cone("dark", (0, 0.45, 3.5), 0.62, 0.05, 0.45, n=9)
    for s in (-1, 1):
        sheet("spirit", (0.15 * s, 0.3, 3.0), (1.7 * s, -0.5, 3.35), (1.7 * s, -0.5, 2.75))
    door(-0.32, 0.72, 1.45, "wood", z=0.3)
    steps("stonedark", -0.55, 0.9, 3, 0.2, 0.12)
    flag(0, -0.3, 2.35, 0.36, 0.45)
    path("bark", [(-1.3, 0.3, 0.1), (-1.25, 0.3, 0.9), (-1.5, 0.25, 1.4)], 0.07, 0.02)
    path("bark", [(-1.25, 0.3, 0.9), (-1.0, 0.2, 1.3)], 0.05, 0.02)
    for x, y in ((1.25, -0.4), (1.45, 0.2)):
        ball("stonedark", (x, y, 0.18), 0.27, sub=1)
    spawn(-1.5, 0.56, "stone", "glow_green")


@home
def lingering_junk_attic():
    disc("bark", (0, 0.35, 0.05), 1.6, 0.1, 9)
    box("bark", (0, 0.5, 0.75), (1.5, 1.3, 1.35), rot=(0, -0.05, 0))
    box("wood", (0.12, 0.48, 1.85), (1.9, 1.5, 0.95), rot=(0.03, 0.1, 0.06))
    prism("dark", (0.22, 0.48, 2.3), 2.2, 1.7, 0.95)
    door(-0.22, 0.75, 1.35, "wood", z=0.05, inside="glow_green")
    box("wood", (-0.55, -0.38, 0.7), (0.5, 0.06, 1.2), rot=(0, 0.1, 0.9))
    win(-0.35, -0.32, 1.85, 0.34, 0.38, "glow_green", "wood")
    win(0.55, -0.27, 1.8, 0.3, 0.34, "black", "wood")
    box("wood", (0.55, -0.32, 1.8), (0.5, 0.04, 0.1), rot=(0, 0.5, 0))
    for m, at, sz, r in (("brown", (1.25, 0.3, 2.65), (0.42, 0.35, 0.3), (0.4, 0.3, 0)), ("steel", (-1.05, 0.1, 2.5), (0.3, 0.05, 0.3), (0, 0.6, 0.4)), ("wood", (-1.2, -0.3, 1.5), (0.36, 0.36, 0.06), (0.5, 0.4, 0))):
        box(m, at, sz, r)
    for a in (-0.13, 0.13):
        limb("wood", (-1.2 + a, -0.3, 1.5), (-1.1 + a, -0.15, 1.15), 0.025, n=4)
    ring("spirit", (0.1, 0.4, 2.4), 1.45, 0.03, (0.25, 0.15, 0), 20)
    ball("dark", (1.35, -0.25, 1.45), (0.18, 0.18, 0.16), sub=1)
    limb("dark", (1.5, -0.25, 1.5), (1.7, -0.28, 1.65), 0.04)
    box("stonedark", (0.75, 0.85, 3.05), (0.3, 0.3, 0.8), rot=(0, 0.15, 0))
    box("side_color", (0.1, -0.42, 2.5), (0.6, 0.05, 0.26), rot=(0, 0.12, 0))
    spawn(-1.1, 0.6, "bark", "glow_green")


@home
def somnari_moon_swing():
    disc("violet", (0, 0.35, 0.06), 1.65, 0.12, 11)
    for x, y, s in ((-1.0, 0.7, 0.45), (1.05, 0.65, 0.5), (0.1, 1.05, 0.5), (-1.3, 0.1, 0.3), (1.35, 0.05, 0.3)):
        ball("cloud", (x, y, 0.3), (s * 1.3, s, s * 0.75))
    for i in range(9):
        a0, a1 = 0.6 + i * 0.42, 0.6 + (i + 1) * 0.42
        w = lambda q: 0.05 + 0.26 * SN(min(max((q - 0.6) / 3.78, 0), 1) * PI)
        limb("bone", (1.2 * SN(a0) * -1, 0.5, 2.0 + 1.2 * C(a0)), (1.2 * SN(a1) * -1, 0.5, 2.0 + 1.2 * C(a1)), w(a0), w(a1), n=7)
    for x in (-0.35, 0.35):
        limb("silk", (x, 0.45, 2.95 if x < 0 else 2.6), (x, 0.4, 1.35), 0.015, n=4)
    limb("silk", (-0.45, 0.45, 2.95), (0.45, 0.45, 2.55), 0.02, n=4)
    ball("side_color", (0, 0.4, 1.25), (0.5, 0.32, 0.2))
    ball("white", (-0.25, 0.38, 1.42), (0.2, 0.2, 0.1), sub=1)
    for x, y, z in ((0.95, 0.3, 3.0), (1.35, 0.4, 2.2), (-0.1, 0.4, 3.5), (0.75, 0.3, 1.9)):
        shard("glow_violet", (x, y, z), 0.09, 0.3)
        box("glow_violet", (x, y, z - 0.03), (0.26, 0.03, 0.05))
    flag(-1.35, -0.2, 1.6, 0.34, 0.8, pole=0.05)
    flag(1.35, -0.2, 1.6, 0.34, 0.8, pole=0.05)
    spawn(-1.05, 0.6, "violet", "glow_violet")


@home
def somnari_four_poster():
    disc("violet", (0, 0.35, 0.05), 1.75, 0.1, 10)
    for x in (-1.1, 1.1):
        for y in (-0.3, 1.35):
            limb("wood", (x, y, 0), (x, y, 2.9), 0.1, 0.08)
            ball("wood", (x, y, 2.95), 0.14, sub=1)
    box("wood", (0, 0.52, 1.35), (2.2, 1.7, 0.2))
    box("cloth", (0, 0.52, 1.6), (2.05, 1.55, 0.32))
    box("side_color", (0, 0.3, 1.78), (2.12, 1.15, 0.12))
    ball("white", (0, 1.1, 1.88), (0.65, 0.26, 0.17), sub=1)
    box("wood", (0, 1.38, 1.9), (2.2, 0.12, 1.2))
    box("purple", (0, 0.52, 2.85), (2.4, 1.85, 0.12))
    for s in (-1, 1):
        path("purple", [(1.02 * s, -0.32, 2.8), (0.85 * s, -0.34, 2.3), (1.05 * s, -0.32, 1.9)], 0.13, 0.08)
    sheet("black", (-1.05, -0.2, 0.08), (1.05, -0.2, 0.08), (1.05, -0.2, 1.28), (-1.05, -0.2, 1.28))
    for x, z, r in ((-0.3, 0.72, 0.1), (0.3, 0.72, 0.1), (0.7, 0.5, 0.05), (0.85, 0.5, 0.05)):
        ball("glow_violet", (x, -0.25, z), (r, 0.03, r * 0.7), sub=1)
    for x in (-0.65, 0.6):
        path("violet", [(x, -0.1, 0.12), (x * 0.95, -0.55, 0.2), (x * 0.9, -0.8, 0.12)], 0.1, 0.05)
    box("wood", (-1.5, 0.9, 0.45), (0.45, 0.45, 0.75))
    cone("glow_amber", (-1.5, 0.9, 1.0), 0.17, 0.1, 0.24, n=7)
    spawn(-1.35, 0.56, "violet", "glow_violet")


@home
def greyfall_speaking_stone():
    disc("dark", (0, 0.35, 0.05), 1.6, 0.1, 8)
    rnd = random.Random(4)
    for ix in range(-2, 3):
        for iz in range(7):
            if abs(ix) == 2 and iz > 4 or abs(ix) < 1 and iz < 4:
                continue
            d = rnd.uniform(0.75, 1.15)
            box("nano" if (ix + iz) % 2 else "grey", (ix * 0.37, 0.55 + (1 - d) / 2, 0.28 + iz * 0.37), (0.35, d, 0.35))
    box("black", (0, 0.55, 0.85), (0.4, 0.8, 1.4))
    for s in (-1, 1):
        box("glow_blue", (0.37 * s, -0.04, 1.77), (0.24, 0.06, 0.1))
        box("nano", (0.27 * s, -0.12, 0.8), (0.16, 0.2, 1.45))
    box("glow_blue", (0, 0.2, 1.56), (0.36, 0.05, 0.05))
    box("side_color", (0, 0.02, 2.13), (1.1, 0.06, 0.2))
    for _ in range(16):
        s = rnd.uniform(0.06, 0.16)
        box("nano" if s < 0.11 else "glow_blue", (rnd.uniform(-1.1, 1.1), rnd.uniform(0.0, 0.9), rnd.uniform(2.75, 3.5)), (s, s, s))
    for x, y, s in ((-1.25, -0.3, 0.3), (1.2, -0.45, 0.24), (1.35, 0.1, 0.36), (-1.0, -0.65, 0.18)):
        box("nano", (x, y, s / 2 + 0.05), (s, s, s), rot=(0, 0, x))
    spawn(-0.95, 0.56, "dark", "glow_blue")


@home
def greyfall_split_cube():
    disc("dark", (0, 0.35, 0.05), 1.65, 0.1, 8)
    for s, m, t in ((-1, "nano", 0.06), (1, "grey", -0.2)):
        x = -0.85 if s < 0 else 1.0
        box(m, (x, 0.55, 1.15 + (0.1 if s > 0 else 0)), (0.85, 1.7, 1.95), rot=(0, t, 0))
        for i in range(5):
            box("glow_red" if s > 0 else "glow_blue", (x - s * 0.44, -0.1 + i * 0.32, 0.5 + 0.32 * ((i * 2) % 5)), (0.06, 0.18, 0.18), rot=(0, t, 0))
        for i in range(4):
            box(m, (x - s * (0.5 + 0.06 * (i % 2)), 0.2 + i * 0.33, 0.45 + i * 0.42), (0.22, 0.22, 0.22), rot=(0, t, 0))
    box("black", (0.05, 1.0, 1.0), (0.85, 0.5, 1.75))
    box("glow_red", (0.05, 0.72, 1.1), (0.08, 0.05, 1.5))
    box("side_color", (-0.85, -0.32, 1.35), (0.5, 0.06, 0.7), rot=(0, 0.06, 0))
    rnd = random.Random(9)
    for _ in range(12):
        k = rnd.uniform(0.07, 0.17)
        box("grey", (1.0 + rnd.uniform(-0.3, 0.7), rnd.uniform(0, 1.1), 2.35 + rnd.uniform(0, 0.8)), (k, k, k), rot=(rnd.random(), rnd.random(), 0))
    spawn(-1.0, 0.56, "dark", "glow_red")


@home
def gambit_black_square():
    for i in range(4):
        for j in range(3):
            box("black" if (i + j) % 2 else "bone", (-0.96 + i * 0.64, -0.1 + j * 0.64, 0.12), (0.63, 0.63, 0.22))
    box("wood", (0, 0.54, 0.05), (2.8, 2.15, 0.1))
    cone("black", (0, 0.75, 0.5), 0.85, 0.7, 0.55, n=10)
    cone("dark", (0, 0.75, 1.5), 0.62, 0.42, 1.6, n=10)
    ring("gold", (0, 0.75, 0.78), 0.7, 0.06, n=12)
    ring("gold", (0, 0.75, 2.25), 0.48, 0.07, n=12)
    cone("black", (0, 0.75, 2.55), 0.42, 0.68, 0.6, n=10)
    for x, y, t in circle(8, 0.62):
        cone("black", (x, 0.75 + y, 3.0), 0.13, 0.02, 0.4, n=5)
    ball("glow_red", (0, 0.75, 3.05), 0.2, sub=1)
    door(0.1, 0.72, 1.6, "gold", z=0.2)
    for s in (-1, 1):
        ball("black", (1.0 * s, -0.1, 0.95), 0.17, sub=1)
        cone("black", (1.0 * s, -0.1, 0.55), 0.24, 0.1, 0.65, n=8)
        flag(0.62 * s, 0.22, 2.0, 0.3, 0.95)
    spawn(-0.95, 0.56, "black", "glow_red")


@home
def gambit_wrong_box():
    box("wood", (0, 0.45, 0.06), (2.5, 1.9, 0.12))
    for x in (-1.1, 1.1):
        box("red", (x, 0.45, 0.65), (0.14, 1.6, 1.1))
    box("red", (0, 1.2, 0.65), (2.3, 0.14, 1.1))
    for s in (-1, 1):
        box("red", (0.78 * s, -0.33, 0.65), (0.72, 0.14, 1.1))
        for z in (0.35, 0.95):
            box("gold", (0.78 * s, -0.42, z), (0.6, 0.04, 0.1))
    box("red", (0, 1.65, 1.55), (2.35, 0.14, 1.5), rot=(-0.55, 0, 0))
    box("side_color", (0, 1.54, 1.52), (1.7, 0.05, 1.0), rot=(-0.55, 0, 0))
    cone("orange", (-0.55, 0.65, 1.15), 0.3, 0.18, 1.7, n=8)
    ball("orange", (-0.55, 0.65, 2.1), 0.26, sub=1)
    for s in (-1, 1):
        limb("teal", (-0.55, 0.65, 2.25), (-0.55 + 0.4 * s, 0.6, 2.5), 0.09, 0.04)
        ball("gold", (-0.55 + 0.42 * s, 0.6, 2.5), 0.07, sub=1)
    box("bone", (0.45, 0.5, 1.15), (0.55, 0.55, 0.55), rot=(0.3, 0.4, 0.3))
    for d in (-0.12, 0.12):
        ball("black", (0.45 + d, 0.2, 1.1 + d), 0.05, sub=1)
    disc("teal", (0.75, 0.9, 1.35), 0.32, 0.14, 10)
    disc("wine", (0.72, 0.92, 1.5), 0.32, 0.14, 10)
    sheet("black", (-0.42, 0.9, 0.12), (0.42, 0.9, 0.12), (0.42, 0.9, 1.1), (-0.42, 0.9, 1.1))
    spawn(-1.05, 0.54, "wood")


@home
def fablefolk_open_book():
    disc("moss", (0, 0.4, 0.05), 1.75, 0.1, 10)
    for s in (-1, 1):
        box("wine", (0.8 * s, 0.85, 1.35), (1.65, 0.12, 2.5), rot=(0, 0, -0.38 * s))
        box("paper", (0.78 * s, 0.68, 1.35), (1.5, 0.2, 2.3), rot=(0, 0, -0.38 * s))
        for i in range(5):
            if i > 2:
                box("dark", (1.05 * s, 0.68, 2.15 - i * 0.3), (0.65, 0.03, 0.05), rot=(0, 0, -0.38 * s))
            else:
                box("dark", (0.85 * s, 0.6, 2.15 - i * 0.3), (1.0, 0.03, 0.05), rot=(0, 0, -0.38 * s))
    limb("wine", (0, 1.05, 0.1), (0, 1.05, 2.6), 0.14)
    door(0.32, 0.85, 1.45, "gold", z=0.05)
    sheet("side_color", (-0.12, 0.42, 2.6), (0.12, 0.42, 2.6), (0.14, 0.3, 1.6), (0, 0.3, 1.7), (-0.14, 0.3, 1.6))
    cone("leafdark", (-1.45, 0.0, 0.8), 0.4, 0.02, 1.2, n=6)
    cone("leafdark", (-1.15, -0.35, 0.55), 0.28, 0.02, 0.8, n=6)
    box("stone", (1.35, 0.0, 0.55), (0.42, 0.42, 0.9))
    cone("wine", (1.35, 0.0, 1.25), 0.36, 0, 0.55, n=6)
    limb("wood", (1.3, 0.55, 0.1), (1.75, 0.5, 2.9), 0.04)
    cone("white", (1.78, 0.5, 3.0), 0.1, 0.02, 0.35, rot=(0, 0.16, 0), n=5)
    for x, z in ((-0.4, 2.9), (0.3, 3.1), (0.0, 3.35)):
        shard("glow_amber", (x, 0.5, z), 0.06, 0.22)
    spawn(-0.85, 0.56, "stone")


@home
def fablefolk_grandmothers_cottage():
    disc("moss", (0, 0.4, 0.05), 1.75, 0.1, 11)
    box("cloth", (0, 0.5, 0.7), (1.9, 1.5, 1.2))
    for x in (-0.95, 0.95):
        for y in (-0.25, 1.25):
            limb("bark", (x, y, 0), (x, y, 1.35), 0.08)
    prism("woodlight", (0, 0.55, 1.25), 2.7, 1.9, 1.35)
    prism("cloth", (0, -0.4, 1.28), 2.2, 0.1, 1.1)
    ring("bark", (0, -0.47, 1.68), 0.2, 0.04, (PI / 2, 0, 0), 10)
    limb("glow_amber", (0, -0.47, 1.68), (0, -0.42, 1.68), 0.18, n=10)
    door(-0.3, 0.72, 1.25, "bark", z=0.05)
    win(-0.65, -0.28, 0.75, 0.3, 0.32)
    win(0.65, -0.28, 0.75, 0.3, 0.32)
    for x in (-0.65, 0.65):
        box("wood", (x, -0.36, 0.52), (0.45, 0.14, 0.1))
        for d in (-0.13, 0, 0.13):
            ball("red", (x + d, -0.38, 0.62), 0.06, sub=1)
    box("stone", (0.8, 0.9, 2.1), (0.34, 0.34, 1.2))
    limb("bark", (-1.3, -0.55, 0), (-1.3, -0.55, 0.55), 0.24, n=9)
    limb("wood", (-1.3, -0.55, 0.5), (-1.05, -0.6, 1.15), 0.035)
    box("steel", (-1.27, -0.55, 0.62), (0.3, 0.05, 0.22), rot=(0, -0.35, 0))
    sheet("side_color", (0.98, -0.42, 1.3), (1.4, -0.42, 1.3), (1.45, -0.45, 0.35), (1.05, -0.45, 0.45))
    for x, y, h in ((-1.5, 0.7, 2.3), (1.55, 0.6, 1.9)):
        limb("bark", (x, y, 0), (x, y, 0.5), 0.09)
        cone("leafdark", (x, y, h / 2 + 0.2), 0.45, 0.02, h - 0.4, n=7)
    spawn(-1.1, 0.52, "stone")


@home
def monoliths_saddle_rib():
    cone("flesh", (0, 0.4, 0.15), 1.65, 1.35, 0.3, n=10)
    for i in range(4):
        y = -0.25 + i * 0.5
        for s in (-1, 1):
            path("bone", [(0.95 * s, y, 0.2), (1.2 * s, y, 1.0), (0.85 * s, y + 0.05, 1.9), (0.12 * s, y + 0.1, 2.35)], 0.12, 0.07, n=6)
    path("bone", [(0, -0.35, 2.3), (0, 0.4, 2.5), (0, 1.35, 2.3)], 0.15, n=6)
    ball("brown", (0, 0.45, 2.7), (0.42, 0.65, 0.16))
    ball("brown", (0, 0.95, 2.9), (0.36, 0.15, 0.28), sub=1)
    ball("brown", (0, -0.05, 2.85), (0.13, 0.12, 0.22), sub=1)
    for s in (-1, 1):
        sheet("side_color", (0.3 * s, 0.1, 2.68), (0.3 * s, 0.8, 2.68), (1.05 * s, 0.8, 1.75), (1.05 * s, 0.1, 1.75))
        path("fleshdark", [(1.0 * s, 0.9, 0.25), (1.45 * s, 0.5, 0.2), (1.7 * s, 0.0, 0.05)], 0.15, 0.05)
    ball("flesh", (0, 0.75, 0.9), (0.68, 0.6, 0.85))
    ball("glow_red", (0, 0.3, 0.95), (0.3, 0.15, 0.38), sub=1)
    box("stonedark", (1.05, 1.0, 1.0), (0.3, 0.3, 1.7), top=0.7)
    box("stonedark", (-1.05, 1.0, 0.8), (0.28, 0.28, 1.3), top=0.7)
    spawn(-1.05, 0.56, "fleshdark", "glow_red")


@home
def monoliths_egg_pouch():
    cone("flesh", (0, 0.4, 0.12), 1.6, 1.35, 0.24, n=10)
    ball("flesh", (0, 0.6, 0.95), (1.15, 1.0, 0.95))
    ball("fleshdark", (0, 0.75, 1.6), (0.95, 0.8, 0.6))
    ball("black", (0, -0.12, 0.75), (0.68, 0.35, 0.62))
    for i in range(9):
        t = i * 2 * PI / 9
        cone("bone", (0.72 * C(t), -0.35, 0.78 + 0.66 * SN(t)), 0.08, 0, 0.28, rot=(PI / 2, 0, 0), n=5)
    for x, z, k in ((-0.32, 0.45, 1), (0.3, 0.42, 1.1), (0.02, 0.62, 0.9)):
        ball("bone", (x, -0.3, z), (0.2 * k, 0.18 * k, 0.27 * k), sub=1)
    ball("glow_red", (0.02, -0.46, 0.66), 0.07, sub=1)
    for s in (-1, 1):
        path("fleshdark", [(0.9 * s, 0.5, 0.9), (1.45 * s, 0.25, 0.75), (1.55 * s, -0.25, 0.05)], 0.16, 0.06)
        box("stonedark", (0.75 * s, 1.0, 2.0), (0.28, 0.28, 1.0), rot=(0, 0.2 * s, 0), top=0.7)
        box("side_color", (0.76 * s, 0.84, 2.05), (0.16, 0.04, 0.6), rot=(0, 0.2 * s, 0))
    ball("glow_amber", (-0.55, -0.05, 1.7), 0.13, sub=1)
    ball("glow_amber", (0.6, 0.0, 1.6), 0.1, sub=1)
    path("bone", [(0, 1.1, 2.0), (0, 1.0, 2.6), (0, 0.6, 2.9)], 0.14, 0.03)
    spawn(-1.15, 0.6, "fleshdark", "glow_red")


@home
def signal_dead_station():
    disc("stonedark", (0, 0.35, 0.05), 1.65, 0.1, 9)
    box("cloth", (-0.2, 0.5, 0.8), (1.9, 1.4, 1.4))
    box("dark", (-0.2, 0.5, 1.55), (2.1, 1.6, 0.12))
    door(-0.24, 0.8, 1.45, "steel", z=0.06, x=0, inside="glow_blue")
    win(-0.85, -0.21, 1.0, 0.3, 0.34, "black")
    for x in (-0.95, -0.35):
        box("dark", (x, 0.3, 1.85), (0.5, 0.45, 0.42), rot=(0, 0, 0.15 * x))
        box("glow_blue", (x + 0.02, 0.06, 1.85), (0.36, 0.04, 0.28), rot=(0, 0, 0.15 * x))
    for i in range(3):
        t = i * 2 * PI / 3 + 0.5
        limb("steel", (1.05 + 0.4 * C(t), 0.65 + 0.4 * SN(t), 0), (1.05 + 0.08 * C(t), 0.65 + 0.08 * SN(t), 3.4), 0.045, 0.03, n=5)
    for z in (0.7, 1.4, 2.1, 2.8):
        r = 0.4 - 0.095 * z
        for i in range(3):
            t, u = i * 2 * PI / 3 + 0.5, (i + 1) * 2 * PI / 3 + 0.5
            limb("steel", (1.05 + r * C(t), 0.65 + r * SN(t), z), (1.05 + r * C(u), 0.65 + r * SN(u), z + 0.35), 0.02, n=4)
    ball("glow_red", (1.05, 0.65, 3.5), 0.1, sub=1)
    for r in (0.25, 0.42):
        ring("glow_blue", (1.05, 0.65, 3.3), r, 0.014, n=18)
    box("side_color", (0, -0.36, 1.72), (1.0, 0.05, 0.26))
    path("dark", [(0.9, 0.4, 0.15), (0.5, -0.5, 0.12), (0.62, -0.85, 0.12)], 0.03)
    spawn(-1.1, 0.56, "stone", "glow_blue")


@home
def signal_listening_dish():
    disc("stonedark", (0, 0.35, 0.05), 1.6, 0.1, 9)
    cone("grey", (0, 0.55, 0.8), 0.85, 0.6, 1.4, n=8)
    ring("dark", (0, 0.55, 1.5), 0.6, 0.07, n=8)
    limb("steel", (0, 0.55, 1.5), (0, 0.55, 1.95), 0.14)
    tilt = -0.75
    d = Vector((0, SN(tilt), C(tilt)))
    c = Vector((0, 0.45, 2.3))
    limb("side_color", c, c + d * 0.42, 0.25, 1.15, n=14)
    limb("dark", c + d * 0.41, c + d * 0.43, 1.05, 1.05, n=14)
    tip = c + d * 1.2
    for x, y, t in circle(3, 0.85, PI / 2):
        limb("steel", c + d * 0.42 + Vector((x, y * C(tilt), -y * SN(tilt) * -1)), tip, 0.025, n=4)
    ball("glow_blue", tip, 0.13, sub=1)
    for i, r in enumerate((0.3, 0.5)):
        ring("glow_blue", tip + d * (0.3 + 0.25 * i), r, 0.014, (-tilt, 0, 0), 18)
    door(-0.28, 0.72, 1.35, "steel", z=0.06)
    for x, y in ((-1.2, -0.1), (1.2, 0.0)):
        limb("dark", (x, y, 0), (x, y, 0.8), 0.04)
        cone("dark", (x, y - 0.12, 0.95), 0.05, 0.26, 0.32, rot=(PI / 2, 0, 0), n=9)
        path("dark", [(x, y, 0.2), (x * 0.7, 0.1, 0.12), (x * 0.5, 0.3, 0.3)], 0.025)
    spawn(-1.15, 0.54, "stone", "glow_blue")


@home
def afterimage_rewind_room():
    disc("stone", (0, 0.35, 0.05), 1.65, 0.1, 10)
    box("navy", (0, 0.55, 0.95), (1.9, 1.3, 1.7))
    box("steel", (0, 0.55, 1.85), (2.1, 1.5, 0.12))
    for x, r in ((-0.55, 0.55), (0.6, 0.42)):
        limb("dark", (x, 0.38, 2.45), (x, 0.52, 2.45), r, n=16)
        limb("steel", (x, 0.34, 2.45), (x, 0.38, 2.45), r, n=16)
        ring("steel", (x, 0.55, 2.45), r, 0.04, (PI / 2, 0, 0), 16)
        for i in range(3):
            t = i * 2 * PI / 3 + x
            ball("black", (x + r * 0.55 * C(t), 0.34, 2.45 + r * 0.55 * SN(t)), (r * 0.2, 0.03, r * 0.2), sub=1)
        ball("glow_blue", (x, 0.32, 2.45), 0.07, sub=1)
    path("black", [(-0.55, 0.4, 1.9), (0.0, 0.35, 1.98), (0.6, 0.4, 2.03)], 0.04, n=4)
    door(-0.14, 0.78, 1.5, "steel", z=0.06, inside="glow_blue")
    for dx, k in ((-0.95, 0.5), (0.95, 0.5)):
        sheet("glass", (dx - 0.32, -0.2, 0.1), (dx + 0.32, -0.2, 0.1), (dx + 0.32, -0.2, 1.2), (dx, -0.2, 1.5), (dx - 0.32, -0.2, 1.2))
    box("side_color", (0, -0.2, 1.72), (1.4, 0.05, 0.2))
    limb("cloth", (0.78, -0.12, 1.5), (0.78, -0.17, 1.5), 0.2, n=12)
    limb("dark", (0.78, -0.19, 1.5), (0.68, -0.19, 1.6), 0.018, n=4)
    ring("glow_blue", (0, -1.05, 0.16), 0.75, 0.012, n=24)
    spawn(-1.05, 0.54, "stone", "glow_blue")


@home
def afterimage_finished_house():
    disc("stone", (0, 0.35, 0.05), 1.65, 0.1, 10)
    box("cloth", (-0.5, 0.55, 0.85), (1.0, 1.4, 1.5))
    sheet("side_color", (-1.2, -0.3, 1.5), (0, -0.3, 2.5), (0, 1.4, 2.5), (-1.2, 1.4, 1.5))
    sheet("cloth", (-1.0, -0.14, 1.6), (0, -0.14, 1.6), (0, -0.14, 2.42))
    win(-0.72, -0.17, 1.0, 0.24, 0.36)
    for x in (0.55, 1.05):
        for y in (-0.15, 1.25):
            limb("glass", (x, y, 0.05), (x, y, 1.6), 0.05, n=4)
    box("glass", (0.52, 0.55, 0.85), (1.0, 1.4, 1.5))
    sheet("glass", (1.2, -0.3, 1.5), (0, -0.3, 2.5), (0, 1.4, 2.5), (1.2, 1.4, 1.5))
    for y in (-0.3, 0.55, 1.4):
        limb("glow_blue", (0, y, 2.5), (1.2, y, 1.5), 0.02, n=4)
    for z in (0.1, 1.55):
        limb("glow_blue", (0, -0.18, z), (1.05, -0.18, z), 0.018, n=4)
    door(-0.2, 0.78, 1.5, "wood", z=0.05)
    limb("wood", (1.45, -0.2, 0), (1.45, -0.2, 2.1), 0.045)
    limb("wood", (1.45, 1.1, 0), (1.45, 1.1, 2.1), 0.045)
    box("woodlight", (1.4, 0.45, 1.3), (0.4, 1.6, 0.06))
    limb("wood", (1.45, -0.2, 0.3), (1.45, 1.1, 1.2), 0.03)
    box("wood", (-1.25, -0.6, 0.25), (0.55, 0.32, 0.36))
    sheet("navy", (-1.5, -0.75, 0.46), (-1.0, -0.75, 0.46), (-1.0, -0.42, 0.48), (-1.5, -0.42, 0.48))
    spawn(-1.05, 0.54, "stone", "glow_blue")


@home
def registry_contract_archive():
    box("stonedark", (0, 0.4, 0.1), (2.8, 2.1, 0.2))
    box("stone", (0, 0.75, 1.1), (2.1, 1.2, 1.9))
    box("wine", (0, 0.45, 2.15), (2.6, 1.8, 0.22))
    prism("stonedark", (0, 0.45, 2.26), 2.6, 1.8, 0.65)
    for x in (-1.05, -0.62, 0.62, 1.05):
        cone("stonelight", (x, -0.25, 1.1), 0.13, 0.11, 1.85, n=8)
        box("gold", (x, -0.25, 2.0), (0.32, 0.32, 0.08))
    door(0.12, 0.8, 1.6, "gold", z=0.18, inside="glow_red")
    limb("wood", (-0.55, 0.45, 3.1), (0.55, 0.45, 3.1), 0.17, n=9)
    sheet("paper", (-0.45, 0.27, 3.1), (0.45, 0.27, 3.1), (0.45, -0.5, 2.3), (-0.45, -0.5, 2.3))
    sheet("paper", (-0.45, -0.5, 2.3), (0.45, -0.5, 2.3), (0.45, -0.52, 1.85), (-0.45, -0.52, 1.95))
    for z, y in ((2.8, -0.02), (2.62, -0.19), (2.44, -0.37)):
        box("dark", (0, y - 0.03, z), (0.62, 0.02, 0.03), rot=(-0.77, 0, 0))
    ball("red", (0.22, -0.56, 2.08), (0.13, 0.05, 0.13), sub=1)
    for s in (-1, 1):
        ball("gold", (0.6 * s, 0.45, 3.1), 0.2, sub=1)
        path("bone", [(1.1 * s, 0.4, 2.45), (1.45 * s, 0.35, 2.75), (1.4 * s, 0.3, 3.2)], 0.13, 0.02)
        cone("dark", (1.3 * s, -0.75, 0.4), 0.18, 0.24, 0.7, n=7)
        flames(1.3 * s, -0.75, 0.72, 0.5)
    box("side_color", (0, -0.55, 0.2), (0.85, 0.9, 0.03))
    spawn(-1.35, 0.56, "stone", "glow_red")


@home
def registry_open_door():
    disc("stonedark", (0, 0.35, 0.06), 1.6, 0.12, 9)
    box("wine", (0, 0.6, 1.15), (1.7, 1.1, 2.1))
    box("gold", (0, 0.6, 2.25), (1.95, 1.3, 0.14))
    cone("wine", (0, 0.6, 2.6), 1.15, 0.35, 0.6, rot=(0, 0, PI / 4), n=4)
    ball("gold", (0, 0.6, 3.0), 0.16, sub=1)
    door(0.0, 0.95, 1.8, "gold", z=0.1, t=0.1, inside="glow_amber")
    for s in (-1, 1):
        box("gold", (0.78 * s, -0.22, 0.95), (0.06, 0.55, 1.5), rot=(0, 0, 0.35 * s))
        cone("dark", (1.2 * s, -0.4, 0.28), 0.2, 0.26, 0.42, n=8)
        limb("bark", (1.2 * s, -0.4, 0.4), (1.2 * s, -0.4, 0.95), 0.05)
        ball("leafdark", (1.2 * s, -0.4, 1.25), (0.42, 0.42, 0.45), sub=1)
        for x, y, z in ((0.25, -0.3, 0.1), (-0.2, -0.33, -0.05), (0.02, -0.38, 0.22)):
            ball("red", (1.2 * s + x, -0.4 + y, 1.25 + z), 0.08, sub=1)
        path("bone", [(0.6 * s, 0.5, 2.3), (0.95 * s, 0.4, 2.65), (0.85 * s, 0.3, 3.05)], 0.11, 0.02)
    box("side_color", (0, -0.55, 0.13), (0.8, 1.2, 0.03))
    win(-0.62, 0.03, 1.55, 0.2, 0.4, "glow_red", "gold")
    win(0.62, 0.03, 1.55, 0.2, 0.4, "glow_red", "gold")
    spawn(-1.35, 0.56, "stone", "glow_red")


# --- Style 2: worn and grounded. Runs after every model is defined and before anything is built.
import colorsys, random

FIXED = {"side_color": "2f6a74", "white": "a39c8d", "gold": "94743a", "black": "141317", "dark": "26252b", "silk": "b5b0ae",
         "bee": "96702f", "beedark": "2b211a", "steel": "7d868e", "leaf": "56703f", "leafdark": "34503a", "pink": "85605f",
         "skin": "b58e72", "skindark": "8f6450", "water": "3d6474", "paper": "a3987d", "bone": "ac9f80", "ice": "93adb5"}
GLOW2 = {"glow_amber": "e8871c", "glow_violet": "7a3fd0", "glow_green": "6fae3c", "glow_blue": "3f9fc0", "glow_red": "d0350f", "flame": "d64a0c", "flameyellow": "f0900e", "glow_pink": "b0489a"}
def _mute(code):
    h, s, v = colorsys.rgb_to_hsv(*[int(code[i:i + 2], 16) / 255 for i in (0, 2, 4)])
    return "".join(f"{round(c * 255):02x}" for c in colorsys.hsv_to_rgb(h, s * 0.62, v * 0.74))
for k in COLORS:
    COLORS[k] = FIXED.get(k) or _mute(COLORS[k])
GLOW.update({k: v for k, v in GLOW2.items() if k in GLOW})
for k in GHOST:
    h, s, v = colorsys.rgb_to_hsv(*[int(GHOST[k][i:i + 2], 16) / 255 for i in (0, 2, 4)])
    GHOST[k] = "".join(f"{round(c * 255):02x}" for c in colorsys.hsv_to_rgb(h, *((s * 0.75, v * 0.5) if k.startswith(("slime", "dream")) else (min(1, s * 1.15), v * 0.68))))
METAL = {"steel", "gold", "rust"}
EDGED = METAL | {"side_color", "stone", "stonedark", "stonelight", "wood", "woodlight", "dark", "bone", "clay", "nano", "grey"}

_plain_mat = mat
def mat(name):
    new = name not in _mats
    m = _plain_mat(name)
    if new and name in GLOW:
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*[c * 0.35 for c in b.inputs["Base Color"].default_value[:3]], 1)
        b.inputs["Emission Strength"].default_value = 0.62
    if not new or name in GLOW or name in GHOST:
        return m
    nt = m.node_tree; N = nt.nodes; L = nt.links
    b = N["Principled BSDF"]; rgb = b.inputs["Base Color"].default_value[:3]
    b.inputs["Roughness"].default_value = 0.5 if name in METAL else 0.92
    b.inputs["Metallic"].default_value = 0.55 if name in METAL else 0
    def node(kind, **kw):
        n = N.new(kind)
        for k, v in kw.items():
            setattr(n, k, v)
        return n
    def mix(kind, fac, a, c):
        n = node("ShaderNodeMix", data_type="RGBA", blend_type=kind)
        for sock, val in ((n.inputs[0], fac), (n.inputs[6], a), (n.inputs[7], c)):
            if hasattr(val, "is_output"): L.new(val, sock)
            else: sock.default_value = val
        return n.outputs[2]
    def ramp(src, lo, hi, a=0.0, c=1.0):
        n = node("ShaderNodeMapRange", clamp=True)
        L.new(src, n.inputs[0])
        for i, v in enumerate((lo, hi, a, c), 1):
            n.inputs[i].default_value = v
        return n.outputs[0]
    co = node("ShaderNodeTexCoord").outputs["Object"]
    def noise(scale):
        n = node("ShaderNodeTexNoise"); L.new(co, n.inputs["Vector"])
        n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = 5
        return n.outputs[0]
    col = mix("MIX", ramp(noise(5), 0.42, 0.68, 0, 0.45), (*rgb, 1), (*[c * 0.55 for c in rgb], 1))
    at = node("ShaderNodeAttribute", attribute_name="face_shade").outputs["Color"]
    col = mix("MULTIPLY", 1.0, col, at)
    ao = node("ShaderNodeAmbientOcclusion", samples=8); ao.inputs["Distance"].default_value = 0.13
    col = mix("MIX", ramp(ao.outputs["AO"], 0.3, 0.95, 0.65, 0), col, (0.018, 0.015, 0.013, 1))
    if name in EDGED:
        bev = node("ShaderNodeBevel", samples=4); bev.inputs["Radius"].default_value = 0.022
        geo = node("ShaderNodeNewGeometry")
        dot = node("ShaderNodeVectorMath", operation="DOT_PRODUCT")
        L.new(bev.outputs[0], dot.inputs[0]); L.new(geo.outputs["Normal"], dot.inputs[1])
        edge = ramp(dot.outputs["Value"], 0.99, 0.9)
        worn = node("ShaderNodeMath", operation="MULTIPLY"); L.new(edge, worn.inputs[0]); L.new(ramp(noise(9), 0.45, 0.6, 0, 0.6), worn.inputs[1])
        col = mix("MIX", worn.outputs[0], col, (*[min(1, c * 1.7 + 0.06) for c in rgb], 1))
    L.new(col, b.inputs["Base Color"])
    return m

def eyes(m, x, y, z, r):
    ball(m, (x, y, z), (r * 0.78, r * 0.78, r * 0.5), rot=(0, 0.2, 0), sub=1, mir=True)

# Smaller heads. Each body type: (height of the neck, how much of the head to keep).
NECKS = {"human": (1.45, .86), "small": (.92, .76), "beaver": (1.0, .82), "dwarf": (1.05, .88), "bird": (1.04, .84),
         "bat": (1.3, .84), "centaur": (1.78, .88), "bee": (1.1, .84), "owl": (1.02, .82), "djinn": (1.6, .85)}
_depth, _necks = 0, []
def _watch(fn, neck, keep):
    def run(*a, **k):
        global _depth
        z = k.get("z", 0) if fn.__name__ in ("beaver", "bird", "bee") else 0
        if not _depth:
            _necks.append((neck + z, keep))
        _depth += 1
        try: return fn(*a, **k)
        finally: _depth -= 1
    return run
for _n, _v in NECKS.items():
    globals()[_n] = _watch(globals()[_n], *_v)

_plain_join = bpy.ops.object.join
def restyle(name, objs):
    """Called before the parts are joined."""
    bpy.context.view_layer.update()
    if len(_necks) == 1 and not name.startswith("afterimage"):
        z0, k = _necks[0]
        z0 = {"snaggletooths_boss_grizzik": 1.64}.get(name, z0)
        info = {}
        for o in objs:
            pts = [o.matrix_world @ v.co for v in o.data.vertices]
            info[o] = pts, [min(p[i] for p in pts) for i in range(3)], [max(p[i] for p in pts) for i in range(3)]
        mid = lambda o, i: (info[o][1][i] + info[o][2][i]) / 2
        head = {o for o in objs if mid(o, 2) > z0 and abs(mid(o, 0)) < 0.36 and abs(mid(o, 1)) < 0.5}
        grown = name not in ("sylvaren_caelith_last_arrow", "ratline_big_tony")  # Held things touch their heads.
        while grown:  # Ears, horn tips and feathers follow the part of the head they touch.
            more = {o for o in objs if o not in head and info[o][1][2] > z0 + 0.1 and abs(mid(o, 0)) < 0.8
                    and any(all(info[o][1][i] < info[h][2][i] and info[o][2][i] > info[h][1][i] for i in range(3)) for h in head)}
            head |= more
            grown = bool(more)
        for o, (pts, _, _) in info.items():
            if o in head:
                inv = o.matrix_world.inverted()
                for v, p in zip(o.data.vertices, pts):
                    v.co = inv @ Vector((p.x * k, p.y * k, z0 + (p.z - z0) * k))
        for o in objs:
            o.data.transform(o.matrix_world); o.matrix_world.identity()
            o.location = o.rotation_euler = (0, 0, 0); o.scale = (1, 1, 1)
            for v in o.data.vertices:
                v.co.x *= 0.92; v.co.y *= 0.92
    rnd = random.Random(name)
    for o in objs:
        a = o.data.color_attributes.new("face_shade", "FLOAT_COLOR", "CORNER")
        for p in o.data.polygons:
            s = rnd.uniform(0.8, 1.08)
            for i in p.loop_indices:
                a.data[i].color = (s, s, s, 1)
    _necks.clear()

# --- Build
RENDERS = HERE / "renders"
OUT = HERE / "out"

def build(name):
    fn, height = MODELS[name]
    before = set(bpy.data.objects)
    fn()
    objs = [o for o in bpy.data.objects if o not in before]
    restyle(name, objs)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    o.name = o.data.name = name
    for p in o.data.polygons:
        p.use_smooth = False
    for v in o.data.vertices:
        v.co.z = max(v.co.z, 0)
    zs = [v.co.z for v in o.data.vertices]
    k = height / (max(zs) - min(zs)) if height else 1.0
    print(f'SIZE {name} {max(v.co.x for v in o.data.vertices) - min(v.co.x for v in o.data.vertices):.2f} {max(v.co.y for v in o.data.vertices) - min(v.co.y for v in o.data.vertices):.2f} {(max(zs) - min(zs)) * k:.2f}')
    for v in o.data.vertices:
        v.co = (v.co.x * k, v.co.y * k, (v.co.z - min(zs)) * k)
    o.data.calc_loop_triangles()
    print(f"MODEL {name} tris={len(o.data.loop_triangles)}")
    return o

def look_at(o, target):
    o.rotation_euler = (Vector(target) - o.location).to_track_quat("-Z", "Y").to_euler()

def stage():
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 32
    sc.cycles.use_denoising = True
    sc.render.film_transparent = True
    sc.render.resolution_x = sc.render.resolution_y = 560
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    sc.world = bpy.data.worlds.new("World")
    sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.5, 0.58, 0.68, 1)
    bg.inputs[1].default_value = 0.65
    for nm, pos, power, col in (("Key", (-6, -5, 7), 4.0, (1, 0.93, 0.84)), ("Rim", (6, 5, 4), 3.0, (0.66, 0.78, 1))):
        bpy.ops.object.light_add(type="SUN", location=pos)
        sun = bpy.context.object
        sun.name = nm
        sun.data.energy, sun.data.color, sun.data.angle = power, col, 0.1
        look_at(sun, (0, 0, 0))
    bpy.ops.object.camera_add()
    cam = bpy.context.object
    cam.data.type = "ORTHO"
    sc.camera = cam
    return cam

def frame(cam, pts):
    mid = Vector([(min(p[i] for p in pts) + max(p[i] for p in pts)) / 2 for i in range(3)])
    cam.location = mid + Vector((-0.5, -1, 0.42)).normalized() * 30
    look_at(cam, mid)
    bpy.context.view_layer.update()
    inv = cam.matrix_world.inverted()
    q = [inv @ p for p in pts]
    xs, ys = [p.x for p in q], [p.y for p in q]
    cam.location += cam.matrix_world.to_3x3() @ Vector(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, 0))
    cam.data.ortho_scale = max(max(xs) - min(xs), max(ys) - min(ys)) * 1.06

def main():
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(MODELS)
    factions = {}
    for n in MODELS:
        factions.setdefault(n.split("_")[0], []).append(n)
    OUT.mkdir(parents=True, exist_ok=True)
    for faction, names in factions.items():
        if faction not in wanted and not set(names) & set(wanted):
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        _mats.clear()
        cam = stage()
        done, x = [], 0.0
        for n in names:
            o = build(n)
            for d in done:
                d.hide_render = True
            frame(cam, [v.co.copy() for v in o.data.vertices])
            bpy.context.scene.render.filepath = str(RENDERS / f"{n}.png")
            if n in wanted or faction in wanted or "--" not in sys.argv:
                bpy.ops.render.render(write_still=True)
            done.append(o)
        for o in done:
            w = [v.co.x for v in o.data.vertices]
            o.location.x = x - min(w)
            x += max(w) - min(w) + 0.6
            o.hide_render = False
            col = bpy.data.collections.new(o.name)
            bpy.context.scene.collection.children.link(col)
            for c in list(o.users_collection):
                c.objects.unlink(o)
            col.objects.link(o)
        bpy.context.view_layer.update()
        frame(cam, [o.matrix_world @ v.co for o in done for v in o.data.vertices])
        bpy.context.scene.render.filepath = "//"
        bpy.ops.wm.save_as_mainfile(filepath=str(OUT / f"{faction}.blend"), compress=True)


if __name__ == "__main__":  # rosters.py imports this file for its shapes and materials.
    main()
