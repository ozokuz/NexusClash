"""Glades: hidden places, what lives in them and what is left behind. Run through ../render.sh.

Everything here is built at its true size. Scenes are dimmer than the other sections' and carry their own lamps:
light() places one, and the build() below adds them after the parts are joined.
"""

import math
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import bpy
import kit
from kit import *
from mathutils import Matrix, Vector, noise

for k, v in {"soil": "3a3028", "mud": "2e2721", "grass": "46523a", "grassdark": "333f31", "pine": "2d4137", "pinedark": "1e2d2a",
             "ash": "4d4a47", "char": "211e1d", "snow": "8d999e", "bluice": "5f8794", "rock": "565a5f", "rockdark": "3b3f45",
             "hide": "5b4f45", "hidedark": "38312d", "pale": "8f8a7c", "canvas": "8c8064", "brass": "80673a", "web": "8f9196",
             "cloud": "4a4f5a", "clouddark": "30343d", "cloudlight": "747b86", "egg": "a99f86", "coat": "4a3a34", "rust": "6b4532"}.items():
    colour(k, v)
kit.GLOW.update({"star": "ffb04a", "eggglow": "e0a24a"})
kit.GHOST.update({"mist": "8fa6ad", "smoke": "77777c", "shaft": "e0a860", "shaftgreen": "7fb070", "spirit": "7fbf9a"})
ALPHA = {"mist": 0.13, "smoke": 0.3, "shaft": 0.09, "shaftgreen": 0.1, "spirit": 0.5}
STRONG = {"star": 2.6}

LIGHTS, DEPTH, R = [], 1.0, random.Random(4)
_build = kit.build


def light(loc, code, watts, size=0.25):
    LIGHTS.append([Vector(loc), code, watts, size])


