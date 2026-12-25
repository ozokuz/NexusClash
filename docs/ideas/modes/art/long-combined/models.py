"""Models for the Long Combined page. Render with ../render.sh (see ../kit.py)."""

import sys
from contextlib import contextmanager
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import *
from kit import _finish
from mathutils import Matrix

for n_, c_ in {
    "canvas": "7e7764", "canvasdark": "6d6450", "plaster": "9a8f7a", "slate": "3d4753", "slatelight": "4c5866",
    "brick": "5e423a", "thatch": "71644a", "thatchdark": "564b36", "timber": "685646", "timberdark": "4a3d32",
    "plank": "806e5b", "grass": "4b543b", "grassdark": "3f4a30", "earth": "5b4a38", "earthdark": "3a3027",
    "dirt": "6b5e4f", "paving": "74767a", "pavingdark": "5d6066", "iron": "4a4f57", "coal": "1f2024",
    "copper": "73543f", "rival": "8e3b30", "sack": "8c8067", "skin1": "b08564", "skin2": "7a5540", "hair": "3b2a20",
    "coat1": "56604a", "coat2": "6b5444", "coat3": "4b5868", "puddle": "3c5262", "cloud": "3a424e", "cloudlight": "4d5763",
    "wetgrass": "36443a", "wetearth": "3a352f", "rain": "8fa3b4", "ember": "a0522d", "smoke": "4a4a4c", "ore": "6b4a42",
    "hay": "97865d", "concrete": "6d6f70", "clothred": "7d4b43",
}.items():
    colour(n_, c_)
GHOST["haze"] = "34353a"


# --- Helpers ------------------------------------------------------------------

@contextmanager
def at(x=0, y=0, z=0, r=0, s=1, tilt=(0, 0)):
    """Moves, turns and scales every part made inside the block."""
    before = set(bpy.data.objects)
    yield
    bpy.context.view_layer.update()
    m = (Matrix.Translation((x, y, z)) @ Matrix.Rotation(r, 4, "Z") @ Matrix.Rotation(tilt[0], 4, "X")
         @ Matrix.Rotation(tilt[1], 4, "Y") @ Matrix.Scale(s, 4))
    for o in bpy.data.objects:
        if o not in before:
            o.matrix_world = m @ o.matrix_world


LEFT = -PI / 2  # turns a front (-Y) detail to the left (-X) wall


def prism(m, loc, size, along="x"):
    """A gable: a box whose top closes to a ridge along x or y. loc is the middle of its base."""
    bpy.ops.mesh.primitive_cube_add(size=1)
    o = _finish(m, loc, (0, 0, 0))
    for v in o.data.vertices:
        up = v.co.z > 0
        kx = 0 if up and along == "y" else 1
        ky = 0 if up and along == "x" else 1
        v.co = (v.co.x * size[0] * kx, v.co.y * size[1] * ky, size[2] if up else 0)


def roof(m, x, y, z, w, d, h, t=0.12, over=0.25, along="x", ridge="timberdark", ribs=0, rib="slatelight"):
    """Two sloping slabs with a ridge beam. w is along the ridge."""
    a = math.atan2(h, d / 2)
    L = math.hypot(h, d / 2) + over
    with at(x, y, z, 0 if along == "x" else PI / 2):
        for s in (1, -1):
            cy, cz = -s * (L / 2) * math.cos(a), h - (L / 2) * math.sin(a)
            box(m, (0, cy, cz), (w + 2 * over, L, t), rot=(s * a, 0, 0))
            for i in range(1, ribs + 1):
                q = L * i / (ribs + 0.4)
                box(rib, (0, -s * q * math.cos(a), h - q * math.sin(a) + t * 0.62), (w + 2 * over + 0.02, 0.09, 0.05), rot=(s * a, 0, 0))
        limb(ridge, (-w / 2 - over, 0, h + 0.05), (w / 2 + over, 0, h + 0.05), 0.09)


def window(x, y, z, w=0.45, h=0.6, lit=True, frame="timberdark"):
    box(frame, (x, y, z), (w + 0.16, 0.1, h + 0.16))
    box("glow_amber" if lit else "black", (x, y - 0.04, z), (w, 0.06, h))
    box(frame, (x, y - 0.075, z), (0.045, 0.03, h))
    box(frame, (x, y - 0.075, z), (w, 0.03, 0.045))


def door(x, y, z, w=0.9, h=1.7, frame="timberdark", leaf=None):
    box(frame, (x, y, z + h / 2 + 0.06), (w + 0.28, 0.16, h + 0.12))
    box(leaf or "black", (x, y - 0.07, z + h / 2), (w, 0.06, h))
    if leaf:
        ball("gold", (x + w * 0.32, y - 0.12, z + h * 0.48), 0.05, sub=1)


def crate(x, y, z, s=0.55, r=0.0, m="plank"):
    with at(x, y, z, r, s):
        box(m, (0, 0, 0.5), (0.94, 0.94, 0.94))
        for a in (-0.45, 0.45):
            box("timber", (a, -0.47, 0.5), (0.13, 0.08, 1))
            box("timber", (-0.47, a, 0.5), (0.08, 0.13, 1))
        for q in (0.06, 0.94):
            box("timber", (0, -0.47, q), (1, 0.08, 0.13))
            box("timber", (-0.47, 0, q), (0.08, 1, 0.13))


def sack(x, y, z, s=0.3, m="sack", r=0.0):
    with at(x, y, z, r):
        ball(m, (0, 0, s * 0.8), (s, s * 0.8, s * 0.85), sub=1)
        cone(m, (0, 0, s * 1.65), s * 0.22, s * 0.36, s * 0.4, n=6)


def barrel(x, y, z, s=0.3, h=0.8, m="timber"):
    cone(m, (x, y, z + h * 0.25), s * 0.85, s, h * 0.5, n=10)
    cone(m, (x, y, z + h * 0.75), s, s * 0.85, h * 0.5, n=10)
    for q in (0.2, 0.8):
        ring("iron", (x, y, z + h * q), s * 0.93, 0.025, n=10)


def logs(x, y, z, L=1.4, r=0.14, rows=3, turn=0.0):
    with at(x, y, z, turn):
        for k in range(rows):
            for i in range(rows - k):
                cx = (i - (rows - k - 1) / 2) * r * 2.05
                cz = r + k * r * 1.75
                limb("bark", (cx, -L / 2, cz), (cx, L / 2, cz), r, n=7)
                limb("woodlight", (cx, -L / 2 - 0.02, cz), (cx, -L / 2, cz), r * 0.8, n=7)


def ingots(x, y, z, rows=3, turn=0.0, m="steel"):
    with at(x, y, z, turn):
        for k in range(rows):
            for i in range(rows - k):
                box(m, ((i - (rows - k - 1) / 2) * 0.24, 0, 0.07 + k * 0.13), (0.22, 0.55, 0.12), top=0.8)


def heap(m, x, y, z, r, h, seed=1, n=14):
    rnd = random.Random(seed)
    cone(m, (x, y, z + h / 2), r, r * 0.25, h, n=9)
    for _ in range(n):
        a, q = rnd.uniform(0, 2 * PI), rnd.uniform(0.1, 0.95)
        ball(m, (x + r * q * math.cos(a), y + r * q * math.sin(a), z + h * (1 - q) + 0.04), rnd.uniform(0.09, 0.17), sub=1)


def person(x, y, z=0, r=0.0, coat="coat1", left=(0.3, -0.12, 0.85), right=(-0.3, -0.12, 0.85), hat=None, skin="skin1",
           hair="hair", lean=0.0, stride=0.0, side=False, s=0.92):
    """A person about 1.75 m tall, facing -Y before the turn r. Hands are given in that space."""
    with at(x, y, z, r, s, tilt=(lean, 0)):
        for sx, st in ((1, stride), (-1, -stride)):
            limb("timberdark", (0.1 * sx, 0, 0.88), (0.12 * sx, -st, 0.12), 0.11, 0.085)
            box("coal", (0.12 * sx, -st - 0.05, 0.07), (0.16, 0.3, 0.14))
        cone(coat, (0, 0, 0.95), 0.27, 0.2, 0.42, n=8)
        box(coat, (0, 0, 1.28), (0.38, 0.25, 0.44), top=1.15)
        ring("timberdark", (0, 0, 1.06), 0.215, 0.035, n=8)
        if side:
            cone("side_color" if side is True else side, (0, 0, 1.5), 0.29, 0.13, 0.17, n=8)
        limb(skin, (0, 0, 1.48), (0, -0.01, 1.6), 0.07)
        ball(skin, (0, -0.02, 1.72), (0.13, 0.14, 0.165), sub=2)
        if hat == "hood":
            cone(coat, (0, 0.03, 1.77), 0.21, 0.04, 0.4, rot=(-0.2, 0, 0), n=7)
        elif hat == "helmet":
            cone("steel", (0, 0, 1.85), 0.18, 0.05, 0.2, n=8)
            ring("iron", (0, 0, 1.77), 0.165, 0.025, n=8)
        elif hat == "brim":
            cone("timber", (0, 0, 1.82), 0.27, 0.25, 0.04, n=9)
            cone("timber", (0, 0, 1.9), 0.16, 0.12, 0.15, n=8)
        else:
            ball(hair, (0, 0.035, 1.79), (0.145, 0.145, 0.13), sub=1)
        for sx, hand in ((1, left), (-1, right)):
            sh = (0.24 * sx, 0, 1.42)
            el = ((sh[0] + hand[0]) / 2 + 0.07 * sx, (sh[1] + hand[1]) / 2 + 0.05, (sh[2] + hand[2]) / 2 - 0.05)
            path(coat, [sh, el, hand], 0.08, 0.06)
            ball(skin, hand, 0.065, sub=1)


def robot(x, y, z=0, r=0.0, left=(0.42, -0.25, 0.75), right=(-0.42, -0.25, 0.75), eye="glow_blue", s=1.0, lean=0.0, side=True):
    """A Clanker Worker about 1.6 m tall on two tracks."""
    with at(x, y, z, r, s, tilt=(lean, 0)):
        for sx in (1, -1):
            box("iron", (0.27 * sx, 0, 0.2), (0.2, 0.78, 0.36), top=0.72)
            for q in (-0.24, 0, 0.24):
                limb("steel", (0.36 * sx, q, 0.16), (0.39 * sx, q, 0.16), 0.1, n=8)
        box("dark", (0, 0, 0.42), (0.4, 0.44, 0.2))
        box("grey", (0, 0, 0.82), (0.58, 0.44, 0.62), top=0.88)
        box("side_color" if side is True else side, (0, 0, 0.62), (0.63, 0.49, 0.11))
        box("dark", (0, -0.225, 0.9), (0.3, 0.05, 0.24))
        box(eye, (0.06, -0.255, 0.94), (0.1, 0.02, 0.05))
        box("glow_amber", (-0.07, -0.255, 0.94), (0.07, 0.02, 0.05))
        limb("dark", (0, 0, 1.1), (0, 0, 1.24), 0.09)
        box("steel", (0, -0.02, 1.36), (0.38, 0.34, 0.26), top=0.85)
        box("black", (0, -0.18, 1.37), (0.3, 0.05, 0.1))
        for sx in (1, -1):
            box(eye, (0.07 * sx, -0.21, 1.37), (0.07, 0.02, 0.05))
        limb("iron", (0.13, 0.08, 1.45), (0.13, 0.08, 1.7), 0.015, n=4)
        ball("glow_amber", (0.13, 0.08, 1.71), 0.035, sub=1)
        for sx, hand in ((1, left), (-1, right)):
            sh = (0.36 * sx, 0, 1.0)
            ball("steel", sh, 0.12, sub=1)
            path("iron", [sh, ((sh[0] + hand[0]) / 2 + 0.08 * sx, (sh[1] + hand[1]) / 2 + 0.05, (sh[2] + hand[2]) / 2 - 0.05), hand], 0.07, 0.055)
            box("steel", hand, (0.13, 0.16, 0.12))


