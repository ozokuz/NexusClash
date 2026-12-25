"""Study buildings, the Discovery machine and the Breakthrough diorama. See ../kit.py for how to render."""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import kit
from kit import *
from mathutils import Matrix

for k, v in {"grass": "4d5538", "grass2": "5c6142", "dirt": "57483a", "dirt2": "6a5946", "plaster": "988b73",
             "slate": "3b434f", "canvas": "9a8c6c", "canvas2": "857857", "brass": "8f7240", "soot": "201e20",
             "book1": "6b3f3a", "book2": "3f5260", "book3": "57603f", "book4": "7d6a45", "coat": "4a5358",
             "coat2": "5f4a3a", "hair": "3d3028", "cloud1": "474d5c", "cloud2": "5b6270", "board": "2b332f", "lens": "181a26"}.items():
    colour(k, v)


def place(fn, loc, rz=0.0, k=1.0):
    """Runs fn at the origin, then moves what it made."""
    before = set(bpy.data.objects)
    fn()
    bpy.context.view_layer.update()
    m = Matrix.Translation(loc) @ Matrix.Rotation(rz, 4, "Z") @ Matrix.Scale(k, 4)
    for o in [o for o in bpy.data.objects if o not in before]:
        o.data.transform(m @ o.matrix_world)
        o.matrix_world = Matrix.Identity(4)
    kit._necks.clear()  # The kit's head fix is for models that are one figure.


def person(loc, rz=0.0, body="coat", legs="dark", left=(.36, -.12, .8), right=(-.36, -.12, .8), robe=False, hood=None, k=.9):
    def one():
        human("skin", body, legs, left, right, robe=robe, head=.17, hz=1.65)
        ball(hood or "hair", (0, .05, 1.7), (.185, .18, .19), sub=1)
        if hood:
            cone(hood, (0, .03, 1.44), .27, .17, .16, n=8)
    place(one, loc, rz, k)


def gable(m, x, y, z, w, d, h, t=.12, wall=None, inset=.25):
    """A roof with its ridge along x, standing on z. `wall` fills the two ends."""
    a, long = math.atan2(h, d / 2), math.hypot(d / 2, h)
    for s in (1, -1):
        box(m, (x, y + s * d / 4, z + h / 2), (w, long + t * .6, t), rot=(-s * a, 0, 0))
    limb(m, (x - w / 2 - .04, y, z + h + .03), (x + w / 2 + .04, y, z + h + .03), t * .75)
    if wall:
        for s in (1, -1):
            u, e = x + s * (w / 2 - inset), d / 2 - .1
            sheet(wall, (u, y - e, z), (u, y + e, z), (u, y, z + h - .06))


def shelf(x, y, z, w, h, rows=3, d=.3, seed=1):
    """A bookcase facing -Y."""
    rnd = random.Random(seed)
    box("bark", (x, y + d / 2, z + h / 2), (w, .05, h))
    for i in range(rows + 1):
        box("wood", (x, y, z + i * h / rows), (w, d, .05))
    for s in (1, -1):
        box("wood", (x + s * w / 2, y, z + h / 2), (.06, d, h))
    for i in range(rows):
        at = -w / 2 + .1
        while at < w / 2 - .22:
            bw = rnd.uniform(.12, .24)
            bh = h / rows * rnd.uniform(.6, .84)
            if rnd.random() > .12:
                box(rnd.choice(("book1", "book2", "book3", "book4", "paper")), (x + at + bw / 2, y - .02, z + i * h / rows + bh / 2 + .02), (bw * .9, d * .8, bh))
            at += bw


def papers(x, y, z, n=4, seed=2, r=.35):
    rnd = random.Random(seed)
    for i in range(n):
        box("paper", (x + rnd.uniform(-r, r), y + rnd.uniform(-r, r) * .5, z + i * .008), (.24, .31, .012), rot=(0, 0, rnd.uniform(-.7, .7)))


def bench(x, y, z=0.0, w=1.6, d=.75, h=.8, m="woodlight"):
    box(m, (x, y, z + h), (w, d, .08))
    for a in (1, -1):
        for b in (1, -1):
            box("bark", (x + a * (w / 2 - .1), y + b * (d / 2 - .1), z + h / 2), (.09, .09, h))


def telescope(a, b, r=.1):
    """A brass tube from a (eye) to b (sky)."""
    a, b = Vector(a), Vector(b)
    limb("brass", a, a.lerp(b, .3), r * .55, n=10)
    limb("dark", a.lerp(b, .28), a.lerp(b, .34), r * .85, n=10)
    limb("brass", a.lerp(b, .32), a.lerp(b, .72), r * .78, n=10)
    limb("dark", a.lerp(b, .7), a.lerp(b, .74), r * 1.12, n=10)
    limb("brass", a.lerp(b, .73), b, r, r * 1.05, n=10)
    limb("glow_blue", a.lerp(b, .99), a.lerp(b, 1.004), r * .85, n=10)


# --- Study Hall: an open front, so that you see the desks and the books ---------------------------------------------

