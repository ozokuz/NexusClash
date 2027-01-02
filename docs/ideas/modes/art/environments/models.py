"""Dioramas of the ten worlds, and single props. See ../kit.py for how to render."""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from scenery import *


def dist(x, y, a, b):
    return math.hypot(x - a, y - b)


# --- Animals and special things, used in the dioramas and as single props -------------------------------------------

def boar(m="boar", k=1.0):
    ball(m, (0, .05, .62), (.36, .62, .36))
    ball(m, (0, -.32, .72), (.37, .42, .4))
    ball("dirt", (0, .1, .5), (.32, .52, .3))
    limb(m, (0, -.55, .68), (0, -1.05, .5), .27, .12, n=8)
    cone("pink", (0, -1.08, .49), .12, .11, .06, rot=(PI / 2 + .3, 0, 0), n=8)
    for s in (1, -1):
        path("bone", [(.12 * s, -.95, .47), (.22 * s, -1.06, .52), (.21 * s, -1.08, .68)], .035, .01, n=5)
        ball("black", (.15 * s, -.76, .69), .03, sub=1)
        cone(m, (.2 * s, -.52, 1.0), .1, .01, .24, rot=(.4, .4 * s, 0), n=4)
        for y in (-.35, .42):
            limb(m, (.2 * s, y, .45), (.21 * s, y - .02, .1), .11, .055)
            cone("black", (.21 * s, y - .03, .05), .06, .055, .1, n=6)
    for i in range(8):
        y = -.55 + i * .14
        cone("black", (0, y, 1.1 - abs(i - 2.5) * .035), .07, 0, .27, rot=(-.45, 0, 0), n=4)
    path("dirtdark", [(0, .64, .68), (0, .78, .6), (.03, .82, .42)], .03, .015, n=4)


def woolback():
    ball("wool", (0, .15, 1.15), (.72, 1.15, .72))
    ball("wool", (0, -.55, 1.45), (.68, .7, .72))
    for i in range(16):
        a = i / 16 * 2 * PI
        limb("wool", (C(a) * .55, .1 + SN(a) * .95, 1.0), (C(a) * .72, .1 + SN(a) * 1.1, .38 + .06 * (i % 3)), .24, .05, n=5)
    ball("snow", (0, .25, 1.72), (.45, .75, .2), sub=1)
    ball("snow", (.05, -.5, 2.07), (.36, .4, .14), sub=1)
    ball("hidedark", (0, -1.2, 1.2), (.3, .38, .38))
    limb("hidedark", (0, -1.3, 1.1), (0, -1.55, .8), .24, .16, n=7)
    limb("wool", (0, -1.15, .95), (0, -1.2, .45), .22, .03, n=5)
    for s in (1, -1):
        path("horn", [(.2 * s, -1.2, 1.45), (.62 * s, -1.2, 1.42), (.82 * s, -1.4, 1.62), (.76 * s, -1.55, 1.92)], .12, .02, n=7)
        ball("black", (.2 * s, -1.47, 1.18), .035, sub=1)
        for y in (-.6, .8):
            limb("hidedark", (.36 * s, y, .7), (.38 * s, y, .12), .17, .12)
            cone("black", (.38 * s, y - .02, .07), .15, .13, .14, n=7)


def tin_crab(m="rust"):
    ball(m, (0, 0, .5), (.62, .48, .3), sub=1)
    box("hull", (0, .05, .74), (.7, .5, .1), rot=(.1, .06, 0), top=.8)
    cone("hulldark", (.16, .1, .87), .14, .14, .18, n=8)
    ring("dark", (-.18, .05, .82), .14, .035, n=10)
    for s in (1, -1):
        for i in range(3):
            y = -.15 + i * .24
            path("hulldark", [(.45 * s, y, .5), (.85 * s, y + (i - 1) * .15, .72), (1.05 * s, y + (i - 1) * .28, 0)], .055, .025, n=5)
        path(m, [(.4 * s, -.3, .5), (.75 * s, -.55, .62), (.6 * s, -.92, .5)], .08, .07)
        box("hull", (.6 * s, -1.05, .56), (.1, .4, .12), rot=(.25, 0, .3 * s), top=.6)
        box("hull", (.52 * s, -1.05, .4), (.1, .36, .08), rot=(-.2, 0, .25 * s), top=.6)
        limb("dark", (.13 * s, -.42, .6), (.16 * s, -.465, .85), .02, n=4)
        ball("glow_amber", (.16 * s, -.475, .88), .055, sub=1)


def lamp_stalker():
    ball("cave2", (0, .2, .72), (.3, .72, .28))
    ball("cave2", (0, -.42, .84), (.28, .34, .3))
    limb("cave2", (0, -.55, .9), (0, -.85, .92), .2, .17)
    ball("cave2", (0, -.98, .9), (.27, .34, .2))
    box("fleshdark", (0, -1.12, .77), (.3, .3, .05), rot=(-.25, 0, 0))
    ball("cave2", (0, -1.08, .69), (.22, .26, .07), rot=(-.3, 0, 0), sub=1)
    for i in range(5):
        cone("bone", (-.18 + i * .09, -1.26 + abs(i - 2) * .035, .79), .025, 0, .13, rot=(PI, 0, 0), n=4)
    for s in (1, -1):
        ball("bone", (.17 * s, -1.17, 1.0), .04, sub=1)
        path("cave2", [(.2 * s, -.42, .78), (.42 * s, -.35, .5), (.38 * s, -.62, .05)], .12, .05)
        path("cave2", [(.18 * s, .65, .78), (.44 * s, .5, .58), (.36 * s, .75, .3), (.36 * s, .55, .04)], .14, .05)
        for y in (-.68, .5):
            for j in (-1, 0, 1):
                limb("bone", (.37 * s + j * .05, y, .05), (.37 * s + j * .07, y - .16, .01), .025, .005, n=4)
    path("cave2", [(0, .85, .8), (0, 1.25, .95), (.1, 1.6, .75)], .1, .015)
    for i in range(6):
        cone("cavemoss", (0, -.45 + i * .24, 1.06 - abs(i - 1.5) * .04), .06, 0, .26, rot=(-.5, 0, 0), n=4)
    path("cave2", [(0, -.95, 1.08), (0, -1.05, 1.5), (0, -1.45, 1.62), (0, -1.62, 1.38)], .035, .02, n=5)
    ball("glow_amber", (0, -1.63, 1.27), .12)


def marsh_heron():
    ball("cloudgrey", (0, .1, 1.45), (.3, .55, .3), rot=(-.3, 0, 0))
    for s in (1, -1):
        ball("slate", (.25 * s, .22, 1.45), (.1, .62, .25), rot=(-.4, 0, 0), sub=1)
        for i in range(3):
            limb("slate", (.2 * s, .5, 1.35 - i * .06), (.14 * s, 1.0 - i * .1, 1.08 - i * .1), .07, .01, n=4)
        limb("horn", (.13 * s, .1, 1.2), (.15 * s, .22, .62), .04, .03, n=5)
        limb("horn", (.15 * s, .22, .62), (.15 * s, .05, .03), .03, .025, n=5)
        for j in (-1, 0, 1):
            limb("horn", (.15 * s, .05, .03), (.15 * s + j * .14, -.2, .015), .018, .008, n=4)
    path("cloudgrey", [(0, -.3, 1.6), (0, -.62, 1.85), (0, -.42, 2.2), (0, -.55, 2.5)], .13, .07, n=7)
    ball("cloudgrey", (0, -.6, 2.55), (.1, .17, .1), sub=1)
    ball("black", (0, -.52, 2.63), (.06, .18, .04), sub=1)
    limb("black", (0, -.45, 2.62), (0, .0, 2.5), .035, .005, n=4)
    limb("horn", (0, -.72, 2.54), (0, -1.35, 2.4), .055, .006, n=5)
    eyes("glow_amber", .085, -.67, 2.58, .025)
    path("fleshdark", [(-.34, -1.18, 2.12), (-.17, -1.2, 2.34), (0, -1.2, 2.41), (.18, -1.2, 2.36), (.3, -1.2, 2.16), (.26, -1.2, 2.0)], .055, .015, n=5)


def petrified_log(l=3.4, r=.42):
    for i in range(3):
        x0, x1 = -l / 2 + i * l / 3 + .04, -l / 2 + (i + 1) * l / 3 - .04
        dy = (0, .1, -.06)[i]
        limb("petrified", (x0, dy, r * .8), (x1, dy + .05, r * .8), r, r * .97, n=9)
        for x in (x0, x1):
            limb("petricut", (x - .012, dy, r * .8), (x + .012, dy, r * .8), r * .84, n=9)
            limb("petrified", (x - .02, dy, r * .8), (x + .02, dy, r * .8), r * .5, n=9)
            limb("crystalglow", (x - .028, dy, r * .8), (x + .028, dy, r * .8), r * .27, n=6)
    limb("petrified", (.4, 0, r * 1.4), (.75, -.1, r * 2.6), .13, .1, n=7)
    limb("petricut", (.745, -.1, r * 2.58), (.752, -.1, r * 2.61), .08, n=7)


def keel(r=2.0, h=3.4, m="stone", m2="stonedark", glow="crystalglow"):
    """The rock that hangs under a floating island, with its Crystal."""
    for i in range(4):
        t = i / 4
        cone(m2 if i % 2 else m, (R.uniform(-.06, .06) * r, 0, -h * (.1 + t * .66)), r * (.74 - t * .66), r * (.99 - t * .7), h * .2, rot=(0, 0, i * .7), n=9)
    for i in range(7):
        a = i * .9
        q = r * (.55 - .2 * (i % 2))
        cone(m2 if i % 3 else m, (C(a) * q, SN(a) * q, -h * (.2 + .1 * (i % 3))), .04, r * .27, h * .34, rot=(SN(a) * .25, -C(a) * .25, 0), n=6)
    if glow:
        for i in range(6):
            a = i * 1.05
            q = r * .42 * (i > 0)
            shard(glow, (C(a) * q, SN(a) * q * 1.0, -h * (.5 if i else .72)), r * .15, h * (.44 if i else .5), rot=(PI + SN(a) * .5, -C(a) * .5, 0), n=6)


def wreck():
    """The front of a crashed ship, nose down in the ground."""
    for i in range(5):
        x = -1.9 + i * .95
        r = (.75, 1.05, 1.25, 1.3, 1.22)[i]
        z = .35 + i * .2
        r2 = (1.05, 1.25, 1.3, 1.22, 1.2)[i]
        if i < 3:
            limb("hull" if i % 2 else "hulldark", (x, 0, z), (x + .95, 0, z + .2), r, r2, n=10)
        ring("rustdark", (x + .95, 0, z + .2), r2 * .98, .09, rot=(0, PI / 2 - .2, 0), n=14)
    limb("hulldark", (-2.75, 0, .15), (-1.9, 0, .35), .15, .75, n=10)
    for a in (.35, 1.0, 1.7, 2.4, 2.9):
        limb("rust", (.9, C(a) * 1.22, 1.0 + SN(a) * 1.22), (2.75, C(a) * 1.15, 1.3 + SN(a) * 1.15), .07, n=5)
    box("dark", (1.0, 0, .95), (.1, 1.9, 1.9), rot=(0, -.2, PI / 4 * 0))
    box("rust", (.2, -1.24, 1.0), (.9, .1, .7), rot=(.1, 0, .05))
    box("hull", (-.6, -1.12, 1.35), (.8, .08, .5), rot=(-.35, 0, 0))
    for x in (-1.35, -.85, -.35):
        cone("glow_blue" if x < -1 else "black", (x, -1.12 - (x + 1.35) * .1, 1.0 + (x + 1.35) * .1), .14, .14, .1, rot=(PI / 2, 0, 0), n=8)
        ring("steel", (x, -1.15 - (x + 1.35) * .1, 1.0 + (x + 1.35) * .1), .16, .035, (PI / 2, 0, 0), 10)
    sheet("hulldark", (-.2, .2, 2.0), (1.0, .3, 2.25), (1.2, .5, 3.7), (.5, .4, 3.6))
    path("dark", [(2.0, -1.0, 1.6), (2.4, -1.35, .9), (2.2, -1.5, .15), (2.7, -1.7, .08)], .05, n=5)
    path("rust", [(1.9, -.8, 1.9), (2.6, -1.0, 1.2), (2.9, -1.1, .5)], .035, n=4)