def wheel(x, y, z, R=0.42, w=0.09, m="timber"):
    ring(m, (x, y, z), R, 0.055, (0, PI / 2, 0), 16)
    ring("iron", (x, y, z), R + 0.045, 0.02, (0, PI / 2, 0), 16)
    for a in range(4):
        t = a * PI / 4
        limb(m, (x, y + R * math.cos(t), z + R * math.sin(t)), (x, y - R * math.cos(t), z - R * math.sin(t)), 0.026, n=4)
    limb("iron", (x - w, y, z), (x + w, y, z), 0.085, n=8)


def cart(load="mixed", side="side_color", puller=True, coat="coat2", wheels=4, driver="person", lantern=True):
    """A Cart 1.3 wide and 2.4 long, heading -Y. The puller walks in front."""
    box("timber", (0, 0, 0.62), (1.05, 2.3, 0.12))
    for sx in (1, -1):
        for q in (0.8, 1.0):
            box("plank", (0.55 * sx, 0, q), (0.06, 2.3, 0.16))
        for y in (-1.05, 0, 1.05):
            box("timberdark", (0.59 * sx, y, 0.88), (0.07, 0.1, 0.52))
    box("plank", (0, 1.13, 0.88), (1.05, 0.06, 0.42))
    box("plank", (0, -1.13, 0.8), (1.05, 0.06, 0.22))
    for sx in (1, -1):
        box(side, (0.635 * sx, 0, 0.92), (0.03, 0.85, 0.36))
    for i, y in enumerate((-0.72, 0.72)):
        limb("iron", (-0.66, y, 0.44), (0.66, y, 0.44), 0.05)
        for sx in (1, -1):
            if not (wheels == 3 and i == 0 and sx == -1):
                wheel(0.72 * sx, y, 0.44, 0.4)
    if load == "mixed":
        crate(-0.24, 0.65, 0.68, 0.58, 0.1); crate(0.27, 0.6, 0.68, 0.5, -0.1)
        crate(-0.2, 0.62, 1.24, 0.42, 0.4)
        sack(-0.25, -0.1, 0.68, 0.27); sack(0.24, -0.08, 0.68, 0.28)
        barrel(-0.24, -0.72, 0.68, 0.24, 0.62); barrel(0.27, -0.7, 0.68, 0.24, 0.62)
    elif load == "logs":
        logs(0, 0, 0.68, 2.5, 0.15, 3)
        for y in (-0.6, 0.6):
            path("sack", [(-0.55, y, 0.95), (-0.25, y, 1.3), (0, y, 1.55), (0.25, y, 1.3), (0.55, y, 0.95)], 0.025, n=4)
    elif load == "coal":
        heap("coal", 0, 0.45, 0.66, 0.5, 0.6, 3); heap("coal", 0, -0.45, 0.66, 0.5, 0.5, 4)
    elif load == "ingots":
        for y in (-0.7, 0, 0.7):
            ingots(0, y, 0.68, 4)
    elif load == "sacks":
        for i, y in enumerate((-0.75, -0.2, 0.35, 0.85)):
            sack(-0.25, y, 0.68, 0.28); sack(0.25, y, 0.68, 0.28)
            if i in (1, 2):
                sack(0, y + 0.1, 1.08, 0.27)
    elif load == "ammo":
        for y in (-0.65, 0.05, 0.75):
            crate(0, y, 0.68, 0.62, 0, "iron")
            for i in range(4):
                cone("gold", (-0.2 + i * 0.13, y - 0.1, 1.4), 0.05, 0.02, 0.22, n=6)
    if lantern:
        limb("iron", (0.55, -1.13, 0.9), (0.55, -1.13, 1.75), 0.025, n=4)
        limb("iron", (0.55, -1.13, 1.75), (0.55, -1.35, 1.75), 0.02, n=4)
        ball("glow_amber", (0.55, -1.35, 1.62), 0.08, sub=1)
    for sx in (1, -1):
        limb("timber", (0.4 * sx, -1.1, 0.66), (0.36 * sx, -2.25, 0.9), 0.04)
    limb("timber", (-0.4, -2.2, 0.9), (0.4, -2.2, 0.9), 0.035)
    if puller and driver == "person":
        person(0, -1.98, 0, 0, coat, left=(0.28, -0.24, 0.98), right=(-0.28, -0.24, 0.98), lean=0.12, stride=0.22, side=side, hat="brim")
    elif puller:
        robot(0, -1.95, 0, 0, left=(0.33, -0.25, 0.9), right=(-0.33, -0.25, 0.9), side=side)


def banner(x, y, z, w=0.6, h=1.2, m="side_color"):
    box("timberdark", (x, y, z), (w + 0.16, 0.07, 0.07))
    box(m, (x, y - 0.02, z - h / 2), (w, 0.04, h))
    prism(m, (x, y - 0.02, z - h), (w, 0.04, -w * 0.4), "y")


def mast(x, y, z, h, lamp=True):
    """The signal mast every HQ keeps while it grows."""
    limb("timberdark", (x, y, z), (x, y, z + h), 0.07, 0.045)
    limb("timberdark", (x - 0.1, y, z + h - 0.12), (x + 0.95, y, z + h - 0.12), 0.03)
    box("side_color", (x + 0.52, y, z + h - 0.5), (0.8, 0.035, 0.7))
    if lamp:
        ball("glow_amber", (x, y, z + h + 0.08), 0.1, sub=1)


def chimney(x, y, z, h, s=0.4, m="brick"):
    box(m, (x, y, z + h / 2), (s, s, h))
    box("stonedark", (x, y, z + h), (s + 0.12, s + 0.12, 0.12))
    box("black", (x, y, z + h + 0.07), (s * 0.55, s * 0.55, 0.03))


def ground(w=14, d=10, top="grass", under="earthdark", seed=1, h=0.5):
    """A slab with a slightly uneven edge. Its surface is at z = h."""
    rnd = random.Random(seed)
    nx, ny = int(w * 2), int(d * 2)
    verts, faces, edge = [], [], []
    for j in range(ny + 1):
        for i in range(nx + 1):
            e = i in (0, nx) or j in (0, ny)
            k = 0.18 if e else 0.09
            verts.append((-w / 2 + i * w / nx + rnd.uniform(-k, k), -d / 2 + j * d / ny + rnd.uniform(-k, k),
                          h + (rnd.uniform(-0.09, -0.02) if e else rnd.uniform(-0.03, 0.015))))
    for j in range(ny):
        for i in range(nx):
            a = j * (nx + 1) + i
            faces += [(a, a + 1, a + nx + 2), (a, a + nx + 2, a + nx + 1)]
    edge = ([i for i in range(nx + 1)] + [(j + 1) * (nx + 1) - 1 for j in range(1, ny + 1)]
            + [ny * (nx + 1) + i for i in range(nx - 1, -1, -1)] + [j * (nx + 1) for j in range(ny - 1, 0, -1)])
    rim = [verts[i] for i in edge]
    low = [(x * 0.985 + rnd.uniform(-0.06, 0.06), y * 0.985 + rnd.uniform(-0.06, 0.06), 0) for x, y, _ in rim]
    k = len(rim)
    side = [(i, i + k, (i + 1) % k + k, (i + 1) % k) for i in range(k)]
    for m, v, f in ((top, verts, faces), (under, rim + low, side)):
        me = bpy.data.meshes.new(m)
        me.from_pydata(v, [], f)
        me.materials.append(mat(m))
        bpy.context.scene.collection.objects.link(bpy.data.objects.new(m, me))


def paved(x0, y0, x1, y1, w=1.9, z=0.5, seed=1, m="paving"):
    """A paved road of uneven stones between two points."""
    rnd = random.Random(seed)
    L = math.hypot(x1 - x0, y1 - y0)
    with at(x0, y0, z, math.atan2(y1 - y0, x1 - x0)):
        box("pavingdark", (L / 2, 0, 0.0), (L, w, 0.05))
        rows, n = 4, max(1, round(L / 0.62))
        for i in range(n):
            for j in range(rows):
                dx = (0.5 if j % 2 else 0) * 0.62
                x = (i + 0.5) * L / n + dx - 0.15
                if x < L - 0.25:
                    box(m if rnd.random() < 0.8 else "pavingdark", (x, (j - 1.5) * w / rows, 0.025 + rnd.uniform(0, 0.02)),
                        (0.56, w / rows - 0.06, 0.06), rot=(0, 0, rnd.uniform(-0.04, 0.04)))


def dirt_road(pts, w=1.9, z=0.5, seed=1, m="dirt", ruts="earth"):
    """A worn track with uneven edges and two ruts through the given points."""
    rnd = random.Random(seed)
    line = []
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        n = max(1, round(math.hypot(x1 - x0, y1 - y0) / 0.6))
        line += [(x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n) for i in range(n)]
    line.append(pts[-1])
    cols = (-0.5, -0.36, -0.22, 0, 0.22, 0.36, 0.5)
    verts, faces, ids = [], [], []
    for i, (x, y) in enumerate(line):
        (ax, ay), (bx, by) = line[max(i - 1, 0)], line[min(i + 1, len(line) - 1)]
        L = math.hypot(bx - ax, by - ay)
        nx, ny = -(by - ay) / L, (bx - ax) / L
        for c in cols:
            q = c * w + (rnd.uniform(-0.12, 0.12) if abs(c) == 0.5 else rnd.uniform(-0.03, 0.03))
            verts.append((x + nx * q, y + ny * q, z + (0.02 if abs(c) == 0.5 else 0.045)))
    k = len(cols)
    for i in range(len(line) - 1):
        for c in range(k - 1):
            a = i * k + c
            faces.append((a, a + k, a + k + 1, a + 1)); ids.append(1 if c in (1, 4) else 0)
    me = bpy.data.meshes.new("road")
    me.from_pydata(verts, [], faces)
    me.materials.append(mat(m)); me.materials.append(mat(ruts))
    for f, q in zip(me.polygons, ids):
        f.material_index = q
        if f.normal.z < 0:
            f.flip()
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("road", me))


def rock(x, y, z, s, seed=0, m="stonedark"):
    rnd = random.Random(seed)
    ball(m, (x, y, z + s * 0.3), (s * rnd.uniform(0.8, 1.2), s * rnd.uniform(0.7, 1), s * rnd.uniform(0.6, 0.9)), rot=(rnd.random(), rnd.random(), rnd.random() * 3), sub=1)


def pine(x, y, z, h=3.0, m="leafdark"):
    limb("bark", (x, y, z), (x, y, z + h * 0.35), h * 0.045)
    for k, (q, r) in enumerate(((0.36, 0.27), (0.56, 0.21), (0.76, 0.14))):
        cone(m, (x, y, z + h * (q + 0.1)), h * r, h * r * 0.18, h * 0.34, rot=(0, 0, k), n=7)


