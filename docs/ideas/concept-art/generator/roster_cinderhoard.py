"""The Cinderhoard's roster: everything build_models.py doesn't make for them. See rosters.py."""

from build_models import C, COLORS, PI, SN, ball, box, circle, cone, disc, flames, limb, model, path, ring, shard, sheet

COLORS.update({"ore": "8a7048", "soil": "6e5542", "coin": "b8923f", "sand": "a8926c", "heap": "94733a"})

# --- People. A kobold is 1.25 high here with its horns, and K makes that metres. Half of 0.5 m is then about 0.35.
K = 0.7


def kobold(top, legs, left, right, sleeves="kobold", horns=True, tail="kobold"):
    """A thin lizard with a long snout, a tail and bent legs. `left` and `right` are where its hands are."""
    for s in (1, -1):
        if legs:
            path(legs, [(0.11 * s, 0.02, 0.44), (0.17 * s, -0.08, 0.27), (0.14 * s, 0.05, 0.12)], 0.085, 0.055)
            box("kobold", (0.14 * s, -0.05, 0.045), (0.14, 0.26, 0.09), top=0.7)
        ball("glow_amber", (0.115 * s, -0.19, 1.07), (0.04, 0.04, 0.04), sub=1)
        if horns:
            path("bone", [(0.1 * s, 0.03, 1.12), (0.17 * s, 0.15, 1.24), (0.16 * s, 0.24, 1.38)], 0.05, 0.0, n=5)
    box(top, (0, 0.02, 0.61), (0.32, 0.25, 0.42), rot=(0.1, 0, 0), top=1.12)
    limb("kobold", (0, 0.0, 0.76), (0, -0.05, 0.95), 0.1, 0.09)
    ball("kobold", (0, -0.05, 1.02), (0.175, 0.19, 0.155))
    box("kobold", (0, -0.25, 0.97), (0.18, 0.24, 0.12), top=0.75)
    box("bone", (0, -0.25, 0.9), (0.14, 0.2, 0.03))
    path(tail, [(0, 0.1, 0.46), (0.03, 0.3, 0.27), (0.12, 0.47, 0.18), (0.26, 0.55, 0.2)], 0.095, 0.015)
    for hand, s in ((left, 1), (right, -1)):
        shoulder = (0.18 * s, 0.0, 0.77)
        elbow = ((shoulder[0] + hand[0]) / 2 + 0.05 * s, hand[1] / 2 + 0.05, (shoulder[2] + hand[2]) / 2 - 0.06)
        path(sleeves, [shoulder, elbow], 0.08 if sleeves != "kobold" else 0.06, 0.06)
        limb("kobold", elbow, hand, 0.052, 0.045)
        ball("kobold", hand, 0.065, sub=1)


@model(1.36 * K)
def cinderhoard_worker():
    kobold("side_color", "brown", (0.27, -0.24, 0.62), (-0.29, -0.2, 0.66), "side_color", horns=False)
    # A miner's hat with a candle on it: the brim is most of what shows from above.
    cone("side_color", (0, -0.05, 1.12), 0.27, 0.25, 0.045, n=10)
    ball("side_color", (0, -0.05, 1.13), (0.19, 0.2, 0.14), sub=2)
    cone("bone", (0, -0.16, 1.27), 0.055, 0.05, 0.13, n=6)
    cone("flameyellow", (0, -0.16, 1.385), 0.04, 0, 0.11, n=5)
    # A box of ore on its back, and a pick.
    box("wood", (0, 0.24, 0.75), (0.36, 0.22, 0.38), top=1.12)
    box("bark", (0, 0.24, 0.93), (0.42, 0.27, 0.05))
    for x, y, r, m in ((-0.1, 0.23, 0.1, "ore"), (0.09, 0.26, 0.11, "stonelight"), (0.0, 0.2, 0.08, "coin")):
        ball(m, (x, y, 0.98), (r, r, r * 0.8), rot=(x, y, r), sub=1)
    limb("woodlight", (-0.29, -0.22, 0.3), (-0.29, -0.2, 1.1), 0.028, n=5)
    path("grey", [(-0.07, -0.2, 0.98), (-0.2, -0.2, 1.08), (-0.36, -0.2, 1.09), (-0.5, -0.2, 1.0)], 0.035, 0.035, n=4)


@model(1.75 * K)
def cinderhoard_spearling():
    kobold("brown", "bark", (0.23, -0.27, 0.62), (-0.29, -0.16, 0.75))
    # A hood of cloth with a crest of scales down its back.
    ball("side_color", (0, 0.0, 1.05), (0.195, 0.2, 0.17))
    for i in range(4):
        cone("side_color", (0, 0.06 + 0.075 * i, 1.24 - 0.09 * i * i * 0.45), 0.075, 0, 0.2, rot=(-0.4 - 0.3 * i, 0, 0), n=4)
    cone("side_color", (0, 0.02, 0.79), 0.24, 0.13, 0.12, n=8)
    # A dragon's scale for a shield, as wide as itself.
    sheet("side_color", (0.04, -0.3, 0.86), (0.23, -0.35, 0.94), (0.42, -0.27, 0.86), (0.4, -0.27, 0.5), (0.23, -0.35, 0.3), (0.06, -0.3, 0.5))
    path("coin", [(0.04, -0.3, 0.86), (0.23, -0.35, 0.94), (0.42, -0.27, 0.86), (0.4, -0.27, 0.5), (0.23, -0.35, 0.3), (0.06, -0.3, 0.5), (0.04, -0.3, 0.86)], 0.026, n=4)
    ball("coin", (0.23, -0.35, 0.65), (0.06, 0.04, 0.07), sub=1)
    # A spear longer than its bearer, its blade flat to the front.
    limb("woodlight", (-0.29, -0.13, 0.12), (-0.29, -0.19, 1.38), 0.027, n=5)
    for s in (1, -1):
        sheet("stonelight" if s > 0 else "grey", (-0.29, -0.215, 1.34), (-0.29 + 0.11 * s, -0.19, 1.44), (-0.29, -0.215, 1.75))
        limb("red", (-0.29, -0.19, 1.33), (-0.29 + 0.07 * s, -0.2, 1.2), 0.03, 0.01, n=4)


