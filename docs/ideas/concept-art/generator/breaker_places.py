"""The places of the Breaker Fields: the wrecks that a Storm brings and the marks that announce them, its tanks, instruments and foul pools, and the three buildings that only this world has.
roster_breaker.py loads it, so that they are in breaker.blend with the rest.

A wreck covers the ground of its ring: 4 by 4 m for a hull or a hold, 3 by 3 m for a machine or a tank. The marks are 1 by 1 m and flat, and the game makes them as large as the ring.
"""

import math
import random

import bpy
from build_models import C, COLORS, MODELS, SN, ball, box, cone, limb, mat, model, path, ring, shard
from pictures import at
from roster_breaker import bow, burnt, cargo, light, parts

kept = dict(MODELS)
from roster_shared import plinth  # noqa: E402  It puts its own models on the list.

MODELS.clear()
MODELS.update(kept)

COLORS.update({
    "foul": "5f6b2e", "foullight": "7d8a3c", "fouldeep": "3e4722", "scum": "97a04e",
    "sludge": "3b332b", "sludgelight": "51463a",
    "cleanwater": "4f9fb8", "cleanlight": "86c6d6",
    "instrument": "8fa6b5", "instrumentdark": "5f7482", "crystalblue": "63b7d8", "crystalpale": "a5dcee",
    "tankgreen": "6f8f7d", "tankgreendark": "4f6b5d",
})
PI = math.pi


# --- Wrecks that a Storm brings -------------------------------------------------------------------------------------------

@model(None)
def breaker_wreck_hull():
    with at(0.1, 0.25, 0, 0.55, 0.6):
        bow(random.Random(41))


@model(None)
def breaker_wreck_hold():
    with at(-0.1, 0.35, 0, 0, 1.5):
        cargo(random.Random(47))


@model(None)
def breaker_wreck_machine():
    with at(0, 0.1, 0, 0, 1.4):
        parts(random.Random(37))


def tank(rnd, dents=True):
    """A round tank on its side with a green band and a valve that still works: Gas."""
    limb("paint", (-0.72, 0.05, 0.56), (0.7, 0.05, 0.6), 0.5, n=12)
    limb("paintdark", (-0.92, 0.05, 0.555), (-0.72, 0.05, 0.56), 0.3, 0.5, n=12)
    limb("paintdark", (0.7, 0.05, 0.6), (0.9, 0.05, 0.605), 0.5, 0.3, n=12)
    for x in (-0.38, 0.36):
        limb("tankgreen", (x - 0.1, 0.05, 0.575), (x + 0.1, 0.05, 0.58), 0.525, n=12)
    for x in (-0.5, 0.5):  # The cradle it was bolted to.
        box("innards", (x, 0.05, 0.1), (0.14, 0.95, 0.2), rot=(0, 0, rnd.uniform(-0.08, 0.08)))
    ring("bare", (0, -0.1, 1.17), 0.14, 0.035, n=9)
    limb("bare", (0, -0.1, 1.05), (0, -0.1, 1.2), 0.05, n=6)
    path("copper", [(0.18, -0.2, 1.05), (0.3, -0.5, 0.9), (0.32, -0.6, 0.3), (0.55, -0.72, 0.08)], 0.045, n=6)
    light(-0.62, -0.02, 1.07, 0.09)
    if dents:
        for x in (-0.2, 0.05):
            box("sootdark", (x, -0.44, 0.62), (0.2, 0.06, 0.26), rot=(0.1, 0, rnd.uniform(-0.2, 0.2)), top=0.7)


@model(None)
def breaker_wreck_tank():
    rnd = random.Random(61)
    burnt(rnd, 1.45)
    with at(0, 0.1, 0, 0.3, 1.45):
        tank(rnd)
    for x, y, turn in ((-1.0, -0.9, 0.4), (0.95, -1.0, -0.5)):
        box("paint", (x, y, 0.07), (0.6, 0.4, 0.07), rot=(0.06, 0, turn), top=0.9)


# --- Deposits that lie there from the start -------------------------------------------------------------------------------

@model(None)
def breaker_tank():
    rnd = random.Random(67)
    burnt(rnd, 0.98)
    with at(s=0.95):
        tank(rnd, dents=False)