def weather_mast():
    cone("stonedark", (0, 0, .12), .95, .8, .24, n=8)
    box("stone", (0, 0, .75), (.9, .9, 1.05), top=.85)
    box("dirtdark", (0, -.43, .62), (.4, .1, .75))
    box("wood", (0, -.45, 1.04), (.52, .1, .08))
    for a in range(3):
        t = a * 2.094 + .5
        limb("wood", (C(t) * .42, SN(t) * .42, 1.1), (C(t) * .1, SN(t) * .1, 4.0), .07, .05)
    for z in (1.9, 2.7):
        ring("dark", (0, 0, z), .32 - (z - 1.9) * .1, .03, n=6)
    limb("steel", (0, 0, 3.7), (0, 0, 5.0), .045, .03)
    for a in range(3):
        t = a * 2.094
        limb("steel", (0, 0, 4.55), (C(t) * .6, SN(t) * .6, 4.55), .022, n=4)
        ball("gold", (C(t) * .62, SN(t) * .62, 4.55), (.15, .15, .12), sub=1)
    limb("dark", (-.6, 0, 5.0), (.6, 0, 5.0), .03, n=4)
    cone("dark", (.66, 0, 5.0), .1, 0, .22, rot=(0, PI / 2, 0), n=4)
    sheet("side_color", (-.6, 0, 4.98), (-.15, 0, 4.98), (-.2, 0, 5.35), (-.75, 0, 5.4))
    for z, m in ((2.35, "glow_red"), (2.95, "glow_amber"), (3.5, "dark")):
        ball(m, (0, -.3 + (z - 2.3) * .1, z), .15)
        ring("dark", (0, -.3 + (z - 2.3) * .1, z), .17, .03, (PI / 2, 0, 0), 10)
    box("side_color", (0, -.46, 1.36), (.6, .05, .32))
    put(lambda: barrel(r=.22, h=.5), .85, -.55, z=.05)
    limb("glass", (.85, -.55, .5), (.85, -.55, .95), .1, n=8)


def skyfall():
    """Wreckage a moment before it lands, over the marked ring."""
    cone("rustdark", (0, 0, .05), 2.0, 1.8, .1, n=16)
    cone("dirtdark", (0, 0, .11), 1.35, 1.3, .03, n=16)
    ring("glow_red", (0, 0, .13), 1.5, .045, n=26)
    for i in range(8):
        x, y, t = C(i * PI / 4) * 1.72, SN(i * PI / 4) * 1.72, i
        ball("dirtdark", (x, y, .15), (.16, .14, .12), rot=(t, 0, t), sub=1)
    d = Vector((.42, .1, 1)).normalized()
    c = Vector((.1, 0, 1.55))
    box("hull", c, (1.1, .8, .55), rot=(.5, .6, .3), top=.7)
    box("rust", c + Vector((-.25, -.2, -.1)), (.75, .6, .5), rot=(-.3, .5, 1.0), top=.8)
    ring("steel", c + Vector((.1, -.35, .05)), .32, .08, (1.2, .3, 0), 10)
    limb("dark", c + Vector((.2, -.1, .2)), c + Vector((.8, -.4, .5)), .07, .05)
    limb("dark", c + Vector((-.3, 0, -.1)), c + Vector((-.75, -.3, .25)), .06, .03)
    for i, (dx, dy, l, r, m) in enumerate(((0, 0, 3.4, .55, "flame"), (.25, -.1, 2.5, .33, "flameyellow"), (-.3, .1, 2.4, .3, "flame"), (-.1, -.3, 1.7, .22, "flameyellow"))):
        a = c + Vector((dx, dy, .1))
        limb(m, a, a + d * l, r, .02, n=7)
    for i in range(4):
        ball("smoke", c + d * (2.4 + i * .5) + Vector((.15 * (-1) ** i, .3, 0)), .3 + i * .1, sub=1)


# --- 1. Forest World --------------------------------------------------------------------------------------------------

@scene
def forest_world():
    mood("d8dcc4", 3.7, "9fb8d0", 2.8, "7f97a4", .85)
    def h(x, y):
        river = abs(x + 4.6 - .9 * math.sin(y * .55) - .12 * y)
        return 1.0 + .35 * smooth(1, 4.5, y) + .18 * nz(x, y, .35) - .75 * (1 - smooth(.55, 1.5, river))
    road = lambda x, y: abs(y + 1.5 - .5 * math.sin(x * .7)) < .5 or (abs(x - .3) < .45 and -1.4 < y < .6)
    def paint(x, y, z, s):
        if z < .78 or s > .25: return "mud"
        if road(x, y): return "dirt"
        n = nz(x, y, .8, 2)
        return "grassdark" if n > .12 or y > 2.6 else "grass2" if n < -.22 else "grass"
    terrain(h, paint, level=.62, liquid="water", side="stonedark", soil="dirtdark")
    # The wall of trees, with the clearing cut into it.
    spots = [(-6.1, 3.9, 5.2), (-4.7, 4.3, 5.8), (-3.2, 3.9, 5.0), (-1.7, 4.4, 6.0), (-.2, 4.0, 5.2), (1.3, 4.4, 5.9), (2.9, 4.1, 5.0),
             (4.4, 4.3, 5.4), (6.0, 3.9, 4.8), (-6.2, 2.0, 4.6), (-3.0, 2.5, 4.4), (5.9, 2.2, 4.6), (6.2, .5, 4.0), (-2.2, 3.2, 4.2), (3.9, 2.9, 4.4)]
    for i, (x, y, t) in enumerate(spots):
        put(lambda: pine(t) if i % 3 else oak(t * .84), x, y, rot=i)
    put(lambda: oak(4.3, "autumn", "grassdark", "grass2"), -2.3, 1.3, rot=1)
    for x, y in ((2.4, 1.7), (3.4, .9), (4.4, 1.6), (4.9, .3), (3.0, -.2), (5.6, -.8), (1.8, 2.7)):
        put(lambda: stump(R.uniform(.2, .3)), x, y, rot=x)
    put(lambda: hut(2.7, 2.1, 1.5), -.1, 1.55, rot=.12)
    put(lambda: cart("logs"), 3.0, -1.55, rot=.12)
    put(lambda: worker("wood", "axe", None, skin="skindark"), 4.0, .2, rot=-.9)
    put(lambda: worker("grass2", None, "thatch"), 1.1, -1.05, rot=.3)
    # A felled tree across the stumps.
    put(lambda: pine(3.6), 6.0, 1.2, rot=0, dz=.25, tilt=(0, -1.52))
    # Bridge
    for i in range(8):
        put(lambda: box("wood" if i % 2 else "woodlight", (0, 0, 0), (.3, 1.0, .09)), -5.55 + i * .33, -1.55, z=1.08 + .1 * math.sin(i / 7 * PI))
    for y in (-2.05, -1.05):
        for x in (-5.6, -3.2):
            limb("bark", (x, y, .6), (x, y, 1.65), .07)
        limb("bark", (-5.6, y, 1.6), (-3.2, y, 1.6), .045)
    # Boars rooting in the front
    put(boar, -1.6, -3.4, rot=-.9, k=.85)
    put(boar, -.3, -3.9, rot=-.6, k=.45)
    put(boar, -.6, -3.1, rot=-1.2, k=.42)
    for x, y in ((2.2, -3.4), (3.3, -4.0), (5.2, -3.2), (4.5, -2.7)):  # Berry bushes
        put(lambda: [ball("leafdark", (0, 0, .28), (.45, .4, .35), sub=1)] + [ball("red", (C(a * 1.1) * .36, SN(a * 1.1) * .32, .3 + .12 * (a % 3)), .055, sub=1) for a in range(8)], x, y, rot=x)
    scatter(lambda x, y: tuft("grass2", x, y, .32), 80, lambda x, y: G(x, y) > .85 and not road(x, y))
    scatter(lambda x, y: rock("stone", x, y, R.uniform(.12, .3)), 16, lambda x, y: not road(x, y) and y < 3, seed=8)
    # The Storm comes in over the trees.
    cloud("clouddark", 3.9, 3.8, 7.5, 1.25, 9, 2)
    cloud("cloudgrey", 1.2, 4.2, 7.7, .95, 6, 5)
    bolt(5.0, 2.6, G(5.2, 3.2) + 3.6, 6.9, r=.09)
    lamp((5.2, 2.4, 6.0), "9cc4f0", 260)
    lamp((.1, -.2, 2.3), "ffa040", 60)
    for i in range(46):
        x, y, z = R.uniform(2.0, 6.4), R.uniform(2.2, 4.4), R.uniform(3.4, 6.6)
        limb("rainline", (x, y, z), (x - .16, y, z - .75), .013, n=3)


# --- 2. Mineral Planet ------------------------------------------------------------------------------------------------

