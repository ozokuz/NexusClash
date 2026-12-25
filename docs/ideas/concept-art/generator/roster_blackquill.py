"""The Blackquill's roster: everything build_models.py doesn't make for them. See rosters.py."""

import bmesh
from build_models import C, COLORS, PI, SN, ball, bpy, box, cone, disc, gearwheel, limb, mat, model, path, prism, ring, shard, sheet

COLORS["ore"] = "8a7048"
COLORS["beak"] = "b98a35"


# --- People. A crow is about 1.45 high here, and @model scales it. Half of 0.5 m is then about 0.4.
def crow(coat, left, right, sleeves="feather", lean=0.0, belly="featherlight"):
    """A crow in a coat. `left` and `right` are its wingtips, which it uses as hands; `lean` moves its head forward."""
    for s in (1, -1):
        limb("beak", (0.11 * s, 0.03, 0.4), (0.14 * s, 0.0, 0.05), 0.038, n=5)
        box("beak", (0.14 * s, -0.06, 0.03), (0.17, 0.29, 0.06), top=0.7)
    ball("feather", (0, 0.04, 0.6), (0.27, 0.27, 0.36), rot=(lean, 0, 0))
    ball(belly, (0, -0.07, 0.56), (0.21, 0.21, 0.29), rot=(lean, 0, 0))
    cone(coat, (0, 0.03 - lean * 0.12, 0.79), 0.32, 0.17, 0.3, rot=(lean, 0, 0), n=9)
    for i in (-1, 0, 1):
        limb("feather", (0.05 * i, 0.2, 0.52), (0.13 * i, 0.5, 0.3), 0.075, 0.035, n=4)
    hy, hz = -0.05 - lean * 0.3, 1.13 - lean * 0.1
    ball("feather", (0, hy, hz), (0.2, 0.2, 0.19))
    limb("beak", (0, hy - 0.14, hz - 0.01), (0, hy - 0.45, hz - 0.1), 0.085, 0.012, n=5)
    for s in (1, -1):
        ball("bone", (0.1 * s, hy - 0.155, hz + 0.055), (0.05, 0.035, 0.05), sub=1)
        ball("black", (0.105 * s, hy - 0.185, hz + 0.055), (0.026, 0.02, 0.028), sub=1)
    for hand, s in ((left, 1), (right, -1)):
        shoulder = (0.21 * s, 0.02 - lean * 0.15, 0.84)
        elbow = ((shoulder[0] + hand[0]) / 2 + 0.07 * s, hand[1] / 2 + 0.05, (shoulder[2] + hand[2]) / 2 - 0.05)
        limb(sleeves, shoulder, elbow, 0.095, 0.085)
        ball(sleeves, elbow, 0.085, sub=1)
        limb("feather", elbow, hand, 0.075, 0.055)
        for i in range(2):  # Feathers that hang from the arm.
            limb("feather", elbow, (elbow[0] + 0.03 * s, elbow[1] + 0.1 + 0.07 * i, elbow[2] - 0.27 + 0.06 * i), 0.06, 0.015, n=4)
    return hy, hz


def headscarf(hy, hz, m="side_color"):
    ball(m, (0, hy + 0.015, hz + 0.055), (0.218, 0.212, 0.16))
    for s in (1, -1):
        limb(m, (0.01 * s, hy + 0.18, hz + 0.05), (0.1 * s, hy + 0.36, hz - 0.06), 0.05, 0.02, n=4)


@model(0.93)
def blackquill_worker():
    hy, hz = crow("side_color", (0.3, -0.24, 0.6), (-0.32, -0.2, 0.68), sleeves="side_color")
    # A flat straw hat with a band.
    cone("cloth", (0, hy + 0.02, hz + 0.13), 0.31, 0.29, 0.04, n=10)
    cone("side_color", (0, hy + 0.02, hz + 0.18), 0.19, 0.19, 0.07, n=10)
    cone("cloth", (0, hy + 0.02, hz + 0.24), 0.185, 0.16, 0.08, n=10)
    box("brown", (0, -0.27, 0.52), (0.26, 0.04, 0.34), rot=(-0.05, 0, 0))
    # A crate on the back, strapped shut, as wide as its bearer.
    box("woodlight", (0, 0.3, 0.86), (0.48, 0.32, 0.42), rot=(0.08, 0, 0))
    for x in (-0.16, 0.16):
        box("bark", (x, 0.3, 0.86), (0.06, 0.345, 0.445), rot=(0.08, 0, 0))
    box("side_color", (0, 0.295, 1.08), (0.2, 0.2, 0.02), rot=(0.08, 0, 0))
    # A crowbar.
    path("grey", [(-0.32, -0.22, 0.3), (-0.32, -0.21, 0.98), (-0.27, -0.23, 1.08), (-0.17, -0.25, 1.06)], 0.032, 0.026, n=5)


def pilferer(left, right, lean):
    hy, hz = crow("side_color", left, right, lean=lean)
    # A hood with its point hanging back, and a cloak that ends in rags.
    ball("side_color", (0, hy + 0.035, hz + 0.045), (0.232, 0.215, 0.2))
    limb("side_color", (0, hy + 0.12, hz + 0.12), (0, hy + 0.42, hz + 0.13), 0.13, 0.015, n=6)
    box("black", (0, hy - 0.165, hz + 0.05), (0.32, 0.06, 0.09))
    for s in (1, -1):
        ball("bone", (0.085 * s, hy - 0.2, hz + 0.055), (0.04, 0.025, 0.035), sub=1)
    return hy, hz


@model(0.82)
def blackquill_pilferer():
    pilferer((0.33, -0.3, 0.72), (-0.34, -0.26, 0.8), 0.35)
    loft("side_color", [[(-0.25, 0.1, 0.88), (0.25, 0.1, 0.88), (0.25, 0.16, 0.9), (-0.25, 0.16, 0.9)],
                        [(-0.33, 0.26, 0.36), (0.33, 0.26, 0.36), (0.33, 0.31, 0.36), (-0.33, 0.31, 0.36)]])
    # An empty sack over the arm, and a ring of keys that aren't its own.
    sheet("cloth", (0.21, -0.3, 0.78), (0.46, -0.3, 0.78), (0.44, -0.36, 0.42), (0.34, -0.4, 0.36), (0.22, -0.36, 0.44))
    limb("cloth", (0.2, -0.3, 0.77), (0.47, -0.3, 0.77), 0.035, n=5)
    ring("gold", (-0.34, -0.33, 0.76), 0.095, 0.02, (0.9, 0, 0), 9)
    for i in (-1, 0, 1):
        box("gold", (-0.34 + 0.07 * i, -0.39, 0.62), (0.035, 0.03, 0.15), rot=(0, 0.35 * i, 0))


