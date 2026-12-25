"""The production buildings all Factions share. See rosters.py.

Most are the pictures of docs/ideas/modes/art/production-chains/models.py, which this reads: without
the people and the smoke, who are not part of a building in the match, and with a part in the Side's
colour that the game's camera sees from above. The rest are made here, from the same parts.
"""

from pathlib import Path

import build_models
from build_models import COLORS

SOURCE = Path(__file__).resolve().parents[2] / "modes/art/production-chains/models.py"

# What the people in the pictures hold, by how the line starts. It would hang in the air without them.
HELD = (
    'box("brick", (0.77, -0.68, 1.18)',
    'limb("plank", (-1.95, -2.4, 1.35)',
    'path("tin", [(-0.95, -2.25, 0.75)',
    'limb("plank", (-0.35, -1.95, 1.2)',
    'box("plank", (-1.15, -1.1, 0.97)',
    'limb("iron", (-1.42, -1.48, 1.68)',
    'ball("hot", (-0.32, -1.68, 1.12)',
    'limb("iron", (-1.6, -1.85, 1.2)',
    'box("ice", (-0.85, -1.23, 1.05)',
    'limb("plank", (-0.35, -1.65, 0.95)',
    'path("tin", [(-0.2, -1.62, 1.72)',
    'cone("glass", (-0.04, -1.93, 1.4)',
)


def _pictures():
    """The names of the pictures' module, with its parts and one function per building."""
    text = SOURCE.read_text().split("\nrun(__file__)")[0].split("\nfrom kit import *\n")[1]
    lines = text.split("\n")
    for held in HELD:
        found = [line for line in lines if line.strip().startswith(held)]
        if len(found) != 1:
            raise SystemExit(f"{len(found)} lines of {SOURCE.name} start with {held}")
        lines.remove(found[0])
    names = {
        **vars(build_models),
        "colour": COLORS.__setitem__,
        "model": lambda height: lambda make: make,
        "scene": lambda make: make,
    }
    exec(compile("\n".join(lines), str(SOURCE), "exec"), names)
    names["worker"] = names["smoke"] = lambda *a, **kw: None
    return names


P = _pictures()
C, SN, PI = P["C"], P["SN"], P["PI"]
ball, box, cone, disc, limb, path, prism, ring, shard = (
    P[n] for n in ("ball", "box", "cone", "disc", "limb", "path", "prism", "ring", "shard")
)
barrel, chimney, crate, door, heap, lean, plot, sacks, sign, spokes, stack, win = (
    P[n]
    for n in (
        "barrel",
        "chimney",
        "crate",
        "door",
        "heap",
        "lean",
        "plot",
        "sacks",
        "sign",
        "spokes",
        "stack",
        "win",
    )
)

import math  # noqa: E402


def building(picture=None):
    """Registers the decorated function as production_<its name>, on top of that picture if there is one."""

    def wrap(make):
        def whole():
            if picture:
                P[picture]()
            make()

        build_models.MODELS[f"production_{make.__name__}"] = (whole, None)
        return make

    return wrap


def band(w, d, x=0.0, y=0.0, hf=2.7, hb=2.0, at=0.0, wide=0.55, over=0.3, z=0.14):
    """A strip in the Side's colour from front to back over the roof of a lean() with the same numbers."""
    box(
        "side_color",
        (x + at, y, z + (hf + hb) / 2 + 0.17),
        (wide, math.hypot(hf - hb, d) + 0.66, 0.1),
        rot=(-math.atan2(hf - hb, d), 0, 0),
    )


def saddle(x, y, z, w, d, h, wide=0.5, at=0.0):
    """A strip in the Side's colour over a prism() turned PI/2, whose ridge runs along x."""
    ln = math.hypot(w / 2, h)
    for s in (-1, 1):
        box(
            "side_color",
            (x + at, y + s * w / 4, z + h / 2 + 0.04),
            (wide, ln + 0.08, 0.09),
            rot=(-s * math.atan2(h, w / 2), 0, 0),
        )


# --- From the pictures ----------------------------------------------------------


@building("sawmill")
def sawmill():
    band(4.4, 2.3, 0.1, 0.75, 2.9, 2.1, at=1.2)


@building("brickworks")
def brickworks():
    band(2.2, 1.4, 1.65, 1.1, 2.1, 1.6, wide=0.6)
    ring("side_color", (-0.9, 0.5, 1.62), 1.33, 0.09, n=16)