def tuft(x, y, z, m="grassdark"):
    for a in range(3):
        cone(m, (x + 0.07 * a, y + 0.05 * (a % 2), z + 0.1), 0.05, 0, 0.26, rot=(0.25 * (a - 1), 0.2 * (a - 1), 0), n=4)


def pylon_mast(h=4.6):
    """A square mast that narrows upward, with two arms of insulators."""
    for sx in (1, -1):
        for sy in (1, -1):
            limb("timber", (0.42 * sx, 0.42 * sy, 0), (0.12 * sx, 0.12 * sy, h), 0.065, 0.05, n=5)
            box("concrete", (0.42 * sx, 0.42 * sy, 0.1), (0.26, 0.26, 0.2))
    for k in range(4):
        z0, z1 = 0.25 + k * h * 0.22, 0.25 + (k + 1) * h * 0.22
        a, b = 0.42 - 0.3 * z0 / h, 0.42 - 0.3 * z1 / h
        limb("timberdark", (-a, -a, z0), (b, -b, z1), 0.03, n=4)
        limb("timberdark", (-a, a, z0), (-b, -b, z1), 0.03, n=4)
        limb("timberdark", (-b, -b, z1), (b, -b, z1), 0.03, n=4)
        limb("timberdark", (-b, b, z1), (-b, -b, z1), 0.03, n=4)
    for z, w in ((h * 0.8, 0.95), (h * 0.96, 0.7)):
        box("timber", (0, 0, z), (2 * w, 0.12, 0.12))
        for sx in (1, -1):
            for k in range(3):
                cone("glow_blue" if k == 1 else "stonelight", (w * 0.9 * sx, 0, z + 0.12 + k * 0.08), 0.085, 0.06, 0.07, n=7)
    box("side_color", (0, -0.27, h * 0.56), (0.42, 0.05, 0.5))


def wire(a, b, sag=0.35, n=6, m="coal"):
    pts = []
    for i in range(n + 1):
        t = i / n
        pts.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t - sag * 4 * t * (1 - t)))
    for p, q in zip(pts, pts[1:]):
        limb(m, p, q, 0.022, n=4)


# --- The HQ through four Tiers --------------------------------------------------

@model(3.6)
def hq_outpost():
    box("earth", (0, 0, 0.03), (5.0, 4.4, 0.06))
    with at(-0.3, 0.35, 0, PI / 2):
        box("timber", (0, 0.2, 0.16), (3.7, 2.9, 0.2))
        for i in range(7):
            box("plank", (-1.56 + i * 0.52, 0.2, 0.28), (0.48, 2.9, 0.06))
        prism("canvas", (0, 0.35, 0.3), (3.1, 2.5, 1.95))
        roof("canvas", 0, 0.35, 0.72, 3.0, 2.2, 1.58, 0.07, 0.35, ribs=2, rib="canvasdark")
        with at(0, 0.35):
            for x in (-1.62, 1.62):
                limb("timber", (x, 0, 0.2), (x, 0, 2.3), 0.07)
                limb("timber", (x, -1.0, 0.3), (x, 0, 2.1), 0.05); limb("timber", (x, 1.0, 0.3), (x, 0, 2.1), 0.05)
        with at(-1.56, 0.35, 0.3, LEFT):
            box("black", (0, 0.0, 0.62), (0.75, 0.06, 1.24), top=0.7)
            box("canvasdark", (0.5, -0.06, 0.62), (0.28, 0.06, 1.3), rot=(0, 0.2, 0))
            box("canvasdark", (-0.5, -0.06, 0.62), (0.28, 0.06, 1.3), rot=(0, -0.2, 0))
    for y in (-0.8, 1.6):
        limb("sack", (-1.6, y, 0.85), (-2.25, y - 0.1, 0.05), 0.018, n=4)
        limb("timber", (-2.2, y - 0.1, 0), (-2.33, y - 0.1, 0.22), 0.035)
    mast(1.75, 1.2, 0.2, 3.3)
    crate(1.35, -1.55, 0.05, 0.62, 0.2); crate(1.9, -1.35, 0.05, 0.55, -0.1); crate(1.45, -1.5, 0.67, 0.45, 0.6)
    barrel(2.15, -0.6, 0.05); sack(0.95, -1.75, 0.05, 0.25)
    logs(2.1, 0.45, 0.05, 1.3, 0.13, 3)
    for a in range(7):
        t = a * 2 * PI / 7
        ball("stonedark", (-1.3 + 0.33 * math.cos(t), -1.65 + 0.33 * math.sin(t), 0.08), 0.1, sub=1)
    for t in (0.2, 2.2, 4.3):
        limb("bark", (-1.3 + 0.25 * math.cos(t), -1.65 + 0.25 * math.sin(t), 0.08), (-1.3, -1.65, 0.36), 0.05)
    cone("glow_amber", (-1.3, -1.65, 0.28), 0.13, 0, 0.42, n=5)
    person(0.35, -1.75, 0.05, -0.6, "coat3", side=True, hat="brim", right=(-0.25, -0.35, 1.0))


@model(4.9)
def hq_settlement():
    box("earth", (0, 0, 0.03), (6.6, 5.0, 0.06))
    box("stonedark", (0, 0.3, 0.28), (4.6, 3.3, 0.5))
    for i in range(9):
        box("stone", (-2.05 + i * 0.52, -1.37, 0.2 + 0.2 * (i % 2)), (0.46, 0.08, 0.2))
    box("plaster", (0, 0.3, 1.45), (4.3, 3.0, 1.9))
    for x in (-2.12, -0.75, 0.75, 2.12):
        box("timber", (x, -1.22, 1.45), (0.16, 0.12, 1.95))
    for z in (0.58, 1.5, 2.35):
        box("timber", (0, -1.22, z), (4.4, 0.1, 0.13))
        box("timber", (-2.17, 0.3, z), (0.1, 3.0, 0.13))
    for y in (-1.15, 0.3, 1.75):
        box("timber", (-2.17, y, 1.45), (0.12, 0.16, 1.95))
    prism("plaster", (0, 0.3, 2.4), (4.2, 3.0, 1.35))
    roof("slate", 0, 0.3, 2.38, 4.3, 3.0, 1.45, 0.13, 0.4, ribs=4)
    with at(-2.2, 0.3, 0, LEFT):
        for s in (-1, 1):
            limb("timber", (1.3 * s, 0.02, 2.42), (0, 0.02, 3.6), 0.06)
        window(-0.75, 0.03, 1.55); window(0.75, 0.03, 1.55); window(0, 0.02, 2.95, 0.4, 0.45)
    window(-1.42, -1.23, 1.6); window(1.42, -1.23, 1.6)
    door(0, -1.24, 0.5, 0.95, 1.55)
    for k in range(3):
        box("stone", (0, -1.55 - k * 0.24, 0.42 - k * 0.15), (1.5, 0.3, 0.15))
    for x in (-0.78, 0.78):
        limb("timber", (x, -1.95, 0), (x, -1.95, 2.1), 0.07)
    box("slatelight", (0, -1.65, 2.2), (1.95, 1.0, 0.1), rot=(0.3, 0, 0))
    chimney(1.35, 0.95, 2.6, 1.7)
    # The tent of the Outpost lives on as a store
    box("plank", (2.95, 0.5, 0.14), (1.4, 2.3, 0.12))
    box("canvas", (2.85, 0.5, 1.55), (1.6, 2.4, 0.08), rot=(0, 0.5, 0))
    for y in (-0.6, 1.6):
        limb("timber", (3.45, y, 0), (3.45, y, 1.25), 0.06)
    crate(2.75, -0.2, 0.2, 0.6, 0.1); crate(2.85, 0.5, 0.2, 0.6); crate(2.75, 0.1, 0.8, 0.45, 0.3); barrel(3.3, -0.65, 0.05)
    # Bell and mast
    for x in (-2.95, -2.25):
        limb("timber", (x, -1.8, 0), (x, -1.8, 1.75), 0.07)
    box("timber", (-2.6, -1.8, 1.78), (1.0, 0.16, 0.14))
    cone("copper", (-2.6, -1.8, 1.42), 0.24, 0.1, 0.36, n=9); ball("iron", (-2.6, -1.8, 1.22), 0.06, sub=1)
    mast(-1.6, 0.3, 3.6, 1.7)
    banner(0, -2.0, 2.05, 0.6, 0.35)
    person(1.15, -2.15, 0.05, -0.5, "coat3", side=True, hat="brim"); sack(1.75, -2.0, 0.05); sack(2.15, -1.8, 0.05, 0.27)


def clock(x, y, z, r=0.42):
    limb("stonelight", (x, y, z), (x, y - 0.07, z), r, n=14)
    ring("copper", (x, y - 0.06, z), r, 0.05, (PI / 2, 0, 0), 14)
    limb("coal", (x, y - 0.1, z), (x, y - 0.1, z + r * 0.7), 0.025, n=4)
    limb("coal", (x, y - 0.1, z), (x + r * 0.45, y - 0.1, z - r * 0.2), 0.025, n=4)


def hoist(x, y, z, reach=1.3, h=1.9):
    """A small loading crane that reaches toward -Y."""
    limb("timber", (x, y, z), (x, y, z + h), 0.09)
    limb("timber", (x, y, z + h - 0.05), (x, y - reach, z + h + 0.25), 0.07)
    limb("timber", (x, y, z + h * 0.55), (x, y - reach * 0.6, z + h + 0.1), 0.05)
    limb("sack", (x, y - reach, z + h + 0.25), (x, y - reach, z + h - 0.45), 0.02, n=4)
    crate(x, y - reach, z + h - 1.0, 0.55, 0.3)


