"""What Long Combined carries, drives and powers: the Cart and its loads, roads, and the buildings
of hauling and power that all Factions share. See rosters.py.

They are the pictures of docs/ideas/modes/art/long-combined/models.py, whose parts this reads, made
again at the size of the game and for its camera: a Cart fits in one of the two files of a road cell
of 1 m, and what matters is on top. Nobody stands in them. The materials "lamp" and "lamp_blue" are
what goes dark, and "goods" what takes the colour of a Good: tools/export_models.py makes a mesh of
each.
"""

import math
import random
from contextlib import contextmanager
from pathlib import Path

import bpy
import build_models
from build_models import COLORS, GHOST, GLOW, PI, mat
from mathutils import Matrix

SOURCE = Path(__file__).resolve().parents[2] / "modes/art/long-combined/models.py"


def _pictures():
    """The names of the pictures' module, with its parts and one function per picture."""
    text = SOURCE.read_text().split("\nrun(__file__)")[0].split("\nfrom kit import _finish\n")[1]
    names = {
        **vars(build_models),
        "contextmanager": contextmanager,
        "Matrix": Matrix,
        "colour": COLORS.__setitem__,
        "model": lambda height: lambda make: make,
        "scene": lambda make: make,
    }
    exec(compile(text, str(SOURCE), "exec"), names)
    return names


P = _pictures()
at, ball, box, cone, limb, path, prism, ring = (
    P[n] for n in ("at", "ball", "box", "cone", "limb", "path", "prism", "ring")
)
crate, door, heap, ingots, logs, roof, sack, wheel, window = (
    P[n] for n in ("crate", "door", "heap", "ingots", "logs", "roof", "sack", "wheel", "window")
)

GLOW["lamp"] = "ffc861"
GLOW["lamp_blue"] = "38b6ea"
GHOST["glass"] = "a9dfe8"
COLORS["goods"] = "c9b48a"
COLORS["kerb"] = "a4a49c"
COLORS["cobble"] = "80828a"
COLORS["cobblelight"] = "92949b"
COLORS["track"] = "8a6a48"
COLORS["rut"] = "5d4530"
COLORS["ballast"] = "5c5a58"
COLORS["sleeper"] = "6d4f36"
COLORS["rail"] = "c3ccd6"
COLORS["filter"] = "e8ece6"
COLORS["filtergreen"] = "4fa35a"


def logistics(make):
    """Registers the decorated function as logistics_<its name>."""
    build_models.MODELS[f"logistics_{make.__name__}"] = (make, None)
    return make


def surface(m, verts, faces):
    """A mesh of its own from corners and faces, all facing up or out."""
    data = bpy.data.meshes.new(m)
    data.from_pydata(verts, [], faces)
    data.materials.append(mat(m))
    bpy.context.scene.collection.objects.link(bpy.data.objects.new(m, data))


# --- The Cart -------------------------------------------------------------------

BED = 0.27  # What the Cart carries stands this high.


def _cart(wheels=4):
    """A Cart half a metre wide that heads -Y. Whoever pulls it stands between the shafts at y = -0.72."""
    box("plank", (0, 0, 0.245), (0.36, 0.88, 0.05))
    for s in (-1, 1):
        box("plank", (0.185 * s, 0, 0.35), (0.03, 0.88, 0.16))
        box("side_color", (0.185 * s, 0.02, 0.445), (0.06, 0.62, 0.04))
        limb("plank", (0.14 * s, -0.42, 0.25), (0.21 * s, -0.78, 0.42), 0.018, n=4)
    box("plank", (0, 0.425, 0.36), (0.36, 0.03, 0.18))
    box("plank", (0, -0.425, 0.32), (0.36, 0.03, 0.1))
    for i, y in enumerate((-0.27, 0.27)):
        for s in (-1, 1):
            if i or s > 0 or wheels == 4:
                _wheel((0.222 * s, y, 0.18))
    limb("iron", (0.185, -0.43, 0.3), (0.185, -0.43, 0.72), 0.014, n=4)
    ball("lamp", (0.185, -0.45, 0.72), 0.055, sub=1)


def _wheel(loc, rot=(0, PI / 2, 0)):
    cone("iron", loc, 0.18, 0.18, 0.03, rot, n=10)
    cone("plank", loc, 0.14, 0.14, 0.044, rot, n=8)
    cone("iron", loc, 0.045, 0.045, 0.054, rot, n=6)


@logistics
def cart():
    _cart()


@logistics
def cart_broken():
    """It lies on the corner where the wheel came off. Its load tilts with it: see cart_broken.tscn."""
    with at(0, 0, 0.0, tilt=(0.2, -0.34)):
        _cart(wheels=3)
    _wheel((-0.36, -0.52, 0.03), (0.1, 0.05, 0))


# --- Goods to carry ----------------------------------------------------------------

# One parcel stands on 0.3 by 0.3, in the hands of a Unit, on a shelf or on a pallet. A load is the
# same Goods in the bed of a Cart, 0.32 by 0.82. "goods" takes the colour of the Good.


