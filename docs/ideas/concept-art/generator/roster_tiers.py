"""The HQ through its four Tiers in Long Combined, for the living Factions and for the Clankers. See rosters.py.

The living halls are the pictures of docs/ideas/modes/art/long-combined/models.py, whose parts this
reads, moved together until they stand on the square footprint every HQ has: no slab, nobody in
front, no rails. The Clankers have no picture there: theirs is one machine hall that gets more on top
with every version. tools/export_models.py scales each to the footprint. The side colour lies on
top, where the game's camera sees it.
"""

import bpy
import build_models
from build_models import PI
from mathutils import Matrix, Vector
from roster_logistics import P

build_models.MODELS.clear()  # Those of roster_logistics.py stay in logistics.blend.
P["person"] = lambda *_, **__: None
at, ball, barrel, box, cone, crate, limb, ring = (
    P[n] for n in ("at", "ball", "barrel", "box", "cone", "crate", "limb", "ring")
)
banner, chimney, prism, window = (P[n] for n in ("banner", "chimney", "prism", "window"))


def tier(make):
    """Registers the decorated function as tiers_<its name>."""
    build_models.MODELS[f"tiers_{make.__name__}"] = (make, None)
    return make


def picture(name, moved):
    """Builds picture `name` and asks `moved` about each part, by its material and its middle: where
    it goes from there, or None to leave it out."""
    before = set(bpy.data.objects)
    P[name]()
    bpy.context.view_layer.update()
    for part in set(bpy.data.objects) - before:
        middle = part.matrix_world @ (sum((Vector(c) for c in part.bound_box), Vector()) / 8)
        by = moved(part.data.materials[0].name, middle)
        if by is None:
            bpy.data.objects.remove(part)
        else:
            part.matrix_world = Matrix.Translation(by) @ part.matrix_world


STAY = (0, 0, 0)


# --- The living -----------------------------------------------------------------


@tier
def outpost():
    picture("hq_outpost", lambda m, at_: None if m == "earth" else STAY)
    # A band in the side colour over both slopes of the canvas.
    for s in (1, -1):
        box("side_color", (-0.65 + 0.66 * s, 0.35, 1.6), (0.05, 0.62, 2.05), rot=(0, 0.78 * -s, 0))


@tier
def settlement():
    def moved(m, middle):
        if m == "earth" or (middle.x > 2.3 and middle.y < 2 and middle.z < 2.2):
            return None  # The slab, and the old tent beside the hall.
        return (0.5, 0.1, 0) if middle.x < -2.0 and middle.y < -1.6 else STAY  # The bell.

    picture("hq_settlement", moved)
    box("side_color", (0, -1.66, 2.27), (1.8, 0.86, 0.06), rot=(0.3, 0, 0))
    box("side_color", (0, 0.3, 3.93), (5.15, 0.34, 0.14))
    # What is left of the tent keeps the rain off the crates.
    box("canvas", (1.75, -1.72, 1.35), (1.3, 1.0, 0.07), rot=(0.35, 0, 0))
    for x in (1.2, 2.3):
        limb("timber", (x, -2.12, 0), (x, -2.12, 1.2), 0.05)
    crate(1.5, -1.75, 0, 0.55, 0.1)
    crate(2.05, -1.7, 0, 0.5, -0.1)


@tier
def town():
    def moved(m, middle):
        if m in ("paving", "pavingdark"):
            return None
        # The store wing comes in front of the hall, beside the tower.
        is_wing = middle.x > 2.72 and middle.z < 3 and not _is_hall(middle)
        return (-2.15, -1.25, 0) if is_wing else STAY

    picture("hq_town", moved)
    box("side_color", (1.65, -0.66, 2.86), (2.1, 2.4, 0.06), rot=(0.28, 0, 0))
    box("side_color", (0.3, 0.6, 5.64), (5.55, 0.34, 0.14))
    for s in (1, -1):
        box("side_color", (-1.6, -1.0 + 0.86 * s, 5.5), (1.9, 0.08, 0.22))
        box("side_color", (-1.6 + 0.93 * s, -1.0, 5.5), (0.08, 1.75, 0.22))


def _is_hall(middle):
    """The quoins and beams of the main hall reach as far right as the store wing."""
    return middle.x < 2.85 and middle.y < -1.0