@model(0.98)
def blackquill_pilferer_sack():
    """The Pilferer on its way home, bent under what it took."""
    pilferer((0.24, 0.0, 1.02), (-0.33, -0.25, 0.6), 0.5)
    # The sack, larger than the thief, tied at the neck in its raised hand.
    ball("cloth", (0.02, 0.36, 0.98), (0.34, 0.29, 0.38), rot=(-0.25, 0.1, 0))
    limb("cloth", (0.1, 0.2, 1.24), (0.2, 0.03, 1.12), 0.15, 0.05, n=8)
    ring("bark", (0.17, 0.08, 1.15), 0.075, 0.025, (0.9, 0.5, 0), 8)
    box("side_color", (-0.12, 0.5, 1.2), (0.2, 0.2, 0.04), rot=(-0.75, -0.35, 0.3))
    # What didn't fit.
    limb("grey", (-0.12, 0.36, 1.16), (-0.24, 0.4, 1.52), 0.045, n=6)
    ball("gold", (0.08, 0.38, 1.36), (0.12, 0.12, 0.08), sub=1)
    shard("purple", (-0.05, 0.27, 1.38), 0.075, 0.34, (0.1, 0.25, 0))


@model(1.12)
def blackquill_hookblade():
    hy, hz = crow("dark", (0.3, -0.26, 0.6), (-0.33, -0.24, 0.72), sleeves="dark", belly="brown")
    headscarf(hy, hz)
    # Plates over the shoulders, a sash, and coat tails.
    for s in (1, -1):
        ball("side_color", (0.25 * s, 0.02, 0.9), (0.15, 0.17, 0.1), rot=(0, 0.35 * s, 0), sub=1)
        box("dark", (0.13 * s, 0.22, 0.42), (0.2, 0.05, 0.42), rot=(0.22, 0, 0.12 * s), top=0.9)
    box("side_color", (0, -0.22, 0.68), (0.1, 0.06, 0.46), rot=(-0.05, 0.7, 0))
    ring("gold", (0, 0.03, 0.45), 0.245, 0.032, n=9)
    # The hookblade: a boat hook with a sickle for its end, flat to the front.
    x, y = -0.35, -0.25
    limb("wood", (x, y, 0.12), (x, y, 1.42), 0.032, n=5)
    limb("dark", (x, y, 1.26), (x, y, 1.44), 0.05, n=6)
    arc = [(0.1 + i * 0.68, 0.19 - i * 0.034) for i in range(6)]  # Away from the head, or it is lost against it.
    blade("stonelight", x - 0.19, y, 1.42, 0.2, arc, 0.035)
    cone("stonelight", (x + 0.02, y, 1.53), 0.045, 0.0, 0.2, n=4)
    # A small hook in the other hand.
    path("grey", [(0.3, -0.27, 0.6), (0.31, -0.4, 0.58), (0.37, -0.45, 0.67), (0.32, -0.44, 0.76)], 0.036, 0.012, n=5)


# --- Shapes the other rosters don't have.
def loft(m, rings):
    """A closed body through `rings` of corners, all of the same number."""
    n, me = len(rings[0]), bpy.data.meshes.new("loft")
    faces = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(len(rings) - 1) for j in range(n)]
    faces += [tuple(range(n)), tuple(range((len(rings) - 1) * n, len(rings) * n))]
    me.from_pydata([p for r in rings for p in r], [], faces)
    shape = bmesh.new()
    shape.from_mesh(me)
    bmesh.ops.recalc_face_normals(shape, faces=shape.faces)
    shape.to_mesh(me)
    shape.free()
    o = bpy.data.objects.new("loft", me)
    bpy.context.scene.collection.objects.link(o)
    me.materials.append(mat(m))


def blade(m, x, y, z, r, arc, thick=0.03):
    """A curved blade in the plane that faces the front. `arc` holds an angle and a width for each step, sharp inside."""
    loft(m, [[(x + (r + a * w) * C(t), y + b * thick, z + (r + a * w) * SN(t)) for a, b in ((0.45, -1), (-0.55, 0), (0.45, 1))] for t, w in arc])


def strake(m, shape, us, low, high, thick=0.07):
    """One plank of a hull. `shape(u, t, k)` is a point of the hull, and k below 1 lies inside it."""
    loft(m, [[shape(u, low, 1), shape(u, high, 1), shape(u, high, 1 - thick), shape(u, low, 1 - thick)] for u in us])


def crate(x, y, z, size=0.4, turn=0.0, m="woodlight"):
    box(m, (x, y, z + size / 2), (size, size, size), rot=(0, 0, turn))
    for h in (0.1, 0.9):
        box("wood", (x, y, z + size * h), (size * 1.07, size * 1.07, size * 0.14), rot=(0, 0, turn))


def barrel(x, y, z, r=0.2, h=0.5):
    cone("wood", (x, y, z + h * 0.25), r * 0.85, r, h * 0.5, n=9)
    cone("wood", (x, y, z + h * 0.75), r, r * 0.85, h * 0.5, n=9)
    for k in (0.2, 0.8):
        cone("dark", (x, y, z + h * k), r * 0.98, r * 0.98, h * 0.09, n=9)
    cone("bark", (x, y, z + h), r * 0.7, r * 0.7, 0.02, n=9)


def lantern(x, y, z, k=1.0):
    cone("glow_amber", (x, y, z), 0.09 * k, 0.09 * k, 0.17 * k, n=6)
    cone("dark", (x, y, z + 0.13 * k), 0.13 * k, 0.03 * k, 0.1 * k, n=6)
    cone("dark", (x, y, z - 0.1 * k), 0.11 * k, 0.11 * k, 0.04 * k, n=6)