@model(7.4)
def hq_town():
    box("pavingdark", (0, 0, 0.05), (8.6, 6.0, 0.1))
    for i in range(14):
        for j in range(3):
            box("paving", (-4.0 + i * 0.61, -2.75 + j * 0.42, 0.1), (0.55, 0.36, 0.05))
    # Main hall
    box("stonedark", (0.3, 0.6, 0.4), (5.2, 3.6, 0.7))
    box("stone", (0.3, 0.6, 2.3), (5.0, 3.4, 3.2))
    for x in (-2.2, 2.8):
        for k in range(5):
            box("stonelight", (x, -1.1, 0.95 + k * 0.62), (0.34 if k % 2 else 0.5, 0.12, 0.3))
    box("stonedark", (0.3, -1.12, 2.28), (5.1, 0.14, 0.16)); box("stonedark", (0.3, 0.6, 3.92), (5.3, 3.7, 0.18))
    prism("stone", (0.3, 0.6, 3.95), (4.9, 3.3, 1.5))
    roof("slate", 0.3, 0.6, 3.95, 4.8, 3.4, 1.6, 0.14, 0.35, ribs=5)
    for x in (-0.2, 1.05, 2.2):
        window(x, -1.13, 3.1, 0.5, 0.85, frame="stonedark")
    for x in (1.05, 2.2):
        window(x, -1.13, 1.55, 0.5, 0.75, frame="stonedark")
    with at(-2.2, 0.6, 0, LEFT):
        for y in (-0.7, 0.9):
            window(y, 0.0, 3.1, 0.45, 0.8, frame="stonedark"); window(y, 0.0, 1.55, 0.45, 0.7, frame="stonedark")
    # Clock tower on the corner
    box("stonedark", (-1.6, -1.0, 0.45), (1.9, 1.7, 0.8))
    box("stone", (-1.6, -1.0, 3.0), (1.6, 1.45, 4.6))
    box("stonelight", (-1.6, -1.0, 4.35), (1.75, 1.6, 0.16)); box("stonedark", (-1.6, -1.0, 5.4), (1.85, 1.7, 0.2))
    clock(-1.6, -1.74, 4.85)
    with at(-2.41, -1.0, 0, LEFT):
        clock(0, 0, 4.85); window(0, 0, 3.2, 0.35, 0.8, frame="stonedark")
    for sx in (-1, 1):
        for sy in (-1, 1):
            limb("timber", (-1.6 + 0.62 * sx, -1.0 + 0.55 * sy, 5.4), (-1.6 + 0.62 * sx, -1.0 + 0.55 * sy, 6.2), 0.08)
    cone("copper", (-1.6, -1.0, 5.85), 0.33, 0.14, 0.5, n=9)
    box("slate", (-1.6, -1.0, 6.65), (1.9, 1.75, 0.95), top=0.08)
    mast(-1.6, -1.0, 6.9, 1.5)
    door(-1.6, -1.75, 0.35, 0.95, 1.7, "stonelight")
    banner(-1.6, -1.8, 3.75, 0.62, 1.15)
    for k in range(2):
        box("stonelight", (-1.6, -2.0 - k * 0.28, 0.28 - k * 0.13), (1.6, 0.34, 0.16))
    # Store wing with a loading bay, in the timber of the old hall
    box("stonedark", (3.75, 0.4, 0.3), (2.1, 2.7, 0.5)); box("plaster", (3.75, 0.7, 1.5), (1.9, 2.0, 1.95))
    for x in (2.95, 4.62):
        box("timber", (x, -0.32, 1.5), (0.15, 0.12, 1.95))
    box("timber", (3.78, -0.32, 2.4), (1.9, 0.12, 0.14))
    box("black", (3.78, -0.32, 1.3), (1.2, 0.08, 1.45))
    box("slatelight", (3.8, 0.55, 2.75), (2.3, 2.7, 0.12), rot=(0.28, 0, 0))
    hoist(2.95, -0.65, 0.5, 1.0, 1.9)
    crate(3.6, -0.6, 0.55, 0.55, 0.1); crate(4.25, -0.55, 0.55, 0.55); crate(3.95, -0.6, 1.1, 0.42, 0.4); ingots(3.8, -1.5, 0.1, 3, 0.3)
    barrel(4.55, -1.35, 0.1)
    chimney(1.8, 1.2, 4.6, 1.5); chimney(0.4, 1.3, 4.7, 1.3)
    person(-0.2, -2.35, 0.1, 0.5, "coat3", side=True); person(0.45, -2.15, 0.1, -0.7, "coat2", hat="brim")


@model(10.5)
def hq_capital():
    box("pavingdark", (0, 0, 0.05), (12.4, 7.8, 0.1))
    for i in range(19):
        for j in range(3):
            box("paving", (-5.8 + i * 0.64, -3.6 + j * 0.45, 0.1), (0.58, 0.39, 0.05))
    # Wings
    for s in (-1, 1):
        x = 3.7 * s
        box("stonedark", (x, 0.6, 0.45), (3.8, 3.7, 0.8)); box("stone", (x, 0.6, 2.4), (3.6, 3.5, 3.2))
        box("stonelight", (x, 0.6, 4.02), (3.9, 3.8, 0.18)); box("stonedark", (x, -1.17, 2.35), (3.7, 0.12, 0.14))
        prism("stone", (x, 0.6, 4.1), (3.5, 3.4, 1.25))
        roof("slate", x, 0.6, 4.1, 3.4, 3.5, 1.35, 0.14, 0.3, ribs=4)
        for k in range(3):
            window(x - 1.05 + k * 1.05, -1.18, 3.15, 0.5, 0.85, frame="stonedark"); window(x - 1.05 + k * 1.05, -1.18, 1.5, 0.5, 0.8, frame="stonedark")
        for q in (-1.65, 1.65):
            box("stonelight", (x + q, -1.2, 2.4), (0.24, 0.16, 3.2))
        chimney(x + 0.9 * s, 1.3, 4.9, 1.2)
    with at(-5.52, 0.6, 0, LEFT):
        for y in (-1.0, 0, 1.0):
            window(y, 0, 3.15, 0.45, 0.8, frame="stonedark"); window(y, 0, 1.5, 0.45, 0.75, frame="stonedark")
    # Middle block with columns
    box("stonedark", (0, 0.2, 0.55), (4.4, 4.6, 1.0)); box("stone", (0, 0.4, 3.2), (4.1, 4.0, 4.4))
    for k in range(5):
        box("stonelight", (0, -2.2 - k * 0.27, 0.9 - k * 0.19), (3.6 + k * 0.12, 0.34, 0.2))
    for x in (-1.65, -0.75, 0.75, 1.65):
        cone("stonelight", (x, -1.95, 2.65), 0.24, 0.19, 3.2, n=10)
        box("stonedark", (x, -1.95, 1.08), (0.6, 0.6, 0.16)); box("stonelight", (x, -1.95, 4.3), (0.58, 0.58, 0.16))
    box("stonelight", (0, -1.7, 4.58), (4.4, 1.3, 0.4)); prism("stone", (0, -1.75, 4.78), (4.4, 1.2, 1.1), "y")
    ring("copper", (0, -2.36, 5.1), 0.26, 0.05, (PI / 2, 0, 0), 12)
    box("side_color", (0, -2.34, 5.1), (0.3, 0.05, 0.3), rot=(0, PI / 4, 0))
    door(0, -1.62, 1.05, 1.2, 2.3, "stonedark")
    for x in (-1.2, 1.2):
        banner(x, -1.68, 4.2, 0.5, 2.1)
    box("stonelight", (0, 0.4, 5.5), (4.4, 4.2, 0.2))
    # Tower
    box("stone", (0, 0.7, 6.6), (2.3, 2.3, 2.2)); box("stonelight", (0, 0.7, 7.75), (2.6, 2.6, 0.18))
    clock(0, -0.48, 6.75, 0.62)
    with at(-1.16, 0.7, 0, LEFT):
        clock(0, 0, 6.75, 0.62)
    for a in range(8):
        t = a * PI / 4 + PI / 8
        limb("stonelight", (0.92 * math.cos(t), 0.7 + 0.92 * math.sin(t), 7.8), (0.92 * math.cos(t), 0.7 + 0.92 * math.sin(t), 8.75), 0.1)
    cone("glow_amber", (0, 0.7, 8.2), 0.34, 0.26, 0.6, n=8)
    cone("stonelight", (0, 0.7, 8.83), 1.2, 1.2, 0.16, n=8); cone("copper", (0, 0.7, 9.25), 1.1, 0.7, 0.7, n=8); cone("copper", (0, 0.7, 9.85), 0.7, 0.1, 0.5, n=8)
    mast(0, 0.7, 10.0, 1.9)
    # Rail-bed siding with a loaded wagon
    with at(5.0, -2.45):
        for k in range(7):
            box("timberdark", (-1.6 + k * 0.42, 0, 0.14), (0.2, 1.0, 0.08))
        for y in (-0.33, 0.33):
            box("steel", (-0.35, y, 0.21), (3.0, 0.07, 0.08))
        box("iron", (-0.4, 0, 0.52), (1.7, 0.85, 0.16))
        for x in (-0.95, 0.15):
            for y in (-0.4, 0.4):
                limb("iron", (x, y - 0.05, 0.4), (x, y + 0.05, 0.4), 0.2, n=10)
        crate(-0.85, 0, 0.6, 0.6, 0.05); crate(-0.15, 0, 0.6, 0.6, -0.05); crate(-0.5, 0, 1.2, 0.5, 0.2)
    for x in (-2.6, 2.6):
        limb("iron", (x, -3.1, 0.1), (x, -3.1, 2.1), 0.05); box("glow_amber", (x, -3.1, 2.2), (0.2, 0.2, 0.26)); box("iron", (x, -3.1, 2.37), (0.3, 0.3, 0.08), top=0.4)
    person(-1.0, -3.35, 0.1, 0.5, "coat3", side=True); person(-0.4, -3.2, 0.1, -0.7, "coat2", hat="brim"); person(-4.4, -2.7, 0.1, 0.9, "coat1", hat="hood")


# --- Hauling, power and buildings -------------------------------------------------

@model(1.95)
def cart_loaded():
    cart("mixed")


@model(4.2)
def depot():
    box("earth", (0, 0, 0.03), (6.2, 4.6, 0.06))
    for x in (-2.0, 0, 2.0):
        for y in (-0.8, 1.4):
            box("stonedark", (x, y, 0.25), (0.45, 0.45, 0.45))
    box("timber", (0, 0.3, 0.5), (4.8, 3.0, 0.14))
    for i in range(10):
        box("plank", (-2.16 + i * 0.48, 0.3, 0.6), (0.44, 3.0, 0.06))
    for x in (-2.1, 0, 2.1):
        limb("timber", (x, -1.0, 0.6), (x, -1.0, 2.5), 0.09); limb("timber", (x, 1.6, 0.6), (x, 1.6, 2.5), 0.09)
        limb("timberdark", (x, -1.0, 2.0), (x + (0.4 if x < 2 else -0.4), -1.0, 2.28), 0.045)
    box("timber", (0, -0.98, 2.3), (4.6, 0.14, 0.14)); box("timber", (0, 1.55, 2.3), (4.6, 0.14, 0.14))
    box("timberdark", (0, 1.68, 1.5), (4.3, 0.06, 1.75))
    roof("slate", 0, 0.3, 2.5, 4.6, 2.7, 1.05, 0.12, 0.4, ribs=3)
    prism("timberdark", (-2.15, 0.3, 2.5), (0.08, 2.5, 0.95))
    # Shelves, one Good each
    for z in (1.2, 1.85):
        box("plank", (0, 1.15, z), (4.1, 0.75, 0.06))
    for x in (-1.7, -1.1):
        crate(x, 1.15, 0.63, 0.5); crate(x, 1.1, 1.23, 0.45, 0.1)
    for x in (-0.35, 0.05, 0.45):
        sack(x, 1.05, 0.63, 0.22); sack(x, 1.05, 1.23, 0.2)
    for x in (1.2, 1.75):
        barrel(x, 1.05, 0.63, 0.22, 0.52); ingots(x, 1.05, 1.23, 2)
    crate(-1.5, -0.4, 0.63, 0.62, 0.1); crate(-0.85, -0.35, 0.63, 0.55, -0.1); crate(-1.25, -0.35, 1.25, 0.48, 0.3)
    logs(1.35, -0.1, 0.63, 1.5, 0.14, 3); sack(0.35, -0.5, 0.63, 0.27); sack(0.7, -0.2, 0.63, 0.27)
    # Ramp, crane and sign
    box("plank", (0.1, -1.75, 0.3), (1.2, 1.5, 0.08), rot=(0.4, 0, 0))
    hoist(-2.55, -0.9, 0.05, 1.05, 2.3)
    box("side_color", (-1.35, -1.24, 0.42), (1.3, 0.05, 0.42)); box("side_color", (1.65, -1.24, 0.42), (1.2, 0.05, 0.42))
    for x in (-1.7, -1.35, -1.0, 1.35, 1.65, 1.95):
        box("bone", (x, -1.28, 0.42), (0.18, 0.03, 0.18))
    person(0.1, -1.85, 0.33, 0, "coat1", left=(0.22, -0.4, 1.05), right=(-0.22, -0.4, 1.05), stride=0.15, side=True)
    crate(0.1, -2.3, 1.22, 0.42)
    person(1.7, -1.75, 0.05, 0.7, "coat2", hat="brim", right=(-0.2, -0.3, 1.15)); box("bone", (1.5, -2.02, 1.12), (0.26, 0.05, 0.32), rot=(-0.5, 0, 0.7))
    crate(2.4, -1.3, 0.05, 0.55, 0.3)