def build(name):
    """The kit's build, then this file's lamps, and the evening light of the scenes."""
    LIGHTS.clear()
    R.seed(name)
    o = _build(name)
    dark = name in kit.SCENES
    puffs = {i for i, m in enumerate(o.data.materials) if m.name in ALPHA}
    for p in o.data.polygons:
        p.use_smooth = p.material_index in puffs
    for m in bpy.data.materials:
        n = m.node_tree.nodes.get("Principled BSDF") if m.use_nodes else None
        if n and m.name in ALPHA:
            nt = m.node_tree                              # Soft puffs: they fade out towards their edges.
            face, turn, soft, thin = (nt.nodes.new(k) for k in ("ShaderNodeLayerWeight", "ShaderNodeMath", "ShaderNodeMath", "ShaderNodeMath"))
            turn.operation, soft.operation, thin.operation = "SUBTRACT", "POWER", "MULTIPLY"
            turn.inputs[0].default_value, soft.inputs[1].default_value, thin.inputs[1].default_value = 1, 1.8, ALPHA[m.name] * 1.7
            nt.links.new(face.outputs["Facing"], turn.inputs[1])
            for a, b in ((turn, soft), (soft, thin)):
                nt.links.new(a.outputs[0], b.inputs[0])
            nt.links.new(thin.outputs[0], n.inputs["Alpha"])
            n.inputs["Emission Strength"].default_value = 0.35
        if n and m.name in kit.GLOW:
            n.inputs["Emission Strength"].default_value = STRONG.get(m.name, 1.5)
    if dark:
        bg = bpy.context.scene.world.node_tree.nodes["Background"]
        bg.inputs[0].default_value, bg.inputs[1].default_value = (0.36, 0.47, 0.62, 1), 0.8
        bpy.data.objects["Key"].data.energy, bpy.data.objects["Key"].data.color = 2.3, (0.72, 0.84, 1)
        bpy.data.objects["Rim"].data.energy = 2.4
    for loc, code, watts, size in LIGHTS:
        bpy.ops.object.light_add(type="POINT", location=loc + Vector((0, 0, DEPTH if dark else 0)))
        lamp = bpy.context.object
        lamp.data.energy, lamp.data.shadow_soft_size = watts, size
        lamp.data.color = [(int(code[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4)]
        lamp.visible_camera = False
    return o


kit.build = build


def scene(fn):
    """A diorama whose ground is at z = 0. The slab goes down to -DEPTH and all of it is lifted at the end."""
    def lifted():
        place(fn, (0, 0, DEPTH), lamps=False)
    lifted.__name__ = fn.__name__
    return kit.scene(lifted)


def place(fn, at=(0, 0, 0), rot=0.0, k=1.0, lamps=True, tilt=(0, 0)):
    """Runs fn and moves what it made: turned by rot, scaled by k, put at `at`."""
    before, n = set(bpy.data.objects), len(LIGHTS)
    fn()
    m = Matrix.Translation(at) @ Matrix.Rotation(rot, 4, "Z") @ Matrix.Rotation(tilt[0], 4, "X") @ Matrix.Rotation(tilt[1], 4, "Y") @ Matrix.Scale(k, 4)
    for o in set(bpy.data.objects) - before:
        o.matrix_basis = m @ o.matrix_basis
    if lamps:
        for lamp in LIGHTS[n:]:
            lamp[0] = m @ lamp[0]
    kit._necks.clear()


def mesh(m, verts, faces):
    d = bpy.data.meshes.new(m)
    d.from_pydata([Vector(v) for v in verts], [], faces)
    d.update()
    o = bpy.data.objects.new(m, d)
    bpy.context.scene.collection.objects.link(o)
    d.materials.append(kit.mat(m))
    return o


def slab(m, w=14, d=10, side="soil", seed=0, bump=0.14, patch=None):
    """An uneven piece of ground with a broken edge."""
    rings, segs = 9, 40
    def at(t, a, z):
        c, s = math.cos(a), math.sin(a)
        r = 1 / (abs(c) ** 3.2 + abs(s) ** 3.2) ** (1 / 3.2)
        r *= t * (1 + 0.07 * noise.noise((c * 2.3 + seed, s * 2.3, t)))
        x, y = c * r * w / 2, s * r * d / 2
        return x, y, z + (bump * noise.noise((x * 0.55 + seed, y * 0.55, 3)) if z == 0 else 0)
    v = [(0, 0, 0)] + [at((i + 1) / rings, a * 2 * PI / segs, 0) for i in range(rings) for a in range(segs)]
    f = [(0, 1 + a, 1 + (a + 1) % segs) for a in range(segs)]
    for i in range(rings - 1):
        for a in range(segs):
            p, q = 1 + i * segs, (a + 1) % segs
            f += [(p + a, p + a + segs, p + q + segs), (p + a, p + q + segs, p + q)]
    o = mesh(m, v, f)
    if patch:
        o.data.materials.append(kit.mat(patch[0]))
        for p in o.data.polygons:
            x, y, _ = p.center
            if ((x - patch[1]) / patch[3]) ** 2 + ((y - patch[2]) / patch[4]) ** 2 < 1 + 0.4 * noise.noise((x, y, 7)):
                p.material_index = 1
    top = [at(1, a * 2 * PI / segs, 0) for a in range(segs)]
    mid = [(x * 0.985, y * 0.985, -0.35 + R.uniform(-.1, .1)) for x, y, _ in top]
    low = [(x * R.uniform(.9, .97), y * R.uniform(.9, .97), -DEPTH) for x, y, _ in top]
    q = [(a, a + segs, (a + 1) % segs + segs, (a + 1) % segs) for a in range(segs)]
    mesh(side, top + mid, q)
    mesh("rockdark", mid + low, q)


def gable(m, w, d, z, h, over=0.25, thick=0.12):
    """A two-sided roof with its ridge along x."""
    for s in (1, -1):
        a, b = (w / 2 + over), (d / 2 + over) * s
        zl = z - over * h / (d / 2)
        mesh(m, [(-a, 0, z + h), (a, 0, z + h), (a, b, zl), (-a, b, zl),
                 (-a, 0, z + h + thick), (a, 0, z + h + thick), (a, b, zl + thick), (-a, b, zl + thick)],
             [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)])


def ends(m, w, d, z, h):
    for x in (-w / 2, w / 2):
        mesh(m, [(x, -d / 2, z), (x, d / 2, z), (x, 0, z + h)], [(0, 1, 2), (2, 1, 0)])


def pine(x, y, h=5.0, dark=False, snow=False, lean=0.0):
    def one():
        limb("bark", (0, 0, -0.2), (0, 0, h * 0.35), h * 0.035, h * 0.025)
        for i in range(4):
            c = "snow" if snow and i % 2 else ("pinedark" if dark or i == 0 else "pine")
            cone(c, (R.uniform(-.06, .06), R.uniform(-.06, .06), h * (0.3 + 0.19 * i)), h * (0.21 - 0.043 * i), 0.02, h * 0.3,
                 rot=(R.uniform(-.07, .07), R.uniform(-.07, .07), R.uniform(0, 3)), n=7)
    place(one, (x, y, 0), R.uniform(0, 6), tilt=(lean, 0))


def dead(x, y, h=4.0, m="bark", lean=(0, 0), arms=4):
    def one():
        path(m, [(0, 0, -0.2), (0.08, 0, h * 0.4), (-0.06, 0.05, h * 0.75), (0.1, 0, h)], h * 0.05, h * 0.012)
        for i in range(arms):
            a, z = R.uniform(0, 6.28), h * (0.38 + 0.13 * i)
            r = h * R.uniform(0.17, 0.28)
            p, q = (math.cos(a) * r, math.sin(a) * r, z + h * 0.12), (math.cos(a + .3) * r * 1.35, math.sin(a + .3) * r * 1.35, z + h * 0.26)
            path(m, [(0, 0, z), p, q], h * 0.022, h * 0.007, n=5)
    place(one, (x, y, 0), R.uniform(0, 6), tilt=lean)


def stump(x, y, r=0.22):
    cone("bark", (x, y, 0.14), r * 1.2, r, 0.36, n=8)
    cone("woodlight", (x, y, 0.33), r * 0.85, r * 0.85, 0.03, n=8)


def rock(x, y, r, m="rock", z=0.0):
    ball(m, (x, y, z + r * 0.2), (r, r * R.uniform(.7, 1), r * R.uniform(.6, .95)), rot=(R.random(), R.random(), R.random() * 3), sub=1)


def tufts(n, w, d, m="grass", y0=0.0):
    for _ in range(n):
        x, y = R.uniform(-w, w) * .9, y0 + R.uniform(-d, d)
        for j in range(2):
            cone(m, (x + j * .09, y, 0.12), 0.05, 0, R.uniform(.22, .42), rot=(R.uniform(-.4, .4), R.uniform(-.4, .4), 0), n=3)


def lantern(x, y, z, watts=60, m="glow_amber", code="ffb055"):
    cone("dark", (x, y, z - 0.13), 0.09, 0.09, 0.04, n=6)
    cone(m, (x, y, z), 0.065, 0.065, 0.2, n=6)
    cone("dark", (x, y, z + 0.14), 0.1, 0.03, 0.09, n=6)
    light((x, y - 0.2, z), code, watts, 0.08)


def crew(left=(0.45, -0.2, 0.9), right=(-0.45, -0.2, 0.9), hat=True, body="side_color", legs="brown"):
    human("skin", body, legs, left, right, w=0.95, head=0.17, hz=1.65)
    box("brown", (0, 0, 0.84), (0.46, 0.33, 0.1))
    if hat:
        cone("canvas", (0, -0.02, 1.76), 0.27, 0.25, 0.04, n=9)
        cone("canvas", (0, -0.02, 1.84), 0.18, 0.13, 0.15, n=8)


def axeman():
    crew(left=(0.35, -0.45, 1.0), right=(-0.3, -0.4, 1.25))
    limb("woodlight", (0.55, -0.5, 0.7), (-0.5, -0.38, 1.5), 0.03)
    box("steel", (-0.52, -0.42, 1.52), (0.08, 0.22, 0.3), rot=(0, 0.9, 0))


def lampman():
    crew(left=(0.42, -0.5, 1.45))
    lantern(0.42, -0.52, 1.24, 70)


def crate(x, y, z=0.0, s=0.5, r=0.0, m="wood"):
    box(m, (x, y, z + s / 2), (s, s, s), rot=(0, 0, r))
    for dz in (0.12, 0.88):
        box("bark", (x, y, z + s * dz), (s * 1.06, s * 1.06, s * 0.12), rot=(0, 0, r))


# --- Dioramas -----------------------------------------------------------------

@scene
def glade_edge():
    slab("grass", seed=2, patch=("mud", 0.2, -2.6, 1.4, 3.4))
    for i in range(27):
        a = PI * (0.0 + i / 13) if i < 14 else R.uniform(0, PI)
        r = 1.0 if i < 14 else R.uniform(.72, .9)
        x, y = 5.9 * math.cos(a) * r, 0.7 + 3.4 * math.sin(a) * r
        if abs(x) > 1.0 or y > 2.5:
            pine(x, y, R.uniform(4.6, 6.4), dark=True)
    for x, h in ((-4.6, 4.2), (-3.2, 4.8), (-2.0, 4.0), (2.3, 4.4), (3.6, 4.9), (4.9, 4.1)):
        pine(x, R.uniform(-.7, .1), h, dark=R.random() < .5)
    for x, y in ((-0.7, -1.9), (0.95, -1.3), (0.5, -2.7), (-0.9, -0.5), (1.0, 0.1)):
        stump(x, y)
    limb("bark", (1.7, -3.1, 0.2), (3.9, -2.3, 0.2), 0.2, 0.14, n=8)
    limb("woodlight", (1.68, -3.11, 0.2), (1.71, -3.09, 0.2), 0.17, n=8)
    for i, h in enumerate((1.5, 1.9, 1.35)):       # Three standing stones: a Forbidden Glade.
        box("stonelight", (-2.9 + i * 0.62, -2.4 + i * 0.12, h / 2 - 0.05), (0.36, 0.26, h), rot=(0.05 * i, 0.06 - 0.06 * i, 0.2), top=0.7)
        ball("glow_green", (-2.88 + i * 0.62, -2.57 + i * 0.12, h * 0.72), (0.07, 0.03, 0.13), sub=1)
    place(axeman, (0.35, -1.6, 0), PI * .93)
    place(lampman, (-1.0, -3.3, 0), PI * .8)
    for x, y, z, r in ((0, 2.1, 1.2, 1.5), (0.4, 1.4, 0.8, 1.2), (-0.6, 2.6, 1.8, 1.3)):
        ball("shaftgreen", (x, y, z), (r, r * .7, r), sub=3)
    limb("char", (0.1, 2.6, 0), (0.1, 2.6, 2.5), 0.34, 0.2, n=6)       # Something tall is standing in there.
    path("char", [(0.1, 2.6, 2.3), (0.7, 2.6, 2.9), (0.9, 2.5, 3.8)], 0.1, 0.03)
    path("char", [(0.1, 2.6, 2.3), (-0.5, 2.6, 3.0), (-0.8, 2.5, 3.7)], 0.1, 0.03)
    eyes("glow_green", 0.1, 2.25, 2.15, 0.07)
    light((0.1, 1.4, 1.5), "8fff78", 420, 0.5)
    light((-2.3, -3.2, 0.9), "8fff78", 14, 0.2)
    tufts(40, 6, 2.0, "pine", -2.6)


def cottage(w=3.6, d=2.7):
    box("stonedark", (0, 0, 0.15), (w + 0.25, d + 0.25, 0.5))
    box("wood", (0, 0, 1.25), (w, d, 1.8))
    for z in (0.65, 1.05, 1.45, 1.85):
        box("bark", (0, 0, z), (w + 0.05, d + 0.05, 0.07))
    ends("wood", w, d, 2.15, 1.35)
    gable("leafdark", w, d, 2.15, 1.35, 0.42)
    for i in range(9):
        box("moss", (R.uniform(-w / 2, w / 2), -d * R.uniform(.1, .5), 0), (0.6, 0.4, 0.05), rot=(0, 0, R.random()))
    limb("bark", (-w / 2 - .5, 0, 3.6), (w / 2 + .5, 0, 3.6), 0.09)
    box("stone", (w * .3, 0.5, 3.3), (0.6, 0.6, 1.9))
    box("stonedark", (w * .3, 0.5, 4.25), (0.75, 0.75, 0.16))
    y = -d / 2 - .03
    box("glow_amber", (-0.95, y, 1.0), (0.72, 0.07, 1.4))         # The door stands open.
    box("woodlight", (-1.6, y - .36, 1.0), (0.08, 0.75, 1.42), rot=(0, 0, -.5))
    for x in (-1.36, -0.54):
        box("bark", (x, y - .03, 1.0), (0.1, 0.12, 1.55))
    box("bark", (-0.95, y - .03, 1.76), (0.95, 0.14, 0.12))
    box("glow_amber", (0.85, y, 1.35), (0.85, 0.07, 0.7))
    for dx in (-.46, 0, .46):
        box("bark", (0.85 + dx, y - .04, 1.35), (0.07, 0.08, 0.8))
    for dz in (-.38, 0, .38):
        box("bark", (0.85, y - .04, 1.35 + dz), (1.0, 0.08, 0.07))
    box("stone", (-0.95, y - .4, 0.12), (1.2, 0.7, 0.24))
    light((-0.95, y - .7, 1.1), "ffa648", 150, .3)
    light((0.85, y - .7, 1.3), "ffa648", 110, .3)


@scene
def warm_stove():
    slab("grass", seed=5, patch=("soil", -1.2, -2.6, 1.9, 2.2))
    for i in range(23):
        a = PI * (-0.02 + 1.04 * i / 22)
        pine(6.2 * math.cos(a), 0.4 + 3.9 * math.sin(a) * R.uniform(.92, 1.05), R.uniform(4.0, 6.3), dark=i % 2)
    place(cottage, (0.6, 1.1, 0), -0.12)
    for i, (x, z, r) in enumerate(((1.9, 4.8, .26), (2.15, 5.3, .36), (2.6, 5.9, .48), (3.2, 6.5, .6))):
        ball("smoke", (x, 1.6, z), (r * 1.2, r, r * .85), sub=3)
    cone("bark", (2.6, -1.7, 0.36), 0.36, 0.33, 0.8, n=9)             # Breakfast for one, half eaten.
    cone("woodlight", (2.6, -1.7, 0.77), 0.32, 0.32, 0.03, n=9)
    cone("steel", (2.5, -1.75, 0.92), 0.15, 0.09, 0.24, n=8)
    path("steel", [(2.38, -1.8, 0.93), (2.25, -1.86, 1.02)], 0.03, 0.02)
    ball("smoke", (2.5, -1.75, 1.3), (0.08, 0.08, 0.2), sub=3)
    cone("bone", (2.75, -1.88, 0.83), 0.06, 0.08, 0.1, n=7)
    for a in (0.4, 2.2, 4.2):
        limb("wood", (3.35 + .2 * math.cos(a), -1.5 + .2 * math.sin(a), 0), (3.35 + .1 * math.cos(a), -1.5 + .1 * math.sin(a), .5), 0.04)
    cone("woodlight", (3.35, -1.5, 0.52), 0.27, 0.27, 0.07, n=9)
    for x in (-4.6, -2.3):                                             # Washing that is still wet.
        limb("bark", (x, -0.3, 0), (x, -0.3, 1.9), 0.06)
    path("canvas", [(-4.6, -.3, 1.8), (-3.45, -.3, 1.66), (-2.3, -.3, 1.8)], 0.015)
    for x, m_, w, h in ((-4.15, "canvas", .45, .7), (-3.5, "wine", .5, .6), (-2.9, "pale", .3, .8)):
        box(m_, (x, -.3, 1.68 - h / 2), (w, 0.04, h), rot=(.1, 0, 0), top=.95)
    for i in range(7):
        limb("bark", (4.1 + (i % 4) * .3 - (i // 4) * -.15, .1, .16 + (i // 4) * .26), (4.1 + (i % 4) * .3 + (i // 4) * .15, 1.1, .16 + (i // 4) * .26), .14, n=7)
    for x, y in ((-2.6, -3.3), (-0.4, -3.6), (-2.9, -2.1), (0.3, -2.6)):
        stump(x, y)
    place(lampman, (-1.55, -2.9, 0), PI * .86)
    place(axeman, (-0.75, -2.0, 0), PI * .95)
    for i in range(6):                                                  # One line of footprints, leaving.
        box("mud", (0.3 + i * .62, -1.35 - .1 * (i % 2) - i * .27, .06), (.17, .3, .05), rot=(0, 0, 1.15))
    tufts(45, 6, 3.8, "moss", -.6)


def pool(x, y, z, r):
    cone("stonelight", (x, y, z / 2 - .1), r * 1.22, r * 1.1, z + .2, n=13)
    ring("stone", (x, y, z), r * 1.02, 0.13, n=13)
    cone("springwater", (x, y, z + .02), r, r, 0.06, n=13)


colour("springwater", "4f8a8c")


@scene
def kettle_spring():
    slab("snow", seed=9, side="bluice", patch=("rock", .4, -.2, 4.2, 2.9))
    for i in range(15):                                                 # The Cover: a wall of blue ice, melted from inside.
        a = PI * (0.02 + 0.96 * i / 14)
        h = R.uniform(2.6, 5.4)
        cone("bluice" if i % 3 else "ice", (6.0 * math.cos(a), .6 + 3.6 * math.sin(a), h / 2 - .2), R.uniform(.7, 1.1), .12, h,
             rot=(R.uniform(-.12, .12), R.uniform(-.12, .12), R.random()), n=5)
    pool(1.6, 1.7, 1.7, 1.15)
    pool(-.6, .6, 1.05, 1.35)
    pool(1.7, -.7, .55, 1.3)
    for x, y, z, k in ((.55, 1.05, 1.35, .3), (.75, .1, .8, .25)):
        box("springwater", (x, y, z), (.5, .5, .75), rot=(.5, .5, .4), top=.7)
    for x, y, r in ((2.9, 1.4, .8), (.5, 2.5, .9), (-2.1, 1.3, .7), (3.2, -.3, .5), (-1.9, -.4, .45), (3.4, 2.2, 1.0), (.1, -1.0, .35)):
        rock(x, y, r)
    def bather():                                                       # Nobody told the Worker to do this.
        box("skin", (0, 0, .2), (.4, .28, .45), top=1.2)
        limb("skin", (0, 0, .4), (0, 0, .56), .08)
        ball("skin", (0, -.02, .68), (.16, .16, .18))
        cone("canvas", (0, -.02, .8), .27, .25, .04, n=9)
        cone("canvas", (0, -.02, .88), .18, .13, .15, n=8)
        for s in (1, -1):
            path("skin", [(.22 * s, 0, .38), (.42 * s, -.12, .16), (.3 * s, -.35, .1)], .075, .06)
    place(bather, (1.75, -.55, .5), -.15)
    box("side_color", (.45, -1.65, .32), (.5, .35, .12), rot=(0, 0, .3))   # Folded clothes and boots.
    box("dark", (.8, -2.05, .12), (.14, .3, .24)); box("dark", (1.0, -2.0, .12), (.14, .3, .24))
    rock(.45, -1.65, .33)
    place(crew, (-1.7, -2.3, 0), PI * .75)
    crate(-3.1, -2.2, 0, .6, .2); crate(-3.7, -2.0, 0, .5, .5); crate(-3.2, -2.15, .6, .42, .6)
    for i in range(3):
        cone("glow_blue", (-3.75 + i * .16, -1.95, .64), .05, .05, .22, n=6)
    path("rust", [(-2.4, 1.4, .3), (-3.3, .6, .55), (-4.4, -.3, .55), (-5.2, -1.4, .55)], .13, n=8)
    for x, y in ((-3.3, .6), (-4.4, -.3)):
        box("stonedark", (x, y, .22), (.35, .3, .5))
    for x, y, z, r in ((1.6, 1.7, 2.5, 1.0), (1.2, 1.9, 3.4, 1.2), (-.6, .6, 1.7, 1.0), (-.9, .8, 2.5, .9), (1.8, -.4, 1.3, .8), (1.9, 2.0, 4.4, 1.1)):
        ball("mist", (x, y, z), (r, r * .8, r * .75), rot=(R.random(), 0, R.random()), sub=3)
    for x, y in ((-2.9, -.7), (3.7, -1.6)):
        limb("bark", (x, y, 0), (x, y, 1.75), .055)
        limb("bark", (x, y, 1.7), (x + .35, y, 1.7), .04)
        lantern(x + .33, y, 1.45, 130)
    light((.6, -.2, 1.9), "ffb676", 170, .6)
    light((0, 2.6, 2.6), "a5d5e6", 200, .8)
    pine(-5.6, -1.7, 2.4, snow=True); pine(5.6, -1.9, 2.9, snow=True); pine(5.0, -3.2, 1.8, snow=True)


def stilt_mother():
    """A tall thin wader with a lamp for a face. About 8.5 m."""
    ball("hide", (0, .3, 6.5), (.95, 1.5, .85))
    ball("hidedark", (0, .9, 6.9), (.75, 1.1, .65))
    for i in range(8):
        cone("hidedark", (R.uniform(-.7, .7), .1 + i * .22, 7.2), .12, 0, .9, rot=(-.7, R.uniform(-.4, .4), 0), n=4)
    for x, y, kx, ky, fx, fy in ((.6, -.6, 1.5, -1.0, 1.6, -1.9), (-.6, -.6, -1.6, -.2, -1.5, -1.0), (.6, 1.1, 1.7, 1.6, 1.4, .7), (-.6, 1.1, -1.4, 2.0, -1.9, 1.3)):
        path("hidedark", [(x, y, 6.3), (kx, ky, 7.3 if y > 0 else 6.9), (kx * 1.05, (ky + fy) / 2, 3.4), (fx, fy, .1)], .2, .07)
        for a in (-.5, 0, .5):
            limb("char", (fx, fy, .12), (fx + math.sin(a) * .5, fy - math.cos(a) * .5, .02), .06, .01, n=4)
    path("hide", [(0, -.8, 6.7), (0, -1.8, 7.5), (0, -2.8, 7.2), (0, -3.1, 6.0)], .3, .13)
    ball("pale", (0, -3.15, 5.65), (.36, .46, .5))
    ball("glow_amber", (0, -3.5, 5.6), (.22, .17, .3))
    cone("pale", (0, -3.5, 5.0), .02, .13, .9, rot=(-.35, 0, 0), n=5)
    path("bone", [(.25, -3.1, 6.0), (.65, -3.0, 6.5), (.6, -3.1, 7.0)], .06, .015, mir=True)
    for i in range(5):
        limb("moss", (R.uniform(-.7, .7), R.uniform(-.6, 1.3), 5.9), (R.uniform(-.7, .7), R.uniform(-.6, 1.3), 4.7), .06, .01, n=4)
    light((0, -4.1, 5.4), "ffb048", 500, .3)


@scene
def stilt_nest():
    slab("grassdark", seed=12, patch=("mud", 1.0, -.6, 3.2, 2.4))
    for i in range(21):
        a = PI * (-.03 + 1.06 * i / 20)
        (dead if i % 3 == 1 else pine)(6.2 * math.cos(a), .3 + 4.1 * math.sin(a), R.uniform(3.4, 5.2))
    place(stilt_mother, (3.7, 1.9, 0), -1.12, .98)
    for i in range(44):                                                 # The nest, woven from whole trees.
        a, r = R.uniform(0, 6.28), R.uniform(1.35, 1.8)
        x, y = 1.2 + r * math.cos(a), -1.1 + r * .8 * math.sin(a)
        t = a + PI / 2 + R.uniform(-.5, .5)
        k = R.uniform(.5, .95)
        limb("bark" if i % 3 else "wood", (x - math.cos(t) * k, y - math.sin(t) * k * .8, R.uniform(0, .45)), (x + math.cos(t) * k, y + math.sin(t) * k * .8, R.uniform(.1, .65)), .08, .03, n=5)
    for x, y, r in ((.75, -.9, .2), (1.5, -.75, -.2), (1.05, -1.55, .35), (1.8, -1.4, -.3)):
        ball("egg", (x, y, .55), (.34, .34, .5), rot=(r, r, 0))
        ball("eggglow", (x - .05, y - .2, .52), (.2, .18, .3), rot=(r, r, 0))
    light((1.25, -1.5, 1.15), "ffa040", 130, .3)
    def thief():
        crew(left=(.28, -.5, .95), right=(-.28, -.5, .95), hat=False)
        ball("egg", (0, -.62, 1.12), (.32, .32, .46), rot=(.2, .3, 0))
        ball("eggglow", (-.04, -.82, 1.1), (.18, .15, .26))
        light((0, -1.15, 1.1), "ffa040", 45, .2)
    place(thief, (-2.4, -2.5, 0), -.75, tilt=(.12, 0))
    place(lampman, (-4.0, -2.9, 0), 1.35)
    def pointing():
        crew(left=(.75, -.35, 1.75), right=(-.4, -.1, .9))
    place(pointing, (-1.5, -.7, 0), 2.6)
    for x, y in ((-3.6, -1.2), (-4.7, -2.0), (-2.9, -3.7), (-5.0, -3.4)):
        stump(x, y)
    for x, y in ((-1.0, .9), (.2, .5), (3.6, -2.6)):                    # Her tracks: three toes, a metre long.
        for a in (-.5, 0, .5):
            limb("char", (x, y, .05), (x - math.sin(a) * .6, y - math.cos(a) * .6, .04), .1, .03, n=4)
    for i in range(5):
        ball("mist", (R.uniform(-4, 4), R.uniform(1, 3), .7), (1.7, .9, .45), sub=3)
    tufts(35, 6, 4, "moss", -.5)


def weaver():
    """The spider, head down, centred on her waist. She faces -Y."""
    ball("hidedark", (0, .15, 1.15), (.95, .85, 1.25))
    ball("hide", (0, -.15, -.15), (.6, .5, .6))
    ball("hidedark", (0, -.3, -.7), (.36, .34, .34))
    for i, (z, w) in enumerate(((1.7, .28), (1.25, .4), (.8, .26))):
        mesh("glow_red", [(-w, -.72 + abs(z - 1.2) * .22, z), (0, -.8 + abs(z - 1.2) * .2, z + .16), (w, -.72 + abs(z - 1.2) * .22, z), (0, -.8 + abs(z - 1.2) * .2, z - .16)], [(0, 1, 2, 3), (3, 2, 1, 0)])
    for x, z in ((.1, -.78), (.22, -.62), (.07, -.6)):
        ball("glow_red", (x, -.6, z), .05, sub=1, mir=True)
    limb("bone", (.12, -.5, -.95), (.05, -.62, -1.28), .07, .01, mir=True)
    for a, l in ((.95, 2.5), (.35, 2.7), (-.3, 2.7), (-.85, 2.6)):
        s, c = math.sin(a), math.cos(a)
        path("hidedark", [(.4, -.1, -.1 + s * .3), (c * l * .5, -.85, s * l * .55), (c * l * .85, -.35, s * l * .9), (c * l * 1.1, .1, s * l * 1.25)], .13, .035, mir=True)


@scene
def weaver_overhead():
    slab("grassdark", seed=17, patch=("ash", 0, 0, 4.2, 3.0))
    for i in range(17):
        a = PI * (-.02 + 1.04 * i / 16)
        dead(6.2 * math.cos(a), .5 + 3.9 * math.sin(a), R.uniform(3.6, 5.6), "char" if i % 2 else "bark")
    for s in (1, -1):                                                   # Two old trees hold the web up.
        path("bark", [(4.5 * s, 1.9, -.2), (4.2 * s, 1.8, 3), (3.6 * s, 1.7, 5.6), (2.6 * s, 1.7, 7.4), (1.2 * s, 1.7, 8.0)], .6, .12, n=8)
        path("bark", [(4.2 * s, 1.8, 3), (5.3 * s, 1.6, 4.6), (5.8 * s, 1.5, 6.2)], .25, .05)
        path("bark", [(3.6 * s, 1.7, 5.6), (4.4 * s, 1.9, 6.9), (4.4 * s, 2.0, 7.9)], .2, .04)
        for a in (.3, 2.0, 3.6, 5.2):
            path("bark", [(4.5 * s, 1.9, .9), (4.5 * s + .8 * math.cos(a), 1.9 + .6 * math.sin(a), .3), (4.5 * s + 1.5 * math.cos(a), 1.9 + math.sin(a), 0)], .25, .06)
    cx, cz, n = 0, 4.6, 14
    reach = [3.7, 3.6, 3.3, 3.2, 3.2, 3.3, 3.6, 3.7, 3.9, 4.0, 4.2, 4.4, 4.2, 4.0]
    pt = lambda i, t: (cx + reach[i % n] * t * math.cos(i * 2 * PI / n) * (1 if i % n not in (10, 11, 12) else 1), 1.55, cz + reach[i % n] * t * math.sin(i * 2 * PI / n))
    for i in range(n):
        limb("web", pt(i, 0), pt(i, 1), .022, n=4)
        for t in (.22, .36, .5, .64, .78, .92):
            limb("web", pt(i, t), pt(i + 1, t * .985), .014, n=3)
    place(weaver, (0.1, .95, 4.7), 0, .88)
    def cocoon(x, y, z, k, drop):
        limb("web", (x, y, z), (x, y, z + drop), .02, n=4)
        ball("web", (x, y, z - .55 * k), (.36 * k, .34 * k, .75 * k), rot=(0, .06, 0))
        for i in range(4):
            ring("pale", (x, y, z - (.2 + .24 * i) * k), (.3 + .06 * (i in (1, 2))) * k, .025, (.2, .2 - .1 * i, 0), 9)
    cocoon(-2.7, .3, 2.9, 1, 3.6); cocoon(2.8, .2, 3.4, .95, 3.0); cocoon(-1.7, -.2, 2.1, .9, 4.6)
    box("dark", (-1.7, -.52, 1.35), (.16, .2, .3)); box("dark", (-1.5, -.5, 1.38), (.16, .2, .3))  # Boots sticking out.
    def cart():
        box("wood", (0, 0, .85), (2.3, 1.2, .18)); box("wood", (0, .6, 1.15), (2.3, .1, .6)); box("wood", (0, -.6, 1.1), (2.3, .1, .5))
        for x in (-.8, .8):
            for y in (-.75, .75):
                ring("bark", (x, y, .5), .45, .07, (PI / 2, 0, 0), 12)
                for k in range(3):
                    limb("wood", (x - .42 * math.cos(k * PI / 3), y, .5 - .42 * math.sin(k * PI / 3)), (x + .42 * math.cos(k * PI / 3), y, .5 + .42 * math.sin(k * PI / 3)), .03, n=4)
        crate(-.6, 0, .95, .65); crate(.2, .1, .95, .6, .2); crate(-.2, 0, 1.55, .5, .4)
        for i in range(7):
            limb("web", (-1.2 + i * .4, -.8, .1), (-.9 + i * .28, .2, 1.75), .025, n=4)
            limb("web", (1.2 - i * .4, -.8, .1), (.8 - i * .3, .2, 1.75), .02, n=4)
    place(cart, (2.3, -1.2, 0), .35, tilt=(.05, .12))
    def cutter():
        crew(left=(.35, -.5, 1.75), right=(-.25, -.45, 1.5), hat=False)
        limb("steel", (-.25, -.5, 1.5), (-.1, -.62, 1.85), .035, .005, n=4)
    place(cutter, (-1.75, -1.35, 0), PI * .98)
    def frozen():
        crew(left=(.6, -.25, 1.15), right=(-.6, -.25, 1.15))
    place(frozen, (-3.9, -3.1, 0), PI * .8)
    stump(-4.8, -2.6); stump(-3.0, -3.8); stump(-5.0, -3.7)
    lantern(-2.7, -2.0, .3, 90)
    light((0, -.8, 3.2), "ff5030", 170, .4)
    light((0, 3.2, 5), "9fc4ff", 420, .8)
    for i in range(5):
        ball("mist", (R.uniform(-4.5, 4.5), R.uniform(.8, 3), .6), (1.6, .8, .4), sub=3)
    cone("wine", (.7, -3.0, .12), .27, .25, .05, n=9); cone("wine", (.7, -3.0, .2), .18, .13, .16, n=8)   # A hat that is not yours.
    for i in range(6):
        rock(R.uniform(-5, 5), R.uniform(-3.8, -2.8), .2)


@scene
def old_shoulder():
    slab("grass", seed=21, patch=("soil", -2.4, -2.4, 3.4, 1.6))
    for x, y, h in ((-6.0, 1.6, 4), (-6.3, .2, 3.4), (6.3, 1.0, 4.2), (6.2, -.4, 3.2), (6.0, 2.4, 5), (-5.4, 3.0, 4.6), (4.9, 3.9, 4.6), (-4.0, 4.0, 5), (0, 4.4, 5.4), (2.4, 4.4, 5), (-2, 4.4, 4.8)):
        pine(x, y, h, dark=True)
    # The head lies on its cheek, half sunk, facing the viewer.
    box("stone", (-2.6, -.1, 1.5), (3.5, 2.7, 3.6), rot=(.04, -.16, .1), top=.82)
    box("stonelight", (-2.5, -1.45, 2.42), (3.2, .7, .62), rot=(.1, -.16, .1), top=.9)       # Brow.
    box("stonelight", (-2.62, -1.75, 1.45), (.72, .8, 1.5), rot=(-.12, -.16, .1), top=.6)      # Nose.
    for x, z in ((-3.65, 1.62), (-1.55, 1.95)):
        box("stonedark", (x, -1.5, z), (1.0, .3, .5), rot=(.1, -.16, .1))
        box("stone", (x, -1.62, z + .06), (.95, .16, .36), rot=(.1, -.16, .1))
    box("glow_amber", (-1.55, -1.7, 1.77), (.82, .12, .08), rot=(0, -.16, .1))                 # One eye is not quite shut.
    box("stonedark", (-2.75, -1.55, .42), (1.9, .3, .18), rot=(0, -.16, .1))
    box("stone", (-2.8, -1.5, .1), (2.2, .6, .5), rot=(0, -.16, .1))
    ball("stone", (-4.35, .1, 1.4), (.4, .6, .8), sub=1)
    ball("grass", (-2.6, .2, 3.15), (1.9, 1.35, .42), rot=(0, -.16, 0))
    # Shoulder and back.
    ball("stonedark", (1.9, 1.7, .6), (4.2, 2.5, 3.6), sub=2)
    ball("grass", (2.0, 1.8, 1.4), (3.7, 2.2, 3.2), sub=2)
    box("stone", (1.2, -.4, 1.1), (1.9, 1.5, 2.3), rot=(.15, .2, .2), top=.7)
    # The hand, palm down.
    path("stone", [(2.2, .5, 2.6), (3.3, -.4, 2.3), (4.3, -1.5, 1.5), (3.9, -2.5, .6)], .78, .6, n=7)
    box("stonelight", (3.6, -2.9, .4), (1.7, 1.2, .8), rot=(.2, 0, .15), top=.85)
    for i in range(4):
        path("stonelight", [(3.0 + i * .44, -3.4, .5), (2.9 + i * .47, -3.95, .5), (2.85 + i * .48, -4.35, .15)], .2, .16, n=6)
    path("stonelight", [(2.75, -2.8, .4), (2.2, -3.2, .3)], .22, .17)
    pine(-3.3, .5, 3.0); pine(-2.1, .8, 2.2); pine(1.0, 2.6, 3.0, dark=True); pine(3.6, 2.4, 2.8)
    for x, y, z, r, h in ((1.7, .1, 4.1, .28, 1.5), (2.2, .3, 4.2, .34, 2.0), (2.7, .0, 3.9, .24, 1.3), (1.3, .5, 4.2, .2, 1.0)):   # Crystal in the spine.
        shard("glow_blue", (x, y, z), r, h, rot=(R.uniform(-.3, .3), R.uniform(-.3, .3), 0))
    light((2.0, -.9, 4.6), "7fe0ff", 130, .3)
    # A mine on somebody's shoulder. Ladders, a platform, two Workers who whisper.
    for x in (.35, .75):
        limb("woodlight", (x, -1.75, 0), (x, -.75, 3.35), .045)
    for i in range(10):
        t = .06 + i * .095
        limb("wood", (.33, -1.75 + t, 3.35 * t), (.77, -1.75 + t, 3.35 * t), .03, n=5)
    box("wood", (1.1, -.55, 3.4), (2.0, 1.0, .1))
    for x in (.2, 2.0):
        limb("bark", (x, -1.0, 0 if x > 1 else 1.9), (x, -1.0, 3.4), .06)
    def miner():
        crew(left=(.3, -.5, 1.4), right=(-.25, -.45, 1.7))
        limb("woodlight", (.4, -.5, 1.2), (-.35, -.42, 2.0), .03)
        path("steel", [(-.6, -.42, 1.75), (-.35, -.42, 2.05), (0, -.42, 2.1)], .04, .02)
    place(miner, (1.25, -.45, 3.45), 2.6, .9)
    def hush():
        crew(left=(.12, -.3, 1.52), right=(-.4, -.15, .85))
    place(hush, (-4.5, -3.2, 0), 2.4)
    place(lampman, (-.3, -3.0, 0), 2.5)
    crate(.7, -3.0, 0, .5, .2); crate(1.25, -2.8, 0, .45, .5)
    shard("glow_blue", (.7, -3.0, .6), .1, .35, (1, 0, 0)); shard("glow_blue", (.8, -3.1, .58), .08, .3, (1.2, .5, 0))
    for i in range(3):
        ball("mist", (-2.7 - i * .5, -2.4 - i * .35, .8 + i * .1), (.45 + i * .15, .35, .3 + .1 * i))   # Breath.
    light((-1.5, -2.6, 1.75), "ffb048", 40, .15)
    tufts(40, 6.2, 1.2, "moss", -3.2)


def chain(a, b, m="rust", link=.42, sag=.5):
    a, b = Vector(a), Vector(b)
    n = max(2, int((b - a).length / link))
    for i in range(n):
        t = (i + .5) / n
        p = a.lerp(b, t) - Vector((0, 0, sag * 4 * t * (1 - t)))
        d = (b - a).normalized()
        q = d.to_track_quat("X", "Z").to_euler()
        bpy.ops.mesh.primitive_torus_add(major_radius=link * .52, minor_radius=.055, major_segments=8, minor_segments=4)
        o = bpy.context.object
        for v in o.data.vertices:
            v.co.y *= .6
        o.data.materials.append(kit.mat(m))
        o.rotation_euler = (q.to_matrix() @ Matrix.Rotation(PI / 2 * (i % 2), 3, "X")).to_euler()
        o.location = p


@scene
def chained_star():
    slab("ash", seed=26, patch=("char", 0, .4, 3.4, 2.3), side="mud")
    s = Vector((0, .8, 4.7))
    ball("star", s, 1.25, sub=3)
    for i in range(16):
        a, b = R.uniform(0, 6.28), R.uniform(-1.3, 1.3)
        d = Vector((math.cos(a) * math.cos(b), math.sin(a) * math.cos(b), math.sin(b)))
        limb("star", s + d * 1.15, s + d * R.uniform(1.4, 1.75), .2, .0, n=4)
    ball("shaft", s, 2.1, sub=3); ball("shaft", s, 2.9, sub=3)
    ring("dark", s, 1.62, .11, (.45, .25, 0), 22); ring("dark", s, 1.62, .11, (1.2, -.5, .4), 22)
    def anchor():
        box("rockdark", (0, 0, .25), (1.7, 1.7, .6), top=.85)
        box("rock", (0, 0, 1.3), (.95, .95, 1.9), top=.7)
        box("dark", (0, 0, 2.1), (.85, .85, .22))
        ring("rust", (0, 0, 2.45), .27, .08, (PI / 2, 0, .7), 10)
        box("glow_amber", (0, -.45, 1.3), (.12, .06, .7))
    at = [(-4.7, 2.7), (4.7, 2.7), (4.6, -2.3), (-4.6, -2.3)]
    for i, (x, y) in enumerate(at):
        place(anchor, (x, y, 0), .3 * i)
        if i != 3:
            d = (Vector((x, y, 2.5)) - s).normalized()
            chain(s + d * 1.65, (x * .97, y, 2.5))
    chain((-1.2, .1, 4.0), (-1.9, -.4, 1.9), sag=.0)                       # The fourth chain has let go.
    for i in range(6):
        ring("rust", (-3.9 + i * .37, -2.6 - .16 * (i % 2) + i * .12, .1), .22, .055, (.2 * (i % 3), .2, i), 8)
    for i in range(17):                                                   # Burnt trees, all leaning away from it.
        a = PI * (-.04 + 1.08 * i / 16)
        x, y = 6.2 * math.cos(a), .4 + 4.1 * math.sin(a)
        dead(x, y, R.uniform(2.4, 3.8), "char", arms=3)
        limb("char", (x * .97, y * .95, 0), (x * 1.06, y * 1.05, R.uniform(1.5, 3)), .1, .02)
    def shield():
        crew(left=(.2, -.45, 1.75), right=(-.5, -.1, .85))
    place(shield, (-.7, -3.3, 0), 2.9)
    def rods():
        crew(left=(.3, -.35, 1.1), right=(-.3, -.35, 1.1))
        limb("steel", (-1.0, -.42, 1.1), (1.0, -.42, 1.1), .06)
    place(rods, (1.4, -3.4, 0), 2.7)
    for i in range(3):
        limb("steel", (2.3, -3.3 + i * .16, .12), (3.6, -3.5 + i * .16, .12), .07)
    for i in range(12):
        ball("glow_amber", (R.uniform(-3, 3), R.uniform(-1.5, 2.5), R.uniform(.1, 2.6)), R.uniform(.02, .05), sub=1)
    light(s - Vector((0, 2.4, .6)), "ffa038", 1500, .7)
    light(s + Vector((0, 1.9, -.4)), "ffa038", 900, .7)
    for i in range(16):
        rock(R.uniform(-6, 6), R.uniform(-3.9, 0), R.uniform(.1, .26), "char")


# --- Centrepieces -------------------------------------------------------------
true_size = model(None)


def plot(m="grass", r=2.0, seed=0, side="soil"):
    """A small round piece of ground."""
    n = 18
    v = [(0, 0, .16)] + [(r * (1 + .1 * noise.noise((math.cos(a * 2 * PI / n) * 2 + seed, math.sin(a * 2 * PI / n) * 2, 0))) * math.cos(a * 2 * PI / n) * t,
                          r * (1 + .1 * noise.noise((math.cos(a * 2 * PI / n) * 2 + seed, math.sin(a * 2 * PI / n) * 2, 0))) * math.sin(a * 2 * PI / n) * t, z)
                         for t, z in ((.55, .15), (1, .1), (1.02, 0)) for a in range(n)]
    f = [(0, 1 + a, 1 + (a + 1) % n) for a in range(n)] + [(1 + a, 1 + a + n, 1 + (a + 1) % n + n, 1 + (a + 1) % n) for a in range(n)]
    mesh(m, v, f)
    mesh(side, v, [(1 + n + a, 1 + a + 2 * n, 1 + (a + 1) % n + 2 * n, 1 + (a + 1) % n + n) for a in range(n)])


@true_size
def stuck_merchant():
    plot("mud", 2.7, 1)
    def wagon():
        box("wood", (0, 0, .95), (3.0, 1.45, .2))
        for y in (-.72, .72):
            box("woodlight", (0, y, 1.3), (3.0, .09, .6))
        for i, x in enumerate((-1.35, -.45, .45, 1.35)):
            for a in range(6):
                t, u = PI * a / 6, PI * (a + 1) / 6
                limb("bark", (x, .78 * math.cos(t), 1.6 + 1.0 * math.sin(t)), (x, .78 * math.cos(u), 1.6 + 1.0 * math.sin(u)), .05, n=5)
        for a in range(6):
            t, u = PI * a / 6, PI * (a + 1) / 6
            for x0, x1 in ((-1.45, -.1), (-.1, 1.3)):
                p = [(x0, .74 * math.cos(t), 1.6 + .96 * math.sin(t)), (x1, .74 * math.cos(t), 1.6 + .96 * math.sin(t)), (x1, .74 * math.cos(u), 1.6 + .96 * math.sin(u)), (x0, .74 * math.cos(u), 1.6 + .96 * math.sin(u))]
                mesh("wine" if a in (2, 3) and x0 < -1 else "canvas", p, [(0, 1, 2, 3), (3, 2, 1, 0)])
        for x in (-1.05, 1.05):
            for y in (-.92, .92):
                ring("bark", (x, y, .62), .58, .08, (PI / 2, 0, 0), 14)
                for k in range(4):
                    limb("wood", (x - .55 * math.cos(k * PI / 4), y, .62 - .55 * math.sin(k * PI / 4)), (x + .55 * math.cos(k * PI / 4), y, .62 + .55 * math.sin(k * PI / 4)), .035, n=4)
        crate(1.05, 0, 1.05, .7, .1); crate(1.65, .1, 1.05, .5, .1)
    place(wagon, (.2, .5, -.35), .25, tilt=(-.12, .2))
    def merchant():
        human("skindark", "wine", "dark", (.4, -.42, 1.05), (-.36, -.4, 1.9), w=1.05, head=.17, hz=1.65)
        limb("wood", (-.36, -.4, 1.5), (-.36, -.4, 2.75), .03)
        cone("canvas", (-.36, -.4, 2.72), .68, .05, .3, n=8)
        cone("brass", (0, -.02, 1.86), .17, .15, .1, n=8)
        box("paper" if "paper" in kit.COLORS else "bone", (.4, -.52, 1.12), (.34, .05, .42), rot=(-.4, 0, 0))
    place(merchant, (-1.15, -1.35, .1), -.15)
    crate(-.1, -1.75, .1, .5, .3); crate(.5, -1.6, .1, .42, .7)
    limb("wine", (1.0, -1.7, .28), (1.75, -1.45, .28), .17, n=8); limb("side_color", (1.1, -1.4, .28), (1.8, -1.15, .28), .16, n=8)
    cone("brass", (-.1, -1.75, .72), .1, .14, .2, n=8)
    limb("bark", (-1.95, -.6, 0), (-1.95, -.6, 1.7), .05); lantern(-1.95, -.6, 1.5, 28)
    for i in range(6):
        box("wood", (-2.2 + i * .1, .5 + i * .14, .16), (.9, .16, .06), rot=(0, .05, .5 + .3 * i))


@true_size
def quiet_herd():
    plot("grass", 2.9, 3)
    def beast():
        ball("hide", (0, .3, 1.75), (1.15, 1.75, 1.15))
        ball("hidedark", (0, -.75, 2.0), (.95, .9, 1.05))
        for i in range(34):                                                # Long wool in ragged locks.
            a, y = R.uniform(-.2, PI + .2), R.uniform(-1.2, 1.7)
            r = 1.1 * math.sqrt(max(.1, 1 - ((y - .3) / 2.0) ** 2))
            x, z = r * math.cos(a), 1.7 + r * math.sin(a)
            if z < 2.35:
                cone("hidedark" if i % 2 else "hide", (x, y, z - .45), .02, .2, 1.0, rot=(0, .1 * math.cos(a), 0), n=5)
        for x, y in ((.6, -.8), (-.6, -.8), (.6, 1.3), (-.6, 1.3)):
            limb("hidedark", (x, y, 1.3), (x, y, .3), .28, .2, n=7)
            cone("char", (x, y, .2), .25, .21, .25, n=7)
        ball("moss", (.05, .35, 2.75), (.85, 1.4, .3)); ball("moss", (0, -.7, 2.98), (.6, .6, .2), sub=1)
        path("hide", [(0, -1.2, 2.0), (0, -1.9, 1.55), (0, -2.2, 1.15)], .5, .34, n=7)
        box("pale", (0, -2.35, .95), (.5, .5, .75), rot=(.45, 0, 0), top=1.25)
        ball("char", (.13, -2.62, .72), .05, sub=1, mir=True); ball("char", (.27, -2.42, 1.17), .055, sub=1, mir=True)
        path("bone", [(.25, -2.05, 1.45), (.95, -2.0, 1.4), (1.25, -2.35, 1.6), (1.15, -2.7, 1.95)], .13, .03, mir=True)
        for x, y, s in ((.3, .8, 1), (-.35, .2, .8)):
            limb("bark", (x, y, 2.9), (x + .05, y, 2.9 + .5 * s), .035); ball("leafdark", (x + .05, y, 2.95 + .6 * s), (.25 * s, .25 * s, .22 * s), sub=1)
        for i in range(3):
            cone("bone", (-.3 + i * .25, .9 - i * .2, 3.06), .05, .05, .12, n=5); cone("clay", (-.3 + i * .25, .9 - i * .2, 3.14), .13, .03, .08, n=7)
    place(beast, (.75, .5, .1), -1.2)
    def salt():
        crew(left=(.35, -.55, 1.05), right=(-.4, -.1, .85))
        box("white", (.35, -.65, 1.12), (.28, .2, .2), rot=(.2, .1, .3))
    place(salt, (-1.75, -1.75, .1), 2.75)
    tufts(16, 2.2, 2.2, "moss", 0)
    for x, y, r in ((2.2, -1.2, .25), (1.8, -1.7, .17), (-2.2, .9, .3)):
        rock(x, y, r, z=.1)


@true_size
def star_floor():
    cone("stonedark", (0, 0, .1), 2.7, 2.6, .2, n=26)
    cone("rockdark", (0, 0, .24), 2.45, 2.42, .1, n=26)
    for r in (2.3, 1.75, 1.15, .55):
        ring("brass", (0, 0, .3), r, .035, n=36)
    for i in range(12):
        a = i * PI / 6
        limb("brass", (.55 * math.cos(a), .55 * math.sin(a), .3), (2.3 * math.cos(a), 2.3 * math.sin(a), .3), .018, n=4)
    pts = [(2.3 * k * math.cos(a), 2.3 * k * math.sin(a), .33) for a, k in ((3.6, .76), (4.0, .5), (4.5, .76), (5.0, .5), (5.4, .76), (.3, .5), (2.4, .76), (3.0, 1), (5.9, 1))]
    for i, p in enumerate(pts):
        ball("glow_blue", p, .07 if i % 2 else .1, sub=1)
        if i < 5:
            limb("glow_blue", p, pts[i + 1], .012, n=4)
    for a in (.7, 1.25, 1.85, 2.45):                                       # What is left of the walls.
        h = (1.9, 3.1, 2.7, 1.2)[int((a - .7) / .57)]
        box("stone", (2.4 * math.cos(a), 2.4 * math.sin(a), h / 2), (.5, .5, h), rot=(0, 0, a), top=.88)
    path("stone", [(2.4 * math.cos(1.25), 2.4 * math.sin(1.25), 3.1), (.2, 2.4, 3.6), (2.4 * math.cos(1.85), 2.4 * math.sin(1.85), 2.8)], .24, .22)
    def sphere():                                                          # The instrument, bent but turning.
        cone("brass", (0, 0, .35), .3, .16, .7, n=8)
        for i, r in enumerate((.95, .8, .66)):
            ring("brass", (0, 0, 1.6), r, .04, (.5 + i * .7, .3 * i, .2), 24)
        limb("steel", (-.7, .2, .8), (.75, -.2, 2.4), .03)
        ball("glow_blue", (0, 0, 1.6), .2, sub=2)
        ball("stonelight", (.62, 0, 1.95), .1, sub=1); ball("clay", (-.45, -.5, 1.4), .08, sub=1)
        light((0, -.5, 1.6), "7fdcff", 70, .2)
    place(sphere, (.25, .5, .28), .3)
    def reader():
        crew(left=(.15, -.4, 1.2), right=(-.35, -.35, 1.0))
        box("bone", (0, -.46, 1.2), (.42, .04, .3), rot=(-.7, 0, 0))
    place(reader, (-1.35, -1.0, .28), 2.2)
    for x, y, r in ((2.0, -1.4, .24), (2.3, -.8, .16), (-2.4, .6, .22)):
        rock(x, y, r, "stone", .1)
    path("leafdark", [(1.6, 1.8, .3), (1.3, 2.0, 1.4), (1.0, 2.15, 2.4), (.8, 2.2, 3.0)], .05, .02)


@true_size
def nobody_turned_it_off():
    plot("ash", 3.0, 6)
    box("rockdark", (0, .5, .25), (4.0, 2.6, .4))
    limb("rust", (-1.5, .6, 1.75), (1.1, .6, 1.75), 1.15, n=14)              # Boiler.
    for x in (-1.45, -.6, .3, 1.05):
        limb("dark", (x - .06, .6, 1.75), (x + .06, .6, 1.75), 1.2, n=14)
    box("stonedark", (1.6, .55, 1.6), (1.3, 2.1, 2.6), top=.9)
    limb("dark", (-.55, -.42, 1.35), (-.55, -.62, 1.35), .62, n=12)           # Fire door, facing the front.
    limb("glow_amber", (-.55, -.6, 1.35), (-.55, -.66, 1.35), .48, n=12)
    for i in range(3):
        box("dark", (-.8 + i * .25, -.68, 1.35), (.06, .06, .92))
    light((-.55, -1.3, 1.3), "ff9030", 160, .3)
    for x, y, h, r in ((-1.2, 1.1, 5.0, .25), (-.35, 1.2, 5.6, .3), (.5, 1.1, 4.7, .24), (1.75, .9, 4.3, .34)):
        limb("rust" if x < 1 else "stonedark", (x, y, 2.4), (x, y, h), r * 1.1, r, n=9)
        ring("dark", (x, y, h - .1), r, .06, n=9)
        for i in range(3):
            ball("smoke", (x + .15 * i, y + .1, h + .3 + i * .42), .24 + .12 * i, sub=3)
    ball("brass", (-1.15, -.2, 2.55), (.3, .16, .3)); limb("bone", (-1.15, -.36, 2.55), (-1.15, -.39, 2.55), .23, n=12)  # Gauge, far past the mark.
    limb("glow_red", (-1.15, -.41, 2.55), (-1.0, -.41, 2.42), .02, n=4)
    path("brass", [(.2, -.4, 2.6), (.6, -.75, 2.4), (.6, -.8, 1.2), (.95, -.75, .7)], .09)
    for x, z in ((.2, 2.75), (.6, 1.75)):
        ring("wine", (x, -.8 if z < 2 else -.45, z), .22, .04, (PI / 2, 0, 0), 10)
    box("dark", (1.7, -.72, 1.0), (.8, .3, .7)); box("glow_amber", (1.7, -.88, 1.0), (.6, .06, .2))
    box("dark", (1.75, -1.5, .62), (.75, 1.6, .12), rot=(.18, 0, 0))
    for i in range(4):
        limb("steel", (1.38, -.9 - i * .4, .75 - i * .075), (2.12, -.9 - i * .4, .75 - i * .075), .06, n=6)
    box("steel", (1.75, -1.2, .82), (.5, .42, .08), rot=(.18, 0, .1)); box("glow_red", (1.7, -.98, .9), (.5, .3, .08), rot=(.18, 0, 0))
    for i in range(15):                                                     # Plates nobody ordered.
        box("steel" if i % 3 else "rust", (1.2 + R.uniform(-.5, .5), -2.25 + R.uniform(-.25, .3), .17 + i * .055), (.55, .45, .06), rot=(R.uniform(-.2, .2), R.uniform(-.2, .2), R.uniform(0, 3)))
    def boss():
        crew(left=(.5, -.35, 1.35), right=(-.5, -.35, 1.35))
    place(boss, (-1.5, -2.0, .12), 2.7)
    for x, y in ((-2.4, -.8), (-2.6, .4), (-2.3, 1.6)):
        stump(x, y, .2)


def standing_dead(m="bone"):
    for s in (1, -1):
        limb(m, (.12 * s, 0, .85), (.13 * s, 0, .05), .05, .04); box(m, (.13 * s, -.08, .04), (.11, .28, .08))
        path(m, [(.26 * s, 0, 1.38), (.3 * s, .02, 1.05), (.24 * s, -.03, .75)], .045, .035)
    limb(m, (0, .03, .85), (0, .03, 1.45), .05)
    for z, w in ((1.36, .27), (1.24, .25), (1.12, .21)):
        ring(m, (0, 0, z), w * .8, .028, (0, 0, 0), 9)
    box(m, (0, 0, .86), (.28, .16, .12))
    ball(m, (0, -.02, 1.65), (.15, .16, .17)); box(m, (0, -.1, 1.52), (.15, .14, .09))
    ball("glow_green", (.06, -.16, 1.66), .032, sub=1, mir=True)
    box("canvas", (0, .02, .95), (.4, .24, .5), top=.8)


@true_size
def roll_call():
    plot("grassdark", 3.0, 9)
    for x in (-.75, .75):                                                   # The bell that counts.
        limb("bark", (x * 1.25, 1.7, 0), (x, 1.7, 3.5), .13, .1)
    limb("bark", (-1.05, 1.7, 3.35), (1.05, 1.7, 3.35), .11)
    limb("wood", (-.85, 1.7, 2.5), (-.35, 1.7, 3.3), .06); limb("wood", (.85, 1.7, 2.5), (.35, 1.7, 3.3), .06)
    gable_at = lambda: gable("dark", 2.1, .9, 3.5, .45, .1, .08)
    place(gable_at, (0, 1.7, 0))
    cone("brass", (0, 1.7, 2.62), .52, .26, .8, n=12); ring("brass", (0, 1.7, 2.24), .52, .06, n=14); ball("brass", (0, 1.7, 3.05), .26); ball("dark", (0, 1.7, 2.16), .11, sub=1)
    for j, y in enumerate((-1.35, .1)):
        for i in range(4):
            x = -1.65 + i * 1.0 + j * .1
            box("mud", (x, y + .15, .17), (.6, 1.0, .1))
            box("stonelight" if (i + j) % 2 else "stone", (x, y + .72, .5), (.48, .14, .85), rot=(R.uniform(-.1, .1), R.uniform(-.08, .08), 0), top=.85)
            if (i, j) != (2, 0):
                place(standing_dead, (x, y + .15, .16), R.uniform(-.05, .05), R.uniform(.92, 1.0))
    box("char", (.35, -1.2, .2), (.55, .95, .06))                           # One grave is late.
    path("bone", [(.35, -1.3, .15), (.42, -1.4, .5), (.35, -1.45, .8)], .045, .035)
    for a in (-.3, 0, .3):
        limb("bone", (.35, -1.45, .8), (.35 + a * .3, -1.47, .97), .018, n=4)
    def clerk():
        crew(left=(.2, -.42, 1.25), right=(-.25, -.42, 1.35), hat=True)
        mesh("bone", [(-.05, -.52, 1.45), (.3, -.52, 1.42), (.26, -.58, .55), (-.08, -.58, .6)], [(0, 1, 2, 3), (3, 2, 1, 0)])
    place(clerk, (2.35, -1.75, .1), -2.3)
    dead(2.4, 1.3, 3.0, "char"); dead(-2.4, 1.2, 2.4, "char")
    light((0, -.9, 2.7), "8fe070", 60, .4); light((0, .9, 1.4), "8fe070", 60, .4)


@true_size
def penned_storm():
    plot("rock", 2.9, 12, "rockdark")
    ring("brass", (0, 0, .2), 2.05, .07, n=30)
    for a in (.55, 2.6, 3.75, 5.65):
        x, y = 2.15 * math.cos(a), 2.15 * math.sin(a)
        box("stonedark", (x, y, .35), (.7, .7, .6), top=.8)
        limb("dark", (x, y, .6), (x * .93, y * .93, 4.3), .13, .08, n=7)
        for z in (1.4, 2.0, 2.6, 3.2):
            cone("brass", (x * (.99 - z * .015), y * (.99 - z * .015), z), .22, .22, .09, n=9)
        path("dark", [(x * .93, y * .93, 4.2), (x * .75, y * .75, 4.6), (x * .6, y * .6, 4.5)], .07, .04)
        ball("glow_violet", (x * .58, y * .58, 4.48), .12, sub=1)
    for i in range(20):
        a, r, z = R.uniform(0, 6.28), R.uniform(0, .95), R.uniform(-.45, .55)
        k = R.uniform(.4, .68)
        ball("clouddark" if z < 0 else "cloud", (r * math.cos(a), r * math.sin(a), 3.1 + z), (k * 1.2, k * 1.1, k * .75), rot=(R.random(), 0, R.random()), sub=1)
    def bolt(p, q, k=.05):
        p, q = Vector(p), Vector(q)
        pts = [p.lerp(q, i / 5) + (Vector((R.uniform(-.25, .25), R.uniform(-.12, .12), 0)) if 0 < i < 5 else Vector((0, 0, 0))) for i in range(6)]
        path("glow_violet", pts, k, k * .4, n=4)
        return pts
    m = bolt((-.3, -.7, 2.6), (-.55, -1.0, .2), .06); bolt(m[2], m[2] + Vector((-.7, 0, -.9)), .03)
    bolt((.7, -.5, 2.9), (1.62, -1.12, 2.9), .04); bolt((.4, .1, 2.6), (.75, .2, .2), .04)
    ball("char", (-.55, -1.0, .16), (.45, .4, .06), sub=1)
    light((-.4, -1.3, 1.7), "a070ff", 140, .25); light((1.2, -1.3, 2.7), "a070ff", 60, .2); light((0, 0, 3.0), "b080ff", 90, .3)
    def runner():
        crew(left=(.42, -.55, 1.15), right=(-.35, -.3, .95), hat=False)
        shard("glow_blue", (.42, -.6, 1.25), .1, .4)
    place(runner, (1.15, -1.75, .1), -.6, tilt=(.15, 0))
    for x, y, h in ((.2, -.35, .6), (-.95, .5, .8), (1.0, .8, .7), (-1.2, -.6, .45)):
        shard("glow_blue", (x, y, .3), .13, h, (.1, .15, 0))
    for i in range(5):
        rock(R.uniform(-2.4, 2.4), R.uniform(-2.5, -1.6), .15, z=.1)


@true_size
def mushroom_choir():
    plot("moss", 2.7, 15)
    def singer(x, y, h, r, c="fleshdark", lean=0):
        def one():
            path("pale", [(0, 0, 0), (.05, 0, h * .5), (0, 0, h)], r * .3, r * .2, n=9)
            cone(c, (0, 0, h + r * .2), r, r * .42, r * .5, n=12); ball(c, (0, 0, h + r * .42), (r * .45, r * .45, r * .22))
            cone("glow_amber", (0, 0, h - .06), r * .5, r * .92, .1, n=12)
            for i in range(5):
                a = R.uniform(0, 6.28)
                ball("bone", (r * .72 * math.cos(a), r * .72 * math.sin(a), h + r * .22), (.07, .07, .05), sub=1)
            ball("char", (0, -r * .27, h * .72), (r * .13, .05, r * .19), sub=1)     # An open mouth.
            ball("char", (r * .11, -r * .24, h * .72 + r * .36), (r * .06, .03, r * .025), sub=1, mir=True)
        place(one, (x, y, .08), 0, tilt=(lean, .05))
    singer(0, .95, 3.3, 1.25); singer(-1.45, .75, 2.4, .85); singer(1.5, .75, 2.7, .95); singer(-.6, -.1, 1.6, .6); singer(.85, -.15, 1.9, .65)
    singer(1.9, -.6, 1.0, .4); singer(-1.9, -.35, 1.15, .45); singer(.2, -.7, .8, .3)
    for x, y, h in ((-.2, -1.3, .3), (1.3, -1.2, .4), (1.5, -1.35, .25), (-2.2, .4, .35)):
        cone("pale", (x, y, h / 2 + .1), .05, .04, h, n=6); cone("flesh", (x, y, h + .12), .16, .04, .12, n=8)
    for i in range(26):
        a = R.uniform(0, 6.28); r = R.uniform(.5, 2.3)
        ball("glow_amber", (r * math.cos(a), r * math.sin(a) - .4, R.uniform(.5, 3.6)), R.uniform(.015, .035), sub=1)
    def sleeper():
        box("side_color", (0, .1, .42), (.44, .3, .62), rot=(-.35, 0, 0), top=1.2)
        ball("skin", (.05, .05, .92), (.17, .17, .19)); cone("canvas", (.04, -.05, .98), .27, .22, .06, rot=(.75, 0, 0), n=9); cone("canvas", (.04, -.1, 1.05), .17, .12, .14, rot=(.75, 0, 0), n=8)
        for s in (1, -1):
            path("brown", [(.12 * s, -.05, .16), (.16 * s, -.45, .22), (.2 * s, -.85, .1)], .11, .08); box("dark", (.2 * s, -.92, .14), (.16, .14, .28))
            path("side_color", [(.3 * s, .02, .65), (.32 * s, -.22, .4), (.1 * s, -.32, .3)], .08, .06)
    place(sleeper, (-1.0, -.95, .1), -.25)
    light((0, .1, 2.6), "ffb060", 70, .3); light((-.6, -.8, 1.3), "ffb060", 25, .2); light((1.2, -.6, 1.6), "ffb060", 30, .2)


@true_size
def toll_king():
    plot("soil", 3.0, 18)
    for s in (1, -1):
        limb("bark", (1.25 * s, -.2, 0), (1.25 * s, -.2, 3.7), .2, .16, n=8); cone("bark", (1.25 * s, -.2, 3.85), .16, 0, .4, n=8)
        for i in range(3):                                                  # Three fence posts. That is the border.
            x = (1.65 + i * .4) * s
            limb("wood", (x, -.2 + i * .1, 0), (x, -.2 + i * .1, 2.1 - i * .35), .17, .15, n=7); cone("wood", (x, -.2 + i * .1, 2.25 - i * .35), .15, 0, .35, n=7)
        box("side_color" if False else "wine", (1.25 * s, -.42, 2.35), (.4, .04, 1.2), top=1)
        ball("bone", (1.25 * s, -.4, 3.25), (.17, .17, .2)); ball("char", (1.25 * s + .06, -.55, 3.27), .04, sub=1); ball("char", (1.25 * s - .06, -.55, 3.27), .04, sub=1)
    box("bark", (0, -.2, 3.0), (2.7, .3, .28)); box("woodlight", (0, -.34, 2.0), (1.5, .08, .5), rot=(0, .05, 0))
    for i in range(5):
        box("char", (-.5 + i * .25, -.4, 2.0), (.16, .03, .24 if i % 2 else .1), rot=(0, .05, 0))
    for i in range(5):
        limb("dark", (-.9 + i * .45, -.2, .25), (-.9 + i * .45, -.2, 2.85), .05, n=6)
    for z in (.6, 1.6, 2.5):
        box("dark", (0, -.2, z), (2.2, .09, .12))
    box("brass", (0, -.32, 1.35), (.3, .12, .36))
    box("wood", (0, 1.35, 2.75), (2.0, 1.5, .16))                              # The throne room: a platform with a chair.
    for x in (-.85, .85):
        for y in (.75, 1.95):
            limb("bark", (x, y, 0), (x, y, 2.75), .09)
    box("woodlight", (0, 1.65, 3.3), (.95, .7, .95)); box("woodlight", (0, 1.98, 4.0), (1.05, .14, 1.9), top=.7); box("wine", (0, 1.35, 3.8), (.75, .5, .1))
    def king():
        human("skindark", "wine", "brown", (.5, -.4, 1.15), (-.55, -.35, 1.2), w=1.25, head=.19, hz=1.67)
        crown(1.8, .17, m="brass"); cone("pale", (0, -.14, 1.46), .02, .15, .36, rot=(-.2, 0, 0), n=7)
        limb("woodlight", (-.55, -.35, .6), (-.55, -.35, 2.0), .035); cone("steel", (-.55, -.35, 2.12), .1, .16, .22, n=8)
        cone("pale", (0, .02, 1.36), .42, .2, .14, n=9)
    place(king, (0, 1.0, 2.82), -.05, .95)
    def subject(m):
        def one():
            crew(left=(.35, -.4, 1.1), right=(-.35, -.35, 1.3), hat=False, body=m)
            limb("wood", (-.35, -.35, 0), (-.35, -.35, 2.1), .03); cone("steel", (-.35, -.35, 2.22), .06, 0, .28, n=5)
            cone("steel", (0, -.02, 1.8), .2, .1, .14, n=8)
        return one
    place(subject("canvas"), (-2.0, -.9, .1), .1); place(subject("moss"), (2.05, -.85, .1), -.25)
    def envoy():
        crew(left=(.3, -.5, 1.25), right=(-.3, -.5, 1.25))
        for i, m in enumerate(("cloth", "woodlight", "cloth")):
            box(m, (0, -.62, 1.22 + i * .13), (.6, .4, .12), rot=(0, 0, .1 * i))
    place(envoy, (-.35, -2.0, .1), 3.0)
    lantern(1.0, -.62, 2.1, 45); lantern(-1.0, -.62, 2.1, 45)


@true_size
def answering_well():
    plot("grassdark", 2.4, 22)
    n = 14
    for row in range(4):
        for i in range(n):
            a = (i + .5 * (row % 2)) * 2 * PI / n
            box("stone" if (i * 7 + row) % 3 else "stonedark", (1.05 * math.cos(a), 1.05 * math.sin(a), .22 + row * .24), (.3, .47, .23), rot=(0, 0, a + R.uniform(-.05, .05)))
    cone("char", (0, 0, .8), .92, .92, .1, n=n); cone("glow_green", (0, 0, .87), .82, .86, .06, n=n)
    for x in (-1.12, 1.12):
        limb("bark", (x, 0, .1), (x, 0, 2.9), .1, .09)
    limb("bark", (-1.45, 0, 2.3), (1.3, 0, 2.3), .11, n=8); path("dark", [(-1.45, 0, 2.3), (-1.55, 0, 2.3), (-1.55, -.35, 2.3), (-1.75, -.35, 2.3)], .035)
    gable("leafdark", 2.7, 1.8, 2.75, .75, .15)
    path("canvas", [(.25, -.1, 2.3), (.27, -.1, 1.5), (.25, -.1, .9)], .03); limb("canvas", (.1, 0, 2.3), (.4, 0, 2.3), .15, n=8)
    light((0, 0, 1.15), "86ff70", 90, .3); light((0, -1.4, 1.5), "86ff70", 14, .3)
    ball("shaftgreen", (0, 0, 1.5), (.7, .7, .9), sub=3)
    def leaning():
        crew(left=(.42, -.75, 1.0), right=(-.42, -.75, 1.0), hat=False)
    place(leaning, (-.15, -1.75, .1), PI, tilt=(.22, 0))
    for i, (x, y, m) in enumerate(((1.1, -1.5, "canvas"), (1.55, -1.15, "dark"), (1.8, -.6, "wine"), (1.95, 0, "canvas"))):    # Hats. One for everybody who answered.
        cone(m, (x, y, .2), .27, .25, .05, n=9); cone(m, (x, y, .29), .18, .13, .16, n=8)
    cone("wood", (-1.5, -.9, .3), .2, .25, .36, n=9); ring("dark", (-1.5, -.9, .4), .245, .02, n=10)
    tufts(12, 1.9, 1.9, "pine")


@true_size
def door_that_knocks():
    plot("rock", 3.0, 25, "rockdark")
    for x, y, r in ((-2.0, 1.0, 1.3), (2.0, 1.0, 1.4), (0, 2.0, 1.9), (-2.4, 0, .7), (2.5, -.1, .75), (-.9, 2.0, 1.7), (1.1, 1.9, 1.8)):
        rock(x, y, r, "rockdark" if x < 0 else "rock")
    def door():                                                             # Lies back 25 degrees. Local z runs up the face.
        limb("rockdark", (0, .1, 1.95), (0, .55, 1.95), 2.15, n=24)
        for i in range(24):
            a = i * PI / 12
            box("dark", (2.02 * math.cos(a), .02, 1.95 + 2.02 * math.sin(a)), (.3, .26, .3), rot=(0, -a, 0))
        limb("steel", (0, -.08, 1.95), (0, .3, 1.95), 1.78, n=24); limb("dark", (0, -.14, 1.95), (0, .1, 1.95), 1.3, n=24); limb("steel", (0, -.2, 1.95), (0, .1, 1.95), 1.17, n=24)
        for x, z, r in ((.35, 2.45, .33), (-.45, 2.2, .26), (.1, 1.5, .3), (-.15, 2.75, .2), (.6, 1.75, .18)):   # Dents, from the inside.
            ball("steel", (x, -.16, z), (r * 1.15, .14, r * 1.15), sub=2)
        for a in (PI / 2, PI * 7 / 6, PI * 11 / 6):
            x, z = 1.5 * math.cos(a), 1.95 + 1.5 * math.sin(a)
            box("dark", (x, -.2, z), (.62, .3, .62), rot=(0, -a, 0)); limb("brass", (x, -.32, z), (x, -.42, z), .22, n=10); limb("glow_red", (x, -.4, z), (x, -.46, z), .11, n=8)
            box("rust", (1.9 * math.cos(a), -.12, 1.95 + 1.9 * math.sin(a)), (.75, .2, .28), rot=(0, -a, 0))
        light((0, -1.1, 3.1), "ff4022", 35, .15); light((-1.4, -1.1, 1.1), "ff4022", 30, .15); light((1.4, -1.1, 1.1), "ff4022", 30, .15)
    place(door, (0, .05, .1), 0, tilt=(-.38, 0))
    def listener():
        crew(left=(.45, -.62, 1.45), right=(-.42, -.6, 1.35), hat=False)
    place(listener, (.35, -1.15, .1), 2.75, tilt=(.12, 0))
    for i in range(5):
        cone("stonelight", (-1.55 + .02 * i, -1.75, .2 + i * .13), .22 - .03 * i, .2 - .03 * i, .13, n=7)
    limb("wood", (-2.1, -1.6, .05), (-1.95, -1.4, 1.1), .04); lantern(-1.93, -1.45, 1.25, 40)
    for i in range(7):
        rock(R.uniform(-2.5, 2.5), R.uniform(-2.6, -1.9), .14, z=.1)


@true_size
def where_it_is_later():
    plot("grass", 3.0, 29)
    ring("stonedark", (0, .7, 2.25), 1.95, .27, (PI / 2, 0, 0), 24)              # A stone clock you can walk through.
    ring("brass", (0, .45, 2.25), 1.72, .05, (PI / 2, 0, 0), 28)
    for i in range(12):
        a = i * PI / 6
        box("stonelight" if i % 3 else "brass", (1.95 * math.cos(a), .42, 2.25 + 1.95 * math.sin(a)), (.4, .14, .13), rot=(0, -a, 0))
    limb("dark", (0, .55, 2.25), (.15, .55, 3.55), .07, .02, n=5); limb("dark", (0, .55, 2.25), (1.05, .55, 2.0), .08, .03, n=5); ball("brass", (0, .5, 2.25), .14, sub=1)
    limb("shaft", (0, .72, 2.25), (0, .76, 2.25), 1.7, n=24)
    light((0, .1, 1.6), "9a60ff", 80, .5); light((.8, 1.8, 2), "9a60ff", 130, .5)
    for i in range(9):
        a = i * 2 * PI / 9 + .3
        ball("glow_violet", (1.3 * math.cos(a), .7, 2.25 + 1.3 * math.sin(a)), .035, sub=1)
    path("bark", [(-2.1, .9, 0), (-2.1, .9, 1.6), (-1.7, .9, 3.2), (-1.0, .8, 4.6)], .24, .12)       # One tree, both sides of now.
    for x, z, r in ((-2.0, 3.7, .75), (-1.4, 4.6, .8), (-2.4, 3.1, .5), (-.7, 5.1, .6)):
        ball("leafdark" if r < .7 else "leaf", (x, .95, z), (r, r * .85, r * .75))
    path("char", [(2.1, .9, 0), (2.0, .9, 1.7), (1.8, .9, 3.2), (1.2, .8, 4.5), (.7, .8, 5.0)], .24, .05)
    for p, q in (((2.0, .9, 2.4), (2.8, .8, 3.6)), ((1.8, .9, 3.2), (2.4, .8, 4.6)), ((1.4, .8, 4.1), (1.5, .8, 5.3))):
        limb("char", p, q, .08, .01)
    def young():
        crew(left=(.45, -.35, 1.1), right=(-.4, .1, .9))
    place(young, (-1.35, -1.25, .1), 1.35)
    def old():
        human("skin", "side_color", "brown", (.35, -.5, 1.05), (-.35, -.2, .8), w=.9, head=.17, hz=1.62)
        cone("bone", (0, -.17, 1.36), .02, .14, .48, rot=(-.15, 0, 0), n=7); ball("bone", (0, .04, 1.72), (.17, .17, .12), sub=1)
        limb("woodlight", (.35, -.52, 0), (.35, -.5, 1.15), .03)
    place(old, (1.25, -1.35, .1), .55, .95, tilt=(.12, 0))
    for i in range(4):
        box("stone", (-.6 + i * .42, -.35 - .1 * (i % 2), .17), (.36, .5, .08), rot=(0, 0, .2 * i))
    for x in (-2.2, -1.7, -1.2):
        cone("moss", (x, -.4, .3), .06, 0, .4, n=3); ball("wine", (x, -.4, .5), .06, sub=1)
    limb("bone", (1.9, -.5, .16), (2.4, -.4, .16), .04); rock(2.3, .1, .2, "ash", .1)


@true_size
def green_heart():
    plot("moss", 2.8, 33)
    ball("glow_green", (0, .2, 2.3), (.78, .72, 1.0)); ball("shaftgreen", (0, .2, 2.3), (1.5, 1.4, 1.8), sub=3)
    for i in range(6):
        a = i * PI / 3 + .2
        path("leafdark", [(.1 * math.cos(a), .2 + .1 * math.sin(a), 1.3), (.76 * math.cos(a), .2 + .7 * math.sin(a), 1.9), (.7 * math.cos(a), .2 + .66 * math.sin(a), 2.7), (.1 * math.cos(a), .2 + .1 * math.sin(a), 3.4)], .07, .05)
    for i in range(9):                                                      # Roots that hold it, and look for more.
        a = i * 2 * PI / 9 + .15
        c, s = math.cos(a), math.sin(a)
        k = R.uniform(.9, 1.1)
        path("bark" if i % 2 else "rootdark", [(.25 * c, .2 + .25 * s, 3.5), (1.1 * c * k, .2 + 1.0 * s * k, 3.2), (1.5 * c, .2 + 1.3 * s, 1.7), (1.25 * c * k, .2 + 1.05 * s, .8), (1.9 * c, .2 + 1.7 * s, .3), (2.55 * c * k, .1 + 2.3 * s * k, .08)], .2, .05, n=7)
        for z in (2.6, 1.6, 1.1):
            cone("bone", (1.5 * c, .2 + 1.3 * s, z), .06, 0, .34, rot=(0, PI / 2 * c, 0) if abs(c) > .5 else (-PI / 2 * s, 0, 0), n=4)
    limb("bark", (0, .2, 0), (0, .2, 1.5), .5, .2, n=8)
    for i in range(9):
        a, r = R.uniform(0, 6.28), R.uniform(.2, .9)
        cone("leafdark" if i % 2 else "leaf", (r * math.cos(a), .2 + r * math.sin(a), 3.7 + R.uniform(0, .3)), .2, 0, 1.1, rot=(-math.sin(a) * .9, math.cos(a) * .9, 0), n=4)
    for x, y in ((-2.0, -1.2), (2.2, -1.0), (1.4, -2.0)):
        cone("leaf", (x, y, .35), .12, 0, .55, rot=(.3, .3, 0), n=4); cone("leaf", (x + .1, y, .33), .1, 0, .45, rot=(.2, -.6, 0), n=4)
    place(axeman, (-.75, -1.9, .1), 2.85)
    box("steel", (1.0, -1.9, .3), (.34, .06, .3), rot=(.4, .5, 0)); path("rootdark", [(.7, -1.5, .15), (1.0, -1.85, .5), (1.35, -1.9, .15)], .08, .05)   # It keeps the last axe.
    light((0, -1.1, 2.3), "86ff62", 110, .4); light((0, .2, .7), "86ff62", 70, .3)


colour("rootdark", "382a22")


@true_size
def empty_court():
    cone("stonedark", (0, 0, .1), 3.1, 3.0, .2, n=20); cone("rock", (0, .1, .27), 2.7, 2.65, .14, n=20)
    def juror(k):
        box("stonedark", (0, .2, .5), (.85, .85, 1.0)); box("stonedark", (0, .55, 1.4), (.85, .2, 1.9), top=.85)
        box("stone", (0, .1, 1.45), (.62, .42, 1.0), top=1.15); box("stone", (0, -.25, .98), (.6, .7, .28)); box("stone", (0, -.55, .55), (.55, .24, .75))
        cone("stonelight", (0, .05, 2.02), .34, .2, .22, n=7); ball("stonelight", (0, .02, 2.3), (.2, .21, .25), rot=(k * .2, 0, 0), sub=1)
        if k % 3 == 0:
            cone("stone", (0, .05, 2.48), .3, .05, .45, n=6)
        elif k % 3 == 1:
            path("stonelight", [(.13, 0, 2.45), (.4, 0, 2.75), (.34, -.05, 3.05)], .055, .02, mir=True)
        else:
            box("stone", (0, .04, 2.52), (.42, .36, .12))
        path("stone", [(.4, .1, 1.8), (.46, -.15, 1.35), (.3, -.45, 1.2)], .11, .09, mir=True)
        ball("glow_amber", (.07, -.17, 2.31), .028, sub=1, mir=True)
    for i, a in enumerate((-.12, .42, .97, 1.57, 2.17, 2.72, 3.26)):
        place(lambda: juror(i), (2.25 * math.cos(a), .15 + 2.0 * math.sin(a), .3), a - PI / 2 , 1.0)
    box("woodlight", (0, -.35, .75), (.75, .7, .12)); box("woodlight", (0, -.02, 1.35), (.75, .1, 1.3), top=.85)     # An ordinary wooden chair.
    for x in (-.32, .32):
        for y in (-.64, -.06):
            limb("wood", (x, y, .3), (x, y, .75), .045)
    limb("shaft", (0, -.35, .33), (0, -.35, 5.0), .95, .5, n=14)
    light((0, -.5, 4.4), "ffc070", 190, .12)
    def plaintiff():
        crew(left=(.75, -.3, 1.45), right=(-.3, -.2, .9), hat=False)
    place(plaintiff, (-1.15, -1.9, .2), 2.5)
    for x, y, r in ((1.9, -1.9, .22), (2.2, -1.5, .14)):
        rock(x, y, r, "stone", .2)
    for x in (.45, -.5, .2):
        box("bone", (x + .3, -1.25 + x * .3, .36), (.24, .3, .015), rot=(0, 0, x * 3))


# --- Ruins and Relics ---------------------------------------------------------

@true_size
def the_nail():
    plot("rock", 2.9, 37, "rockdark")
    def nail():
        limb("rust", (0, 0, -1), (0, 0, 6.2), .42, .62, n=8); cone("dark", (0, 0, 6.35), 1.25, 1.1, .42, n=8); cone("rust", (0, 0, 6.62), .95, .7, .16, n=8)
        for z in (1.4, 2.6, 3.8, 5.0):
            ring("dark", (0, 0, z), .55 + z * .012, .05, n=10)
    place(nail, (.1, .4, .1), 0, tilt=(-.05, .13))
    for i in range(34):                                                     # The weather goes round it.
        a = i * 2 * PI / 34
        r = R.uniform(2.0, 2.5)
        k = R.uniform(.45, .75)
        ball(("cloud", "cloudlight", "clouddark")[i % 3], (.8 + r * math.cos(a), .4 + r * math.sin(a), 5.0 + R.uniform(-.25, .3)), (k * 1.15, k * .9, k * .6), rot=(0, 0, a), sub=2)
    for i in range(8):
        a = i * PI / 4 + .2
        box("rockdark" if i % 2 else "rock", (.05 + .95 * math.cos(a), .4 + .95 * math.sin(a), .35), (.55, .75, .8), rot=(-.5 * math.sin(a), .5 * math.cos(a), a), top=.6)
    for x, y in ((-1.9, -.9), (1.9, -.8)):
        limb("woodlight", (x, y, .1), (x * .25, .2, 2.3), .06); path("canvas", [(x, y, .3), (x * 1.2, y * 1.3, .1)], .03)
    place(axeman, (-1.2, -1.7, .1), 2.6)
    cone("canvas", (1.35, -1.6, .75), .85, .04, 1.3, n=6); box("char", (1.2, -2.2, .4), (.32, .3, .6), top=.3); box("side_color", (1.35, -1.6, 1.5), (.03, .03, .5)); mesh("side_color", [(1.36, -1.6, 1.75), (1.8, -1.65, 1.62), (1.36, -1.6, 1.48)], [(0, 1, 2), (2, 1, 0)])
    lantern(.75, -2.2, .35, 35)


@true_size
def deep_cellar():
    plot("grass", 2.7, 41)
    ball("moss", (0, 1.75, .1), (2.2, 1.2, 1.9)); ball("grass", (.5, 1.8, .2), (1.7, 1.0, 1.9), sub=1)
    for s in (1, -1):
        box("stone", (.95 * s, .1, .95), (.45, .9, 1.9), top=.9); box("stonedark", (1.4 * s, .45, .6), (.6, .6, 1.2), rot=(0, .15 * s, 0), top=.8)
    box("stonelight", (0, .1, 2.0), (2.5, .95, .4), top=.92)
    box("char", (0, .35, 1.0), (1.5, .3, 1.8)); box("glow_amber", (0, .18, .62), (1.3, .05, 1.0), top=.75)
    for i in range(4):
        box("stonedark", (0, -.05 - i * .28, .42 - i * .1), (1.45, .3, .16))
    for s in (1, -1):
        box("wood", (1.05 * s, -.75, .85), (.1, .85, 1.5), rot=(0, 0, .45 * s)); box("dark", (1.05 * s, -.78, 1.25), (.13, .87, .08), rot=(0, 0, .45 * s)); box("dark", (1.05 * s, -.78, .5), (.13, .87, .08), rot=(0, 0, .45 * s))
    light((0, -.35, .9), "ffa040", 90, .3)
    box("side_color", (0, -.4, 2.0), (.8, .04, .26))
    crate(-1.75, -1.1, .1, .6, .2); crate(-1.3, -1.6, .1, .5, .6); crate(-1.7, -1.15, .7, .45, .5); limb("wood", (1.75, -1.2, .1), (1.75, -1.2, .85), .3, n=9); ring("dark", (1.75, -1.2, .3), .31, .025, n=10); ring("dark", (1.75, -1.2, .68), .31, .025, n=10)
    limb("canvas", (1.35, -1.75, .12), (1.35, -1.75, .6), .25, .15); limb("canvas", (.95, -1.95, .12), (1.0, -1.95, .55), .22, .13)
    for i in range(5):                                                      # Who is taking one in ten?
        ball("bone", (-.35 + .12 * i, -1.5 - .13 * i, .19), .035, sub=1)
    path("char", [(-.5, .15, .5), (-.45, -.1, 1.0), (-.3, -.4, .75)], .1, .07)
    for a in (-.35, 0, .35):
        path("char", [(-.3, -.4, .75), (-.28 + a * .5, -.6, .72), (-.27 + a * .6, -.72, .55)], .035, .01, n=4)
    pine(1.5, 1.9, 2.4)


@true_size
def empty_coat():
    cone("wood", (0, 0, .05), .75, .72, .1, n=12)
    # A long coat, a scarf, a hat and gloves, with nobody in any of them.
    mesh_pts = []
    for z, rx, ry in ((.42, .5, .38), (.75, .38, .3), (1.05, .28, .2), (1.35, .36, .22), (1.52, .33, .19), (1.62, .15, .12)):
        mesh_pts += [(rx * math.cos(-PI / 2 + .16 + a * (2 * PI - .32) / 11), ry * math.sin(-PI / 2 + .16 + a * (2 * PI - .32) / 11), z - (.05 * (a % 2) if z < .5 else 0)) for a in range(12)]
    f = [(r * 12 + i, r * 12 + i + 1, r * 12 + i + 13, r * 12 + i + 12) for r in range(5) for i in range(11)]
    mesh("coat", mesh_pts, f + [t[::-1] for t in f])
    cone("char", (0, 0, 1.55), .12, .13, .1, n=8)
    path("side_color", [(-.15, -.12, 1.62), (0, -.19, 1.58), (.15, -.1, 1.64), (.02, .14, 1.68), (-.15, -.02, 1.66)], .06); path("side_color", [(.05, -.2, 1.58), (.12, -.29, 1.3), (.1, -.27, 1.05)], .06, .05)
    path("coat", [(.33, 0, 1.45), (.5, -.12, 1.15), (.42, -.45, 1.02)], .12, .11); path("coat", [(-.33, 0, 1.45), (-.56, -.1, 1.25), (-.55, -.4, 1.5)], .12, .11)
    limb("char", (.42, -.45, 1.02), (.415, -.47, 1.015), .09); limb("char", (-.55, -.4, 1.5), (-.55, -.42, 1.515), .09)
    ball("brown", (.41, -.6, 1.0), (.1, .13, .08), sub=1); ball("brown", (-.55, -.5, 1.62), (.09, .1, .11), sub=1)
    limb("woodlight", (-.55, -.5, 1.35), (-.55, -.55, 2.15), .03); box("steel", (-.55, -.56, 2.15), (.16, .42, .16))
    cone("dark", (0, -.02, 1.99), .33, .31, .045, n=11); cone("dark", (0, -.02, 2.12), .2, .16, .24, n=10); cone("side_color", (0, -.02, 2.04), .205, .2, .06, n=10)
    for z in (.95, 1.12, 1.28):
        ball("brass", (.09, -.3 + (z - .9) * .1, z), .025, sub=1)
    for s in (1, -1):
        box("dark", (.18 * s, -.12, .2), (.19, .4, .16), rot=(0, 0, -.1 * s)); cone("dark", (.18 * s, .02, .34), .1, .11, .26, n=8)
    light((0, -.1, 1.8), "ffc070", 2, .05)


@true_size
def honest_bell():
    cone("stonedark", (0, 0, .15), 1.25, 1.1, .3, n=8); cone("stone", (0, 0, .38), .95, .9, .16, n=8)
    for s in (1, -1):
        path("wood", [(.75 * s, 0, .4), (.82 * s, 0, 1.4), (.62 * s, 0, 2.35), (0, 0, 2.75)], .11, .1, n=7)
    cone("brass", (0, 0, 1.55), .56, .3, .85, n=14); ball("brass", (0, 0, 1.98), (.3, .3, .2)); ring("brass", (0, 0, 1.13), .57, .06, n=16); limb("dark", (0, 0, 2.1), (0, 0, 2.7), .05)
    ring("brass", (0, 0, 1.82), .39, .035, n=16); ring("brass", (0, 0, 1.36), .5, .03, n=16)
    path("glow_amber", [(-.05, -.565, 1.12), (.06, -.525, 1.28), (-.03, -.485, 1.42), (.07, -.44, 1.58), (.02, -.4, 1.7)], .022, .012, n=4)   # Cracked, and it shines when it is right.
    ball("dark", (0, -.02, 1.02), .13, sub=1)
    box("side_color", (.0, .0, 2.95), (.1, .1, .3)); mesh("side_color", [(0, 0, 3.1), (.5, -.05, 2.97), (0, 0, 2.84)], [(0, 1, 2), (2, 1, 0)])
    def muffler():
        crew(left=(.35, -.55, 1.3), right=(-.35, -.55, 1.35), hat=False, body="brown", legs="dark")
        box("canvas", (0, -.62, 1.25), (.75, .1, .5), rot=(.2, 0, 0))
        box("dark", (0, -.17, 1.6), (.3, .06, .1))
    place(muffler, (-1.3, -.75, 0), 2.2, .95)
    light((0, -.9, 1.5), "ffc070", 12, .1)


run(__file__)