@model(1.7 * K)
def cinderhoard_ember_priest():
    # A robe to the ground, open over a pale stole.
    cone("side_color", (0, 0.02, 0.33), 0.32, 0.2, 0.66, n=9)
    kobold("side_color", None, (0.3, -0.26, 0.84), (-0.31, -0.16, 0.78), "side_color", horns=False)
    box("cloth", (0, -0.2, 0.42), (0.13, 0.04, 0.72), rot=(-0.19, 0, 0))
    cone("coin", (0, 0.0, 0.8), 0.25, 0.14, 0.1, n=9)
    # A tall hat between two horns.
    cone("side_color", (0, -0.02, 1.27), 0.165, 0.13, 0.3, rot=(-0.12, 0, 0), n=7)
    cone("side_color", (0, 0.02, 1.49), 0.13, 0.0, 0.17, rot=(-0.12, 0, 0), n=7)
    cone("coin", (0, -0.035, 1.15), 0.18, 0.175, 0.06, rot=(-0.12, 0, 0), n=8)
    path("bone", [(0.13, -0.03, 1.12), (0.27, 0.0, 1.2), (0.28, 0.0, 1.42)], 0.05, 0.0, n=5, mir=True)
    # A dish of embers on a staff, and fire in the other hand, ready to throw.
    limb("bark", (-0.31, -0.13, 0.0), (-0.31, -0.18, 1.28), 0.03, n=5)
    cone("dark", (-0.31, -0.18, 1.32), 0.07, 0.16, 0.12, n=7)
    cone("glow_red", (-0.31, -0.18, 1.385), 0.13, 0.12, 0.02, n=7)
    flames(-0.31, -0.18, 1.38, 0.42)
    flames(0.3, -0.27, 0.86, 0.4)


# --- Bits every kobold building has.
def yard(r, n=8, m="stonedark"):
    """A stone floor with flat sides to the front and the sides, `r` from the middle to each corner."""
    cone(m, (0, 0, 0.06), r, r * 0.97, 0.12, rot=(0, 0, PI / n), n=n)