def generator():
    """A boiler with a firebox, a flywheel and a chimney. 4 wide, 2.4 deep."""
    box("concrete", (0, 0, 0.12), (4.0, 2.5, 0.24))
    limb("iron", (-0.95, 0.1, 1.15), (1.05, 0.1, 1.15), 0.78, n=12)
    for x in (-0.7, 0.05, 0.8):
        limb("copper", (x - 0.05, 0.1, 1.15), (x + 0.05, 0.1, 1.15), 0.81, n=12)
    limb("dark", (-1.05, 0.1, 1.15), (-0.95, 0.1, 1.15), 0.7, n=12)
    box("iron", (-0.4, 0.1, 0.42), (0.3, 1.2, 0.45)); box("iron", (0.7, 0.1, 0.42), (0.3, 1.2, 0.45))
    box("brick", (-1.4, 0.1, 0.8), (0.75, 1.5, 1.15)); box("stonedark", (-1.4, 0.1, 1.42), (0.88, 1.6, 0.14))
    with at(-1.79, 0.1, 0, LEFT):
        box("iron", (0, 0, 0.75), (0.75, 0.08, 0.68)); box("glow_red", (0, -0.03, 0.75), (0.55, 0.06, 0.46)); box("glow_amber", (0, -0.05, 0.65), (0.4, 0.06, 0.2))
        for q in (-0.18, 0, 0.18):
            box("iron", (q, -0.09, 0.75), (0.05, 0.03, 0.48))
    limb("brick", (-1.4, 0.35, 1.4), (-1.4, 0.35, 3.6), 0.36, 0.26, n=9); limb("stonedark", (-1.4, 0.35, 3.55), (-1.4, 0.35, 3.72), 0.34, n=9)
    for k, (dx, s) in enumerate(((0, 0.26), (0.25, 0.34), (0.62, 0.42))):
        ball("haze", (-1.4 + dx, 0.4, 3.95 + k * 0.32), (s, s * 0.85, s * 0.75), sub=1)
    # Flywheel and dynamo
    ring("iron", (0.35, -0.92, 1.05), 0.72, 0.085, (PI / 2, 0, 0), 18)
    for a in range(3):
        t = a * PI / 3
        limb("iron", (0.35 + 0.7 * math.cos(t), -0.92, 1.05 + 0.7 * math.sin(t)), (0.35 - 0.7 * math.cos(t), -0.92, 1.05 - 0.7 * math.sin(t)), 0.045, n=4)
    limb("steel", (0.35, -1.05, 1.05), (0.35, -0.6, 1.05), 0.11, n=8)
    limb("steel", (0.8, -0.95, 1.2), (1.5, -0.95, 0.75), 0.05); box("dark", (1.55, -0.8, 0.55), (0.55, 0.7, 0.62)); ring("copper", (1.55, -1.17, 0.58), 0.2, 0.06, (PI / 2, 0, 0), 10)
    box("side_color", (1.55, -0.8, 0.92), (0.6, 0.75, 0.12))
    limb("steel", (0.3, 0.1, 1.9), (0.3, 0.1, 2.25), 0.16, n=8); ball("steel", (0.3, 0.1, 2.28), 0.17, sub=1)
    path("copper", [(0.75, 0.1, 1.85), (0.75, 0.1, 2.25), (1.55, 0.1, 2.25), (1.55, 0.1, 0.4)], 0.07)
    limb("timber", (1.75, 0.7, 0.2), (1.75, 0.7, 2.6), 0.07)
    cone("stonelight", (1.75, 0.7, 2.68), 0.09, 0.06, 0.16, n=7)


@model(5.2)
def power():
    with at(-1.0, 0.2):
        generator()
        box("plank", (-0.9, -1.55, 0.25), (1.35, 0.08, 0.5)); box("plank", (-1.55, -1.2, 0.25), (0.08, 0.7, 0.5)); box("plank", (-0.25, -1.2, 0.25), (0.08, 0.7, 0.5))
        heap("coal", -0.9, -1.15, 0.05, 0.6, 0.5, 5)
    with at(2.6, -0.1):
        pylon_mast(4.7)
    wire((0.75, 0.9, 2.72), (1.8, -0.1, 3.9), 0.3)
    wire((3.45, -0.1, 3.9), (4.9, 0.8, 3.7), 0.15, 3); wire((3.2, -0.1, 4.65), (4.7, 0.85, 4.4), 0.15, 3)
    person(-3.35, -0.55, 0, 1.9, "coat2", left=(0.15, -0.5, 0.95), right=(-0.2, -0.3, 0.8), lean=0.12, skin="skin2")
    limb("timber", (-3.55, -0.35, 1.0), (-2.95, -0.55, 0.45), 0.025); box("steel", (-2.88, -0.57, 0.4), (0.26, 0.24, 0.05), rot=(0, 0.5, 0))


@model(3.5)
def charging_station():
    box("concrete", (0, 0, 0.1), (5.2, 3.2, 0.2)); box("dark", (0, -1.55, 0.12), (5.2, 0.12, 0.14))
    for k in range(9):
        box("gold" if k % 2 else "coal", (-2.4 + k * 0.6, -1.6, 0.16), (0.5, 0.08, 0.1), rot=(0, 0, 0))
    box("grey", (0, 1.05, 1.45), (4.7, 0.8, 2.5)); box("iron", (0, 1.05, 2.75), (4.9, 1.0, 0.16))
    box("side_color", (0, 0.62, 2.42), (4.5, 0.06, 0.3))
    for x in (-2.2, 0, 2.2):
        box("iron", (x, 0.6, 1.35), (0.2, 0.16, 2.3))
    box("slate", (0, -0.05, 2.95), (5.0, 2.3, 0.1), rot=(0.12, 0, 0))
    for x in (-2.35, 2.35):
        limb("iron", (x, -1.0, 0.2), (x, -1.0, 2.85), 0.06)
    for x in (-1.15, 1.15):
        cone("iron", (x, -0.4, 0.25), 0.78, 0.7, 0.12, n=12); ring("glow_blue", (x, -0.4, 0.32), 0.6, 0.035, n=16)
        box("dark", (x, 0.6, 1.4), (1.1, 0.1, 1.2))
        for k in range(5):
            box("glow_blue" if k < (4 if x < 0 else 2) else "black", (x + 0.38, 0.53, 0.98 + k * 0.2), (0.16, 0.04, 0.12))
        ring("copper", (x - 0.2, 0.52, 1.5), 0.24, 0.05, (PI / 2, 0, 0), 12); limb("glow_amber", (x - 0.2, 0.55, 1.5), (x - 0.2, 0.48, 1.5), 0.1, n=8)
    robot(-1.15, -0.4, 0.31, 0.25)
    path("coal", [(-1.35, 0.52, 1.5), (-1.6, 0.2, 1.75), (-1.5, -0.05, 1.5), (-1.25, -0.12, 1.25)], 0.045)
    path("coal", [(0.95, 0.52, 1.5), (0.8, 0.3, 1.2), (0.85, 0.25, 0.7), (1.3, 0.1, 0.45)], 0.045); box("steel", (1.38, 0.05, 0.42), (0.2, 0.16, 0.14))
    # Banks of storage cells and the feed from the network
    for k in range(3):
        limb("copper", (2.95, -0.5 + k * 0.55, 0.05), (2.95, -0.5 + k * 0.55, 1.15), 0.23, n=9); limb("dark", (2.95, -0.5 + k * 0.55, 1.15), (2.95, -0.5 + k * 0.55, 1.3), 0.14, n=8)
    box("concrete", (2.95, 0.05, 0.08), (0.75, 2.0, 0.16)); path("coal", [(2.95, 0.6, 1.3), (2.8, 0.9, 1.9), (2.3, 1.05, 2.2)], 0.04)
    robot(1.55, -2.35, 0, 0.9 + PI / 2, eye="glow_red", lean=0.1, left=(0.4, -0.05, 0.5), right=(-0.4, -0.05, 0.5))


@model(4.4)
def granary():
    box("earth", (0, 0, 0.03), (5.6, 4.6, 0.06))
    for x in (-1.6, 0, 1.6):
        for y in (-0.9, 1.3):
            cone("stone", (x, y, 0.35), 0.26, 0.17, 0.7, n=7); cone("stonelight", (x, y, 0.76), 0.42, 0.32, 0.14, n=9)
    box("timberdark", (0, 0.2, 0.92), (4.2, 3.0, 0.18))
    box("timber", (0, 0.2, 1.9), (3.8, 2.6, 1.8), top=1.06)
    for i in range(13):
        box("plank" if i % 3 else "timberdark", (-1.86 + i * 0.31, -1.16, 1.9), (0.25, 0.06, 1.75), rot=(0.03, 0, 0))
    for i in range(9):
        box("plank" if i % 3 else "timberdark", (-1.98, -0.95 + i * 0.29, 1.9), (0.06, 0.24, 1.75))
    prism("timberdark", (0, 0.2, 2.78), (3.9, 2.7, 1.4))
    roof("thatch", 0, 0.2, 2.75, 3.9, 2.8, 1.5, 0.26, 0.45, ridge="thatchdark", ribs=4, rib="thatchdark")
    door(0, -1.2, 1.0, 0.95, 1.3); box("plank", (-0.75, -1.45, 1.65), (0.08, 0.6, 1.25)); box("hay", (0, -1.17, 1.22), (0.85, 0.12, 0.45), top=0.8)
    for k in range(5):
        box("timber", (0, -1.55 - k * 0.24, 0.9 - k * 0.19), (1.15, 0.22, 0.07))
    for s in (-1, 1):
        limb("timberdark", (0.55 * s, -1.4, 0.9), (0.55 * s, -2.6, 0.05), 0.05)
    with at(-2.02, 0.2, 0, LEFT):
        box("black", (0, 0, 3.35), (0.5, 0.06, 0.5)); limb("timber", (0, 0.2, 3.85), (0, -0.75, 3.85), 0.06); limb("sack", (0, -0.65, 3.85), (0, -0.65, 2.65), 0.02, n=4)
        sack(0, -0.65, 2.0, 0.3)
    box("side_color", (1.25, -1.24, 2.1), (0.62, 0.05, 0.75)); limb("hay", (1.25, -1.29, 1.85), (1.25, -1.29, 2.35), 0.03)
    for k in range(3):
        for s in (-1, 1):
            limb("hay", (1.25, -1.29, 2.0 + k * 0.1), (1.25 + 0.14 * s, -1.29, 2.13 + k * 0.1), 0.028, n=4)
    sack(1.2, -1.75, 0.05, 0.32); sack(1.75, -1.6, 0.05, 0.32); sack(1.5, -1.65, 0.5, 0.3); sack(1.25, -2.25, 0.05, 0.28, r=0.5)
    person(0.05, -1.95, 0.55, PI, "coat1", side=True, left=(0.15, -0.2, 1.45), right=(-0.3, -0.1, 0.9)); sack(-0.15, -1.75, 1.75, 0.27)
    # The cat is on the payroll
    ball("dark", (-1.0, -2.05, 0.2), (0.13, 0.2, 0.17), sub=1); ball("dark", (-1.0, -2.25, 0.4), 0.11, sub=1); cone("dark", (-0.94, -2.25, 0.51), 0.04, 0, 0.09, n=4); cone("dark", (-1.06, -2.25, 0.51), 0.04, 0, 0.09, n=4)
    path("dark", [(-1.0, -1.87, 0.1), (-0.8, -1.78, 0.12), (-0.68, -1.95, 0.14)], 0.035)


