"""Production buildings of the shared chains. See ../kit.py for how to run it."""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from kit import *
from mathutils import Matrix

for n, c in {"earth": "4d4336", "earthdark": "3a332a", "grass": "4b5538", "road": "6a5d4a", "coal": "1d1d22", "ore": "6b4a3c",
             "ash": "5a5a5e", "brick": "6f4a3b", "brickdark": "54382d", "plaster": "8f856f", "plank": "9a7a52", "plankdark": "6d5438",
             "log": "54402f", "logend": "a08660", "copper": "7c5340", "iron": "4a4d55", "tin": "777d84", "grain": "a88b45",
             "bread": "9a6a38", "sack": "8d7f61", "linen": "a89f8a", "dyered": "7c3f38", "dyeblue": "3f5672", "herb": "56683f",
             "slate": "3c434e", "rock": "605a58", "rockdark": "47413f", "sulphur": "8f8142", "paste": "a98f85", "petrified": "7a6a66",
             "petriring": "7c5648", "petrilight": "a59a90", "salt": "b3aea6", "slag": "34303a", "berry": "5c2c40", "canvas": "837a66"}.items():
    colour(n, c)
GHOST["smoke"] = "7d8288"
GLOW.update({"hot": "ff7a1a", "hotter": "ffc45a"})


# --- Small parts --------------------------------------------------------------

def at(fn, x=0.0, y=0.0, turn=0.0, k=1.0, z=0.0, *a, **kw):
    """Runs fn and moves what it made."""
    before = set(bpy.data.objects)
    fn(*a, **kw)
    m = Matrix.Translation((x, y, z)) @ Matrix.Rotation(turn, 4, "Z") @ Matrix.Scale(k, 4)
    for o in bpy.data.objects:
        if o not in before:
            o.matrix_basis = m @ o.matrix_basis


def plot(w, d, m="earth", h=0.16, seed=1, n=26, z=0.0, x=0.0, y=0.0):
    """Trodden ground with an uneven edge."""
    r = random.Random(seed)
    pts = []
    for i in range(n):
        t = 2 * PI * i / n
        c, s = C(t), SN(t)
        q = (abs(c) ** 5 + abs(s) ** 5) ** (-1 / 5) * r.uniform(0.94, 1.03)
        pts.append((x + c * q * w / 2, y + s * q * d / 2))
    v = [(a, b, z) for a, b in pts] + [(x + (a - x) * 0.96, y + (b - y) * 0.96, z + h) for a, b in pts] + [(x, y, z + h)]
    f = [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)] + [(n + i, n + (i + 1) % n, 2 * n) for i in range(n)]
    me = bpy.data.meshes.new("plot")
    me.from_pydata([Vector(p) for p in v], [], f)
    o = bpy.data.objects.new("plot", me)
    bpy.context.scene.collection.objects.link(o)
    me.materials.append(mat(m))


def heap(m, x, y, r, h, seed=1, n=9, z=0.1, lump=0.32):
    rd = random.Random(seed)
    cone(m, (x, y, z + h * 0.42), r, r * 0.25, h * 0.85, n=9, rot=(0, 0, seed))
    for i in range(n):
        t, q = rd.uniform(0, 2 * PI), rd.uniform(0.1, 0.95)
        s = r * lump * rd.uniform(0.6, 1.1)
        ball(m, (x + C(t) * r * q, y + SN(t) * r * q, z + h * (1 - q) * 0.9 + s * 0.3), (s, s * 0.9, s * 0.8), rot=(q, t, 0), sub=1)


def worker(x, y, turn=0.0, shirt="linen", legs="bark", left=(0.3, -0.3, 0.8), right=(-0.3, -0.3, 0.8), hat=None, z=0.14, apron=None):
    """A plain figure 1.7 high, facing -Y before the turn."""
    def fig():
        for s in (-1, 1):
            limb(legs, (0.11 * s, 0, 0.85), (0.13 * s, 0, 0.1), 0.1, 0.08)
            box("dark", (0.13 * s, -0.05, 0.05), (0.14, 0.28, 0.1))
        box(shirt, (0, 0, 1.1), (0.36, 0.24, 0.56), top=1.15)
        if apron:
            box(apron, (0, -0.13, 0.9), (0.3, 0.04, 0.7))
        ball("skin", (0, -0.02, 1.56), (0.13, 0.13, 0.16))
        for s, hand in ((1, left), (-1, right)):
            sh = (0.23 * s, 0, 1.32)
            el = ((sh[0] + hand[0]) / 2 + 0.07 * s, (sh[1] + hand[1]) / 2 + 0.05, (sh[2] + hand[2]) / 2 - 0.05)
            limb(shirt, sh, el, 0.08, 0.065)
            limb("skin", el, hand, 0.06, 0.05)
            ball("skin", hand, 0.065, sub=1)
        if hat:
            cone(hat, (0, -0.01, 1.71), 0.16, 0.12, 0.12, n=8)
            disc(hat, (0, -0.03, 1.65), 0.21, 0.03, 10)
        else:
            ball("bark", (0, 0.03, 1.63), (0.14, 0.13, 0.12), sub=1)
    at(fig, x, y, turn, z=z)


def crate(x, y, z=0.14, s=0.6, m="plankdark", turn=0.0):
    def f():
        box(m, (0, 0, s / 2), (s, s, s))
        for a in (-1, 1):
            box("plank", (0, a * s * 0.51, s * 0.1), (s * 1.06, 0.05, s * 0.18))
            box("plank", (0, a * s * 0.51, s * 0.9), (s * 1.06, 0.05, s * 0.18))
            box("plank", (a * s * 0.51, 0, s * 0.1), (0.05, s, s * 0.18))
            box("plank", (a * s * 0.51, 0, s * 0.9), (0.05, s, s * 0.18))
    at(f, x, y, turn, z=z)


def barrel(x, y, z=0.14, r=0.26, h=0.75, m="plankdark", hoop="iron", top=None):
    cone(m, (x, y, z + h * 0.25), r * 0.86, r, h * 0.5, n=12)
    cone(m, (x, y, z + h * 0.75), r, r * 0.86, h * 0.5, n=12)
    for k in (0.14, 0.86):
        ring(hoop, (x, y, z + h * k), r * 0.93, 0.025, n=12)
    if top:
        disc(top, (x, y, z + h), r * 0.8, 0.04, 12)