@tier
def capital():
    def moved(m, middle):
        on_the_right = middle.x > 2.6 and middle.y < -1.45 and middle.z < 2.6
        is_lamp = abs(middle.x) > 2.3 and middle.y < -2.5
        if m in ("paving", "pavingdark") or on_the_right or is_lamp:
            return None  # The square, the siding and the lamps.
        if abs(middle.x) > 2.05 and middle.z < 7:  # The wings move in behind the middle block.
            return (-1.75 if middle.x > 0 else 1.75, 0.25, 0)
        return STAY

    with squeezed(0.8, 0.82, 0.9):
        picture("hq_capital", moved)
        for s in (-1, 1):
            box("side_color", (1.95 * s, 0.85, 5.52), (3.3, 0.34, 0.14))
        cone("side_color", (0, 0.7, 8.95), 1.24, 1.16, 0.16, n=8)


class squeezed:
    """Scales every part made inside the block by its own factor for each axis."""

    def __init__(self, x, y, z):
        self.by = Matrix.Diagonal((x, y, z, 1))

    def __enter__(self):
        self.before = set(bpy.data.objects)

    def __exit__(self, *_):
        bpy.context.view_layer.update()
        for part in set(bpy.data.objects) - self.before:
            part.matrix_world = self.by @ part.matrix_world


# --- The Clankers ---------------------------------------------------------------


def _hall(height):
    """The machine hall of every version, on a skirt with a hazard edge."""
    box("dark", (0, 0, 0.18), (3.8, 3.8, 0.36), top=0.96)
    box("steel", (0, 0.1, 0.36 + height / 2), (3.3, 3.1, height), top=0.94)
    for x in (-1.62, 1.62):
        for y in (-1.4, 0.1, 1.6):
            box("grey", (x, y, 0.36 + height / 2), (0.26, 0.26, height), top=0.94)
    box("side_color", (0, 0.1, 0.36 + height * 0.8), (3.36, 3.16, 0.2))
    box("dark", (-0.55, -1.44, 0.98), (1.5, 0.12, 1.24))
    for i in range(4):
        box("grey", (-0.55, -1.51, 0.52 + i * 0.29), (1.36, 0.05, 0.2))
    for i in range(6):
        box("gold" if i % 2 else "black", (-1.18 + i * 0.25, -1.62, 0.4), (0.25, 0.34, 0.07))
    box("glow_blue", (0.95, -1.47, 1.1), (0.62, 0.06, 0.26))
    return 0.36 + height


def _dynamo(x, y, z, r=0.62):
    """The small dynamo that burns nothing: a wheel round a glowing core."""
    box("dark", (x, y, z + 0.1), (r * 2.2, r * 1.5, 0.2))
    cone("grey", (x, y, z + 0.2 + r * 0.8), r * 0.62, r * 0.62, r * 1.3, (0, PI / 2, 0), n=12)
    for s in (-0.42, 0.42):
        ring("side_color", (x + r * s, y, z + 0.2 + r * 0.8), r * 0.74, r * 0.12, (0, PI / 2, 0), 14)
    cone("glow_blue", (x, y, z + 0.2 + r * 0.8), r * 0.3, r * 0.3, r * 1.5, (0, PI / 2, 0), n=10)


def _stack(x, y, z, h, r=0.24):
    cone("dark", (x, y, z + h / 2), r, r * 0.82, h, n=10)
    cone("gold", (x, y, z + h * 0.8), r * 0.96, r * 0.94, 0.12, n=10)
    cone("black", (x, y, z + h + 0.01), r * 0.6, r * 0.6, 0.04, n=10)


def _aerial(x, y, z, h):
    limb("grey", (x, y, z), (x, y, z + h), 0.05, 0.025, n=5)
    for q in (0.62, 0.85):
        limb("grey", (x - 0.24 * q, y, z + h * q), (x + 0.24 * q, y, z + h * q), 0.02, n=4)
    ball("glow_red", (x, y, z + h), 0.08, sub=1)


@tier
def version_1():
    top = _hall(1.35)
    box("grey", (0, 0.1, top + 0.05), (2.9, 2.7, 0.1))
    _dynamo(-0.55, 0.35, top + 0.1)
    _aerial(1.1, 1.05, top, 1.35)
    box("dark", (0.95, -0.2, top + 0.22), (0.8, 0.9, 0.3), top=0.8)
    crate(1.35, -1.72, 0.2, 0.42, 0.2, m="grey")