@model(4.3)
def study_hall():
    box("stonedark", (0, 0, .12), (5.4, 4.2, .24))
    box("woodlight", (0, 0, .27), (5.1, 3.9, .08))
    box("plaster", (0, 1.7, 1.35), (4.8, .16, 2.1))
    for x in (-2.32, 2.32):  # Half walls, so that the light falls in.
        box("plaster", (x, .3, .75), (.16, 2.9, .9))
        box("bark", (x, .3, 1.22), (.26, 3.0, .1))
        for y, h in ((-.75, 3.05), (1.7, 2.3)):
            limb("bark", (x, y, .28), (x, y, h), .11)
    limb("bark", (.0, -.75, .28), (.0, -.75, 3.1), .08)
    limb("bark", (-2.6, -.75, 3.08), (2.6, -.75, 3.08), .1)
    a = math.atan2(.75, 2.45)
    box("slate", (0, .5, 2.8), (5.7, 3.3, .14), rot=(-a, 0, 0))
    for x in (-1.9, -.6, .7, 2.0):
        box("stonedark", (x, .5, 2.9), (.07, 3.32, .06), rot=(-a, 0, 0))
    for i in range(9):  # A strip of cloth along the eave.
        x = -2.7 + i * .6
        sheet("side_color", (x, -1.1, 3.27), (x + .6, -1.1, 3.27), (x + .3, -1.12, 2.93))
    shelf(-1.15, .3, .3, 2.05, 2.0, 4, seed=4)
    shelf(1.15, .3, .3, 2.05, 2.0, 4, seed=9)
    for n, x in enumerate((-1.2, 1.2)):
        bench(x, -1.45, .3, 1.7, .8, .72)
        papers(x - .15, -1.52, 1.08, 4, seed=n + 40, r=.35)
        limb("brass", (x + .62, -1.35, 1.06), (x + .62, -1.35, 1.5), .025)
        cone("dark", (x + .62, -1.37, 1.6), .2, .06, .16, n=8)
        ball("glow_amber", (x + .62, -1.37, 1.48), .1, sub=1)
        for i in range(3):
            box(("book1", "book2", "book4")[(i + n) % 3], (x - .6, -1.3, 1.12 + i * .11), (.36 - i * .03, .28, .1), rot=(0, 0, .2 * i))
    person((-1.2, -.72, .3), body="coat2", left=(.25, -.55, .95), right=(-.25, -.55, .95))
    person((1.4, -.72, .3), body="coat", left=(.3, -.5, .95), right=(-.2, -.25, 1.4), robe=True)
    box("board", (1.75, -2.45, .95), (1.05, .06, .75), rot=(-.12, 0, 0))
    for s in (1, -1):
        limb("wood", (1.75 + s * .57, -2.62, .0), (1.75 + s * .5, -2.4, 1.4), .04)
    limb("wood", (1.2, -2.54, .55), (2.3, -2.54, .55), .04)
    for z, w in ((1.15, .65), (.98, .45), (.8, .56)):
        box("white", (1.7 - (.65 - w) / 2, -2.5 + (z - .95) * .12, z), (w, .02, .025), rot=(-.12, 0, 0))
    limb("dark", (-1.75, 1.35, 2.3), (-1.75, 1.35, 4.0), .13, n=8)
    cone("dark", (-1.75, 1.35, 4.12), .24, .02, .18, n=8)
    box("stone", (-.6, -2.3, .08), (1.5, .5, .16))


# --- Great Study Hall ----------------------------------------------------------------------------------------------

@model(7.6)
def great_study_hall():
    box("stonedark", (0, 0, .18), (8.6, 5.4, .36))
    box("stone", (0, .2, 1.75), (7.8, 4.4, 2.8))
    box("stonelight", (0, .2, 3.2), (8.1, 4.7, .2))
    box("plaster", (0, .3, 4.3), (7.5, 4.0, 2.0))
    gable("slate", 0, .3, 5.25, 8.1, 4.9, 1.7, t=.16, wall="plaster", inset=.3)
    for x in (-3.0, -1.9, 1.9, 3.0):  # Tall windows with shelves behind the glass.
        box("dark", (x, -2.03, 1.85), (.86, .1, 2.0))
        box("glow_amber", (x, -2.07, 1.85), (.68, .06, 1.82))
        for i, z in enumerate((1.18, 1.72, 2.26)):
            box("bark", (x, -2.12, z), (.7, .05, .05))
            for j in range(4):
                h = .22 + .07 * ((i + j * 2) % 3)
                box(("book1", "book2", "book3", "book4")[(i + j) % 4], (x - .25 + j * .15, -2.115, z + h / 2 + .03), (.12, .04, h))
        limb("dark", (x, -2.15, .9), (x, -2.15, 2.8), .025, n=4)
    for x in (-3.55, -2.45, 2.45, 3.55):
        box("stonelight", (x, -2.1, 1.75), (.24, .3, 2.8), top=.85)
    for x in (-3.0, -1.9, 1.9, 3.0):
        win(x, -1.72, 4.3, .6, .9)
        limb("dark", (x, -1.77, 3.86), (x, -1.77, 4.74), .025, n=4)
    for x in (-3.65, -2.45, 2.45, 3.65):
        box("bark", (x, -1.72, 4.3), (.16, .12, 2.0))
    # The middle part with the clock.
    box("stone", (0, -1.75, 3.0), (2.3, 1.3, 5.3))
    box("stonelight", (0, -1.75, 5.7), (2.55, 1.5, .2))
    for s in (1, -1):
        box("stonelight", (s * 1.12, -2.38, 3.0), (.2, .16, 5.3))
    cone("side_color", (0, -1.75, 6.55), 1.75, .12, 1.6, rot=(0, 0, PI / 4), n=4)
    limb("brass", (0, -1.75, 7.2), (0, -1.75, 7.9), .04)
    ring("brass", (0, -1.75, 7.75), .22, .03, rot=(PI / 2, 0, .5), n=12)
    ball("brass", (0, -1.75, 7.75), .09, sub=1)
    limb("dark", (0, -2.4, 4.65), (0, -2.5, 4.65), .74, n=16)
    limb("paper", (0, -2.48, 4.65), (0, -2.54, 4.65), .62, n=16)
    for i in range(12):
        t = i * PI / 6
        box("dark", (.5 * C(t), -2.56, 4.65 + .5 * SN(t)), (.09, .03, .04), rot=(0, -t, 0))
    limb("dark", (0, -2.58, 4.65), (.28, -2.58, 4.9), .035, n=4)
    limb("dark", (0, -2.58, 4.65), (-.08, -2.58, 5.1), .025, n=4)
    door(-2.44, 1.15, 2.3, frame="wood", z=.36, inside="glow_amber")
    box("bark", (0, -2.5, 3.1), (1.5, .1, .5))
    for i in range(4):
        box("paper", (-.42 + i * .28, -2.56, 3.1), (.18, .03, .26))
    for i in range(3):
        box("stone", (0, -2.75 - i * .3, .3 - i * .1), (2.6 + i * .4, .5, .14 + (2 - i) * .02))
    for s in (1, -1):
        limb("dark", (s * 1.75, -2.75, 0), (s * 1.75, -2.75, 1.7), .05)
        ball("glow_amber", (s * 1.75, -2.75, 1.82), .14, sub=1)
        box("stone", (s * 3.3, .4, 6.6), (.55, .55, 1.8))
        box("stonedark", (s * 3.3, .4, 7.5), (.7, .7, .14))
    flag(-3.55, -2.3, 3.0, w=.42, h=1.3)
    person((.55, -3.55, 0), rz=.3, body="coat", left=(.2, -.35, 1.05), right=(-.2, -.35, 1.05))
    box("book1", (.66, -3.9, .96), (.36, .26, .1), rot=(.3, 0, .3))
    person((-1.1, -3.3, 0), rz=-.5, body="coat2", robe=True)