def sacks(x, y, n=3, m="sack", z=0.14):
    for i in range(n):
        ball(m, (x + (i % 2) * 0.42, y + (i // 2) * 0.36, z + 0.26), (0.25, 0.22, 0.32), rot=(0.1 * i, 0.15 * (-1) ** i, i))
        cone(m, (x + (i % 2) * 0.42, y + (i // 2) * 0.36, z + 0.6), 0.07, 0.12, 0.14, n=6)


def stack(m, x, y, nx, ny, nz, size, z=0.14, gap=0.03, turn=0.0, seed=1):
    """Planks, bricks or bars laid in courses."""
    rd = random.Random(seed)
    def f():
        for k in range(nz):
            for i in range(nx):
                for j in range(ny):
                    box(m, ((i - (nx - 1) / 2) * (size[0] + gap) + rd.uniform(-0.02, 0.02), (j - (ny - 1) / 2) * (size[1] + gap), (k + 0.5) * (size[2] + gap * 0.4)), size, rot=(0, 0, rd.uniform(-0.03, 0.03)))
    at(f, x, y, turn, z=z)


def logs(x, y, n=6, ln=2.0, r=0.17, z=0.14, turn=0.0, bark="log", end="logend"):
    def f():
        rows, k = [], n
        w = 1
        while w * (w + 1) / 2 < n:
            w += 1
        zz = r
        while k > 0:
            for i in range(min(w, k)):
                yy = (i - (w - 1) / 2) * r * 2.05
                limb(bark, (-ln / 2, yy, zz), (ln / 2, yy, zz), r, r * 0.94, n=9)
                limb(end, (-ln / 2 - 0.012, yy, zz), (-ln / 2 + 0.02, yy, zz), r * 0.8, n=9)
                limb(end, (ln / 2 - 0.02, yy, zz), (ln / 2 + 0.012, yy, zz), r * 0.75, n=9)
            k -= w
            w -= 1
            zz += r * 1.76
    at(f, x, y, turn, z=z)


def smoke(x, y, z, k=1.0, m="smoke", n=3):
    k = min(k, 1.1)
    for i in range(n):
        s = (0.13 + 0.06 * i) * k
        ball(m, (x + 0.16 * i * i * 0.5 * k, y, z + (0.1 + 0.24 * i) * k), (s, s, s * 0.85), rot=(i, i, 0), sub=1)


def chimney(m, x, y, z, h, r=0.25, cap="iron", puff=1.0, n=8):
    cone(m, (x, y, z + h / 2), r, r * 0.76, h, n=n)
    ring(cap, (x, y, z + h - 0.06), r * 0.82, r * 0.17, n=n)
    disc("black", (x, y, z + h - 0.01), r * 0.6, 0.05, n)
    if puff:
        smoke(x, y, z + h, puff)


def lean(w, d, x=0.0, y=0.0, hf=2.7, hb=2.0, roof="slate", post="plankdark", z=0.14, back="plank", ribs=5, over=0.3, side=True):
    """An open-fronted shed. The roof is high in front so the machine shows."""
    for i in (-1, 1):
        for yy, h in ((-d / 2, hf), (d / 2, hb)):
            box(post, (x + i * w / 2, y + yy, z + h / 2), (0.15, 0.15, h))
    a = math.atan2(hf - hb, d)
    ln = math.hypot(hf - hb, d)
    box(roof, (x, y, z + (hf + hb) / 2 + 0.08), (w + 2 * over, ln + 0.6, 0.1), rot=(-a, 0, 0))
    for i in range(ribs):
        xx = x + (i - (ribs - 1) / 2) * (w + 2 * over - 0.1) / (ribs - 1)
        box(post, (xx, y, z + (hf + hb) / 2 + 0.16), (0.07, ln + 0.62, 0.06), rot=(-a, 0, 0))
    box(post, (x, y - d / 2, z + hf - 0.08), (w, 0.13, 0.17))
    if back:
        n = max(3, int(w / 0.45))
        for i in range(n):
            box(back if i % 3 else post, (x + (i - (n - 1) / 2) * w / n, y + d / 2, z + hb / 2), (w / n - 0.02, 0.07, hb))
        if side:
            for i in range(4):
                box(back, (x + w / 2, y, z + 0.25 + i * 0.5), (0.06, d, 0.46))


def cart(x, y, turn=0.0, load=None, z=0.14):
    def f():
        box("plankdark", (0, 0, 0.55), (0.85, 1.4, 0.1))
        for s in (-1, 1):
            box("plank", (0.42 * s, 0, 0.75), (0.06, 1.4, 0.34))
            limb("plankdark", (0.3 * s, -0.7, 0.55), (0.24 * s, -1.7, 0.75), 0.04)
            ring("plankdark", (0.52 * s, 0.1, 0.42), 0.36, 0.05, rot=(0, PI / 2, 0), n=12)
            limb("iron", (0.44 * s, 0.1, 0.42), (0.6 * s, 0.1, 0.42), 0.08)
            for i in range(3):
                t = i * PI / 3
                limb("plank", (0.52 * s, 0.1 - 0.34 * C(t), 0.42 - 0.34 * SN(t)), (0.52 * s, 0.1 + 0.34 * C(t), 0.42 + 0.34 * SN(t)), 0.025, n=4)
        box("plank", (0, 0.7, 0.75), (0.85, 0.06, 0.34))
        if load:
            load()
    at(f, x, y, turn, z=z)


def cogwheel(m, x, y, z, r, d=0.12, n=11, hub="iron"):
    """A gear facing -Y."""
    limb(m, (x, y - d / 2, z), (x, y + d / 2, z), r, n=18)
    for i in range(n):
        t = i * 2 * PI / n
        box(m, (x + r * 1.05 * C(t), y, z + r * 1.05 * SN(t)), (r * 0.26, d, r * 0.26), rot=(0, -t, 0))
    limb(hub, (x, y - d / 2 - 0.06, z), (x, y + d / 2 + 0.06, z), r * 0.28, n=8)


def spokes(m, x, y, z, r, rim=0.05, n=6, hub="iron"):
    """A spoked wheel facing -Y."""
    ring(m, (x, y, z), r, rim, rot=(PI / 2, 0, 0), n=20)
    for i in range(n):
        t = i * PI / n
        limb(m, (x - r * C(t), y, z - r * SN(t)), (x + r * C(t), y, z + r * SN(t)), rim * 0.6, n=5)
    limb(hub, (x, y - 0.12, z), (x, y + 0.12, z), r * 0.14, n=8)


def sign(x, y, z, w=0.5, h=0.75):
    """The Side's cloth."""
    flag(x, y, z, w, h)


def tuft(x, y, h=0.6, m="grain", z=0.2, k=1.0):
    for i in range(3):
        t = i * 2.1 + x * 3 + y
        limb(m, (x, y, z), (x + 0.09 * C(t) * k, y + 0.09 * SN(t) * k, z + h * 0.7), 0.018 * k, n=4)
        limb(m, (x + 0.09 * C(t) * k, y + 0.09 * SN(t) * k, z + h * 0.65), (x + 0.12 * C(t) * k, y + 0.12 * SN(t) * k, z + h), 0.05 * k, 0.025 * k, n=5)


def pine(x, y, h=2.4, z=0.1):
    cone("log", (x, y, z + h * 0.12), 0.1, 0.09, h * 0.26, n=6)
    for i in range(4):
        cone("leafdark" if i % 2 else "leaf", (x, y, z + h * (0.3 + 0.19 * i)), h * (0.23 - 0.045 * i), h * 0.04, h * 0.26, rot=(0.04 * i, 0.03, i), n=8)


# --- Forest World -------------------------------------------------------------

@model(None)
def sawmill():
    plot(5.6, 4.6, seed=2)
    lean(4.4, 2.3, 0.1, 0.75, hf=2.9, hb=2.1)
    box("plankdark", (0, -0.25, 0.72), (3.9, 0.95, 0.16))
    for x in (-1.7, 0.55, 1.7):
        for y in (-0.6, 0.1):
            box("plankdark", (x, y, 0.4), (0.15, 0.15, 0.6))
    limb("steel", (-0.35, -0.3, 0.95), (-0.35, -0.24, 0.95), 0.88, n=26)
    for i in range(22):
        t = i * 2 * PI / 22
        box("steel", (-0.35 + 0.9 * C(t), -0.27, 0.95 + 0.9 * SN(t)), (0.13, 0.04, 0.09), rot=(0, -t + 0.5, 0))
    limb("iron", (-0.35, -0.45, 0.95), (-0.35, 0.7, 0.95), 0.1, n=8)
    limb("log", (0.35, -0.02, 1.08), (2.3, -0.02, 1.08), 0.29, 0.27, n=10)
    limb("logend", (2.29, -0.02, 1.08), (2.33, -0.02, 1.08), 0.24, n=10)
    box("logend", (0.33, -0.02, 1.08), (0.05, 0.44, 0.46))
    box("plank", (-1.25, -0.02, 0.86), (1.3, 0.34, 0.08))
    cogwheel("iron", -0.35, 0.75, 0.95, 0.42)
    logs(-2.0, 0.9, 6, 1.7, 0.18, turn=PI / 2)
    stack("plank", 1.55, -1.6, 1, 4, 5, (2.0, 0.27, 0.08), turn=0.05)
    heap("logend", -0.5, -1.35, 0.55, 0.42, 3, 5)
    worker(-1.75, -1.15, -2.2, "dyeblue", left=(0.2, -0.45, 1.0), right=(-0.2, -0.45, 1.0), hat="bark")
    sign(1.7, -0.5, 2.85)


@model(None)
def brickworks():
    plot(5.8, 4.8, "earth", seed=5)
    cone("brick", (-0.9, 0.5, 0.75), 1.45, 1.4, 1.25, n=16)
    cone("brick", (-0.9, 0.5, 1.72), 1.38, 0.85, 0.7, n=16)
    cone("brickdark", (-0.9, 0.5, 2.2), 0.85, 0.3, 0.3, n=16)
    for z in (0.55, 1.05, 1.38):
        ring("iron", (-0.9, 0.5, z), 1.44, 0.035, n=20)
    box("black", (-0.9, -0.88, 0.62), (0.75, 0.3, 0.95), top=0.7)
    ball("hot", (-0.9, -0.98, 0.45), (0.3, 0.12, 0.27), sub=1)
    ball("hotter", (-0.9, -1.04, 0.4), (0.17, 0.1, 0.16), sub=1)
    for a in range(9):
        t = PI * a / 8
        box("petrilight", (-0.9 + 0.5 * C(t), -0.98, 0.72 + 0.46 * SN(t)), (0.16, 0.22, 0.2), rot=(0, -t + PI / 2, 0))
    chimney("brick", -1.75, 1.6, 0.1, 3.7, 0.38, puff=1.5)
    ring("side_color", (-1.75, 1.6, 2.9), 0.345, 0.06, n=8)
    lean(2.2, 1.4, 1.65, 1.1, hf=2.1, hb=1.6, roof="slate", back=None, ribs=4)
    for k in range(3):
        box("plankdark", (1.65, 1.0, 0.45 + 0.48 * k), (2.1, 0.9, 0.06))
        for i in range(6):
            for j in range(2):
                box("clay" if k else "brick", (0.82 + i * 0.33, 0.78 + j * 0.42, 0.55 + 0.48 * k), (0.25, 0.32, 0.14))
    stack("brick", 1.7, -1.1, 4, 3, 4, (0.34, 0.2, 0.15), turn=0.12)
    stack("brick", 0.55, -1.7, 2, 2, 2, (0.34, 0.2, 0.15), turn=0.5, seed=4)
    heap("claydark", -2.2, -1.2, 0.6, 0.5, 6, 6)
    worker(0.35, -0.75, 1.4, "sack", left=(0.18, -0.42, 1.0), right=(-0.18, -0.42, 1.0), apron="plankdark")
    box("brick", (0.77, -0.68, 1.18), (0.2, 0.38, 0.2))


@model(None)
def smelter():
    plot(5.8, 4.8, "earthdark", seed=7)
    cone("stonedark", (0.1, 0.5, 0.35), 1.45, 1.3, 0.5, n=8)
    cone("stone", (0.1, 0.5, 1.75), 1.2, 0.7, 2.5, n=8)
    cone("stonedark", (0.1, 0.5, 3.15), 0.78, 0.85, 0.35, n=8)
    disc("hot", (0.1, 0.5, 3.32), 0.62, 0.06, 8)
    for z, r in ((1.05, 1.13), (1.8, 0.98), (2.5, 0.84)):
        ring("iron", (0.1, 0.5, z), r, 0.05, n=8)
    smoke(0.1, 0.5, 3.4, 1.1)
    box("black", (0.1, -0.66, 0.75), (0.7, 0.3, 0.8), top=0.7)
    ball("hot", (0.1, -0.76, 0.62), (0.26, 0.12, 0.26), sub=1)
    box("stonedark", (0.1, -1.25, 0.24), (0.5, 1.0, 0.22))
    box("hotter", (0.1, -1.25, 0.36), (0.2, 1.05, 0.04))
    box("iron", (0.1, -1.95, 0.24), (1.9, 0.5, 0.18))
    for i in range(5):
        box("hot" if i in (1, 2, 3) else "tin", (-0.6 + i * 0.35, -1.95, 0.35), (0.22, 0.36, 0.05))
    # Charging ramp with a tub of Ore.
    box("plankdark", (1.95, 0.55, 1.5), (3.4, 0.75, 0.1), rot=(0, 0.9, 0))
    for i in range(8):
        box("plank", (1.07 + 0.26 * i, 0.55, 2.68 - 0.328 * i), (0.09, 0.8, 0.08), rot=(0, 0.9, 0))
    for y in (0.25, 0.85):
        limb("plankdark", (1.75, y, 0.1), (1.75, y, 1.65), 0.07)
        limb("plankdark", (1.3, y, 0.1), (1.3, y, 2.25), 0.07)
    box("iron", (1.62, 0.55, 2.23), (0.5, 0.55, 0.42), rot=(0, 0.9, 0), top=1.2)
    for i in range(4):
        ball("ore", (1.7 + 0.1 * (i % 2), 0.38 + 0.12 * i, 2.45 - 0.05 * (i % 2)), 0.14, sub=1)
    # Bellows.
    box("plank", (-1.75, 0.35, 0.95), (1.3, 0.75, 0.08), rot=(0, 0.22, 0))
    box("plank", (-1.75, 0.35, 0.55), (1.3, 0.75, 0.08))
    for i in range(4):
        box("bark", (-1.75, 0.35, 0.62 + 0.08 * i), (1.15 - 0.03 * (i % 2), 0.68, 0.05), rot=(0, 0.05 * i, 0))
    limb("iron", (-1.15, 0.35, 0.7), (-0.75, 0.4, 0.7), 0.12, 0.08)
    for x in (-2.2, -1.35):
        box("plankdark", (x, 0.35, 0.32), (0.16, 0.7, 0.42))
    limb("iron", (-2.3, 0.35, 1.05), (-2.3, 0.35, 1.72), 0.035)
    limb("plankdark", (-2.45, 0.35, 1.74), (-1.3, 0.35, 1.52), 0.06)
    for y in (0.0, 0.7):
        limb("plankdark", (-1.55, y, 0.1), (-1.55, y, 1.62), 0.06)
    limb("plankdark", (-1.55, -0.05, 1.58), (-1.55, 0.75, 1.58), 0.05)
    heap("ore", 2.05, -0.95, 0.62, 0.55, 3, 8)
    heap("slag", -2.05, -1.35, 0.62, 0.5, 9, 8)
    worker(-1.15, -1.25, 0.8, "bark", left=(0.2, -0.5, 0.9), right=(-0.1, -0.35, 0.75), apron="plankdark")
    limb("iron", (-1.35, -1.1, 1.15), (-0.45, -1.8, 0.45), 0.025)
    sign(0.1, -0.52, 2.3, 0.45, 0.7)


@model(None)
def toolmaker():
    plot(5.4, 4.6, seed=9)
    lean(4.2, 2.2, 0, 0.8, hf=2.8, hb=2.1, roof="brickdark")
    # The trip hammer: a cam wheel lifts the tail, the head falls on the anvil.
    box("stonedark", (-1.0, -0.6, 0.35), (0.75, 0.75, 0.45), top=0.85)
    box("iron", (-1.0, -0.6, 0.7), (0.62, 0.4, 0.26), top=1.15)
    box("hot", (-1.0, -0.6, 0.86), (0.5, 0.1, 0.06))
    limb("plank", (-1.25, -0.6, 1.62), (1.25, -0.6, 1.1), 0.11, 0.11, n=6)
    box("iron", (-1.0, -0.6, 1.4), (0.34, 0.36, 0.62))
    for y in (-0.82, -0.38):
        limb("plankdark", (0.15, y, 0.1), (0.15, y, 1.65), 0.09)
    limb("iron", (0.15, -0.9, 1.33), (0.15, -0.3, 1.33), 0.06)
    spokes("plankdark", 1.35, -0.6, 0.95, 0.75, 0.08)
    for i in range(4):
        t = i * PI / 2 + 0.6
        box("iron", (1.35 + 0.3 * C(t), -0.72, 0.95 + 0.3 * SN(t)), (0.24, 0.12, 0.12), rot=(0, -t, 0))
    # Forge at the back.
    box("brick", (-1.15, 1.25, 0.65), (1.1, 0.9, 1.0))
    ball("hot", (-1.15, 1.05, 1.17), (0.35, 0.28, 0.12), sub=1)
    chimney("brick", -1.15, 1.55, 1.1, 2.7, 0.3, puff=1.1)
    # A rack of finished Tools in front.
    box("plankdark", (1.35, -1.75, 1.05), (1.9, 0.08, 0.1))
    for x in (0.45, 2.25):
        box("plankdark", (x, -1.75, 0.6), (0.1, 0.1, 1.0))
    for i, x in enumerate((0.75, 1.15, 1.55, 1.95)):
        limb("plank", (x, -1.82, 0.22), (x, -1.82, 1.25), 0.032)
        if i == 0:
            path("tin", [(x - 0.28, -1.82, 1.1), (x, -1.82, 1.27), (x + 0.28, -1.82, 1.1)], 0.045, 0.045)
        elif i == 1:
            box("tin", (x + 0.12, -1.82, 1.16), (0.28, 0.05, 0.26), top=0.7)
        elif i == 2:
            box("tin", (x, -1.82, 1.22), (0.34, 0.14, 0.14))
        else:
            box("tin", (x, -1.82, 0.32), (0.24, 0.04, 0.36), top=1.1)
    worker(-1.65, -1.45, -0.6 + PI, "dyered", left=(0.2, -0.5, 0.85), right=(-0.2, -0.4, 1.0), apron="bark")
    crate(-2.05, 0.1)
    sign(0.3, -0.42, 2.72)


@model(None)
def farm():
    plot(6.6, 5.6, "earth", seed=11)
    for j in range(5):
        y = -2.15 + j * 0.55
        box("earthdark", (-0.35, y, 0.2), (4.9, 0.34, 0.12), top=0.8)
        for i in range(13):
            if (i, j) not in ((3, 0), (4, 0), (5, 0), (0, 0), (1, 0), (2, 0)):
                tuft(-2.6 + i * 0.375, y, 0.62 + 0.1 * SN(i * 2 + j), "grain", 0.22, 1.35)
    # Barn.
    box("plank", (1.5, 1.75, 0.95), (2.3, 1.5, 1.6))
    for i in range(6):
        box("plankdark", (0.4 + i * 0.44, 0.98, 0.95), (0.07, 0.05, 1.6))
    prism("brickdark", (1.5, 1.75, 1.72), 1.9, 2.6, 0.95, PI / 2)
    box("black", (1.5, 0.97, 0.75), (0.9, 0.06, 1.2))
    box("plankdark", (0.85, 0.93, 0.75), (0.5, 0.06, 1.25))
    sign(2.3, 0.92, 1.6, 0.4, 0.6)
    ball("grain", (1.55, 0.95, 0.35), (0.4, 0.25, 0.22), sub=1)
    # Wind pump and trough.
    for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        limb("plankdark", (-1.6 + 0.45 * a, 1.6 + 0.45 * b, 0.1), (-1.6 + 0.1 * a, 1.6 + 0.1 * b, 3.1), 0.05)
    for z, w in ((1.1, 0.34), (2.1, 0.22)):
        for s in (-1, 1):
            limb("plankdark", (-1.6 - w, 1.6 + s * w, z), (-1.6 + w, 1.6 + s * w, z), 0.03)
            limb("plankdark", (-1.6 + s * w, 1.6 - w, z), (-1.6 + s * w, 1.6 + w, z), 0.03)
    limb("iron", (-1.6, 1.1, 3.2), (-1.6, 2.2, 3.2), 0.05)
    for i in range(10):
        t = i * 2 * PI / 10
        sheet("tin", *[(-1.6 + r * C(t + a), 1.12 + b, 3.2 + r * SN(t + a)) for r, a, b in ((0.15, 0, 0), (0.75, -0.17, 0), (0.75, 0.2, 0.12), (0.15, 0.25, 0.08))])
    sheet("tin", (-1.6, 2.1, 3.2), (-1.6, 2.7, 3.5), (-1.6, 2.7, 2.9))
    limb("iron", (-1.6, 1.6, 0.1), (-1.6, 1.6, 3.1), 0.03)
    box("plankdark", (-2.45, 1.15, 0.35), (0.6, 1.3, 0.4))
    box("water", (-2.45, 1.15, 0.54), (0.48, 1.16, 0.05))
    worker(-1.75, -2.2, 1.9, "linen", left=(0.25, -0.5, 0.85), right=(-0.2, -0.45, 1.0), hat="grain", z=0.2)
    limb("plank", (-1.95, -2.4, 1.35), (-0.95, -2.25, 0.75), 0.025)
    path("tin", [(-0.95, -2.25, 0.75), (-0.75, -2.45, 0.6), (-0.95, -2.65, 0.45)], 0.03, 0.015)
    heap("bark", 2.45, -0.55, 0.5, 0.42, 4, 6)
    sacks(2.25, -1.75, 3)


@model(None)
def bakery():
    plot(5.4, 4.6, seed=13)
    box("stone", (0.85, 0.65, 0.3), (2.7, 2.2, 0.32))
    box("plaster", (0.85, 0.65, 1.25), (2.5, 2.0, 1.7))
    for x in (-0.38, 0.35, 1.35, 2.08):
        box("plankdark", (x, -0.37, 1.25), (0.13, 0.08, 1.7))
    box("plankdark", (0.85, -0.37, 2.08), (2.6, 0.1, 0.14))
    prism("brickdark", (0.85, 0.65, 2.1), 2.5, 3.0, 1.15, PI / 2)
    door(-0.42, 0.75, 1.4, "stone", x=0.85, z=0.42)
    win(-0.02, -0.4, 1.35, 0.32, 0.42)
    win(1.72, -0.4, 1.35, 0.32, 0.42)
    # The domed oven outside.
    cone("stonedark", (-1.35, 0.1, 0.45), 1.05, 1.0, 0.65, n=12)
    ball("brick", (-1.35, 0.1, 0.8), (0.98, 0.98, 0.85))
    box("black", (-1.35, -0.8, 0.98), (0.6, 0.35, 0.45), top=0.7)
    ball("hot", (-1.35, -0.86, 0.9), (0.22, 0.14, 0.14), sub=1)
    for a in range(7):
        t = PI * a / 6
        box("petrilight", (-1.35 + 0.4 * C(t), -0.93, 0.95 + 0.34 * SN(t)), (0.14, 0.18, 0.17), rot=(0, -t + PI / 2, 0))
    chimney("brick", -1.35, 0.75, 1.2, 2.2, 0.25, puff=1.2, n=6)
    # Loaves.
    box("plank", (1.45, -1.45, 0.75), (1.9, 0.75, 0.08))
    for x in (0.65, 2.25):
        box("plankdark", (x, -1.45, 0.42), (0.1, 0.6, 0.6))
    for i in range(7):
        ball("bread", (0.72 + (i % 4) * 0.45 + 0.2 * (i // 4), -1.62 + 0.34 * (i // 4), 0.89), (0.2, 0.13, 0.12), sub=1, rot=(0, 0, 0.3 * i))
    worker(-0.55, -1.75, 2.45, "linen", left=(0.14, -0.4, 0.95), right=(-0.14, -0.3, 1.0), apron="white")
    limb("plank", (-0.35, -1.95, 1.2), (-1.05, -1.2, 0.98), 0.028)
    box("plank", (-1.15, -1.1, 0.97), (0.34, 0.34, 0.04), rot=(0, 0, 0.7))
    sacks(-2.3, -1.2, 3)
    stack("logend", 2.45, 0.3, 1, 4, 3, (0.2, 0.2, 0.2))
    sign(1.35, -0.85, 2.7, 0.45, 0.6)


@model(None)
def weaver():
    plot(5.6, 4.6, seed=15)
    lean(3.6, 2.2, 0.75, 0.85, hf=3.0, hb=2.2, roof="slate")
    # The loom.
    for x in (-0.55, 1.35):
        box("plankdark", (x, -0.45, 1.2), (0.16, 0.2, 2.1))
        box("plankdark", (x, -0.6, 0.24), (0.2, 0.9, 0.16))
    limb("plank", (-0.7, -0.45, 2.2), (1.5, -0.45, 2.2), 0.12, n=8)
    limb("plank", (-0.7, -0.45, 0.6), (1.5, -0.45, 0.6), 0.14, n=8)
    for i in range(19):
        limb("linen", (-0.38 + i * 0.087, -0.5, 1.2), (-0.38 + i * 0.087, -0.5, 2.15), 0.014, n=4)
    box("dyeblue", (0.4, -0.5, 0.95), (1.6, 0.03, 0.62))
    for i in range(3):
        box("linen", (0.4, -0.52, 0.8 + i * 0.17), (1.6, 0.03, 0.05))
    box("plank", (0.4, -0.55, 1.3), (1.75, 0.08, 0.1))
    # Dye vats.
    for x, y, c in ((-2.0, -0.2, "dyered"), (-1.55, -1.3, "dyeblue")):
        cone("plankdark", (x, y, 0.42), 0.46, 0.5, 0.6, n=12)
        ring("iron", (x, y, 0.5), 0.49, 0.03, n=12)
        disc(c, (x, y, 0.71), 0.44, 0.04, 12)
    # Drying line.
    for x in (-2.3, -0.55):
        limb("plankdark", (x, 1.5, 0.1), (x, 1.5, 2.6), 0.06)
    limb("sack", (-2.3, 1.5, 2.5), (-0.55, 1.5, 2.5), 0.02)
    for i, c in enumerate(("dyered", "linen", "dyeblue")):
        box(c, (-1.95 + 0.52 * i, 1.48, 1.85 - 0.08 * i), (0.44, 0.04, 1.25 + 0.16 * i))
    # Fibre bales and rolls.
    for i in range(3):
        ball("grain", (1.35 + 0.5 * (i % 2), 0.95 + 0.1 * i, 0.35 + 0.42 * (i // 2)), (0.32, 0.3, 0.24), sub=1)
    for i, c in enumerate(("dyered", "linen", "side_color")):
        limb(c, (1.2 + (0.17 if i == 2 else 0), -1.65 + 0.32 * (i % 2) + (0.16 if i == 2 else 0), 0.3 + (0.27 if i == 2 else 0)),
             (2.35 + (0.17 if i == 2 else 0), -1.6 + 0.32 * (i % 2) + (0.16 if i == 2 else 0), 0.3 + (0.27 if i == 2 else 0)), 0.16, n=10)
    worker(0.15, -1.5, PI + 0.1, "sack", left=(0.35, -0.55, 1.2), right=(-0.35, -0.5, 1.15), apron="bark")


@model(None)
def glassworks():
    plot(5.4, 4.8, "earthdark", seed=17)
    cone("brickdark", (0.1, 0.55, 0.5), 1.5, 1.45, 0.75, n=14)
    cone("brick", (0.1, 0.55, 2.2), 1.42, 0.5, 2.7, n=14)
    ring("iron", (0.1, 0.55, 3.5), 0.52, 0.07, n=14)
    ring("side_color", (0.1, 0.55, 2.6), 0.84, 0.06, n=14)
    smoke(0.1, 0.55, 3.5, 1.5)
    for t in (-PI / 2, -PI / 2 - 0.75, -PI / 2 + 0.75):
        x, y = 0.1 + 1.33 * C(t), 0.55 + 1.33 * SN(t)
        limb("petrilight", (x, y, 1.1), (x + 0.2 * C(t), y + 0.2 * SN(t), 1.1), 0.36, n=8)
        limb("black", (x, y, 1.1), (x + 0.215 * C(t), y + 0.215 * SN(t), 1.1), 0.27, n=8)
        limb("hot", (x, y, 1.1), (x + 0.23 * C(t), y + 0.23 * SN(t), 1.1), 0.18, n=8)
    # The blower.
    worker(-1.6, -1.45, 1.75, "sack", left=(0.1, -0.5, 1.35), right=(-0.12, -0.3, 1.5), apron="bark")
    limb("iron", (-1.42, -1.48, 1.68), (-0.42, -1.66, 1.2), 0.025)
    ball("hot", (-0.32, -1.68, 1.12), (0.21, 0.21, 0.24))
    # Panes and bottles.
    box("plankdark", (1.75, -1.3, 0.3), (1.5, 0.75, 0.3))
    for i in range(5):
        box("glass", (1.2 + 0.26 * i, -1.3, 0.85), (0.05, 0.62, 0.8), rot=(0, 0.14, 0))
        box("ice", (1.2 + 0.26 * i + 0.055, -1.3, 1.24), (0.07, 0.64, 0.04))
        box("ice", (1.2 + 0.26 * i - 0.055, -1.3, 0.47), (0.07, 0.64, 0.04))
        box("ice", (1.2 + 0.26 * i, -1.61, 0.85), (0.06, 0.04, 0.8), rot=(0, 0.14, 0))
    for i, (x, y) in enumerate(((0.45, -1.95), (0.72, -2.05), (0.6, -1.7))):
        cone(("teal", "ice", "herb")[i], (x, y, 0.32), 0.1, 0.1, 0.34, n=8)
        cone(("teal", "ice", "herb")[i], (x, y, 0.57), 0.09, 0.035, 0.18, n=8)
    heap("petrilight", 2.1, 0.35, 0.5, 0.4, 5, 6)
    heap("coal", -2.0, 0.35, 0.55, 0.42, 7, 7)


@model(None)
def apothecary():
    plot(4.8, 4.4, seed=19)
    box("stone", (0.55, 0.65, 0.35), (2.3, 1.9, 0.42))
    box("plaster", (0.55, 0.65, 1.5), (2.0, 1.6, 2.0))
    for x in (-0.38, 1.48):
        box("plankdark", (x, -0.17, 1.5), (0.13, 0.08, 2.0))
    box("plankdark", (0.55, -0.17, 1.5), (2.0, 0.07, 0.1))
    prism("slate", (0.55, 0.65, 2.5), 2.5, 2.1, 1.45)
    door(-0.22, 0.7, 1.2, "plankdark", x=0.95, z=0.4)
    win(0.12, -0.2, 0.98, 0.4, 0.42)
    win(0.55, -0.2, 2.05, 0.6, 0.55)
    box("dark", (0.55, -0.24, 2.05), (0.04, 0.05, 0.6))
    limb("plankdark", (-0.6, -0.55, 2.42), (1.7, -0.55, 2.42), 0.04)
    for i in range(6):
        x = -0.45 + i * 0.42
        limb("bark", (x, -0.55, 2.4), (x, -0.55, 2.2), 0.015)
        cone(("herb", "leaf", "dyered")[i % 3], (x, -0.55, 2.02), 0.14, 0.04, 0.4, n=6)
    # The still.
    cone("stonedark", (-1.4, -0.35, 0.35), 0.55, 0.5, 0.45, n=8)
    box("hot", (-1.4, -0.85, 0.35), (0.3, 0.1, 0.2))
    ball("copper", (-1.4, -0.35, 0.95), (0.46, 0.46, 0.44))
    cone("copper", (-1.4, -0.35, 1.45), 0.18, 0.1, 0.35, n=8)
    path("copper", [(-1.4, -0.35, 1.6), (-1.35, -0.55, 1.8), (-1.0, -1.1, 1.6), (-0.75, -1.45, 1.0)], 0.07, 0.04)
    box("plank", (-0.6, -1.5, 0.58), (0.95, 0.6, 0.07))
    for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        box("plankdark", (-0.6 + 0.4 * a, -1.5 + 0.23 * b, 0.35), (0.07, 0.07, 0.42))
    ball("glass", (-0.75, -1.5, 0.78), (0.17, 0.17, 0.17))
    ball("glow_green", (-0.75, -1.5, 0.74), (0.11, 0.11, 0.09), sub=1)
    for i, c in enumerate(("dyered", "teal", "sulphur")):
        cone(c, (-0.45 + 0.15 * i, -1.42 - 0.08 * i, 0.72), 0.055, 0.05, 0.2, n=7)
        cone("bark", (-0.45 + 0.15 * i, -1.42 - 0.08 * i, 0.85), 0.03, 0.03, 0.06, n=6)
    # Herb bed.
    box("plankdark", (1.45, -1.45, 0.25), (1.35, 0.8, 0.25))
    box("earthdark", (1.45, -1.45, 0.38), (1.22, 0.68, 0.05))
    for i in range(8):
        ball("herb" if i % 3 else "leaf", (0.98 + (i % 4) * 0.31, -1.62 + 0.33 * (i // 4), 0.48), (0.15, 0.14, 0.15), sub=1)
    worker(0.3, -1.3, 1.1, "teal", left=(0.2, -0.4, 0.95), right=(-0.2, -0.3, 0.85), apron="white")
    flag(-0.15, -0.72, 3.3, 0.45, 0.7)
    limb("plankdark", (-0.15, -0.3, 3.3), (-0.15, -0.75, 3.3), 0.04)


@model(None)
def coal_pit():
    plot(5.8, 5.0, "earthdark", seed=21)
    box("plankdark", (0.4, 0.6, 0.3), (1.9, 1.7, 0.3))
    box("black", (0.4, 0.6, 0.46), (1.35, 1.15, 0.03))
    for s in (-1, 1):
        limb("plankdark", (0.4 + 0.85 * s, -0.15, 0.3), (0.4 + 0.3 * s, 0.6, 3.8), 0.09)
        limb("plankdark", (0.4 + 0.85 * s, 1.35, 0.3), (0.4 + 0.3 * s, 0.6, 3.8), 0.09)
        limb("plankdark", (0.4 + 0.3 * s, 0.7, 3.7), (0.4 + 0.5 * s, 2.3, 0.1), 0.09)
        limb("plankdark", (0.4 + 0.68 * s, 0.1, 1.5), (0.4 + 0.68 * s, 1.1, 1.5), 0.05)
    for z, w in ((1.5, 0.68), (2.6, 0.5)):
        limb("plankdark", (0.4 - w, 0.1 + (z - 1.5) * 0.22, z), (0.4 + w, 0.1 + (z - 1.5) * 0.22, z), 0.05)
    limb("plankdark", (-0.27, 0.1, 1.5), (0.9, 0.33, 2.6), 0.04)
    spokes("iron", 0.4, 0.5, 3.85, 0.62, 0.06)
    limb("dark", (0.98, 0.5, 3.7), (0.55, 0.6, 1.1), 0.02)
    limb("dark", (-0.2, 0.5, 3.8), (-1.55, 1.25, 1.15), 0.02)
    cone("iron", (0.5, 0.6, 0.9), 0.24, 0.32, 0.5, n=8)
    ball("coal", (0.5, 0.6, 1.17), (0.27, 0.27, 0.14), sub=1)
    # Winding house.
    box("brick", (-1.75, 1.4, 0.85), (1.3, 1.3, 1.5))
    prism("slate", (-1.75, 1.4, 1.6), 1.6, 1.5, 0.65)
    box("black", (-1.75, 0.74, 0.65), (0.5, 0.04, 1.05))
    chimney("brick", -2.15, 1.75, 1.6, 1.7, 0.2, puff=1.0, n=6)
    sign(-1.28, 0.68, 1.5, 0.3, 0.55)
    # Rails and a full tub.
    for y in (-1.35, -0.85):
        box("iron", (-0.1, y, 0.24), (5.0, 0.06, 0.07))
    for i in range(9):
        box("plankdark", (-2.3 + i * 0.56, -1.1, 0.18), (0.14, 0.8, 0.06))
    box("iron", (-0.75, -1.1, 0.72), (0.95, 0.66, 0.55), top=1.15)
    for i in range(7):
        ball("coal", (-1.1 + 0.13 * i, -1.1 + 0.16 * (-1) ** i, 1.04 + 0.05 * (i % 3)), 0.17, sub=1, rot=(i, i, 0))
    for x in (-1.05, -0.45):
        for y in (-1.42, -0.78):
            limb("dark", (x, y - 0.04, 0.36), (x, y + 0.04, 0.36), 0.14, n=10)
    worker(0.2, -1.1, -PI / 2, "ash", left=(0.2, -0.45, 1.0), right=(-0.2, -0.45, 1.0), hat="iron")
    heap("coal", 1.9, -0.35, 0.75, 0.75, 3, 11)
    heap("coal", 1.5, -1.95, 0.45, 0.35, 8, 6)


@model(None)
def parts_workshop():
    plot(5.4, 4.6, seed=23)
    lean(4.3, 2.3, 0, 0.8, hf=2.7, hb=2.2, roof="tin", post="iron", back="brick")
    # A drill press whose bit is a Crystal, cutting a gear.
    box("iron", (-0.85, -0.25, 0.55), (1.3, 1.0, 0.8), top=0.9)
    box("tin", (-0.85, -0.3, 1.0), (1.4, 1.0, 0.1))
    box("iron", (-0.85, 0.2, 1.65), (0.35, 0.3, 1.3))
    box("iron", (-0.85, -0.15, 2.15), (0.5, 0.95, 0.34))
    limb("tin", (-0.85, -0.4, 2.1), (-0.85, -0.4, 1.6), 0.12, n=10)
    shard("glow_blue", (-0.85, -0.4, 1.38), 0.13, 0.5, rot=(PI, 0, 0))
    cone("copper", (-0.85, -0.4, 1.11), 0.42, 0.42, 0.12, n=16)
    for i in range(12):
        t = i * PI / 6
        box("copper", (-0.85 + 0.45 * C(t), -0.4 + 0.45 * SN(t), 1.11), (0.13, 0.11, 0.12), rot=(0, 0, t))
    spokes("iron", -0.3, -0.35, 2.05, 0.27, 0.03, 3)
    # Belt drive.
    limb("iron", (-1.9, 0.5, 2.35), (2.0, 0.5, 2.35), 0.05)
    limb("dark", (0.95, 0.35, 2.35), (0.95, 0.65, 2.35), 0.26, n=14)
    for s in (-1, 1):
        limb("bark", (0.95 + 0.24 * s, 0.5, 2.35), (0.95 + 0.24 * s, 0.2, 1.1), 0.03, n=4)
    # Lathe.
    box("iron", (1.15, 0.1, 0.6), (1.5, 0.6, 0.5))
    limb("tin", (0.5, 0.1, 1.05), (1.85, 0.1, 1.05), 0.12, 0.08, n=10)
    limb("iron", (0.4, 0.1, 1.05), (0.62, 0.1, 1.05), 0.27, n=12)
    # Racks of parts.
    box("plankdark", (1.2, -1.6, 0.42), (2.0, 0.85, 0.12))
    for x in (0.35, 2.05):
        box("plankdark", (x, -1.6, 0.25), (0.12, 0.75, 0.25))
    cogwheel("copper", 0.7, -1.75, 0.85, 0.3, 0.1, 10)
    cogwheel("tin", 1.3, -1.6, 0.75, 0.21, 0.1, 9)
    for i in range(3):
        cone("tin", (1.68 + 0.2 * i, -1.72 + 0.12 * (i % 2), 0.65), 0.08, 0.08, 0.35, n=8)
    path("copper", [(1.6, -1.4, 0.52), (1.7, -1.4, 0.95), (2.0, -1.4, 0.95), (2.05, -1.4, 0.52)], 0.05)
    crate(-2.05, -1.0, s=0.6)
    for i in range(4):
        shard("glow_blue", (-2.2 + 0.11 * i, -1.05 + 0.12 * (i % 2), 0.85), 0.08, 0.4, rot=(0.3 * (-1) ** i, 0.2 * i - 0.3, 0))
    worker(-0.95, -1.4, PI, "dyeblue", left=(0.3, -0.45, 1.0), right=(-0.45, -0.6, 1.25), apron="bark")
    sign(1.6, -0.48, 2.6, 0.45, 0.65)


def engine(k=1.0):
    """A one-cylinder engine on a bed, 1.9 long."""
    box("iron", (0, 0, 0.12), (1.9, 0.9, 0.24))
    limb("copper", (-0.85, 0, 0.6), (0.0, 0, 0.6), 0.34, n=14)
    for x in (-0.87, -0.45, 0.0):
        limb("iron", (x - 0.04, 0, 0.6), (x + 0.04, 0, 0.6), 0.39, n=14)
    limb("tin", (0, 0, 0.6), (0.5, 0, 0.6), 0.07, n=8)
    limb("tin", (0.45, -0.2, 0.6), (0.85, -0.2, 0.85), 0.05)
    spokes("iron", 0.72, -0.4, 0.65, 0.58, 0.07, 4)
    limb("tin", (0.72, -0.45, 0.65), (0.72, 0.45, 0.65), 0.07, n=8)
    cone("copper", (-0.65, 0, 1.1), 0.12, 0.17, 0.4, n=8)
    path("copper", [(-0.2, 0.1, 0.9), (-0.2, 0.1, 1.2), (0.25, 0.25, 1.2), (0.3, 0.3, 0.3)], 0.05)
    ball("glow_amber", (-0.45, -0.38, 0.72), 0.06, sub=1)


@model(None)
def engine_works():
    plot(6.2, 5.0, "earthdark", seed=25)
    box("brick", (0, 1.65, 1.4), (5.0, 0.5, 2.6))
    for x in (-2.4, -0.8, 0.8, 2.4):
        box("brickdark", (x, 1.5, 1.5), (0.35, 0.6, 2.8))
    for x in (-1.6, 0, 1.6):
        box("glow_amber", (x, 1.38, 1.75), (0.85, 0.05, 1.1))
        box("dark", (x, 1.35, 1.75), (0.05, 0.05, 1.15))
        for z in (1.45, 1.9):
            box("dark", (x, 1.35, z), (0.9, 0.05, 0.05))
    box("slate", (0, 1.65, 2.95), (5.4, 1.0, 0.16))
    chimney("brick", 2.05, 1.8, 2.9, 1.7, 0.28, puff=1.2)
    # Travelling crane.
    for x in (-2.5, 2.5):
        for y in (-0.95, 1.0):
            box("iron", (x, y, 1.6), (0.18, 0.18, 2.9))
        box("iron", (x, 0, 3.05), (0.24, 2.4, 0.2))
    box("side_color", (0, -0.45, 3.25), (5.3, 0.3, 0.28))
    for i in range(6):
        limb("iron", (-2.3 + i * 0.92, -0.62, 3.13), (-1.84 + i * 0.92, -0.62, 3.37), 0.025, n=4)
    box("dark", (-0.15, -0.45, 3.0), (0.5, 0.5, 0.3))
    limb("dark", (-0.15, -0.45, 2.9), (-0.15, -0.45, 2.3), 0.03)
    ring("iron", (-0.15, -0.45, 2.22), 0.1, 0.035, rot=(PI / 2, 0, 0), n=8)
    for x in (-0.95, 0.5):
        limb("dark", (-0.15, -0.45, 2.15), (x - 0.0, -0.45, 1.5), 0.02)
    at(engine, -0.15, -0.45, 0, 1.0, z=0.72)
    for x in (-0.8, 0.5):
        box("plankdark", (x, -0.45, 0.45), (0.3, 1.0, 0.6))
    at(engine, 1.95, -1.5, 0.25, 0.72, z=0.15)
    stack("tin", -2.05, -0.1, 3, 1, 3, (0.2, 1.3, 0.17))
    worker(-1.55, -1.45, 2.5, "dyeblue", left=(0.25, -0.5, 1.15), right=(-0.2, -0.45, 1.0), hat="iron")
    crate(-2.35, -1.6, s=0.55)
    cogwheel("copper", -2.35, -1.72, 0.92, 0.22, 0.1, 9)


@model(None)
def steelworks():
    plot(6.2, 5.2, "earthdark", seed=27)
    # The converter, tipped to pour.
    for x in (-1.35, 1.15):
        box("brickdark", (x, 0.35, 1.0), (0.6, 1.0, 1.8), top=0.8)
        limb("iron", (x - 0.35, 0.35, 1.95), (x + 0.35, 0.35, 1.95), 0.2, n=10)
    def vessel():
        cone("iron", (0, 0, 0.1), 0.78, 0.82, 1.1, n=14)
        cone("iron", (0, 0, -0.62), 0.45, 0.78, 0.35, n=14)
        cone("iron", (0, 0, 0.98), 0.82, 0.48, 0.66, n=14)
        ring("rust", (0, 0, 0.05), 0.84, 0.08, n=14)
        ring("rust", (0, 0, 0.62), 0.83, 0.05, n=14)
        disc("hotter", (0, 0, 1.31), 0.4, 0.05, 14)
        ring("rust", (0, 0, 1.3), 0.46, 0.06, n=14)
    before = set(bpy.data.objects)
    vessel()
    m = Matrix.Translation((-0.1, 0.35, 1.95)) @ Matrix.Rotation(1.15, 4, "X")
    for o in bpy.data.objects:
        if o not in before:
            o.matrix_basis = m @ o.matrix_basis
    path("hotter", [(-0.1, -0.92, 2.25), (-0.1, -1.12, 2.0), (-0.1, -1.2, 1.4), (-0.1, -1.22, 0.85)], 0.11, 0.08)
    cone("iron", (-0.1, -1.25, 0.6), 0.36, 0.48, 0.65, n=12)
    disc("hot", (-0.1, -1.25, 0.92), 0.42, 0.04, 12)
    for i in range(6):
        t = i * 1.05
        box("hotter", (-0.1 + 0.62 * C(t), -1.25 + 0.4 * SN(t), 1.1 + 0.2 * (i % 3)), 0.0 or (0.05, 0.05, 0.05), rot=(t, t, 0))
    cogwheel("iron", 1.55, -0.15, 1.95, 0.42, 0.12, 12)
    # Hall and stacks behind.
    box("brick", (0, 1.85, 1.1), (5.0, 0.9, 1.9))
    box("slate", (0, 1.85, 2.12), (5.3, 1.2, 0.14))
    for x in (-1.9, 1.95):
        box("glow_amber", (x, 1.38, 1.2), (0.6, 0.04, 0.8))
        box("dark", (x, 1.35, 1.2), (0.05, 0.05, 0.85))
    for x, h in ((-1.55, 3.0), (-0.7, 2.6), (1.5, 2.8)):
        chimney("brickdark", x, 1.95, 2.1, h, 0.32, puff=1.3)
    ring("side_color", (-1.55, 1.95, 4.5), 0.28, 0.055, n=8)
    ring("side_color", (1.5, 1.95, 4.3), 0.28, 0.055, n=8)
    stack("tin", 2.1, -1.3, 1, 4, 4, (1.3, 0.2, 0.17), turn=0.1)
    box("hot", (2.15, -1.95, 0.24), (1.25, 0.18, 0.15), rot=(0, 0, 0.08))
    heap("slag", -2.3, 0.35, 0.55, 0.5, 5, 7)
    heap("coal", -2.35, -0.85, 0.45, 0.4, 6, 6)
    worker(-1.5, -1.7, 1.9, "ash", left=(0.2, -0.45, 1.05), right=(-0.2, -0.4, 0.9), hat="iron", apron="bark")
    limb("iron", (-1.6, -1.85, 1.2), (-0.45, -1.45, 1.0), 0.022)


def shell(x, y, z, k=1.0, m="copper"):
    cone(m, (x, y, z + 0.2 * k), 0.12 * k, 0.12 * k, 0.4 * k, n=10)
    cone("tin", (x, y, z + 0.53 * k), 0.11 * k, 0.02 * k, 0.26 * k, n=10)


@model(None)
def munitions_factory():
    plot(5.8, 4.8, "earthdark", seed=29)
    # Blast wall of earth and logs on three sides.
    for i in range(7):
        box("plankdark", (-2.4 + i * 0.8, 1.85, 0.95), (0.75, 0.22, 1.7))
    for i in range(3):
        box("plankdark", (2.5, 1.4 - i * 0.75, 0.95), (0.22, 0.7, 1.7))
    box("grass", (0, 2.1, 0.6), (5.6, 0.5, 1.1), top=0.9)
    # The press.
    box("iron", (-0.3, 0.45, 0.45), (1.6, 1.3, 0.6), top=0.95)
    for x in (-0.9, 0.3):
        limb("tin", (x, 0.45, 0.7), (x, 0.45, 2.7), 0.12, n=10)
    box("iron", (-0.3, 0.45, 2.75), (1.7, 0.95, 0.4))
    box("iron", (-0.3, 0.45, 1.85), (1.4, 0.8, 0.3))
    limb("tin", (-0.3, 0.45, 2.0), (-0.3, 0.45, 3.35), 0.16, n=10)
    box("dark", (-0.3, 0.4, 1.6), (0.7, 0.6, 0.22))
    spokes("side_color", -0.3, 0.45, 3.3, 0.5, 0.06, 4)
    for x in (-0.55, -0.3, -0.05):
        shell(x, 0.15, 0.78, 0.9)
    # Conveyor of shells.
    box("dark", (1.35, 0.1, 0.72), (1.9, 0.5, 0.1))
    for x in (0.75, 1.95):
        box("iron", (x, 0.1, 0.42), (0.1, 0.4, 0.55))
    for i in range(5):
        shell(0.65 + i * 0.36, 0.1, 0.77, 0.95)
    # Shells packed in crates.
    for x, y in ((1.35, -1.35), (2.05, -1.2)):
        box("plankdark", (x, y, 0.32), (0.62, 0.62, 0.36))
        for i in range(4):
            shell(x - 0.15 + 0.3 * (i % 2), y - 0.15 + 0.3 * (i // 2), 0.34, 0.95)
    # Furnace for the Metal.
    cone("brick", (-2.05, 0.75, 0.8), 0.6, 0.5, 1.4, n=8)
    box("hot", (-2.05, 0.14, 0.6), (0.32, 0.12, 0.3))
    chimney("iron", -2.05, 0.75, 1.45, 1.6, 0.18, puff=1.0)
    stack("tin", -1.9, -1.0, 2, 3, 2, (0.42, 0.2, 0.15), turn=0.2)
    barrel(-1.05, -1.75, m="dyered", r=0.24, h=0.65)
    worker(-0.45, -1.0, 1.9, "ash", left=(0.15, -0.4, 1.05), right=(-0.15, -0.4, 1.05), hat="iron")
    shell(-0.02, -0.87, 1.05, 0.9)


@model(None)
def core_foundry():
    plot(6.4, 5.8, "stonedark", h=0.14, seed=31)
    cone("stone", (0, 0.3, 0.3), 2.3, 2.15, 0.36, n=12)
    cone("stonedark", (0, 0.3, 0.55), 1.55, 1.4, 0.2, n=12)
    ring("copper", (0, 0.3, 0.66), 1.25, 0.06, n=24)
    # Three arms hold the Core.
    for i in range(3):
        t = PI / 2 + i * 2 * PI / 3
        c, s = C(t), SN(t)
        q = lambda r, z: (r * c, 0.3 + r * s, z)
        box("iron", q(1.95, 0.75), (0.7, 0.6, 0.75), rot=(0, 0, t), top=0.8)
        path("iron", [q(1.95, 1.0), q(2.15, 2.3), q(1.45, 3.2), q(0.75, 2.75)], 0.2, 0.12, n=8)
        path("copper", [q(1.75, 1.0), q(1.92, 2.2), q(1.35, 2.95)], 0.05)
        limb("tin", q(0.8, 2.78), q(0.45, 2.35), 0.09, 0.03, n=8)
        ring("side_color", q(2.06, 1.7), 0.22, 0.06, n=10)
    ball("glow_violet", (0, 0.3, 1.95), (0.42, 0.42, 0.42), sub=2)
    for i in range(6):
        t = i * PI / 3
        shard("glow_blue", (0.62 * C(t), 0.3 + 0.62 * SN(t), 1.95 + 0.12 * (-1) ** i), 0.07, 0.32)
    ring("copper", (0, 0.3, 1.95), 0.75, 0.05, rot=(0.35, 0.2, 0), n=24)
    ring("tin", (0, 0.3, 1.95), 0.58, 0.04, rot=(1.35, 0.2, 0.5), n=24)
    cone("iron", (0, 0.3, 0.95), 0.5, 0.25, 0.65, n=10)
    disc("glow_violet", (0, 0.3, 1.29), 0.2, 0.04, 10)
    # Mana tanks and a finished Core on a sled.
    for x in (-2.45, -1.85):
        cone("glass", (x, -1.55, 0.75), 0.24, 0.24, 1.0, n=12)
        cone("glow_violet", (x, -1.55, 0.6), 0.19, 0.19, 0.65, n=12)
        disc("iron", (x, -1.55, 0.22), 0.3, 0.14, 12)
        disc("iron", (x, -1.55, 1.28), 0.29, 0.12, 12)
    path("copper", [(-2.15, -1.5, 1.35), (-2.0, -1.1, 1.4), (-1.4, -0.6, 0.6)], 0.05)
    box("plankdark", (1.75, -1.85, 0.3), (1.0, 0.8, 0.14))
    box("iron", (1.75, -1.85, 0.5), (0.66, 0.66, 0.3), top=0.7)
    ball("glow_violet", (1.75, -1.85, 0.82), 0.23)
    ring("copper", (1.75, -1.85, 0.82), 0.3, 0.035, rot=(0.4, 0, 0), n=18)
    worker(0.35, -1.85, PI - 0.1, "navy", left=(0.25, -0.35, 1.1), right=(-0.25, -0.35, 1.1), hat="iron", z=0.12)


# --- Mineral Planet -----------------------------------------------------------

@model(None)
def ice_melter():
    plot(5.6, 4.6, "rock", seed=33)
    # The hopper of Ice over a heated drum.
    for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        limb("iron", (-0.7 + 0.95 * a, 0.4 + 0.8 * b, 0.1), (-0.7 + 0.85 * a, 0.4 + 0.7 * b, 2.6), 0.08)
    limb("iron", (-1.75, 0.4, 1.0), (0.35, 0.4, 1.0), 0.68, n=16)
    for x in (-1.7, -0.7, 0.3):
        limb("rust", (x - 0.05, 0.4, 1.0), (x + 0.05, 0.4, 1.0), 0.72, n=16)
    cone("tin", (-0.7, 0.4, 2.15), 0.42, 1.15, 0.95, n=4, rot=(0, 0, PI / 4))
    rd = random.Random(4)
    for i in range(12):
        box("ice", (-0.7 + rd.uniform(-0.55, 0.55), 0.4 + rd.uniform(-0.5, 0.5), 2.7 + 0.13 * (i % 4)), (0.42, 0.36, 0.36), rot=(rd.uniform(0, 1), rd.uniform(0, 1), i))
    for i in range(4):
        box("hot", (-1.45 + i * 0.5, 0.0, 0.26), (0.2, 0.2, 0.16), top=0.3)
    limb("copper", (-1.75, -0.05, 0.2), (0.35, -0.05, 0.2), 0.06)
    path("copper", [(-1.75, -0.05, 0.2), (-2.35, -0.05, 0.2), (-2.35, 0.8, 0.2)], 0.06)
    # Water tank with a gauge.
    path("copper", [(0.35, 0.4, 0.85), (0.85, 0.4, 0.85), (0.85, 0.6, 1.9), (1.4, 0.7, 1.95)], 0.08)
    cone("tin", (1.75, 0.75, 1.25), 0.75, 0.75, 1.7, n=16)
    cone("tin", (1.75, 0.75, 2.22), 0.76, 0.15, 0.25, n=16)
    for z in (0.6, 1.25, 1.9):
        ring("iron", (1.75, 0.75, z), 0.76, 0.035, n=16)
    ring("side_color", (1.75, 0.75, 1.58), 0.76, 0.075, n=16)
    for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        box("iron", (1.75 + 0.45 * a, 0.75 + 0.45 * b, 0.25), (0.14, 0.14, 0.35))
    limb("copper", (1.5, 0.1, 0.7), (1.45, -0.35, 0.65), 0.06)
    limb("water", (1.45, -0.38, 0.65), (1.45, -0.42, 0.32), 0.05)
    cone("tin", (1.45, -0.45, 0.32), 0.17, 0.22, 0.34, n=10)
    barrel(2.2, -0.75, m="tin", top="water")
    barrel(2.35, -1.35, m="tin")
    # Blocks waiting.
    for x, y, z in ((-2.0, -1.35, 0.3), (-1.5, -1.5, 0.3), (-1.75, -1.4, 0.7)):
        box("ice", (x, y, z), (0.46, 0.42, 0.4), rot=(0, 0, x * 3))
    worker(-0.4, -1.4, -1.2, "canvas", left=(0.2, -0.45, 0.95), right=(-0.2, -0.45, 0.95), hat="iron")
    box("ice", (-0.85, -1.23, 1.05), (0.36, 0.34, 0.32), rot=(0, 0, -0.3))


@model(None)
def paste_vats():
    plot(5.8, 4.6, "rock", seed=35)
    for i, (x, y) in enumerate(((-1.6, 0.6), (0.05, 0.85), (1.7, 0.6))):
        cone("iron", (x, y, 0.25), 0.75, 0.7, 0.25, n=14)
        cone("tin", (x, y, 0.95), 0.68, 0.72, 1.2, n=14)
        ring("iron", (x, y, 1.55), 0.73, 0.06, n=14)
        ring("iron" if i != 1 else "side_color", (x, y, 0.9), 0.73, 0.05, n=14)
        disc("paste", (x, y, 1.54), 0.69, 0.1, 14)
        ball("paste", (x + 0.25, y - 0.2, 1.6), (0.13, 0.13, 0.07), sub=1)
        ball("paste", (x - 0.2, y - 0.35, 1.6), (0.09, 0.09, 0.05), sub=1)
        limb("iron", (x, y, 1.4), (x, y, 2.45), 0.05)
        for s in (-1, 1):
            limb("tin", (x, y, 1.78), (x + 0.45 * s, y - 0.15 * s, 1.6), 0.045)
        cogwheel_z(x, y, 2.4)
        limb("iron", (x, y, 2.4), (x, 1.2, 2.55), 0.05)
    for x in (-2.35, 2.45):
        box("iron", (x, 1.2, 1.35), (0.14, 0.14, 2.5))
    limb("iron", (-2.35, 1.2, 2.55), (2.45, 1.2, 2.55), 0.06)
    # The nozzle and trays.
    path("copper", [(-1.6, -0.1, 0.55), (-1.6, -0.45, 0.6), (-0.9, -0.7, 1.35), (-0.3, -1.05, 1.35)], 0.075)
    cone("iron", (-0.3, -1.1, 1.24), 0.06, 0.13, 0.22, n=8)
    limb("paste", (-0.3, -1.1, 1.15), (-0.3, -1.1, 0.9), 0.05)
    box("plankdark", (0.35, -1.15, 0.62), (2.1, 0.65, 0.08))
    for x in (-0.55, 1.25):
        box("iron", (x, -1.15, 0.38), (0.08, 0.55, 0.5))
    for i in range(3):
        box("tin", (-0.3 + i * 0.62, -1.15, 0.69), (0.48, 0.44, 0.05))
        ball("paste", (-0.3 + i * 0.62, -1.15, 0.77), (0.17, 0.15, 0.1), sub=1)
    # Salt.
    heap("salt", 2.25, -0.85, 0.5, 0.45, 3, 6)
    sacks(-2.35, -1.2, 3, "canvas")
    worker(1.0, -1.85, PI - 0.4, "canvas", left=(0.2, -0.4, 0.85), right=(-0.25, -0.5, 0.95), apron="white")


def cogwheel_z(x, y, z, r=0.27, m="rust"):
    """A gear lying flat."""
    disc(m, (x, y, z), r, 0.09, 12)
    for i in range(9):
        t = i * 2 * PI / 9
        box(m, (x + r * 1.05 * C(t), y + r * 1.05 * SN(t), z), (0.09, 0.08, 0.09), rot=(0, 0, t))


@model(None)
def gas_rig():
    plot(6.0, 4.8, "rock", seed=37)
    cone("rockdark", (-1.0, 0.2, 0.4), 1.35, 0.75, 0.65, n=9)
    for i in range(7):
        t = i * 0.9
        ball("rock" if i % 2 else "sulphur", (-1.0 + 1.1 * C(t), 0.2 + 1.0 * SN(t), 0.3), (0.32, 0.27, 0.22), rot=(t, t, 0), sub=1)
    # The cap bolted on the vent.
    cone("iron", (-1.0, 0.2, 0.85), 0.62, 0.55, 0.3, n=12)
    for i in range(8):
        t = i * PI / 4
        cone("rust", (-1.0 + 0.5 * C(t), 0.2 + 0.5 * SN(t), 1.04), 0.06, 0.06, 0.1, n=6)
    limb("tin", (-1.0, 0.2, 0.95), (-1.0, 0.2, 2.0), 0.2, n=10)
    ring("rust", (-1.0, 0.2, 1.35), 0.23, 0.06, n=10)
    spokes("side_color", -1.0, -0.12, 1.65, 0.3, 0.045, 3)
    limb("iron", (-1.0, 0.0, 1.65), (-1.0, 0.2, 1.65), 0.06)
    # Flare.
    path("iron", [(-1.0, 0.2, 2.0), (-1.0, 0.5, 2.2), (-1.9, 1.2, 2.2), (-1.9, 1.2, 3.8)], 0.085)
    cone("iron", (-1.9, 1.2, 3.85), 0.1, 0.17, 0.2, n=8)
    cone("hot", (-1.88, 1.2, 4.2), 0.16, 0.0, 0.62, n=6, rot=(0, 0.15, 0))
    cone("hotter", (-1.9, 1.15, 4.08), 0.1, 0.0, 0.36, n=6, rot=(0, 0.1, 0))
    for a, b in ((-0.6, 0.35), (0.6, 0.45), (0, -0.6)):
        limb("iron", (-1.9 + a, 1.2 + b, 0.1), (-1.9, 1.2, 2.6), 0.03, n=5)
    # Pipe to the round tank.
    path("tin", [(-0.85, 0.2, 1.85), (0.1, 0.3, 1.85), (0.45, 0.4, 1.2), (0.95, 0.5, 1.2)], 0.1)
    ball("tin", (1.65, 0.6, 1.45), (0.95, 0.95, 0.95))
    ring("iron", (1.65, 0.6, 1.45), 0.96, 0.05, n=18)
    ring("rust", (1.65, 0.6, 1.45), 0.955, 0.03, rot=(PI / 2, 0, 0.4), n=18)
    for i in range(5):
        t = i * 2 * PI / 5 + 0.3
        limb("iron", (1.65 + 0.85 * C(t), 0.6 + 0.85 * SN(t), 0.1), (1.65 + 0.85 * C(t), 0.6 + 0.85 * SN(t), 1.35), 0.06)
    # Sulphur chipped from the crust.
    heap("sulphur", 0.35, -1.45, 0.55, 0.42, 5, 8)
    box("plankdark", (1.55, -1.45, 0.35), (0.95, 0.65, 0.4), top=1.1)
    for i in range(6):
        ball("sulphur", (1.27 + 0.14 * i, -1.45 + 0.13 * (-1) ** i, 0.6), 0.14, sub=1, rot=(i, 0, i))
    worker(-0.55, -1.5, 1.5, "canvas", left=(0.15, -0.35, 1.25), right=(-0.1, -0.3, 1.0), hat="sulphur")
    limb("plank", (-0.35, -1.65, 0.95), (0.05, -1.62, 1.6), 0.03)
    path("tin", [(-0.2, -1.62, 1.72), (0.07, -1.62, 1.62), (0.28, -1.62, 1.38)], 0.04, 0.02)


def petrilog(x, y, z, ln, r, turn=0.0):
    def f():
        limb("petrified", (-ln / 2, 0, 0), (ln / 2, 0, 0), r, r * 0.92, n=9)
        for s in (-1, 1):
            for k, c in ((0.88, "petrilight"), (0.62, "petriring"), (0.36, "petrilight"), (0.16, "petriring")):
                limb(c, (s * ln / 2, 0, 0), (s * (ln / 2 + 0.05 - k * 0.04), 0, 0), r * k, n=9)
    at(f, x, y, turn, z=z)


@model(None)
def stone_saw():
    plot(5.8, 4.8, "rock", seed=39)
    # A frame saw: many blades swing through one stone log.
    for x in (-1.65, 1.35):
        for y in (-0.45, 0.95):
            box("iron", (x, y, 1.35), (0.16, 0.16, 2.5))
        box("iron", (x, 0.25, 2.55), (0.2, 1.6, 0.18))
    for y in (-0.45, 0.95):
        box("iron", (-0.15, y, 2.55), (3.2, 0.16, 0.18))
    box("rust", (-0.15, 0.25, 1.95), (2.5, 0.14, 0.12))
    for x in (-1.3, 1.0):
        box("rust", (x, 0.25, 1.6), (0.14, 1.0, 0.16))
        limb("dark", (x, 0.25, 1.65), (x, 0.25, 2.5), 0.035)
    for i in range(5):
        box("tin", (-0.15, -0.15 + i * 0.2, 1.42), (2.45, 0.035, 0.34))
    petrilog(-0.15, 0.25, 0.98, 2.1, 0.52)
    for x in (-0.75, 0.45):
        box("plankdark", (x, 0.25, 0.32), (0.3, 1.2, 0.34))
    # Crank wheel.
    spokes("iron", 1.95, 0.1, 1.25, 0.78, 0.08)
    limb("rust", (1.45, 0.0, 1.65), (2.3, 0.0, 1.65), 0.05)
    box("iron", (1.95, 0.35, 0.65), (0.25, 0.4, 1.2))
    # Water drip.
    path("copper", [(-1.65, 1.1, 2.7), (-0.8, 0.25, 2.8), (-0.8, 0.25, 2.1)], 0.045)
    barrel(-1.95, 1.4, z=0.14, m="tin", top="water", h=0.9, r=0.32)
    petrilog(-1.9, -0.9, 0.42, 1.5, 0.34, PI / 2 - 0.2)
    for k in range(4):
        box("petrilight" if k % 2 else "petriring", (1.1, -1.55, 0.2 + 0.1 * k), (1.9, 0.55 - 0.03 * k, 0.085), rot=(0, 0, 0.04 * (-1) ** k))
    heap("petrilight", -0.55, -1.5, 0.45, 0.25, 3, 4)
    worker(-0.95, -1.35, 2.7, "canvas", left=(0.2, -0.45, 1.05), right=(-0.2, -0.45, 1.05), hat="iron")
    sign(0.3, -0.56, 2.5, 0.42, 0.6)


def pane(*pts):
    """One thin sheet of Glass. The two-sided sheet() would hide what is behind it."""
    me = bpy.data.meshes.new("pane")
    me.from_pydata([Vector(p) for p in pts], [], [list(range(len(pts)))])
    o = bpy.data.objects.new("pane", me)
    bpy.context.scene.collection.objects.link(o)
    me.materials.append(mat("glass"))


@model(None)
def hothouse():
    plot(5.8, 4.8, "rock", seed=41)
    box("brickdark", (0, 0.35, 0.36), (4.4, 2.7, 0.5))
    box("earthdark", (0, 0.35, 0.6), (4.1, 2.4, 0.06))
    def arch(x, r=0.055, m="iron"):
        path(m, [(x, -0.95, 0.6), (x, -0.85, 1.6), (x, -0.35, 2.4), (x, 0.35, 2.75), (x, 1.05, 2.4), (x, 1.55, 1.6), (x, 1.65, 0.6)], r)
    for i in range(5):
        arch(-2.1 + 1.05 * i, m="iron")
    for y, z in ((-0.85, 1.6), (-0.35, 2.4), (0.35, 2.75), (1.05, 2.4), (1.55, 1.6)):
        limb("iron", (-2.1, y, z), (2.1, y, z), 0.045)
    for i in range(4):
        x0, x1 = -2.08 + 1.05 * i, -1.07 + 1.05 * i
        for (y0, z0), (y1, z1) in (((-0.95, 0.6), (-0.85, 1.6)), ((-0.85, 1.6), (-0.35, 2.4)), ((-0.35, 2.4), (0.35, 2.75))):
            if (i, z0) != (2, 0.6):
                pane((x0, y0, z0), (x1, y0, z0), (x1, y1, z1), (x0, y1, z1))
    for x, y, h in ((-1.55, 0.6, 1.7), (-0.55, 0.9, 1.85), (0.5, 0.8, 1.7), (1.55, 0.6, 1.75)):
        pine(x, y, h, 0.58)
    for i in range(9):
        ball("herb" if i % 2 else "leaf", (-1.8 + i * 0.45, -0.35, 0.76), (0.18, 0.18, 0.2), sub=1)
    for x in (-1.05, 0.0, 1.05):
        box("glow_amber", (x, 0.35, 2.55), (0.55, 0.14, 0.06))
    # Water tank and pipe.
    cone("tin", (-2.3, -1.45, 0.72), 0.36, 0.36, 1.1, n=12)
    ring("side_color", (-2.3, -1.45, 0.95), 0.37, 0.06, n=12)
    path("copper", [(-2.3, -1.45, 1.3), (-2.0, -1.2, 1.45), (-1.7, -0.95, 0.95), (1.6, -0.98, 0.75)], 0.045)
    logs(1.75, -1.6, 3, 1.3, 0.14)
    worker(0.55, -1.55, PI - 0.3, "canvas", left=(0.2, -0.4, 1.0), right=(-0.2, -0.4, 0.85), hat="grain")
    sign(1.55, -1.02, 1.55, 0.4, 0.6)


@model(None)
def landing_ship():
    """The ship that brought the Elarans, half taken apart, and a Guard with a stone shield."""
    plot(7.4, 5.0, "rock", seed=45)
    # The hull lies along X, bow to the left. Each station: x, half width, floor, rim.
    st = [(-3.0, 0.08, 1.35, 2.5), (-2.3, 0.62, 0.7, 2.3), (-1.4, 1.0, 0.4, 2.1), (-0.4, 1.15, 0.32, 2.0), (0.6, 1.15, 0.32, 2.0), (1.6, 1.05, 0.4, 2.1), (2.5, 0.85, 0.6, 2.4)]
    side = lambda i, s, k: (st[i][0], 0.75 + s * st[i][1] * (0.45 + 0.55 * min(1, k * 1.7)), st[i][2] + (st[i][3] - st[i][2]) * k)
    for i in range(len(st)):
        for s in (-1, 1):
            path("plankdark", [side(i, s, k) for k in (0, 0.3, 0.6, 1.0)], 0.07, 0.055)
        limb("plankdark", side(i, -1, 0), side(i, 1, 0), 0.07)
    path("iron", [(x, 0.75, z - 0.1) for x, _, z, _ in st], 0.09)
    for i in range(len(st) - 1):
        for s in (-1, 1):
            for j in range(5):
                if s == -1 and i in (3, 4) and j > 0 or s == -1 and i == 5 and j > 2 or s == -1 and i == 2 and j == 4:
                    continue
                a, b = j / 5, (j + 1) / 5 - 0.015
                sheet("plank" if (i + j) % 3 else "plankdark", side(i, s, a), side(i + 1, s, a), side(i + 1, s, b), side(i, s, b))
            if s == 1 or i not in (3, 4):
                limb("plankdark", side(i, s, 1), side(i + 1, s, 1), 0.07)
    # Stern cabin, engine bells and the mast with the Side's cloth.
    box("plank", (2.05, 0.75, 2.45), (1.05, 1.5, 0.75))
    box("slate", (2.05, 0.75, 2.88), (1.25, 1.75, 0.12))
    win(1.52, 0.4, 2.45, 0.3, 0.3, side=True)
    win(2.05, -0.02, 2.5, 0.34, 0.3)
    for y in (0.35, 1.15):
        limb("copper", (2.5, y, 1.25), (3.15, y, 1.2), 0.16, 0.32, n=10)
    limb("plankdark", (-0.5, 0.75, 0.3), (-0.5, 0.75, 4.1), 0.09, 0.06)
    limb("plankdark", (-1.4, 0.7, 3.6), (0.4, 0.7, 3.6), 0.05)
    flag(-0.95, 0.62, 3.58, 0.6, 0.95)
    for x in (-1.9, 1.9):
        limb("plankdark", (x, -0.75, 0.1), (x, -0.15, 1.05), 0.07)
    # What was taken off, and the planet's own trees.
    stack("plank", 1.35, -1.55, 1, 3, 4, (1.7, 0.27, 0.08), turn=0.06)
    petrilog(-3.0, -1.0, 0.4, 0.9, 0.32, 1.2)
    # The Guard.
    def shield():
        cone("petrilight", (0, 0, 0), 0.62, 0.62, 0.14, rot=(PI / 2, 0, 0), n=9)
        cone("petriring", (0, -0.06, 0), 0.46, 0.46, 0.1, rot=(PI / 2, 0, 0), n=9)
        cone("petrilight", (0, -0.1, 0), 0.32, 0.32, 0.08, rot=(PI / 2, 0, 0), n=9)
        cone("petriring", (0, -0.13, 0), 0.15, 0.15, 0.06, rot=(PI / 2, 0, 0), n=9)
        ring("iron", (0, -0.02, 0), 0.63, 0.05, rot=(PI / 2, 0, 0), n=9)
    worker(-1.05, -1.5, -0.25, "teal", left=(0.3, -0.42, 1.0), right=(-0.42, -0.2, 0.95), hat="tin")
    at(shield, -0.78, -2.0, -0.25, z=1.05)
    limb("plankdark", (-1.55, -1.62, 0.15), (-1.55, -1.62, 2.1), 0.03)
    cone("tin", (-1.55, -1.62, 2.22), 0.08, 0, 0.3, n=4)
    worker(0.55, -0.75, 2.6, "sack", left=(0.35, -0.5, 1.3), right=(-0.35, -0.5, 1.25))
    box("plank", (0.75, -0.3, 1.5), (1.5, 0.26, 0.07), rot=(0, 0.06, 0.1))


@model(None)
def still():
    plot(5.2, 4.4, seed=43)
    lean(3.9, 2.0, 0.1, 0.8, hf=2.8, hb=2.1, roof="brickdark")
    cone("brick", (-0.95, -0.1, 0.45), 0.72, 0.68, 0.65, n=10)
    box("black", (-0.95, -0.77, 0.4), (0.4, 0.12, 0.36))
    ball("hot", (-0.95, -0.8, 0.35), (0.14, 0.08, 0.12), sub=1)
    ball("copper", (-0.95, -0.1, 1.15), (0.68, 0.68, 0.58))
    ring("rust", (-0.95, -0.1, 1.1), 0.69, 0.04, n=16)
    cone("copper", (-0.95, -0.1, 1.95), 0.32, 0.13, 0.7, n=12)
    path("copper", [(-0.95, -0.1, 2.25), (-0.75, -0.15, 2.5), (-0.2, -0.25, 2.4), (0.55, -0.35, 1.75)], 0.12, 0.07, n=8)
    # The coil in its cooling tub.
    cone("plankdark", (0.6, -0.35, 0.6), 0.52, 0.56, 0.95, n=14)
    for z in (0.35, 0.9):
        ring("iron", (0.6, -0.35, z), 0.55, 0.03, n=14)
    disc("water", (0.6, -0.35, 1.06), 0.5, 0.03, 14)
    for i in range(3):
        ring("copper", (0.6, -0.35, 1.2 + 0.18 * i), 0.3, 0.05, n=14)
    limb("copper", (0.55, -0.9, 0.55), (0.5, -1.2, 0.5), 0.045)
    cone("tin", (0.5, -1.25, 0.28), 0.12, 0.17, 0.28, n=10)
    # Barrels.
    for i, (y, z) in enumerate(((0.2, 0.42), (0.85, 0.42), (0.52, 0.94))):
        limb("plankdark", (1.35, y, z), (2.1, y, z), 0.29, n=12)
        for x in (1.5, 1.95):
            limb("iron", (x - 0.03, y, z), (x + 0.03, y, z), 0.305, n=12)
        limb("plank", (1.33, y, z), (1.36, y, z), 0.24, n=12)
    # Berries.
    box("plank", (-1.75, -1.35, 0.32), (0.75, 0.6, 0.36), top=1.1)
    for i in range(11):
        ball("berry" if i % 3 else "dyered", (-2.0 + 0.17 * (i % 4), -1.5 + 0.16 * (i // 4), 0.54), 0.1, sub=1)
    for i in range(3):
        cone(("herb", "teal", "herb")[i], (1.5 + 0.24 * i, -1.35, 0.35), 0.09, 0.09, 0.36, n=8)
        cone(("herb", "teal", "herb")[i], (1.5 + 0.24 * i, -1.35, 0.61), 0.08, 0.03, 0.18, n=8)
    worker(-0.35, -1.55, 0.35, "wine", left=(0.25, -0.3, 1.3), right=(-0.3, -0.05, 0.85), apron="bark")
    cone("glass", (-0.04, -1.93, 1.4), 0.06, 0.08, 0.16, n=8)
    sign(1.35, -0.28, 2.72, 0.42, 0.6)


# --- Diorama ------------------------------------------------------------------

@scene
def working_chain():
    """Wood and Ore come in on the left, Tools go out on the right, and Slag stays where it fell."""
    plot(14.6, 10.4, "earthdark", h=0.5, seed=51, n=40, z=-0.55)
    plot(14.2, 10.0, "grass", h=0.12, seed=52, n=40, z=-0.05)
    # The road in front, with a bend to the Smelter.
    plot(13.4, 1.5, "road", h=0.1, seed=53, n=30, y=-2.7)
    plot(1.5, 3.0, "road", h=0.1, seed=54, n=20, x=-1.4, y=-1.6, z=-0.005)
    rd = random.Random(8)
    for i in range(24):
        box("earth", (-6.0 + i * 0.52, -2.7 + rd.uniform(-0.45, 0.45), 0.09), (0.36, 0.26, 0.05), rot=(0, 0, rd.uniform(0, 3)))
    at(sawmill, -4.55, 1.25, 0.12, 0.86)
    at(smelter, 0.35, 1.7, 0.0, 0.9)
    at(toolmaker, 4.85, 1.2, -0.08, 0.86)
    for x, y, h in ((-6.4, 3.9, 3.2), (-5.4, 4.3, 3.8), (-3.9, 4.2, 3.0), (-2.7, 4.3, 3.6), (2.9, 4.3, 3.4), (4.2, 4.2, 2.8), (6.3, 3.7, 3.3), (-6.6, -4.0, 1.4)):
        pine(x, y, h)
    for x, y in ((-6.3, -1.5), (6.5, -4.0), (3.0, -4.3), (-3.6, -4.2)):
        ball("stone", (x, y, 0.12), (0.38, 0.3, 0.24), sub=1, rot=(x, y, 0))
    for x, y in ((-5.4, -4.2), (-3.0, -3.9), (1.0, -4.0), (4.8, -4.3), (6.6, -1.6), (2.7, -0.9)):
        tuft(x, y, 0.45, "herb", 0.05, 1.3)
    cart(-4.3, -2.75, PI / 2, lambda: stack("plank", 0, 0, 3, 1, 3, (0.22, 1.5, 0.08), z=0.6), z=0.02)
    worker(-2.45, -2.75, PI / 2, "dyeblue", left=(0.24, -0.35, 0.85), right=(-0.24, -0.35, 0.85), hat="bark", z=0.05)
    def bars():
        for i in range(6):
            box("tin", (-0.2 + 0.4 * (i % 2), -0.35 + 0.35 * (i // 2), 0.68), (0.34, 0.26, 0.15))
    cart(2.7, -2.6, PI / 2, bars, z=0.02)
    worker(4.55, -2.6, PI / 2, "dyered", left=(0.24, -0.35, 0.85), right=(-0.24, -0.35, 0.85), z=0.05)
    heap("slag", -1.3, -0.25 - 3.85, 0.85, 0.65, 12, 11, z=0.02)
    worker(0.05, -4.05, -1.75, "ash", left=(0.2, -0.4, 0.95), right=(-0.2, -0.3, 0.8), z=0.05)
    limb("plank", (0.2, -4.2, 1.15), (-0.6, -3.95, 0.6), 0.025)
    box("tin", (-0.7, -3.92, 0.52), (0.26, 0.24, 0.05), rot=(0, -0.6, 0))


run(__file__)
