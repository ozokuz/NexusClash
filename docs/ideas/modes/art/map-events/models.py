"""Props, characters and dioramas for map-events.md. Render with ../render.sh."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import kit
from kit import *

for n, c in {"grass": "4d5540", "dirt": "5b4a3a", "mud": "463b31", "sand": "8b7a5c", "road": "6c6a66", "rock": "57595c",
             "rockdark": "3d3f44", "ash": "3a3737", "brass": "80683d", "iron": "4a4d52", "hide": "6a5443", "hidelight": "8a7256",
             "worm": "7a5a50", "wormlight": "9c7d6b", "fungus": "8c6f63", "fungusin": "6b4448", "moth": "8d8270", "mothdark": "5d5348",
             "rival": "7d3b3a", "ochre": "8a6a34", "coat": "4c4a52", "olive": "565a3c", "plum": "54404f", "snow": "a9adad",
             "wheat": "927b45", "slate": "50585f", "crystal": "5b4d80", "pine": "4b5b3a", "pinedark": "32453a", "oak": "586339", "oakdark": "3f5038"}.items():
    colour(n, c)


# --- Helpers

def put(fn, loc=(0, 0, 0), turn=0.0, k=1.0):
    """Builds fn at the origin, then moves all its parts together."""
    before = set(bpy.data.objects)
    fn()
    bpy.context.view_layer.update()
    c, s = math.cos(turn), math.sin(turn)
    for o in set(bpy.data.objects) - before:
        for v in o.data.vertices:
            p = o.matrix_world @ v.co
            v.co = (loc[0] + k * (p.x * c - p.y * s), loc[1] + k * (p.x * s + p.y * c), loc[2] + k * p.z)
        o.location = o.rotation_euler = (0, 0, 0)
        o.scale = (1, 1, 1)
    kit._necks.clear()


def guy(x, y, z=0.0, turn=0.0, body="cloth", legs="brown", skin="skin", left=(0.42, -0.2, 0.85), right=(-0.42, -0.2, 0.85),
        k=0.92, hat=None, robe=False, sash=None, extra=None):
    def fn():
        human(skin, body, legs, left, right, w=0.95, head=0.165, hz=1.66, robe=robe)
        if hat:
            cone(hat, (0, 0, 1.76), 0.3, 0.28, 0.04, n=9)
            cone(hat, (0, 0, 1.84), 0.18, 0.13, 0.15, n=8)
        else:
            ball("bark", (0, 0.03, 1.74), (0.17, 0.17, 0.13), sub=1)
        if sash:
            box(sash, (0, 0, 1.0), (0.46, 0.34, 0.13))
            box(sash, (0, -0.2, 1.2), (0.13, 0.03, 0.44), rot=(-0.06, 0, 0))
        if extra:
            extra()
    put(fn, (x, y, z), turn, k)


def loft(m, rings):
    """A closed skin through rings of points, with both ends capped."""
    n = len(rings[0])
    v = [Vector(p) for r in rings for p in r]
    f = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(len(rings) - 1) for j in range(n)]
    f += [tuple(range(n))[::-1], tuple(range(len(v) - n, len(v)))]
    me = bpy.data.meshes.new("loft")
    me.from_pydata(v, [], f)
    o = bpy.data.objects.new("loft", me)
    bpy.context.scene.collection.objects.link(o)
    me.materials.append(mat(m))
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode="OBJECT")


def hull(m, L, W, z0, z1, rake=0.75, sheer=0.0):
    def outline(l, w, z):
        return [(-l / 2, 0, z + sheer), (-l * 0.36, -w * 0.42, z + sheer * 0.3), (-l * 0.15, -w / 2, z), (l * 0.2, -w / 2, z), (l * 0.4, -w * 0.4, z + sheer * 0.3), (l / 2, 0, z + sheer),
                (l * 0.4, w * 0.4, z + sheer * 0.3), (l * 0.2, w / 2, z), (-l * 0.15, w / 2, z), (-l * 0.36, w * 0.42, z + sheer * 0.3)]
    loft(m, [outline(L * rake, W * 0.72, z0), outline(L, W, z1)])


def terrain(w, d, h, m, nx=22, ny=15, seed=1, edge=0.25):
    """Ground with a rough edge. h(x, y) is the height, m a material or m(x, y, z)."""
    rnd = random.Random(seed)
    g = []
    for j in range(ny + 1):
        for i in range(nx + 1):
            x, y = (i / nx - 0.5) * w, (j / ny - 0.5) * d
            if i in (0, nx): x += rnd.uniform(-edge, edge)
            if j in (0, ny): y += rnd.uniform(-edge, edge)
            if 0 < i < nx: x += rnd.uniform(-0.12, 0.12)
            if 0 < j < ny: y += rnd.uniform(-0.12, 0.12)
            g.append(Vector((x, y, max(0.1, h(x, y) + rnd.uniform(-0.05, 0.05)))))
    fs = {}
    at = lambda i, j: j * (nx + 1) + i
    for j in range(ny):
        for i in range(nx):
            q = (at(i, j), at(i + 1, j), at(i + 1, j + 1), at(i, j + 1))
            for t in ((q[0], q[1], q[2]), (q[0], q[2], q[3])):
                c = sum((g[k] for k in t), Vector()) / 3
                fs.setdefault(m if isinstance(m, str) else m(c.x, c.y, c.z), []).append([g[k] for k in t])
    rim = [at(i, 0) for i in range(nx + 1)] + [at(nx, j) for j in range(1, ny + 1)] + [at(i, ny) for i in range(nx - 1, -1, -1)] + [at(0, j) for j in range(ny - 1, 0, -1)]
    side = "dirt" if isinstance(m, str) and m in ("grass", "mud") else "rock"
    for a, b in zip(rim, rim[1:] + rim[:1]):
        p, q = g[a], g[b]
        fs.setdefault(side, []).append([Vector((p.x, p.y, 0)), Vector((q.x, q.y, 0)), q, p])
    for name, faces in fs.items():
        me = bpy.data.meshes.new("ground")
        vs, ids = [], []
        for f in faces:
            ids.append(tuple(range(len(vs), len(vs) + len(f)))); vs += f
        me.from_pydata(vs, [], ids)
        o = bpy.data.objects.new("ground", me)
        bpy.context.scene.collection.objects.link(o)
        me.materials.append(mat(name))


def patch(m, r, z=0.06, seed=1, sx=1.0, sy=1.0, x=0.0, y=0.0, n=13):
    """A flat, uneven piece of ground for a single model to stand on."""
    rnd = random.Random(seed)
    k = [rnd.uniform(0.86, 1.08) for _ in range(n)]
    ringat = lambda s, zz: [(x + r * sx * s * k[i] * C(i * 2 * PI / n), y + r * sy * s * k[i] * SN(i * 2 * PI / n), zz) for i in range(n)]
    loft(m, [ringat(1.04, 0), ringat(0.96, z)])


def crate(x, y, z, s=0.5, turn=0.0, m="wood", h=None):
    h = h or s
    def fn():
        box(m, (0, 0, h / 2), (s, s, h))
        for a in (-1, 1):
            for b in (0.07, 0.93):
                box("woodlight", (0, a * s * 0.51, h * b), (s * 1.06, s * 0.06, h * 0.13))
                box("woodlight", (a * s * 0.51, 0, h * b), (s * 0.06, s * 1.0, h * 0.13))
    put(fn, (x, y, z), turn)


def barrel(x, y, z, h=0.65, r=0.24, m="wood"):
    cone(m, (x, y, z + h * 0.25), r * 0.85, r, h * 0.5, n=9)
    cone(m, (x, y, z + h * 0.75), r, r * 0.85, h * 0.5, n=9)
    for t in (0.22, 0.78):
        ring("iron", (x, y, z + h * t), r * 0.95, 0.022, n=10)


def sack(x, y, z, s=0.3, m="cloth"):
    ball(m, (x, y, z + s * 0.75), (s, s * 0.8, s * 0.8), sub=1)
    cone(m, (x, y, z + s * 1.55), s * 0.2, s * 0.4, s * 0.35, n=6)


def wheel(x, y, z, r, w=0.09, m="wood", turn=0.0):
    """A spoked wheel rolling along Y. turn=PI/2 rolls along X."""
    def fn():
        ring("iron", (0, 0, 0), r * 0.92, r * 0.1, rot=(0, PI / 2, 0), n=16)
        for i in range(4):
            t = i * PI / 4
            limb(m, (0, -r * 0.88 * C(t), -r * 0.88 * SN(t)), (0, r * 0.88 * C(t), r * 0.88 * SN(t)), r * 0.07, n=5)
        limb("iron", (-w, 0, 0), (w, 0, 0), r * 0.18, n=8)
    put(fn, (x, y, z), turn)


def beam(m, a, b, w):
    limb(m, a, b, w * 0.7, n=4)


def stones(m, pts, seed=3, z=0.0):
    rnd = random.Random(seed)
    for x, y, r in pts:
        ball(m, (x, y, z + r * 0.4), (r * rnd.uniform(0.8, 1.2), r * rnd.uniform(0.8, 1.2), r * rnd.uniform(0.6, 0.9)), rot=(0, 0, rnd.uniform(0, 3)), sub=1)


def tuft(x, y, z, k=1.0, m="leafdark"):
    for i in range(4):
        t = i * 1.7
        limb(m, (x + 0.05 * k * C(t), y + 0.05 * k * SN(t), z), (x + 0.16 * k * C(t), y + 0.16 * k * SN(t), z + 0.3 * k), 0.035 * k, 0, n=4)


def pine(x, y, z, h=3.0):
    limb("bark", (x, y, z), (x, y, z + h * 0.4), 0.11, 0.08)
    for i in range(3):
        cone("pinedark" if i % 2 else "pine", (x, y, z + h * (0.4 + i * 0.2)), h * (0.25 - i * 0.055), 0.03, h * 0.34, rot=(0, 0, i), n=8)


def cart(goods="stone", flagm=None):
    """A two-wheeled hand cart along Y, about 1.9 m long."""
    box("wood", (0, 0, 0.55), (0.9, 1.4, 0.08))
    for s in (-1, 1):
        box("woodlight", (0.46 * s, 0, 0.72), (0.06, 1.4, 0.26))
        wheel(0.56 * s, 0.1, 0.4, 0.4)
        limb("wood", (0.35 * s, -0.6, 0.55), (0.3 * s, -1.5, 0.85), 0.04)
    box("woodlight", (0, 0.7, 0.72), (0.9, 0.06, 0.26))
    limb("wood", (0.32, -1.45, 0.84), (-0.32, -1.45, 0.84), 0.035)
    if goods == "stone":
        for x, y, z in ((-0.2, -0.35, 0.72), (0.22, -0.2, 0.72), (-0.15, 0.2, 0.74), (0.2, 0.35, 0.72), (0, 0, 0.95)):
            box("stonelight", (x, y, z), (0.36, 0.4, 0.28), rot=(0, 0, x * 2), top=0.9)
    if flagm:
        limb("wood", (0.4, 0.6, 0.6), (0.4, 0.6, 1.9), 0.03)
        sheet(flagm, (0.4, 0.6, 1.88), (0.4, 0.6, 1.45), (0.4, 1.15, 1.55), (0.4, 1.05, 1.8))


# --- Short Economy events

@model(None)
def long_barge():
    patch("water", 5.6, 0.12, 5, 1.0, 0.62, 0.2, -0.1)
    put(lambda: hull("wood", 8.6, 2.5, 0.1, 0.95, 0.86, 0.35), (0.2, 0.45, 0))
    put(lambda: hull("dark", 8.7, 2.58, 0.82, 0.92, 0.99, 0.35), (0.2, 0.45, 0))
    box("woodlight", (0, 0.45, 0.97), (5.9, 2.2, 0.06))
    for i, x in enumerate((-2.1, -0.5, 1.1)):
        for s in (-1, 1):
            box("wood", (x, 0.45 + 0.78 * s, 1.12), (1.4, 0.1, 0.3))
            box("wood", (x + 0.67 * s, 0.45, 1.12), (0.1, 1.5, 0.3))
        box("black", (x, 0.45, 1.01), (1.25, 1.46, 0.03))
        box(("ochre", "slate", "rival")[i], (x, -0.86, 0.6), (0.95, 0.05, 0.4))
        box("paper", (x, -0.89, 0.6), (0.32, 0.03, 0.22))
    for j in range(5):
        for k in range(3 - j // 2):
            box("woodlight" if (j + k) % 2 else "wood", (-2.1, -0.1 + k * 0.5 + (j % 2) * 0.1, 1.09 + j * 0.13), (1.2, 0.42, 0.11), rot=(0, 0, 0.03 * (k - 1)))
    for k in range(5):
        box("steel", (-0.85 + 0.36 * (k % 3), 0.2 + 0.42 * (k // 3), 1.12), (0.3, 0.36, 0.18), top=0.8)
    box("cloth", (3.05, 0.45, 1.6), (1.2, 1.5, 1.2), top=0.96)
    box("wine", (3.05, 0.45, 2.27), (1.5, 1.8, 0.14), top=0.9)
    win(3.0, -0.32, 1.7, 0.4, 0.36)
    win(2.42, 0.45, 1.72, 0.4, 0.36, side=True)
    limb("iron", (3.35, 0.8, 2.3), (3.35, 0.8, 3.05), 0.13, n=8)
    limb("wood", (-3.1, 0.45, 0.9), (-3.1, 0.45, 3.5), 0.08)
    limb("wood", (-3.1, 0.45, 1.6), (-1.6, 0.1, 3.3), 0.06)
    limb("dark", (-3.1, 0.45, 3.45), (-1.6, 0.1, 3.3), 0.015, n=4)
    limb("dark", (-1.6, 0.1, 3.3), (-1.6, 0.1, 2.35), 0.015, n=4)
    crate(-1.6, 0.1, 1.95, 0.42, 0.3)
    flag(-3.1, 0.4, 3.4, 0.4, 0.6, m="wine")
    for x in (-3.3, -1.9, -0.6):
        limb("bark", (x, -2.5, 0), (x, -2.5, 1.15 if x > -3 else 1.5), 0.09)
        limb("bark", (x, -1.45, 0), (x, -1.45, 0.8), 0.09)
    for i in range(9):
        box("wood" if i % 2 else "woodlight", (-3.45 + i * 0.36, -1.95, 0.78), (0.33, 1.2, 0.07), rot=(0, 0, 0.02 * (i % 3 - 1)))
    guy(-3.05, -1.75, 0.8, PI, sash="side_color", left=(0.26, -0.48, 1.0), right=(-0.26, -0.48, 1.0), hat="wheat", extra=lambda: crate(0, -0.55, 0.85, 0.45))
    crate(-1.75, -2.1, 0.82, 0.45, 0.2); crate(-1.15, -2.15, 0.82, 0.4, -0.2)
    ball("glow_amber", (-3.3, -2.5, 1.6), 0.1, sub=1)


@model(None)
def locked_crate():
    patch("dirt", 3.2, 0.08, 4)
    for x in (-1.9, 1.9):
        beam("wood", (x, -0.7, 0), (x * 0.86, 0.3, 4.1), 0.17)
        beam("wood", (x, 1.3, 0), (x * 0.86, 0.3, 4.1), 0.17)
        beam("bark", (x * 0.95, -0.35, 1.3), (x * 0.95, 0.95, 1.3), 0.1)
    limb("wood", (-2.0, 0.3, 4.15), (2.0, 0.3, 4.15), 0.15, n=8)
    limb("iron", (-0.2, 0.3, 4.15), (0.2, 0.3, 4.15), 0.3, n=12)
    for i in range(6):
        ring("iron", (0, 0.3, 3.75 - i * 0.14), 0.07, 0.022, rot=(PI / 2, 0, (i % 2) * PI / 2), n=8)
    for s in (-1, 1):
        for y in (-0.35, 0.95):
            limb("dark", (0, 0.3, 3.0), (0.7 * s, y, 2.55), 0.025, n=4)
    box("wood", (0, 0.3, 1.75), (1.75, 1.5, 1.5))
    for z in (1.08, 1.75, 2.42):
        box("iron", (0, 0.3, z), (1.82, 1.57, 0.13))
    for s in (-1, 1):
        box("iron", (0.8 * s, -0.47, 1.75), (0.14, 0.06, 1.5))
        path("steel", [(-0.88 * s, -0.55, 2.4), (0, -0.62, 1.75), (0.88 * s, -0.55, 1.1)], 0.05, n=5)
    box("brass", (0, -0.7, 1.7), (0.42, 0.16, 0.44))
    ring("steel", (0, -0.7, 1.95), 0.15, 0.045, rot=(PI / 2, 0, 0), n=10)
    box("black", (0, -0.79, 1.66), (0.07, 0.02, 0.18))
    cone("brass", (-1.12, 0.3, 1.9), 0.28, 0.07, 0.5, rot=(0, PI / 2, 0), n=10)
    disc("black", (-1.36, 0.3, 1.9), 0.02, 0.02)
    path("brass", [(-0.5, -0.5, 1.2), (-0.5, -0.75, 1.1), (-0.5, -0.95, 1.3)], 0.06, 0.05)
    cone("brass", (-0.5, -1.03, 1.42), 0.05, 0.18, 0.24, rot=(0.6, 0, 0), n=9)
    disc("iron", (0, 0.3, 0.16), 1.15, 0.12, 14)
    limb("brass", (1.0, -0.75, 0.1), (1.0, -0.75, 1.0), 0.05)
    limb("brass", (1.0, -0.72, 1.1), (1.0, -0.82, 1.1), 0.27, n=14)
    limb("paper", (1.0, -0.82, 1.1), (1.0, -0.84, 1.1), 0.22, n=14)
    limb("red", (1.0, -0.86, 1.1), (1.12, -0.86, 1.24), 0.018, n=4)
    guy(-1.55, -0.9, 0.08, 0.95, body="rival", hat="dark", left=(0.3, -0.3, 1.55), right=(-0.4, -0.2, 0.85))
    guy(1.75, -1.5, 0.35, -0.3, body="coat", legs="dark", hat="dark", left=(0.4, -0.3, 1.75), right=(-0.42, -0.3, 1.0), extra=lambda: (
        limb("wood", (0.4, -0.3, 1.7), (0.4, -0.3, 2.05), 0.025), limb("wood", (0.26, -0.3, 2.1), (0.54, -0.3, 2.1), 0.075, n=7),
        box("paper", (-0.42, -0.36, 1.05), (0.24, 0.03, 0.34))))
    box("bark", (1.75, -1.45, 0.2), (0.8, 0.8, 0.35))
    guy(-0.55, -2.0, 0.08, PI - 0.3, sash="side_color", left=(0.42, -0.15, 0.8), right=(-0.3, -0.25, 1.3))


@model(None)
def surveyor():
    human("skindark", "olive", "brown", (0.55, -0.42, 1.15), (-0.45, -0.4, 1.2), w=0.92, head=0.19)
    box("olive", (0, 0.03, 0.72), (0.5, 0.34, 0.5), top=0.8)
    cone("wheat", (0, 0, 1.83), 0.44, 0.38, 0.05, n=10)
    cone("wheat", (0, 0, 1.93), 0.21, 0.15, 0.2, n=8)
    ring("bark", (0, 0, 0.98), 0.24, 0.035, n=10)
    path("bark", [(-0.25, -0.14, 1.35), (0, -0.19, 1.1), (0.26, -0.12, 0.92)], 0.025)
    for i, (x, r) in enumerate(((-0.26, 0.5), (-0.13, 0.34), (0.0, 0.2), (0.12, 0.05), (0.22, -0.12))):
        limb("woodlight", (x * 0.6, 0.34, 0.62), (x * 1.6, 0.4, 2.18 - 0.05 * i), 0.035, n=5)
        sheet(("rival", "ochre", "moss", "rival", "ochre")[i], (x * 1.6, 0.4, 2.16 - 0.05 * i), (x * 1.6, 0.4, 1.96 - 0.05 * i), (x * 1.6 + 0.24, 0.42, 2.06 - 0.05 * i))
    box("brown", (0, 0.36, 1.05), (0.46, 0.2, 0.5))
    limb("woodlight", (0.55, -0.42, 0.0), (0.55, -0.42, 2.25), 0.03)
    sheet("side_color", (0.55, -0.42, 2.22), (0.55, -0.42, 1.72), (1.2, -0.38, 1.82), (1.12, -0.38, 2.08))
    for x, y in ((-1.25, -0.62), (-0.62, -0.75), (-0.95, -0.02)):
        limb("woodlight", (-0.93, -0.45, 1.32), (x, y, 0.0), 0.035, n=5)
    disc("brass", (-0.93, -0.45, 1.36), 0.12, 0.07, 10)
    limb("brass", (-0.93, -0.72, 1.52), (-0.93, -0.22, 1.49), 0.075, 0.055, n=9)
    limb("glass", (-0.93, -0.75, 1.52), (-0.93, -0.72, 1.52), 0.07, n=9)
    ring("brass", (-0.93, -0.46, 1.5), 0.15, 0.02, rot=(0, PI / 2, 0), n=12)
    path("dark", [(0.4, -0.72, 0.04), (0.05, -0.95, 0.04), (-0.4, -0.85, 0.04), (-0.8, -1.05, 0.04), (-1.3, -0.95, 0.04)], 0.022, n=4)
    box("rival", (0.52, -0.62, 0.05), (0.1, 0.16, 0.06)); box("rival", (-1.35, -0.95, 0.05), (0.16, 0.1, 0.06))


@model(None)
def auditor():
    human("skin", "coat", "dark", (0.62, -0.42, 1.5), (-0.42, -0.42, 1.08), w=0.82, robe=True, head=0.17, hz=1.75)
    cone("coat", (0, 0.02, 0.45), 0.5, 0.3, 0.9, n=9)
    box("rival", (0, -0.24, 0.72), (0.18, 0.05, 1.2), rot=(-0.13, 0, 0))
    cone("coat", (0, 0.06, 1.52), 0.24, 0.32, 0.3, n=8)
    cone("dark", (0, 0, 1.98), 0.16, 0.2, 0.36, n=8)
    cone("dark", (0, 0, 1.86), 0.29, 0.29, 0.035, n=10)
    ring("brass", (0.075, -0.18, 1.76), 0.065, 0.014, (PI / 2, 0, 0), 10, True)
    for i in range(5):
        box(("paper", "wine", "paper", "olive", "paper")[i], (0.02 * (i % 2), 0.46, 0.72 + i * 0.2), (0.75 - 0.04 * i, 0.42, 0.18), rot=(0, 0, 0.09 * (i % 3 - 1)))
    for s in (-1, 1):
        path("brown", [(0.22 * s, 0.65, 0.6), (0.24 * s, 0.66, 1.65), (0.2 * s, 0.2, 1.62), (0.2 * s, -0.17, 1.2)], 0.022, n=4)
    limb("brass", (0.62, -0.42, 1.5), (0.62, -0.42, 1.78), 0.025)
    limb("brass", (0.1, -0.44, 1.68), (1.14, -0.44, 1.85), 0.028)
    for x, z, h in ((0.1, 1.68, 0.62), (1.14, 1.85, 0.5)):
        for a in (0, 2.1, 4.2):
            limb("dark", (x, -0.44, z), (x + 0.2 * C(a), -0.44 + 0.2 * SN(a), z - h), 0.009, n=3)
        disc("brass", (x, -0.44, z - h), 0.24, 0.045, 12)
    for a, b in ((-0.07, 0), (0.07, 0.05), (0, -0.09)):
        box("steel", (0.1 + a, -0.44 + b, 1.13), (0.13, 0.1, 0.09))
    ball("ochre", (1.14, -0.44, 1.41), (0.1, 0.1, 0.07), sub=1)
    box("wood", (-0.42, -0.5, 1.12), (0.5, 0.05, 0.36))
    for i in range(3):
        for j in range(4):
            ball(("rival", "ochre", "black")[i], (-0.6 + j * 0.1 + (0.05 if j > i else 0), -0.55, 1.02 + i * 0.1), 0.037, sub=1)
    limb("white", (0.12, 0.02, 1.98), (0.32, 0.12, 2.42), 0.05, 0.01, n=4)
    path("paper", [(-0.15, 0.45, 1.68), (-0.42, 0.62, 1.45), (-0.55, 0.7, 0.7), (-0.75, 0.8, 0.1), (-1.0, 0.7, 0.05)], 0.05, n=4)


@model(None)
def pact_bell():
    patch("grass", 3.1, 0.08, 7)
    for x in (-1.5, 1.5):
        beam("wood", (x * 1.15, -0.7, 0), (x * 0.9, 0, 3.3), 0.17)
        beam("wood", (x * 1.15, 0.7, 0), (x * 0.9, 0, 3.3), 0.17)
        box("stonedark", (x * 1.15, 0, 0.12), (0.5, 1.8, 0.22))
        beam("bark", (x * 1.0, 0, 2.2), (x * 0.4, 0, 3.25), 0.1)
    limb("wood", (-1.95, 0, 3.35), (1.95, 0, 3.35), 0.16, n=8)
    prism("bark", (0, 0, 3.5), 1.5, 4.2, 0.55, PI / 2)
    cone("brass", (0, 0, 2.78), 0.42, 0.3, 0.55, n=12)
    cone("brass", (0, 0, 2.2), 0.72, 0.42, 0.62, n=12)
    ring("gold", (0, 0, 1.92), 0.73, 0.06, n=16); ring("gold", (0, 0, 2.5), 0.43, 0.03, n=14)
    limb("iron", (0, 0, 2.0), (0, 0, 1.72), 0.04); ball("iron", (0, 0, 1.68), 0.13, sub=1)
    for i, (x, y, m_) in enumerate(((-2.1, -1.5, "side_color"), (-0.75, -2.1, "rival"), (0.8, -2.0, "ochre"), (2.05, -1.35, "olive"))):
        limb("bark", (x, y, 0), (x, y, 1.45), 0.1, 0.09)
        for z in (0.95, 1.2):
            ring(m_, (x, y, z), 0.11, 0.05, n=10)
        limb("bark", (x, y, 1.4), (x, y - 0.42, 1.4), 0.045)
        cone("brass", (x, y - 0.38, 1.2), 0.15, 0.08, 0.2, n=9)
        if i != 1:
            path("cloth", [(x, y, 1.42), (x * 0.45, y * 0.5, 1.2), (0, -0.05, 1.68)], 0.022, n=4)
    path("cloth", [(-0.75, -2.1, 1.42), (-0.5, -1.6, 0.3), (-0.2, -1.4, 0.12), (0.15, -1.55, 0.11)], 0.022, n=4)
    guy(-0.05, -1.05, 0.08, -0.2, body="coat", robe=True, left=(0.35, -0.3, 1.15), right=(-0.12, -0.3, 1.55), hat="dark")


def beast(load=True, k=1.0, fur="hide"):
    """A shaggy six-legged pack animal along Y, head at -Y, about 1.7 high at the back."""
    ball(fur, (0, 0.05, 1.12), (0.62, 1.2, 0.55)); ball(fur, (0, -0.65, 1.3), (0.55, 0.55, 0.52))
    for y in (-0.75, 0.05, 0.85):
        limb(fur, (0.36, y, 0.95), (0.4, y - 0.04, 0.1), 0.18, 0.13, mir=True)
        ball("dark", (0.4, y - 0.07, 0.09), (0.16, 0.2, 0.1), sub=1, mir=True)
    for i in range(6):
        cone("hidelight", (0.55, -0.85 + i * 0.34, 0.72), 0.03, 0.2, 0.55, rot=(0, 0.08, 0), n=5, mir=True)
    limb(fur, (0, -0.95, 1.35), (0, -1.45, 1.15), 0.34, 0.25)
    ball(fur, (0, -1.6, 1.08), (0.27, 0.36, 0.27)); limb("hidelight", (0, -1.8, 1.0), (0, -2.05, 0.82), 0.17, 0.13)
    path("bone", [(0.2, -1.5, 1.28), (0.5, -1.55, 1.3), (0.62, -1.72, 1.55)], 0.075, 0.02, mir=True)
    cone("hidelight", (0.3, -1.42, 1.1), 0.09, 0.02, 0.3, rot=(0, 2.0, 0), n=5, mir=True)
    eyes("black", 0.2, -1.8, 1.18, 0.05)
    path(fur, [(0, 1.15, 1.2), (0, 1.4, 0.9), (0.03, 1.42, 0.5)], 0.08, 0.05)
    ball("hidelight", (0.03, 1.42, 0.42), 0.13, sub=1)
    if load:
        box("rival", (0, 0.15, 1.62), (1.05, 1.5, 0.09), top=0.85)
        for s in (-1, 1):
            box("rival", (0.62 * s, 0.15, 1.32), (0.06, 1.45, 0.6), rot=(0, -0.15 * s, 0))
            crate(0.85 * s, -0.2, 0.98, 0.52); crate(0.85 * s, 0.5, 1.0, 0.46)
        crate(0, -0.15, 1.68, 0.6, 0.1); crate(0.05, 0.55, 1.68, 0.5, -0.15)
        limb("cloth", (-0.55, 0.2, 2.35), (0.55, 0.2, 2.35), 0.17, n=8)
        for y in (-0.3, 0.65):
            path("dark", [(-0.95, y, 1.55), (-0.4, y, 2.28), (0.4, y, 2.28), (0.95, y, 1.55)], 0.02, n=4)
        limb("wood", (0.3, 0.9, 1.6), (0.3, 0.9, 2.9), 0.03)
        sheet("wine", (0.3, 0.9, 2.88), (0.3, 0.9, 2.5), (0.3, 1.4, 2.68))


@model(None)
def pack_beast():
    patch("grass", 2.6, 0.08, 9, 0.95, 1.1, 0, -0.4)
    put(beast, (-0.35, 0.45, 0.05), 0.8)
    guy(1.75, -1.8, 0.08, -2.33, sash="side_color", hat="wheat", left=(0.18, -0.62, 1.05), right=(-0.42, -0.1, 0.85), extra=lambda: (
        disc("wood", (0.12, -0.72, 1.08), 0.2, 0.08, 9), ball("wheat", (0.12, -0.72, 1.13), (0.15, 0.15, 0.07), sub=1)))
    sack(0.85, -2.2, 0.08, 0.27)
    for x, y in ((-1.5, -1.6), (2.0, 0.5), (-2.1, 0.3), (-0.4, -2.3)):
        tuft(x, y, 0.06)


# --- Long Combined objectives

@model(None)
def stalled_colossus():
    patch("grass", 4.7, 0.12, 11, 1.0, 0.95)
    for s in (-1, 1):
        box("iron", (1.15 * s, -1.6, 0.35), (1.15, 1.9, 0.6), top=0.85)
        limb("rust", (1.15 * s, -1.3, 0.6), (1.2 * s, -1.1, 2.35), 0.36, 0.42, n=8)
        ball("iron", (1.2 * s, -1.15, 2.45), 0.55, sub=1)
        limb("rust", (1.2 * s, -1.0, 2.45), (0.75 * s, 0.7, 1.75), 0.45, 0.5, n=8)
    box("iron", (0, 0.85, 1.6), (2.3, 1.6, 1.1), top=0.9)
    cone("rust", (0, 0.65, 3.35), 1.25, 1.5, 2.5, n=10)
    for z in (2.35, 3.3, 4.3):
        ring("iron", (0, 0.65, z), 1.33 + (z - 2.35) * 0.09, 0.09, n=18)
    box("iron", (0, -0.65, 3.25), (1.15, 0.25, 1.15))
    box("black", (0, -0.79, 3.25), (0.85, 0.05, 0.85))
    for x in (-0.25, 0, 0.25):
        cone("flame", (x, -0.83, 3.1 + 0.08 * (x == 0)), 0.14, 0, 0.5, n=5)
    box("iron", (0.92, -1.0, 3.25), (0.1, 0.85, 1.05), rot=(0, 0, 0.3))
    box("iron", (0, 0.7, 4.75), (3.3, 1.7, 0.65), top=0.8)
    for s in (-1, 1):
        ball("rust", (1.85 * s, 0.6, 4.6), (0.75, 0.75, 0.7), sub=2)
    path("iron", [(-1.95, 0.4, 4.4), (-2.5, -0.4, 3.0), (-1.75, -1.5, 2.6)], 0.36, 0.42, n=8)
    box("rust", (-1.5, -1.55, 2.95), (0.8, 0.95, 0.45), top=0.85)
    path("iron", [(1.95, 0.4, 4.4), (2.7, 0.1, 2.7), (2.75, -0.8, 1.0)], 0.36, 0.42, n=8)
    box("rust", (2.75, -1.15, 0.55), (0.95, 1.1, 0.8), top=0.85)
    for i in range(3):
        box("rust", (2.45 + i * 0.3, -1.85, 0.35), (0.24, 0.6, 0.35))
    limb("dark", (0, 0.4, 5.0), (0, 0.25, 5.35), 0.35, n=8)
    box("rust", (0, 0.1, 5.75), (1.05, 1.05, 0.9), rot=(0.2, 0.08, 0), top=0.82)
    box("iron", (0.0, -0.42, 5.42), (0.95, 0.35, 0.3), rot=(0.2, 0.08, 0))
    box("black", (0, -0.45, 5.84), (0.75, 0.08, 0.16), rot=(0.2, 0.08, 0))
    ball("glow_amber", (-0.2, -0.5, 5.86), 0.07, sub=1)
    for s, h in ((-1, 5.9), (1, 6.4)):
        limb("iron", (0.7 * s, 1.35, 4.7), (0.75 * s, 1.5, h), 0.2, n=8)
    for x, y, z, r in ((-1.6, 0.7, 5.15, 0.55), (0.6, 0.6, 5.12, 0.5), (1.95, 0.6, 5.2, 0.5), (-1.2, -1.3, 2.9, 0.35), (2.7, -1.0, 0.98, 0.42)):
        ball("moss", (x, y, z), (r, r * 0.8, r * 0.28), sub=1)
    for i in range(3):
        path("leafdark", [(1.6 + 0.3 * i, -0.05, 5.0), (1.7 + 0.35 * i, -0.2, 4.3), (1.6 + 0.4 * i, -0.2, 3.6 + i * 0.2)], 0.06, 0.02, n=4)
    for s in (-0.22, 0.22):
        limb("woodlight", (-0.55 + s, -2.1, 0.1), (-0.55 + s, -0.95, 2.75), 0.045)
    for i in range(7):
        t = 0.1 + i * 0.13
        limb("woodlight", (-0.8, -2.1 + 1.15 * t, 0.1 + 2.65 * t), (-0.3, -2.1 + 1.15 * t, 0.1 + 2.65 * t), 0.035, n=5)
    ball("black", (0.45, -3.0, 0.2), (0.7, 0.5, 0.35), sub=1); ball("black", (0.9, -2.75, 0.15), (0.4, 0.4, 0.25), sub=1)
    guy(-0.45, -3.05, 0.1, PI / 2 + 0.4, sash="side_color", legs="dark", left=(0.3, -0.45, 1.0), right=(-0.1, -0.4, 0.7), extra=lambda: (
        limb("woodlight", (0.45, -0.2, 1.25), (-0.35, -0.85, 0.35), 0.03), box("iron", (-0.45, -0.95, 0.25), (0.3, 0.35, 0.06), rot=(0.4, 0.3, 0.4))))
    guy(-1.5, -2.9, 0.1, 2.6, body="coat", hat="dark", sash="side_color", left=(0.4, -0.3, 1.5))
    flag(-3.3, -1.7, 3.0, 0.7, 1.2, pole=0.05)


@model(None)
def paymasters_wagon():
    patch("road", 4.2, 0.07, 13, 0.72, 1.35, 0, -0.3)
    def wagon():
        box("wood", (0, 0, 1.0), (1.7, 3.3, 0.2))
        box("iron", (0, 0.1, 1.85), (1.6, 2.9, 1.5), top=0.93)
        for y in (-1.2, -0.35, 0.5, 1.4):
            box("dark", (0, y, 1.85), (1.66, 0.1, 1.55), top=0.93)
        cone("wine", (0, 0.1, 2.72), 1.5, 1.0, 0.24, rot=(0, 0, PI / 4), n=4)
        for s in (-1, 1):
            for y in (-1.05, 0.1, 1.25):
                wheel(0.98 * s, y, 0.52, 0.52)
            for y in (-0.8, 0.1, 0.95):
                box("black", (0.8 * s, y, 2.1), (0.06, 0.42, 0.13))
        box("brass", (-0.82, 0.1, 1.5), (0.07, 0.42, 0.42)); ring("steel", (-0.87, 0.1, 1.75), 0.13, 0.035, rot=(0, PI / 2, 0), n=9)
        box("wood", (0, -1.75, 1.35), (1.3, 0.5, 0.1)); box("wood", (0, -1.52, 1.65), (1.3, 0.08, 0.5))
        limb("wood", (0, -1.5, 0.75), (0, -4.0, 0.95), 0.06)
        for s in (-1, 1):
            limb("dark", (0.7 * s, -1.6, 1.7), (0.7 * s, -1.6, 2.5), 0.03); ball("glow_amber", (0.7 * s, -1.6, 2.55), 0.11, sub=1)
        limb("wood", (0.5, 1.5, 2.6), (0.5, 1.5, 4.0), 0.035)
        sheet("wine", (0.5, 1.5, 3.98), (0.5, 1.5, 3.4), (0.5, 2.3, 3.5), (0.5, 2.15, 3.85))
    put(wagon, (0.35, 1.7, 0))
    for x in (-0.1, 0.9):
        put(lambda: beast(False, fur="hide" if x > 0 else "mothdark"), (x + (0.12 if x > 0 else -0.12), -1.55, 0.05), 0, 0.72)
    guy(0.35, 0.05, 1.0, 0, body="wine", hat="dark", left=(0.3, -0.5, 1.0), right=(-0.3, -0.5, 1.0), legs="dark", k=0.85)
    guy(-1.7, -1.2, 0.05, -0.1, body="coat", hat="iron", sash="side_color", legs="dark", right=(-0.5, -0.3, 1.1), extra=lambda: (
        limb("woodlight", (-0.5, -0.3, 0), (-0.5, -0.3, 2.5), 0.03), cone("steel", (-0.5, -0.3, 2.65), 0.08, 0, 0.36, n=4),
        box("side_color", (0.42, -0.25, 0.95), (0.55, 0.09, 0.75), top=0.85)))


@model(None)
def question_machine():
    patch("stonedark", 3.3, 0.1, 15, 1, 0.75)
    box("stonedark", (0, 0.6, 0.25), (4.3, 1.9, 0.35))
    box("wood", (0, 0.7, 1.9), (3.7, 1.3, 3.0))
    box("bark", (0, 0.7, 3.5), (4.0, 1.55, 0.25)); prism("bark", (0, 0.7, 3.62), 1.5, 3.4, 0.6, PI / 2)
    for x in (-1.75, 1.75):
        limb("brass", (x, 0.0, 0.4), (x, 0.0, 3.4), 0.12, n=8)
    for r in range(3):
        for c_ in range(5):
            x, z = -1.0 + c_ * 0.36, 1.3 + r * 0.34
            limb("brass" if (r + c_) % 3 else "gold", (x - 0.15, 0.0, z), (x + 0.15, 0.0, z), 0.16, n=10)
            box("paper", (x, -0.15, z), (0.2, 0.03, 0.13))
    for s in (-1, 1):
        limb("brass", (0.72 * s - 0.2, 0.08, 2.85), (0.72 * s - 0.2, -0.05, 2.85), 0.42, n=16)
        limb("paper", (0.72 * s - 0.2, -0.05, 2.85), (0.72 * s - 0.2, -0.08, 2.85), 0.35, n=16)
        limb("rival", (0.72 * s - 0.2, -0.1, 2.85), (0.72 * s - 0.2 + 0.22, -0.1, 2.85 + 0.17 * s), 0.025, n=4)
        ball("glow_amber", (0.72 * s - 0.2, -0.09, 2.85), 0.07, sub=1)
    box("black", (-0.25, 0.03, 0.85), (1.7, 0.06, 0.26)); box("brass", (-0.25, 0.0, 0.68), (1.8, 0.1, 0.06)); box("brass", (-0.25, 0.0, 1.02), (1.8, 0.1, 0.06))
    path("paper", [(-0.3, 0.0, 0.85), (-0.35, -0.5, 0.8), (-0.5, -0.8, 0.3), (-0.9, -1.1, 0.14), (-1.5, -1.0, 0.14), (-1.75, -1.35, 0.14), (-1.2, -1.6, 0.14)], 0.14, n=4)
    gearwheel("brass", (1.3, -0.02, 1.7), 0.36, 0.1); gearwheel("iron", (1.28, -0.06, 2.4), 0.22, 0.4, 7)
    cone("brass", (2.35, 0.6, 2.95), 0.16, 0.6, 0.75, n=8); limb("brass", (2.35, 0.6, 2.6), (1.85, 0.65, 2.0), 0.16, n=8)
    for a, b in ((-0.15, 0), (0.2, 0.1)):
        limb("brass", (2.35 + a, 0.6 + b, 3.2), (2.45 + a, 0.5 + b, 3.65), 0.09, 0.07, n=7)
    limb("wood", (2.35, 0.6, 0.1), (2.35, 0.6, 2.6), 0.08)
    cone("brass", (-1.0, 0.7, 4.5), 0.25, 0.14, 0.32, n=9); limb("iron", (-1.0, 0.7, 4.1), (-1.0, 0.7, 4.65), 0.04)
    guy(-2.45, -1.55, 0.08, PI - 1.0, body="cloth", robe=True, sash="side_color", left=(0.28, -0.45, 1.3), right=(-0.2, -0.45, 1.3), extra=lambda: box("paper", (0.04, -0.5, 1.32), (0.5, 0.04, 0.24)))
    crate(1.35, -0.9, 0.1, 0.55, 0.3); limb("brass", (1.3, -0.95, 0.65), (1.5, -0.8, 0.95), 0.07, n=7); limb("glass", (1.15, -0.8, 0.6), (1.15, -0.8, 0.9), 0.08, n=7)


@model(None)
def two_keys():
    patch("grass", 4.4, 0.1, 17, 1.0, 0.72, 0, -0.4)
    for x, y, r, z in ((-1.9, 1.5, 1.3, 1.0), (1.9, 1.5, 1.35, 1.1), (0, 2.0, 1.9, 1.6), (-0.9, 1.6, 1.2, 2.5), (1.0, 1.7, 1.2, 2.5), (-2.9, 1.3, 0.8, 0.4), (3.0, 1.3, 0.8, 0.4)):
        ball("rock" if x < 0.5 else "rockdark", (x, y, z), (r, r * 0.75, r * 0.95), rot=(0.3, x, 0.4), sub=1)
    ball("moss", (0.2, 1.7, 3.45), (1.3, 0.7, 0.25), sub=1)
    limb("iron", (0, 0.75, 1.6), (0, 0.3, 1.6), 1.45, n=18)
    limb("steel", (0, 0.3, 1.6), (0, 0.15, 1.6), 1.2, 1.12, n=18)
    ring("brass", (0, 0.13, 1.6), 0.95, 0.06, rot=(PI / 2, 0, 0), n=20)
    for i in range(10):
        t = i * PI / 5
        ball("iron", (1.32 * C(t), 0.27, 1.6 + 1.32 * SN(t)), 0.09, sub=1)
    for i in range(3):
        t = i * PI / 3 + 0.3
        limb("brass", (-0.62 * C(t), 0.0, 1.6 - 0.62 * SN(t)), (0.62 * C(t), 0.0, 1.6 + 0.62 * SN(t)), 0.055)
    limb("brass", (0, 0.15, 1.6), (0, -0.1, 1.6), 0.2, n=10)
    for s, m_ in ((-1, "side_color"), (1, "rival")):
        x = 2.5 * s
        box("stonedark", (x, -0.6, 0.55), (0.65, 0.65, 1.0), top=0.8)
        limb("brass", (x, -0.6, 1.0), (x, -0.6, 1.12), 0.24, n=10)
        limb("steel", (x, -0.6, 1.1), (x, -0.6, 1.55), 0.045); ring("brass", (x, -0.6, 1.72), 0.18, 0.045, rot=(PI / 2, 0, 0.5 * s), n=10)
        guy(x + 0.05 * s, -1.45, 0.08, PI + 0.1 * s, body="coat" if s < 0 else "cloth", sash=m_, hat="iron" if s < 0 else "wheat", left=(0.15, -0.65, 1.45), right=(-0.15, -0.65, 1.5))
    for i in range(13):
        t = PI + 0.05 + i * (PI - 0.1) / 12
        ball("white", (3.75 * C(t), -0.35 + 2.55 * SN(t), 0.17), (0.17, 0.15, 0.15), sub=1)


@model(None)
def road_eater():
    patch("grass", 4.3, 0.1, 19, 1, 0.8)
    rnd = random.Random(5)
    for i in range(15):
        for j in range(3):
            x = -4.0 + i * 0.52
            if -0.6 < x < 2.4 or (x > 1.8 and j == 0 and i % 2): continue
            box("road" if (i + j) % 3 else "stonelight", (x, -0.75 + j * 0.62, 0.13), (0.48, 0.58, 0.13), rot=(rnd.uniform(-.04, .04), rnd.uniform(-.05, .05), rnd.uniform(-.05, .05)))
    for i in range(12):
        t = i * PI / 6
        ball("dirt", (1.1 + 1.5 * C(t), 0.1 + 1.3 * SN(t), 0.15), (0.55, 0.5, rnd.uniform(0.25, 0.45)), sub=1)
    pts = [(1.4, 0.4, 0.0, 1.0), (1.55, 0.35, 0.9, 1.02), (1.45, 0.2, 1.9, 0.98), (1.0, 0.0, 2.75, 0.94), (0.2, -0.2, 3.2, 0.92), (-0.6, -0.35, 3.05, 0.96), (-1.15, -0.45, 2.6, 1.08)]
    P = [Vector(p[:3]) for p in pts]
    for i in range(len(pts) - 1):
        limb("worm" if i % 2 else "wormlight", P[i], P[i + 1], pts[i][3] * 0.98, pts[i + 1][3] * 0.98, n=11)
        ball("worm", P[i + 1], pts[i + 1][3] * 0.97, sub=2) if i < len(pts) - 2 else None
        if i:
            for a in (-0.7, 0, 0.7):
                q = P[i] + Vector((0.55, 0.35 * a * 2, 0.75)).normalized() * pts[i][3] * 1.0
                box("stonedark", q, (0.5, 0.42, 0.22), rot=(-a * 0.7, 0.5 - i * 0.15, 0), top=0.6)
    d = (P[-1] - P[-2]).normalized(); m0 = P[-1]
    q = d.to_track_quat("Z", "Y")
    at = lambda r, t, z: m0 + q @ Vector((r * C(t), r * SN(t), z))
    ring("worm", m0, 1.02, 0.17, rot=tuple(q.to_euler()), n=14)
    limb("black", m0 - d * 0.02, m0 + d * 0.04, 0.95, n=14)
    limb("fungusin", m0 + d * 0.03, m0 + d * 0.06, 0.62, n=12)
    for i in range(12):
        t = i * PI / 6
        limb("bone", at(0.98, t, 0.05), at(0.62, t, 0.5), 0.13, 0.02, n=4)
    def broken():
        box("wood", (0, 0, 0.55), (0.9, 1.3, 0.09)); box("woodlight", (0.45, 0, 0.72), (0.06, 1.3, 0.28)); wheel(0.55, 0.1, 0.42, 0.42)
        crate(-0.05, 0.1, 0.6, 0.5, 0.2)
    before = set(bpy.data.objects); broken(); bpy.context.view_layer.update()
    from mathutils import Matrix, Euler
    M = Matrix.Translation((-1.95, -0.75, 1.0)) @ Euler((0.2, 0.75, 1.3)).to_matrix().to_4x4()
    for o in set(bpy.data.objects) - before:
        o.matrix_world = M @ o.matrix_world
    wheel(-2.9, -1.7, 0.45, 0.42, turn=0.6); crate(-3.35, 0.95, 0.1, 0.45, 0.6); sack(-1.4, -1.9, 0.1)
    guy(-3.2, -0.55, 0.15, -0.9, sash="side_color", hat=None, left=(0.6, -0.1, 1.95), right=(-0.55, -0.1, 1.9))


# --- World events

@model(None)
def walking_oak():
    patch("grass", 4.0, 0.1, 21, 1, 0.8)
    path("bark", [(0.35, 0.1, 2.6), (0.15, 0.0, 3.7), (0.35, 0.05, 4.7)], 0.85, 0.55, n=9)
    ball("bark", (0.35, 0.1, 2.4), (1.0, 0.85, 0.75), sub=2)
    for pts in ([(-0.3, -0.1, 2.3), (-1.3, -0.5, 2.0), (-1.9, -0.9, 0.9), (-2.4, -1.2, 0.1)], [(0.7, -0.4, 2.2), (1.3, -1.2, 1.6), (1.35, -1.55, 0.6), (1.7, -1.9, 0.1)],
                [(1.0, 0.3, 2.3), (1.9, 0.6, 1.8), (2.3, 0.9, 0.8), (2.9, 1.0, 0.1)], [(0.0, 0.6, 2.2), (-0.7, 1.2, 1.5), (-0.9, 1.6, 0.1)]):
        path("bark", pts, 0.42, 0.13, n=7)
        e = Vector(pts[-1])
        for a in (-0.8, 0, 0.8):
            di = (Vector(pts[-1]) - Vector(pts[-2])); t = math.atan2(di.y, di.x) + a
            limb("bark", e + Vector((0, 0, 0.12)), e + Vector((0.6 * C(t), 0.6 * SN(t), 0)), 0.11, 0.02, n=5)
    path("bark", [(0.1, 0, 3.8), (-1.0, -0.4, 4.5), (-1.9, -0.6, 5.0)], 0.3, 0.12); path("bark", [(0.4, 0, 4.2), (1.5, 0.1, 4.8), (2.2, 0.2, 5.3)], 0.3, 0.12)
    for x, y, z, r, m_ in ((-1.9, -0.5, 5.35, 1.05, "oakdark"), (-0.7, -0.3, 6.0, 1.35, "oak"), (0.9, -0.2, 6.2, 1.4, "oakdark"), (2.2, 0.2, 5.6, 1.1, "oak"), (0.3, 0.5, 6.9, 1.2, "oak"), (-1.3, 0.9, 5.7, 1.1, "oakdark"), (1.5, 1.0, 5.9, 1.1, "oakdark")):
        ball(m_, (x, y, z), (r, r * 0.9, r * 0.72), rot=(0, 0, x), sub=2)
    ball("black", (0.1, -0.66, 3.35), (0.3, 0.16, 0.5), rot=(0, 0.15, 0)); ball("glow_amber", (0.1, -0.82, 3.12), 0.09, sub=1)
    ring("bark", (0.1, -0.7, 3.35), 0.38, 0.1, rot=(PI / 2, 0, 0), n=11)
    for i in range(6):
        t = -2.6 + i * 0.42; x, y = 0.2 + 0.75 * C(t), 0.7 * SN(t)
        sheet("paper", (x - 0.07, y, 3.93), (x + 0.07, y, 3.93), (x + 0.05, y - 0.06, 3.6), (x - 0.09, y - 0.06, 3.6))
    for x, y, z, l in ((-1.75, -0.6, 4.75, 0.55), (1.9, 0.0, 4.9, 0.7)):
        limb("dark", (x, y - 0.1, z), (x, y - 0.1, z - l), 0.018, n=4); box("glow_amber", (x, y - 0.1, z - l - 0.13), (0.17, 0.17, 0.24)); cone("iron", (x, y - 0.1, z - l + 0.04), 0.17, 0.02, 0.14, n=6)
    ring("cloth", (0.2, 0.0, 3.95), 0.73, 0.06, n=14)
    guy(-1.05, -2.1, 0.08, PI + 0.5, sash="side_color", hat="wheat", left=(0.3, -0.5, 1.0), right=(-0.3, -0.5, 1.0), extra=lambda: (cone("wood", (0, -0.6, 0.95), 0.17, 0.23, 0.36, n=9), disc("water", (0, -0.6, 1.12), 0.2, 0.02, 9)))
    ball("dirt", (-2.7, 0.6, 0.1), (0.9, 0.6, 0.15), sub=1)


@model(None)
def listening_ear():
    patch("rockdark", 3.6, 0.1, 23, 1, 0.75)
    rnd = random.Random(2)
    for x, y, z, r in ((-2.2, 1.6, 0.9, 1.2), (-1.1, 1.9, 2.3, 1.5), (0.6, 2.0, 2.6, 1.6), (2.1, 1.7, 1.4, 1.5), (1.6, 1.9, 3.4, 1.0), (-0.3, 2.0, 0.9, 1.6), (-0.5, 2.0, 3.9, 0.9)):
        ball("rock", (x, y, z), (r, r * 0.6, r), rot=(rnd.uniform(-.4, .4), x, 0.3), sub=1)
    ball("fungusin", (0.15, 0.95, 2.35), (1.15, 0.35, 1.75), rot=(0.05, 0.12, 0))
    outer = [(-0.75, 0.45, 0.75), (-0.95, 0.35, 1.6), (-1.25, 0.25, 2.6), (-1.15, 0.2, 3.6), (-0.4, 0.2, 4.3), (0.6, 0.2, 4.35), (1.35, 0.25, 3.7), (1.45, 0.3, 2.8), (1.0, 0.35, 2.0), (0.6, 0.4, 1.3), (0.25, 0.45, 0.75)]
    path("fungus", outer, 0.33, 0.27, n=8)
    path("fungus", [(-0.55, 0.45, 2.1), (-0.6, 0.35, 3.0), (-0.2, 0.3, 3.65), (0.5, 0.3, 3.6), (0.85, 0.35, 3.0)], 0.2, 0.17, n=7)
    ball("fungus", (-0.25, 0.4, 0.7), (0.62, 0.35, 0.55)); ball("fungus", (-0.72, 0.4, 1.85), (0.3, 0.3, 0.38), sub=1)
    ball("black", (0.05, 0.48, 2.25), (0.42, 0.25, 0.5), sub=2)
    for x, y, h, r in ((-2.4, 0.2, 0.7, 0.34), (-2.0, -0.2, 0.42, 0.24), (2.4, 0.3, 0.9, 0.4), (2.85, -0.2, 0.5, 0.28), (1.9, 0.0, 0.35, 0.2)):
        limb("bone", (x, y, 0), (x + 0.04, y, h), 0.08, 0.06); ball("glow_blue", (x + 0.04, y, h - 0.01), (r * 0.8, r * 0.8, r * 0.18), sub=1); ball("fungus", (x + 0.04, y, h + 0.05), (r, r, r * 0.5), sub=1)
    guy(-1.05, -1.35, 0.08, 1.1, sash="side_color", left=(0.12, -0.36, 1.62), right=(-0.55, -0.15, 1.15), extra=lambda: (box("dark", (-0.58, -0.2, 0.98), (0.12, 0.3, 0.18)), box("dark", (-0.72, -0.12, 0.96), (0.12, 0.3, 0.18))))
    guy(1.0, -1.5, 0.08, -0.6, body="rival", left=(0.45, -0.35, 0.9), right=(-0.45, -0.35, 0.9), extra=lambda: (cone("iron", (0, -0.6, 0.86), 0.28, 0.33, 0.24, n=10), box("cloth", (0, -0.6, 1.02), (0.55, 0.5, 0.07), rot=(0.05, 0.05, 0.3))))


@model(None)
def constable():
    patch("road", 1.9, 0.07, 25)
    for x, y in ((0.35, 0.1), (-0.35, 0.1)):
        limb("iron", (x, y, 1.45), (x * 1.1, y, 0.2), 0.17, 0.13, n=8); box("dark", (x * 1.1, y - 0.12, 0.17), (0.36, 0.66, 0.24), top=0.85)
    cone("slate", (0, 0.05, 1.45), 0.62, 0.42, 0.9, n=10)
    box("slate", (0, 0.05, 2.2), (0.95, 0.62, 0.95), top=1.2)
    for z in (1.95, 2.2, 2.45):
        ball("brass", (0.16, -0.3, z), 0.045, sub=1, mir=True)
    box("dark", (0, 0.05, 1.78), (1.0, 0.68, 0.12)); box("brass", (0, -0.31, 1.78), (0.2, 0.05, 0.17))
    box("brass", (0.62, 0.05, 2.7), (0.36, 0.5, 0.08), mir=True)
    limb("iron", (0, 0.05, 2.65), (0, 0.05, 3.0), 0.12, n=8)
    limb("rust", (0, 0.45, 3.2), (0, -0.05, 3.2), 0.23, n=10)
    limb("rust", (0, -0.05, 3.2), (0, -1.0, 3.2), 0.12, 0.44, n=14)
    limb("black", (0, -0.99, 3.2), (0, -1.01, 3.2), 0.38, n=14); limb("iron", (0, -0.6, 3.2), (0, -1.08, 3.2), 0.09, n=8)
    ring("iron", (0, -1.0, 3.2), 0.43, 0.045, rot=(PI / 2, 0, 0), n=16)
    cone("dark", (0, 0.2, 3.52), 0.27, 0.22, 0.24, n=10); cone("dark", (0, 0.16, 3.42), 0.37, 0.37, 0.03, n=10); ball("glow_red", (0, 0.2, 3.7), 0.08, sub=1)
    path("slate", [(0.62, 0.05, 2.55), (0.9, -0.1, 2.1), (0.75, -0.65, 1.95)], 0.16, 0.12); ball("iron", (0.75, -0.68, 1.95), 0.15, sub=1)
    box("paper", (0.7, -0.82, 2.05), (0.4, 0.06, 0.5), rot=(-0.3, 0, 0.1))
    path("slate", [(-0.62, 0.05, 2.55), (-1.0, -0.05, 2.2), (-1.05, -0.45, 2.7)], 0.16, 0.12); ball("iron", (-1.05, -0.47, 2.72), 0.16, sub=1)
    limb("dark", (-1.05, -0.47, 2.55), (-1.1, -0.5, 3.6), 0.075, 0.095, n=8)
    guy(0.35, -1.35, 0.07, PI - 0.4, sash="side_color", left=(0.45, -0.3, 1.3), right=(-0.45, -0.3, 1.3), hat=None, k=0.85)
    crate(-0.55, -1.25, 0.07, 0.42, 0.3)


# --- Neutral peoples

@model(None)
def lamplighter():
    limb("bark", (0.24, 0.05, 1.45), (0.36, 0.0, 0.0), 0.05, 0.04, mir=True)
    box("bark", (0.3, -0.03, 0.75), (0.16, 0.3, 0.07), mir=True)
    cone("coat", (0, 0.05, 1.75), 0.52, 0.27, 1.5, n=9)
    for i in range(7):
        t = i * 2 * PI / 7
        limb("coat", (0.42 * C(t), 0.05 + 0.42 * SN(t), 1.15), (0.5 * C(t), 0.05 + 0.5 * SN(t), 0.72), 0.13, 0.02, n=4)
    cone("mothdark", (0, 0.03, 2.5), 0.42, 0.2, 0.38, n=8)
    path("mothdark", [(0, 0.08, 2.62), (0, 0.05, 2.95), (0, 0.32, 3.22)], 0.31, 0.05, n=8)
    ball("black", (0, -0.17, 2.84), (0.17, 0.16, 0.2), sub=2)
    eyes("glow_amber", 0.06, -0.32, 2.86, 0.024)
    path("coat", [(-0.25, 0, 2.4), (-0.6, -0.2, 2.15), (-0.62, -0.42, 2.45)], 0.11, 0.08); ball("dark", (-0.62, -0.44, 2.47), 0.09, sub=1)
    path("coat", [(0.25, 0, 2.4), (0.55, -0.15, 2.0), (0.6, -0.42, 1.8)], 0.11, 0.08); ball("dark", (0.6, -0.44, 1.8), 0.09, sub=1)
    limb("woodlight", (-0.62, -0.46, 0.9), (-0.66, -0.52, 3.95), 0.03); path("brass", [(-0.66, -0.52, 3.9), (-0.62, -0.75, 4.05), (-0.6, -0.92, 3.9)], 0.025)
    cone("flameyellow", (-0.66, -0.52, 4.06), 0.06, 0, 0.2, n=6)
    for z in (1.45, 1.62):
        ring("brass", (0.6, -0.44, z), 0.1, 0.02, n=8)
    cone("iron", (0.6, -0.44, 1.62), 0.17, 0.06, 0.1, n=7); box("glow_amber", (0.6, -0.44, 1.42), (0.2, 0.2, 0.28)); box("iron", (0.6, -0.44, 1.25), (0.26, 0.26, 0.05))
    limb("wine", (-0.2, 0.36, 1.35), (0.25, 0.36, 1.95), 0.13, n=8)
    for x in (0.12, 0.24, 0.02):
        limb("bone", (x, 0.45, 1.85), (x + 0.1, 0.5, 2.3), 0.035, n=5)
    disc("stonedark", (1.45, 0.25, 0.06), 0.34, 0.12, 8); limb("iron", (1.45, 0.25, 0.1), (1.45, 0.25, 2.6), 0.07, 0.05)
    ring("side_color", (1.45, 0.25, 1.6), 0.09, 0.045, n=9)
    box("glow_amber", (1.45, 0.25, 2.8), (0.24, 0.24, 0.36)); cone("iron", (1.45, 0.25, 3.08), 0.28, 0.03, 0.22, n=4); box("iron", (1.45, 0.25, 2.6), (0.3, 0.3, 0.05))
    guy(0.75, -1.15, 0, 0.3, sash="side_color", k=0.88, left=(0.42, -0.2, 0.85), right=(-0.35, -0.3, 1.5))


@model(None)
def moth_monk():
    cone("mothdark", (0, 0.03, 0.55), 0.48, 0.28, 1.1, n=9); ball("moth", (0, 0.02, 1.2), (0.36, 0.3, 0.38))
    for i in range(9):
        t = i * 2 * PI / 9
        ball("cloth", (0.27 * C(t), 0.25 * SN(t), 1.46), (0.14, 0.13, 0.12), sub=1)
    ball("moth", (0, -0.06, 1.74), (0.23, 0.22, 0.22)); ball("black", (0.15, -0.18, 1.77), (0.1, 0.1, 0.13), sub=2, mir=True)
    path("mothdark", [(0, -0.25, 1.65), (0.02, -0.36, 1.56), (0.05, -0.33, 1.48)], 0.028, 0.015)
    for s in (-1, 1):
        a = [(0.09 * s, -0.08, 1.92), (0.25 * s, -0.12, 2.2), (0.52 * s, -0.15, 2.36)]
        path("mothdark", a, 0.025, 0.012)
        for i in range(6):
            p = Vector(a[0]).lerp(Vector(a[1]), i / 3) if i < 3 else Vector(a[1]).lerp(Vector(a[2]), (i - 3) / 2.5)
            limb("cloth", p, p + Vector((-0.02 * s + 0.08 * s * (i > 2), 0, 0.17)), 0.022, 0.006, n=4); limb("cloth", p, p + Vector((0.13 * s, 0, -0.12)), 0.022, 0.006, n=4)
        up = [(0.12 * s, 0.24, 1.5), (0.75 * s, 0.36, 1.78), (1.12 * s, 0.38, 1.5), (0.98 * s, 0.4, 0.98), (0.3 * s, 0.32, 0.82)]
        lo = [(0.12 * s, 0.28, 1.05), (0.9 * s, 0.42, 0.95), (0.95 * s, 0.44, 0.45), (0.6 * s, 0.46, 0.12), (0.2 * s, 0.36, 0.25)]
        sheet("moth", *up); sheet("mothdark", *lo)
        ball("fungusin", (0.75 * s, 0.35, 1.38), (0.17, 0.02, 0.17), sub=2); ball("black", (0.75 * s, 0.335, 1.38), (0.09, 0.02, 0.09), sub=2)
        path("cloth", [(0.98 * s, 0.37, 1.02), (1.1 * s, 0.35, 1.48), (0.76 * s, 0.33, 1.75), (0.15 * s, 0.2, 1.5)], 0.03, n=4)
        path("cloth", [(0.93 * s, 0.4, 0.9), (0.94 * s, 0.41, 0.46), (0.6 * s, 0.43, 0.14)], 0.025, n=4)
    path("mothdark", [(0.28, -0.05, 1.3), (0.48, -0.2, 1.1), (0.4, -0.46, 1.2)], 0.075, 0.05); path("mothdark", [(-0.28, -0.05, 1.3), (-0.48, -0.2, 1.05), (-0.35, -0.46, 1.05)], 0.075, 0.05)
    limb("bone", (0.4, -0.48, 1.12), (0.4, -0.48, 1.45), 0.055, n=8); path("grey", [(0.4, -0.48, 1.47), (0.44, -0.5, 1.6), (0.38, -0.48, 1.78)], 0.022, 0.006, n=4); disc("brass", (0.4, -0.48, 1.12), 0.13, 0.03, 9)
    box("side_color", (-0.42, -0.5, 0.86), (0.42, 0.06, 0.5), rot=(0, 0, 0.1), top=0.9)
    for x, z in ((-0.54, 0.8), (-0.36, 0.92), (-0.33, 0.72)):
        limb("black", (x, -0.532, z), (x, -0.537, z), 0.055, n=7)
    path("brass", [(-0.2, -0.24, 1.42), (0, -0.33, 1.15), (0.2, -0.24, 1.42)], 0.018, n=4); ring("brass", (0, -0.35, 1.06), 0.08, 0.02, rot=(PI / 2, 0, 0), n=10)


@model(None)
def dry_ferry():
    patch("sand", 4.2, 0.1, 27, 1.1, 0.72)
    stones("stonelight", [(-3.6, -1.2, 0.2), (-2.8, -1.9, 0.26), (2.9, -1.8, 0.22), (3.7, 0.5, 0.3), (0.6, -2.4, 0.18), (-3.9, 0.6, 0.22)], z=0.05)
    put(lambda: hull("wood", 6.6, 2.2, 0.75, 1.75, 0.72, 0.55), (0, 0.3, 0))
    put(lambda: hull("teal", 6.7, 2.28, 1.55, 1.72, 0.985, 0.55), (0, 0.3, 0))
    put(lambda: hull("bark", 6.1, 1.9, 1.66, 1.76, 0.99, 0.4), (0, 0.3, 0))
    for x in (-1.6, 1.5):
        limb("iron", (x, -1.0, 0.6), (x, 1.6, 0.6), 0.07)
        for y in (-1.02, 1.62):
            wheel(x, y, 0.6, 0.58, turn=PI / 2)
    box("woodlight", (1.0, 0.3, 2.45), (1.9, 1.5, 1.4), top=0.95); prism("teal", (1.0, 0.3, 3.12), 1.95, 2.3, 0.75, PI / 2)
    door(-0.47, 0.5, 1.05, x=1.4, z=1.8, t=0.05); win(0.6, -0.48, 2.6, 0.38, 0.38); win(0.02, 0.3, 2.6, 0.4, 0.38, side=True)
    limb("iron", (1.5, 0.6, 3.5), (1.5, 0.6, 4.3), 0.09, n=7)
    limb("wood", (-1.3, 0.3, 1.7), (-1.3, 0.3, 4.6), 0.075)
    limb("dark", (-1.3, 0.3, 4.4), (0.3, 0.3, 3.8), 0.015, n=4); limb("dark", (-1.3, 0.3, 4.4), (-3.1, 0.3, 2.3), 0.015, n=4)
    for i, m_ in enumerate(("cloth", "rival", "cloth", "ochre")):
        t = 0.2 + i * 0.19; x, z = -1.3 - 1.8 * t, 4.4 - 2.1 * t
        sheet(m_, (x - 0.13, 0.28, z - 0.13), (x + 0.16, 0.28, z + 0.13), (x + 0.16, 0.26, z - 0.42), (x - 0.13, 0.26, z - 0.5))
    limb("woodlight", (1.6, -1.05, 1.95), (3.3, -1.2, 1.25), 0.04); box("woodlight", (3.55, -1.22, 1.15), (0.6, 0.05, 0.24), rot=(0, 0.4, 0))
    ring("wine", (-0.3, -0.92, 1.95), 0.24, 0.07, rot=(PI / 2, 0, 0), n=12)
    guy(-2.2, 0.2, 1.72, 0.2, body="teal", hat="wheat", left=(0.4, -0.35, 1.25), right=(-0.1, -0.4, 1.45), legs="dark", extra=lambda: limb("woodlight", (1.3, 0.1, 0.05), (-0.95, -0.75, 2.45), 0.03))
    barrel(-0.5, 0.9, 1.75); path("dark", [(-3.0, 0.1, 2.0), (-3.4, -0.5, 1.0), (-3.3, -1.0, 0.15)], 0.03, n=4)
    path("iron", [(-3.3, -1.0, 0.75), (-3.3, -1.05, 0.12)], 0.05); path("iron", [(-3.65, -1.05, 0.38), (-3.3, -1.08, 0.12), (-2.95, -1.05, 0.38)], 0.05)
    guy(-1.9, -1.95, 0.08, PI - 0.2, sash="side_color", k=0.9, left=(0.45, -0.25, 1.5), right=(-0.4, -0.2, 0.85), extra=None)
    for i in range(3):
        box("woodlight", (-0.7, -1.9, 0.13 + i * 0.07), (1.3, 0.28 - i * 0.03, 0.06), rot=(0, 0, 0.1 + 0.08 * i))


@model(None)
def slow_court():
    patch("grass", 4.0, 0.12, 29, 1.05, 0.72)
    def judge(k, wig, m="stone"):
        box("stonedark", (0, 0.4, 0.75), (1.7, 1.3, 1.5), top=0.93); box("stonedark", (0, 1.0, 1.9), (1.7, 0.35, 2.4), top=0.8)
        box(m, (0.36, -0.35, 1.45), (0.52, 1.3, 0.5), mir=True); box(m, (0.36, -0.85, 0.75), (0.48, 0.45, 1.3), top=0.95, mir=True); box(m, (0.36, -1.0, 0.13), (0.5, 0.75, 0.25), mir=True)
        box(m, (0, 0.35, 2.3), (1.15, 0.8, 1.35), top=1.2)
        box(m, (0.82, 0.25, 2.4), (0.4, 0.5, 0.95), mir=True); box(m, (0.8, -0.3, 1.95), (0.36, 1.05, 0.35), mir=True)
        box(m, (0, 0.2, 3.35), (0.68, 0.7, 0.8), top=0.92); box(m, (0, -0.2, 3.3), (0.17, 0.16, 0.3), top=0.6)
        box("black", (0.17, -0.155, 3.45), (0.17, 0.04, 0.06), mir=True); box("stonedark", (0, -0.17, 3.55), (0.6, 0.12, 0.1)); box("black", (0, -0.16, 3.1), (0.3, 0.04, 0.035))
        if wig:
            for z in (3.0, 3.25, 3.5):
                limb("stonelight", (0.42, 0.0, z), (0.42, 0.45, z), 0.14, n=7, mir=True)
            limb("stonelight", (-0.36, 0.2, 3.78), (0.36, 0.2, 3.78), 0.2, n=7)
        ball("moss", (0.55, 0.4, 3.02), (0.4, 0.35, 0.14), sub=1); ball("moss", (-0.3, -0.35, 1.72), (0.3, 0.4, 0.1), sub=1)
    put(lambda: judge(1, True), (0.1, 0.85, 0.05), 0, 1.15)
    put(lambda: judge(1, False, "rock"), (-2.35, 0.65, 0.05), 0.25, 0.9); put(lambda: judge(1, False, "stonelight"), (2.45, 0.65, 0.05), -0.25, 0.86)
    limb("stonedark", (1.05, -0.55, 2.05), (1.05, -0.55, 2.95), 0.09); limb("stonedark", (0.72, -0.55, 3.05), (1.38, -0.55, 3.05), 0.22, n=8)
    put(lambda: (ball("feather", (0, 0, 0.16), (0.11, 0.2, 0.12), sub=1), ball("feather", (0, -0.17, 0.3), 0.08, sub=1), limb("ochre", (0, -0.22, 0.3), (0, -0.34, 0.28), 0.03, 0, n=4)), (-2.35, 0.75, 3.45), 0.6)
    guy(-0.2, -1.8, 0.1, PI + 0.15, sash="side_color", left=(0.3, -0.45, 1.35), right=(-0.35, -0.45, 1.2), extra=lambda: (sheet("paper", (-0.38, -0.5, 1.5), (0.33, -0.5, 1.5), (0.33, -0.52, 0.25), (-0.38, -0.52, 0.4)), limb("paper", (-0.42, -0.5, 1.5), (0.37, -0.5, 1.5), 0.05)))
    guy(1.5, -1.9, 0.1, PI - 0.5, body="rival", hat="dark", left=(0.15, -0.3, 1.1), right=(-0.12, -0.3, 1.15), legs="dark")
    for x, y in ((-3.3, -1.0), (3.2, -0.9), (-1.5, -1.9)): tuft(x, y, 0.08)


@model(None)
def retired_regiment():
    patch("grass", 2.4, 0.08, 31, 1.15, 0.85)
    def sitting():
        box("brown", (0, 0.15, 0.42), (1.05, 0.9, 0.35)); box("brown", (0, 0.6, 0.95), (1.05, 0.25, 1.2), rot=(-0.12, 0, 0), top=0.85); box("bark", (0.52, 0.1, 0.72), (0.2, 0.9, 0.35), mir=True)
        ring("brown", (0.52, -0.33, 0.85), 0.05, 0.05, rot=(PI / 2, 0, 0), n=8, mir=True)
        box("cloth", (0, 0.44, 1.3), (0.7, 0.12, 0.35), rot=(-0.12, 0, 0))
        limb("olive", (0.17, 0.15, 0.72), (0.2, -0.45, 0.68), 0.12, 0.1); limb("olive", (0.2, -0.45, 0.68), (0.22, -0.55, 0.12), 0.1, 0.08); box("dark", (0.22, -0.65, 0.07), (0.17, 0.33, 0.13))
        limb("olive", (-0.17, 0.15, 0.72), (-0.24, -0.45, 0.72), 0.12, 0.1); limb("woodlight", (-0.24, -0.42, 0.72), (-0.3, -0.95, 0.2), 0.06, 0.04); ball("woodlight", (-0.3, -0.98, 0.17), 0.07, sub=1)
        box("olive", (0, 0.18, 1.08), (0.56, 0.38, 0.7), top=1.15); ball("skindark", (0, 0.1, 1.66), (0.18, 0.18, 0.2))
        for s in (-1, 1):
            path("white", [(0, -0.1, 1.6), (0.17 * s, -0.13, 1.57), (0.3 * s, -0.08, 1.64)], 0.055, 0.02)
        cone("iron", (0, 0.12, 1.84), 0.3, 0.28, 0.04, n=10); ball("iron", (0, 0.12, 1.84), (0.21, 0.21, 0.17), sub=2); eyes("black", 0.07, -0.07, 1.68, 0.03)
        for i in range(4):
            box("rival" if i % 2 else "ochre", (0.08 + 0.09 * i - 0.05, -0.05, 1.3), (0.06, 0.04, 0.1)); disc("brass", (0.08 + 0.09 * i - 0.05, -0.06, 1.2), 0.04, 0.05, 7)
        path("olive", [(0.32, 0.15, 1.32), (0.55, 0.0, 1.05), (0.42, -0.42, 1.05)], 0.1, 0.08); path("olive", [(-0.32, 0.15, 1.32), (-0.56, -0.05, 1.05), (-0.42, -0.4, 1.12)], 0.1, 0.08)
        ball("skindark", (0.42, -0.45, 1.05), 0.08, sub=1); ball("skindark", (-0.42, -0.43, 1.12), 0.08, sub=1)
        cone("bone", (0.42, -0.5, 1.12), 0.07, 0.085, 0.14, n=8)
    put(sitting, (0.1, 0.35, 0.08), -0.15)
    def sword():
        limb("steel", (0, 0, 0), (0, 0, 1.5), 0.05, n=4); box("brass", (0, 0, 1.5), (0.45, 0.08, 0.07)); limb("brown", (0, 0, 1.5), (0, 0, 1.78), 0.035); ball("brass", (0, 0, 1.82), 0.06, sub=1)
        path("leafdark", [(0.1, -0.05, 0), (-0.08, -0.08, 0.35), (0.09, -0.06, 0.7), (-0.08, -0.08, 1.05), (0.07, -0.06, 1.4), (0.2, -0.05, 1.75)], 0.03, 0.015, n=4)
        for i in range(8):
            ball("leaf", (0.15 * (-1) ** i, -0.09, 0.25 + i * 0.18), (0.1, 0.05, 0.08), sub=1)
        for z in (0.55, 0.95, 1.3): limb("olive", (0.05, -0.12, z), (0.09, -0.14, z - 0.25), 0.03, 0.01, n=5)
    for x, y in ((1.35, 0.35), (1.85, 0.05), (2.25, 0.5)): put(sword, (x, y, 0.08), 0.2 * x, 0.95)
    box("dirt", (1.8, 0.25, 0.12), (1.5, 0.9, 0.12))
    def helmet():
        ball("iron", (0, 0, 0.2), (0.28, 0.28, 0.2)); disc("dirt", (0, 0, 0.36), 0.18, 0.05)
    cone("iron", (-1.25, -0.5, 0.2), 0.16, 0.32, 0.28, n=10); disc("dirt", (-1.25, -0.5, 0.32), 0.27, 0.05)
    for a in range(5):
        t = a * 1.26; limb("leaf", (-1.25 + 0.1 * C(t), -0.5 + 0.1 * SN(t), 0.3), (-1.25 + 0.2 * C(t), -0.5 + 0.2 * SN(t), 0.65), 0.018, n=4); ball("ochre" if a % 2 else "rival", (-1.25 + 0.2 * C(t), -0.5 + 0.2 * SN(t), 0.67), 0.07, sub=1)
    box("side_color", (-1.55, 0.6, 0.85), (0.85, 0.12, 1.3), rot=(-0.2, 0, 0.3), top=0.8); box("steel", (-1.6, 0.52, 0.9), (0.2, 0.12, 0.6), rot=(-0.2, 0, 0.3))
    limb("wood", (-0.8, 1.35, 0), (-0.8, 1.35, 3.0), 0.05); sheet("cloth", (-0.8, 1.33, 2.95), (-0.8, 1.33, 2.05), (0.05, 1.33, 2.2), (0.35, 1.33, 2.55), (0.1, 1.33, 2.9)); sheet("rival", (-0.8, 1.3, 2.6), (-0.8, 1.3, 2.4), (0.2, 1.3, 2.45), (0.25, 1.3, 2.65))


@model(None)
def unpacked_circus():
    patch("dirt", 3.8, 0.08, 33, 1, 0.8)
    box("wood", (0, 0.8, 0.95), (4.0, 1.7, 0.18)); box("wine", (0, 1.35, 1.95), (3.9, 0.7, 1.9))
    for x in (-1.5, 1.5):
        for y in (-0.05, 1.65): wheel(x, y, 0.55, 0.52, turn=PI / 2)
    box("woodlight", (0, -0.65, 0.95), (3.6, 1.25, 0.1))
    for x in (-1.6, 1.6): limb("wood", (x, -1.15, 0), (x, -1.15, 0.95), 0.06)
    for i in range(8):
        x = -1.75 + i * 0.5
        sheet("cloth" if i % 2 else "rival", (x - 0.25, 1.1, 3.35), (x + 0.25, 1.1, 3.35), (x + 0.25, -0.75, 2.75), (x - 0.25, -0.75, 2.75))
        sheet("cloth" if i % 2 else "rival", (x - 0.25, -0.76, 2.75), (x + 0.25, -0.76, 2.75), (x, -0.8, 2.42))
    for x in (-1.95, 1.95): limb("woodlight", (x, -0.75, 1.0), (x, -0.75, 2.78), 0.05)
    box("wine", (0, 1.35, 3.05), (3.9, 0.75, 0.6), top=0.95)
    for i in range(4):
        box("plum", (-1.4 + i * 0.35, 0.95, 1.95), (0.3, 0.09, 1.75), rot=(0, 0, 0.3 * (-1) ** i)); 
    box("black", (0.75, 0.97, 1.9), (1.7, 0.05, 1.55)); ball("ochre", (0.75, 0.93, 2.05), (0.45, 0.03, 0.45)); ball("plum", (0.85, 0.9, 2.1), (0.36, 0.03, 0.36))
    ball("ochre", (0.15, -0.6, 1.4), 0.4, sub=2); ring("rival", (0.15, -0.6, 1.4), 0.4, 0.035, rot=(0.4, 0.3, 0), n=14)
    guy(0.15, -0.6, 1.76, 0.1, body="plum", left=(0.62, -0.1, 1.6), right=(-0.62, -0.1, 1.5), legs="cloth", k=0.62)
    for x, z in ((-0.4, 3.15), (0.1, 3.4), (0.55, 3.2)): ball("glow_amber", (x, -1.0, z - 0.55), 0.06, sub=1)
    for s in (-1, 1): limb("dark", (1.95 * s, -0.75, 2.75), (2.35 * s, -1.0, 2.2), 0.02); ball("glow_amber", (2.35 * s, -1.0, 2.1), 0.12, sub=1)
    guy(-1.35, -0.7, 1.0, 0.2, body="wine", legs="dark", hat=None, left=(0.6, -0.2, 1.75), right=(-0.3, -0.4, 1.35), k=0.85, extra=lambda: (tophat("dark", "rival", 1.8, 0.15), cone("brass", (-0.15, -0.6, 1.5), 0.18, 0.04, 0.3, rot=(PI / 2 + 0.3, 0, 0), n=8)))
    for i, (x, y) in enumerate(((-1.7, -2.3), (-0.65, -2.5), (0.45, -2.4), (1.5, -2.2))):
        guy(x, y, 0.06, PI + 0.1 * (1.5 - i), sash="side_color", hat="wheat" if i % 2 else None, k=0.85, left=(0.3, -0.35, 1.5) if i % 2 else (0.42, -0.2, 0.85), right=(-0.12, -0.4, 1.4) if i % 2 else (-0.5, -0.1, 1.9))


# --- Chains of events

@model(None)
def the_egg():
    rnd = random.Random(8)
    patch("dirt", 3.0, 0.1, 35)
    for i in range(16):
        t = i * PI / 8; h = 0.5 if SN(t) > -0.3 else 0.22
        ball("dirt" if i % 3 else "rock", (2.15 * C(t), 0.2 + 1.9 * SN(t), 0.15), (0.6, 0.55, h * rnd.uniform(0.8, 1.3)), rot=(0, 0, t), sub=1)
    disc("ash", (0, 0.2, 0.12), 1.6, 0.06, 14)
    def egg():
        rings = []
        for z, r in ((0.02, 0.3), (0.2, 0.78), (0.6, 1.08), (1.1, 1.15), (1.6, 1.0), (2.1, 0.7), (2.45, 0.35), (2.58, 0.08)):
            rings.append([(r * C(i * PI / 7), r * SN(i * PI / 7), z) for i in range(14)])
        loft("slate", rings)
        for j, (z, r, tilt) in enumerate(((0.45, 1.02, 0.5), (0.95, 1.16, 0.1), (1.45, 1.06, -0.3), (1.9, 0.83, -0.6))):
            for i in range(9):
                t = i * 2 * PI / 9 + (j % 2) * PI / 9
                box("mothdark" if (i + j) % 3 else "stonedark", (r * C(t), r * SN(t), z), (0.09, 0.44 * r, 0.42), rot=(0, tilt, t), top=0.55)
        path("glow_amber", [(-0.62, -0.98, 1.75), (-0.42, -1.12, 1.5), (-0.55, -1.12, 1.28), (-0.28, -1.2, 1.05), (-0.4, -1.18, 0.8)], 0.04, 0.02, n=4)
        path("glow_amber", [(-0.42, -1.12, 1.5), (-0.12, -1.12, 1.55), (0.05, -1.08, 1.75)], 0.03, 0.015, n=4)
    put(egg, (0, 0.2, 0.1), 0, 1.05)
    for z, r in ((0.8, 1.27), (1.75, 1.06)): ring("cloth", (0, 0.2, z), r, 0.035, n=20)
    path("cloth", [(-1.1, -0.35, 0.8), (-1.7, -1.1, 0.7), (-2.0, -1.55, 1.0)], 0.03, n=4); path("cloth", [(1.0, -0.5, 0.8), (1.6, -1.3, 0.8), (1.75, -1.75, 0.95)], 0.03, n=4)
    guy(-2.2, -1.85, 0.05, 0.5 - PI / 2 - 0.2, sash="side_color", left=(0.2, 0.45, 1.05), right=(-0.2, 0.45, 1.1))
    guy(1.9, -2.05, 0.05, 0.2, sash="side_color", hat="wheat", left=(0.15, 0.45, 1.05), right=(-0.2, 0.4, 1.1))
    for x, y in ((-0.6, -1.7), (0.3, -1.95), (0.9, -1.6)): cone("grey", (x, y, 0.14), 0.12, 0, 0.18, rot=(0.5, x, 0), n=4)


@model(None)
def the_heir_probably():
    human("skin", "wine", "dark", (0.62, -0.3, 1.62), (-0.55, -0.12, 0.72), w=0.86, head=0.19)
    cone("wine", (0, 0.05, 0.75), 0.42, 0.27, 0.75, n=8); box("cloth", (0, -0.17, 1.12), (0.2, 0.09, 0.55)); box("wine", (0.2, -0.17, 1.15), (0.14, 0.1, 0.6), mir=True)
    for z in (0.95, 1.12, 1.29): ball("brass", (0.15, -0.23, z), 0.025, sub=1, mir=True)
    box("ochre", (0.34, 0, 1.43), (0.22, 0.27, 0.06), mir=True)
    for i in range(5): limb("ochre", (0.27 + i * 0.04, -0.14, 1.42), (0.27 + i * 0.04, -0.15, 1.3), 0.014, n=4)
    for i in range(3): limb("ochre", (-0.27 - i * 0.04, -0.14, 1.42), (-0.27 - i * 0.04, -0.15, 1.33), 0.014, n=4)
    ball("bark", (0, 0.06, 1.74), (0.195, 0.17, 0.17), sub=2); eyes("black", 0.075, -0.205, 1.74, 0.032); limb("skin", (0, -0.19, 1.71), (0, -0.25, 1.68), 0.03, n=5)
    cone("paper", (0, 0.02, 1.9), 0.17, 0.19, 0.12, n=10)
    for x, y, t in circle(6, 0.18, 0.3): box("paper", (x, 0.02 + y, 2.02), (0.02, 0.17, 0.19), rot=(0, 0.15 if t else 0, t), top=0.1)
    ball("rival", (0, -0.17, 1.92), 0.035, sub=1)
    path("bark", [(0, -0.21, 1.64), (0.1, -0.21, 1.66)], 0.02); path("bark", [(0, -0.21, 1.64), (-0.1, -0.21, 1.66)], 0.02)
    limb("paper", (0.6, -0.34, 1.68), (0.67, -0.3, 1.68), 0.05, n=7); box("paper", (0.66, -0.37, 1.95), (0.42, 0.02, 0.55), rot=(0, 0.08, 0)); disc("rival", (0.74, -0.385, 1.78), 0.05, 0.02, 8)
    for i in range(4): box("dark", (0.65, -0.385, 2.13 - i * 0.07), (0.3 - 0.05 * (i % 2), 0.01, 0.018), rot=(0, 0.08, 0))
    box("brown", (-0.6, -0.12, 0.38), (0.28, 0.85, 0.55)); box("bark", (-0.6, -0.12, 0.38), (0.3, 0.09, 0.57)); ring("bark", (-0.58, -0.12, 0.68), 0.1, 0.025, rot=(0, PI / 2, 0), n=8)
    sheet("cloth", (-0.76, -0.4, 0.62), (-0.76, -0.2, 0.62), (-0.8, -0.18, 0.3), (-0.79, -0.36, 0.34)); box("side_color", (-0.752, 0.12, 0.42), (0.02, 0.2, 0.17)); box("ochre", (-0.752, -0.42, 0.24), (0.02, 0.15, 0.13))
    sheet("wine", (-0.3, 0.2, 1.4), (0.3, 0.2, 1.4), (0.5, 0.75, 0.06), (-0.5, 0.75, 0.06)); sheet("wine", (-0.5, 0.75, 0.05), (0.5, 0.75, 0.05), (0.55, 1.35, 0.04), (-0.35, 1.45, 0.04))
    for x, y, z in ((0.2, 0.62, 0.4), (-0.15, 0.95, 0.07), (0.3, 1.1, 0.07)): box("ochre", (x, y, z), (0.16, 0.14, 0.04), rot=(-0.6 if z > 0.1 else 0, 0, 0.3))
    def hen():
        ball("white", (0, 0, 0.26), (0.15, 0.22, 0.15), sub=2); limb("white", (0, -0.12, 0.33), (0, -0.2, 0.5), 0.08, 0.06); ball("white", (0, -0.21, 0.52), 0.075, sub=1); limb("ochre", (0, -0.26, 0.52), (0, -0.36, 0.5), 0.03, 0, n=4)
        box("rival", (0, -0.2, 0.61), (0.03, 0.1, 0.07)); limb("white", (0, 0.15, 0.3), (0, 0.32, 0.48), 0.09, 0.03, n=5); limb("ochre", (0.06, 0, 0.14), (0.06, -0.02, 0), 0.018, mir=True); box("ochre", (0.06, -0.05, 0.015), (0.07, 0.13, 0.02), mir=True)
    put(hen, (0.72, -0.72, 0), 0.5, 1.05)


# --- Dioramas

@scene
def half_a_bridge():
    def h(x, y):
        e1, e2 = -2.3 + 0.35 * SN(y * 1.3), 2.6 + 0.3 * SN(y * 1.7 + 1)
        if x < e1: return 3.0 + 0.12 * SN(x + y)
        if x > e2: return 3.2 + 0.15 * SN(x * 1.4)
        return 0.35
    def m(x, y, z):
        if 0.75 < z < 2.85: return "rock"
        if z <= 0.75: return "rockdark"
        if abs(y + 0.4) < 0.85: return "dirt"
        return "grass"
    terrain(14, 9, h, m, 34, 18, 3)
    box("water", (0.15, 0, 0.42), (4.4, 8.7, 0.1))
    stones("rock", [(-1.6, -3.4, 0.6), (1.7, -2.6, 0.7), (-1.5, -0.4, 0.5), (1.8, 1.4, 0.6), (0.3, -3.9, 0.35), (0.6, 2.5, 0.4)], z=0.35)
    G = 3.05
    for y in (-1.05, 0.25):
        beam("wood", (-3.0, y, G + 0.05), (0.75, y, G + 0.05), 0.17)
        beam("bark", (-2.4, y, 1.3), (-0.6, y, G), 0.13)
        beam("bark", (-0.75, y, 0.3), (-0.75, y, G), 0.15); beam("bark", (0.55, y, 0.3), (0.55, y, G), 0.15)
    for x in (-0.75, 0.55):
        beam("bark", (x, -1.05, 0.7), (x, 0.25, 2.6), 0.09); beam("bark", (x, 0.25, 0.7), (x, -1.05, 2.6), 0.09)
    for i in range(12):
        box("wood" if i % 3 else "woodlight", (-3.2 + i * 0.32, -0.4, G + 0.18), (0.29, 1.65, 0.08), rot=(0, 0, 0.02 * (i % 3 - 1)))
    box("stonedark", (3.0, -0.4, 1.7), (0.8, 2.1, 3.2), top=0.94)
    beam("wood", (4.3, -1.05, G + 0.32), (2.15, -1.05, G + 0.32), 0.15); beam("wood", (4.3, 0.25, G + 0.32), (1.95, 0.25, G + 0.32), 0.15)
    for y in (-1.2, 0.4):
        for x in (-3.0, -1.6, -0.3): limb("wood", (x, y, G + 0.1), (x, y, G + 1.0), 0.05)
        path("cloth", [(-3.0, y, G + 0.95), (-2.3, y, G + 0.78), (-1.6, y, G + 0.95), (-0.95, y, G + 0.78), (-0.3, y, G + 0.95)], 0.025, n=4)
    plank = lambda: box("woodlight", (0, -0.45, 1.1), (1.7, 0.26, 0.07))
    guy(0.05, -0.75, G + 0.22, PI / 2, sash="side_color", hat="wheat", left=(0.35, -0.45, 1.05), right=(-0.35, -0.45, 1.05), extra=plank)
    guy(-1.45, 0.0, G + 0.22, PI / 2 + 0.1, sash="rival", left=(0.35, -0.45, 1.05), right=(-0.35, -0.45, 1.05), extra=plank)
    guy(0.35, -0.05, G + 0.22, PI / 2, sash="rival", hat="dark", left=(0.15, -0.35, 1.7), right=(-0.4, -0.2, 0.9), extra=lambda: (limb("wood", (0.15, -0.35, 1.6), (0.15, -0.35, 2.0), 0.03), box("iron", (0.15, -0.4, 2.0), (0.12, 0.3, 0.12))))
    put(lambda: cart("none"), (-5.2, -0.5, G), PI / 2 - 0.1)
    for i in range(6): box("woodlight" if i % 2 else "wood", (-5.15, -0.65 + 0.3 * (i % 2), G + 0.68 + 0.09 * (i // 2)), (1.5, 0.27, 0.08))
    guy(-3.75, -2.1, G, 0.3, body="coat", hat="dark", legs="dark", left=(0.3, -0.4, 1.2), right=(-0.4, -0.2, 0.9), extra=lambda: box("paper", (0.2, -0.45, 1.25), (0.35, 0.04, 0.4)))
    # The board that keeps the score of who paid.
    for x in (-5.1, -3.9): limb("wood", (x, 2.2, G), (x, 2.2, G + 2.4), 0.07)
    box("bark", (-4.5, 2.2, G + 1.7), (1.5, 0.1, 1.2))
    for i, (m_, l) in enumerate((("side_color", 0.95), ("rival", 0.7), ("ochre", 0.2))): box(m_, (-5.1 + l / 2, 2.12, G + 2.05 - i * 0.34), (l, 0.06, 0.2))
    pine(-6.2, 3.3, G, 3.6); pine(-2.9, 3.6, G, 3.0)
    # The rich side, with nobody on it yet.
    for x, y, r, hh in ((4.6, 1.9, 0.42, 2.4), (5.3, 2.3, 0.5, 3.1), (5.8, 1.6, 0.34, 1.9), (4.1, 2.6, 0.3, 1.6), (5.9, -2.6, 0.35, 1.9), (5.3, -2.9, 0.25, 1.3)): shard("crystal", (x, y, G + hh * 0.3), r, hh, rot=(0.1 * (x - 5), 0.12 * (y - 2), x))
    stones("stonelight", [(4.0, -2.3, 0.4), (4.6, -2.8, 0.55), (6.3, 0.7, 0.5), (5.9, 3.4, 0.7)], z=G)
    pine(6.2, 3.7, G, 2.8); tuft(4.2, 1.0, G, 1.3); tuft(-4.6, -3.2, G, 1.3); tuft(-3.2, -3.4, G)


@scene
def burning_warehouse():
    terrain(14, 9, lambda x, y: 0.4 + 0.05 * SN(x * 1.3) * C(y), lambda x, y, z: "dirt" if abs(x - 0.5) < 2.4 + 0.5 * SN(y * 2) or y < -2.6 + 0.5 * SN(x * 2) else "grass", 24, 16, 5)
    G = 0.42
    box("stonedark", (0.8, 1.6, G + 0.1), (8.2, 4.2, 0.25))
    for x in (-3.0, -1.1, 0.8, 2.7, 4.6):
        beam("bark", (x, -0.3, G), (x, -0.3, G + 3.2), 0.16); beam("bark", (x, 3.5, G), (x, 3.5, G + 3.2), 0.16)
        beam("bark", (x, -0.35, G + 3.2), (x, 1.6, G + 4.9), 0.13); beam("bark", (x, 3.55, G + 3.2), (x, 1.6, G + 4.9), 0.13)
    box("wood", (0.8, 3.6, G + 1.7), (7.8, 0.12, 3.1)); box("wood", (4.68, 1.6, G + 1.7), (0.12, 3.9, 3.1))
    for i in range(6): box("wood" if i % 2 else "bark", (-3.06, -0.15 + 0.66 * i + 0.3, G + 1.1 + 0.15 * (i % 2)), (0.1, 0.6, 2.0 + 0.3 * (i % 3)))
    beam("bark", (-3.2, -0.3, G + 3.2), (4.8, -0.3, G + 3.2), 0.16); beam("bark", (-3.2, 1.6, G + 4.9), (4.8, 1.6, G + 4.9), 0.14)
    for i in range(12):   # roof planks, burnt away on the right
        x = -2.95 + i * 0.62
        if i < 6 or i in (8, 11): 
            box("wood" if i % 2 else "bark", (x, 0.6, G + 4.12), (0.56, 2.75 if i < 6 else 1.7, 0.09), rot=(0.717, 0, 0))
        if i < 7: box("bark", (x, 2.6, G + 4.12), (0.56, 2.75, 0.09), rot=(-0.717, 0, 0))
    for x, y, z, k in ((2.4, 2.2, 0.5, 2.6), (3.7, 1.8, 0.4, 2.9), (4.2, 0.7, 0.3, 1.7), (3.1, 1.2, 3.9, 2.0), (1.6, 1.8, 4.3, 1.5), (1.2, 2.7, 0.3, 2.0), (4.3, 2.8, 3.0, 2.2), (2.3, 0.6, 3.6, 1.2)): flames(x, y, G + z, k)
    for x, y, z, r in ((3.3, 2.3, 6.5, 0.75), (2.7, 2.6, 7.2, 0.6), (3.6, 2.9, 7.6, 0.65), (3.1, 3.1, 8.2, 0.42)): ball("ash", (x, y, z), (r, r * 0.9, r * 0.8), sub=1)
    for x, y, z, s in ((-2.3, 0.4, 0, .8), (-1.4, 0.5, 0, .75), (-1.9, 0.45, .8, .7), (-2.3, 1.5, 0, .85), (-1.3, 1.5, 0, .8), (-1.8, 1.5, .85, .8), (-0.4, 1.3, 0, .8), (-0.4, 1.4, .8, .65), (0.6, 1.6, 0, .85), (1.6, 0.9, 0, .8), (-1.2, 2.6, 0, .9), (-2.2, 2.7, 0, .9)): crate(x, y, G + 0.22 + z, s, 0.1 * SN(x * 9), "wood" if x < 0.5 else "ash")
    for x, y in ((0.4, 0.4), (3.3, 0.3)): barrel(x, y, G + 0.22, 0.85, 0.32, "wood" if x < 1 else "ash")
    # Crates carried out.
    guy(-2.6, -1.9, G, -0.7, sash="side_color", hat="wheat", left=(0.3, -0.45, 1.05), right=(-0.3, -0.45, 1.05), extra=lambda: crate(0, -0.6, 0.9, 0.55))
    guy(-0.9, -1.25, G, PI - 0.3, sash="side_color", left=(0.4, -0.3, 1.2), right=(-0.45, -0.1, 1.1))
    guy(-4.6, -0.7, G, -1.4, sash="rival", left=(0.3, -0.45, 1.05), right=(-0.3, -0.45, 1.05), extra=lambda: crate(0, -0.6, 0.9, 0.55))
    crate(-5.6, -2.9, G, 0.75, 0.2); crate(-4.75, -3.1, G, 0.7, -0.1); crate(-5.2, -3.0, G + 0.74, 0.6, 0.4)
    limb("wood", (-6.1, -3.3, G), (-6.1, -3.3, G + 2.0), 0.05); sheet("side_color", (-6.1, -3.3, G + 1.98), (-6.1, -3.3, G + 1.4), (-5.4, -3.3, G + 1.5), (-5.5, -3.3, G + 1.85))
    # Whoever stands at the bucket saves everybody's crates.
    bucket = lambda x, y, z: (cone("iron", (x, y, z), 0.13, 0.18, 0.28, n=8), disc("water", (x, y, z + 0.13), 0.16, 0.02, 8))
    guy(2.2, -1.35, G, PI, sash="rival", hat="dark", left=(0.25, -0.55, 1.5), right=(-0.2, -0.5, 1.2), extra=lambda: bucket(0.05, -0.68, 1.45))
    for i in range(9):
        ball("water", (2.15 + 0.13 * SN(i * 2.4), -0.7 + i * 0.13, G + 1.65 + 0.05 * i - 0.008 * i * i + 0.1 * C(i * 2.1)), 0.05 + 0.012 * (i % 4), sub=1)
    guy(3.6, -2.2, G, PI / 2 + 0.5, sash="ochre", left=(0.35, -0.45, 1.0), right=(-0.35, -0.45, 1.0), extra=lambda: bucket(0, -0.55, 0.9))
    cone("stonedark", (5.1, -2.7, G + 0.35), 0.75, 0.7, 0.75, n=10); disc("water", (5.1, -2.7, G + 0.7), 0.6, 0.06)
    for s in (-1, 1): limb("wood", (5.1 + 0.68 * s, -2.7, G + 0.5), (5.1 + 0.68 * s, -2.7, G + 2.0), 0.06)
    limb("wood", (4.3, -2.7, G + 1.9), (5.9, -2.7, G + 1.9), 0.07); limb("cloth", (5.1, -2.7, G + 1.9), (5.1, -2.7, G + 1.1), 0.02); prism("bark", (5.1, -2.7, G + 2.0), 1.3, 1.9, 0.5, PI / 2)
    pine(-5.6, 3.2, G, 3.8); pine(-4.4, 3.7, G, 3.0); tuft(-5.8, 0.8, G, 1.3); tuft(6.2, 0.2, G, 1.2)


@scene
def cracked_dam():
    dy = lambda x: 1.7 + 0.035 * x * x
    def h(x, y):
        s = max(0, abs(x) - 5.0) * 1.7 * max(0.12, min(1, (y + 1.2 if x < 0 else y + 3.2) / 2.2))
        return min(4.6, 0.45 + s) if y < dy(x) - 0.2 else (3.4 if abs(x) < 5.6 else 4.7)
    terrain(14, 9.5, h, lambda x, y, z: "rock" if 0.9 < z < 4.2 and abs(x) > 4.6 else ("mud" if z < 0.9 and abs(x + 0.4 - 0.5 * y) < 1.5 else "grass"), 34, 22, 9)
    G = 0.48
    for i in range(20):
        x = -5.5 + i * 0.58
        for j in range(7):
            box(("stone", "stonedark", "stonelight", "stone")[(i * 3 + j * 5) % 4], (x + (j % 2) * 0.24, dy(x) - 0.25 + j * 0.06, G + 0.28 + j * 0.58), (0.57, 0.8, 0.56), rot=(0, 0, 0.07 * x), top=0.96)
        box("stonelight", (x, dy(x) + 0.15, G + 4.12), (0.6, 1.2, 0.16), rot=(0, 0, 0.07 * x))
    box("water", (0, 3.75, 4.12), (12.0, 1.9, 0.12))
    for x0, s in ((-2.3, -1), (2.4, 1)):
        y0 = dy(x0) - 0.72
        path("black", [(x0, y0 + 0.33, G + 4.0), (x0 + 0.3 * s, y0 + 0.24, G + 3.4), (x0 - 0.1 * s, y0 + 0.14, G + 2.7), (x0 + 0.25 * s, y0 + 0.05, G + 2.0), (x0 + 0.05 * s, y0, G + 1.4)], 0.07, 0.05, n=4)
        path("black", [(x0 - 0.1 * s, y0 + 0.14, G + 2.7), (x0 - 0.6 * s, y0 + 0.12, G + 2.3)], 0.05, 0.02, n=4)
    for x, z, l in ((-2.3, 2.7, 1.15), (2.45, 2.0, 1.0), (0.1, 1.5, 0.75)):
        y = dy(x) - 0.65
        path("water", [(x, y + 0.2, G + z), (x - 0.05, y - l * 0.5, G + z - 0.15), (x - 0.1, y - l, G + z * 0.5), (x - 0.12, y - l * 1.15, G + 0.05)], 0.1, 0.17, n=6)
        disc("water", (x - 0.12, y - l * 1.2, G + 0.04), 0.62, 0.07, 10)
    path("water", [(-2.4, 0.0, G - 0.04), (-1.4, -1.2, G - 0.04), (-1.5, -2.6, G - 0.04), (-2.0, -4.6, G - 0.04)], 0.3, 0.42, n=8); path("water", [(2.3, 0.2, G - 0.06), (0.6, -0.6, G - 0.06), (-1.2, -1.5, G - 0.06)], 0.24, 0.3, n=8)
    def crew(x, m_, s):
        for a in (-0.75, 0.75):
            for b in (0, 0.8): limb("woodlight", (x + a, dy(x) - 1.55 + b, G), (x + a, dy(x) - 1.55 + b, G + 2.9), 0.05)
            limb("wood", (x + a, dy(x) - 1.55, G + 0.3), (x - a, dy(x) - 1.55, G + 1.5), 0.035)
        for z in (1.5, 2.8):
            for i in range(3): box("wood", (x, dy(x) - 1.45 + i * 0.29, G + z), (1.8, 0.26, 0.06))
        guy(x - 0.3, dy(x) - 1.15, G + 1.55, PI, sash=m_, left=(0.25, -0.4, 1.4), right=(-0.25, -0.4, 1.4), extra=lambda: box("stonelight", (0, -0.52, 1.4), (0.45, 0.3, 0.3)))
        flag(x + 0.95 * s, dy(x) - 1.6, G + 3.6, 0.5, 0.95, pole=G, m=m_)
    crew(-3.9, "side_color", -1); crew(3.75, "rival", 1)
    put(lambda: cart("stone"), (-4.0, -1.9, G), PI - 0.5); guy(-3.35, -0.75, G, PI - 0.3, sash="side_color", hat="wheat", left=(0.35, -0.3, 1.0), right=(-0.35, -0.3, 1.0))
    guy(-4.9, -2.6, G, PI - 0.9, sash="side_color", left=(0.3, -0.5, 1.05), right=(-0.3, -0.5, 1.05))
    put(lambda: cart("stone"), (3.7, -1.5, G), PI + 0.7); guy(2.2, -1.1, G, 1.9, sash="rival", hat="dark", left=(0.45, -0.35, 1.45), right=(-0.4, -0.2, 0.9), legs="dark")
    guy(4.5, -2.5, G, PI + 0.8, sash="rival", left=(0.3, -0.5, 1.05), right=(-0.3, -0.5, 1.05))
    guy(1.35, -1.35, G, -1.3, sash="side_color", hat="wheat", left=(0.45, -0.35, 1.3), right=(-0.4, -0.2, 0.9))
    # The farm that is in the way.
    box("cloth", (1.2, -3.6, G + 0.5), (1.3, 1.0, 0.95)); prism("bark", (1.2, -3.6, G + 0.95), 1.4, 1.65, 0.65, PI / 2); box("side_color", (0.9, -4.12, G + 0.35), (0.34, 0.05, 0.65)); win(1.5, -4.12, G + 0.6, 0.25, 0.25)
    for i in range(4):
        for j in range(4): limb("wheat", (2.6 + i * 0.42, -4.2 + j * 0.35, G), (2.63 + i * 0.42, -4.2 + j * 0.35, G + 0.42), 0.09, 0.04, n=5)
    pine(-6.3, 3.6, 4.6, 2.8); pine(6.4, 3.4, 4.6, 3.2); pine(6.4, -0.4, 2.5, 2.2); pine(-6.3, -1.9, 0.5, 2.3)


@scene
def lava_gates():
    cx, cy = 0.8, 2.6
    chans = [((-0.7, 1.4), (-3.0, 0.0), (-6.0, -0.9)), ((0.6, 1.1), (0.4, -1.4), (-0.6, -4.4)), ((2.2, 1.5), (4.0, 0.2), (6.8, -0.8))]
    def dist(x, y):
        best = 9
        for c_ in chans:
            for a, b in zip(c_, c_[1:]):
                p, q, r = Vector(a), Vector(b), Vector((x, y))
                t = max(0, min(1, (r - p).dot(q - p) / (q - p).length_squared)); best = min(best, (p + (q - p) * t - r).length)
        return best
    def h(x, y):
        r = math.hypot(x - cx, (y - cy) * 1.05)
        z = 0.7 + max(0, 3.3 - r) * 1.75
        if r < 0.85: z = 4.0
        return z - (0.32 if dist(x, y) < 0.5 and r > 1.0 else 0)
    terrain(14, 9.6, h, lambda x, y, z: "rockdark" if math.hypot(x - cx, y - cy) < 3.7 else ("ash" if dist(x, y) < 0.9 else ("rock" if y > 1 else "grass")), 44, 30, 7)
    zt = lambda x, y: h(x, y)
    disc("flame", (cx, cy, 4.55), 0.85, 0.12, 12); disc("flameyellow", (cx - 0.1, cy - 0.1, 4.62), 0.45, 0.06, 10)
    def lava(c_, stop=1.0, w=0.32):
        pts = []
        for a, b in zip(c_, c_[1:]):
            for i in range(9): pts.append(Vector(a).lerp(Vector(b), i / 9))
        pts = pts[:int(len(pts) * stop)]
        top = Vector((cx + (c_[0][0] - cx) * 0.45, cy + (c_[0][1] - cy) * 0.45))
        pts = [top.lerp(Vector(c_[0]), i / 5) for i in range(5)] + pts
        for i, (p, q) in enumerate(zip(pts, pts[1:])):
            limb("flame", (p.x, p.y, min(4.4, zt(p.x, p.y)) - 0.02), (q.x, q.y, min(4.4, zt(q.x, q.y)) - 0.02), w * (1 + 0.14 * SN(i * 1.9)), n=7)
            if i % 3 == 0: ball("ash", (p.x + 0.12, p.y + 0.05, min(4.4, zt(p.x, p.y)) + w * 0.9), (0.2, 0.15, 0.07), sub=1)
            if i % 3 == 1: ball("flameyellow", (p.x - 0.1, p.y, min(4.4, zt(p.x, p.y)) + w * 0.9), (0.15, 0.11, 0.07), sub=1)
        return pts
    lava(chans[0], 0.42); lava(chans[1], 0.45); lava(chans[2])
    def gate(m_, down=True):
        for s in (-1, 1):
            box("stonedark", (0.85 * s, 0, 0.85), (0.5, 0.65, 1.9), top=0.88); box("stonelight", (0.85 * s, 0, 1.85), (0.55, 0.7, 0.14))
            box(m_, (0.85 * s, -0.35, 1.1), (0.26, 0.05, 0.75))
        limb("wood", (-1.0, 0, 2.15), (1.0, 0, 2.15), 0.11); limb("iron", (0.95, 0, 2.15), (1.2, 0, 2.15), 0.3, n=10)
        z = 0.65 if down else 1.65
        box("iron", (0, 0, z), (1.25, 0.16, 1.2))
        for x in (-0.35, 0.35): limb("dark", (x, 0, z + 0.5), (x, 0, 2.1), 0.025, n=4)
        for i in range(3): box("stone", (0, -0.12, z - 0.4 + i * 0.4), (1.25, 0.14, 0.1))
    a, b = (-3.0, 0.0), (0.3, -1.75)
    put(lambda: gate("side_color"), (-2.95, 0.05, zt(-3, 0) - 0.05), -1.08, 0.95); put(lambda: gate("rival"), (0.33, -1.3, zt(0.4, -1.3) - 0.05), 0, 0.95); put(lambda: gate("ochre", False), (4.1, 0.15, zt(4.1, .15) - 0.05), 1.25, 0.95)
    G = 0.68
    guy(-3.3, -1.45, G, 2.3, sash="side_color", left=(0.35, -0.5, 1.2), right=(-0.3, -0.5, 1.3)); guy(-4.0, 1.25, G + 0.05, 0.4, sash="side_color", hat="wheat", left=(0.35, -0.3, 1.6), right=(-0.4, -0.2, 0.9))
    guy(1.75, -1.75, G, PI + 0.6, sash="rival", hat="dark", left=(0.2, -0.45, 1.7), right=(-0.2, -0.45, 1.6)); guy(-0.75, -2.1, G, 2.4, sash="rival", left=(0.3, -0.5, 1.05), right=(-0.3, -0.5, 1.05), extra=lambda: box("stonelight", (0, -0.55, 1.05), (0.5, 0.35, 0.35)))
    guy(3.1, -2.1, G, 2.5, sash="ochre", left=(0.55, -0.2, 1.95), right=(-0.55, -0.2, 1.95))
    def hut(m_):
        box("cloth", (0, 0, 0.55), (1.3, 1.1, 1.1)); prism("bark", (0, 0, 1.1), 1.7, 1.5, 0.8); door(-0.57, 0.42, 0.85, t=0.05); box(m_, (0, -0.76, 1.42), (0.3, 0.05, 0.3))
    put(lambda: hut("side_color"), (-5.4, -3.0, G), 0.3); put(lambda: hut("side_color"), (-3.6, -3.4, G), -0.1, 0.9); put(lambda: hut("rival"), (1.7, -3.9, G), 0.1, 0.9); put(lambda: hut("ochre"), (6.0, -3.7, G), -0.1, 0.75); put(lambda: hut("ochre"), (4.5, -3.9, G), 0.2, 0.75)
    for x, y, r in ((-0.9, -3.6, 0.24), (-0.4, -3.2, 0.2), (2.7, -1.5, 0.28)): box("stonelight", (x, y, G + r * 0.6), (r * 2, r * 1.6, r * 1.3), rot=(0, 0, x))
    for x, y, z, r in ((0.9, 2.8, 6.1, 0.65), (1.3, 3.1, 6.95, 0.8), (0.8, 3.3, 7.8, 0.6)): ball("ash", (x, y, z), (r, r * 0.9, r * 0.75), sub=1)
    shard("ore" if "ore" in COLORS else "rust", (-6.2, 0.6, G + 0.3), 0.35, 1.0, rot=(0.2, 0.2, 0)); shard("rust", (-5.7, 0.95, G + 0.2), 0.28, 0.8, rot=(-0.2, 0.3, 0)); tuft(-6.1, -1.9, G, 1.2); tuft(2.7, -4.2, G, 1.2)


run(__file__)