def _crate(x, y, z, s=0.28):
    """A crate with corner posts and a lid in the Good's colour."""
    box("plank", (x, y, z + 0.42 * s), (0.92 * s, 0.92 * s, 0.84 * s))
    for a in (-0.43, 0.43):
        box("timberdark", (x + a * s, y, z + 0.42 * s), (0.14 * s, s, 0.86 * s))
    box("goods", (x, y, z + 0.9 * s), (0.86 * s, 0.86 * s, 0.12 * s))


def _sack(x, y, z, s=0.15):
    ball("goods", (x, y, z + s * 0.75), (s, s * 0.9, s * 0.8), sub=1)
    cone("timberdark", (x, y, z + s * 1.5), s * 0.24, s * 0.4, s * 0.35, n=5)


def _barrel(x, y, z, s=0.13, h=0.3):
    cone("plank", (x, y, z + h * 0.25), s * 0.84, s, h * 0.5, n=8)
    cone("plank", (x, y, z + h * 0.75), s, s * 0.84, h * 0.5, n=8)
    cone("iron", (x, y, z + h * 0.5), s * 1.05, s * 1.05, h * 0.14, n=8)
    cone("goods", (x, y, z + h), s * 0.76, s * 0.7, h * 0.08, n=8)


def _logs(z, length, r, rows):
    """Trunks along y, with sawn ends."""
    for k in range(rows):
        for i in range(rows - k):
            x, up = (i - (rows - k - 1) / 2) * r * 2.02, z + r + k * r * 1.74
            limb("goods", (x, -length / 2, up), (x, length / 2, up), r, n=6)
            limb("woodlight", (x, -length / 2 - 0.008, up), (x, length / 2 + 0.008, up), r * 0.74, n=6)


def _boards(z, w, length, layers):
    for k in range(layers):
        for i in range(3):
            box("goods", ((i - 1) * w / 3, 0.012 * ((k + i) % 2), z + 0.03 + k * 0.066), (w / 3 - 0.014, length, 0.052))


def _heap(w, d, h, seed, y=0.0):
    """A heap of lumps on w by d."""
    rnd = random.Random(seed)
    cone("goods", (0, y, h * 0.4), 0.5, 0.2, h * 0.8, n=7)
    bpy.context.object.scale = (w, d, 1)
    for _ in range(7):
        a, q = rnd.uniform(0, 2 * PI), rnd.uniform(0.05, 0.75)
        ball("goods", (w * 0.45 * q * math.cos(a), y + d * 0.45 * q * math.sin(a), h * (0.95 - 0.7 * q)), rnd.uniform(0.045, 0.075), (a, q, a), sub=1)


def _bars(y, z, rows, w=0.1, length=0.26):
    for k in range(rows):
        for i in range(rows - k):
            box("goods", ((i - (rows - k - 1) / 2) * w * 1.08, y, z + 0.035 + k * 0.07), (w, length, 0.065), top=0.78)


@logistics
def parcel_crate():
    _crate(0, 0, 0)


@logistics
def parcel_sack():
    _sack(0, 0, 0, 0.15)


@logistics
def parcel_barrel():
    _barrel(0, 0, 0, 0.14, 0.32)


@logistics
def parcel_logs():
    _logs(0, 0.3, 0.07, 2)


@logistics
def parcel_boards():
    _boards(0, 0.28, 0.3, 3)


@logistics
def parcel_heap():
    _heap(0.3, 0.3, 0.2, 3)


@logistics
def parcel_bars():
    _bars(0, 0, 2, 0.13, 0.28)


@logistics
def load_crates():
    _crate(0, 0.24, 0, 0.31)
    _crate(0, -0.12, 0, 0.29)
    _crate(0.02, 0.08, 0.3, 0.24)


@logistics
def load_sacks():
    for y in (-0.27, 0.0, 0.27):
        _sack(-0.07, y, 0, 0.115)
        _sack(0.07, y + 0.03, 0, 0.115)
    for y in (-0.12, 0.17):
        _sack(0, y, 0.15, 0.115)


@logistics
def load_barrels():
    for y in (-0.22, 0.2):
        _barrel(-0.08, y - 0.06, 0, 0.082, 0.34)
        _barrel(0.08, y + 0.06, 0, 0.082, 0.34)


@logistics
def load_logs():
    _logs(0, 0.98, 0.056, 3)
    for y in (-0.25, 0.25):
        box("timberdark", (0, y, 0.2), (0.24, 0.025, 0.24), top=0.4)


@logistics
def load_boards():
    _boards(0, 0.3, 0.96, 4)


@logistics
def load_heap():
    box("goods", (0, 0, 0.06), (0.32, 0.8, 0.12))
    _heap(0.31, 0.42, 0.33, 5, -0.18)
    _heap(0.31, 0.42, 0.3, 8, 0.19)


@logistics
def load_bars():
    for y in (-0.27, 0.0, 0.27):
        _bars(y, 0, 3)


# --- Roads ------------------------------------------------------------------------

# A piece covers one cell of 1 m. Its open sides are flush with the cell's edge, so that pieces meet.
# Seen from above, y is up: end opens to -Y, straight to -Y and +Y, turn to -Y and +X, t to all but
# +Y. Every piece is an outline as seen from its middle, so that it stays one cheap surface.