def sail(m, left, right, drop, belly=0.18, narrow=0.92):
    """A sail that hangs from the yard between two points and bulges to the front, as one solid."""
    rows = []
    for i in range(5):
        k = i / 4
        bulge = belly * SN(PI * k)
        a = [left[j] + (right[j] - left[j]) * (1 - narrow) / 2 * k for j in range(3)]
        b = [right[j] - (right[j] - left[j]) * (1 - narrow) / 2 * k for j in range(3)]
        c = [(a[j] + b[j]) / 2 for j in range(3)]
        lift = 0.12 * drop * k * k
        rows.append([(a[0], a[1] - bulge, a[2] - drop * k), (c[0], c[1] - bulge * 1.5, c[2] - drop * k + lift), (b[0], b[1] - bulge, b[2] - drop * k),
                     (b[0], b[1] - bulge + 0.03, b[2] - drop * k), (c[0], c[1] - bulge * 1.5 + 0.03, c[2] - drop * k + lift), (a[0], a[1] - bulge + 0.03, a[2] - drop * k)])
    loft(m, rows)


def rail(m, points, h=0.32, r=0.04):
    for x, y, z in points:
        limb("bark", (x, y, z), (x, y, z + h), r, n=5)
    for (ax, ay, az), (bx, by, bz) in zip(points, points[1:]):
        limb(m, (ax, ay, az + h), (bx, by, bz + h), r * 1.25, n=5)


# --- Buildings
@model(None)
def blackquill_hq():
    """The back half of a ship, its stern to the front, with an office on top. The front half is The Wrecked Prow."""
    disc("stonedark", (0, 0, 0.06), 1.9, 0.12, 10)

    def hull(u, t, k):  # u runs from the stern back; t from the ground up.
        half = (0.98 + 0.36 * t + 0.1 * SN(PI * t)) * (1 - 0.1 * u * u)
        return half * k * hull.side, -1.05 + 2.35 * u, 0.05 + 1.6 * t + 0.16 * (1 - u) * t

    us = (0, 0.35, 0.7, 1.0)
    for hull.side in (1, -1):
        for i, m in enumerate(("bark", "wood", "bark", "wood", "side_color")):
            strake(m, hull, us if i != 3 else us[:3], i * 0.2 - 0.02, i * 0.2 + 0.21, 0.09 + 0.02 * (i % 2))
        for y in (1.32, 1.52):  # Ribs, where the ship broke.
            path("bark", [(0.75 * hull.side, y, 0.1), (1.16 * hull.side, y, 0.75), (1.18 * hull.side, y, 1.45 - (y - 1.3))], 0.075, 0.05, n=5)
    loft("wood", [[(-0.98, -1.0, 0.05), (0.98, -1.0, 0.05), (1.3, -1.0, 1.75), (-1.3, -1.0, 1.75)], [(-0.95, -0.9, 0.05), (0.95, -0.9, 0.05), (1.28, -0.9, 1.75), (-1.28, -0.9, 1.75)]])
    box("woodlight", (0, 0.25, 1.62), (2.45, 2.3, 0.08))
    box("bark", (0, 1.33, 0.8), (1.9, 0.06, 1.45))
    # The way in, below the gallery.
    box("black", (0, -1.04, 0.6), (0.7, 0.08, 1.05))
    for s in (1, -1):
        limb("bark", (0.42 * s, -1.08, 0.08), (0.42 * s, -1.08, 1.15), 0.075)
        box("glow_amber", (0.78 * s, -1.04, 0.75), (0.26, 0.05, 0.26))
        box("dark", (0.78 * s, -1.03, 0.75), (0.36, 0.04, 0.36))
    box("bark", (0, -1.16, 1.38), (2.55, 0.42, 0.12))
    rail("wood", [(-1.2, -1.33, 1.4), (-0.6, -1.33, 1.4), (0, -1.33, 1.4), (0.6, -1.33, 1.4), (1.2, -1.33, 1.4)], 0.3)
    # The office: its windows look over the gallery.
    box("wood", (0, -0.25, 2.1), (2.1, 1.4, 1.0), top=1.06)
    for i in range(4):
        x = -0.72 + i * 0.48
        box("dark", (x, -0.965, 2.12), (0.38, 0.04, 0.52))
        box("glow_amber", (x, -0.985, 2.12), (0.28, 0.04, 0.42))
        box("dark", (x, -1.0, 2.12), (0.03, 0.04, 0.44))
    prism("side_color", (0, -0.25, 2.58), 1.85, 2.6, 0.78, PI / 2)
    limb("bark", (-1.34, -0.25, 3.36), (1.34, -0.25, 3.36), 0.07)
    for x, y, w, m in ((-0.8, -0.72, 0.5, "wood"), (0.55, -0.88, 0.42, "bark")):  # Boards on the front slope.
        box(m, (x, y, 2.58 + 0.78 * (1 - (-0.25 - y) / 0.925) + 0.03), (w, 0.38, 0.05), rot=(0.7, 0, 0.0))
    # A gold quill over the office, and the ship's lanterns.
    limb("gold", (0.0, -1.2, 2.5), (0.26, -1.22, 3.3), 0.035, 0.02, n=5)
    loft("gold", [[(0.03 + k * 0.3 - w, -1.21, 2.65 + k * 0.85), (0.03 + k * 0.3, -1.25, 2.65 + k * 0.85), (0.03 + k * 0.3 + w, -1.21, 2.65 + k * 0.85), (0.03 + k * 0.3, -1.17, 2.65 + k * 0.85)]
                  for k, w in ((0, 0.04), (0.25, 0.14), (0.65, 0.13), (1.0, 0.01))])
    for s in (1, -1):
        limb("dark", (1.2 * s, -1.33, 1.6), (1.2 * s, -1.33, 1.85), 0.035, n=5)
        lantern(1.2 * s, -1.33, 1.98, 1.2)
    # The mast behind it, with a sail that still catches the wind.
    limb("bark", (0, 0.95, 1.6), (0, 0.95, 4.5), 0.12, 0.07, n=7)
    limb("bark", (-1.35, 0.88, 4.1), (1.35, 0.88, 4.2), 0.065, n=6)
    sail("cloth", (-1.25, 0.82, 4.06), (1.25, 0.82, 4.16), 1.15, 0.22)
    box("side_color", (0, 0.44, 3.62), (0.5, 0.04, 0.5), rot=(0.0, PI / 4, 0))
    for s in (1, -1):
        limb("cloth", (0, 0.95, 4.35), (1.2 * s, 1.25, 1.65), 0.018, n=3)
    barrel(-1.45, -0.95, 0.1, 0.2, 0.5)
    crate(1.42, -0.95, 0.1, 0.42, 0.3)
    crate(1.32, -0.9, 0.52, 0.28, 0.8)


