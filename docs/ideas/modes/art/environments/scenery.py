"""Ground, plants, huts, people and light for the environment dioramas."""
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import kit
from kit import *
from mathutils import Euler, Matrix, noise

R = random.Random(7)

for name, code in {
    "grass": "4c5c38", "grass2": "5d6a3f", "grassdark": "38472f", "dirt": "6a5440", "dirtdark": "463829", "mud": "6b5b48",
    "mudwet": "51483c", "snow": "b4c0c8", "snow2": "95a6b3", "icepale": "7fa3b2", "icedeep": "466c80", "sand": "b3a07c",
    "sand2": "9c8660", "sanddark": "7a6548", "basalt": "363338", "basalt2": "4b464b", "ashgrey": "6b6566", "sulphur": "a08c34",
    "regolith": "6b6670", "regolith2": "585360", "regodark": "3f3b47", "salt": "aaa7a4", "petrified": "8a6a5c", "petricut": "a98f78",
    "cave": "545a6c", "cave2": "434859", "cavemoss": "4b7068", "hide": "66604e", "hidedark": "48443a", "hidelight": "837a62",
    "reed": "7d7644", "thatch": "857046", "plaster": "a3957c", "slate": "3d4552", "deepwater": "2c4a55", "bogwater": "5c7f80",
    "rustdark": "5a3626", "hull": "5f6a6c", "hulldark": "3c4446", "pinegreen": "2f463a", "pine2": "3b5342", "autumn": "7d5a30",
    "capred": "7c4038", "capteal": "3a6a6c", "capviolet": "574a78", "stem": "9a9080", "cactus": "566b46", "boar": "4d3c30",
    "wool": "8b8377", "cloudgrey": "5a6470", "clouddark": "3a424e", "dust": "9a7a50", "horn": "9c8e70",
}.items():
    colour(name, code)
GLOW.update({"lava": "ee3a08", "lavahot": "f58a14", "crystalglow": "2f9db8", "capglow": "3fc7a8", "bolt": "7fb4ff", "wisp": "8fd65a"})
GHOST.update({"mist": "a9b8ae", "steam": "c8d2d8", "smoke": "3f3a3c", "sandcloud": "b89c70", "rainline": "9fb6c4", "bluecloud": "b9c8da"})
ALPHA = {"mist": 0.2, "steam": 0.34, "smoke": 0.72, "sandcloud": 0.3, "rainline": 0.4, "bluecloud": 0.6}
kit.EDGED.update({"hull", "petricut", "slate", "rustdark", "basalt2"})

# --- Light: stage() makes unlit lamps first, so that they aren't joined into the model.
_stage, LAMPS = kit.stage, []


def _lit_stage():
    cam = _stage()
    LAMPS.clear()
    for _ in range(9):
        bpy.ops.object.light_add(type="POINT")
        o = bpy.context.object
        o.data.energy, o.data.shadow_soft_size = 0, 0.35
        LAMPS.append(o)
    bpy.context.scene.camera = cam
    R.seed(7)
    for k, a in ALPHA.items():
        mat(k).node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = a
        mat(k).node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 0.12
    for k, e in {"lava": .85, "lavahot": 1.0, "bolt": 2.5, "crystalglow": .7, "capglow": 1.3, "wisp": 3.0}.items():
        mat(k).node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = e
    return cam


kit.stage = _lit_stage