@building("toolmaker")
def toolmaker():
    band(4.2, 2.2, 0, 0.8, 2.8, 2.1, at=1.0)


@building("farm")
def farm():
    saddle(1.5, 1.75, 1.72, 1.9, 2.6, 0.95)


@building("bakery")
def bakery():
    saddle(0.85, 0.65, 2.1, 2.5, 3.0, 1.15, at=0.6)


@building("weaver")
def weaver():
    band(3.6, 2.2, 0.75, 0.85, 3.0, 2.2, at=0.8)


@building("glassworks")
def glassworks():
    ring("side_color", (0.1, 0.55, 2.2), 0.98, 0.12, n=14)


@building("apothecary")
def apothecary():
    # Its ridge runs from front to back, so the strip goes along it.
    for s in (-1, 1):
        box(
            "side_color",
            (0.55 + s * 0.32, 0.65, 3.62),
            (0.72, 2.16, 0.09),
            rot=(0, s * math.atan2(1.45, 1.25), 0),
        )


@building("parts_workshop")
def parts_workshop():
    band(4.3, 2.3, 0, 0.8, 2.7, 2.2, at=-1.1)


@building("steelworks")
def steelworks():
    box("side_color", (0.4, 1.85, 2.21), (0.9, 1.24, 0.08))


@building("engine_works")
def engine_works():
    box("side_color", (-1.0, 1.65, 3.05), (1.0, 1.04, 0.08))


@building("core_foundry")
def core_foundry():
    ring("side_color", (0, 0.3, 0.5), 1.9, 0.11, n=12)


@building("ice_melter")
def ice_melter():
    cone("side_color", (1.75, 0.75, 2.2), 0.8, 0.45, 0.2, n=16)


@building("paste_vats")
def paste_vats():
    for x, y in ((-1.6, 0.6), (0.05, 0.85), (1.7, 0.6)):
        ring("side_color", (x, y, 1.45), 0.74, 0.09, n=14)


@building("gas_rig")
def gas_rig():
    ring("side_color", (1.65, 0.6, 1.75), 0.93, 0.12, n=18)


@building("stone_saw")
def stone_saw():
    box("side_color", (-0.15, 0.25, 2.68), (0.7, 1.7, 0.09))


@building("hothouse")
def hothouse():
    box("side_color", (0, 0.35, 2.82), (4.3, 0.34, 0.1))


@building("still")
def still():
    band(3.9, 2.0, 0.1, 0.8, 2.8, 2.1, at=1.2)


# --- Made here --------------------------------------------------------------------


def boar(x, y, turn=0.0, k=1.0, fur="bark"):
    """A boar about 1.1 long, with its snout to -Y before the turn."""

    def fig():
        ball(fur, (0, 0.05, 0.5), (0.27, 0.5, 0.3))
        ball(fur, (0, -0.45, 0.5), (0.19, 0.25, 0.21))
        cone("dyered", (0, -0.7, 0.44), 0.1, 0.09, 0.14, rot=(PI / 2, 0, 0), n=7)
        box("log", (0, 0.1, 0.8), (0.1, 0.8, 0.14), top=0.5)
        for s in (-1, 1):
            cone("petrilight", (0.12 * s, -0.66, 0.56), 0.035, 0.0, 0.2, rot=(0.4, 0, 0), n=5)
            cone(fur, (0.13 * s, -0.36, 0.72), 0.07, 0.0, 0.18, n=4)
            for yy in (-0.25, 0.35):
                limb("log", (0.15 * s, yy, 0.35), (0.15 * s, yy, 0.0), 0.075, 0.05, n=5)

    P["at"](fig, x, y, turn, k, z=0.16)