@model(None)
def breaker_instruments():
    """The glass eyes and crystals of a ship's instruments in a broken rack: Crystal."""
    rnd = random.Random(71)
    burnt(rnd, 0.98)
    box("innards", (0, 0.3, 0.42), (1.25, 0.4, 0.8), rot=(-0.12, 0, 0.08), top=0.94)
    for i, x in enumerate((-0.4, 0.0, 0.4)):
        box(("instrument", "paint", "instrument")[i], (x, 0.1, 0.48 + 0.03 * i), (0.35, 0.1, 0.62), rot=(-0.12, 0, 0.08))
    cone("instrumentdark", (-0.4, 0.02, 0.6), 0.15, 0.15, 0.1, rot=(PI / 2 - 0.12, 0, 0), n=9)
    cone("crystalblue", (-0.4, -0.04, 0.6), 0.11, 0.06, 0.1, rot=(PI / 2 - 0.12, 0, 0), n=9)
    light(0.4, 0.22, 0.86, 0.07)
    # The crystals were packed in it, and stand where they fell.
    for x, y, r, h, tilt, turn, kind in ((0.05, -0.25, 0.15, 0.95, 0.15, 0.3, "crystalblue"), (-0.26, -0.38, 0.11, 0.62, 0.45, 2.0, "crystalpale"), (0.36, -0.32, 0.12, 0.7, 0.4, -1.0, "crystalblue"), (0.12, -0.56, 0.08, 0.42, 0.6, 0.6, "crystalpale")):
        with at(x, y, 0.02, turn, tilt=(tilt, 0)):
            shard(kind, (0, 0, h * 0.4), r, h, n=6)
    box("instrumentdark", (0.05, -0.4, 0.06), (0.9, 0.55, 0.12), rot=(0, 0, -0.1), top=0.96)


def foul(rnd, reach):
    """Water that nobody drinks: a shore of sludge, green water with scum on it."""
    n = 13
    for m, r, z, h in (("sludgelight", reach, 0.03, 0.06), ("sludge", reach * 0.9, 0.05, 0.05)):
        cone(m, (0, 0, z), r, r * 0.95, h, n=n)
        for v in bpy.context.object.data.vertices:
            k = rnd.uniform(0.87, 1.0)
            v.co.x, v.co.y = v.co.x * k, v.co.y * k
    cone("fouldeep", (0, 0, 0.075), reach * 0.8, reach * 0.8, 0.03, n=n)
    cone("foul", (0.03, -0.02, 0.09), reach * 0.7, reach * 0.7, 0.02, n=n)
    for i in range(4):
        a = i * 1.7 + 0.4
        cone("scum" if i % 2 else "foullight", (C(a) * reach * 0.4, SN(a) * reach * 0.42, 0.105), reach * 0.2, reach * 0.17, 0.015, rot=(0, 0, i), n=7)


@model(None)
def breaker_foul_pool():
    """A pool with a barrel in it that leaks."""
    rnd = random.Random(73)
    foul(rnd, 0.98)
    limb("oxide", (0.3, 0.2, 0.06), (0.52, 0.5, 0.34), 0.17, n=9)
    limb("oxidedark", (0.38, 0.31, 0.16), (0.42, 0.37, 0.215), 0.185, n=9)
    for x, y, r in ((-0.3, -0.1, 0.075), (-0.15, 0.08, 0.05), (0.1, -0.42, 0.06)):
        ball("scum", (x, y, 0.11), (r, r, r * 0.8), sub=1)
    box("scrapdark", (-0.58, 0.42, 0.12), (0.5, 0.3, 0.06), rot=(0.3, 0.2, 0.7))


# --- Marks ----------------------------------------------------------------------------------------------------------------

def _flat(points, z=0.0):
    area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(points, points[1:] + points[:1]))
    mesh = bpy.data.meshes.new("mark")
    mesh.from_pydata([(x * 0.5, y * 0.5, z) for x, y in (points if area > 0 else points[::-1])], [], [tuple(range(len(points)))])
    mesh.materials.append(mat("ring"))
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("mark", mesh))


def _bar(x, y, w, h):
    _flat([(x - w / 2, y - h / 2), (x + w / 2, y - h / 2), (x + w / 2, y + h / 2), (x - w / 2, y + h / 2)])


@model(None)
def breaker_mark_hull():
    """A bow with a fin, from the side."""
    _flat([(-0.62, 0.0), (-0.3, 0.26), (0.02, 0.32), (0.02, -0.32), (-0.3, -0.26)])
    _bar(0.17, 0, 0.16, 0.64), _bar(0.39, 0, 0.16, 0.64)
    _flat([(0.1, 0.37), (0.47, 0.37), (0.56, 0.66), (0.36, 0.66)])


@model(None)
def breaker_mark_hold():
    """A crate with a cross on it."""
    for x, y, w, h in ((0, 0.5, 1.12, 0.12), (0, -0.5, 1.12, 0.12), (-0.5, 0, 0.12, 0.88), (0.5, 0, 0.12, 0.88)):
        _bar(x, y, w, h)
    _flat([(-0.42, 0.3), (-0.3, 0.42), (0.42, -0.3), (0.3, -0.42)])
    _flat([(0.42, 0.3), (0.3, 0.42), (0.06, 0.18), (0.18, 0.06)])
    _flat([(-0.42, -0.3), (-0.3, -0.42), (-0.06, -0.18), (-0.18, -0.06)])