NORTH, EAST, SOUTH, WEST = (0, 1), (1, 0), (0, -1), (-1, 0)
SHAPES = {
    "single": (),
    "end": (SOUTH,),
    "straight": (NORTH, SOUTH),
    "turn": (SOUTH, EAST),
    "t": (SOUTH, EAST, WEST),
    "cross": (NORTH, EAST, SOUTH, WEST),
}


def _outline(open_sides, half, ragged=0.0, seed=1):
    """The corners of a piece, anticlockwise: `half` wide on closed sides, up to the edge on open ones."""
    rnd = random.Random(seed)
    points = []
    for side in (EAST, NORTH, WEST, SOUTH):
        (nx, ny), (tx, ty) = side, (-side[1], side[0])  # outward and along, anticlockwise
        after = (tx, ty)
        reach = 0.5 if side in open_sides else half

        def spot(out, along, nx=nx, ny=ny, tx=tx, ty=ty):
            return nx * out + tx * along, ny * out + ty * along

        if side in open_sides:
            points += [spot(0.5, -half), spot(0.5, half)]
        else:
            for along in (-0.25, 0.0, 0.25):
                points.append(spot(reach + rnd.uniform(-ragged, ragged), along))
        if after not in open_sides and side not in open_sides:
            points.append(spot(half - 0.05, half - 0.05))
        elif after in open_sides and side in open_sides:
            points.append(spot(half, half))
    return points


def _bed(m, open_sides, half, height, ragged=0.0, seed=1, slope=0.05):
    """The flat top of a piece and the slope from it down to the ground."""
    points = _outline(open_sides, half, ragged, seed)
    n = len(points)
    low = [
        (x + slope * _sign(x, half), y + slope * _sign(y, half), 0.0)
        for x, y in points
    ]
    verts = [(0, 0, height), *((x, y, height) for x, y in points), *low]
    faces = []
    for i in range(n):
        j = (i + 1) % n
        faces.append((0, 1 + i, 1 + j))
        (ax, ay), (bx, by) = points[i], points[j]
        on_edge = any(abs(a) > 0.499 and abs(a - b) < 1e-6 for a, b in ((ax, bx), (ay, by)))
        if not on_edge:
            faces.append((1 + i, 1 + n + i, 1 + n + j, 1 + j))
    surface(m, verts, faces)


def _sign(value, half):
    """Which way the slope goes from a corner: outward from a closed side, never past the cell's edge."""
    return 0 if abs(value) > 0.499 or abs(value) < half - 0.08 else math.copysign(1, value)


def _strip(m, points, w, z):
    """A flat band along points."""
    verts, faces = [], []
    for i, (x, y) in enumerate(points):
        (ax, ay), (bx, by) = points[max(i - 1, 0)], points[min(i + 1, len(points) - 1)]
        length = math.hypot(bx - ax, by - ay)
        nx, ny = -(by - ay) / length * w / 2, (bx - ax) / length * w / 2
        verts += [(x + nx, y + ny, z), (x - nx, y - ny, z)]
        if i:
            faces.append((2 * i - 2, 2 * i - 1, 2 * i + 1, 2 * i))
    surface(m, verts, faces)


def _lines(shape, offsets):
    """The lines along which Carts go through a piece, for each distance from the middle of the road."""
    lines = []
    if shape == "turn":
        for o in offsets:
            r = 0.5 + o
            lines.append([(0.5 - r * math.cos(a * PI / 10), -0.5 + r * math.sin(a * PI / 10)) for a in range(6)])
        return lines
    if shape == "straight":
        return [[(o, -0.5), (o, 0.5)] for o in offsets]
    if shape == "end":
        return [[(o, -0.5), (o, 0.25)] for o in offsets]
    if shape == "single":
        return [[(o, -0.28), (o, 0.28)] for o in offsets]
    lines = [[(-0.5, o), (0.5, o)] for o in offsets]
    return lines + [[(o, -0.5), (o, 0.5 if shape == "cross" else min(offsets))] for o in offsets]


def _dirt(shape):
    _bed("track", SHAPES[shape], 0.43, 0.025, 0.035, seed=len(shape))
    for line in _lines(shape, (-0.23, 0.23)):
        _strip("rut", line, 0.13, 0.031)


def _paved(shape):
    open_sides = SHAPES[shape]
    _bed("pavingdark", open_sides, 0.47, 0.02, slope=0.02)
    rnd = random.Random(shape)
    limits = [0.5 if side in open_sides else 0.41 for side in (WEST, EAST, SOUTH, NORTH)]
    for row in range(4):
        y0, y1 = -0.5 + row * 0.25, -0.25 + row * 0.25
        cuts = [-0.5, -0.17, 0.17, 0.5] if row % 2 else [-0.5, -0.33, 0.0, 0.33, 0.5]
        for a, b in zip(cuts, cuts[1:]):
            # A gap round each stone, but none on the cell's edge, where its other half follows.
            left = max(a + (0 if a == -0.5 else 0.014), -limits[0])
            right = min(b - (0 if b == 0.5 else 0.014), limits[1])
            low, high = max(y0 + 0.014, -limits[2]), min(y1 - 0.014, limits[3])
            z = 0.034 + rnd.uniform(0, 0.008)
            _stone("cobblelight" if rnd.random() < 0.3 else "cobble", left, right, low, high, z)
    for side in (NORTH, EAST, SOUTH, WEST):
        if side in open_sides:
            continue
        for i in range(3):
            a, b = -0.5 + i / 3 + 0.008, -0.5 + (i + 1) / 3 - 0.008
            inner, outer = 0.42, 0.495
            xs, ys = ((a, b), (inner, outer)) if side[1] else ((inner, outer), (a, b))
            if sum(side) < 0:
                xs, ys = ((xs, (-outer, -inner)) if side[1] else ((-outer, -inner), ys))
            _stone("kerb", *xs, *ys, 0.06)