@building()
def boar_pen():
    plot(6.0, 5.6, "earthdark", seed=61)
    lean(2.6, 1.7, 1.5, 1.6, hf=2.0, hb=1.5, roof="slate", side=False)
    band(2.6, 1.7, 1.5, 1.6, 2.0, 1.5)
    ball("grain", (1.5, 1.7, 0.25), (1.0, 0.6, 0.22), sub=1)
    # The fence, with a gate in front.
    posts = [(-2.6 + 1.04 * i, y) for i in range(6) for y in (-2.3, 2.4)] + [
        (x, -2.3 + 0.94 * i) for i in range(1, 5) for x in (-2.6, 2.6)
    ]
    for x, y in posts:
        limb("plankdark", (x, y, 0.1), (x, y, 1.05), 0.08, 0.07)
    for z in (0.45, 0.85):
        for x, w in ((-1.85, 1.6), (1.85, 1.6)):
            box("plank", (x, -2.3, z), (w, 0.07, 0.16))
        box("plank", (0, 2.4, z), (5.2, 0.07, 0.16))
        for x in (-2.6, 2.6):
            box("plank", (x, 0.05, z), (0.07, 4.7, 0.16))
        box("side_color", (0, -2.34, z), (2.0, 0.08, 0.2))
    box("side_color", (0, -2.33, 0.65), (2.05, 0.06, 0.12), rot=(0, 0.2, 0))
    # A mud pool, a trough of Grain and the heap of Manure.
    disc("log", (-1.3, 0.9, 0.17), 1.0, 0.05, 11)
    disc("bark", (-1.25, 0.85, 0.19), 0.72, 0.05, 9)
    box("plankdark", (-0.9, -1.35, 0.38), (2.0, 0.55, 0.4), top=1.1)
    box("grain", (-0.9, -1.35, 0.56), (1.9, 0.44, 0.08))
    heap("log", 2.0, -1.6, 0.5, 0.42, 4, 6)
    boar(-1.4, 0.75, 0.9)
    boar(0.35, 0.1, 2.5, 0.95, "log")
    boar(-0.6, -0.65, 0.15)
    boar(1.55, -0.3, -1.2, 0.8)