def bunker(sod="grass", lit=True):
    """A half-buried vault, 5 wide and 4.5 deep, with its door toward -Y."""
    with at(0, 0.4):
        limb("stonedark", (0, -1.7, 0.1), (0, 1.9, 0.1), 2.1, n=16)
        limb(sod, (0, -1.35, 0.12), (0, 1.95, 0.12), 2.28, n=16)
        for y in (-0.6, 0.3, 1.2):
            limb("stone", (0, y - 0.09, 0.12), (0, y + 0.09, 0.12), 2.34, n=16)
    box("stone", (0, -1.4, 1.05), (3.0, 0.5, 2.1), top=0.94)
    for k in range(4):
        for s in (-1, 1):
            box("stonelight" if k % 2 else "stonedark", (1.02 * s, -1.68, 0.3 + k * 0.5), (0.5 if k % 2 else 0.36, 0.1, 0.36))
    box("stonedark", (0, -1.7, 2.02), (1.7, 0.16, 0.32))
    box("glow_amber" if lit else "black", (0, -1.67, 0.92), (1.15, 0.05, 1.75)); box("timberdark", (0, -1.66, 0.92), (1.35, 0.03, 1.9))
    with at(-0.62, -1.72, 0, -1.9):
        box("timber", (0.62, 0, 0.95), (1.2, 0.14, 1.8))
        for z in (0.45, 1.4):
            box("iron", (0.62, -0.09, z), (1.15, 0.05, 0.12))
        ring("iron", (1.0, -0.12, 0.95), 0.12, 0.03, (PI / 2, 0, 0), 9)
    box("side_color", (0, -1.8, 2.02), (0.95, 0.05, 0.2))


@model(3.1)
def shelter():
    box("earth", (0, 0, 0.03), (6.2, 6.0, 0.06)); bunker()
    limb("iron", (0.9, 1.2, 2.0), (0.9, 1.2, 3.0), 0.13, n=8); cone("iron", (0.9, 1.2, 3.12), 0.27, 0.05, 0.16, n=8)
    limb("iron", (-0.7, 0.6, 2.0), (-0.7, 0.6, 2.7), 0.1, n=8); path("iron", [(-0.7, 0.6, 2.7), (-0.7, 0.35, 2.8), (-0.7, 0.2, 2.65)], 0.1)
    for s in (-1, 1):
        for k in range(3):
            for i in range(3 - k):
                ball("sack", ((1.75 + i * 0.44 + k * 0.2) * s, -1.95, 0.17 + k * 0.24), (0.27, 0.19, 0.14), sub=1)
    limb("timber", (1.35, -2.35, 0), (1.35, -2.35, 2.2), 0.07); limb("timber", (1.35, -2.35, 2.1), (1.85, -2.35, 2.1), 0.05); cone("copper", (1.72, -2.35, 1.85), 0.19, 0.08, 0.3, n=9)
    limb("sack", (1.72, -2.35, 1.7), (1.72, -2.35, 1.2), 0.018, n=4)
    barrel(-1.55, -2.5, 0.05); crate(-2.2, -2.45, 0.05, 0.55, 0.2)
    for i in range(5):
        tuft(-1.4 + i * 0.7, 0.3 + 0.5 * (i % 3), 2.32 - 0.18 * abs(i - 2), "leafdark")
    person(0.35, -2.35, 0.05, PI + 0.3, "coat3", hat="hood", left=(0.35, -0.2, 1.3), side=True)
    person(-0.45, -2.75, 0.05, PI - 0.2, "coat2", lean=0.12, stride=0.22, left=(0.2, -0.35, 1.1), right=(-0.2, -0.35, 1.1)); sack(-0.4, -2.35, 1.05, 0.22)


@model(5.9)
def watchtower():
    for sx in (-1, 1):
        for sy in (-1, 1):
            box("stonedark", (1.05 * sx, 1.05 * sy, 0.14), (0.45, 0.45, 0.28)); limb("timber", (1.05 * sx, 1.05 * sy, 0.2), (0.7 * sx, 0.7 * sy, 3.6), 0.1, 0.08)
    for k in range(3):
        z0, z1 = 0.35 + k * 1.05, 1.4 + k * 1.05
        a, b = 1.05 - 0.1 * z0, 1.05 - 0.1 * z1
        for p, q in (((-a, -a), (b, -b)), ((a, -a), (-b, -b)), ((-a, a), (-b, -b)), ((-a, -a), (-b, b))):
            limb("timberdark", (*p, z0), (*q, z1), 0.04, n=4)
        limb("timber", (-b, -b, z1), (b, -b, z1), 0.05); limb("timber", (-b, b, z1), (-b, -b, z1), 0.05)
    box("plank", (0, 0, 3.65), (2.2, 2.2, 0.14))
    for sx in (-1, 1):
        for sy in (-1, 1):
            limb("timber", (0.95 * sx, 0.95 * sy, 3.7), (0.95 * sx, 0.95 * sy, 5.75), 0.06)
    for q in (3.95, 4.2):
        box("plank", (0, -1.02, q), (2.1, 0.06, 0.18)); box("plank", (-1.02, 0, q), (0.06, 2.1, 0.18)); box("plank", (1.02, 0, q), (0.06, 2.1, 0.18))
    box("side_color", (0, -1.07, 4.08), (0.7, 0.04, 0.5))
    box("slate", (0, 0, 6.1), (2.5, 2.5, 0.8), top=0.05); limb("iron", (0, 0, 6.45), (0, 0, 6.95), 0.03)
    person(-0.35, -0.6, 3.72, -0.5, "coat3", hat="hood", left=(0.12, -0.32, 1.65), right=(-0.12, -0.32, 1.65), side=True); limb("copper", (-0.2, -1.0, 5.25), (0.0, -1.36, 5.28), 0.05, 0.07)
    limb("iron", (0.55, -0.75, 3.7), (0.55, -0.75, 4.55), 0.05); limb("dark", (0.55, -0.6, 4.68), (0.55, -0.95, 4.68), 0.2, 0.24, n=10); limb("glow_amber", (0.55, -0.95, 4.68), (0.55, -0.99, 4.68), 0.2, n=10)
    for s in (-1, 1):
        limb("timber", (0.25 * s, -1.85, 0), (0.25 * s, -1.05, 3.65), 0.045)
    for k in range(9):
        limb("timber", (-0.25, -1.77 + k * 0.083, 0.35 + k * 0.37), (0.25, -1.77 + k * 0.083, 0.35 + k * 0.37), 0.03, n=4)
    sack(1.25, -1.35, 0, 0.26); crate(-1.6, -1.2, 0, 0.5, 0.2)


@model(3.7)
def market_post():
    box("pavingdark", (0, 0, 0.05), (6.0, 4.4, 0.1))
    for i in range(9):
        for j in range(3):
            box("paving", (-2.65 + i * 0.66, -1.85 + j * 0.5, 0.1), (0.6, 0.44, 0.05))
    # Office
    box("stonedark", (1.4, 1.0, 0.3), (2.6, 1.9, 0.5)); box("plaster", (1.4, 1.0, 1.4), (2.4, 1.7, 1.8))
    for x in (0.25, 1.4, 2.55):
        box("timber", (x, 0.14, 1.4), (0.13, 0.1, 1.8))
    roof("slate", 1.4, 1.0, 2.3, 2.4, 1.8, 0.95, 0.12, 0.3, ribs=2); prism("plaster", (1.4, 1.0, 2.3), (2.3, 1.7, 0.85))
    window(2.0, 0.13, 1.5, 0.5, 0.6); door(0.85, 0.12, 0.45, 0.7, 1.45)
    # Awning and counter
    for x in (-2.5, -0.1):
        limb("timber", (x, -0.75, 0.1), (x, -0.75, 2.05), 0.06); limb("timber", (x, 1.1, 0.1), (x, 1.1, 2.55), 0.06)
    for i in range(6):
        box("side_color" if i % 2 else "canvas", (-2.3 + i * 0.4, 0.15, 2.4), (0.4, 2.2, 0.06), rot=(0.25, 0, 0))
    box("plank", (-1.3, -0.55, 0.98), (2.5, 0.7, 0.1)); box("timber", (-1.3, -0.5, 0.53), (2.3, 0.5, 0.85))
    limb("copper", (-1.3, -0.6, 1.03), (-1.3, -0.6, 1.75), 0.035); limb("copper", (-1.8, -0.6, 1.76), (-0.8, -0.6, 1.62), 0.025)
    for x, z in ((-1.8, 1.4), (-0.8, 1.26)):
        cone("copper", (x, -0.6, z), 0.1, 0.22, 0.08, n=9)
        for q in (-0.18, 0.18):
            limb("copper", (x + q, -0.6, z), (x, -0.6, z + 0.36), 0.01, n=3)
    ingots(-1.8, -0.6, 1.44, 1); sack(-0.8, -0.6, 1.28, 0.15)
    crate(-2.15, 0.6, 0.1, 0.6); crate(-1.5, 0.65, 0.1, 0.6, 0.1); barrel(-0.75, 0.6, 0.1); crate(-2.1, 0.6, 0.7, 0.45, 0.2)
    person(-1.3, 0.05, 0.1, 0, "coat1", side=True, left=(0.35, -0.4, 1.12))
    person(-1.55, -1.5, 0.1, PI, "clothred", hat="brim", left=(0.3, -0.45, 1.15)); person(-0.7, -1.65, 0.1, PI + 0.4, "coat3", hat="hood")
    # Two flags: ours and the visitor's
    limb("timberdark", (2.7, -1.2, 0), (2.7, -1.2, 3.4), 0.05); box("side_color", (2.35, -1.2, 3.05), (0.65, 0.03, 0.5)); box("clothred", (2.35, -1.2, 2.4), (0.65, 0.03, 0.5))
    box("timber", (1.55, -0.9, 0.95), (0.95, 0.07, 1.2)); box("coal", (1.55, -0.95, 1.05), (0.82, 0.03, 0.85))
    for k in range(4):
        box("bone", (1.4 + 0.05 * (k % 2), -0.975, 1.33 - k * 0.18), (0.42 - 0.08 * (k % 2), 0.01, 0.04)); box("glow_green" if k != 2 else "glow_red", (1.83, -0.975, 1.33 - k * 0.18), (0.07, 0.01, 0.07))