@model(None)
def breaker_mark_machine():
    """The bell of an engine and its block."""
    _flat([(-0.52, 0.6), (0.52, 0.6), (0.23, 0.14), (-0.23, 0.14)])
    _bar(0, -0.17, 0.72, 0.48)
    _bar(0, -0.56, 0.4, 0.16)


@model(None)
def breaker_mark_tank():
    """A tank with its valve on top."""
    ends = [(0.3, -PI / 2 + i * PI / 6) for i in range(7)] + [(-0.3, PI / 2 + i * PI / 6) for i in range(7)]
    _flat([(x + C(a) * 0.3, SN(a) * 0.36 - 0.08) for x, a in ends])
    _bar(0, 0.4, 0.14, 0.16), _bar(0, 0.54, 0.44, 0.12)


# --- Buildings ------------------------------------------------------------------------------------------------------------

@model(None)
def breaker_purifier():
    """4 by 4 m, over a foul pool: a pump draws the green water through three drums of a ship's steel, and it comes out blue."""
    rnd = random.Random(79)
    with at(-0.75, -0.75):
        foul(rnd, 1.15)
    for x, y, w, d in ((0, 1.3, 3.8, 1.2), (1.3, -0.6, 1.2, 2.6)):
        box("scrapdark", (x, y, 0.14), (w, d, 0.28), top=0.97)
        box("scrapmid", (x, y, 0.3), (w - 0.25, d - 0.25, 0.05))
    # The pump, over the water.
    for x, y in ((-1.35, -1.3), (-0.2, -1.4), (-1.4, -0.15)):
        limb("oxide", (x, y, 0), (-0.75 + (x + 0.75) * 0.3, -0.75 + (y + 0.75) * 0.3, 1.55), 0.07, 0.055, n=6)
    cone("paintdark", (-0.75, -0.75, 1.5), 0.42, 0.36, 0.34, n=10)
    cone("band", (-0.75, -0.75, 1.7), 0.38, 0.3, 0.1, n=10)
    limb("bare", (-0.75, -0.75, 0.05), (-0.75, -0.75, 1.4), 0.14, n=8)
    path("copper", [(-0.75, -0.45, 1.55), (-0.85, 0.4, 1.75), (-1.2, 1.0, 1.7)], 0.1, n=7)
    # Three drums in a row, each cleaner than the last.
    for i, (x, h, kind) in enumerate(((-1.25, 1.55, "foul"), (-0.2, 1.4, "foullight"), (0.85, 1.25, "cleanwater"))):
        limb("paint", (x, 1.25, 0.3), (x, 1.25, h), 0.46, n=12)
        for z in (0.55, h - 0.2):
            limb("band" if i == 1 else "paintdark", (x, 1.25, z - 0.06), (x, 1.25, z + 0.06), 0.49, n=12)
        cone(kind, (x, 1.25, h + 0.01), 0.38, 0.38, 0.04, n=12)
        ring("side_color", (x, 1.25, h + 0.03), 0.44, 0.065, n=14)
        if i < 2:
            path("copper", [(x + 0.35, 1.0, h - 0.3), (x + 0.55, 0.85, h - 0.35), (x + 0.75, 1.0, h - 0.5)], 0.075, n=6)
    light(-0.2, 0.74, 0.95, 0.09)
    # What comes out of them: clean water in a tub with a tap, and cans of it.
    path("copper", [(1.2, 1.0, 0.95), (1.35, 0.5, 0.95), (1.35, 0.1, 0.85)], 0.075, n=6)
    cone("instrumentdark", (1.3, -0.35, 0.58), 0.55, 0.58, 0.56, n=12)
    cone("cleanwater", (1.3, -0.35, 0.86), 0.49, 0.49, 0.04, n=12)
    cone("cleanlight", (1.2, -0.28, 0.885), 0.22, 0.2, 0.02, n=8)
    ring("side_color", (1.3, -0.35, 0.87), 0.55, 0.055, n=14)
    for x, y in ((1.05, -1.3), (1.5, -1.25), (1.3, -1.62)):
        cone("instrument", (x, y, 0.5), 0.17, 0.17, 0.36, n=8)
        cone("bare", (x, y, 0.71), 0.08, 0.08, 0.08, n=7)