@model(None)
def blackquill_boarding_school():
    """Where crows learn to board: two halves of a deck with a gap between them, a mast to swing from, and a school."""
    disc("stonedark", (0, 0, 0.06), 1.9, 0.12, 12)
    # The school, with a bell.
    box("wood", (-0.35, 1.05, 0.7), (2.1, 1.0, 1.2))
    for x in (-1.38, 0.68):
        limb("bark", (x, 0.56, 0.05), (x, 0.56, 1.35), 0.08)
    prism("side_color", (-0.35, 1.05, 1.28), 1.45, 2.4, 0.72, PI / 2)
    limb("bark", (-1.6, 1.05, 2.0), (0.9, 1.05, 2.0), 0.065)
    box("wood", (0.25, 0.68, 1.68), (0.5, 0.42, 0.05), rot=(0.78, 0, 0))
    box("black", (-0.35, 0.53, 0.55), (0.46, 0.05, 0.85))
    for x in (-0.98, 0.28):
        box("dark", (x, 0.535, 0.78), (0.4, 0.04, 0.4))
        box("glow_amber", (x, 0.515, 0.78), (0.3, 0.04, 0.3))
    for s in (1, -1):
        limb("bark", (-0.95 + 0.2 * s, 1.05, 1.8), (-0.95 + 0.2 * s, 1.05, 2.55), 0.045, n=5)
    cone("side_color", (-0.95, 1.05, 2.66), 0.42, 0.03, 0.32, rot=(0, 0, PI / 4), n=4)
    cone("gold", (-0.95, 1.05, 2.3), 0.17, 0.07, 0.24, n=8)
    # Canvas painted like water, and the two decks beside it.
    box("water", (0, -0.72, 0.13), (1.0, 1.75, 0.05))
    for x, y, r in ((-0.1, -1.3, 0.1), (0.18, -0.95, -0.1), (-0.15, -0.25, 0.15)):
        box("bone", (x, y, 0.16), (0.34, 0.05, 0.02), rot=(0, 0, r))
    for s in (1, -1):
        x = 0.98 * s
        loft("wood", [[(0.52 * s, y, 0.1), (1.42 * s * k, y, 0.1), (1.5 * s * k, y, 0.72), (0.44 * s, y, 0.72)] for y, k in ((-1.25, 0.78), (-0.95, 0.95), (0.1, 1.0))])
        loft("bark", [[(0.5 * s, y, 0.36), (1.47 * s * k, y, 0.36), (1.49 * s * k, y, 0.52), (0.46 * s, y, 0.52)] for y, k in ((-1.29, 0.8), (-0.96, 0.97), (0.13, 1.0))])
        loft("woodlight", [[(0.5 * s, y, 0.72), (1.44 * s * k, y, 0.72), (1.44 * s * k, y, 0.77), (0.5 * s, y, 0.77)] for y, k in ((-1.2, 0.78), (-0.93, 0.94), (0.07, 1.0))])
        rail("side_color", [(0.62 * s, -1.2, 0.74), (1.12 * s, -1.2, 0.74), (1.38 * s, -0.9, 0.74), (1.46 * s, 0.05, 0.74)], 0.36, 0.05)
    box("woodlight", (0, -0.55, 0.84), (1.35, 0.28, 0.06), rot=(0, 0.04, 0.05))
    # One that has been boarded many times.
    limb("wood", (1.05, -0.45, 0.75), (1.05, -0.45, 1.5), 0.05, n=5)
    limb("wood", (0.72, -0.45, 1.27), (1.38, -0.45, 1.3), 0.04, n=5)
    limb("cloth", (1.05, -0.45, 0.92), (1.05, -0.45, 1.35), 0.15, 0.18, n=7)
    ball("cloth", (1.05, -0.45, 1.54), 0.14, sub=1)
    cone("red", (1.05, -0.45, 1.66), 0.2, 0.05, 0.14, n=7)
    # The mast, its rope and its net.
    limb("bark", (1.35, 0.75, 0.05), (1.35, 0.75, 3.4), 0.12, 0.07, n=7)
    limb("bark", (0.0, 0.68, 2.9), (1.8, 0.7, 2.8), 0.06, n=6)
    path("cloth", [(0.15, 0.66, 2.86), (0.05, 0.1, 1.9), (-0.2, -0.35, 1.25)], 0.028, n=4)
    ball("cloth", (-0.2, -0.35, 1.22), 0.06, sub=1)
    for i in range(4):
        limb("cloth", (1.35, 0.7, 2.75), (0.92 + 0.26 * i, 0.12, 0.8), 0.02, n=3)
    for k in (0.3, 0.55, 0.8):
        limb("cloth", (1.35 - 0.43 * k, 0.7 - 0.58 * k, 2.75 - 1.95 * k), (1.35 + 0.35 * k, 0.7 - 0.58 * k, 2.75 - 1.95 * k), 0.02, n=3)
    sheet("side_color", (1.35, 0.72, 3.35), (1.8, 0.62, 3.28), (1.62, 0.6, 3.1), (1.8, 0.62, 2.95), (1.35, 0.72, 3.0))
    # Practice blades in a barrel.
    barrel(-1.45, 0.3, 0.1, 0.17, 0.42)
    for i, (x, y) in enumerate(((-1.53, 0.28), (-1.42, 0.35), (-1.4, 0.24))):
        limb("grey", (x, y, 0.45), (x + 0.05 * (i - 1), y - 0.04, 0.95), 0.028, 0.012, n=4)