# --- Observatory ---------------------------------------------------------------------------------------------------

@model(7.4)
def observatory():
    cone("stonedark", (0, 0, .35), 3.3, 2.7, .7, n=10)
    for x, y, r in ((-2.7, -1.2, .7), (2.6, -.9, .8), (1.7, -2.3, .55), (-1.0, 2.4, .8)):
        ball("stonedark", (x, y, .3), (r, r * .9, r * .75), sub=1)
    cone("stone", (0, 0, 2.6), 2.1, 1.75, 4.0, n=12)
    for z, r in ((.85, 2.2), (2.7, 1.98), (4.55, 1.95)):
        cone("stonelight", (0, 0, z), r, r, .2, n=12)
    for i in range(12):  # A stair around the front of the tower.
        t = PI * 1.02 + i * .145
        r = 2.28 - i * .012
        box("woodlight", (r * C(t), r * SN(t), .95 + i * .19), (.75, .36, .09), rot=(0, 0, t))
        limb("bark", (r * C(t) * 1.13, r * SN(t) * 1.13, .55 + i * .16), (r * C(t) * 1.13, r * SN(t) * 1.13, 1.65 + i * .19), .035, n=4)
    path("bark", [(2.58 * C(PI * 1.02 + i * .29), 2.58 * SN(PI * 1.02 + i * .29), 1.65 + i * .38) for i in range(6)], .045)
    t = PI * 1.02 + 12.6 * .145
    place(lambda: (box("bark", (0, 0, .75), (.95, .14, 1.55)), box("black", (0, -.05, .72), (.7, .14, 1.35))), (1.87 * C(t), 1.87 * SN(t), 3.0), t + PI / 2)
    place(lambda: box("woodlight", (0, -.35, 0), (1.3, .95, .12)), (1.95 * C(t), 1.95 * SN(t), 3.0), t + PI / 2)
    for a in (3.55, 4.25):
        place(lambda: win(0, 0, 0, .34, .6), (1.86 * C(a), 1.86 * SN(a), 3.75), a + PI / 2)
    # Dome: two shells of plates, open toward the front.
    slot = 4.52
    for i in range(14):
        a = slot + .3 + (i + .5) * (2 * PI - .6) / 14
        w = (2 * PI - .6) / 28
        for j in range(4):
            b0, b1 = j * .36, (j + 1) * .36
            q = [(1.95 * C(b) * C(a + s * w), 1.95 * C(b) * SN(a + s * w), 4.65 + 1.95 * SN(b)) for b, s in ((b0, -1), (b0, 1), (b1, 1), (b1, -1))]
            sheet("side_color" if i in (0, 1, 12, 13) else "slate", *q)
    for s in (-.3, .3):  # The edges of the slot.
        path("brass", [(1.98 * C(b) * C(slot + s), 1.98 * C(b) * SN(slot + s), 4.65 + 1.98 * SN(b)) for b in (0, .36, .72, 1.08, 1.44)], .07)
    ring("brass", (0, 0, 4.68), 1.98, .07, n=20)
    cone("brass", (0, 0, 6.6), .5, .3, .14, n=10)
    d = Vector((C(slot) * .72, SN(slot) * .72, .7))
    telescope(Vector((0, 0, 5.05)) - d * .7, Vector((0, 0, 5.05)) + d * 3.4, .36)
    limb("dark", (0, 0, 4.6), (0, 0, 5.1), .3, n=8)
    person((2.1, -2.7, .12), rz=.5, body="coat", hood="coat", left=(.3, -.3, 1.5), right=(-.36, -.1, .8))
    limb("brass", (2.4, -3.0, 1.45), (2.25, -3.45, 1.7), .05, .07)


# --- Field Laboratory ----------------------------------------------------------------------------------------------