@scene
def mineral_planet():
    mood("fff3df", 5.2, "8a7fd0", 1.6, "3b3f63", .42, (-7, -3.5, 6))
    craters = ((-4.3, -2.6, 1.5), (3.6, -3.4, 1.0), (5.3, .6, .8), (-.6, -3.9, .6))
    def h(x, y):
        z = 1.0 + .16 * nz(x, y, .5) + 1.3 * smooth(2.4, 3.6, y + .5 * nz(x, y, .5, 4) - .1 * x)
        for a, b, r in craters:
            q = dist(x, y, a, b) / r
            z += .28 * math.exp(-((q - 1) * 3.2) ** 2) - .45 * (1 - smooth(.3, 1.0, q))
        return z
    salt = lambda x, y: dist(x * .7, y, -.2 * .7, -3.3) < 0 or (dist(x * .6, y, 3.0, -1.6) < 1.2)
    def paint(x, y, z, s):
        if s > .3: return "regodark"
        n = nz(x, y, .7, 3)
        return "regolith2" if n > .1 else "regodark" if n < -.3 else "regolith"
    terrain(h, paint, side="cave2", soil="regodark", rough=.06)
    # Habitat: dome, airlock, tank and pipes
    def dome():
        cone("grey", (0, 0, .15), 1.9, 1.8, .3, n=12)
        ball("glass", (0, 0, .3), (1.65, 1.65, 1.5), sub=2)
        for i in range(6):
            a = i * PI / 3
            path("steel", [(C(a) * 1.68, SN(a) * 1.68, .3), (C(a) * 1.42, SN(a) * 1.42, 1.15), (C(a) * .8, SN(a) * .8, 1.65), (0, 0, 1.82)], .05, n=5)
        cone("side_color", (0, 0, 1.85), .32, .2, .16, n=8)
        limb("steel", (0, 0, 1.9), (0, 0, 2.9), .03, n=4)
        ball("glow_red", (0, 0, 2.95), .07, sub=1)
        box("grey", (0, -1.95, .65), (1.0, 1.0, 1.1))
        box("dark", (0, -2.46, .6), (.6, .06, .9))
        box("side_color", (0, -2.45, 1.22), (1.02, .08, .16))
        box("glow_amber", (.4, -2.47, .75), (.1, .05, .1))
        for x, y in ((-.5, .3), (.3, .5), (.5, -.3), (-.2, -.5)):
            ball("leaf", (x, y, .55), (.3, .28, .3), sub=1)
        box("glow_amber", (0, 0, .4), (.4, .4, .3))
    put(dome, -1.2, 1.0, rot=.15)
    def tank():
        for x in (-.75, .75):
            box("dark", (x, 0, .3), (.12, .8, .6))
        limb("salt", (-1.1, 0, .85), (1.1, 0, .85), .5, n=10)
        ball("salt", (1.1, 0, .85), (.25, .48, .48), sub=2, mir=True)
        limb("side_color", (-.15, 0, .85), (.15, 0, .85), .52, n=10)
    put(tank, 2.0, 1.4, rot=.1)
    path("steel", [(.6, .9, 1.45), (1.2, .9, 1.3), (1.4, 1.2, 1.75)], .07)
    # Gas vent with a pump over it
    put(lambda: vent("regolith2", 1.0, "steam", "sulphur"), 4.6, 2.0)
    for a in range(3):
        t = a * 2.09 + .3
        limb("steel", (4.6 + C(t) * 1.0, 2.0 + SN(t) * .9, 1.1), (4.6, 2.0, 3.0), .06)
    path("steel", [(4.6, 2.0, 1.9), (3.6, 1.7, 1.8), (3.1, 1.5, 1.95)], .08)
    # Petrified trunks, standing and fallen
    put(lambda: petrified_log(3.6, .42), .7, -2.0, rot=.35)
    put(lambda: petrified_log(2.0, .34), 2.3, -2.7, rot=-.5)
    for x, y, t in ((-5.3, 1.0, 2.2), (-6.0, 2.3, 3.0), (-4.4, 2.3, 1.3)):
        put(lambda: [path("petrified", [(0, 0, -.2), (.06, 0, t * .5), (0, .05, t)], .34, .24, n=8), limb("petricut", (0, .05, t), (0, .05, t + .03), .2, n=8),
                     limb("petrified", (.05, 0, t * .6), (.6, -.1, t * .85), .12, .08, n=6)], x, y, rot=x)
    put(lambda: crystals("glow_violet", 7, 1.25, "regodark"), 1.0, 3.7)
    put(lambda: crystals("crystalglow", 6, .9, "regodark"), -3.3, 4.0)
    put(lambda: crystals("glow_violet", 4, .7, "regodark"), 6.0, -1.6)
    for x, y in ((3.3, -.3), (4.3, -.9), (5.0, -.4), (4.0, -1.6), (3.0, -1.1)):  # Salt
        put(lambda: [box("salt", (R.uniform(-.3, .3), R.uniform(-.3, .3), .1 + i * .06), (.5 - i * .06, .4 - i * .05, .2), rot=(.1 * i, .15, i)) for i in range(4)], x, y, rot=x)
    # Two people outside, with a rope of footsteps to the door
    put(lambda: worker("salt", "pick", "helm", "grey"), -.9, -2.9, rot=.7)
    put(lambda: worker("salt", None, "helm", "grey"), -2.8, -.9, rot=-.3)
    put(lambda: cart("ore_blue"), 3.9, .55, rot=.4, k=.9)
    scatter(lambda x, y: rock("regolith2", x, y, R.uniform(.1, .36)), 46, lambda x, y: dist(x, y, -1.2, 1) > 2.7, seed=5)
    for x in range(6):
        rock("regodark", -6 + x * 2.4, 3.6 + (x % 2) * .6, .7, 1.0)
    lamp((-1.2, 1, 2.0), "ffb060", 90)
    lamp((1.0, 2.9, 3.2), "9a5cff", 120)
    lamp((-3.3, 3.2, 3.2), "58c8e0", 80)


colour("ore_blue", "4b6474")


# --- 3. The Long Frost ------------------------------------------------------------------------------------------------

@scene
def long_frost():
    mood("c4d4ee", 2.6, "7fa8e0", 2.8, "5c78a8", .75)
    shore = lambda x, y: y + 1.7 - .5 * math.sin(x * .6) - .35 * nz(x, y, .6)
    def h(x, y):
        return .55 + .75 * smooth(-.1, .7, shore(x, y)) + 1.5 * smooth(2.6, 4.2, y + .1 * abs(x)) + .12 * nz(x, y, .5)* smooth(-.1, .5, shore(x, y))
    def paint(x, y, z, s):
        if shore(x, y) < .05: return "deepwater" if abs(y + 4.0 - .25 * math.sin(x * 1.7)) < .15 and x > -.6 else "icedeep" if abs(nz(x, y, .55, 5)) < .045 else "icepale"
        if s > .3: return "stonedark"
        if dist(x, y, -.4, .8) < 1.7: return "dirtdark"
        return "snow2" if nz(x, y, .8, 2) > .15 else "snow"
    terrain(h, paint, side="icedeep", soil="icepale", rough=.03)
    # The Hearth: a great furnace in the middle of the ring of huts
    def hearth():
        cone("stonedark", (0, 0, .2), 1.25, 1.1, .4, n=8)
        cone("basalt2", (0, 0, 1.1), .95, .7, 1.5, n=8)
        for a in range(4):
            t = a * PI / 2 - PI / 2
            box("glow_amber", (C(t) * .83, SN(t) * .83, .95), (.46, .46, .6))
            box("dark", (C(t) * .9, SN(t) * .9, 1.32), (.55, .55, .1), rot=(0, 0, 0))
            for q in (-.13, .13):
                box("dark", (C(t) * 1.05 - SN(t) * q, SN(t) * 1.05 + C(t) * q, .95), (.05, .05, .6))
        cone("dark", (0, 0, 1.95), .82, .5, .3, n=8)
        cone("basalt2", (0, 0, 2.9), .36, .3, 1.8, n=8)
        ring("side_color", (0, 0, 3.0), .36, .09, n=10)
        ring("rust", (0, 0, 3.72), .32, .07, n=10)
        for i in range(5):
            ball("smoke" if i > 2 else "steam", (.18 * i, .08 * i, 4.1 + i * .42), .24 + i * .12, sub=1)
    put(hearth, -.4, .8)
    lamp((-.4, -.6, 2.0), "ff8a2a", 210)
    lamp((-1.9, .7, 2.2), "ff8a2a", 110)
    lamp((1.1, .8, 2.2), "ff8a2a", 110)
    for x, y, r in ((-3.5, .7, .95), (2.7, 1.0, -.75), (-2.2, 2.9, .3), (1.3, 3.0, -.2)):
        put(lambda: hut(2.0, 1.8, 1.1, wall="wood", roof="bark", rh=1.05, snow=True, stone="stonedark", banner=abs(x) > 2.5), x, y, rot=r, k=.92)
    for i, (x, y, t) in enumerate(((-6.0, 3.6, 4.6), (-4.6, 4.2, 5.2), (4.3, 4.0, 5.0), (5.8, 3.4, 4.4), (-5.6, 1.9, 3.4), (5.2, 2.3, 3.6), (3.1, 4.5, 4.4), (-.6, 4.6, 4.0))):
        put(lambda: pine(t, snow=True), x, y, rot=i)
    # On the ice: a fishing hole, a sledge, woolbacks
    put(lambda: [cone("snow", (0, 0, .03), .6, .5, .14, n=9), cone("deepwater", (0, 0, .09), .4, .4, .05, n=9)], -2.9, -3.0)
    put(lambda: worker("wool", None, "hood", "hidedark"), -3.6, -2.5, rot=.6)
    put(lambda: [box("wood", (0, 0, .28), (1.5, .6, .07))] + [path("woodlight", [(-.8, y, .05), (.7, y, .05), (1.0, y, .3)], .05) for y in (-.3, .3)]
        + [ball("icepale", (-.4 + i * .4, 0, .5), (.24, .26, .24), rot=(i, i, 0), sub=1) for i in range(3)], -.8, -2.6, rot=.1)
    put(lambda: worker("side_color", None, "hood", "hidedark", sash=False), .8, -2.75, rot=1.4)
    put(woolback, 3.4, -2.3, rot=-.75, k=.8)
    put(woolback, 5.2, -1.3, rot=-.4, k=.62)
    for i in range(12):
        put(lambda: box("icepale", (0, 0, .15), (.42, .16, .42), rot=(.3, .3 * (-1) ** i, 0), top=.5), R.uniform(-6, 6), -1.75 + .5 * math.sin(i) * .3, rot=i)
    scatter(lambda x, y: rock("snow", x, y, R.uniform(.15, .45), .5), 26, lambda x, y: shore(x, y) > .7 and dist(x, y, -.4, .8) > 2 and abs(x) > 2, seed=4)
    put(lambda: cart("hulldark"), 1.2, -.9, rot=.25, k=.75)


# --- 4. The Drowned Moor ----------------------------------------------------------------------------------------------

def stilt_house(w=2.2, d=1.9, lift=1.5, roof="thatch"):
    for x in (-w / 2, 0, w / 2):
        for y in (-d / 2, d / 2):
            limb("bark", (x * 1.08, y * 1.1, -1.0), (x, y, lift), .09, .08)
    limb("bark", (-w / 2, -d / 2, .1), (0, -d / 2, lift - .1), .04)
    limb("bark", (w / 2, -d / 2, .1), (0, -d / 2, lift - .1), .04)
    box("wood", (0, -.2, lift), (w + .5, d + .9, .13))
    put(lambda: hut(w, d - .2, 1.15, wall="wood", roof=roof, frame="bark", rh=1.15, stone="woodlight", chimney=False), 0, .05, z=lift + .02)