@model(None)
def blackquill_smithy():
    """A smithy under a ship's boat turned upside down."""
    disc("stonedark", (0, 0, 0.06), 1.9, 0.12, 11)

    def boat(u, t, k):  # u runs along the boat, -1 to 1; t is the angle over it.
        w = 1.02 * (1 - abs(u) ** 2.6) + 0.03
        h = 1.02 * (1 - 0.38 * abs(u) ** 2.4)
        return 1.72 * u, 0.55 + w * k * C(t), 1.02 + h * k * SN(t) + 0.14 * u * u

    us = (-1, -0.82, -0.5, 0, 0.5, 0.82, 1)
    for i, m in enumerate(("bark", "side_color", "side_color", "wood", "side_color", "side_color", "bark")):
        strake(m, boat, us, i * PI / 7 - 0.02, (i + 1) * PI / 7 + 0.02, 0.07 + 0.015 * (i % 2))
    path("bark", [(1.74 * u, 0.55, boat(u, PI / 2, 1)[2] + 0.02) for u in us], 0.075, n=5)
    # Planks nailed over a hole.
    for x, r in ((-0.62, 0.12), (-0.4, 0.05)):
        box("woodlight", (1.72 * x, 0.55 - 0.66, 1.88), (0.26, 0.5, 0.05), rot=(0.8, 0, r))
    for s in (1, -1):
        for y in (-0.1, 1.2):
            limb("bark", (0.98 * s, y, 0.05), (0.98 * s, y, 1.25), 0.09)
    box("stonedark", (0, 1.12, 0.6), (2.1, 0.2, 1.05))
    # The furnace, its fire to the front, and a chimney through the keel.
    box("stone", (-0.55, 0.15, 0.6), (1.0, 0.95, 1.05), top=0.86)
    box("black", (-0.55, -0.32, 0.5), (0.6, 0.12, 0.62))
    box("glow_red", (-0.55, -0.375, 0.34), (0.46, 0.05, 0.26))
    box("glow_amber", (-0.55, -0.39, 0.26), (0.32, 0.05, 0.14))
    cone("stone", (-0.75, 0.62, 2.35), 0.3, 0.24, 1.25, n=7)
    cone("dark", (-0.75, 0.62, 2.98), 0.31, 0.31, 0.12, n=7)
    cone("glow_red", (-0.75, 0.62, 3.045), 0.17, 0.17, 0.03, n=7)
    # An anvil with a hook on it, still hot.
    cone("bark", (0.35, -0.85, 0.3), 0.26, 0.22, 0.4, n=8)
    box("grey", (0.35, -0.85, 0.58), (0.58, 0.26, 0.17), top=1.1)
    cone("grey", (0.71, -0.85, 0.61), 0.09, 0, 0.26, rot=(0, PI / 2, 0), n=5)
    path("glow_amber", [(0.05, -0.85, 0.7), (0.4, -0.85, 0.7), (0.5, -0.95, 0.7), (0.42, -1.05, 0.7)], 0.038, 0.02, n=5)
    limb("wood", (0.62, -1.15, 0.42), (0.5, -0.75, 0.83), 0.03, n=5)
    box("dark", (0.5, -0.74, 0.84), (0.26, 0.15, 0.14), rot=(0, 0.2, 0.4))
    # An anchor against the wall, waiting to be melted.
    ax, ay = 1.38, -0.62
    limb("grey", (ax, ay, 0.35), (ax, ay + 0.28, 1.35), 0.06, n=6)
    limb("wood", (ax - 0.32, ay + 0.24, 1.18), (ax + 0.32, ay + 0.24, 1.18), 0.05, n=5)
    ring("grey", (ax, ay + 0.3, 1.44), 0.1, 0.03, (PI / 2, 0, 0), 8)
    path("grey", [(ax - 0.4, ay + 0.03, 0.66), (ax - 0.26, ay - 0.03, 0.36), (ax, ay - 0.05, 0.24), (ax + 0.26, ay - 0.03, 0.36), (ax + 0.4, ay + 0.03, 0.66)], 0.065, n=6)
    for s in (1, -1):
        cone("grey", (ax + 0.41 * s, ay + 0.04, 0.72), 0.12, 0, 0.2, n=4)
    # Ore in a tub, wood for the fire and finished bars.
    cone("wood", (-1.35, -0.6, 0.26), 0.27, 0.33, 0.34, n=9)
    for x, y, r in ((-1.45, -0.68, 0.15), (-1.24, -0.62, 0.16), (-1.36, -0.46, 0.15)):
        ball("ore", (x, y, 0.45), r, rot=(x, y, r), sub=1)
    for x, z, r in ((-0.72, 0.19, 0.1), (-0.5, 0.19, -0.05), (-0.61, 0.31, 0.05)):
        box("grey", (x, -1.22, z), (0.17, 0.5, 0.12), rot=(0, 0, r), top=0.8)
    for x, z in ((1.05, 0.21), (1.28, 0.21), (1.16, 0.4)):
        limb("woodlight", (x - 0.25, -1.2, z), (x + 0.2, -1.12, z), 0.1, n=6)