def _stone(m, x0, x1, y0, y1, z):
    """The top and the four sides of a stone."""
    low = [(x0, y0, 0), (x1, y0, 0), (x1, y1, 0), (x0, y1, 0)]
    verts = low + [(x, y, z) for x, y, _ in low]
    surface(m, verts, [(4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)])


RAILS = (-0.4, -0.1, 0.1, 0.4)  # Two narrow tracks, one for each file.


def _rail_line(points):
    for (ax, ay), (bx, by) in zip(points, points[1:]):
        length, turn = math.hypot(bx - ax, by - ay), math.atan2(by - ay, bx - ax)
        box("rail", ((ax + bx) / 2, (ay + by) / 2, 0.095), (length + 0.004, 0.036, 0.04), (0, 0, turn))


def _sleepers(turned=False, spots=(-0.375, -0.125, 0.125, 0.375)):
    for s in spots:
        box("sleeper", (s, 0, 0.055) if turned else (0, s, 0.055), (0.1, 0.94, 0.04) if turned else (0.94, 0.1, 0.04))


def _rail(shape):
    _bed("ballast", SHAPES[shape], 0.47, 0.045, slope=0.03)
    if shape == "turn":
        for i in range(4):
            a = (i + 0.5) * PI / 8
            box("sleeper", (0.5 - 0.52 * math.cos(a), -0.5 + 0.52 * math.sin(a), 0.055), (0.8, 0.09, 0.04), (0, 0, -a))
    elif shape in ("t", "cross"):
        _sleepers(turned=True)
        spots = (-0.375,) if shape == "t" else (-0.4, 0.4)
        for y in spots:
            for x in (-0.25, 0.0, 0.25):
                box("sleeper", (x, y, 0.055), (0.15, 0.09, 0.038))
    else:
        _sleepers()
    if shape == "t":
        # Straight on from side to side, and round each corner in the file nearest to it.
        for o in RAILS:
            _rail_line([(-0.5, o), (0.5, o)])
        for s in (-1, 1):
            for r in (0.1, 0.4):
                _rail_line([(s * (0.5 - r * math.cos(a * PI / 8)), -0.5 + r * math.sin(a * PI / 8)) for a in range(5)])
        return
    for line in _lines(shape, RAILS):
        _rail_line(line)
    if shape in ("end", "single"):
        for y in (0.33,) if shape == "end" else (0.36, -0.36):
            box("timberdark", (0, y, 0.17), (0.92, 0.1, 0.16))
            for x in (-0.25, 0.25):
                box("red", (x, y, 0.19), (0.24, 0.12, 0.13))


for _kind, _make in (("dirt", _dirt), ("paved", _paved), ("rail", _rail)):
    for _shape in SHAPES:
        build_models.MODELS[f"logistics_{_kind}_{_shape}"] = (lambda make=_make, shape=_shape: make(shape), None)


@logistics
def rail_crossing():
    """Rail-bed along y with a deck of planks, on which a road crosses along x."""
    _rail("straight")
    for x, w in ((-0.25, 0.23), (0, 0.13), (0.25, 0.23), (-0.462, 0.076), (0.462, 0.076)):
        for i in range(3):
            box("woodlight", (x, -0.24 + i * 0.24, 0.085), (w, 0.22, 0.06))
    for s in (-1, 1):
        x, y = 0.45 * s, -0.45 * s
        for k in range(4):
            box("white" if k % 2 else "red", (x, y, 0.09 + k * 0.17), (0.07, 0.07, 0.17))
        for turn in (-1, 1):
            box("white", (x, y - 0.045, 0.82), (0.3, 0.03, 0.07), (0, turn * PI / 4, 0))


@logistics
def right_of_way():
    """A post whose arrow lies flat on top, along the road that goes first. It stands in a corner of a crossing."""
    box("stonedark", (0, 0, 0.05), (0.16, 0.16, 0.1))
    limb("timber", (0, 0, 0.05), (0, 0, 0.98), 0.032, n=5)
    box("side_color", (0, 0, 1.0), (0.31, 0.31, 0.05), (0, 0, PI / 4))
    box("white", (0, 0, 1.03), (0.07, 0.2, 0.03))
    for s in (-1, 1):
        z = 1.045
        surface("white", [(-0.1, 0.08 * s, z), (0.1, 0.08 * s, z), (0, 0.2 * s, z)], [(0, 1, 2) if s > 0 else (1, 0, 2)])


# --- Hauling -----------------------------------------------------------------------