def station(back):
    """What both Salvage Stations have: the plinth of every Station, a shed made of a piece of a hull, and kerbs in the Side's colour."""
    plinth()
    for s in (1, -1):
        box("side_color", (1.31 * s, -0.1, 0.25), (0.15, 1.9, 0.1))
    # Half a hull on its side, as a roof: round where every other Station is square.
    for i in range(4):
        x = -0.84 + i * 0.56
        for j in range(5):
            a = (j + 0.5) * PI / 5
            box(back if (i + j) % 4 else "paintdark", (x, 0.72 + C(a) * 0.62, 0.55 + SN(a) * 0.66), (0.54, 0.42, 0.07), rot=(a - PI / 2, 0, 0))
    box("innards", (0, 0.72, 0.55), (2.1, 0.95, 0.72))
    for x in (-1.13, 1.13):
        for j in range(5):
            a0, a1 = j * PI / 5, (j + 1) * PI / 5
            limb("side_color", (x, 0.72 + C(a0) * 0.66, 0.55 + SN(a0) * 0.7), (x, 0.72 + C(a1) * 0.66, 0.55 + SN(a1) * 0.7), 0.06, n=5)


@model(None)
def breaker_metal_salvage():
    """A crane that lifts plates out of wrecks, and the plates in stacks: Metal."""
    station("paint")
    box("scrapdark", (-0.85, -0.55, 0.4), (0.62, 0.62, 0.36))
    cone("band", (-0.85, -0.55, 0.68), 0.28, 0.24, 0.24, n=9)
    top = (0.3, -0.72, 2.25)
    for y in (-0.12, 0.12):
        limb("band", (-0.85, -0.55 + y, 0.75), (top[0], top[1] + y * 0.4, top[2]), 0.06, 0.045, n=5)
    for i in range(5):
        t, s = (i + 0.5) / 5, -1 if i % 2 else 1
        limb("band", (-0.85 + 1.15 * t, -0.55 - 0.17 * t - 0.1 * s, 0.75 + 1.5 * t), (-0.85 + 1.15 * (t + 0.14), -0.55 - 0.17 * t + 0.1 * s, 0.75 + 1.5 * (t + 0.14)), 0.025, n=4)
    limb("scrapblack", top, (0.3, -0.72, 1.45), 0.025, n=4)
    for i in range(4):
        a = i * PI / 2 + 0.4
        path("bare", [(0.3, -0.72, 1.48), (0.3 + C(a) * 0.25, -0.72 + SN(a) * 0.25, 1.32), (0.3 + C(a) * 0.14, -0.72 + SN(a) * 0.14, 1.1)], 0.04, 0.025, n=4)
    box("barelight", (0.3, -0.72, 1.06), (0.62, 0.48, 0.07), rot=(0.16, 0.2, 0.5))
    for x, y, n in ((0.2, -0.85, 3), (0.95, -0.75, 5)):
        for i in range(n):
            box("barelight" if i % 2 else "bare", (x + 0.02 * (-1) ** i, y, 0.27 + 0.085 * i), (0.58, 0.72, 0.07), rot=(0, 0, 0.07 * (-1) ** i))


@model(None)
def breaker_parts_salvage():
    """A frame with an engine on its hook, and gears in a bin: Parts."""
    station("sootlight")
    for x in (-0.95, 0.35):
        for y in (-1.15, -0.25):
            limb("oxide", (x, y, 0.2), (x, -0.7, 1.95), 0.06, 0.05, n=5)
    limb("band", (-1.1, -0.7, 1.97), (0.5, -0.7, 1.97), 0.085, n=6)
    limb("scrapblack", (-0.3, -0.7, 1.95), (-0.3, -0.7, 1.35), 0.025, n=4)
    # The engine, with its windings open as in the Deposit.
    a, b = (-0.68, -0.7, 1.08), (0.1, -0.7, 1.12)
    limb("innards", a, b, 0.2, n=8)
    for i in range(3):
        x = -0.55 + i * 0.22
        limb("copper", (x, -0.7, 1.09 + 0.01 * i), (x + 0.13, -0.7, 1.1 + 0.01 * i), 0.27, n=10)
    limb("paint", (0.08, -0.7, 1.12), (0.3, -0.7, 1.13), 0.29, 0.2, n=9)
    limb("sootlight", (-0.66, -0.7, 1.08), (-0.9, -0.7, 1.07), 0.24, 0.36, n=10)
    # Gears in a bin, and one that leans on it.
    box("oxidedark", (0.9, -0.75, 0.38), (0.66, 0.95, 0.34), top=1.05)
    for x, y, z, r, tilt in ((0.78, -0.95, 0.58, 0.2, 0.3), (1.02, -0.7, 0.6, 0.17, -0.4), (0.82, -0.5, 0.6, 0.18, 0.5)):
        gear(x, y, z, r, tilt)
    gear(0.4, -1.12, 0.42, 0.22, 1.25)


def gear(x, y, z, r, tilt):
    with at(x, y, z, 0, tilt=(tilt, 0)):
        cone("bare", (0, 0, 0), r, r, 0.08, n=10)
        cone("copper", (0, 0, 0.05), r * 0.42, r * 0.42, 0.05, n=8)
        for i in range(7):
            a = i * 2 * PI / 7
            box("bare", (C(a) * r, SN(a) * r, 0), (0.08, 0.075, 0.075), rot=(0, 0, a))