@scene
def drowned_moor():
    mood("dfe0c0", 3.9, "a0c0b4", 2.8, "8a9c94", 1.0)
    def h(x, y):
        hum = .95 * math.exp(-(dist(x, y, 4.6, 2.6) / 1.9) ** 2) + .8 * math.exp(-(dist(x * .9, y, -5.0, 3.1) / 1.7) ** 2) + .55 * math.exp(-(dist(x, y, -4.8, -3.0) / 1.5) ** 2) \
            + .5 * math.exp(-(dist(x, y, 3.0, -3.3) / 1.4) ** 2)
        return .5 + hum + .22 * nz(x, y, .45)
    def paint(x, y, z, s):
        if z < .66: return "mudwet"
        if z < .85: return "mud"
        return "grassdark" if nz(x, y, .8, 1) > 0 else "reed"
    terrain(h, paint, side="mudwet", soil="mud", level=.55, liquid="bogwater", rough=.05)
    put(stilt_house, -1.6, 1.5, rot=.12, z=.55)
    put(lambda: stilt_house(1.7, 1.6, 1.7), 1.7, 2.4, rot=-.2, z=.55)
    # Boardwalk with bends
    pts = [(-1.4, -.2), (-.9, -1.6), (1.0, -1.9), (2.8, -1.2), (4.3, .9)]
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        n = int(math.hypot(x1 - x0, y1 - y0) / .22)
        a = math.atan2(y1 - y0, x1 - x0)
        for i in range(n):
            t = i / n
            put(lambda: box("wood" if i % 3 else "woodlight", (0, 0, 0), (.19, .85, .06), rot=(R.uniform(-.04, .04), 0, R.uniform(-.06, .06))), x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, rot=a, z=1.12)
        for s in (.42, -.42):
            limb("bark", (x0 - SN(a) * s, y0 + C(a) * s, .2), (x0 - SN(a) * s, y0 + C(a) * s, 1.5), .06, .05)
    for i in range(7):  # Ladder to the first house
        limb("woodlight", (-1.75, -.45 + i * .06, 1.2 + i * .14), (-1.15, -.45 + i * .06, 1.2 + i * .14), .035, n=4)
    # Tide gauge: the water mark is above the mud
    def gauge():
        box("wood", (0, 0, 1.2), (.24, .12, 3.0))
        for i in range(7):
            box("bone" if i % 2 else "red", (0, -.07, .5 + i * .3), (.2, .03, .15))
        limb("dark", (0, 0, 2.7), (.45, 0, 2.7), .03, n=4)
        box("wisp", (.45, 0, 2.45), (.16, .16, .24))
        box("dark", (.45, 0, 2.6), (.2, .2, .05))
        box("side_color", (0, -.07, 2.45), (.34, .04, .3))
    put(gauge, 2.6, -.4, rot=.1, z=.4)
    lamp((3.0, -.8, 2.8), "a8e070", 50)
    # Stranded boat, and people who dig clay while the water is away
    def boat():
        for i in range(5):
            x = -1.2 + i * .6
            w = (.2, .42, .5, .44, .15)[i]
            if i < 4:
                w2 = (.42, .5, .44, .15)[i]
                for s in (1, -1):
                    sheet("wood", (x, w * s, .55), (x + .6, w2 * s, .55), (x + .6, w2 * .5 * s, .05), (x, w * .5 * s, .05))
                sheet("bark", (x, w * .5, .06), (x + .6, w2 * .5, .06), (x + .6, -w2 * .5, .06), (x, -w * .5, .06))
        for x in (-.5, .4):
            box("woodlight", (x, 0, .42), (.2, .85, .05))
        limb("woodlight", (-.9, .2, .5), (1.3, -.3, .65), .03)
    put(boat, -3.6, -1.6, rot=.5, tilt=(.22, 0), k=1.15)
    put(lambda: worker("reed", "pick", "thatch"), .3, -3.2, rot=.3, k=.95)
    put(lambda: worker("cloth", None, "thatch", skin="skindark"), 1.2, -1.85, rot=.4, z=1.15, k=.92)
    for x, y in ((-.6, -3.5), (1.2, -3.6), (-.9, -2.8)):
        put(lambda: [ball("clay", (R.uniform(-.3, .3), R.uniform(-.25, .25), .12), (.26, .24, .18), sub=1) for _ in range(4)], x, y)
    put(marsh_heron, -5.4, -3.2, rot=.6, k=.75)
    put(marsh_heron, 5.4, -1.8, rot=-.5, k=.68)
    for x, y, t, l in ((-5.4, 3.6, 4.6, .22), (-4.2, 3.9, 3.8, -.2), (5.3, 3.4, 4.8, -.18), (3.9, 3.7, 3.6, .3), (-6.0, 1.2, 3.0, .15), (6.1, 1.0, 2.8, -.25)):
        put(lambda: deadtree(t, "bark", l), x, y, rot=x)
        for i in range(3):  # Hanging moss
            limb("reed", (x + l * t * .4 + i * .2 - .2, y - .1, G(x, y) + t * .72), (x + l * t * .4 + i * .2 - .2, y - .1, G(x, y) + t * .5), .06, .01, n=4)
    def reeds(x, y):
        for i in range(6):
            a, b = x + R.uniform(-.25, .25), y + R.uniform(-.2, .2)
            t = R.uniform(.7, 1.25)
            limb("reed", (a, b, .45), (a + .08, b, .5 + t), .02, .012, n=3)
            if i % 2:
                limb("bark", (a + .075, b, .5 + t * .8), (a + .08, b, .5 + t), .045, n=5)
    scatter(reeds, 34, lambda x, y: .5 < G(x, y) < .72 and (y > 2.4 or abs(x) > 4.4 or y < -3.8), seed=6)
    scatter(lambda x, y: tuft("grassdark", x, y, .35), 50, lambda x, y: G(x, y) > .8, seed=9)
    scatter(lambda x, y: cone("leafdark", (x, y, G(x, y) + .02), .2, .19, .03, n=7), 26, lambda x, y: G(x, y) <= .56, seed=12)
    for x, y, z in ((-3.4, 2.9, 1.3), (.2, 3.7, 1.7), (3.6, 1.4, 1.0), (-5.6, -.4, 1.1)):
        ball("wisp", (x, y, z), .09, sub=1)
    lamp((-3.4, 2.6, 1.4), "9fe060", 45); lamp((.2, 3.5, 1.7), "9fe060", 40); lamp((-5.6, -.6, 1.2), "9fe060", 30)
    lamp((-1.6, -.1, 2.9), "ffa040", 60)


# --- 5. The Restless Dunes --------------------------------------------------------------------------------------------