@logistics
def cart_yard():
    """An open workshop with wheels on its wall, a Cart on blocks and a muddy yard. 6 by 6, scaled to 4 cells."""
    box("dirt", (0, 0, 0.03), (6.0, 6.0, 0.06))
    for x, y, w, d in ((-1.5, -2.2, 1.6, 0.9), (1.7, -0.4, 1.9, 1.2)):
        cone("earth", (x, y, 0.045), 1, 1, 0.05, n=9)
        bpy.context.object.scale = (w * 0.6, d * 0.6, 1)
    # The workshop
    for x in (-2.7, 0, 2.7):
        for y in (0.6, 2.7):
            limb("timber", (x, y, 0), (x, y, 2.3), 0.11)
    box("timberdark", (0, 2.75, 1.2), (5.4, 0.1, 2.2))
    for x in (-2.75, 2.75):
        box("timberdark", (x, 1.9, 0.9), (0.1, 1.7, 1.6))
    box("timber", (0, 0.6, 2.3), (5.5, 0.16, 0.16))
    roof("slate", 0, 1.65, 2.35, 5.3, 2.1, 0.95, 0.12, 0.3, ribs=2)
    a = math.atan2(0.95, 1.05)
    for s in (-1, 1):
        box("side_color", (1.7, 1.65 + s * 0.62, 2.35 + 0.95 - 0.52), (0.9, 1.72, 0.1), (-s * a, 0, 0))
    # A wheel over the door tells from afar what it is.
    with at(-1.3, 0.75, 3.2, -PI / 2, 1.7, tilt=(0, -0.75)):
        ring("woodlight", (0, 0, 0), 0.5, 0.075, (0, PI / 2, 0), 14)
        for k in range(3):
            t = k * PI / 3
            limb("woodlight", (0, 0.5 * math.cos(t), 0.5 * math.sin(t)), (0, -0.5 * math.cos(t), -0.5 * math.sin(t)), 0.045, n=4)
        limb("iron", (-0.1, 0, 0), (0.1, 0, 0), 0.12, n=8)
    # Work: a bench, boards, and wheels against the fence
    box("plank", (-1.3, 1.2, 0.85), (1.9, 0.7, 0.1))
    for x in (-2.1, -0.5):
        box("timber", (x, 1.2, 0.42), (0.12, 0.6, 0.84))
    for k in range(4):
        box("woodlight", (2.35, -2.0 + 0.04 * (k % 2), 0.13 + k * 0.12), (0.9, 1.9, 0.1))
    for y in (-2.6, -1.4, -0.2):
        limb("timber", (-2.85, y, 0), (-2.85, y, 1.15), 0.08, n=5)
    for z in (0.5, 0.95):
        box("plank", (-2.85, -1.4, z), (0.07, 2.6, 0.16))
    for y in (-2.1, -1.2, -0.35):
        with at(-2.55, y, 0.56, 0, 1.1, tilt=(0, 0.3)):
            wheel(0, 0, 0, 0.42)
    # The Cart being mended, without its front wheels: as large as the real ones
    with at(0.1, -1.1, 0.12, 0.35, 1.6):
        _yard_cart()


def _yard_cart():
    box("plank", (0, 0, 0.30), (0.36, 0.88, 0.05))
    for s in (-1, 1):
        box("plank", (0.185 * s, 0, 0.40), (0.03, 0.88, 0.16))
        box("side_color", (0.185 * s, 0.02, 0.49), (0.06, 0.62, 0.04))
        limb("plank", (0.14 * s, -0.42, 0.3), (0.21 * s, -0.78, 0.12), 0.018, n=4)
        _wheel((0.222 * s, 0.27, 0.18))
    box("plank", (0, 0.425, 0.41), (0.36, 0.03, 0.18))
    box("timberdark", (0, -0.27, 0.14), (0.42, 0.12, 0.28))


@logistics
def front_depot():
    """Crates and a rack of Ammo under a canvas, behind sandbags, with a tall flag. 2 by 2."""
    for i in range(5):
        box("plank", (0, -0.62 + i * 0.35, 0.04), (1.8, 0.3, 0.06))
    for x in (-0.82, 0.82):
        limb("timber", (x, 0.82, 0), (x, 0.82, 1.35), 0.04, n=5)
        limb("timber", (x, 0.02, 0), (x, 0.02, 1.0), 0.035, n=5)
    tilt = math.atan2(0.35, 0.8)
    for i in range(5):
        x = -0.72 + i * 0.36
        box("side_color" if i % 2 else "canvas", (x, 0.42, 1.2), (0.36, 1.02, 0.045), (tilt, 0, 0))
    box("canvasdark", (0, 0.83, 0.7), (1.7, 0.04, 1.2))
    # What it is for: Ammo, Rations and Mana within reach of the front
    for x, y, z in ((-0.55, 0.35, 0.07), (-0.2, 0.42, 0.07), (-0.4, 0.4, 0.42)):
        box("moss", (x, y, z + 0.16), (0.32, 0.42, 0.3))
        box("dark", (x, y, z + 0.16), (0.34, 0.08, 0.32))
    for i in range(4):
        cone("gold", (-0.68 + i * 0.13, -0.18, 0.27), 0.05, 0.05, 0.26, n=7)
        cone("orange", (-0.68 + i * 0.13, -0.18, 0.46), 0.05, 0.005, 0.12, n=7)
    box("dark", (-0.485, -0.18, 0.13), (0.62, 0.24, 0.14))
    for x, y in ((0.2, 0.4), (0.48, 0.45), (0.35, 0.15)):
        sack(x, y, 0.07, 0.16)
    barrel_at = (0.68, 0.12)
    cone("teal", (*barrel_at, 0.25), 0.13, 0.13, 0.36, n=9)
    cone("glow_blue", (*barrel_at, 0.45), 0.1, 0.1, 0.05, n=9)
    # Sandbags along the front, with a way in
    for k, xs in enumerate(((-0.78, -0.5, -0.22, 0.6, 0.82), (-0.64, -0.36, 0.72))):
        for x in xs:
            ball("sack", (x, -0.78, 0.08 + k * 0.13), (0.16, 0.1, 0.085), (0, 0, x), sub=1)
    limb("timberdark", (0.86, -0.42, 0), (0.86, -0.42, 2.15), 0.032, 0.022, n=5)
    box("side_color", (0.6, -0.42, 1.95), (0.5, 0.03, 0.34))