@model(3.1)
def field_laboratory():
    disc("dirt", (0, 0, .04), 3.0, .08, 14)
    disc("dirt2", (.5, -.6, .08), 2.0, .04, 11)
    # A strange crack that glows, with probes in it.
    crack = [(2.6, .5), (1.9, -.15), (1.5, -.75), (.9, -1.25), (.45, -1.95)]
    W = (.05, .3, .42, .34, .06)
    for m, k, z in (("soot", 1.0, .125), ("glow_violet", .55, .14)):
        for i in range(4):
            (ax, ay), (bx, by) = crack[i], crack[i + 1]
            u, v = W[i] * k, W[i + 1] * k
            sheet(m, (ax - u, ay + u * .6, z), (bx - v, by + v * .6, z), (bx + v, by - v * .6, z), (ax + u, ay - u * .6, z))
    for i, (x, y) in enumerate(((1.35, .1), (2.3, -.3), (.75, -.75), (1.75, -1.35), (.2, -1.7), (1.15, -1.95))):
        box("stonedark", (x, y, .16), (.34, .26, .2), rot=(.3, .2, i))
    for x, y, h, r, l in ((1.95, .4, .9, .2, .3), (1.65, -.0, .55, .14, -.2), (.55, -1.35, .5, .13, .3), (1.5, -1.25, .7, .16, .35), (1.15, -1.65, .4, .11, -.3)):
        shard("glow_violet" if h > .6 else "stonedark", (x, y, .1), r, h * 1.4, rot=(l * .6, l, 0))
    # The canvas: four poles, sagging cloth, ropes.
    P = [(-2.2, -.7, 2.05), (.55, -.7, 2.2), (.55, 1.4, 2.6), (-2.2, 1.4, 2.5)]
    for x, y, z in P:
        limb("wood", (x, y, 0), (x, y, z + .12), .055)
    mid = (-.8, .35, 2.12)
    for i in range(4):
        a, b = P[i], P[(i + 1) % 4]
        sheet("canvas" if i % 2 else "canvas2", a, b, mid)
    for i in range(7):  # A torn edge at the front.
        x = -2.2 + i * .393
        sheet("side_color", (x, -.72, 2.05 + i * .021), (x + .39, -.72, 2.07 + i * .021), (x + .39 * .5, -.75, 1.72 + .03 * (i % 2)))
    sheet("canvas2", (-2.2, 1.4, 2.5), (.55, 1.4, 2.6), (.55, 1.45, .5), (-2.2, 1.45, .4))
    for a, b in (((-2.2, -.7, 2.05), (-2.85, -1.2, .08)), ((.55, 1.4, 2.6), (1.35, 2.1, .08)), ((-2.2, 1.4, 2.5), (-2.8, 1.9, .08))):
        limb("cloth", a, b, .015, n=4)
        limb("bark", (b[0], b[1], 0), (b[0], b[1], .25), .035)
    bench(-.9, .35, .08, 2.0, .8, .8)
    papers(-1.3, .25, .95, 4, seed=5)
    for x, m, h in ((-.55, "glow_green", .28), (-.35, "glass", .36), (-.12, "glow_violet", .24)):
        cone("glass", (x, .45, .94 + h / 2), .085, .05, h, n=8)
        cone(m, (x, .45, .94 + h * .22), .075, .065, h * .4, n=8)
    box("dark", (-1.65, .45, 1.1), (.36, .36, .36))  # The box with the dial, wired to the probes.
    limb("paper", (-1.65, .26, 1.12), (-1.65, .24, 1.12), .12, n=10)
    path("soot", [(-1.5, .3, .95), (-.9, -.25, .1), (.3, -.75, .1), (1.2, -.75, .95)], .022, n=5)
    # Tripod with an instrument aimed at the crack.
    for a in (.5, 2.6, 4.7):
        limb("wood", (.1 + .42 * C(a), -1.3 + .42 * SN(a), .05), (.1, -1.3, 1.25), .032)
    limb("brass", (-.22, -1.25, 1.45), (.38, -1.35, 1.2), .09, .12, n=9)
    limb("glow_violet", (.37, -1.35, 1.205), (.39, -1.353, 1.197), .1, n=9)
    limb("dark", (.1, -1.3, 1.2), (.1, -1.3, 1.36), .07)
    limb("brass", (1.2, -.75, .95), (1.42, -.8, .15), .035, .02)
    ball("dark", (1.2, -.75, 1.0), .09, sub=1)
    person((-.42, -1.05, .06), rz=.45, body="coat", left=(.2, -.36, 1.35), right=(-.22, -.42, 1.05))
    box("paper", (-.5, -1.55, 1.02), (.26, .2, .03), rot=(.5, 0, .4))
    for x, y, s, r in ((-2.0, -1.3, .55, .2), (-2.45, -.35, .45, -.1), (-1.95, -1.32, .0, 0)):
        if s:
            box("woodlight", (x, y, .06 + s / 2), (s * 1.3, s, s), rot=(0, 0, r))
            box("bark", (x, y, .06 + s), (s * 1.36, s * 1.05, .05), rot=(0, 0, r))
            box("dark", (x, y, .06 + s / 2), (.08, s * 1.04, s * 1.02), rot=(0, 0, r))
    ball("glow_amber", (-1.95, -1.3, .8), .1, sub=1)
    cone("dark", (-1.95, -1.3, .93), .11, .03, .08, n=8)


# --- Testing Range -------------------------------------------------------------------------------------------------