@model(None)
def blackquill_fences_stall():
    """A market stall with goods from every Faction but this one, and no questions."""
    disc("stonedark", (0, 0, 0.06), 1.9, 0.12, 9)
    # A wagon behind, its door open.
    box("wood", (0, 1.05, 1.1), (2.2, 1.0, 1.35), top=1.08)
    for z in (0.62, 1.05, 1.5):
        box("bark", (0, 1.05, z), (2.32, 1.06, 0.07))
    loft("dark", [[(x, 1.05 + 0.66 * C(t), 1.72 + 0.42 * SN(t)) for t in (0, PI / 4, PI / 2, 3 * PI / 4, PI)] for x in (-1.28, 1.28)])
    for x in (-0.75, 0.75):
        ring("bark", (1.02 * (1 if x > 0 else -1), 0.48, 0.42), 0.3, 0.05, (PI / 2, 0, 0), 10)
    # The awning, striped.
    n, w = 7, 3.1
    for i in range(n):
        x0, x1 = -w / 2 + i * w / n, -w / 2 + (i + 1) * w / n
        pale = i % 2
        z = 0.004 * pale
        loft("cloth" if pale else "side_color", [[(x0, y, h + z), (x1, y, h + z), (x1, y, h + z - 0.05), (x0, y, h + z - 0.05)] for y, h in ((0.72, 2.32), (-0.1, 2.05), (-0.72, 1.72))]
             + [[(x0 + 0.03, -0.76, 1.5), (x1 - 0.03, -0.76, 1.5), (x1 - 0.03, -0.72, 1.5), (x0 + 0.03, -0.72, 1.5)]])
    for s in (1, -1):
        limb("bark", (1.45 * s, -0.68, 0.05), (1.45 * s, -0.68, 1.72), 0.06)
        limb("bark", (1.45 * s, 0.5, 0.05), (1.45 * s, 0.5, 2.2), 0.06)
    # The counter, further out than the awning so that its goods show.
    box("wood", (0, -0.95, 0.42), (2.5, 0.55, 0.65))
    box("woodlight", (0, -0.98, 0.78), (2.7, 0.72, 0.08))
    box("side_color", (0, -1.24, 0.5), (1.0, 0.05, 0.5))
    box("gold", (0, -1.275, 0.5), (0.24, 0.03, 0.24), rot=(0, PI / 4, 0))
    # From the Robots, the Elarans, the goblins, the orcs and someone's grandmother.
    limb("grey", (-1.02, -1.02, 0.84), (-1.02, -1.05, 0.94), 0.2, n=10)
    for i in range(8):
        t = i * PI / 4
        box("grey", (-1.02 + 0.23 * C(t), -1.035 + 0.23 * SN(t), 0.89), (0.09, 0.09, 0.09), rot=(0, 0, t))
    limb("dark", (-1.02, -1.03, 0.93), (-1.02, -1.04, 0.97), 0.07, n=7)
    shard("glow_blue", (-0.55, -1.0, 1.02), 0.11, 0.42, (0.15, 0.1, 0))
    shard("glow_violet", (-0.4, -1.1, 0.95), 0.08, 0.28, (0.3, 0.3, 0))
    ball("red", (0.02, -1.03, 0.96), 0.15, sub=1)
    limb("cloth", (0.02, -1.03, 1.08), (0.1, -1.06, 1.2), 0.02, n=4)
    ball("bone", (0.45, -1.0, 0.94), (0.14, 0.13, 0.12), sub=1)
    path("bone", [(0.55, -1.0, 0.97), (0.7, -1.0, 1.02), (0.74, -1.02, 1.18)], 0.05, 0.0, n=5)
    path("bone", [(0.35, -1.0, 0.97), (0.22, -1.0, 1.02), (0.2, -1.02, 1.16)], 0.05, 0.0, n=5)
    cone("gold", (1.04, -1.03, 0.98), 0.09, 0.15, 0.22, n=8)
    cone("gold", (1.04, -1.03, 0.85), 0.12, 0.06, 0.06, n=8)
    # The sign of the trade, on a pole at the corner.
    limb("bark", (1.62, -0.3, 0.05), (1.62, -0.3, 2.95), 0.065, 0.055)
    limb("bark", (1.66, -0.3, 2.85), (1.0, -0.42, 2.9), 0.045, n=5)
    for x, y, z in ((1.02, -0.42, 2.62), (1.28, -0.38, 2.62), (1.15, -0.44, 2.42)):
        ball("gold", (x, y, z), 0.14, sub=1)
    # More of it, not yet unpacked.
    crate(-1.5, 0.05, 0.1, 0.42, 0.2)
    crate(-1.52, 0.12, 0.52, 0.3, 0.7)
    ball("cloth", (-1.42, -0.42, 0.32), (0.22, 0.2, 0.25), sub=1)
    limb("cloth", (-1.42, -0.42, 0.5), (-1.42, -0.44, 0.66), 0.06, 0.1, n=6)
    box("red", (0, -1.52, 0.135), (1.3, 0.46, 0.03), rot=(0, 0, 0.03))
    box("cloth", (0, -1.52, 0.145), (0.95, 0.26, 0.03), rot=(0, 0, 0.03))


@model(None)
def blackquill_hook_tower():
    """A crow's nest on a stump of mast, held up by ropes. The hook thrower, all that lies above 1.72, turns."""
    disc("stonedark", (0, 0, 0.05), 0.94, 0.1, 8)
    limb("bark", (0, 0, 0.05), (0, 0, 1.3), 0.2, 0.17, n=8)
    for z in (0.35, 0.85):
        cone("dark", (0, 0, z), 0.215, 0.21, 0.09, n=8)
    for sx in (1, -1):
        for sy in (1, -1):
            limb("cloth", (0.72 * sx, 0.56 * sy, 0.1), (0.42 * sx, 0.4 * sy, 1.2), 0.028, n=4)
            limb("wood", (0.72 * sx, 0.56 * sy, 0.02), (0.76 * sx, 0.6 * sy, 0.32), 0.055, 0.045, n=5)
            limb("wood", (0.12 * sx, 0.12 * sy, 0.72), (0.4 * sx, 0.4 * sy, 1.12), 0.05, n=5)
    # The tub: staves below, a painted band above.
    cone("wood", (0, 0, 1.24), 0.56, 0.68, 0.3, n=10)
    cone("side_color", (0, 0, 1.5), 0.7, 0.78, 0.24, n=10)
    cone("bark", (0, 0, 1.6), 0.81, 0.81, 0.05, n=10)
    ring("side_color", (0, 0, 1.65), 0.76, 0.06, n=10)
    cone("woodlight", (0, 0, 1.665), 0.7, 0.7, 0.03, n=10)
    crate(-0.55, -0.58, 0.08, 0.27, 0.3)
    path("grey", [(0.28, -0.72, 0.13), (0.55, -0.7, 0.14), (0.68, -0.56, 0.15), (0.6, -0.44, 0.17)], 0.045, 0.02, n=5)
    ring("cloth", (0.32, -0.7, 0.14), 0.13, 0.04, n=9)
    # The thrower: a stock on a swivel, a bow across it, and a grapnel in front.
    cone("dark", (0, 0, 1.79), 0.27, 0.22, 0.12, n=8)
    limb("dark", (0, 0, 1.84), (0, 0, 2.02), 0.12, n=7)
    box("wood", (0, 0.06, 2.1), (0.24, 1.25, 0.16))
    path("woodlight", [(0.78, -0.02, 2.14), (0.45, -0.3, 2.14), (0, -0.4, 2.14), (-0.45, -0.3, 2.14), (-0.78, -0.02, 2.14)], 0.055, n=5)
    for s in (1, -1):
        limb("cloth", (0.78 * s, -0.02, 2.14), (0, 0.3, 2.2), 0.016, n=3)
        box("side_color", (0.27 * s, 0.0, 2.24), (0.06, 0.62, 0.36), rot=(0, 0.25 * s, 0))
    limb("grey", (0, 0.3, 2.22), (0, -0.78, 2.22), 0.04, n=6)
    for t in (PI / 2, PI / 2 + 2 * PI / 3, PI / 2 + 4 * PI / 3):
        path("grey", [(0, -0.78, 2.22), (0.2 * C(t), -0.82, 2.22 + 0.2 * SN(t)), (0.3 * C(t), -0.66, 2.22 + 0.3 * SN(t)), (0.31 * C(t), -0.5, 2.22 + 0.31 * SN(t))], 0.052, 0.008, n=5)
    # A drum of rope at the back.
    limb("cloth", (-0.2, 0.55, 2.26), (0.2, 0.55, 2.26), 0.18, n=9)
    for s in (1, -1):
        limb("side_color", (0.2 * s, 0.55, 2.26), (0.25 * s, 0.55, 2.26), 0.24, n=9)