# --- Power ------------------------------------------------------------------------


@logistics
def generator():
    """A boiler with its fire at the front, a flywheel and one chimney. 4 by 2.6, scaled to 3 cells."""
    box("concrete", (0, 0, 0.1), (4.0, 2.6, 0.2))
    limb("iron", (-0.95, 0.35, 1.15), (1.25, 0.35, 1.15), 0.8, n=12)
    for x in (-0.55, 0.2, 0.95):
        limb("copper", (x - 0.06, 0.35, 1.15), (x + 0.06, 0.35, 1.15), 0.84, n=12)
    for x in (-0.3, 0.8):
        box("iron", (x, 0.35, 0.35), (0.3, 1.2, 0.4))
    _furnace(-1.4, 0.2)
    limb("brick", (-1.4, 0.55, 1.45), (-1.4, 0.55, 3.75), 0.38, 0.28, n=9)
    _chimney_top(-1.4, 0.55, 3.75, 0.36)
    # The flywheel two Workers turn at a cold start, and the dynamo with its lamp
    _flywheel(0.35, -0.75, 1.05, 0.72)
    box("dark", (1.45, -0.75, 0.5), (0.8, 0.8, 0.7))
    box("side_color", (1.45, -0.75, 0.91), (0.86, 0.86, 0.12))
    ball("lamp", (1.45, -0.75, 1.08), 0.16, sub=1)
    path("copper", [(1.0, 0.35, 1.9), (1.0, 0.35, 2.25), (1.65, 0.35, 2.25), (1.65, 0.35, 0.3)], 0.07)
    # Fuel
    box("plank", (-1.4, -1.16, 0.32), (1.0, 0.08, 0.36))
    for x in (-1.88, -0.92):
        box("plank", (x, -0.92, 0.32), (0.08, 0.5, 0.36))
    heap("coal", -1.4, -0.9, 0.18, 0.42, 0.34, 5, 8)


def _furnace(x, y, m="brick"):
    """A firebox whose open door shows the fire at the front and in a slot on top."""
    box(m, (x, y, 0.78), (1.0, 1.3, 1.2))
    box("stonedark", (x, y, 1.43), (1.14, 1.44, 0.14))
    box("iron", (x, y - 0.66, 0.85), (0.84, 0.08, 0.8))
    box("lamp", (x, y - 0.7, 0.87), (0.6, 0.06, 0.55))
    for q in (-0.15, 0.15):
        box("iron", (x + q, y - 0.74, 0.87), (0.05, 0.03, 0.56))
    box("lamp", (x, y - 0.5, 1.51), (0.6, 0.16, 0.04))


def _chimney_top(x, y, z, r):
    ring("stonedark", (x, y, z), r, 0.1, n=9)
    cone("black", (x, y, z), r * 0.85, r * 0.85, 0.06, n=9)
    cone("lamp", (x, y, z + 0.035), r * 0.5, r * 0.5, 0.03, n=7)


def _flywheel(x, y, z, r):
    with at(x, y, z):
        ring("iron", (0, 0, 0), r, 0.1, (PI / 2, 0, 0), 16)
        for k in range(3):
            t = k * PI / 3
            limb("iron", (r * math.cos(t), 0, r * math.sin(t)), (-r * math.cos(t), 0, -r * math.sin(t)), 0.05, n=4)
        limb("steel", (0, -0.14, 0), (0, 0.5, 0), 0.12, n=8)