@scene
def restless_dunes():
    mood("ffecd0", 4.4, "e0c0a0", 2.0, "a8a098", .7, (-7, -2.5, 4.5))
    def h(x, y):
        q = (x * .35 + y * .85) + .7 * nz(x, y, .22, 2)
        w = (q / 2.9) % 1.0
        dune = (w / .72 if w < .72 else (1 - w) / .28)
        amp = .35 + .85 * smooth(-1, 4, y)
        flat = 1 - .92 * math.exp(-(dist(x * .8, y, .4, -.9) / 2.3) ** 4)
        return .75 + amp * dune ** 1.4 * flat + .1 * flat
    def paint(x, y, z, s):
        if dist(x * .8, y, .4, -.9) < 1.7: return "sanddark" if nz(x, y, .9) > .1 else "sand2"
        return "sand2" if s > .12 else "sand"
    terrain(h, paint, side="sanddark", soil="sand2", rough=.02, nx=72, ny=52)
    # A gate the wind has uncovered
    def ruin():
        for x, t in ((-1.35, 3.1), (1.35, 3.1)):
            for i in range(4):
                box("stonelight" if i % 2 else "sand2", (x + R.uniform(-.03, .03), 0, .1 + i * .78), (.85 - i * .04, .85, .76), rot=(0, 0, R.uniform(-.05, .05)))
        for i in range(7):
            a = PI * i / 6
            box("stonelight" if i % 2 else "sand2", (C(a) * 1.38, 0, 3.05 + SN(a) * 1.2), (.62, .8, .6), rot=(0, -a + PI / 2, 0))
        ring("crystalglow", (0, 0, 2.9), .38, .06, (PI / 2, 0, 0), 14)
        ball("crystalglow", (0, 0, 2.9), .15, sub=1)
        box("stone", (2.9, .3, .8), (.7, .7, 2.0), rot=(0, .25, .2), top=.85)
        box("stone", (-3.0, .1, .5), (.7, .7, 1.3), rot=(.1, -.18, .3), top=.9)
        box("stone", (.9, -1.5, .1), (1.3, .6, .5), rot=(.1, .3, .4))
    put(ruin, -2.2, 2.6, rot=.2)
    lamp((-2.4, 1.6, 3.2), "58c8e0", 60)
    # Ribs of something large
    for i in range(6):
        x = 2.4 + i * .72
        t = 2.4 - abs(i - 2) * .32
        for s in (1, -1):
            put(lambda: path("bone", [(0, .9 * s, -.4), (0, 1.15 * s, t * .45), (0, .85 * s, t * .85), (0, .18 * s, t)], .12, .05, n=6), x, 1.6 + .1 * i, rot=.15)
        put(lambda: ball("bone", (0, 0, t), (.22, .16, .14), sub=1), x, 1.6 + .1 * i)
    # Well with shade cloth
    def well():
        for i in range(10):
            a = i * PI / 5
            box("stonelight" if i % 2 else "stone", (C(a) * .75, SN(a) * .75, .3), (.42, .3, .6), rot=(0, 0, a + PI / 2))
        cone("water", (0, 0, .42), .62, .62, .05, n=10)
        for x, y in ((-1.4, -1.1), (1.4, -1.1), (-1.4, 1.1), (1.4, 1.1)):
            limb("wood", (x, y, -.2), (x * .95, y * .95, 2.0 + .3 * (y > 0)), .06)
        sheet("side_color", (-1.4, -1.1, 2.0), (0, -1.0, 1.82), (0, 1.0, 2.1), (-1.4, 1.1, 2.3))
        sheet("cloth", (0, -1.0, 1.82), (1.4, -1.1, 2.0), (1.4, 1.1, 2.3), (0, 1.0, 2.1))
        limb("wood", (-.8, 0, .6), (-.8, 0, 1.3), .05); limb("wood", (.8, 0, .6), (.8, 0, 1.3), .05)
        limb("woodlight", (-.9, 0, 1.25), (.9, 0, 1.25), .07)
        limb("dark", (0, 0, 1.2), (0, 0, .5), .015, n=4)
    put(well, .3, -.7, rot=.15)
    # Caravan
    def beast():
        ball("sand2", (0, 0, 1.3), (.85, .45, .45))
        ball("sanddark", (.05, 0, 1.68), (.42, .3, .35), sub=1)
        path("sand2", [(.7, 0, 1.4), (1.15, 0, 1.45), (1.35, 0, 2.05)], .22, .13)
        ball("sand2", (1.5, 0, 2.12), (.3, .15, .16)); limb("sanddark", (1.55, 0, 2.1), (1.85, 0, 2.0), .12, .08)
        for x in (-.55, .5):
            for y in (-.24, .24):
                path("sand2", [(x, y, 1.1), (x + .06, y, .6), (x, y, .0)], .13, .07)
        for y in (-.5, .5):
            box("wood", (-.1, y, 1.3), (.7, .25, .5)); box("side_color", (-.1, y * 1.28, 1.35), (.5, .02, .3))
        limb("sanddark", (-.8, 0, 1.4), (-1.0, 0, .8), .04, .02)
    put(beast, -2.7, -2.6, rot=.25, k=.9)
    put(beast, -5.0, -3.0, rot=.12, k=.86)
    put(lambda: worker("cloth", None, "hood", "sand2", skin="skindark"), -.9, -2.3, rot=1.4)
    put(lambda: worker("side_color", None, "thatch", "sand2", sash=False), 1.9, -1.8, rot=-.6)
    # A building losing against a dune
    put(lambda: hut(1.9, 1.7, 1.3, wall="plaster", roof="sand2", rh=.6, stone="stonelight", lit=False), 4.7, -1.5, rot=-.35, dz=-.5, tilt=(0, .12))
    ball("sand", (5.7, -1.0, .85), (1.4, 1.3, .8), sub=3)
    ball("sand", (4.2, -2.6, .7), (1.1, .5, .35), sub=3)
    def cactus():
        limb("cactus", (0, 0, -.1), (0, 0, 1.5), .17, .14, n=8); ball("cactus", (0, 0, 1.5), .14, sub=1)
        for s, z in ((1, .7), (-1, .95)):
            path("cactus", [(0, 0, z), (.42 * s, 0, z + .05), (.44 * s, 0, z + .55)], .1, .08, n=7); ball("cactus", (.44 * s, 0, z + .55), .08, sub=1)
        ball("fleshdark", (0, 0, 1.66), .09, sub=1)
    for x, y, k in ((2.7, -3.6, .9), (-6.1, .2, 1.0), (6.1, -3.4, .7), (-.6, 1.0, .7)):
        put(cactus, x, y, rot=x, k=k)
    scatter(lambda x, y: rock("stonelight", x, y, R.uniform(.08, .24)), 24, lambda x, y: dist(x, y, .4, -.9) < 4, seed=2)
    scatter(lambda x, y: tuft("reed", x, y, .35), 18, lambda x, y: dist(x, y, .4, -.9) < 3, seed=3)
    # The wall of sand behind it
    r = random.Random(4)
    for i in range(44):
        x = -6.2 + (i % 22) * .58
        top = 1.6 + 3.6 * smooth(-6, 5, x)
        ball("sandcloud", (x, 4.3 + r.uniform(-.5, .4), .9 + top * (.25 + .7 * (i // 22)) + r.uniform(-.4, .4)), (r.uniform(1.0, 1.5), .7, r.uniform(.9, 1.4) * (.7 + top * .12)), rot=(0, i, 0), sub=2)


# --- 6. The Cinder Reach ----------------------------------------------------------------------------------------------

@scene
def cinder_reach():
    mood("ffd8c0", 3.4, "ff7a4a", 2.2, "807880", .85)
    river = lambda x, y: abs(x - 1.0 - 1.5 * math.sin(y * .62 + .3) + .15 * y)
    fork = lambda x, y: abs(y + 2.4 - .35 * (x - .3) - .3 * math.sin(x * 1.3)) if x > .2 else 9
    def h(x, y):
        q = dist(x, y, -2.8, 3.1)
        z = 1.3 + .35 * nz(x, y, .5) + 3.6 * max(0, 1 - q / 3.0) ** 1.15
        if q < .75: z = min(z, 3.5)
        c = min(river(x, y) if y < 3.6 else 9, fork(x, y))
        z = min(z, .55 + 1.6 * smooth(.35, 1.25, c) + 4 * smooth(1.25, 3, c))
        return z
    def paint(x, y, z, s):
        if dist(x, y, -2.8, 3.1) < .8 and z < 3.7: return "lavahot"
        if s > .34: return "basalt"
        n = nz(x, y, .8, 2)
        if n > .27 and y < 1.5: return "sulphur"
        return "ashgrey" if n < -.12 else "basalt2"
    terrain(h, paint, side="basalt", soil="basalt2", level=.7, liquid="lava", rough=.08)
    # Cooler crust and hot seams on the lava
    r = random.Random(5)
    for _ in range(90):
        x, y = r.uniform(-3, 6.3), r.uniform(-4.5, 3.4)
        if h(x, y) < .66:
            put(lambda: cone("basalt" if r.random() < .7 else "lavahot", (0, 0, .015), r.uniform(.12, .3), r.uniform(.1, .22), .05, n=6), x, y, rot=r.uniform(0, 3))
    # Lava spilling from the crater
    for pts in ([(-2.5, 2.5, 3.75), (-2.1, 1.8, 3.15), (-1.5, 1.5, 2.3), (-.8, 1.6, 1.75), (.2, 1.7, 1.2), (1.0, 1.8, .75)],):
        q = [(x, y, G(x, y) + .02) for x, y, _ in pts]
        path("lava", q, .2, .28, n=6)
        path("lavahot", [(x, y - .04, z + .1) for x, y, z in q], .09, .13, n=5)
    lamp((-2.8, 3.0, 4.7), "ff5a1a", 117); lamp((1.6, .4, 1.6), "ff5a1a", 67); lamp((.6, -2.0, 1.5), "ff5a1a", 58)
    lamp((3.8, -1.2, 1.6), "ff5a1a", 54); lamp((2.4, 3.0, 1.8), "ff5a1a", 49)
    for i in range(7):
        ball("smoke", (-2.8 + .28 * i, 3.2 + .05 * i, 4.6 + i * .42), .42 + i * .15, rot=(i, i, 0), sub=2)
    # Bridge over the channel
    by = -.5
    bx = 1.0 + 1.5 * math.sin(by * .62 + .3) - .15 * by
    for i in range(9):
        t = i / 8
        put(lambda: box("stone" if i % 2 else "stonedark", (0, 0, 0), (.46, 1.15, .3)), bx - 1.75 + t * 3.5, by, z=1.55 + .45 * math.sin(t * PI))
        for s in (-.55, .55):
            put(lambda: box("stonedark", (0, s, .32), (.46, .12, .3)), bx - 1.75 + t * 3.5, by, z=1.55 + .45 * math.sin(t * PI))
    # Forge on the high side
    def forge():
        box("stonedark", (0, 0, .15), (3.0, 2.3, .4))
        box("stone", (-.2, .2, 1.15), (2.3, 1.7, 1.7), top=.92)
        for i in range(3):
            box("basalt2", (-.2, .2, 2.05 + i * .22), (2.6 - i * .55, 2.0 - i * .45, .24))
        cone("stonedark", (.75, .5, 2.9), .42, .3, 2.0, n=8)
        ring("rust", (.75, .5, 3.85), .33, .07, n=10)
        ball("glow_amber", (.75, .5, 3.85), .24, sub=1)
        box("lavahot", (-.2, -.68, .8), (.8, .12, .85))
        for x in (-.72, .32):
            box("stonelight", (x, -.72, .85), (.22, .25, 1.1))
        box("stonelight", (-.2, -.72, 1.45), (1.3, .28, .22))
        box("side_color", (-.2, -.72, 1.85), (.7, .06, .42))
        box("dark", (1.35, -.55, .6), (.55, .3, .2), top=1.3); box("wood", (1.35, -.55, .42), (.3, .28, .3))
        for i in range(5):
            box("ashgrey", (-1.35 + (i % 3) * .06, -.6 + (i % 2) * .3, .43 + (i // 2) * .13), (.42, .2, .12), rot=(0, 0, .1 * i))
    put(forge, 5.0, 1.5, rot=-.35, k=.95)
    lamp((4.4, -.0, 2.4), "ff8a2a", 90)
    put(lambda: worker("hidedark", None, None, skin="skindark"), 4.0, -.35, rot=-.8)
    put(lambda: worker("claydark", "pick", "dark"), -1.8, -1.3, rot=.9)
    put(lambda: cart("sulphur"), -3.7, -1.9, rot=.2, k=.9)
    # Obsidian, sulphur vents, burnt trees
    for x, y, k in ((-5.6, .6, 1.2), (6.2, 3.6, 1.1), (-.6, -4.0, .7)):
        put(lambda: crystals("black", 6, k, "basalt"), x, y, rot=x)
    put(lambda: vent("sulphur", .75, "steam", "lava"), -5.2, -3.0)
    put(lambda: vent("sulphur", .5, "steam", "sulphur"), -3.4, -3.7)
    for x, y, t in ((-6.0, 2.6, 2.6), (-5.0, 2.0, 1.8), (3.0, 3.9, 2.8), (4.2, 4.2, 2.2), (5.9, -2.0, 2.2), (-4.6, -.4, 1.7), (4.8, -4.0, 1.5)):
        put(lambda: deadtree(t, "black", .2, 4), x, y, rot=x)
    scatter(lambda x, y: rock("basalt", x, y, R.uniform(.14, .42)), 34, lambda x, y: G(x, y) > 1.0 and G(x, y) < 1.9 and dist(x, y, 5, 1.5) > 2, seed=7)


# --- 7. The Hollow Below ----------------------------------------------------------------------------------------------

@scene
def hollow_below():
    mood("a8b8d8", 2.5, "8a70d0", 2.4, "5a6890", 1.0)
    wall = lambda x, y: y - 2.5 - .75 * nz(x, y, .5, 1) + 1.5 * math.exp(-((x + .2) / 1.5) ** 2) * -1 + .085 * x * x * .35
    def h(x, y):
        z = .8 + .18 * nz(x, y, .5) + 4.6 * smooth(-.1, .55, wall(x, y)) * (1 + .2 * nz(x, y, .7, 3))
        z -= .55 * (1 - smooth(.8, 1.7, dist(x * .8, y, -3.5, -2.0)))
        return z
    def paint(x, y, z, s):
        if s > .2: return "cave" if nz(x, z, .9, 4) > 0 else "cave2"
        if z > 3: return "cave2"
        n = nz(x, y, .8, 2)
        return "cavemoss" if n > .12 else "cave2" if n < -.2 else "cave"
    terrain(h, paint, side="cave2", soil="cave", level=.55, liquid="deepwater", rough=.07)
    # Mine mouth in the wall
    def adit():
        box("black", (0, .3, 1.1), (1.7, .8, 2.2))
        for x in (-.95, .95):
            box("wood", (x, -.2, 1.15), (.26, .3, 2.4), rot=(0, x * -.05, 0))
            limb("bark", (x * 1.5, -.4, 0), (x, -.25, 1.7), .08)
        box("woodlight", (0, -.2, 2.4), (2.5, .36, .28))
        box("side_color", (0, -.4, 2.4), (.7, .05, .5))
        for x in (-.6, .6):
            limb("dark", (x, -.35, 2.3), (x, -.4, 2.0), .015, n=4)
            box("glow_amber", (x, -.4, 1.88), (.18, .18, .24))
    put(adit, -.1, 3.0, z=.75)
    lamp((-.1, 1.9, 2.4), "ff9a3a", 170)
    for x in (-.36, .36):  # Rails
        limb("rust", (x - .1, 3.2, .92), (x + .5, -3.9, .95), .035, n=4)
    for i in range(15):
        t = i / 15
        put(lambda: box("bark", (0, 0, 0), (1.05, .16, .08)), -.1 + .6 * t, 3.0 - 6.8 * t, z=.87, rot=.08)
    def minecart():
        for y in (-.35, .35):
            for x in (-.4, .4):
                cone("dark", (x, y, .16), .15, .15, .08, rot=(0, PI / 2, 0), n=9)
        box("hulldark", (0, 0, .55), (.8, 1.0, .55), top=1.2)
        for i in range(7):
            ball("ore_blue" if i % 3 else "crystalglow", (R.uniform(-.28, .28), R.uniform(-.38, .38), .88), .2, rot=(i, i, 0), sub=1)
    put(minecart, .3, -1.3, rot=.08, z=.85)
    # Mushrooms as trees
    for x, y, t, m, l in ((-5.3, 1.0, 4.4, "capviolet", .1), (-4.0, .4, 2.9, "capteal", -.15), (-6.0, -.8, 2.4, "capteal", .1), (4.9, 1.0, 4.0, "capteal", -.1),
                          (6.0, .2, 2.7, "capviolet", .12), (3.7, 1.3, 2.4, "capviolet", -.1), (5.7, -2.6, 1.9, "capteal", -.1)):
        put(lambda: mushroom(t, m, "capglow", lean=l), x, y, rot=x * .3)
    lamp((-5.0, .2, 2.9), "3fd0b0", 130); lamp((4.6, .2, 2.7), "3fd0b0", 120); lamp((5.6, -3.0, 1.6), "3fd0b0", 40)
    scatter(lambda x, y: put(cap_cluster, x, y, rot=x, k=R.uniform(.6, 1.1)), 16, lambda x, y: abs(x) > 1.7 and wall(x, y) < -.6 and G(x, y) > .6, seed=5)
    # Ore and crystal in the rock face
    for x, y, m in ((-2.4, 2.15, "crystalglow"), (2.3, 2.3, "glow_violet"), (3.1, 3.0, "glow_violet")):
        put(lambda: crystals(m, 6, .95, "cave2"), x, y - .4)
    lamp((2.3, 1.2, 1.9), "8a4cff", 90); lamp((-2.4, 1.1, 2.0), "48c0e0", 70)
    # Lit rock face being dug
    def rubble():
        for i in range(12):
            ball("cave" if i % 2 else "stonedark", (R.uniform(-.8, .8), R.uniform(-.4, .4), .12 + .15 * (i % 3)), R.uniform(.15, .32), rot=(i, i, 0), sub=1)
    put(rubble, 2.7, .6)
    put(lambda: worker("claydark", "pick", "gold", skin="skindark"), 1.9, .1, rot=2.4)
    put(lambda: worker("hidedark", "lamp", "gold"), -1.5, -1.2, rot=-.5)
    lamp((-1.2, -1.9, 1.5), "ffa040", 55)
    for x, y in ((-2.0, 1.0), (1.7, -2.6)):  # Lamp posts
        put(lambda: [limb("wood", (0, 0, -.1), (0, 0, 1.9), .06), limb("wood", (0, 0, 1.8), (.4, 0, 1.8), .04), box("glow_amber", (.4, 0, 1.55), (.2, .2, .28)), box("dark", (.4, 0, 1.72), (.26, .26, .06))], x, y)
    lamp((2.1, -2.9, 2.2), "ffa040", 70)
    put(lamp_stalker, 4.3, -1.9, rot=-1.0, k=.95)
    put(lamp_stalker, 6.0, -1.4, rot=-.7, k=.7)
    # Stalagmites, and the broken edge of the roof
    for x, y, t in ((-6.3, 2.0, 1.8), (-1.9, -3.8, .8), (-6.2, -3.6, 1.2), (6.3, 1.9, 2.0), (3.6, -4.1, .8), (-2.7, 1.9, 1.2)):
        put(lambda: [cone("cave", (0, 0, t / 2 - .1), t * .22, .02, t, n=7), cone("cave2", (.25, -.1, t * .3), t * .15, .01, t * .6, n=6)], x, y)
    for i in range(11):
        x = -6.0 + i * 1.2
        y = 3.4 + .4 * math.sin(i * 2.2) + .03 * x * x
        z = 6.0 + .35 * math.sin(i * 1.3) - .025 * x * x
        ball("cave2" if i % 2 else "cave", (x, y, z), (1.0, .9, .6), rot=(i, i * .5, 0), sub=1)
        cone("cave", (x + .2, y - .5, z - .7), .02, .24, 1.1 + .5 * math.sin(i * 3), n=6)
        cone("cave2", (x - .35, y - .3, z - .55), .02, .17, .8, n=6)


# --- 8. The Broken Sky ------------------------------------------------------------------------------------------------

@scene
def broken_sky():
    mood("ffe6c8", 3.6, "a8c4ff", 2.8, "8fa6cc", .62)
    def island(cx, cy, cz, w, d, depth, seed, tree=True):
        def h(x, y): return .55 + .22 * nz(x, y, .5, seed) + .3 * math.exp(-(dist(x, y, 0, d * .3) / 1.5) ** 2)
        def paint(x, y, z, s): return "stone" if s > .3 else ("grass2" if nz(x, y, .9, seed) > .1 else "grass" if nz(x, y, .9, seed) > -.25 else "reed")
        put(lambda: (terrain(h, paint, side="stonedark", soil="dirt", w=w, d=d, nx=int(w * 4), ny=int(d * 4), seed=seed, under="stonedark", soften=.27), keel(min(w, d) * .52, depth)),
            cx, cy, z=cz)
        hh = lambda x, y: h(x - cx, y - cy) + cz
        return hh
    hA = island(-1.6, 1.0, 5.2, 6.6, 5.0, 4.6, 1)
    hB = island(4.4, -1.2, 4.3, 4.0, 3.6, 3.5, 2)
    hC = island(-5.2, -2.6, 3.4, 3.0, 2.7, 2.7, 3)
    hD = island(4.6, 3.2, 6.8, 2.8, 2.4, 2.6, 4)
    lamp((-1.6, -1.3, 1.9), "2f9cc0", 150); lamp((4.4, -3.2, 1.9), "2f9cc0", 100); lamp((-5.2, -4.4, 1.6), "2f9cc0", 60); lamp((4.6, 1.6, 4.6), "2f9cc0", 40)
    on = lambda f, hh, x, y, **k: put(f, x, y, z=hh(x, y), **k)
    # Main island: hut, windmill, trees, dock
    on(lambda: hut(2.2, 1.9, 1.3, roof="slate"), hA, -2.6, 1.4, rot=.15)
    def mill():
        cone("plaster", (0, 0, 1.2), .72, .48, 2.4, n=9)
        cone("slate", (0, 0, 2.75), .66, .05, .75, n=9)
        box("dirtdark", (0, -.68, .5), (.42, .12, .9)); box("glow_amber", (0, -.6, 1.55), (.24, .1, .3))
        limb("dark", (0, -.4, 2.3), (0, -.85, 2.3), .08)
        for i in range(4):
            a = i * PI / 2 + .35
            limb("wood", (0, -.8, 2.3), (C(a) * 1.65, -.8, 2.3 + SN(a) * 1.65), .045, .03)
            p, q = Vector((C(a), 0, SN(a))), Vector((-SN(a), 0, C(a))) * .36
            o = Vector((0, -.82, 2.3))
            sheet("side_color" if i % 2 else "cloth", o + p * .45, o + p * 1.62, o + p * 1.62 + q, o + p * .45 + q)
    on(mill, hA, .3, 2.2, rot=-.1)
    for x, y, t in ((-4.1, 2.4, 2.5), (-1.3, 2.9, 2.8), (-3.4, 2.9, 2.2)):
        on(lambda: oak(t, "leafdark", "grass", "autumn"), hA, x, y, rot=x)
    on(lambda: worker("cloth", None, "thatch"), hA, -.8, -.4, rot=.3, k=.85)
    on(lambda: [crate(), put(lambda: crate(s=.4), .55, .1, rot=.4, z=0), put(barrel, -.5, .1, z=0)], hA, .6, .2, k=.85)
    # Second island: a crystal mine that eats its own keel
    def headframe():
        for x in (-.55, .55):
            for y in (-.5, .5):
                limb("wood", (x * 1.35, y * 1.3, -.1), (x * .5, y * .4, 2.4), .07)
        box("wood", (0, 0, 2.42), (.9, .7, .12))
        ring("dark", (0, 0, 2.75), .3, .05, (PI / 2, 0, 0), 12)
        limb("dark", (.3, 0, 2.7), (.3, 0, .2), .02, n=4)
        cone("black", (0, 0, .06), .55, .55, .1, n=9); ring("stone", (0, 0, .1), .6, .12, n=10)
        box("side_color", (0, -.42, 2.1), (.6, .05, .4))
        for i in range(4):
            shard("crystalglow", (-1.05 + .1 * i, -.5 + i * .16, .2), .1, .5, rot=(i, 1.0, i), n=5)
    on(headframe, hB, 4.7, -.8)
    on(lambda: worker("wood", "pick", "thatch", skin="skindark"), hB, 3.8, -1.9, rot=.6, k=.85)
    on(lambda: pine(2.3), hB, 5.6, -.1); on(lambda: pine(1.8), hB, 3.4, -.1)
    on(lambda: crystals("crystalglow", 5, .7), hD, 4.4, 3.2); on(lambda: pine(1.9), hD, 5.4, 3.5); on(lambda: pine(1.6), hD, 3.7, 3.6)
    on(lambda: deadtree(1.9, "bark", .2), hC, -5.7, -2.1); on(lambda: boar("wool"), hC, -5.0, -3.0, rot=-.7, k=.6)
    for i in range(5):
        on(lambda: ball("leafdark", (0, 0, .15), (.25, .22, .2), sub=1), hC, -4.35 + .06 * i, -2.05 - .24 * i)
    # Rope bridges
    def bridge(a, b, sag):
        a, b = Vector(a), Vector(b)
        n = int((b - a).length / .24)
        d = (b - a).normalized(); s = Vector((-d.y, d.x, 0)).normalized() * .36
        P = [a.lerp(b, i / n) - Vector((0, 0, sag * 4 * (i / n) * (1 - i / n))) for i in range(n + 1)]
        for i, p in enumerate(P):
            box("wood" if i % 2 else "woodlight", p, (.17, .7, .05), rot=(0, -math.asin(max(-1, min(1, d.z))), math.atan2(d.y, d.x)))
        for q in (s, -s):
            path("thatch", [p + q + Vector((0, 0, .55)) for p in P[::3] + [P[-1]]], .022, n=4)
            for p in P[::3]:
                limb("thatch", p + q, p + q + Vector((0, 0, .55)), .015, n=3)
            for p in (P[0], P[-1]):
                limb("bark", p + q - Vector((0, 0, .2)), p + q + Vector((0, 0, .75)), .06)
    bridge((1.35, .0, hA(1.0, .1) + .05), (2.75, -.75, hB(3.0, -.8) + .05), .16)
    bridge((-3.7, -.95, hA(-3.4, -.7) + .02), (-4.7, -1.65, hC(-4.8, -1.9) + .05), .12)
    # Balloon ferry
    def balloon():
        ball("cloth", (0, 0, 2.6), (1.5, .85, .85), sub=3)
        for a in (-.7, 0, .7):
            ring("side_color", (a, 0, 2.6), .87 * math.sqrt(1 - (a / 1.5) ** 2), .035, (0, PI / 2, 0), 18)
        for x in (-.55, .55):
            for y in (-.3, .3):
                limb("thatch", (x, y, .5), (x * 1.3, y * 1.6, 2.0), .015, n=3)
        box("wood", (0, 0, .3), (1.6, .7, .45), top=1.12); box("woodlight", (0, 0, .55), (1.85, .84, .07))
        limb("dark", (-.95, 0, .3), (-1.2, 0, .3), .04)
        for a in range(3):
            box("woodlight", (-1.2, 0, .3), (.04, .1, .8), rot=(a * PI / 3, 0, 0))
        for x in (-.4, .1, .5):
            ball("grass2", (x, 0, .65), (.2, .2, .15), sub=1)
    put(balloon, 1.7, 3.0, rot=.2, z=8.7, k=.9)
    for x, y, z, k, s in ((-4.6, 3.2, 2.6, .85, 1), (2.0, 2.6, 2.4, 1.0, 2), (.9, -2.6, .7, .7, 3), (6.2, 1.0, 3.4, .6, 5), (-3.4, -3.4, .55, .6, 6)):
        cloud("bluecloud", x, y, z, k, 6, s, .5)
    # Water that falls off the edge
    path("water", [(-2.0, -1.0, hA(-2.0, -1.0) + .03), (-2.05, -1.5, hA(-2, -1.4) - .05), (-2.05, -1.7, 4.6), (-2.05, -1.75, 3.2)], .16, .05, n=6)


# --- 9. The Breaker Fields --------------------------------------------------------------------------------------------

@scene
def breaker_fields():
    mood("ffdcb0", 4.6, "8fc0b8", 3.2, "8a9688", .95)
    def h(x, y):
        z = .85 + .22 * nz(x, y, .5) + .9 * smooth(2.8, 4.4, y + .4 * nz(x, y, .5, 2))
        q = dist(x, y, 4.3, -2.7)
        return z + .3 * math.exp(-((q / 1.35 - 1) * 3) ** 2) - .5 * (1 - smooth(.4, 1.2, q))
    def paint(x, y, z, s):
        n = nz(x, y, .8, 3)
        if dist(x, y, 4.3, -2.7) < 1.1: return "basalt2"
        return "rustdark" if n > .2 else "hulldark" if n < -.3 else "ashgrey" if n < -.08 else "dirt"
    terrain(h, paint, side="rustdark", soil="hulldark", rough=.07)
    # The hulk: hull rings of a ship that broke its back
    def hulk():
        R0 = 2.7
        for i in range(8):
            x = -4.6 + i * 1.15
            r = R0 * (.62 + .38 * min(1, i / 3))
            for s in (1, -1):
                pts = [(x, C(a) * r, max(-.4, .5 + SN(a) * r)) for a in [PI / 2 - s * t * .36 for t in range(0, 6)]]
                if i in (5, 6) and s == -1: pts = pts[2:]
                if i == 6 and s == 1: pts = pts[1:]
                path("rust" if i % 2 else "hulldark", pts, .12, n=5)
        for i in range(4):  # Skin that is left on the bow
            x0, x1 = -4.6 + i * 1.15, -3.45 + i * 1.15
            r0, r1 = [R0 * (.62 + .38 * min(1, j / 3)) for j in (i, i + 1)]
            for t in range(-4, 5):
                if (i, t) in ((3, 4), (3, 3), (2, -3), (3, -4), (3, -1), (2, 4)): continue
                a, b = PI / 2 - t * .36 + .17, PI / 2 - t * .36 - .17
                sheet(("hull", "hulldark", "hull", "rust")[(i * 3 + t) % 4], (x0, C(a) * r0, .5 + SN(a) * r0), (x1, C(a) * r1, .5 + SN(a) * r1), (x1, C(b) * r1, .5 + SN(b) * r1), (x0, C(b) * r0, .5 + SN(b) * r0))
        limb("hulldark", (-6.0, 0, .6), (-4.6, 0, .5), .5, R0 * .62, n=11)
        limb("rust", (-4.6, 0, .5 + R0 * .62), (3.4, .1, .5 + R0), .11, .11)
        for x in (-3.6, -2.7, -1.8):
            cone("glow_blue" if x == -2.7 else "black", (x, -R0 * (.62 + .38 * min(1, (x + 4.6) / 3.45)) * .9, 1.55), .2, .2, .12, rot=(PI / 2 - .4, 0, 0), n=9)
        sheet("hull", (-3.4, .1, 2.9), (-1.9, .1, 3.2), (-2.1, .2, 5.0), (-2.9, .2, 4.8))
        sheet("side_color", (-3.0, 0, 3.4), (-2.2, 0, 3.55), (-2.3, .05, 4.3), (-2.75, .05, 4.2))
    put(hulk, -.7, 2.2, rot=.08, tilt=(0, .03))
    # Crane with a claw
    def crane():
        box("hulldark", (0, 0, .25), (1.7, 1.5, .5))
        for y in (-.8, .8):
            limb("dark", (-.8, y, .28), (.8, y, .28), .28, n=9)
        box("side_color", (-.1, 0, .95), (1.0, .95, .9), top=.9); box("glow_amber", (.15, -.47, 1.1), (.4, .05, .35))
        box("rust", (-.75, 0, .85), (.5, .9, .7))
        for y in (-.18, .18):
            limb("rust", (.2, y, 1.3), (2.7, y * .5, 4.3), .07, .05)
        for i in range(6):
            t = (i + .5) / 6
            limb("rust", (.2 + 2.5 * t, -.16, 1.3 + 3 * t), (.2 + 2.5 * (t + .08), .16, 1.3 + 3 * (t + .08)), .03, n=4)
        limb("dark", (2.7, 0, 4.3), (2.7, 0, 2.6), .025, n=4)
        for i in range(4):
            a = i * PI / 2 + .4
            path("steel", [(2.7, 0, 2.6), (2.7 + C(a) * .45, SN(a) * .45, 2.35), (2.7 + C(a) * .2, SN(a) * .2, 1.9)], .06, .03)
        box("hull", (2.7, 0, 1.85), (.7, .5, .3), rot=(.3, .2, .5))
    put(crane, 3.4, 1.2, rot=-.35, k=1.0)
    # A dead giant's hand
    def hand():
        limb("hull", (0, 0, -.6), (0, 0, .9), .5, .42, n=8); ring("rust", (0, 0, .75), .45, .08, n=10)
        box("hulldark", (0, 0, 1.3), (1.1, .5, .9), top=1.15)
        for i in range(4):
            x = -.45 + i * .3
            l = .5 + .12 * (i in (1, 2))
            path("hull", [(x, 0, 1.7), (x * 1.15, -.05, 1.75 + l), (x * 1.2, -.35 - .1 * i, 1.75 + l * 1.6)], .12, .09)
            ball("rust", (x * 1.15, -.05, 1.75 + l), .14, sub=1)
        path("hull", [(-.55, 0, 1.2), (-.95, -.1, 1.55), (-1.0, -.3, 1.95)], .13, .1)
        cone("glow_red", (0, -.27, 1.35), .16, .14, .08, rot=(PI / 2, 0, 0), n=8)
    put(hand, -4.6, -2.0, rot=-.2, k=1.05, tilt=(.1, -.22))
    # Falling piece, its ring on the ground, and people who should leave
    q = Vector((4.3, -2.7, 0))
    for i in range(20):
        a = i * PI / 10
        x, y = q.x + C(a) * 1.55, q.y + SN(a) * 1.45
        box("glow_red", (x, y, G(x, y) + .04), (.3, .07, .05), rot=(0, 0, a + PI / 2))
    c = Vector((4.6, -2.5, 3.0)); d = Vector((.38, .3, 1)).normalized()
    box("hull", c, (.8, .6, .45), rot=(.5, .6, .3), top=.7); box("rust", c + Vector((-.15, -.1, -.1)), (.5, .5, .4), rot=(-.3, .5, 1))
    for l, r, m in ((2.9, .42, "flame"), (2.0, .27, "flameyellow")):
        limb(m, c + Vector((0, -.05, .05)), c + d * l, r, .02, n=7)
    for i in range(4):
        ball("smoke", c + d * (2.3 + i * .55), .2 + .1 * i, sub=1)
    lamp((4.4, -3.2, 2.6), "ff7a2a", 130)
    put(lambda: worker("rust", None, "dark", skin="skindark"), 2.2, -2.9, rot=1.0)
    put(lambda: worker("cloth", "torch", "dark"), -1.2, -.9, rot=2.6)
    for i in range(12):
        a = R.uniform(-.6, 1.6)
        p = Vector((-1.5, -.45, 2.4))
        limb("lavahot", p, p + Vector((C(a) * R.uniform(.3, .8), -.3, SN(a) * .5 - .2)), .012, .004, n=3)
    lamp((-1.5, -.9, 2.4), "9fd0ff", 90)
    # Scrap heaps, crabs
    def heap(n=16, w=1.0):
        for i in range(n):
            x, y, t = R.uniform(-w, w), R.uniform(-w * .7, w * .7), R.uniform(0, 3)
            z = max(0, .75 * w * (1 - math.hypot(x, y) / w)) + .08
            m = R.choice(("rust", "hull", "hulldark", "rustdark", "steel"))
            if i % 4 == 0: ring(m, (x, y, z + .1), .24, .06, (t, t, 0), 9)
            elif i % 4 == 1: limb(m, (x, y, z), (x + R.uniform(-.5, .5), y + R.uniform(-.4, .4), z + .5), .06)
            else: box(m, (x, y, z), (.5, .4, .14), rot=(R.uniform(-.7, .7), R.uniform(-.7, .7), t))
    put(heap, .8, -1.4); put(lambda: heap(20, 1.3), 6.0, 3.2); put(lambda: heap(10, .7), -2.4, -3.8); put(lambda: heap(12, .8), -5.9, .2)
    put(tin_crab, -.6, -3.4, rot=-.5, k=.75); put(tin_crab, .8, -3.9, rot=.5, k=.55); put(tin_crab, -2.6, -2.5, rot=-1.0, k=.6)
    put(lambda: cart("rust"), 1.0, .1, rot=.3, k=.85)
    scatter(lambda x, y: put(lambda: box(R.choice(("rust", "hull", "steel")), (0, 0, .05), (R.uniform(.1, .4), .16, .07), rot=(.3, .2, x)), x, y), 44, lambda x, y: dist(x, y, 4.3, -2.7) > 1.7 and y < 2.5, seed=6)
    scatter(lambda x, y: tuft("reed", x, y, .35), 26, lambda x, y: y < 2 and dist(x, y, 4.3, -2.7) > 1.7, seed=11)


# --- 10. The Old Wanderer ---------------------------------------------------------------------------------------------

@scene
def old_wanderer():
    mood("ffe2bc", 4.2, "9fc0e8", 2.9, "8a9aa8", .8)
    Z = 4.2
    def h(x, y):
        dome = 1.5 * (1 - (x / 7.4) ** 2 * .9 - (y / 5.4) ** 2 * .8)
        flat = 1 - math.exp(-(dist(x * .8, y, .5, -.6) / 1.8) ** 4) * .5
        return Z + max(-.35, dome * .8) * 1.0 + .16 * nz(x, y, .5) * flat
    def paint(x, y, z, s):
        e = max(abs(x) / 6.7, abs(y) / 4.7)
        if e > .9: return "hidelight" if nz(x, y, 1.0) > 0 else "hide"
        if abs(x * .8 + .4 * math.sin(y) - .1) < .28 and y < .4: return "hide"
        n = nz(x, y, .7, 2)
        return "grassdark" if n > .12 else "grass2" if n < -.2 else "grass"
    terrain(h, paint, side="hide", soil="hidedark", base=Z - 1.0, w=13, d=9, soften=.3, under="hidedark")
    # Body, belly and folds
    ball("hide", (0, 0, Z - .7), (6.0, 3.9, 1.75), sub=3)
    ball("hidelight", (0, 0, Z - 1.25), (5.0, 3.2, 1.5), sub=3)
    for i in range(16):  # Plates along the flank
        a = PI + PI * (i + .5) / 16
        ball("hidedark" if i % 2 else "hidelight", (C(a) * 6.05, SN(a) * 4.15, Z - .25), (.75, .5, .55), rot=(0, 0, a), sub=1)
    for x, y, f in ((-4.0, -2.5, .25), (3.6, -2.6, -.2), (-3.4, 2.5, -.3), (4.2, 2.5, .25)):
        path("hide", [(x, y, Z - .9), (x + f * .8, y * 1.12, 2.0), (x + f * .2, y * 1.12, .35)], 1.05, .72, n=9)
        cone("hidedark", (x + f * .2, y * 1.12, .3), .98, .8, .6, n=9)
        for i in range(4):
            a = -PI / 2 + (i - 1.5) * .5
            ball("horn", (x + f * .2 + C(a) * .85, y * 1.12 + SN(a) * .85, .16), (.24, .24, .2), sub=1)
        ring("hidedark", (x + f * .75, y * 1.12, 2.0), .86, .13, n=10); ring("hidedark", (x + f * .5, y * 1.12, 1.25), .8, .1, n=10)
    # Neck and head, low at the front left
    path("hide", [(-5.0, -.4, Z - .5), (-6.7, -.9, Z - .55), (-8.0, -1.4, Z - .1)], 1.35, .85, n=9)
    for i in range(5):
        t = i / 5
        ring("hidedark", (-5.7 - 2.0 * t, -.6 - .7 * t, Z - .52 + .3 * t), 1.24 - .3 * t, .12, rot=(0, PI / 2, .3), n=11)
    def head():
        ball("hide", (0, 0, 0), (1.25, .92, .85))
        limb("hide", (-.6, 0, -.1), (-1.9, 0, -.4), .8, .5, n=9)
        limb("hidelight", (-.3, 0, -.5), (-1.9, 0, -.7), .6, .4, n=9)
        box("hidedark", (-1.35, 0, -.58), (1.45, 1.12, .05), rot=(0, -.12, 0))
        cone("horn", (-2.3, 0, -.35), .36, .1, .5, rot=(0, -PI / 2 - .3, 0), n=6)
        for s in (1, -1):
            ball("hidedark", (-.75, .66 * s, .22), (.3, .16, .26), sub=1); ball("glow_amber", (-.82, .74 * s, .2), (.15, .1, .14), sub=2); ball("black", (-.87, .83 * s, .2), (.04, .03, .1), sub=1)
            box("hidedark", (-.8, .7 * s, .46), (.6, .25, .12), rot=(0, .2, 0))
            path("horn", [(.2, .5 * s, .6), (.3, .95 * s, 1.15), (-.1, 1.15 * s, 1.85), (-.6, 1.05 * s, 2.2)], .24, .04, n=7)
            path("horn", [(.7, .4 * s, .6), (1.1, .7 * s, 1.0), (1.1, .8 * s, 1.5)], .15, .03, n=6)
        for i in range(7):  # Beard of moss
            limb("grass2", (-.9 + i * .22, (i % 3 - 1) * .3, -.9), (-.9 + i * .22, (i % 3 - 1) * .32, -1.55 - .2 * (i % 2)), .13, .02, n=5)
        ball("grass", (.35, 0, .78), (.7, .5, .2), sub=1)
        for a in range(4):
            limb("grass2", (.1 + a * .15, .1, .85), (.05 + a * .2, .1, 1.3), .05, .01, n=4)
    put(head, -8.9, -1.7, rot=.25, z=Z + .45)
    lamp((-9.9, -3.0, Z + .9), "ffb060", 45)
    path("hide", [(5.6, .3, Z - .6), (7.2, .6, Z - 1.0), (8.4, .3, Z - 1.9), (9.0, -.2, Z - 2.5)], .85, .12, n=8)
    # Spine plates through the forest
    for i in range(8):
        x = -5.0 + i * 1.45
        t = 1.7 - abs(i - 3.5) * .2
        put(lambda: [cone("horn", (0, 0, t * .4), .52, .04, t, n=4, rot=(0, .3, 0)), cone("hidedark", (0, 0, .05), .7, .5, .35, n=7)], x, 2.35 + .25 * math.sin(i * 1.4), rot=.2)
    for i, (x, y, t) in enumerate(((-4.4, 1.2, 2.5), (-3.2, 3.2, 3.0), (-1.9, 3.3, 3.2), (-.3, 3.4, 3.0), (1.3, 3.3, 3.3), (2.8, 3.2, 2.9), (4.4, 2.9, 2.6), (5.2, 1.2, 2.3), (-5.3, .3, 1.9), (4.0, 1.7, 2.4), (-3.4, .9, 2.2), (-2.6, 1.7, 2.6))):
        put(lambda: pine(t) if i % 3 == 0 else oak(t * .92, "grassdark", "leafdark", "autumn"), x, y, rot=i)
    put(lambda: hut(1.9, 1.6, 1.1, roof="thatch", rh=.95), -.7, .7, rot=.2, k=.95)
    put(lambda: hut(1.6, 1.5, 1.0, roof="slate", rh=.9, chimney=False, banner=False), 1.7, .8, rot=-.2, k=.95)
    lamp((.4, -.7, Z + 2.2), "ffa040", 60)
    # A camp fire, a drill that shouldn't be there, people
    put(lambda: [cone("stonedark", (0, 0, .04), .4, .4, .08, n=8), flames(0, 0, .05, .7)], .5, -1.0)
    def drill():
        for a in range(3):
            t = a * 2.09 + .5
            limb("wood", (C(t) * .75, SN(t) * .75, 0), (C(t) * .1, SN(t) * .1, 2.3), .07)
        limb("steel", (0, 0, 2.2), (0, 0, .5), .07); cone("steel", (0, 0, .3), .02, .22, .55, n=6)
        ring("fleshdark", (0, 0, .08), .4, .14, n=10); cone("flesh", (0, 0, .06), .36, .3, .06, n=9)
        box("side_color", (0, -.2, 1.7), (.42, .04, .5)); ring("dark", (0, 0, 1.2), .34, .04, n=10)
    put(drill, 3.7, -.9)
    put(lambda: worker("wood", "pick", "thatch"), 2.6, -1.5, rot=.8, k=.8)
    put(lambda: worker("cloth", None, "thatch", skin="skindark"), -.9, -1.5, rot=.3, k=.8)
    put(lambda: worker("grass2", "torch", None), -3.4, -1.0, rot=-.6, k=.8)
    fence([(-2.6, -2.7), (-1.4, -2.95), (-.2, -3.0), (1.0, -3.0), (2.2, -2.9)], h=.5)
    for x, y in ((-1.8, -2.1), (-1.1, -2.2), (-.4, -2.3), (.4, -2.3), (1.1, -2.2)):
        for i in range(3):
            tuft("thatch", x + .2 * i, y, .5, 5, .03)
    scatter(lambda x, y: tuft("grass2", x, y, .3), 60, lambda x, y: G(x, y) > Z + .4, w=5.6, d=3.8)


# --- Single props -----------------------------------------------------------------------------------------------------

def base(m="dirt", r=1.4, m2=None):
    cone(m2 or m, (0, 0, .04), r, r * .94, .16, n=14)
    for i in range(7):
        a = i * .95
        ball(m, (C(a) * r * .72, SN(a) * r * .72, .08), (.28, .22, .08), rot=(0, 0, a), sub=1)
    _h[0] = lambda x, y: .1


from scenery import _h


@model(1.25)
def wild_boar():
    boar()
    for x, y in ((-.55, -.9), (.5, -.75), (.6, .3)):
        for i in range(3):
            limb("grass2", (x, y, 0), (x + (i - 1) * .12, y, .3), .03, .004, n=3)


for name, fn, height in (("woolback", woolback, 2.1), ("tin_crab", tin_crab, 1.0), ("lamp_stalker", lamp_stalker, 1.6), ("heron", marsh_heron, 2.4),
                         ("skyfall", skyfall, 3.0), ("weather_vane", weather_mast, 4.4)):
    MODELS[name] = (fn, height)


@model(2.6)
def gas_vent():
    base("regolith2", 1.5)
    vent("regolith", 1.2, None, "sulphur")
    for i in range(5):
        ball("steam", (.06 * i, .1, .6 + .42 * i), .2 + .09 * i, rot=(i, i, 0), sub=1)
    for i in range(6):
        a = i * 1.05 + .4
        ball("sulphur", (C(a) * .95, SN(a) * .95, .14), (.22, .18, .12), rot=(0, 0, a), sub=1)
    crystals_at = ((1.05, -.35, .5), (-1.0, .3, .4))
    for x, y, k in crystals_at:
        put(lambda: crystals("sulphur", 4, k, None), x, y, z=.08)


@model(2.0)
def petrified_grove():
    base("regolith2", 2.2, "regolith")
    put(lambda: petrified_log(3.2, .42), 0, -.75, rot=.2, z=.05)
    for x, y, t in ((-1.2, .7, 1.7), (.2, 1.0, 2.6), (1.35, .55, 1.3)):
        put(lambda: [path("petrified", [(0, 0, 0), (.06, 0, t * .5), (0, .05, t)], .36, .25, n=8), limb("petricut", (0, .05, t), (0, .05, t + .03), .21, n=8), limb("crystalglow", (0, .05, t), (0, .05, t + .04), .08, n=6),
                     limb("petrified", (.05, 0, t * .55), (.6, -.1, t * .8), .13, .09, n=6)], x, y, rot=x * 2, z=.05)
    for x, y in ((-1.7, -.3), (1.75, -.4), (.9, -1.5)):
        ball("petrified", (x, y, .15), (.2, .16, .13), rot=(x, y, 0), sub=1)


@model(3.4)
def keel_crystal():
    def h(x, y): return .5 + .2 * nz(x, y, .7)
    put(lambda: (terrain(h, lambda x, y, z, s: "grass2" if nz(x, y, 1, 2) > 0 else "grass", side="stonedark", soil="dirt", w=3.6, d=3.2, nx=16, ny=14, under="stonedark", soften=.3), keel(1.75, 3.2)), 0, 0, z=3.2)
    put(lambda: pine(1.9), -.7, .5, z=3.65); put(lambda: pine(1.4), .3, .9, z=3.65)
    put(lambda: worker("cloth", "pick", "thatch"), .7, -.6, z=3.7, k=.62, rot=.3)
    lamp((-.6, -1.8, 1.4), "58d0e8", 60)
    lamp((1.2, -1.4, .8), "58d0e8", 30)


@model(3.0)
def sleeping_wreck():
    base("rustdark", 3.1, "dirtdark")
    put(wreck, 0, 0, z=.05)
    put(lambda: tin_crab(), 1.6, -2.3, rot=.5, k=.5, z=.1)
    put(lambda: worker("cloth", None, "dark"), -1.4, -2.1, rot=.7, k=.72, z=.1)


@model(1.5)
def hot_spring():
    base("snow", 1.9, "snow2")
    for i in range(12):
        a = i * PI / 6
        ball("stonedark" if i % 2 else "stone", (C(a) * 1.2, SN(a) * 1.05, .2), (.36, .3, .27), rot=(i, i, 0), sub=1)
        if i % 2 == 0:
            ball("snow", (C(a) * 1.25, SN(a) * 1.1, .42), (.28, .22, .1), rot=(0, 0, a), sub=1)
    cone("crystalglow", (0, 0, .2), 1.05, 1.05, .1, n=14)
    cone("water", (0, 0, .215), .75, .75, .1, n=12)
    for i, (x, y) in enumerate(((-.4, .2), (.3, .3), (0, -.2))):
        for j in range(3):
            ball("steam", (x + .1 * j, y, .5 + .4 * j), .16 + .09 * j, rot=(i, j, 0), sub=1)
    put(lambda: pine(1.3, snow=True), 1.35, 1.1, z=.1)
    for x, y in ((-1.5, -.8), (1.5, -.7)):
        put(lambda: cap_cluster("grass2", 3), x, y, z=.08, k=.6)


@model(3.0)
def lightning_tree():
    base("grassdark", 1.5, "grass")
    put(lambda: deadtree(3.0, "black", .12, 5), 0, 0, z=.1)
    for x, y, z, k in ((.1, -.1, .5, .8), (.2, -.05, 1.35, .7), (-.35, -.1, .15, .5), (.75, -.1, 1.9, .45), (.35, 0, 2.5, .4)):
        flames(x, y, z, k)
    bolt(.4, .1, 3.0, 5.0, r=.05)
    for i in range(4):
        ball("smoke", (.7 + .15 * i, .3, 2.7 + .4 * i), .22 + .08 * i, sub=1)
    for x, y in ((-.9, -.6), (.9, -.7), (-1.0, .4)):
        put(lambda: stump(.16, "black", "ashgrey"), x, y, z=.1)
    lamp((.2, -1.2, 1.6), "ff7a2a", 60)


@model(2.6)
def shelter_belt():
    """The lee: a hut that kept its trees."""
    base("grass", 2.4, "grassdark")
    put(lambda: hut(1.7, 1.5, 1.0, roof="slate", rh=.9), 0, -.3, z=.1, rot=.1)
    for i, (x, y, t) in enumerate(((-1.5, .9, 2.9), (-.4, 1.3, 3.3), (.8, 1.2, 3.0), (1.7, .6, 2.6), (-1.8, -.1, 2.2))):
        put(lambda: pine(t) if i % 2 else oak(t * .9), x, y, z=.1, rot=i)
    for i in range(20):
        x, y, z = R.uniform(.4, 2.0), R.uniform(.8, 1.6), R.uniform(2.6, 4.0)
        limb("rainline", (x, y, z), (x - .4, y, z - .5), .012, n=3)


run(__file__)