@tier
def version_2():
    top = _hall(1.6)
    box("dark", (0, 0.1, top + 0.06), (3.0, 2.8, 0.12))
    box("steel", (-0.55, 0.45, top + 0.62), (1.9, 1.7, 1.1), top=0.92)
    box("side_color", (-0.55, 0.45, top + 1.0), (1.86, 1.66, 0.16))
    box("glow_blue", (-0.55, -0.42, top + 0.55), (1.1, 0.06, 0.2))
    _dynamo(-0.55, 0.45, top + 1.17, 0.52)
    for y in (0.0, 0.85):
        _stack(1.05, y, top, 1.75)
    box("grey", (1.05, 0.42, top + 0.25), (0.75, 1.6, 0.4))
    _aerial(-1.3, -0.95, top, 1.5)


@tier
def version_3():
    top = _hall(1.8)
    box("dark", (0, 0.1, top + 0.06), (3.0, 2.8, 0.12))
    # A tower that says how much it makes, on a dial instead of a clock.
    box("steel", (-0.75, 0.2, top + 1.45), (1.45, 1.45, 2.8), top=0.86)
    for z in (0.5, 1.35):
        box("dark", (-0.75, 0.2, top + z), (1.5, 1.5, 0.12))
    limb("white", (-0.75, -0.5, top + 2.15), (-0.75, -0.6, top + 2.15), 0.46, n=16)
    ring("side_color", (-0.75, -0.58, top + 2.15), 0.46, 0.07, (PI / 2, 0, 0), 16)
    limb("red", (-0.75, -0.63, top + 2.15), (-0.48, -0.63, top + 2.42), 0.04, n=4)
    box("side_color", (-0.75, 0.2, top + 2.92), (1.6, 1.6, 0.2))
    _dynamo(-0.75, 0.2, top + 3.02, 0.5)
    for x in (0.55, 1.2):
        _stack(x, 1.05, top, 2.3)
    # A crane arm over the yard.
    cone("dark", (0.95, -0.35, top + 0.3), 0.36, 0.3, 0.5, n=10)
    limb("gold", (0.95, -0.35, top + 0.5), (0.7, -0.5, top + 1.5), 0.1, n=5)
    limb("gold", (0.7, -0.5, top + 1.5), (1.2, -1.5, top + 1.2), 0.08, n=5)
    limb("dark", (1.2, -1.5, top + 1.2), (1.2, -1.5, top + 0.55), 0.02, n=4)
    crate(1.2, -1.5, top + 0.1, 0.45, 0.2, m="grey")


@tier
def version_4():
    top = _hall(2.0)
    box("dark", (0, 0.1, top + 0.06), (3.0, 2.8, 0.12))
    # The core under its dome, with a tower at each corner that holds it.
    cone("steel", (0, 0.1, top + 0.65), 1.28, 1.12, 1.1, n=12)
    ring("side_color", (0, 0.1, top + 1.2), 1.16, 0.12, n=20)
    cone("glow_blue", (0, 0.1, top + 1.7), 0.72, 0.62, 0.95, n=12)
    for k in range(6):
        with at(0, 0.1, 0, k * PI / 3):
            limb("dark", (0.98, 0, top + 1.2), (0.78, 0, top + 2.2), 0.08, n=5)
    cone("steel", (0, 0.1, top + 2.42), 1.02, 0.56, 0.5, n=12)
    cone("side_color", (0, 0.1, top + 2.75), 0.56, 0.36, 0.2, n=12)
    _aerial(0, 0.1, top + 2.8, 1.5)
    for x in (-1.22, 1.22):
        for y in (-0.98, 1.2):
            box("grey", (x, y, top + 0.95), (0.5, 0.5, 1.8), top=0.8)
            box("side_color", (x, y, top + 1.9), (0.5, 0.5, 0.14))
            ball("glow_blue", (x, y, top + 2.12), 0.17, sub=1)
            limb("dark", (x, y, top + 1.6), (x * 0.6, 0.1 + (y - 0.1) * 0.6, top + 1.2), 0.07, n=5)
    for x in (0.7, 1.25):
        limb("white", (x, -1.47, 1.75), (x, -1.53, 1.75), 0.2, n=12)