@logistics
def generator_large():
    """A power house: a brick hall with a glass roof light, two tall chimneys, and two boilers in front. 5 by 4."""
    box("concrete", (0, 0, 0.08), (4.9, 3.9, 0.16))
    box("brick", (0.45, 0.95, 1.15), (3.8, 1.7, 2.1))
    box("stonedark", (0.45, 0.95, 2.24), (3.96, 1.86, 0.14))
    box("side_color", (1.95, 0.95, 2.34), (0.62, 1.86, 0.08))
    box("iron", (0.35, 0.95, 2.42), (2.1, 0.9, 0.3))
    for x in (-0.35, 0.35, 1.05):
        box("lamp", (x, 0.95, 2.58), (0.55, 0.7, 0.05))
    for x in (-0.95, 0.15, 1.25):
        limb("iron", (x + 0.35, -1.3, 0.75), (x + 0.35, 0.15, 0.75), 0.46, n=10)
        limb("copper", (x + 0.35, -0.75, 0.75), (x + 0.35, -0.65, 0.75), 0.49, n=10)
        limb("dark", (x + 0.35, -1.34, 0.75), (x + 0.35, -1.3, 0.75), 0.42, n=10)
        box("lamp", (x + 0.35, -1.36, 0.7), (0.38, 0.05, 0.3))
        box("concrete", (x + 0.35, -0.55, 0.25), (0.6, 1.3, 0.3))
    for y in (0.35, 1.45):
        box("stonedark", (-1.95, y, 0.4), (0.92, 0.92, 0.6))
        limb("brick", (-1.95, y, 0.6), (-1.95, y, 4.5), 0.38, 0.25, n=9)
        limb("stonelight", (-1.95, y, 3.75), (-1.95, y, 3.95), 0.31, n=9)
        _chimney_top(-1.95, y, 4.5, 0.3)
    # Insulators where the power leaves
    for x in (-0.9, -0.6):
        cone("stonelight", (x, 0.4, 2.45), 0.09, 0.06, 0.3, n=7)
    # The coal bunker
    box("plank", (-1.95, -1.72, 0.32), (0.95, 0.07, 0.36))
    for x in (-2.4, -1.5):
        box("plank", (x, -1.2, 0.32), (0.07, 1.0, 0.36))
    heap("coal", -1.95, -1.2, 0.14, 0.42, 0.4, 5, 8)


def _wire_crown(z, reach, r):
    """Insulators round the top of a mast. A wire from any side ends in its middle, at z."""
    for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        limb("timber", (0, 0, z - 0.2), (reach * sx, reach * sy, z - 0.13), r * 0.45, n=4)
        cone("stonelight", (reach * sx, reach * sy, z - 0.05), r, r * 0.75, 0.16, n=7)
    cone("stonelight", (0, 0, z), r * 1.3, r * 0.9, 0.2, n=8)
    ball("lamp", (0, 0, z + 0.2), r * 1.5, sub=1)


@logistics
def pylon():
    """A timber mast on one cell. Wires meet at 3.0, under its lamp."""
    box("concrete", (0, 0, 0.09), (0.46, 0.46, 0.18))
    limb("timber", (0, 0, 0.1), (0, 0, 2.95), 0.085, 0.055, n=6)
    for sx, sy in ((1, 1), (-1, -1), (1, -1), (-1, 1)):
        limb("timberdark", (0.32 * sx, 0.32 * sy, 0), (0.03 * sx, 0.03 * sy, 1.15), 0.035, n=4)
    box("side_color", (0, 0, 1.75), (0.26, 0.26, 0.42), top=0.85)
    _wire_crown(3.0, 0.32, 0.07)


@logistics
def pylon_high():
    """A steel lattice on two cells, far above the roofs. Wires meet at 5.4."""
    h = 5.2
    for sx in (1, -1):
        for sy in (1, -1):
            box("concrete", (0.72 * sx, 0.72 * sy, 0.12), (0.34, 0.34, 0.24))
            limb("steel", (0.72 * sx, 0.72 * sy, 0.1), (0.1 * sx, 0.1 * sy, h), 0.055, 0.04, n=4)
    heights = (0.35, 1.75, 2.9, 3.85, 4.6)
    for z0, z1 in zip(heights, heights[1:]):
        a, b = (0.72 - 0.62 * (z - 0.1) / (h - 0.1) for z in (z0, z1))
        for turn in range(4):
            c, s = round(math.cos(turn * PI / 2)), round(math.sin(turn * PI / 2))

            def spot(x, y, z, c=c, s=s):
                return c * x - s * y, s * x + c * y, z

            limb("grey", spot(-a, -a, z0), spot(b, -b, z1), 0.026, n=3)
            limb("grey", spot(-b, -b, z1), spot(b, -b, z1), 0.026, n=3)
    box("side_color", (0, 0, 3.3), (0.86, 0.86, 0.3), top=0.86)
    _wire_crown(5.4, 0.55, 0.1)


@logistics
def accumulator():
    """Four tall jars in an iron frame. The charge, in "lamp_blue", stands from the ground up, so it can be scaled. 2 by 2."""
    box("concrete", (0, 0, 0.1), (1.86, 1.86, 0.2))
    for x in (-0.42, 0.42):
        for y in (-0.42, 0.42):
            cone("lamp_blue", (x, y, 0.8), 0.24, 0.24, 1.6, n=10)
            cone("glass", (x, y, 0.95), 0.31, 0.31, 1.5, n=10)
            cone("copper", (x, y, 0.24), 0.35, 0.33, 0.14, n=10)
            cone("copper", (x, y, 1.72), 0.34, 0.22, 0.16, n=10)
            cone("stonelight", (x, y, 1.88), 0.09, 0.07, 0.2, n=7)
    for x in (-0.86, 0.86):
        for y in (-0.86, 0.86):
            box("iron", (x, y, 1.0), (0.1, 0.1, 1.7))
    for s in (-1, 1):
        box("iron", (0, 0.86 * s, 1.84), (1.82, 0.1, 0.1))
        box("iron", (0.86 * s, 0, 1.84), (0.1, 1.82, 0.1))
        box("side_color", (0, 0.86 * s, 1.91), (1.3, 0.16, 0.06))
    # The bars that join the jars
    for y in (-0.42, 0.42):
        limb("copper", (-0.42, y, 1.96), (0.42, y, 1.96), 0.035, n=5)
    limb("copper", (0, -0.42, 1.96), (0, 0.42, 1.96), 0.035, n=5)