@model(12.0)
def nexus_wonder():
    for k, (r, h) in enumerate(((5.2, 0.45), (4.4, 0.45), (3.5, 0.5))):
        cone("stonedark" if k % 2 else "stone", (0, 0, 0.225 + k * 0.45), r, r - 0.18, h, n=12)
    for a in range(12):
        t = a * PI / 6
        box("stonelight", (4.72 * math.cos(t), 4.72 * math.sin(t), 0.55), (0.35, 0.7, 0.35), rot=(0, 0, t))
    zc, R = 6.6, 4.1
    # The ring stands across the view, built from twelve plates with a Core in each joint
    for a in range(12):
        t0, t1 = a * PI / 6 + 0.13, (a + 1) * PI / 6 - 0.13
        pts = [(R * math.sin(t0 + (t1 - t0) * k / 3), 0, zc + R * math.cos(t0 + (t1 - t0) * k / 3)) for k in range(4)]
        for p, q in zip(pts, pts[1:]):
            limb("stone", p, q, 0.52, n=6)
        for p in (pts[0], pts[-1]):
            d = Vector((p[0], 0, p[2] - zc)).normalized()
            limb("copper", Vector(p) - d.cross(Vector((0, 1, 0))) * 0.06, Vector(p) + d.cross(Vector((0, 1, 0))) * 0.06, 0.62, n=6)
        t = a * PI / 6
        done = a not in (1, 2)
        p = (R * math.sin(t), 0, zc + R * math.cos(t))
        if done:
            ball("glow_violet", p, 0.42, sub=1)
        else:
            limb("iron", (p[0], -0.1, p[2]), (p[0], 0.1, p[2]), 0.4, n=8)
        box("side_color" if a % 3 == 0 else "slate", (R * 1.0 * math.sin(t + PI / 12), -0.5, zc + R * math.cos(t + PI / 12)), (0.5, 0.12, 0.9), rot=(0, t + PI / 12, 0))
    # Buttresses
    for s in (-1, 1):
        limb("stonedark", (4.4 * s, 0.2, 0.9), (3.0 * s, 0, 3.6), 0.75, 0.5, n=6)
        limb("stone", (3.4 * s, 1.9, 0.9), (2.6 * s, 0.3, 3.0), 0.4, 0.3, n=6); limb("stone", (3.4 * s, -1.9, 0.9), (2.6 * s, -0.3, 3.0), 0.4, 0.3, n=6)
    box("stonedark", (0, 0, 1.85), (3.6, 2.2, 1.0), top=0.8)
    # The heart
    shard("glow_blue", (0, 0, zc), 0.95, 4.2, n=6)
    ring("copper", (0, 0, zc - 0.1), 1.6, 0.09, (0.35, 0.15, 0), 20); ring("steel", (0, 0, zc + 0.15), 2.05, 0.07, (-0.3, -0.35, 0), 22)
    for a in range(5):
        t = a * 2 * PI / 5 + 0.3
        shard("glow_violet", (2.35 * math.cos(t), 0.7 * math.sin(t), zc + 0.5 * math.sin(2 * t)), 0.14, 0.7)
    cone("copper", (0, 0, 2.55), 0.9, 0.5, 0.45, n=9); cone("glow_blue", (0, 0, 2.82), 0.42, 0.3, 0.12, n=9)
    # Feeds for Mana and power, steps
    for s in (-1, 1):
        path("copper", [(1.3 * s, -0.9, 1.9), (1.7 * s, -2.2, 1.5), (2.2 * s, -3.4, 1.05), (2.7 * s, -4.4, 0.5), (3.0 * s, -5.1, 0.2)], 0.16)
        limb("iron", (3.0 * s, -5.1, 0), (3.0 * s, -5.1, 0.75), 0.4, n=9); cone("glow_violet", (3.0 * s, -5.1, 0.78), 0.3, 0.26, 0.08, n=9)
    for k in range(7):
        box("stonelight", (0, -3.3 - k * 0.32, 1.28 - k * 0.19), (1.7, 0.36, 0.2))
    # Scaffold at the two empty sockets
    for x in (2.6, 4.2):
        for y in (-0.9, 0.9):
            limb("timber", (x, y, 1.0 if x < 3 else 0.6), (x, y, 10.6), 0.07)
    for z in (4.0, 6.4, 8.8, 10.3):
        box("plank", (3.4, 0 if z != 8.8 else -0.75, z), (1.9, 2.0 if z > 9 else 0.6, 0.09)); limb("timber", (2.6, -0.9, z), (4.2, -0.9, z), 0.05)
        limb("timberdark", (2.6, -0.9, z - 2.2), (4.2, -0.9, z), 0.04)
    limb("timber", (3.4, 0, 10.3), (3.4, 0, 11.7), 0.08); limb("timber", (3.6, 0, 11.6), (1.7, -0.3, 11.9), 0.07); limb("sack", (1.8, -0.3, 11.88), (1.8, -0.3, 11.2), 0.02, n=4)
    person(3.2, -0.75, 8.85, 0.4, "coat2", hat="brim"); person(0.3, -5.75, 0, PI, "coat3", side=True, left=(0.35, -0.2, 1.5)); person(-0.9, -5.5, 0, PI - 0.5, "coat1", hat="hood")
    ball("glow_violet", (1.8, -0.3, 10.95), 0.34, sub=1)


# --- Dioramas ---------------------------------------------------------------------

@scene
def road_jam():
    Z = 0.5
    ground(14.5, 10.5, "grass", seed=4)
    paved(-7.1, -0.4, 7.1, -0.4, 2.0, Z, 1); paved(0.6, -5.1, 0.6, 5.1, 2.0, Z, 2)
    # Depot and workshop at the back
    with at(-4.6, 3.4, Z, 0.0, 0.85):
        box("timber", (0, 0.2, 0.25), (4.4, 2.4, 0.3))
        for x in (-2, 0, 2):
            limb("timber", (x, -0.85, 0.3), (x, -0.85, 2.1), 0.08)
        box("timberdark", (0, 1.25, 1.2), (4.2, 0.08, 1.8)); roof("slate", 0, 0.2, 2.1, 4.3, 2.3, 0.95, 0.12, 0.35, ribs=3)
        prism("timberdark", (-2.05, 0.2, 2.1), (0.08, 2.1, 0.85))
        box("side_color", (0, -0.95, 1.95), (1.4, 0.05, 0.35))
        for x in (-1.6, -1.0, 0.5, 1.2):
            crate(x, 0.1, 0.4, 0.55, x); 
        crate(-1.3, 0.1, 0.95, 0.5, 0.2); crate(0.85, 0.1, 0.95, 0.5); sack(-0.2, -0.3, 0.4)
    with at(4.6, 3.3, Z, 0, 0.9):
        box("stonedark", (0, 0.3, 0.25), (3.6, 2.6, 0.5)); box("brick", (0, 0.3, 1.4), (3.4, 2.4, 1.9)); prism("brick", (0, 0.3, 2.3), (3.3, 2.3, 1.0)); roof("slate", 0, 0.3, 2.3, 3.4, 2.4, 1.1, 0.12, 0.3, ribs=3)
        window(-1.0, -0.92, 1.5, 0.5, 0.65, lit=False); window(1.0, -0.92, 1.5, 0.5, 0.65, lit=False); door(0, -0.94, 0.45, 0.95, 1.5)
        chimney(1.0, 0.8, 2.4, 1.9)
        person(-0.75, -1.5, 0, 0.5, "coat3", left=(0.25, 0.02, 1.0), right=(-0.25, 0.02, 1.0))
    # The jam: every arm is full and the middle is blocked
    with at(0.45, -0.5, Z + 0.05, 1.25):
        cart("logs", puller=False, wheels=3)
    wheel_at = (-0.95, -1.75)
    with at(*wheel_at, Z + 0.1, 0.3, 1, tilt=(0, PI / 2 - 0.12)):
        wheel(0, 0, 0, 0.4)
    with at(-1.05, -0.2, Z + 0.05):
        limb("bark", (-0.3, 0.2, 0.15), (0.35, 0.95, 0.15), 0.15, n=7)
    person(-0.4, -1.55, Z + 0.05, 2.3, "coat2", side=True, hat="brim", left=(0.35, 0.0, 1.75), right=(-0.12, -0.12, 1.75))
    with at(-3.6, 0.1, Z + 0.05, PI / 2):
        cart("sacks", coat="coat1")
    with at(-6.0, 0.05, Z + 0.05, PI / 2):
        cart("coal", puller=False, lantern=False)
    with at(4.5, -0.85, Z + 0.05, -PI / 2):
        cart("ingots", driver="robot")
    with at(0.65, 3.1, Z + 0.05, 0):
        cart("mixed", coat="coat3")
    with at(0.55, -4.0, Z + 0.05, PI):
        cart("ammo", coat="coat2", lantern=False)
    # The argument
    person(-1.55, -2.35, Z, 2.5, "clothred", left=(0.35, -0.5, 1.45), right=(-0.3, -0.3, 1.3), side=True); person(-2.45, -2.05, Z, 1.7, "coat1", left=(0.4, -0.3, 1.6), right=(-0.4, -0.25, 1.55), hat="brim")
    # Signpost
    limb("timber", (2.15, 1.05, Z), (2.15, 1.05, Z + 2.3), 0.06); box("plank", (2.4, 1.0, Z + 2.05), (0.95, 0.06, 0.24)); box("plank", (1.95, 1.0, Z + 1.72), (0.95, 0.06, 0.24)); box("side_color", (2.15, 0.97, Z + 1.4), (0.36, 0.05, 0.3))
    for i, (x, y) in enumerate(((-6.4, -3.6), (-4.4, -4.3), (3.3, -3.4), (5.6, -4.0), (-2.6, 1.9), (6.5, 1.3), (2.6, -4.7), (-5.2, -2.0))):
        tuft(x, y, Z); 
        if i % 2:
            rock(x + 0.5, y + 0.3, Z, 0.25, i)
    pine(-6.6, 4.5, Z, 3.4); pine(-1.3, 4.6, Z, 2.8); pine(6.8, 4.5, Z, 3.0); pine(2.4, 4.7, Z, 2.5)