def station(turn=1):
    """What the Stations share: a yard with half a boat stood on its end for a hut, and a sail for its porch."""
    disc("bark", (0, 0, 0.06), 1.42, 0.12, 9)
    cx = -0.5 * turn

    def boat(u, t, k):
        w = 0.62 * (1 - max(0.0, u) ** 2.2) + 0.02
        return cx + w * k * C(t), 0.32 + 1.0 * k * SN(t) * (1 - 0.55 * max(0.0, u) ** 2), 0.05 + 2.05 * u

    us = (0, 0.35, 0.65, 0.85, 1)
    for i, m in enumerate(("wood", "side_color", "wood", "side_color", "wood")):
        strake(m, boat, us, i * PI / 5 - 0.02, (i + 1) * PI / 5 + 0.02, 0.09)
    loft("black", [[boat(u, t, 0.85) for t in (0, PI / 3, 2 * PI / 3, PI)] for u in us[:4]])
    for z, w in ((0.62, 0.55), (1.1, 0.5)):
        box("woodlight", (cx, 0.36, z), (w * 1.9, 0.1, 0.06))
    limb("bark", (cx - 0.72, 0.3, 1.42), (cx + 0.72, 0.3, 1.42), 0.055, n=5)
    for s in (1, -1):
        limb("bark", (cx + 0.66 * s, -0.42, 0.05), (cx + 0.66 * s, -0.42, 1.08), 0.05, n=5)
    loft("side_color", [[(cx - 0.68, y, z), (cx + 0.68, y, z), (cx + 0.68, y, z - 0.04), (cx - 0.68, y, z - 0.04)] for y, z in ((0.3, 1.46), (-0.08, 1.2), (-0.5, 1.1))])
    box("cloth", (cx + 0.3 * turn, -0.25, 1.175), (0.34, 0.3, 0.03), rot=(0.25, 0, 0.15))
    lantern(cx - 0.62 * turn, -0.5, 0.92, 0.9)


@model(None)
def blackquill_wood_station():
    station()
    # A log across two trestles, with a saw for two.
    for y in (-1.0, -0.35):
        limb("wood", (0.4, y, 0.1), (0.86, y, 0.6), 0.05, n=5)
        limb("wood", (0.86, y, 0.1), (0.4, y, 0.6), 0.05, n=5)
    limb("wood", (0.63, -1.2, 0.68), (0.63, -0.1, 0.68), 0.2, n=9)
    for y in (-1.21, -0.09):
        limb("woodlight", (0.63, y - 0.015, 0.68), (0.63, y + 0.015, 0.68), 0.165, n=9)
    loft("grey", [[(x, -0.68, z), (x, -0.64, z), (x, -0.64, z + 0.17 - 0.12 * abs(x - 0.63)), (x, -0.68, z + 0.17 - 0.12 * abs(x - 0.63))] for x, z in ((0.05, 0.9), (0.35, 0.83), (0.63, 0.8), (0.91, 0.83), (1.2, 0.9))])
    for x in (0.07, 1.18):
        limb("bark", (x, -0.66, 0.86), (x, -0.66, 1.2), 0.036, n=5)
    # Planks and logs, stacked at the back.
    for x, z in ((0.45, 0.3), (0.8, 0.3), (1.12, 0.29), (0.63, 0.6), (0.97, 0.6)):
        limb("wood", (x, 0.3, z), (x, 1.0 - max(0, x - 0.9) * 0.9, z), 0.17, n=8)
        limb("woodlight", (x, 0.27, z), (x, 0.3, z), 0.14, n=8)
    for i in range(3):
        box("woodlight", (-0.5, -0.98 + 0.03 * i, 0.16 + i * 0.075), (0.95 - 0.1 * i, 0.3, 0.06), rot=(0, 0, 0.06 * (i - 1)))