def rgb(code):
    return [(int(code[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4)]


def mood(key, key_e, rim, rim_e, sky, sky_e, frm=None):
    for nm, c, e in (("Key", key, key_e), ("Rim", rim, rim_e)):
        d = bpy.data.objects[nm].data
        d.color, d.energy = rgb(c), e
    if frm:
        o = bpy.data.objects["Key"]
        o.location = frm
        kit.look_at(o, (0, 0, 0))
    bg = bpy.context.scene.world.node_tree.nodes["Background"]
    bg.inputs[0].default_value, bg.inputs[1].default_value = (*rgb(sky), 1), sky_e


def lamp(loc, code, energy, size=0.35):
    o = next(l for l in LAMPS if not l.data.energy)
    o.location, o.data.color, o.data.energy, o.data.shadow_soft_size = loc, rgb(code), energy, size


# --- Ground
_h = [lambda x, y: 0.0]


def G(x, y):
    return _h[0](x, y)


def nz(x, y, s=0.3, seed=0.0):
    return noise.noise(Vector((x * s, y * s, seed * 7.3)))


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def mesh(name, verts, faces, mats, idx=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    for m in mats:
        me.materials.append(mat(m))
    if idx:
        for p, i in zip(me.polygons, idx):
            p.material_index = i
    me.validate()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def terrain(h, paint, side="dirtdark", soil="dirt", w=14, d=10, nx=56, ny=40, level=None, liquid="water", rough=0.05, base=0.0,
            seed=1, under=None, soften=0.12):
    """A slab with height h(x, y), a colour per face from paint(x, y, z, slope) and a rough cut edge."""
    rnd = random.Random(seed)
    level = -99 if level is None else level
    _h[0] = lambda x, y: max(h(x, y), level)
    V, wet = [], []
    for j in range(ny + 1):
        for i in range(nx + 1):
            u, v = 2 * i / nx - 1, 2 * j / ny - 1
            x, y = u * w / 2 * math.sqrt(1 - soften * v * v * 2), v * d / 2 * math.sqrt(1 - soften * u * u * 2)
            edge = i in (0, nx) or j in (0, ny)
            if edge:
                k = 1 + 0.035 * nz(x, y, 0.9, seed)
                x, y = x * k, y * k
            else:
                x += rnd.uniform(-0.3, 0.3) * w / nx
                y += rnd.uniform(-0.3, 0.3) * d / ny
            z = h(x, y) + rnd.uniform(-rough, rough)
            wet.append(z < level)
            V.append((x, y, max(z, level)))
    names, F, idx = [], [], []

    def add(f, m):
        if m not in names:
            names.append(m)
        F.append(f)
        idx.append(names.index(m))
    for j in range(ny):
        for i in range(nx):
            a = j * (nx + 1) + i
            q = (a, a + 1, a + nx + 2, a + nx + 1)
            for t in (((q[0], q[1], q[2]), (q[0], q[2], q[3])) if (i + j) % 2 else ((q[0], q[1], q[3]), (q[1], q[2], q[3]))):
                c = sum((Vector(V[k]) for k in t), Vector()) / 3
                n = (Vector(V[t[1]]) - Vector(V[t[0]])).cross(Vector(V[t[2]]) - Vector(V[t[0]])).normalized()
                add(t, liquid if sum(wet[k] for k in t) >= 2 else paint(c.x, c.y, c.z, 1 - n.z))
    loop = [i for i in range(nx + 1)] + [j * (nx + 1) + nx for j in range(1, ny + 1)] \
        + [ny * (nx + 1) + i for i in range(nx - 1, -1, -1)] + [j * (nx + 1) for j in range(ny - 1, 0, -1)]
    n = len(loop)
    rings = [loop]
    for lvl in (1, 2):
        r = []
        for k in loop:
            x, y, z = V[k]
            zz = base + (z - base) * (0.62 + rnd.uniform(-0.1, 0.1)) if lvl == 1 else base
            s = (0.985 if lvl == 1 else 0.965) + rnd.uniform(-0.012, 0.012)
            r.append(len(V))
            V.append((x * s, y * s, zz))
        rings.append(r)
    for (a, b), m in zip(((rings[0], rings[1]), (rings[1], rings[2])), (soil, side)):
        for k in range(n):
            add((a[k], b[k], b[(k + 1) % n], a[(k + 1) % n]), m)
    if under:
        add(tuple(rings[2][::-1]), under)
    return mesh("ground", V, F, names, idx)


def put(fn, x, y, rot=0.0, k=1.0, dz=0.0, tilt=(0, 0), z=None):
    """Runs fn, then moves everything it made to a spot on the ground."""
    before = set(bpy.data.objects)
    fn()
    kit._necks.clear()
    s = k if isinstance(k, tuple) else (k, k, k)
    M = Matrix.Translation((x, y, (G(x, y) if z is None else z) + dz)) @ Euler((tilt[0], tilt[1], rot)).to_matrix().to_4x4() \
        @ Matrix.Diagonal((*s, 1))
    for o in set(bpy.data.objects) - before:
        o.data.transform(M @ o.matrix_basis)
        o.matrix_basis.identity()


def rock(m, x, y, r, sq=0.75, dz=0.0):
    ball(m, (x, y, G(x, y) + r * sq * 0.35 + dz), (r * R.uniform(0.8, 1.2), r * R.uniform(0.75, 1.1), r * sq),
         rot=(R.uniform(-.3, .3), R.uniform(-.3, .3), R.uniform(0, 6)), sub=1)


def tuft(m, x, y, h=0.35, n=4, r=0.05):
    z = G(x, y)
    for i in range(n):
        a = R.uniform(0, 6.28)
        limb(m, (x + C(a) * 0.05, y + SN(a) * 0.05, z - 0.03), (x + C(a) * h * 0.45, y + SN(a) * h * 0.45, z + h * R.uniform(0.7, 1.1)), r, 0.004, n=3)


def scatter(fn, n, ok, w=6.6, d=4.6, seed=3):
    r = random.Random(seed)
    done = 0
    for _ in range(n * 40):
        x, y = r.uniform(-w, w), r.uniform(-d, d)
        if abs(x / 6.9) ** 3.2 + abs(y / 4.9) ** 3.2 < .8 and ok(x, y):
            fn(x, y)
            done += 1
            if done == n:
                return


# --- Plants
def pine(h=4.5, m="pinegreen", m2="pine2", snow=False, seed=None):
    limb("bark", (0, 0, -0.2), (0, 0, h * 0.5), h * 0.035, h * 0.022, n=6)
    for i in range(5):
        t = i / 5
        z = h * (0.24 + t * 0.64)
        r = h * (0.21 - t * 0.155)
        dx, dy = R.uniform(-.04, .04), R.uniform(-.04, .04)
        cone(m if i % 2 else m2, (dx, dy, z), r, r * 0.12, h * 0.25, rot=(R.uniform(-.06, .06), R.uniform(-.06, .06), R.uniform(0, 3)), n=8)
        if snow:
            cone("snow", (dx, dy, z + h * 0.05), r * 0.86, r * 0.1, h * 0.215, rot=(R.uniform(-.05, .05), 0, R.uniform(0, 3)), n=7)


def oak(h=4.5, m="grassdark", m2="leafdark", m3="leaf"):
    path("bark", [(0, 0, -0.2), (0.08, 0, h * 0.25), (-0.04, 0.05, h * 0.5)], h * 0.055, h * 0.035, n=7)
    for a in range(5):
        t = a * 1.257 + R.uniform(-.3, .3)
        limb("bark", (0, 0, h * 0.38), (C(t) * h * 0.2, SN(t) * h * 0.2, h * 0.6), h * 0.022, h * 0.012, n=5)
        ball((m, m2, m3)[a % 3], (C(t) * h * 0.21, SN(t) * h * 0.21, h * (0.63 + 0.05 * (a % 2))), (h * .17, h * .17, h * .13), rot=(0, 0, t), sub=1)
    ball(m2, (0, 0, h * 0.8), (h * .2, h * .2, h * .15), sub=1)
    ball(m, (h * .06, -h * .06, h * 0.68), (h * .2, h * .2, h * .14), sub=1)


def deadtree(h=3.5, m="bark", lean=0.15, twigs=5):
    pts = [(0, 0, -0.2), (lean * h * .3, 0, h * .35), (lean * h * .5, 0.08, h * .65), (lean * h, 0, h)]
    path(m, pts, h * .05, h * .012, n=6)
    for i in range(twigs):
        z = h * (0.42 + i * 0.11)
        x = lean * z * 0.85
        a = i * 2.4 + 0.4
        l = h * (0.34 - i * 0.04)
        path(m, [(x, 0, z), (x + C(a) * l * .55, SN(a) * l * .55, z + l * .25), (x + C(a) * l, SN(a) * l, z + l * .75)], h * .02, h * .005, n=5)


def stump(r=0.26, m="bark", cut="woodlight"):
    cone(m, (0, 0, 0.12), r * 1.25, r, 0.36, n=8)
    cone(cut, (0, 0, 0.31), r * 0.86, r * 0.84, 0.03, n=8)
    for a in range(4):
        limb(m, (C(a * 1.6) * r * .6, SN(a * 1.6) * r * .6, 0.12), (C(a * 1.6) * r * 1.8, SN(a * 1.6) * r * 1.8, -0.03), r * .3, r * .12, n=5)


def mushroom(h=3, cap="capviolet", glow="capglow", w=0.42, lean=0.1):
    path("stem", [(0, 0, -.1), (lean * h * .2, 0, h * .45), (lean * h * .6, 0, h * .9)], h * .06, h * .04, n=8)
    x = lean * h * .6
    cone(cap, (x, 0, h * .93), h * w, h * w * .55, h * .13, n=11)
    cone(cap, (x, 0, h * 1.045), h * w * .55, h * w * .1, h * .1, n=11)
    cone(glow, (x, 0, h * .855), h * w * .3, h * w * .9, h * .035, n=11)
    for i in range(5):
        a = i * 1.3
        ball(glow, (x + C(a) * h * w * .62, SN(a) * h * w * .62, h * 1.0), h * .025, sub=1)
    ring("stem", (lean * h * .45, 0, h * .68), h * .06, h * .015, n=9)


def cap_cluster(m="capteal", n=5):
    for i in range(n):
        a, r, h = i * 2.1, 0.1 + i * 0.07, 0.5 - i * 0.06
        x, y = C(a) * r, SN(a) * r
        limb("stem", (x, y, 0), (x * 1.2, y * 1.2, h), .035, .028, n=5)
        cone(m, (x * 1.2, y * 1.2, h + .04), .14, .03, .11, n=7)
        cone("capglow", (x * 1.2, y * 1.2, h - .015), .07, .13, .02, n=7)


# --- People and their things
def worker(coat="cloth", tool="pick", hat="thatch", legs="dirtdark", skin="skin", sash=True, pose=0):
    left, right = ((0.42, -0.42, 1.12), (-0.3, -0.5, 1.0)) if not pose else ((0.35, -0.3, 1.75), (-0.2, -0.35, 1.6))
    human(skin, coat, legs, left, right, head=0.165, hz=1.63)
    if sash:
        box("side_color", (0, -0.17, 1.1), (0.5, 0.04, 0.16), rot=(0, .5, 0))
        box("side_color", (0, 0.16, 1.05), (0.42, 0.05, 0.55))
    if hat == "hood":
        ball(coat, (0, 0.04, 1.66), (.21, .2, .22), sub=1)
    elif hat == "helm":
        ball("glass", (0, -.02, 1.64), .27, sub=2)
        box("grey", (0, .22, 1.2), (.38, .2, .55))
    elif hat:
        cone(hat, (0, 0, 1.76), .3, .06, .16, n=8)
    a, b = Vector(left), Vector(right)
    d = (a - b).normalized()
    p, q = b - d * .35, a + d * .45
    if tool:
        limb("wood", p, q, .028, n=5)
    if tool == "pick":
        n = d.cross(Vector((0, 1, 0))).normalized() * .34
        path("steel", [q - n - d * .1, q, q + n - d * .1], .045, .02, n=5)
    if tool == "axe":
        box("steel", q - d * .06 + Vector((0, 0, .1)), (.06, .26, .26), top=1.2)
    if tool == "torch":
        ball("flame", q, .11, sub=1)
        ball("flameyellow", q + Vector((0, -.05, .06)), .06, sub=1)
    if tool == "lamp":
        limb("dark", q, q - Vector((0, 0, .22)), .012, n=4)
        box("glow_amber", q - Vector((0, 0, .32)), (.15, .15, .2))
        box("dark", q - Vector((0, 0, .2)), (.18, .18, .04))


def crate(m="wood", s=.5):
    box(m, (0, 0, s / 2), (s, s, s))
    for z in (.06, s - .06):
        box("woodlight", (0, 0, z), (s * 1.06, s * 1.06, .07))


def barrel(m="wood", r=.2, h=.55):
    cone(m, (0, 0, h * .25), r * .85, r, h * .5, n=9)
    cone(m, (0, 0, h * .75), r, r * .85, h * .5, n=9)
    for z in (.15, .85):
        ring("dark", (0, 0, h * z), r * .92, .018, n=9)


def cart(load="logs"):
    box("wood", (0, 0, .52), (1.7, .85, .08))
    for y in (-.42, .42):
        box("woodlight", (0, y, .67), (1.7, .05, .22))
    for x in (-.5, .5):
        for y in (-.52, .52):
            ring("wood", (x, y, .36), .32, .05, (PI / 2, 0, 0), 12)
            for a in range(3):
                box("wood", (x, y, .36), (.05, .04, .6), rot=(0, a * PI / 3, 0))
    for y in (-.25, .25):
        limb("wood", (.8, y, .5), (1.75, y * .8, .42), .035, n=5)
    if load == "logs":
        for y, z in ((-.24, .72), (.02, .72), (.26, .72), (-.1, .94), (.14, .94)):
            limb("bark", (-.95, y, z), (.85, y, z), .125, n=7)
            limb("woodlight", (-.97, y, z), (.87, y, z), .1, n=7)
    elif load == "sacks":
        for x, y, z in ((-.5, -.15, .75), (0, .15, .75), (.5, -.1, .75), (-.2, .1, 1.0), (.25, 0, 1.0)):
            ball("cloth", (x, y, z), (.3, .24, .18), sub=1)
    else:
        for i in range(9):
            ball(load, (-.6 + (i % 5) * .3, -.18 + (i // 5) * .3, .74 + (i % 2) * .1), .2, rot=(i, i, 0), sub=1)


def gable(m, w, d, h, z):
    """A triangular prism with its ridge along x."""
    a, b = w / 2, d / 2
    mesh("gable", [(-a, -b, z), (a, -b, z), (a, b, z), (-a, b, z), (-a, 0, z + h), (a, 0, z + h)],
         [(0, 1, 5, 4), (2, 3, 4, 5), (1, 2, 5), (3, 0, 4), (0, 3, 2, 1)], [m])


def hut(w=2.6, d=2.2, h=1.6, wall="plaster", roof="slate", frame="wood", rh=1.2, snow=False, chimney=True, banner=True, lit=True, stone="stone"):
    """Front and door on -Y, ridge along x."""
    box(stone, (0, 0, .1), (w + .3, d + .3, .3))
    box(wall, (0, 0, h / 2 + .2), (w, d, h))
    gable(wall, w - .02, d, rh * .92, h + .2)
    for x in (-w / 2, w / 2, -w * .17, w * .17):
        box(frame, (x, -d / 2, h / 2 + .2), (.13, .13, h))
    for x in (-w / 2, w / 2):
        box(frame, (x, d / 2, h / 2 + .2), (.13, .13, h))
        box(frame, (x, 0, h + .2), (.14, d, .12))
        box(frame, (x, 0, h + .2 + rh * .4), (.12, .1, rh * .8))
    box(frame, (0, -d / 2, h + .18), (w, .12, .13))
    a = math.atan2(rh, d / 2)
    l = math.hypot(rh, d / 2) + .35
    for s in (-1, 1):
        c = (l / 2 - .02)
        yy, zz = s * c * C(a), h + .22 + rh - c * SN(a) + .05
        box(roof, (0, yy, zz), (w + .55, l, .12), rot=(-s * a, 0, 0))
        for i in range(1, 4):
            q = l * i / 4
            box(roof, (0, s * q * C(a), h + .3 + rh - q * SN(a) + .05), (w + .57, .07, .08), rot=(-s * a, 0, 0))
        if snow:
            box("snow", (0, yy * .92, zz + .12), (w + .5, l * .88, .16), rot=(-s * a, 0, 0))
    limb("bark" if not snow else "snow", (-w / 2 - .3, 0, h + .3 + rh), (w / 2 + .3, 0, h + .3 + rh), .09, n=6)
    e = min(1, h / 1.5)  # Low walls get a lower door and windows, or they come through the roof.
    box("dirtdark", (0, -d / 2 - .03, .22 + .6 * e), (.62, .1, 1.2 * e))
    box(frame, (0, -d / 2 - .06, .22 + 1.22 * e), (.8, .12, .08))
    if lit:
        for x in (-w * .33, w * .33):
            box("glow_amber", (x, -d / 2 - .02, .22 + .86 * e), (.32, .08, .4 * e))
            box(frame, (x, -d / 2 - .06, .22 + .86 * e), (.04, .06, .42 * e))
            box(frame, (x, -d / 2 - .06, .22 + 1.08 * e), (.42, .08, .06))
    if chimney:
        box(stone, (w * .3, d * .2, h + rh + .1), (.36, .36, 1.3))
        box(stone, (w * .3, d * .2, h + rh + .78), (.46, .46, .12))
    if banner:
        x, z = -w / 2 - .2, h + rh + .3  # A flag on the ridge
        limb("bark", (x, 0, z), (x, 0, z + 1.0), .035)
        sheet("side_color", (x, 0, z + .95), (x + .62, -.06, z + .85), (x + .6, -.06, z + .5), (x, 0, z + .5))


def fence(pts, m="wood", h=.7):
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        limb(m, (x0, y0, G(x0, y0) - .1), (x0, y0, G(x0, y0) + h), .05, .04, n=5)
        for f in (.45, .85):
            limb(m, (x0, y0, G(x0, y0) + h * f), (x1, y1, G(x1, y1) + h * f), .03, n=4)
    x, y = pts[-1]
    limb(m, (x, y, G(x, y) - .1), (x, y, G(x, y) + h), .05, .04, n=5)


def cloud(m, x, y, z, k=1.0, n=7, seed=1, flat=.55):
    r = random.Random(seed)
    for i in range(n):
        ball(m, (x + r.uniform(-1.6, 1.6) * k, y + r.uniform(-.6, .6) * k, z + r.uniform(-.25, .3) * k),
             (r.uniform(.8, 1.25) * k, r.uniform(.6, .9) * k, r.uniform(.5, .75) * k * flat * 1.6), sub=2)


def bolt(x, y, z0, z1, m="bolt", r=.06):
    pts, n = [], 6
    for i in range(n + 1):
        t = i / n
        pts.append((x + (R.uniform(-.35, .35) if 0 < i < n else 0), y + (R.uniform(-.1, .1) if 0 < i < n else 0), z1 + (z0 - z1) * t))
    path(m, pts, r, r * .5, n=5)
    for i in (2, 3):
        p = pts[i]
        path(m, [p, (p[0] + .45, p[1], p[2] - .4), (p[0] + .5, p[1], p[2] - .85)], r * .5, r * .15, n=4)


def vent(m="stonedark", k=1.0, puff="steam", glow=None):
    for i in range(9):
        a = i * PI * 2 / 9
        ball(m, (C(a) * .5 * k, SN(a) * .5 * k, .12 * k), (.24 * k, .22 * k, .3 * k), rot=(a, i, 0), sub=1)
    cone(glow or "black", (0, 0, .12 * k), .4 * k, .4 * k, .1 * k, n=9)
    if puff:
        for i in range(5):
            ball(puff, (.1 * i * k, .05 * i * k, (.6 + i * .5) * k), (.2 + i * .1) * k, rot=(i, i, 0), sub=1)


def crystals(m="crystalglow", n=6, k=1.0, base="stonedark"):
    if base:
        ball(base, (0, 0, .05 * k), (.75 * k, .65 * k, .3 * k), sub=1)
    for i in range(n):
        a, r = i * 2.4, (.08 + .5 * i / n) * k
        h = (1.7 - 1.1 * i / n) * k
        shard(m, (C(a) * r, SN(a) * r, .1 * k), .2 * k * (1.1 - .4 * i / n), h * 1.4, rot=(SN(a) * -.5 * i / n, C(a) * .5 * i / n, a), n=6)