@scene
def storm_shelter():
    Z = 0.5
    ground(14.5, 10.5, "wetgrass", seed=8)
    dirt_road([(-7, -2.6), (-2.5, -2.3), (0.4, -1.2)], 1.7, Z, 2, "wetearth", "earthdark"); dirt_road([(-2.5, -2.3), (2.5, -3.2), (7, -3.0)], 1.7, Z, 3, "wetearth", "earthdark")
    for x, y, a, b in ((-4.4, -3.9, 0.9, 0.45), (3.2, -2.6, 1.0, 0.4), (-0.8, -3.6, 0.7, 0.35), (5.6, -0.6, 0.8, 0.5), (-5.9, -1.3, 0.6, 0.3)):
        ball("puddle", (x, y, Z), (a, b, 0.05), sub=2)
    with at(1.2, 1.2, Z, -0.25, 1.05):
        bunker("grassdark")
        limb("iron", (0.9, 1.2, 2.0), (0.9, 1.2, 3.0), 0.13, n=8); cone("iron", (0.9, 1.2, 3.12), 0.27, 0.05, 0.16, n=8)
        box("hay", (0.05, -2.3, 0.045), (1.3, 0.95, 0.02), top=1.0)
        person(0.85, -2.05, 0, 0.2, "coat3", hat="hood", side=True, left=(0.35, -0.35, 1.75), right=(-0.4, -0.35, 1.2)); ball("glow_amber", (1.2, -2.42, 1.75), 0.12, sub=1)
        person(-0.15, -1.95, 0, PI, "coat2", hat="hood", lean=0.1, stride=0.2)
    # Runners
    person(-1.0, -1.6, Z + 0.03, 2.2, "coat1", hat="hood", lean=0.28, stride=0.36, left=(0.3, -0.45, 1.2), right=(-0.3, 0.3, 1.0))
    person(-2.4, -2.2, Z + 0.03, 1.9, "clothred", hat="hood", lean=0.28, stride=-0.36, left=(0.22, -0.4, 1.1), right=(-0.22, -0.4, 1.1)); sack(-2.05, -2.05, Z + 1.1, 0.24)
    person(-3.6, -2.6, Z + 0.03, 1.85, "coat3", hat="hood", lean=0.3, stride=0.38, left=(0.25, -0.4, 1.1), right=(-0.35, -0.35, 1.0)); person(-3.35, -3.05, Z + 0.03, 1.8, "coat2", hat="hood", lean=0.25, stride=-0.25, s=0.6)
    # The Cart nobody had time for, half covered
    with at(4.2, -2.3, Z + 0.03, 1.9):
        cart("sacks", puller=False, lantern=False)
        box("canvas", (0, 0.25, 1.6), (1.4, 2.0, 0.07), rot=(0.05, 0.08, 0)); box("canvas", (0.72, 0.25, 1.3), (0.06, 2.0, 0.62), rot=(0, 0.15, 0))
    # Houses with shuttered windows, one lit
    for hx, hy, r, lit in ((-4.6, 2.7, 0.12, True), (5.2, 3.0, -0.1, False)):
        with at(hx, hy, Z, r):
            box("stonedark", (0, 0, 0.2), (2.9, 2.4, 0.4)); box("plaster", (0, 0, 1.15), (2.7, 2.2, 1.6)); prism("plaster", (0, 0, 1.95), (2.6, 2.1, 1.05)); roof("slate", 0, 0, 1.95, 2.7, 2.2, 1.15, 0.12, 0.35, ribs=3)
            for x in (-1.3, -0.4, 0.45, 1.3):
                box("timber", (x, -1.12, 1.15), (0.12, 0.08, 1.6))
            door(0.02, -1.12, 0.35, 0.65, 1.3, leaf="timber")
            for x in (-0.85, 0.87):
                window(x, -1.12, 1.25, 0.42, 0.5, lit=lit)
                if not lit:
                    box("timber", (x, -1.22, 1.25), (0.5, 0.04, 0.6))
            box("side_color", (0.02, -1.2, 1.82), (0.5, 0.04, 0.2)); chimney(0.8, 0.4, 2.3, 1.2, 0.36)
    # A Pylon takes the lightning
    with at(-1.7, 3.9, Z):
        pylon_mast(4.4)
    path("glow_blue", [(-1.7, 3.9, Z + 4.4), (-1.35, 3.9, Z + 4.9), (-1.85, 3.9, Z + 5.2), (-1.35, 3.9, Z + 5.8), (-1.6, 3.9, Z + 6.0), (-1.2, 3.9, Z + 6.5)], 0.06, 0.09, n=4)
    path("glow_blue", [(-1.85, 3.9, Z + 5.2), (-2.4, 3.9, Z + 5.0), (-2.6, 3.9, Z + 4.6)], 0.04, 0.02, n=4)
    rnd = random.Random(5)
    for i in range(30):
        x = -6.6 + i * 0.46
        s = rnd.uniform(0.7, 1.15) * (1 - 0.35 * abs(x) / 7)
        ball("cloud" if i % 3 else "cloudlight", (x, 4.1 + rnd.uniform(-0.6, 0.8), Z + 6.6 + rnd.uniform(-0.25, 0.45)), (s * 1.25, s, s * 0.6), sub=1)
    for i in range(170):
        x, y, z = rnd.uniform(-7, 7), rnd.uniform(-4.6, 5), rnd.uniform(0.3, 5.6)
        if y < 0:
            z *= 0.6
        L = rnd.uniform(0.35, 0.7)
        limb("rain", (x, y, Z + z), (x - 0.22 * L, y, Z + z + L), 0.009, n=3)
    for x, y, h, t in ((-6.6, 4.3, 3.4, 0.16), (-6.7, 0.9, 2.6, 0.18), (6.8, 4.4, 3.2, 0.16), (3.4, 4.6, 3.0, 0.15)):
        with at(x, y, Z, 0, 1, tilt=(0, t)):
            pine(0, 0, 0, h, "grassdark")
    for i, (x, y) in enumerate(((-6.2, -4.2), (1.6, -4.4), (6.2, -4.3), (-5.2, 0.4), (3.0, -0.9))):
        tuft(x, y, Z); rock(x + 0.45, y + 0.2, Z, 0.22, i)


def guard(x, y, z, r, side="side_color", step=0.1):
    """A fighter with a tall shield and a spear."""
    with at(x, y, z, r):
        person(0, 0, 0, 0, "coat3", hat="helmet", side=side, left=(0.28, -0.42, 1.1), right=(-0.35, -0.25, 1.15), stride=step)
        box("iron", (0.2, -0.5, 0.92), (0.66, 0.05, 1.05)); box(side, (0.2, -0.54, 0.92), (0.56, 0.05, 0.95)); box("steel", (0.2, -0.58, 0.92), (0.1, 0.04, 0.7))
        limb("timber", (-0.33, 0.55, 0.75), (-0.33, -1.15, 1.32), 0.027); cone("steel", (-0.33, -1.25, 1.355), 0.06, 0, 0.26, rot=(PI / 2 - 0.32, 0, 0), n=4)


def raider(x, y, z, r, step=0.3, torch=False, skin="skin2"):
    """A rival fighter with an axe, or a torch."""
    with at(x, y, z, r):
        person(0, 0, 0, 0, "coat2", hat="hood", side="rival", skin=skin, lean=0.16, stride=step, left=(0.38, -0.35, 1.0), right=(-0.38, -0.3, 1.72))
        limb("timber", (-0.36, -0.2, 1.4), (-0.4, -0.62, 2.05), 0.028)
        if torch:
            ball("glow_amber", (-0.41, -0.7, 2.18), (0.1, 0.1, 0.17), sub=1); ball("glow_red", (-0.41, -0.66, 2.1), 0.1, sub=1)
        else:
            box("steel", (-0.4, -0.72, 1.98), (0.05, 0.34, 0.26), rot=(0.55, 0, 0), top=0.7)


@scene
def supply_raid():
    Z = 0.5
    ground(14.5, 10.5, "grass", seed=12)
    pts = [(-7.0, -1.9), (-2.4, -1.5), (2.4, 0.4), (7.0, 1.1)]
    dirt_road(pts, 2.0, Z, 4)
    # First Cart on its side and burning
    with at(-3.6, -1.75, Z + 0.62, PI / 2 + 3.1, 1, tilt=(0, 1.35)):
        with at(0, 0, -0.62):
            cart("none", puller=False, lantern=False)
    for x, y, r in ((-4.5, -2.9, 0.4), (-3.5, -3.15, 1.0), (-2.6, -2.75, 0.2)):
        crate(x, y, Z, 0.55, r)
    sack(-3.05, -2.75, Z, 0.27, r=0.6); sack(-4.05, -3.35, Z, 0.27); crate(-3.4, -3.1, Z + 0.55, 0.4, 0.3)
    for x, y, h, m in ((-3.9, -1.5, 1.0, "glow_amber"), (-3.45, -1.45, 1.35, "glow_red"), (-3.1, -1.5, 0.95, "glow_amber"), (-3.65, -1.7, 0.7, "glow_amber"), (-4.2, -1.5, 0.75, "glow_red")):
        cone(m, (x, y, Z + 0.95 + h / 2), 0.2, 0, h, n=5)
    for k in range(7):
        ball("haze", (-3.3 + 0.5 * k, -1.0 + 0.3 * k, Z + 2.5 + k * 0.42), (0.28 + 0.12 * k, 0.26 + 0.08 * k, 0.2 + 0.075 * k), rot=(0, 0, k), sub=2)
    # Second Cart stopped, third turning back
    with at(0.9, 0.05, Z + 0.05, -PI / 2 + 0.38):
        cart("ammo", coat="coat1", puller=False)
    person(1.6, 1.5, Z, 2.6, "coat1", side=True, hat="brim", lean=0.25, stride=0.35, left=(0.3, -0.4, 1.4), right=(-0.3, 0.2, 1.2))
    with at(5.0, 1.0, Z + 0.05, PI / 2 + 0.1):
        cart("sacks", coat="coat2")
    # The line of Guards between raiders and the Ammo
    for x, y, r in ((-1.55, -2.0, -1.0), (-1.75, -0.95, -1.35), (-1.6, 0.1, -1.6)):
        guard(x, y, Z, r)
    # Raiders
    raider(-3.05, -0.35, Z, 1.6); raider(-3.3, 0.75, Z, 1.35, -0.3); raider(-2.75, -3.75, Z, 2.3, torch=True); raider(-5.6, -2.5, Z, 1.8, 0.2, torch=True, skin="skin1"); raider(-4.7, 0.35, Z, 1.4)
    with at(-5.9, -0.2, Z, -1.0):
        person(0, 0, 0, 0, "coat2", hat="hood", side="rival", stride=0.3, left=(0.25, -0.4, 1.15), right=(-0.25, -0.4, 1.15)); crate(0, -0.55, 0.95, 0.45)
    # A cut Pylon line
    with at(-0.6, 3.2, Z, 0.5, 0.85, tilt=(0, -1.2)):
        pylon_mast(4.2)
    with at(4.0, 3.9, Z, 0, 0.9):
        pylon_mast(4.4)
    path("coal", [(3.2, 3.9, Z + 3.4), (2.3, 3.8, Z + 2.0), (1.5, 3.6, Z + 0.7), (0.5, 3.4, Z + 0.1)], 0.025, n=4); wire((4.75, 3.9, Z + 3.4), (7.0, 4.3, Z + 3.5), 0.25, 4)
    ball("glow_blue", (0.5, 3.4, Z + 0.12), 0.09, sub=1)
    # Rocks the raiders hid behind
    for i, (x, y, s) in enumerate(((-5.8, 2.6, 1.3), (-4.6, 3.3, 1.0), (-6.4, 3.8, 1.5), (-3.4, 3.9, 0.7), (-6.7, 1.3, 0.6))):
        rock(x, y, Z, s, i + 20, "stone" if i % 2 else "stonedark")
    pine(-4.9, 4.5, Z, 3.6); pine(-6.8, 4.7, Z, 3.0); pine(-2.4, 4.6, Z, 2.7); pine(6.6, 3.2, Z, 3.1); pine(1.9, 4.7, Z, 2.6)
    for x, y in ((2.8, -2.4), (4.6, -3.4), (0.6, -3.7), (6.2, -1.6), (-6.3, -4.2), (3.0, 2.6), (1.4, -4.6)):
        tuft(x, y, Z)
    rock(3.6, -3.0, Z, 0.4, 3); rock(6.0, -4.0, Z, 0.5, 5)
    limb("timber", (2.5, -1.2, Z), (2.5, -1.2, Z + 1.5), 0.05); box("plank", (2.5, -1.25, Z + 1.35), (0.85, 0.05, 0.26))


run(__file__)