def lerp(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def canopy(shoulder, wrist, fingers, bones="bone", m="side_color", thick=0.07):
    """A dragon's wing stretched for a roof: skin in the Side's colour between long bones."""
    if shoulder:
        limb(bones, shoulder, wrist, thick * 1.2, thick, n=6)
    ball(bones, wrist, thick * 1.35, sub=1)
    for f in fingers:
        limb(bones, wrist, f, thick * 0.75, thick * 0.3, n=5)
    for a, b in zip(fingers, fingers[1:]):
        sheet(m, wrist, a, lerp(lerp(a, b, 0.5), wrist, 0.14), b)


def spike(x, y, h, r=0.2, lean=(0.0, 0.0), m="dark"):
    """A splinter of black rock."""
    limb(m, (x, y, 0), (x + lean[0], y + lean[1], h), r, 0.02, n=5)


def coins(x, y, z, n, r=0.12):
    for i in range(n):
        cone("coin" if i % 2 else "gold", (x + 0.02 * SN(i * 2.1), y + 0.02 * C(i * 1.7), z + 0.03 + i * 0.055), r, r, 0.05, n=8)


def dragon_head(x, y, z, k, m, jaw=0.5, horn="bone", eye="glow_amber"):
    """It looks to the front, its jaws `jaw` apart. The point given is where skull and jaws meet."""
    box(m, (x, y + 0.05 * k, z + 0.2 * k), (0.62 * k, 0.55 * k, 0.42 * k), top=0.72)
    box(m, (x, y - 0.42 * k, z + 0.13 * k), (0.44 * k, 0.6 * k, 0.24 * k), rot=(0.08, 0, 0), top=0.7)
    box(m, (x, y - 0.36 * k, z - 0.12 * k - 0.24 * k * SN(jaw)), (0.38 * k, 0.62 * k, 0.12 * k), rot=(jaw, 0, 0), top=0.9)
    for s in (1, -1):
        box(m, (x + 0.21 * k * s, y - 0.17 * k, z + 0.35 * k), (0.17 * k, 0.32 * k, 0.1 * k), rot=(0.25, 0, 0.15 * s))
        ball(eye, (x + 0.265 * k * s, y - 0.2 * k, z + 0.25 * k), (0.05 * k, 0.09 * k, 0.055 * k), sub=1)
        ball(m, (x + 0.12 * k * s, y - 0.66 * k, z + 0.24 * k), 0.07 * k, sub=1)
        cone("bone", (x + 0.16 * k * s, y - 0.63 * k, z - 0.05 * k), 0.0, 0.05 * k, 0.19 * k, n=4)
        cone("bone", (x + 0.17 * k * s, y - 0.36 * k, z - 0.04 * k), 0.0, 0.045 * k, 0.14 * k, n=4)
        path(horn, [(x + 0.2 * k * s, y + 0.2 * k, z + 0.36 * k), (x + 0.42 * k * s, y + 0.55 * k, z + 0.6 * k), (x + 0.44 * k * s, y + 0.75 * k, z + 1.0 * k)], 0.1 * k, 0.0, n=6)


# --- Buildings
@model(None)
def cinderhoard_hq():
    """A tower with a dragon carved into it, under its wings. The yard round it is empty: the Hoard lies there."""
    yard(2.05)
    ty = 0.62
    for r1, r2, z, h in ((1.22, 1.14, 0.4, 0.62), (1.08, 0.94, 1.2, 1.1)):
        cone("stone" if z > 1 else "stonedark", (0, ty, z), r1, r2, h, rot=(0, 0, PI / 8), n=8)
    for x, y, t in circle(8, 1.03, PI / 8):
        limb("dark", (x * 1.12, ty + y * 1.12, 0.1), (x * 1.0, ty + y * 1.0, 1.72), 0.1, 0.075, n=5)
    # The roof: scales in rows, the lowest ones largest.
    for z, r, h, m in ((1.98, 1.24, 0.5, "side_color"), (2.36, 0.95, 0.46, "side_color"), (2.7, 0.66, 0.42, "side_color")):
        cone(m, (0, ty, z), r, r * 0.55, h, rot=(0, 0, PI / 8), n=8)
        cone("dark", (0, ty, z - h / 2), r * 1.02, r * 1.02, 0.05, rot=(0, 0, PI / 8), n=8)
    # The fire that must not go out.
    cone("dark", (0, ty, 3.02), 0.24, 0.46, 0.34, n=8)
    cone("glow_red", (0, ty, 3.2), 0.4, 0.38, 0.03, n=8)
    flames(0, ty, 3.18, 1.15)
    # The gate, and the dragon asleep over it: its eyes are shut.
    box("black", (0, -0.42, 0.62), (0.62, 0.2, 1.02))
    for s in (1, -1):
        limb("coin", (0.36 * s, -0.55, 0.1), (0.32 * s, -0.52, 1.2), 0.075, n=6)
        path("stone", [(0.62 * s, -0.35, 1.75), (0.85 * s, -0.72, 1.35), (0.72 * s, -0.78, 0.55)], 0.17, 0.13)
        for i in (-1, 0, 1):
            cone("bone", (0.72 * s + 0.09 * i, -0.9, 0.42), 0.0, 0.05, 0.24, n=4)
    limb("stone", (0, 0.1, 1.85), (0, -0.55, 1.72), 0.36, 0.3, n=8)
    dragon_head(0, -0.62, 1.6, 1.12, "stone", 0.12, eye="dark")
    # Its wings.
    for s in (1, -1):
        canopy((0.62 * s, ty + 0.2, 2.1), (1.02 * s, ty + 0.45, 3.45), [(1.02 * s, ty - 0.35, 2.2), (1.55 * s, ty - 0.45, 2.2), (1.92 * s, ty - 0.1, 2.45), (1.9 * s, ty + 0.5, 2.9)], thick=0.085)
        spike(0.55 * s, 1.72, 1.7, 0.24, (0.12 * s, 0.08))
        spike(1.0 * s, 1.7, 1.15, 0.18, (0.12 * s, 0.05))
    box("stonelight", (0, -1.2, 0.13), (0.7, 1.35, 0.06))
    box("side_color", (0, -1.15, 0.165), (0.42, 1.2, 0.03))


def heap(x, y, r, h, seed=0.0):
    """Gold in a heap on the yard, with coins that slid off it."""
    ball("heap", (x, y, 0.1), (r, r * 0.92, h), rot=(0, 0, seed))
    ball("heap", (x + r * 0.3 * C(seed), y + r * 0.3 * SN(seed), 0.1), (r * 0.72, r * 0.7, h * 0.86), rot=(0, 0, seed + 1), sub=1)
    for i in range(9):
        t, up = seed + i * 2.4, 0.25 + 0.3 * (i % 4)
        p = (x + r * C(up) * C(t), y + r * 0.92 * C(up) * SN(t), 0.11 + h * SN(up))
        out = (C(up) * C(t) / r, C(up) * SN(t) / r, SN(up) / h)  # Away from the slope it lies on.
        d = sum(v * v for v in out) ** 0.5
        limb("coin", p, [p[k] + 0.035 * out[k] / d for k in range(3)], 0.08, n=7)
    for i in range(4):
        t = seed + 0.6 + i * 1.6
        cone("coin" if i % 2 else "gold", (x + r * 1.08 * C(t), y + r * 1.02 * SN(t), 0.135), 0.08, 0.08, 0.03, n=7)


@model(None)
def cinderhoard_hoard_1():
    """The Hoard's six steps lie round cinderhoard_hq, on its origin. Each is what one more level adds."""
    heap(1.02, -1.38, 0.42, 0.3, 0.4)
    coins(1.5, -1.42, 0.12, 4)
    coins(0.68, -1.72, 0.12, 2)
    shard("glow_red", (1.02, -1.45, 0.42), 0.1, 0.34, (0.5, 0.3, 0))


@model(None)
def cinderhoard_hoard_2():
    heap(-1.08, -1.35, 0.5, 0.34, 1.3)
    coins(-1.62, -1.3, 0.12, 5)
    coins(-0.62, -1.7, 0.12, 3)
    # A chest that no longer shuts.
    box("wood", (-1.05, -1.22, 0.52), (0.62, 0.4, 0.34), rot=(0.12, 0, 0.25))
    box("bark", (-1.12, -0.98, 0.84), (0.62, 0.12, 0.42), rot=(-0.35, 0, 0.25))
    ball("coin", (-1.05, -1.22, 0.68), (0.27, 0.16, 0.14), rot=(0, 0, 0.25), sub=1)
    for dx in (-0.2, 0.2):
        box("gold", (-1.05 + dx, -1.22 + dx * 0.25, 0.53), (0.07, 0.43, 0.36), rot=(0.12, 0, 0.25))


@model(None)
def cinderhoard_hoard_3():
    heap(1.45, -0.42, 0.44, 0.62, 2.2)
    heap(1.2, -0.85, 0.36, 0.34, 0.2)
    # The sword of someone who came to take it.
    limb("grey", (1.5, -0.45, 0.45), (1.68, -0.5, 1.4), 0.055, 0.05, n=4)
    limb("wine", (1.68, -0.5, 1.42), (1.73, -0.515, 1.68), 0.04, n=5)
    ball("gold", (1.735, -0.517, 1.71), 0.06, sub=1)
    limb("gold", (1.46, -0.5, 1.36), (1.9, -0.5, 1.45), 0.045, n=4)
    shard("glow_blue", (1.24, -0.95, 0.46), 0.1, 0.36, (0.4, -0.3, 0))


@model(None)
def cinderhoard_hoard_4():
    heap(-1.41, -0.42, 0.46, 0.68, 0.9)
    heap(-1.32, -0.88, 0.34, 0.42, 2.0)
    # A goblet a giant drank from, and a skull that wears a crown.
    cone("gold", (-1.6, -0.36, 0.86), 0.15, 0.07, 0.1, n=8)
    cone("gold", (-1.6, -0.36, 1.0), 0.05, 0.05, 0.2, n=6)
    cone("gold", (-1.6, -0.36, 1.22), 0.1, 0.24, 0.28, n=8)
    cone("wine", (-1.6, -0.36, 1.365), 0.19, 0.19, 0.02, n=8)
    ball("bone", (-1.3, -0.95, 0.58), (0.17, 0.17, 0.16), sub=1)
    box("bone", (-1.3, -1.07, 0.47), (0.15, 0.12, 0.12))
    for s in (1, -1):
        ball("black", (-1.3 + 0.07 * s, -1.1, 0.59), 0.045, sub=1)
    for x, y, t in circle(5, 0.14, PI / 2):
        cone("gold", (-1.3 + x, -0.93 + y, 0.76), 0.055, 0, 0.17, n=4)
    ring("gold", (-1.3, -0.93, 0.69), 0.14, 0.028, n=8)


@model(None)
def cinderhoard_hoard_5():
    """Columns of coins at the back, tall enough to show beside the tower."""
    for s in (1, -1):
        heap(1.46 * s, 0.4, 0.42, 0.85, s)
        for i, (x, y, h) in enumerate(((1.42, 1.1, 1.75), (1.74, 0.95, 1.35), (1.72, 1.32, 1.0))):
            for j in range(5):
                cone("coin" if (i + j) % 2 else "gold", (x * s + 0.025 * SN(j * 2.0 + i), y, 0.12 + h * (j + 0.5) / 5), 0.17, 0.17, h / 5 * 0.96, n=8)
    shard("glow_violet", (1.52, 0.3, 0.95), 0.12, 0.45, (0.2, 0.25, 0))
    shard("glow_green", (-1.52, 0.3, 0.95), 0.12, 0.45, (0.2, -0.25, 0))


@model(None)
def cinderhoard_hoard_6():
    """The carved dragon gets a crown, and the gold runs over the edge of the yard."""
    for x, y, t in circle(7, 0.36, PI / 2):
        limb("coin", (x, -0.52 + y, 1.98), (x * 1.2, -0.52 + y * 1.2, 2.46), 0.13, 0.03, n=4)
        ball("glow_red" if x > 0 else "glow_blue", (x * 1.2, -0.52 + y * 1.2, 2.45), 0.055, sub=1)
    ring("coin", (0, -0.52, 2.02), 0.36, 0.1, n=10)
    for s in (1, -1):
        heap(1.5 * s, -1.42, 0.36, 0.7, 1.5 * s)
        heap(0.72 * s, -1.02, 0.32, 0.55, s)
        coins(0.52 * s, -1.6, 0.12, 7, 0.13)
        coins(1.15 * s, -1.8, 0.12, 5, 0.12)
    limb("gold", (1.5, -1.42, 0.7), (1.5, -1.42, 1.0), 0.05, n=6)
    ball("gold", (1.5, -1.42, 1.12), 0.17)
    ring("bone", (1.5, -1.42, 1.12), 0.21, 0.025, (0.5, 0.3, 0), 10)
    shard("glow_violet", (-1.5, -1.45, 0.9), 0.17, 0.6, (0.15, -0.2, 0), 6)


def hole(x, y, r, turn=0.0, z=0.0, eyes=True):
    """A round way in, `turn` from the front, with a rim of stones and somebody at home."""
    c, s = C(turn), SN(turn)

    def at(a, d, up):
        return x + a * c + d * s, y + a * s - d * c, z + up

    limb("soil", at(0, -0.35, r * 0.85), at(0, 0.05, r * 0.85), r * 1.22, r * 1.12, n=9)
    limb("black", at(0, 0.0, r * 0.85), at(0, 0.07, r * 0.85), r * 0.95, n=9)
    for i in range(8):
        t = -0.35 + i * (PI + 0.7) / 7
        ball("stonelight" if i % 2 else "stone", at(r * 1.08 * C(t), 0.06, r * (0.85 + 1.08 * SN(t))), (r * 0.26,) * 3, rot=(t, i, 0), sub=1)
    if eyes:
        for e in (1, -1):
            ball("glow_amber", at(0.13 * r * 2 * e / 2 * 1.6, 0.09, r * 0.95), (r * 0.12,) * 3, sub=1)


@model(None)
def cinderhoard_warren_hole():
    """A hill of dug earth, all doors."""
    yard(1.48, 9, "soil")
    ball("soil", (-0.05, 0.3, 0.1), (1.18, 1.0, 1.25), rot=(0, 0, 0.4))
    ball("moss", (0.0, 0.42, 0.42), (0.98, 0.84, 1.03), rot=(0, 0, 0.9))
    hole(-0.12, -0.62, 0.46, 0.0, 0.08)
    hole(0.88, -0.2, 0.31, 0.75, 0.1)
    hole(-0.92, -0.05, 0.27, -0.8, 0.42)
    # A wing over the front door.
    canopy(None, (-0.12, 0.05, 1.62), [(-0.98, -0.62, 0.98), (-0.55, -0.98, 1.08), (-0.12, -1.1, 1.14), (0.31, -0.98, 1.08), (0.74, -0.62, 0.98)])
    # A chimney of pots, and a hole at the top for the smoke.
    for i in range(3):
        cone("clay" if i % 2 else "claydark", (0.42, 0.62, 1.32 + i * 0.26), 0.21 - i * 0.02, 0.17 - i * 0.02, 0.28, n=8)
    cone("black", (0.42, 0.62, 1.985), 0.1, 0.1, 0.02, n=8)
    canopy(None, (-0.62, 0.55, 1.6), [(-1.15, 0.05, 0.98), (-1.32, 0.45, 1.0), (-1.15, 0.9, 1.0)], thick=0.055)
    # What was dug out, and what it was dug out with.
    ball("soil", (1.05, -0.82, 0.12), (0.3, 0.26, 0.26), sub=1)
    limb("woodlight", (0.98, -0.95, 0.2), (0.78, -0.75, 0.95), 0.03, n=5)
    box("grey", (1.0, -0.97, 0.22), (0.2, 0.06, 0.26), rot=(0.25, 0.25, 0))
    coins(-0.78, -0.95, 0.1, 3, 0.1)
    for x, y, r in ((-1.12, -0.62, 0.15), (0.45, -1.15, 0.12)):
        ball("stone", (x, y, 0.14), r, rot=(x, y, r), sub=1)


@model(None)
def cinderhoard_drill_cave():
    """A cave like open jaws at the back of a yard, where four at a time learn which end is the sharp one."""
    yard(2.05)
    # The rock: two arms of it round the yard.
    for x, y, r, h in ((0, 1.25, 0.95, 1.9), (0.95, 1.2, 0.72, 1.55), (-0.95, 1.2, 0.72, 1.65), (1.5, 0.62, 0.42, 1.05), (-1.5, 0.62, 0.42, 1.15), (1.6, 0.0, 0.3, 0.65), (-1.6, 0.0, 0.3, 0.7)):
        ball("stonedark" if abs(x) == 0.95 else "stone", (x, y, 0.1), (r, min(r, 1.9 - y), h), rot=(0, 0, x), sub=1)
    for x, y, h in ((0.55, 1.6, 2.35), (-0.5, 1.6, 2.6), (1.25, 1.5, 1.9), (-1.3, 1.5, 2.0)):
        spike(x, y, h, 0.24, (x * 0.12, 0.08))
    # The jaws.
    limb("black", (0, 0.75, 0.68), (0, 0.36, 0.62), 0.66, 0.72, n=9)
    for i in range(6):
        t = 0.3 + i * (PI - 0.6) / 5
        x, z = 0.76 * C(t), 0.62 + 0.76 * SN(t)
        limb("bone", (x, 0.34, z), (x * 0.62, 0.2, z - 0.32), 0.1, 0.0, n=5)
    for s in (1, -1):
        ball("glow_amber", (0.3 * s, 0.32, 1.62), (0.13, 0.08, 0.09), sub=1)
        path("bone", [(0.52 * s, 0.6, 1.6), (0.95 * s, 0.4, 2.05), (0.88 * s, 0.2, 2.6)], 0.15, 0.0, n=6)
        canopy(None, (0.98 * s, 1.1, 2.5), [(0.62 * s, 0.35, 1.7), (1.15 * s, 0.1, 1.62), (1.65 * s, 0.25, 1.6), (1.92 * s, 0.75, 1.75)])
    # The yard, with a place for each of the four.
    cone("sand", (0, -0.78, 0.13), 1.22, 1.2, 0.05, n=12)
    for x in (0.42, -0.42):
        for y in (-0.42, -1.14):
            ring("side_color", (x, y, 0.165), 0.25, 0.045, n=10)
            cone("coin", (x, y, 0.17), 0.09, 0.09, 0.02, n=6)
    # Straw knights to practise on.
    for s in (1, -1):
        x = 1.5 * s
        limb("bark", (x, -0.68, 0.1), (x, -0.68, 1.12), 0.05, n=5)
        limb("cloth", (x, -0.68, 0.42), (x, -0.68, 0.92), 0.17, 0.21, n=7)
        limb("wood", (x - 0.36, -0.68, 0.84), (x + 0.36, -0.68, 0.84), 0.045, n=5)
        cone("grey", (x, -0.68, 1.12), 0.17, 0.1, 0.26, n=7)
        limb("woodlight", (x - 0.1 * s, -1.25, 0.75), (x, -0.62, 0.68), 0.025, n=4)
    # Spears leaning on the rock, for whoever comes next.
    for s in (1, -1):
        for i in range(3):
            x = (1.02 + i * 0.15) * s
            limb("woodlight", (x, 0.0, 0.12), (x + 0.05 * s, 0.32, 1.1), 0.024, n=4)
            limb("stonelight", (x + 0.05 * s, 0.32, 1.1), (x + 0.065 * s, 0.42, 1.4), 0.07, 0.0, n=4)


@model(None)
def cinderhoard_melting_pit():
    """A cauldron as wide as a house, full of melted metal. It is what shows from above."""
    yard(2.05)
    px, py = -0.3, 0.42
    # The fire under it.
    cone("dark", (px, py, 0.3), 1.12, 1.0, 0.4, n=10)
    cone("glow_red", (px, py, 0.42), 1.05, 1.05, 0.2, n=10)
    for x, y, t in circle(6, 1.12, -PI / 2):
        box("stone", (px + x, py + y, 0.42), (0.34, 0.42, 0.7), rot=(0, 0, t), top=0.85)
        if y < 0.5:
            flames(px + 1.12 * C(t + PI / 6), py + 1.12 * SN(t + PI / 6), 0.12, 0.42)
    # The cauldron.
    cone("dark", (px, py, 1.0), 0.72, 1.22, 0.75, n=12)
    cone("dark", (px, py, 1.45), 1.22, 1.16, 0.18, n=12)
    ring("side_color", (px, py, 1.55), 1.16, 0.1, n=12)
    cone("glow_amber", (px, py, 1.555), 1.05, 1.05, 0.03, n=12)
    for x, y, r in ((0.35, 0.3, 0.26), (-0.42, -0.1, 0.32), (0.2, -0.5, 0.2), (-0.15, 0.62, 0.2)):  # The crust.
        cone("rust", (px + x, py + y, 1.575), r, r * 0.9, 0.02, n=6)
    for s in (1, -1):
        ring("bone", (px + 1.25 * s, py, 1.3), 0.17, 0.05, (0, PI / 2, 0), 8)
    # A dragon's head for a spout, and the metal running down to the moulds.
    dragon_head(px + 0.35, py - 1.22, 1.32, 0.62, "dark", 0.3)
    fx = px + 0.35
    path("glow_amber", [(fx, py - 1.48, 1.18), (fx, py - 1.72, 1.02), (fx, py - 1.76, 0.24)], 0.06, 0.05, n=5)
    box("stone", (0.42, -1.45, 0.2), (1.25, 0.6, 0.2))
    box("glow_amber", (0.42, -1.36, 0.305), (1.1, 0.07, 0.02))
    for i in range(4):
        box("glow_amber" if i < 2 else "stonelight", (0.02 + i * 0.27, -1.56, 0.31), (0.17, 0.26, 0.04))
    # A crane, a wing over it, and ore waiting.
    limb("bark", (1.42, 0.8, 0.1), (1.42, 0.8, 2.55), 0.1, 0.085)
    limb("wood", (1.55, 0.85, 2.4), (0.15, 0.42, 2.62), 0.07, n=5)
    limb("wood", (1.42, 0.8, 1.75), (0.95, 0.66, 2.45), 0.05, n=5)
    limb("grey", (0.22, 0.44, 2.6), (0.22, 0.44, 2.18), 0.025, n=4)
    cone("grey", (0.22, 0.44, 2.05), 0.13, 0.2, 0.24, n=8)
    canopy(None, (1.42, 0.8, 2.5), [(1.0, -0.15, 1.6), (1.45, -0.3, 1.55), (1.9, -0.05, 1.6), (1.92, 0.75, 1.75), (1.8, 1.45, 1.7), (1.25, 1.65, 1.7)])
    for x, y, r, m in ((1.42, -0.62, 0.3, "ore"), (1.7, -0.88, 0.2, "stone"), (1.3, -0.98, 0.2, "ore"), (1.68, -0.38, 0.2, "ore")):
        ball(m, (x, y, 0.1 + r * 0.6), (r, r, r * 0.85), rot=(x, y, r), sub=1)
    for y, z in ((-0.72, 0.22), (-1.0, 0.22), (-0.86, 0.45)):
        limb("wood", (-1.72, y, z), (-1.15, y - 0.12, z), 0.12, n=7)
        limb("woodlight", (-1.15, y - 0.12, z), (-1.13, y - 0.124, z), 0.09, n=7)


@model(None)
def cinderhoard_ember_shrine():
    """Four steps up to an ember as large as a kobold, held in a dragon's claw."""
    yard(2.05)
    for i, m in enumerate(("stone", "stonelight", "stone")):
        half = 2.9 - i * 0.68
        box(m, (0, 0.2, 0.24 + i * 0.3), (half, half, 0.3), top=0.97)
    # A carpet up the front and one down each side.
    for i in range(3):
        y = 0.2 - (2.9 - i * 0.68) / 2
        box("side_color", (0, y + 0.18, 0.4 + i * 0.3), (0.72, 0.4, 0.03))
        box("side_color", (0, y - 0.015, 0.25 + i * 0.3), (0.72, 0.05, 0.3))
        for s in (1, -1):
            x = s * (2.9 - i * 0.68) / 2
            box("side_color", (x - 0.18 * s, 0.2, 0.4 + i * 0.3), (0.4, 0.62, 0.03))
            box("side_color", (x + 0.015 * s, 0.2, 0.25 + i * 0.3), (0.05, 0.62, 0.3))
    # The claw and what it holds.
    cone("dark", (0, 0.2, 1.05), 0.6, 0.4, 0.16, n=8)
    for x, y, t in circle(5, 1.0, -PI / 2 + PI / 5):
        path("stonedark", [(0.3 * x, 0.2 + 0.3 * y, 1.1), (0.72 * x, 0.2 + 0.72 * y, 1.42), (0.7 * x, 0.2 + 0.7 * y, 1.95)], 0.13, 0.11)
        limb("bone", (0.7 * x, 0.2 + 0.7 * y, 1.95), (0.3 * x, 0.2 + 0.3 * y, 2.35), 0.115, 0.0, n=6)
    ball("glow_red", (0, 0.2, 1.72), (0.5, 0.5, 0.52), sub=1)
    ball("flame", (0, 0.2, 1.75), (0.44, 0.44, 0.5), rot=(0.5, 0.3, 0.6), sub=1)
    flames(0, 0.25, 2.05, 0.85)
    # Banners behind, and a dish of fire at each corner.
    for s in (1, -1):
        limb("bark", (1.2 * s, 1.62, 0.1), (1.2 * s, 1.62, 2.9), 0.07)
        limb("bark", (0.78 * s, 1.6, 2.75), (1.62 * s, 1.6, 2.75), 0.045, n=5)
        path("bone", [(1.2 * s, 1.62, 2.85), (1.42 * s, 1.6, 3.0), (1.45 * s, 1.55, 3.25)], 0.06, 0.0, n=5)
        sheet("side_color", (0.86 * s, 1.55, 2.75), (1.54 * s, 1.55, 2.75), (1.54 * s, 1.3, 1.75), (1.2 * s, 1.24, 1.5), (0.86 * s, 1.3, 1.75))
        for y in (-1.4, 1.0):
            x = 1.62 * s if y > 0 else 1.45 * s
            cone("dark", (x, y, 0.35), 0.1, 0.07, 0.5, n=6)
            cone("dark", (x, y, 0.66), 0.09, 0.22, 0.16, n=7)
            cone("glow_red", (x, y, 0.745), 0.18, 0.17, 0.02, n=7)
            flames(x, y, 0.73, 0.4)
    # What was brought: coins, and wood to burn.
    coins(0.82, -1.62, 0.12, 3, 0.12)
    coins(-0.75, -1.66, 0.12, 5, 0.12)
    for x, z in ((-1.62, 0.2), (-1.8, 0.2), (-1.71, 0.36)):
        limb("wood", (x, -0.25, z), (x, 0.55, z), 0.085, n=6)


@model(None)
def cinderhoard_ember_spitter():
    """A bronze dragon's head on a pillar of rock. The head is all that lies above 1.4, and turns."""
    yard(1.02)
    cone("stonedark", (0, 0, 0.6), 0.72, 0.5, 1.0, n=7)
    for i, (x, y, t) in enumerate(circle(6, 0.7, 0.3)):
        spike(x, y, 0.75 + 0.3 * (i % 2), 0.17, (-0.1 * x, -0.1 * y))
    cone("dark", (0, 0, 1.15), 0.52, 0.62, 0.2, n=8)
    ring("side_color", (0, 0, 1.24), 0.64, 0.1, n=10)
    cone("dark", (0, 0, 1.28), 0.58, 0.58, 0.06, n=10)
    # Embers to spit.
    cone("dark", (0.55, -0.66, 0.24), 0.17, 0.25, 0.26, n=7)
    for x, y in ((0.48, -0.7), (0.63, -0.62), (0.57, -0.76), (0.52, -0.58)):
        ball("glow_red" if x > 0.55 else "flame", (x, y, 0.38), 0.08, rot=(x * 9, y, 0), sub=1)
    # The head, on a short neck, and its frill.
    cone("dark", (0, 0, 1.5), 0.34, 0.3, 0.16, n=8)
    limb("rust", (0, 0.12, 1.55), (0, 0.02, 1.98), 0.32, 0.28, n=8)
    dragon_head(0, -0.05, 1.98, 0.98, "rust", 0.5)
    box("glow_red", (0, -0.36, 1.93), (0.28, 0.5, 0.05), rot=(0.25, 0, 0))
    flames(0, -0.62, 1.85, 0.28)
    crest = [(0.24, 0.05, 2.36), (0.78, 0.2, 2.32), (0.7, 0.34, 2.02), (0.72, 0.38, 1.76), (0.26, 0.2, 1.7)]
    for s in (1, -1):
        for a, b in zip(crest, crest[1:]):
            sheet("side_color", (0.1 * s, 0.24, 2.05), (a[0] * s, a[1], a[2]), (b[0] * s, b[1], b[2]))
    for i in range(3):
        cone("side_color", (0, -0.12 + i * 0.17, 2.46 - i * 0.05), 0.1, 0, 0.3, rot=(-0.35 - i * 0.3, 0, 0), n=4)


def station(turn=1):
    """What the three Resource Stations share: a yard with a wing for a roof, on two horns."""
    yard(1.52)
    x0 = -0.42 * turn
    for s in (1, -1):
        path("bone", [(x0 + 0.74 * s, 0.1, 0.05), (x0 + 0.92 * s, 0.0, 0.75), (x0 + 0.6 * s, 0.1, 1.42)], 0.12, 0.05)
    spike(x0 - 0.1, 1.15, 2.2, 0.27, (0.0, -0.12))
    spike(x0 + 0.4, 1.2, 1.3, 0.2, (0.08, 0.0))
    spike(x0 - 0.62, 1.1, 1.45, 0.2, (-0.05, 0.0))
    canopy(None, (x0 - 0.1, 0.98, 2.05), [(x0 - 0.92, 0.85, 1.25), (x0 - 0.8, 0.12, 1.22), (x0 - 0.28, -0.2, 1.3), (x0 + 0.26, -0.2, 1.3), (x0 + 0.8, 0.12, 1.22), (x0 + 0.92, 0.85, 1.25)], thick=0.075)
    box("wood", (x0, 0.62, 0.34), (1.0, 0.42, 0.42))
    box("coin", (x0, 0.4, 0.4), (0.14, 0.04, 0.16))


@model(None)
def cinderhoard_wood_station():
    station()
    for x, y, z in ((0.72, 0.62, 0.3), (1.08, 0.62, 0.3), (0.9, 0.62, 0.61)):
        limb("bark", (x, y - 0.55, z), (x, y + 0.5, z), 0.18, n=8)
        limb("woodlight", (x, y - 0.57, z), (x, y - 0.545, z), 0.145, n=8)
    # A trunk charred through: kobolds don't own a saw.
    limb("bark", (-0.75, -0.72, 0.36), (0.12, -0.72, 0.36), 0.2, n=8)
    limb("black", (0.1, -0.72, 0.36), (0.24, -0.72, 0.36), 0.2, 0.13, n=8)
    limb("black", (0.4, -0.72, 0.36), (0.54, -0.72, 0.36), 0.13, 0.2, n=8)
    limb("bark", (0.52, -0.72, 0.36), (1.1, -0.72, 0.36), 0.2, n=8)
    limb("woodlight", (1.1, -0.72, 0.36), (1.12, -0.72, 0.36), 0.16, n=8)
    limb("woodlight", (-0.77, -0.72, 0.36), (-0.75, -0.72, 0.36), 0.16, n=8)
    flames(0.32, -0.7, 0.1, 0.62)
    for x, y, r in ((-0.35, -1.12, 0.4), (0.72, -1.15, -0.3), (-0.95, -0.35, 1.1)):
        box("woodlight", (x, y, 0.15), (0.32, 0.12, 0.06), rot=(0, 0, r))


@model(None)
def cinderhoard_ore_station():
    station()
    # A mine cart of ore on its rails, and a boulder they are nearly through.
    for x in (0.36, 0.84):
        limb("grey", (x, -1.3, 0.15), (x, 0.1, 0.15), 0.03, n=4)
    for y in (-1.15, -0.8, -0.45, -0.1):
        box("wood", (0.6, y, 0.13), (0.72, 0.1, 0.05))
    box("wood", (0.6, -0.72, 0.48), (0.56, 0.74, 0.36), top=1.22)
    for z, k in ((0.35, 1.04), (0.6, 1.2)):
        box("side_color", (0.6, -0.72, z), (0.58 * k, 0.76 * k, 0.07))
    for s in (1, -1):
        for y in (-0.95, -0.49):
            limb("dark", (0.6 + 0.26 * s, y, 0.27), (0.6 + 0.33 * s, y, 0.27), 0.13, n=8)
    for x, y, r, m in ((0.48, -0.92, 0.2, "ore"), (0.74, -0.66, 0.22, "ore"), (0.46, -0.55, 0.17, "stonelight"), (0.72, -0.98, 0.15, "ore")):
        ball(m, (x, y, 0.72), (r, r, r * 0.85), rot=(y, x, r), sub=1)
    ball("stone", (0.92, 0.72, 0.42), (0.46, 0.5, 0.6), rot=(0.2, 0.3, 0.5), sub=1)
    for x, y, z, r in ((0.68, 0.36, 0.5, 0.15), (0.95, 0.28, 0.36, 0.17), (0.9, 0.42, 0.78, 0.15)):
        ball("ore", (x, y, z), r, rot=(x, y, z), sub=1)
    limb("woodlight", (-0.55, -0.95, 0.12), (-0.62, -0.55, 0.92), 0.032, n=5)
    path("grey", [(-0.95, -0.62, 0.78), (-0.74, -0.57, 0.93), (-0.5, -0.55, 0.94), (-0.28, -0.6, 0.82)], 0.045, n=4)
    for x, y, r, m in ((-0.95, -0.72, 0.17, "ore"), (-0.2, -1.05, 0.15, "stone")):
        ball(m, (x, y, 0.1 + r * 0.6), (r, r, r * 0.8), rot=(x, y, 0), sub=1)


@model(None)
def cinderhoard_crystal_station():
    station()
    # Crystals kept like eggs in a nest.
    for i in range(12):
        t = i * 2 * PI / 12
        limb("bark" if i % 2 else "wood", (0.55 + 0.52 * C(t), -0.55 + 0.52 * SN(t), 0.22 + 0.1 * (i % 2)), (0.55 + 0.52 * C(t + 0.95), -0.55 + 0.52 * SN(t + 0.95), 0.36 - 0.1 * (i % 2)), 0.085, 0.05, n=5)
    cone("bark", (0.55, -0.55, 0.2), 0.5, 0.52, 0.2, n=10)
    for x, y, h, r, a, b, m in ((0.55, -0.52, 1.05, 0.2, 0, 0, "glow_violet"), (0.8, -0.48, 0.75, 0.15, 0, 0.4, "purple"), (0.3, -0.48, 0.8, 0.15, 0.1, -0.4, "purple"),
                                (0.62, -0.78, 0.6, 0.13, 0.45, 0.1, "glow_violet"), (0.45, -0.3, 0.7, 0.13, -0.35, 0, "purple")):
        shard(m, (x, y, 0.5), r, h, (a, b, 0.3))
    # A lens on a stand to look for flaws with, and one that failed.
    ring("side_color", (0.98, 0.42, 1.0), 0.27, 0.045, (0.7, 0, 0), 10)
    limb("coin", (0.98, 0.5, 0.1), (0.98, 0.6, 0.85), 0.04, n=5)
    for x, y, h, b in ((-0.78, -0.72, 0.5, -0.3), (-0.55, -0.92, 0.36, 0.4), (-0.98, -0.45, 0.3, -0.2)):
        shard("purple", (x, y, 0.2), 0.11, h, (0.2, b, 0))


# --- What the Heroes' abilities leave in the world. No Side owns them, so they have no colour of one.
@model(None)
def cinderhoard_spike_trap():
    """Skitch's Trapwork: a pit full of spikes under a few sticks, with a coin for bait."""
    cone("soil", (0, 0, 0.03), 0.72, 0.64, 0.06, n=11)
    cone("black", (0, 0, 0.062), 0.56, 0.56, 0.01, n=11)
    for i, (x, y, t) in enumerate(circle(9, 0.62, 0.2)):
        ball("stone" if i % 3 else "soil", (x, y, 0.06), (0.1, 0.12, 0.07), rot=(0, 0, t), sub=1)
    for x, y, h in ((0.0, 0.24, 0.42), (0.27, 0.1, 0.36), (-0.28, 0.12, 0.38), (0.2, -0.22, 0.34), (-0.17, -0.24, 0.36), (0.02, -0.02, 0.44), (-0.4, -0.12, 0.3), (0.4, -0.12, 0.3)):
        limb("bone", (x, y, 0.05), (x * 0.92, y * 0.92, h), 0.055, 0.0, n=5)
    for a, b in (((-0.66, 0.36), (0.3, 0.52)), ((-0.62, -0.32), (-0.05, 0.62)), ((0.12, -0.66), (0.64, 0.22)), ((-0.5, -0.46), (0.52, -0.42))):
        limb("wood", (*a, 0.11), (*b, 0.13), 0.032, 0.022, n=5)
    cone("coin", (0.1, -0.5, 0.17), 0.09, 0.09, 0.03, rot=(0.3, 0.1, 0), n=8)


@model(None)
def cinderhoard_burning_ground():
    """Vexarra's Dragonfire: 1.5 m wide and 8 m long from front to back, its middle at the origin."""
    for i in range(9):  # Scorched ground, in patches that overlap.
        y = -3.28 + i * 0.82
        cone("black" if i % 2 else "dark", (0, y, 0.012 + 0.004 * (i % 2)), 0.72 - 0.04 * (i % 3), 0.68 - 0.04 * (i % 3), 0.02, rot=(0, 0, i), n=9)
    crack = [(0.3 * SN(i * 2.2), -3.75 + i * 0.39, 0.03) for i in range(20)]
    for i, (a, b) in enumerate(zip(crack, crack[1:])):
        limb("glow_red", a, b, 0.04, 0.03, n=4)
        limb("glow_red", b, (b[0] + (0.3 if i % 2 else -0.3), b[1] + 0.22, 0.025), 0.03, 0.008, n=4)
    for i in range(15):
        flames(0.45 * SN(i * 2.4), -3.55 + i * 0.505, 0.0, 0.42 + 0.2 * (i * 7 % 4) / 3)