@building()
def cookhouse():
    plot(5.4, 4.6, seed=63)
    box("stone", (-0.95, 0.75, 0.32), (2.9, 2.1, 0.36))
    box("plaster", (-0.95, 0.75, 1.2), (2.6, 1.8, 1.5))
    for x in (-2.2, -0.95, 0.3):
        box("plankdark", (x, -0.17, 1.2), (0.13, 0.08, 1.5))
    prism("brickdark", (-0.95, 0.75, 1.95), 2.4, 3.1, 1.05, PI / 2)
    saddle(-0.95, 0.75, 1.95, 2.4, 3.1, 1.05, at=-0.7)
    door(-0.2, 0.75, 1.3, "stone", x=-1.55, z=0.42)
    win(-0.35, -0.2, 1.35, 0.5, 0.4)
    chimney("stone", -0.1, 1.3, 1.9, 1.9, 0.27)
    # A cauldron over the fire, under a frame of its own.
    for t in (0.5, 2.6, 4.7):
        limb(
            "plankdark",
            (1.55 + 0.95 * C(t), -0.15 + 0.95 * SN(t), 0.1),
            (1.55, -0.15, 2.35),
            0.06,
            n=5,
        )
    limb("iron", (1.55, -0.15, 2.3), (1.55, -0.15, 1.5), 0.025, n=4)
    ball("iron", (1.55, -0.15, 0.95), (0.62, 0.62, 0.5))
    ring("tin", (1.55, -0.15, 1.24), 0.53, 0.06, n=14)
    disc("dyered", (1.55, -0.15, 1.27), 0.5, 0.05, 12)
    for i in range(4):
        ball("berry", (1.4 + 0.12 * i, -0.3 + 0.13 * (i % 3), 1.31), 0.08, sub=1)
        t = i * PI / 2 + 0.4
        limb(
            "log", (1.55 + 0.55 * C(t), -0.15 + 0.55 * SN(t), 0.22), (1.55, -0.15, 0.3), 0.09, 0.07
        )
    ball("hot", (1.55, -0.15, 0.34), (0.32, 0.32, 0.16), sub=1)
    # The table where Rations are packed.
    box("plank", (-1.1, -1.5, 0.78), (2.1, 0.75, 0.09))
    for x in (-2.0, -0.2):
        box("plankdark", (x, -1.5, 0.45), (0.1, 0.6, 0.62))
    for i in range(6):
        box(
            "sack",
            (-1.85 + 0.38 * (i % 4) + 0.2 * (i // 4), -1.65 + 0.32 * (i // 4), 0.93),
            (0.28, 0.24, 0.2),
            top=0.8,
        )
    sacks(2.0, 1.4, 3)
    barrel(1.35, 1.65, top="berry")
    crate(1.6, -1.65, s=0.55)
    for i in range(6):
        ball(
            "berry" if i % 3 else "dyered",
            (1.44 + 0.16 * (i % 3), -1.75 + 0.18 * (i // 3), 0.72),
            0.11,
            sub=1,
        )


@building()
def instrument_maker():
    plot(5.2, 4.6, seed=65)
    cone("stone", (0.55, 0.7, 0.4), 1.55, 1.5, 0.55, n=8)
    cone("plaster", (0.55, 0.7, 1.45), 1.38, 1.32, 1.6, n=8)
    for i in range(8):
        t = (i + 0.5) * PI / 4
        limb(
            "plankdark",
            (0.55 + 1.4 * C(t), 0.7 + 1.4 * SN(t), 0.6),
            (0.55 + 1.34 * C(t), 0.7 + 1.34 * SN(t), 2.25),
            0.07,
            n=4,
        )
    door(-0.68, 0.7, 1.25, "plankdark", x=0.55, z=0.5)
    # A dome with a slit, and the largest Instrument of all looking out of it.
    ring("side_color", (0.55, 0.7, 2.3), 1.38, 0.13, n=16)
    ball("copper", (0.55, 0.7, 2.28), (1.32, 1.32, 1.05))
    box("black", (0.55, -0.1, 2.95), (0.5, 1.05, 0.5), rot=(-0.75, 0, 0))
    limb("tin", (0.55, 0.3, 2.75), (0.55, -0.75, 3.75), 0.22, 0.27, n=12)
    limb("glow_blue", (0.55, -0.74, 3.74), (0.55, -0.78, 3.78), 0.21, n=12)
    for a, b in ((0.35, 0.3), (0.75, 0.7)):
        p = (0.55, 0.3 - 1.05 * a, 2.75 + a)
        limb(
            "rust" if a < 0.5 else "gold",
            p,
            (0.55, p[1] - 0.09, p[2] + 0.09),
            0.27 + 0.03 * b,
            n=12,
        )
    # A brass sphere of rings on its stand, and Glass waiting to be ground.
    cone("plankdark", (-1.55, -0.95, 0.5), 0.4, 0.14, 0.75, n=8)
    for r, tilt in ((0.55, 0.0), (0.5, 1.1), (0.45, 2.2)):
        ring("gold", (-1.55, -0.95, 1.4), r, 0.04, rot=(PI / 2 + tilt * 0.3, tilt, 0), n=18)
    shard("glow_blue", (-1.55, -0.95, 1.4), 0.17, 0.62)
    box("plank", (1.45, -1.6, 0.72), (1.7, 0.65, 0.08))
    for x in (0.7, 2.2):
        box("plankdark", (x, -1.6, 0.42), (0.1, 0.5, 0.6))
    for i in range(3):
        ring("gold", (0.9 + 0.5 * i, -1.6, 0.98), 0.17, 0.035, rot=(PI / 2, 0, 0.3), n=12)
        limb("ice", (0.9 + 0.5 * i, -1.62, 0.98), (0.9 + 0.5 * i, -1.58, 0.98), 0.15, n=12)
    crate(-1.9, 0.6)
    for i in range(4):
        shard(
            "glow_blue",
            (-2.05 + 0.11 * i, 0.55 + 0.12 * (i % 2), 0.85),
            0.08,
            0.42,
            rot=(0.3 * (-1) ** i, 0.2 * i - 0.3, 0),
        )


@building()
def fizz_works():
    plot(5.4, 4.6, "rock", seed=67)
    # A round Gas tank and a tall bottle-shaped press, joined by a pipe.
    ball("tin", (-1.45, 0.65, 1.15), (0.92, 0.92, 0.92))
    ring("side_color", (-1.45, 0.65, 1.4), 0.9, 0.12, n=18)
    for i in range(4):
        t = i * PI / 2 + PI / 4
        limb(
            "iron",
            (-1.45 + 0.8 * C(t), 0.65 + 0.8 * SN(t), 0.1),
            (-1.45 + 0.72 * C(t), 0.65 + 0.72 * SN(t), 1.0),
            0.07,
        )
    path(
        "copper",
        [(-1.45, 0.65, 2.05), (-1.45, 0.65, 2.45), (0.2, 0.75, 2.45), (0.6, 0.75, 2.1)],
        0.09,
    )
    cone("iron", (0.95, 0.75, 0.3), 0.95, 0.9, 0.35, n=14)
    cone("copper", (0.95, 0.75, 1.25), 0.8, 0.8, 1.6, n=14)
    cone("copper", (0.95, 0.75, 2.35), 0.8, 0.3, 0.6, n=14)
    cone("copper", (0.95, 0.75, 2.95), 0.3, 0.26, 0.7, n=12)
    cone("side_color", (0.95, 0.75, 3.36), 0.4, 0.36, 0.2, n=12)
    for z in (0.75, 1.75):
        ring("iron", (0.95, 0.75, z), 0.82, 0.05, n=16)
    box("glow_green", (0.95, -0.08, 1.25), (0.3, 0.08, 0.95))
    for i in range(4):
        ball("ice", (0.9 + 0.1 * (i % 2), -0.13, 0.95 + 0.2 * i), 0.05, sub=1)
    spokes("rust", 1.85, 0.4, 1.25, 0.32, 0.045, 3)
    # The bench where bottles are filled.
    path("tin", [(0.95, -0.05, 0.6), (0.95, -0.7, 0.7), (0.3, -1.1, 1.35)], 0.06)
    cone("iron", (0.3, -1.15, 1.25), 0.05, 0.1, 0.18, n=8)
    box("plankdark", (-0.2, -1.4, 0.6), (3.0, 0.7, 0.1))
    for x in (-1.55, 1.15):
        box("iron", (x, -1.4, 0.35), (0.1, 0.55, 0.45))
    for i in range(7):
        x, y = -1.45 + 0.37 * i, -1.45 + 0.12 * (-1) ** i
        cone(("glow_green", "teal", "ice")[i % 3], (x, y, 0.83), 0.11, 0.11, 0.36, n=8)
        cone(("glow_green", "teal", "ice")[i % 3], (x, y, 1.09), 0.1, 0.035, 0.18, n=8)
    barrel(2.15, -0.75, m="tin", top="water")
    crate(2.0, -1.55, s=0.55)


@building()
def jeweller():
    plot(5.0, 4.4, seed=69)
    box("stonedark", (0.35, 0.75, 0.32), (3.1, 2.1, 0.36))
    box("stone", (0.35, 0.75, 1.3), (2.8, 1.8, 1.7))
    for x in (-1.0, 1.7):
        box("stonedark", (x, 0.75, 1.3), (0.26, 1.95, 1.75))
    prism("slate", (0.35, 0.75, 2.15), 2.4, 3.3, 1.0, PI / 2)
    saddle(0.35, 0.75, 2.15, 2.4, 3.3, 1.0, at=-0.85)
    # A shut door with bars: this is where the Jewels are.
    box("iron", (-0.45, -0.18, 1.1), (0.75, 0.1, 1.25))
    for i in range(3):
        limb("tin", (-0.68 + 0.23 * i, -0.25, 0.5), (-0.68 + 0.23 * i, -0.25, 1.7), 0.03, n=4)
    ring("gold", (-0.2, -0.27, 1.05), 0.07, 0.025, rot=(PI / 2, 0, 0), n=8)
    win(0.85, -0.18, 1.3, 0.9, 0.7)
    for x in (0.6, 0.85, 1.1):
        limb("iron", (x, -0.24, 0.92), (x, -0.24, 1.68), 0.025, n=4)
    # The sign over the ridge is a stone as big as a head, in a ring.
    limb("gold", (0.75, 0.75, 3.05), (0.75, 0.75, 3.35), 0.07)
    ring("gold", (0.75, 0.75, 3.78), 0.5, 0.075, rot=(PI / 2, 0, 0), n=18)
    shard("glow_violet", (0.75, 0.75, 3.7), 0.3, 0.75, n=6)
    # The grindstone, and a tray of what is ready.
    for s in (-1, 1):
        limb("plankdark", (-1.75 + 0.22 * s, -0.75, 0.1), (-1.75 + 0.22 * s, -0.75, 0.85), 0.07)
    limb("stonelight", (-1.84, -0.75, 0.85), (-1.66, -0.75, 0.85), 0.5, n=16)
    limb("iron", (-2.1, -0.75, 0.85), (-1.4, -0.75, 0.85), 0.05)
    box("plankdark", (0.75, -1.4, 0.45), (2.0, 0.8, 0.62))
    box("side_color", (0.75, -1.4, 0.79), (1.85, 0.68, 0.07))
    for i in range(8):
        x, y = 0.05 + 0.46 * (i % 4), -1.56 + 0.32 * (i // 4)
        ring("gold", (x, y, 0.85), 0.09, 0.03, n=8)
        shard(("glow_violet", "glow_blue", "glow_red")[i % 3], (x, y, 0.95), 0.07, 0.22)
    stack("tin", -1.9, 0.75, 2, 2, 2, (0.3, 0.5, 0.15))