@model(4.0)
def testing_range():
    box("stonedark", (0, 0, .1), (8.2, 5.6, .2))
    box("dirt2", (0, -.1, .22), (7.7, 5.0, .08))
    for i, x in enumerate((-3.4, -2.05, -.7, .65, 2.0, 3.35)):
        h = (2.0, 2.05, 1.95, 2.05, 1.5, 2.2)[i]
        box("stone" if i % 2 else "stonelight", (x, 2.35, .2 + h / 2), (1.32, .5, h))
        if i != 4:
            box("rust", (x, 2.35, h + .24), (1.36, .62, .1))
    for y, h in ((1.45, 2.2), (.1, 2.2), (-1.0, 1.4)):  # The side wall behind the target, burnt black.
        box("stone", (3.75, y, .2 + h / 2), (.5, 1.3 if y > 0 else .9, h))
        if h > 2:
            box("rust", (3.75, y, h + .24), (.62, 1.34, .1))
    ball("soot", (3.5, .55, 1.25), (.04, 1.05, .85), sub=1)
    ball("soot", (3.49, .3, 1.75), (.04, .5, .55), sub=1)
    for i, (x, y, s) in enumerate(((3.1, -1.2, .3), (2.7, -.9, .22), (3.0, 1.5, .34), (2.2, 1.95, .3), (2.5, 1.6, .2))):
        box("stone", (x, y, .32), (s * 1.3, s, s), rot=(.3 * i, .4, i))
    # The target: a battered iron plate with a painted ring.
    limb("dark", (2.75, .15, .25), (2.75, .15, 1.9), .07)
    limb("dark", (2.75, .95, .25), (2.75, .95, 1.9), .07)
    box("rust", (2.68, .55, 1.25), (.12, 1.05, 1.15), rot=(.08, -.1, 0))
    ring("side_color", (2.58, .55, 1.27), .36, .06, rot=(0, PI / 2 - .1, 0), n=14)
    ball("soot", (2.59, .5, 1.2), (.05, .2, .17), sub=1)
    # The machine on its stand: an engine with a long barrel.
    def engine():
        for x in (-.7, .7):
            for y in (-.45, .45):
                limb("dark", (x * 1.15, y * 1.2, -.95), (x, y, 0), .09)
        box("dark", (0, 0, 0), (1.7, 1.0, .14))
        limb("steel", (-.75, 0, .52), (.7, 0, .52), .5, n=12)
        for x in (-.6, -.03, .54):
            limb("rust", (x - .07, 0, .52), (x + .07, 0, .52), .56, n=12)
        limb("dark", (.65, 0, .52), (1.7, 0, .52), .2, .17, n=10)
        limb("brass", (1.65, 0, .52), (1.8, 0, .52), .24, n=10)
        limb("flame", (1.78, 0, .52), (2.6, 0, .52), .17, .02, n=7)
        limb("flameyellow", (1.76, -.03, .54), (2.25, -.03, .54), .11, .01, n=6)
        for x in (-.45, -.1):
            limb("rust", (x, .1, .95), (x - .08, .15, 1.8), .09, n=8)
            for i in range(3):
                ball("cloud2", (x - .1 - i * .16, .2, 1.95 + i * .27), .15 + i * .07, sub=1)
    place(engine, (-.75, -.25, 1.2), .2)
    path("soot", [(-1.5, -.45, 1.4), (-2.2, -1.0, .35), (-2.9, -1.55, .3), (-3.0, -1.9, .8)], .05)
    # The bunker with a slit, and somebody in it.
    box("stone", (-3.05, -1.35, .75), (.3, 1.7, 1.1))
    box("stone", (-2.45, -2.35, .55), (1.6, .3, .7))
    box("glow_amber", (-3.0, -1.35, 1.38), (.1, 1.3, .16))
    box("rust", (-2.75, -1.65, 1.75), (1.35, 1.95, .13), rot=(0, .1, 0))
    for y in (-2.4, -.75):
        box("dark", (-2.3, y, 1.0), (.12, .12, 1.45))
    person((-2.55, -1.7, .2), rz=1.9, body="coat2", left=(.2, -.34, 1.05), right=(-.2, -.34, 1.05), k=.8)
    for row in range(2):
        for i in range(4 - row):
            ball("canvas2", (-1.55 + i * .5 + row * .25, -2.3, .38 + row * .22), (.29, .19, .14), sub=1)
    for i in range(5):
        limb("brass", (.9 + (i % 3) * .24, -2.0 - (i // 3) * .28, .26), (.9 + (i % 3) * .24, -2.0 - (i // 3) * .28, .72), .09, n=8)
        cone("rust", (.9 + (i % 3) * .24, -2.0 - (i // 3) * .28, .82), .09, .01, .2, n=8)
    box("woodlight", (2.4, -1.9, .5), (1.0, .7, .5), rot=(0, 0, .25))
    box("dark", (2.4, -1.9, .5), (.12, .74, .53), rot=(0, 0, .25))
    limb("wood", (3.75, -2.35, .1), (3.75, -2.35, 3.0), .06)
    sheet("side_color", (3.75, -2.35, 2.95), (3.75, -2.35, 2.2), (2.75, -2.45, 2.5))


# --- Archive Vault -------------------------------------------------------------------------------------------------

@model(4.4)
def archive_vault():
    ball("grass", (0, 1.3, 0), (3.7, 2.9, 3.3), sub=3)
    ball("grass2", (1.3, 1.6, .3), (2.6, 2.3, 2.5))
    for x, y, z, r in ((-3.0, .1, .5, .5), (3.2, 0, .4, .6), (2.3, 1.0, 2.4, .4), (-1.9, 1.7, 2.6, .5)):
        ball("stonedark", (x, y, z), (r, r, r * .7), sub=1)
    limb("rust", (-1.9, .6, 2.2), (-1.9, .6, 3.5), .13, n=8)  # Air for whoever is shut in.
    path("rust", [(-1.9, .6, 3.45), (-1.9, .45, 3.62), (-1.9, .2, 3.6)], .13, n=8)
    rnd = random.Random(5)
    for i in range(26):
        a, b = rnd.uniform(PI * .95, PI * 1.35), rnd.uniform(.15, 1.1)
        x, y, z = 3.7 * C(b) * C(a), 1.3 + 2.9 * C(b) * SN(a), 3.3 * SN(b)
        cone("grass2", (x, y, z + .08), .09, 0, .34, rot=(0, .3, 0), n=4)
    # The stone front, a wedge of large blocks.
    for i, (w, h) in enumerate(((5.6, .8), (5.1, .8), (4.5, .8), (3.7, .7))):
        box("stone" if i % 2 else "stonelight", (0, -1.25 + i * .04, .1 + i * .78 + h / 2), (w, .9, h), top=.96)
    box("stonedark", (0, -1.2, 3.4), (3.9, 1.1, .24))
    limb("dark", (0, -1.62, 1.65), (0, -1.74, 1.65), 1.42, n=20)
    limb("soot", (0, -1.7, 1.65), (0, -1.76, 1.65), 1.22, n=20)
    # What is inside: shelves of rolled copies and a lamp.
    for z in (.95, 1.5, 2.05):
        w = .95 if z != 1.5 else 1.08
        box("wood", (0, -1.79, z), (w * 1.9, .06, .06))
        for j in range(6):
            x = -w * .82 + j * w * .33
            limb(("paper", "canvas", "paper", "book1", "paper", "book2")[(j + int(z * 2)) % 6], (x, -1.77, z + .15), (x, -1.86, z + .15), .125, n=8)
    ball("glow_amber", (0, -1.85, 2.55), .12, sub=1)
    # The round door, open on its hinge at the right.
    def leaf():
        limb("steel", (0, .12, 0), (0, -.14, 0), 1.3, n=20)
        limb("rust", (0, -.12, 0), (0, -.2, 0), 1.02, n=20)
        limb("steel", (0, -.16, 0), (0, -.26, 0), .86, n=20)
        for i in range(8):
            t = i * PI / 4 + .2
            ball("dark", (1.16 * C(t), -.15, 1.16 * SN(t)), .075, sub=1)
        ring("brass", (0, -.42, 0), .48, .055, rot=(PI / 2, 0, 0), n=14)
        for i in range(3):
            t = i * PI / 3
            limb("brass", (.48 * C(t), -.42, .48 * SN(t)), (-.48 * C(t), -.42, -.48 * SN(t)), .035, n=5)
        limb("brass", (0, -.2, 0), (0, -.46, 0), .1, n=8)
    place(leaf, (2.15, -2.45, 1.65), -.98)
    for z in (.95, 2.35):
        limb("dark", (1.42, -1.75, z), (1.55, -1.95, z), .13)
        box("dark", (1.5, -1.75, z), (.3, .3, .3))
    box("stonedark", (0, -2.6, .1), (3.6, 2.0, .2))
    box("stone", (0, -2.2, .25), (2.6, .9, .16))
    for s in (1, -1):
        box("stonelight", (s * 2.95, -1.85, .75), (.55, .55, 1.5), top=.85)
        ball("glow_amber", (s * 2.95, -1.85, 1.65), .17, sub=1)
        cone("dark", (s * 2.95, -1.85, 1.86), .22, .04, .12, n=6)
    flag(-2.05, -1.8, 2.55, w=.5, h=1.35)
    person((-1.35, -2.95, .2), rz=2.3, body="coat2", left=(.25, -.4, 1.0), right=(-.25, -.4, 1.0))
    box("woodlight", (-1.0, -2.62, 1.12), (.5, .38, .3), rot=(0, 0, .75))
    for i in range(3):
        limb("paper", (-1.15 + i * .13, -2.7 + i * .1, 1.3), (-1.0 + i * .13, -2.5 + i * .06, 1.42), .05, n=6)


# --- The Great Instrument -------------------------------------------------------------------------------------------

@model(12.5)
def great_instrument():
    for i, (r, h) in enumerate(((5.0, .4), (4.3, .4), (3.5, .45))):
        cone(("stonedark", "stone", "stonelight")[i], (0, 0, .2 + i * .4), r, r * .97, h, n=16)
    for i in range(5):
        box("stonelight", (0, -5.2 + i * .36, .1 + i * .24), (2.2, .5, .24 + i * .05))
    for x, y, t in circle(8, 4.6, PI / 8):
        if y > -3.8:
            limb("dark", (x, y, .3), (x, y, 1.15), .1, .07)
            ball("glow_blue", (x, y, 1.28), .13, sub=1)
    # The seat of the machine and two arms.
    cone("dark", (0, 0, 1.75), 1.9, 1.3, 1.0, n=12)
    cone("brass", (0, 0, 2.3), 1.35, 1.35, .14, n=12)
    for a in range(6):
        t = a * PI / 3
        limb("rust", (1.75 * C(t), 1.75 * SN(t), 1.25), (1.1 * C(t), 1.1 * SN(t), 2.35), .13)
    for s in (1, -1):
        path("dark", [(s * 1.2, .25, 2.0), (s * 3.3, .25, 2.9), (s * 4.25, .2, 4.9), (s * 4.3, .1, 7.0)], .42, .26, n=8)
        path("brass", [(s * 1.25, -.12, 2.15), (s * 3.3, -.15, 3.1), (s * 4.15, -.12, 4.95), (s * 4.2, -.1, 6.8)], .1, n=6)
        limb("steel", (s * 4.55, 0, 7.0), (s * 3.55, 0, 7.0), .34, n=12)
        limb("brass", (s * 4.6, 0, 7.0), (s * 4.72, 0, 7.0), .42, n=12)
    mid = Vector((0, 0, 7.0))

    def big_ring(m, r, w, rot, teeth, glow):
        """A flat ring with marks on it, like the scale of an instrument."""
        def one():
            for i in range(36):
                a, b = i * PI / 18, (i + 1) * PI / 18
                for r0, r1, z in ((r - w, r, w * .35),):
                    q = lambda t, rr, zz: (rr * C(t), rr * SN(t), zz)
                    sheet(m, q(a, r0, z), q(a, r1, z), q(b, r1, z), q(b, r0, z))
                    sheet(m, q(a, r0, -z), q(a, r1, -z), q(b, r1, -z), q(b, r0, -z))
                    sheet(m, q(a, r1, -z), q(a, r1, z), q(b, r1, z), q(b, r1, -z))
                    sheet(m, q(a, r0, -z), q(a, r0, z), q(b, r0, z), q(b, r0, -z))
            for i in range(teeth):
                t = i * 2 * PI / teeth
                box("dark" if i % 3 else glow, ((r - w / 2) * C(t), (r - w / 2) * SN(t), 0), (w * .75, .1 if i % 3 else .16, w * .9), rot=(0, 0, t))
        before = set(bpy.data.objects)
        one()
        bpy.context.view_layer.update()
        mm = Matrix.Translation(mid) @ rot
        for o in [o for o in bpy.data.objects if o not in before]:
            o.data.transform(mm @ o.matrix_world)
            o.matrix_world = Matrix.Identity(4)

    R = Matrix.Rotation
    big_ring("steel", 3.95, .5, R(PI / 2, 4, "X"), 36, "glow_blue")
    big_ring("side_color", 3.2, .42, R(.28, 4, "Y") @ R(PI / 2 - .75, 4, "X"), 30, "glow_amber")
    big_ring("brass", 2.5, .38, R(-.7, 4, "Y") @ R(.45, 4, "X"), 24, "glow_blue")
    for s in (1, -1):
        limb("dark", (s * 3.5, 0, 7.0), (s * 3.1, 0, 7.0 - s * .9), .1)
    # The lens: a dark eye with a pale edge, looking at the sky toward the viewer.
    look = Vector((-.35, -1, .55)).normalized()
    limb("dark", mid - look * .75, mid + look * .35, .8, 1.2, n=16)
    limb("brass", mid + look * .3, mid + look * .5, 1.32, n=18)
    limb("lens", mid + look * .42, mid + look * .56, 1.1, n=18)
    limb("glow_blue", mid + look * .5, mid + look * .575, .42, n=14)
    limb("lens", mid + look * .5, mid + look * .6, .3, n=12)
    for i in range(3):
        t = i * 2 * PI / 3 + PI / 2
        limb("steel", mid - look * .5, mid + Vector((2.2 * C(t), .1, 2.2 * SN(t))), .06)
    limb("dark", (0, .1, 2.3), mid - Vector((0, -.2, .8)), .28, .2, n=8)
    # Cables and the hut of the crew.
    for s in (1, -1):
        path("soot", [(s * 1.4, -.9, 1.7), (s * 2.6, -1.8, 1.3), (s * 3.6, -2.5, .85), (s * 4.6, -2.9, .1)], .11, n=6)
    box("rust", (2.75, -1.5, 1.75), (1.0, .8, 1.2), rot=(0, 0, .5))
    for i in range(3):
        ball(("glow_amber", "glow_green", "glow_blue")[i], (2.33 + i * .22, -2.0 + i * .12, 2.0), .07, sub=1)
    box("dark", (2.4, -1.98, 1.65), (.7, .06, .3), rot=(0, 0, .5))
    person((1.75, -2.35, 1.22), rz=2.5, body="coat", left=(.2, -.36, 1.1), right=(-.2, -.36, 1.25))
    person((-1.7, -3.1, .82), rz=-.3 + PI, body="coat2", robe=True, left=(.35, -.1, .9), right=(-.3, -.25, 1.75))
    person((-2.5, -2.5, 1.22), rz=PI - .6, body="coat", robe=True)


# --- A Breakthrough: the pole is hit, the building stands, and somebody writes it down -------------------------------

def ground(w, d, base=.45, seed=3, m="grass", rough=.07):
    rnd = random.Random(seed)
    nx, ny = 22, 16
    V, F = [], []
    for j in range(ny + 1):
        for i in range(nx + 1):
            edge = i in (0, nx) or j in (0, ny)
            V.append((w * (i / nx - .5) + rnd.uniform(-.13, .13), d * (j / ny - .5) + rnd.uniform(-.13, .13), base + rnd.uniform(-rough, rough) - (.08 if edge else 0)))
    for j in range(ny):
        for i in range(nx):
            a = j * (nx + 1) + i
            F.append((a, a + 1, a + nx + 2, a + nx + 1))
    rim = [i for i in range(nx + 1)] + [j * (nx + 1) + nx for j in range(1, ny + 1)] + [ny * (nx + 1) + i for i in range(nx - 1, -1, -1)] + [j * (nx + 1) for j in range(ny - 1, 0, -1)]
    k = len(V)
    V += [(V[r][0] * .985, V[r][1] * .985, 0) for r in rim]
    skirt = [(rim[(n + 1) % len(rim)], rim[n], k + n, k + (n + 1) % len(rim)) for n in range(len(rim))]
    for name, faces in ((m, F), ("dirt", skirt)):
        me = bpy.data.meshes.new("ground")
        me.from_pydata(V, [], faces)
        o = bpy.data.objects.new("ground", me)
        bpy.context.scene.collection.objects.link(o)
        me.materials.append(mat(name))


@scene
def scene_breakthrough():
    G = .45
    ground(14, 10, G)
    rnd = random.Random(8)
    for x, y, a, b in ((-1.2, -2.2, 2.6, 1.5), (3.2, .2, 2.2, 1.6), (-4.6, 1.2, 1.8, 1.3)):
        ball("dirt", (x, y, G - .02), (a, b, .1))
    for x, y, a, b in ((-3.9, -3.2, 1.0, .5), (1.4, -3.7, .8, .4), (5.4, -2.6, .8, .45)):
        ball("water", (x, y, G), (a, b, .085))
    # The workshop at the back, whole, with the pole beside it.
    def shop():
        box("stonedark", (0, 0, .15), (4.6, 3.2, .3))
        box("plaster", (0, 0, 1.35), (4.2, 2.8, 2.2))
        for x in (-2.1, -.7, .7, 2.1):
            box("bark", (x, -1.42, 1.35), (.17, .12, 2.2))
        box("bark", (0, -1.42, 2.4), (4.4, .14, .17))
        gable("slate", 0, 0, 2.4, 4.8, 3.6, 1.35, wall="plaster")
        door(-1.46, .95, 1.75, z=.3, inside="glow_amber")
        win(-1.4, -1.45, 1.5, .6, .6)
        win(1.4, -1.45, 1.5, .6, .6)
        box("stone", (1.5, .6, 3.6), (.55, .55, 1.4))
        flag(-2.1, -1.86, 2.35, w=.5, h=1.1)
    place(shop, (3.3, 2.3, G - .1), -.1)
    top = (-1.5, 1.7, 7.3)
    limb("dark", (-1.5, 1.7, G), (-1.5, 1.7, 5.4), .13, .09, n=8)
    limb("steel", (-1.5, 1.7, 5.4), top, .07, .03, n=6)
    for z, r in ((5.0, .3), (5.35, .24), (5.7, .18)):
        ring("brass", (-1.5, 1.7, z), r, .05, n=12)
    for a in (.4, 2.5, 4.6):
        limb("soot", (-1.5, 1.7, 4.6), (-1.5 + 1.7 * C(a), 1.7 + 1.3 * SN(a), G), .025, n=4)
    for z in (1.6, 3.0, 4.2):
        ball("glow_blue", (-1.5, 1.7, z), (.17, .17, .09), sub=1)
    # The bolt, with two side branches.
    bolt = [(-3.1, 2.5, 10.1), (-2.2, 2.3, 9.5), (-2.7, 2.2, 9.0), (-1.75, 1.95, 8.4), (-2.05, 1.85, 7.9), top]
    path("glow_blue", bolt, .13, .07, n=5)
    path("ice", [(p[0] - .02, p[1] - .1, p[2]) for p in bolt], .07, .04, n=5)
    path("glow_blue", [bolt[2], (-3.5, 2.2, 8.4), (-3.4, 2.1, 7.9), (-4.0, 2.0, 7.4)], .06, .015, n=4)
    path("glow_blue", [bolt[3], (-1.0, 1.9, 8.0), (-.8, 1.8, 7.5)], .05, .012, n=4)
    for x, y, z, r in ((-3.4, 2.7, 10.5, 1.2), (-4.9, 2.9, 10.3, .95), (-2.0, 2.8, 10.6, 1.25), (-.6, 2.9, 10.4, 1.05), (.7, 3.0, 10.35, .8), (-3.0, 3.3, 11.0, 1.0), (-1.2, 3.3, 11.1, .95)):
        ball("cloud1" if z < 10.7 else "cloud2", (x, y, z), (r * 1.25, r * .9, r * .62), sub=2)
    # Sparks and glass where the current went into the earth.
    for i in range(11):
        t = i * 2 * PI / 11 + .2
        r = .75 + .25 * (i % 3)
        limb("glow_blue" if i % 2 else "soot", (-1.5 + .2 * C(t), 1.7 + .2 * SN(t), G + .1), (-1.5 + r * C(t), 1.7 + r * SN(t), G + .1), .07, .01, n=4)
    # The one person who isn't hiding: at a table, in the rain, writing.
    def desk():
        bench(0, 0, 0, 1.7, .8, .82)
        papers(-.25, 0, .88, 5, seed=3, r=.3)
        for i in range(3):
            box(("book1", "book2", "book4")[i], (.6, .12, .92 + i * .1), (.36 - i * .03, .28, .09), rot=(0, 0, .15 * i))
        box("stone", (-.6, .15, .92), (.16, .13, .1))
    place(desk, (-1.6, -2.1, G), .22)
    person((-1.75, -1.15, G), rz=.1, body="coat", hood="side_color", left=(.45, .1, 1.95), right=(-.15, -.55, 1.05))
    limb("dark", (-1.86, -1.62, G + .93), (-1.75, -1.55, G + 1.2), .018, n=4)
    for x, y, z, r in ((-3.0, -1.7, 1.7, .8), (-3.6, -1.5, 2.1, -.4), (-2.7, -2.7, .56, .3), (-.2, -3.0, .56, 1.0)):
        box("paper", (x, y, z), (.24, .32, .012), rot=(r if z > 1 else 0, r * .6 if z > 1 else 0, r))
    # Everybody else, under a hatch and behind barrels.
    def hatch():
        box("stone", (0, 0, .15), (1.9, 1.5, .3))
        box("black", (0, -.05, .31), (1.5, 1.15, .04))
        for s in (1, -1):
            box("woodlight", (s * .98, .0, .72), (.1, 1.2, .95), rot=(0, s * .5, 0))
            box("bark", (s * 1.0, -.0, .74), (.12, .14, .97), rot=(0, s * .5, 0))
    place(hatch, (3.0, -1.7, G), .12)
    def peek(x, y, body, rz):
        def one():
            box(body, (0, .02, .3), (.46, .3, .3), top=.8)
            ball("skin", (0, -.02, .62), (.16, .16, .18))
            ball("hair", (0, .05, .68), (.175, .17, .17), sub=1)
            ball("skin", (.3, -.18, .35), .075, sub=1, mir=True)
        place(one, (x, y, G + .1), rz)
    peek(2.65, -1.75, "coat2", -.9)
    peek(3.35, -1.65, "canvas2", -1.0)
    for x, y in ((5.2, -.3), (5.75, .15), (5.75, -.75)):
        cone("wood", (x, y, G + .42), .3, .3, .85, n=10)
        for z in (.2, .65):
            ring("rust", (x, y, G + z), .305, .025, n=10)
    # Rain and wind.
    for i in range(46):
        x, y, z = rnd.uniform(-6.4, 6.2), rnd.uniform(-3.6, 4.4), rnd.uniform(1.5, 7.6)
        limb("ice", (x, y, z), (x + .13, y, z - .55), .011, n=3)
    def tree(k):
        limb("bark", (0, 0, 0), (.1, 0, 1.2), .16, .1)
        for z, r in ((1.2, .95), (1.85, .75), (2.45, .5)):
            cone("leafdark", (.12 + z * .06, 0, z), r, .08, 1.0, rot=(0, .13, 0), n=8)
    for x, y, k in ((-5.7, 3.4, 1.25), (-4.2, 4.1, 1.0), (-6.1, 1.6, .85), (6.2, 4.1, 1.1)):
        place(lambda: tree(k), (x, y, G - .05), rnd.uniform(0, .5), k)
    for x, y, r in ((-5.6, -1.0, .4), (-5.1, -.7, .25), (.6, -4.2, .3), (5.9, -3.8, .35), (.6, 4.2, .5)):
        ball("stonedark", (x, y, G + .05), (r * 1.2, r, r * .7), sub=1)
    for i in range(30):
        x, y = rnd.uniform(-6.6, 6.6), rnd.uniform(-4.6, 4.6)
        cone("grass2", (x, y, G + .08), .07, .0, .28, rot=(0, .5, 0), n=4)


run(__file__)