@model(None)
def blackquill_ore_station():
    station()
    # A rowing boat, which now carries stones.
    def boat(u, t, k):
        w = 0.42 * (1 - abs(u) ** 2.4) + 0.02
        return 0.72 + w * k * C(t), -0.28 + 0.92 * u, 0.62 + 0.12 * u * u - 0.42 * k * SN(t) * (1 - 0.35 * u * u)

    us = (-1, -0.75, -0.35, 0.35, 0.75, 1)
    for i, m in enumerate(("side_color", "wood", "bark", "wood", "side_color")):
        strake(m, boat, us, i * PI / 5 - 0.02, (i + 1) * PI / 5 + 0.02, 0.12)
    loft("dark", [[(0.72 - w, -0.28 + 0.92 * u, 0.5), (0.72 + w, -0.28 + 0.92 * u, 0.5), (0.72 + w, -0.28 + 0.92 * u, 0.46), (0.72 - w, -0.28 + 0.92 * u, 0.46)] for u, w in ((-0.75, 0.16), (-0.35, 0.33), (0.35, 0.33), (0.75, 0.16))])
    for x, y, z, r, m in ((0.62, -0.62, 0.6, 0.2, "ore"), (0.88, -0.45, 0.6, 0.19, "stone"), (0.6, -0.25, 0.64, 0.22, "ore"), (0.88, -0.12, 0.62, 0.2, "ore"), (0.66, 0.1, 0.6, 0.19, "stonedark"),
                          (0.75, -0.38, 0.8, 0.18, "ore"), (0.76, 0.28, 0.6, 0.13, "ore")):
        ball(m, (x, y, z), (r, r, r * 0.85), rot=(x, y, z), sub=1)
    for x in (0.38, 1.06):
        for y in (-0.55, 0.0):
            limb("bark", (x, y, 0.08), (x + (0.72 - x) * 0.3, y, 0.42), 0.045, n=5)
    # The rock it came from, and a pick.
    ball("stonedark", (0.68, 0.95, 0.35), (0.42, 0.28, 0.42), rot=(0.2, 0.1, 0.5), sub=1)
    ball("ore", (0.5, 0.74, 0.42), 0.14, rot=(0.4, 0, 0), sub=1)
    ball("ore", (0.86, 0.76, 0.5), 0.13, rot=(0.9, 0, 0), sub=1)
    limb("wood", (-0.15, -1.0, 0.12), (-0.38, -0.8, 0.86), 0.035, n=5)
    path("grey", [(-0.66, -0.86, 0.7), (-0.38, -0.8, 0.88), (-0.1, -0.74, 0.78)], 0.05, 0.012, n=5)
    for x, y, r, m in ((-0.8, -0.95, 0.19, "ore"), (-1.02, -0.72, 0.14, "stone"), (0.18, -1.12, 0.15, "ore")):
        ball(m, (x, y, 0.1 + r * 0.6), (r, r, r * 0.8), rot=(x, y, 0), sub=1)


@model(None)
def blackquill_crystal_station():
    station()
    # A davit lowers crystals in a net into a treasure chest.
    path("bark", [(1.05, 0.75, 0.05), (1.05, 0.7, 1.6), (0.95, 0.35, 2.1), (0.78, -0.12, 2.2)], 0.085, 0.055, n=6)
    limb("bark", (1.05, 0.68, 1.1), (1.0, 0.3, 1.85), 0.045, n=5)
    limb("cloth", (0.78, -0.12, 2.2), (0.72, -0.12, 1.75), 0.022, n=4)
    for x, y, z, r, h, b, m in ((0.72, -0.12, 1.3, 0.15, 0.62, 0.1, "glow_violet"), (0.58, -0.14, 1.3, 0.11, 0.45, -0.5, "purple"), (0.87, -0.1, 1.3, 0.11, 0.45, 0.6, "purple")):
        shard(m, (x, y, z), r, h, (0.1, b, 0))
    for i in range(6):
        t = i * PI / 3
        path("cloth", [(0.72, -0.12, 1.78), (0.72 + 0.27 * C(t), -0.12 + 0.27 * SN(t), 1.36), (0.72, -0.12, 1.02)], 0.018, n=3)
    ring("cloth", (0.72, -0.12, 1.36), 0.27, 0.02, n=8)
    # The chest, full.
    box("wood", (0.68, -0.68, 0.32), (0.86, 0.56, 0.4))
    box("dark", (0.68, -0.68, 0.53), (0.74, 0.44, 0.03))
    for x in (0.34, 0.68, 1.02):
        box("gold", (x, -0.68, 0.32), (0.07, 0.585, 0.42))
    loft("side_color", [[(x, -0.39 + 0.12 * (1 - C(t)), 0.5 + 0.56 * t / PI + 0.0) if j == 0 else (x, -0.39 + 0.12 * (1 - C(t)) + 0.05 + 0.16 * SN(t), 0.5 + 0.56 * t / PI) for j, ts in ((0, (0, PI / 2, PI)), (1, (PI, PI / 2, 0))) for t in ts] for x in (0.25, 1.11)])
    for x, y, h, r, a, b, m in ((0.45, -0.7, 0.5, 0.11, 0.1, -0.3, "glow_violet"), (0.68, -0.76, 0.6, 0.13, 0.25, 0.05, "purple"), (0.9, -0.68, 0.46, 0.11, 0, 0.35, "glow_violet"), (0.62, -0.56, 0.4, 0.09, -0.2, 0.2, "purple")):
        shard(m, (x, y, 0.58), r, h, (a, b, 0.3))
    for x, y, h, b in ((-0.62, -0.98, 0.42, -0.3), (-0.42, -1.1, 0.3, 0.4), (-0.86, -0.85, 0.28, -0.2)):
        shard("purple", (x, y, 0.2), 0.1, h, (0.2, b, 0))


# --- One of Madam Corvina's Murder of Crows; the scene puts a flock of them in the air. No Side owns a crow.
@model(None)
def blackquill_flying_crow():
    """It flies to the front, its middle at the origin's height plus 0.2."""
    z = 0.2
    limb("feather", (0, 0.2, z), (0, -0.14, z + 0.02), 0.05, 0.085, n=7)
    ball("feather", (0, -0.17, z + 0.03), 0.075, sub=1)
    limb("beak", (0, -0.22, z + 0.03), (0, -0.36, z), 0.03, 0.004, n=4)
    for s in (1, -1):
        ball("bone", (0.05 * s, -0.215, z + 0.06), 0.018, sub=1)
        # A wing: broad at the shoulder, bent, with fingers of feathers.
        loft("feather", [[(x * s, a, h), (x * s, b, h), (x * s, b, h - 0.02), (x * s, a, h - 0.02)] for x, a, b, h in ((0.03, -0.12, 0.13, z + 0.04), (0.24, -0.17, 0.12, z + 0.13), (0.42, -0.1, 0.08, z + 0.1))])
        for i in range(4):
            limb("featherlight" if i % 2 else "feather", (0.38 * s, -0.07 + 0.045 * i, z + 0.1), ((0.62 - 0.05 * i) * s, -0.06 + 0.09 * i, z + 0.05), 0.028, 0.01, n=4)
        loft("featherlight", [[(x * s, a, h), (x * s, b, h), (x * s, b, h - 0.015), (x * s, a, h - 0.015)] for x, a, b, h in ((0.05, 0.1, 0.18, z + 0.035), (0.24, 0.09, 0.19, z + 0.12), (0.38, 0.06, 0.14, z + 0.1))])
    for i in (-1, 0, 1):
        limb("feather", (0.015 * i, 0.17, z), (0.075 * i, 0.38, z - 0.01), 0.035, 0.03, n=4)