@logistics
def charging_station():
    """Two pads with glowing rings, and the charger between them under a narrow roof, so that both
    pads are in sight from every side. 4 by 3."""
    box("concrete", (0, 0, 0.05), (3.8, 2.8, 0.1))
    for y in (-1.34, 1.34):
        for k in range(9):
            box("gold" if k % 2 else "coal", (-1.68 + k * 0.42, y, 0.09), (0.42, 0.12, 0.06))
    box("grey", (0, 0, 0.75), (0.8, 2.0, 1.3))
    box("slate", (0, 0, 1.56), (1.1, 2.5, 0.09))
    box("side_color", (0, 0, 1.62), (1.0, 1.1, 0.07))
    for y in (-0.8, 0.8):
        limb("lamp_blue", (0, y, 1.55), (0, y, 1.78), 0.16, 0.12, n=8)
    for s in (-1, 1):
        x = 1.2 * s
        cone("iron", (x, 0, 0.14), 0.66, 0.6, 0.1, n=14)
        ring("lamp_blue", (x, 0, 0.2), 0.48, 0.055, n=16)
        # A bolt on the pad, seen from above
        bolt = ((0.08, 0.28), (-0.16, -0.05), (-0.02, -0.05), (-0.08, -0.28), (0.16, 0.05), (0.02, 0.05))
        surface("gold", [(x + dx * 1.1, dy * 1.1, 0.2) for dx, dy in bolt], [(0, 1, 2, 5), (5, 2, 3, 4)])
        # The panel and the cable that goes into a Robot's back
        box("dark", (0.42 * s, 0, 0.85), (0.08, 0.9, 0.9))
        limb("copper", (0.44 * s, 0.1, 1.0), (0.49 * s, 0.1, 1.0), 0.18, n=10)
        limb("lamp", (0.46 * s, 0.1, 1.0), (0.51 * s, 0.1, 1.0), 0.1, n=8)
        path("coal", [(0.45 * s, -0.25, 1.05), (0.72 * s, -0.45, 0.95), (0.8 * s, -0.5, 0.15)], 0.04, n=5)
    # Jars of the feed from the network
    for x in (-0.24, 0.0, 0.24):
        for y in (-1.12, 1.12):
            limb("copper", (x, y, 0.1), (x, y, 0.95), 0.11, n=8)


# --- Upgrades of a production building --------------------------------------------------

# They stand on 1.2 by 1.2 in a back corner of a building's footprint and reach over every roof.


@logistics
def upgrade_bigger():
    """A second machine house: dark, square, with two smoking stacks."""
    box("brick", (0, 0, 1.45), (1.15, 1.15, 2.9))
    box("stonedark", (0, 0, 2.95), (1.28, 1.28, 0.16))
    box("iron", (0, -0.6, 1.9), (0.7, 0.08, 0.9))
    box("glow_amber", (0, -0.64, 1.9), (0.54, 0.04, 0.74))
    for q in (-0.14, 0.14):
        box("iron", (q, -0.67, 1.9), (0.05, 0.03, 0.76))
    for x in (-0.3, 0.3):
        limb("dark", (x, 0.1, 2.95), (x, 0.1, 5.0), 0.23, 0.2, n=10)
        limb("gold", (x, 0.1, 4.45), (x, 0.1, 4.65), 0.235, n=10)
        cone("iron", (x, 0.1, 5.02), 0.27, 0.27, 0.14, n=10)
        cone("black", (x, 0.1, 5.1), 0.18, 0.18, 0.04, n=8)
    # It needs power.
    for x in (-0.35, 0, 0.35):
        cone("stonelight", (x, -0.42, 3.13), 0.07, 0.05, 0.22, n=6)


@logistics
def upgrade_cleaner():
    """A filter: a white, round drum with green bands and a cap that lets nothing out."""
    for a in range(4):
        x, y = 0.38 * math.cos(a * PI / 2 + PI / 4), 0.38 * math.sin(a * PI / 2 + PI / 4)
        limb("grey", (x, y, 0), (x, y, 2.0), 0.06, n=5)
    cone("filter", (0, 0, 1.75), 0.2, 0.56, 0.5, n=12)
    cone("filter", (0, 0, 2.9), 0.56, 0.56, 1.8, n=12)
    for z in (2.3, 3.5):
        cone("filtergreen", (0, 0, z), 0.6, 0.6, 0.22, n=12)
    cone("filtergreen", (0, 0, 4.0), 0.64, 0.12, 0.42, n=12)
    cone("filter", (0, 0, 4.28), 0.13, 0.13, 0.2, n=8)
    path("filter", [(0, -0.45, 3.05), (0, -0.58, 2.7), (0, -0.58, 0.0)], 0.09, n=8)
