"""The Snaggletooths' roster: everything build_models.py doesn't make for them. See rosters.py."""

from build_models import C, COLORS, PI, SN, ball, bpy, box, circle, cone, disc, eyes, flag, gearwheel, limb, model, path, ring, shard, sheet

COLORS["ore"] = "8a7048"


# --- People. A goblin is 1.5 high here, and @model scales it. Half of 0.5 m is then about 0.41.
def goblin(top, legs, left, right, x=0.0, w=1.0, ears=(1, -1), reach=0.4, sleeves="goblin"):
    """A hunched goblin with a large head at `x`. `left` and `right` are where its hands are."""
    limb(legs, (0.12 * w, 0.04, 0.42), (0.17 * w, 0.0, 0.1), 0.09 * w, 0.075 * w, mir=True)
    box("dark", (0.17 * w, -0.06, 0.055), (0.17, 0.3, 0.11), mir=True)
    box(top, (0, 0.03, 0.62), (0.4 * w, 0.32 * w, 0.46), rot=(0.12, 0, 0), top=1.12)
    head(x, ears, reach)
    for hand, s in ((left, 1), (right, -1)):
        shoulder = (0.22 * w * s, 0.0, 0.8)
        elbow = ((shoulder[0] + hand[0]) / 2 + 0.05 * s, hand[1] / 2 + 0.05, (shoulder[2] + hand[2]) / 2 - 0.06)
        path(sleeves, [shoulder, elbow, hand], *((0.07 * w, 0.055 * w) if sleeves == "goblin" else (0.095 * w, 0.075 * w)))
        ball("goblin", hand, 0.075, sub=1)


def head(x, ears, reach):
    ball("goblin", (x, -0.06, 1.08), (0.25, 0.23, 0.21))
    box("goblin", (x, -0.15, 0.94), (0.3, 0.2, 0.12), top=1.1)
    for s in ears:
        limb("goblin", (x + 0.17 * s, -0.02, 1.1), (x + reach * s, 0.1, 1.36), 0.1, 0.0, n=4)
    limb("goblin", (x, -0.24, 1.08), (x, -0.39, 0.985), 0.065, 0.02)
    for s in (1, -1):
        ball("glow_amber", (x + 0.11 * s, -0.26, 1.14), (0.05, 0.035, 0.045), sub=1)
        cone("bone", (x + 0.075 * s, -0.26, 1.02), 0.026, 0, 0.1, n=4)


@model(0.92)
def snaggletooths_worker():
    goblin("side_color", "brown", (0.32, -0.24, 0.66), (-0.33, -0.2, 0.72), sleeves="side_color")
    box("brown", (0, -0.155, 0.5), (0.3, 0.04, 0.34), rot=(0.06, 0, 0))
    ring("bark", (0, 0.02, 0.44), 0.215, 0.032, n=8)
    # A saucepan for a hat.
    cone("grey", (0, -0.05, 1.29), 0.215, 0.18, 0.16, n=9)
    cone("side_color", (0, -0.05, 1.2), 0.29, 0.25, 0.1, n=9)
    limb("grey", (0.12, 0.0, 1.33), (0.33, 0.13, 1.38), 0.03, n=4)
    # A sack of finds, larger than its bearer's head.
    ball("cloth", (0.0, 0.18, 0.88), (0.27, 0.215, 0.3))
    ball("cloth", (0.02, 0.2, 1.2), (0.2, 0.18, 0.16), sub=1)
    box("side_color", (0.12, 0.33, 0.85), (0.2, 0.08, 0.22), rot=(0.1, 0, 0.35))
    gearwheel("rust", (-0.13, 0.24, 1.36), 0.13, 0.3, 7)
    limb("grey", (0.08, 0.2, 1.1), (0.16, 0.28, 1.5), 0.045)
    for s in (1, -1):
        limb("bark", (0.15 * s, -0.14, 0.82), (0.15 * s, 0.14, 0.88), 0.026, n=4)
    # A spanner as long as an arm.
    limb("steel", (-0.33, -0.22, 0.4), (-0.33, -0.2, 1.05), 0.032, n=5)
    for s in (1, -1):
        limb("steel", (-0.33, -0.2 + 0.03 * s, 1.03), (-0.33, -0.2 + 0.09 * s, 1.2), 0.042, 0.03, n=4)


@model(0.82)
def snaggletooths_stabber():
    goblin("brown", "bark", (0.27, -0.3, 0.62), (-0.33, -0.17, 0.92), w=0.9)
    ring("bone", (0, 0.03, 0.44), 0.2, 0.03, n=8)
    # A rag tied over the head, its ends flying.
    ball("side_color", (0, -0.03, 1.16), (0.262, 0.24, 0.17))
    for s in (1, -1):
        limb("side_color", (0.02 * s, 0.19, 1.16), (0.13 * s, 0.4, 1.06), 0.055, 0.015, n=4)
    # A blade far too large for the hand that holds it.
    limb("bark", (-0.33, -0.17, 0.82), (-0.33, -0.18, 1.06), 0.032, n=5)
    box("dark", (-0.33, -0.18, 1.07), (0.17, 0.07, 0.045))
    for turn, m in ((1, "steel"), (-1, "grey")):  # Two halves, so that its edge shows.
        sheet(m, (-0.33, -0.2, 1.08), (-0.33 + 0.085 * turn, -0.17, 1.1), (-0.33 + 0.08 * turn, -0.1, 1.42), (-0.33, -0.09, 1.62))
    box("grey", (-0.33, -0.15, 1.26), (0.09, 0.04, 0.36), rot=(-0.22, 0, 0))
    # The lid of a pot for a shield.
    limb("side_color", (0.24, -0.33, 0.62), (0.24, -0.38, 0.64), 0.17, n=10)
    limb("steel", (0.24, -0.36, 0.63), (0.24, -0.41, 0.65), 0.055, n=6)
    ring("steel", (0.24, -0.36, 0.63), 0.165, 0.018, (PI / 2 - 0.35, 0, 0), 10)


@model(0.9)
def snaggletooths_boomer():
    goblin("side_color", "brown", (0.29, -0.26, 0.7), (-0.2, -0.26, 1.0), x=0.07, w=1.05, ears=(1,), reach=0.33, sleeves="side_color")
    box("brown", (0.03, -0.165, 0.62), (0.13, 0.05, 0.5), rot=(0.1, 0.5, 0))
    # A leather cap and goggles.
    ball("brown", (0.07, -0.03, 1.16), (0.262, 0.24, 0.17))
    for s in (1, -1):
        ring("gold", (0.07 + 0.105 * s, -0.27, 1.14), 0.065, 0.02, (PI / 2, 0, 0), 8)
    # The launcher, with one rocket already in it.
    limb("dark", (-0.25, 0.28, 1.24), (-0.25, -0.3, 1.34), 0.14, n=9)
    limb("rust", (-0.25, 0.39, 1.22), (-0.25, 0.26, 1.243), 0.165, 0.14, n=9)
    for y, z in ((-0.27, 1.335), (0.12, 1.268)):
        limb("side_color", (-0.25, y + 0.06, z - 0.01), (-0.25, y - 0.06, z + 0.01), 0.162, n=9)
    limb("red", (-0.25, -0.3, 1.34), (-0.25, -0.415, 1.361), 0.125, 0.01, n=8)
    box("steel", (-0.25, -0.06, 1.46), (0.05, 0.2, 0.08))
    # Two more on the back.
    for x, z in ((0.03, 1.52), (0.2, 1.42)):
        limb("grey", (x, 0.28, 0.5), (x, 0.3, z - 0.17), 0.07, n=7)
        limb("red", (x, 0.3, z - 0.17), (x, 0.305, z), 0.075, 0.0, n=7)
    box("bark", (0.1, 0.28, 0.72), (0.38, 0.19, 0.07))


@model(0.98)
def snaggletooths_boss_grizzik_on_foot():
    """Boss Grizzik after Eject!, when his walker is gone."""
    goblin("brown", "brown", (0.42, -0.2, 0.62), (-0.46, -0.2, 0.75), w=1.25)
    box("side_color", (0, -0.19, 0.6), (0.36, 0.05, 0.4), rot=(0.1, 0, 0))
    box("side_color", (0, 0.24, 0.62), (0.5, 0.05, 0.72), rot=(0.18, 0, 0), top=0.8)
    for s in (1, -1):
        box("steel", (0.31 * s, 0.0, 0.88), (0.26, 0.3, 0.1), rot=(0, 0.3 * s, 0), top=0.8)
        limb("bone", (0.16 * s, -0.03, 1.28), (0.25 * s, -0.03, 1.52), 0.05, 0, n=4)
    cone("steel", (0, -0.04, 1.26), 0.265, 0.1, 0.2, n=7)
    # What is left of the walker: its steering lever.
    limb("dark", (-0.46, -0.22, 0.2), (-0.46, -0.2, 1.15), 0.04)
    ball("red", (-0.46, -0.2, 1.2), 0.09, sub=1)
    gearwheel("rust", (-0.46, -0.21, 0.24), 0.15, 0.2, 7)


# --- Bits every goblin building has.
def scrap(x, y, turn=0.0, k=1.0):
    """A small heap of plates and a gear."""
    box("rust", (x, y, 0.16 * k), (0.42 * k, 0.32 * k, 0.24 * k), rot=(0.2, 0.15, turn))
    box("steel", (x + 0.16 * k, y - 0.08 * k, 0.26 * k), (0.34 * k, 0.26 * k, 0.05 * k), rot=(0.5, 0.35, turn + 0.7))
    limb("grey", (x - 0.2 * k, y + 0.05, 0.1), (x + 0.02, y + 0.1, 0.55 * k), 0.05 * k)


def patched_roof(at, size, rot, patch="grey"):
    """A sheet in the Side's colour with plates nailed over its holes."""
    x, y, z = at
    w, d = size
    box("side_color", at, (w, d, 0.1), rot=rot)
    box(patch, (x - w * 0.24, y - d * 0.16, z + 0.06 + w * 0.24 * SN(rot[1]) - d * 0.16 * SN(rot[0])), (w * 0.3, d * 0.42, 0.06), rot=(rot[0], rot[1], 0.16))
    box("rust", (x + w * 0.27, y + d * 0.24, z + 0.06 - w * 0.27 * SN(rot[1]) + d * 0.24 * SN(rot[0])), (w * 0.24, d * 0.34, 0.06), rot=(rot[0], rot[1], -0.2))


def chimney(x, y, z, h, r=0.12, lean=0.18):
    path("dark", [(x, y, z), (x, y, z + h * 0.45), (x + lean, y, z + h * 0.65), (x + lean, y, z + h)], r)
    cone("rust", (x + lean, y, z + h), r * 1.3, r * 1.3, 0.09, n=8)


# --- Buildings
@model(None)
def snaggletooths_hq():
    """A junk fort with the face of a goblin: its gate is the mouth."""
    disc("bark", (0, 0, 0.06), 1.9, 0.12, 10)
    box("rust", (0, 0.35, 0.95), (2.5, 2.1, 1.75), rot=(0, 0, 0.03), top=0.94)
    for s in (1, -1):
        for y in (-0.68, 1.36):
            limb("bark", (1.22 * s, y, 0.05), (1.17 * s, y, 2.0), 0.11, 0.1)
    # The mouth, with an underbite.
    sheet("black", (-0.62, -0.735, 0.12), (0.62, -0.735, 0.12), (0.72, -0.72, 0.75), (0.45, -0.71, 1.1), (-0.45, -0.71, 1.1), (-0.72, -0.72, 0.75))
    path("steel", [(-0.68, -0.76, 0.12), (-0.78, -0.75, 0.76), (-0.48, -0.74, 1.15), (0.48, -0.74, 1.15), (0.78, -0.75, 0.76), (0.68, -0.76, 0.12)], 0.09)
    for x, h in ((-0.42, 0.34), (-0.14, 0.24), (0.14, 0.24), (0.42, 0.34)):
        cone("bone", (x, -0.8, 1.1 - h / 2), 0.0, 0.1, h, n=4)
    for x in (-0.56, 0.56):
        cone("bone", (x, -0.86, 0.38), 0.13, 0.0, 0.58, n=4)
    box("wood", (0, -1.12, 0.14), (1.0, 0.8, 0.07), rot=(0.05, 0, 0))
    # Its eyes and ears.
    for s in (1, -1):
        limb("dark", (0.62 * s, -0.68, 1.5), (0.62 * s, -0.76, 1.5), 0.24, n=8)
        limb("glow_amber", (0.62 * s, -0.7, 1.5), (0.62 * s, -0.79, 1.5), 0.16, n=8)
        sheet("steel", (1.1 * s, -0.72, 1.0), (1.86 * s, -0.42, 2.05), (1.12 * s, -0.6, 1.75))
        limb("grey", (1.1 * s, -0.72, 1.0), (1.84 * s, -0.42, 2.05), 0.06, 0.035, n=5)
        limb("grey", (1.12 * s, -0.6, 1.75), (1.84 * s, -0.42, 2.05), 0.05, 0.035, n=5)
    # The roof: two sheets that never quite met.
    patched_roof((-0.68, 0.45, 2.2), (1.6, 2.2), (0.03, -0.42, 0))
    patched_roof((0.7, 0.45, 2.16), (1.62, 2.15), (-0.03, 0.42, 0), "wood")
    limb("bark", (0.0, -0.8, 2.55), (0.02, 1.6, 2.6), 0.1)
    # A crooked lookout, with a horn to shout through.
    for x, y in ((-0.95, 0.65), (-0.3, 0.65), (-0.95, 1.3), (-0.3, 1.3)):
        limb("wood", (x, y, 1.8), (x + 0.1, y, 3.3), 0.07)
    box("wood", (-0.53, 0.97, 3.05), (1.0, 1.0, 0.1), rot=(0, 0.05, 0))
    box("rust", (-0.53, 0.5, 3.3), (0.95, 0.06, 0.42), rot=(0, 0.05, 0))
    box("grey", (-0.02, 0.97, 3.26), (0.06, 0.9, 0.42), rot=(0, 0.05, 0))
    for x in (-0.9, -0.1):
        limb("wood", (x, 1.35, 3.1), (x, 1.35, 4.0), 0.05)
        limb("wood", (x, 0.6, 3.1), (x, 0.6, 3.9), 0.05)
    cone("side_color", (-0.5, 0.97, 4.18), 0.9, 0.08, 0.62, rot=(0.08, 0.06, PI / 4), n=4)
    limb("gold", (-0.5, 0.85, 3.55), (-0.45, 0.25, 3.62), 0.07, 0.24, n=8)
    chimney(0.85, 1.1, 1.9, 1.7, 0.14)
    scrap(1.35, -0.95, 0.4)
    scrap(-1.4, -0.85, 2.0, 0.9)
    gearwheel("steel", (1.02, -0.86, 0.5), 0.34, 0.2)


@model(None)
def snaggletooths_hovel():
    """A great barrel on its side, with a lean-to for the cousins."""
    disc("bark", (0, 0, 0.05), 1.44, 0.1, 9)
    x0, r, z0 = 0.28, 0.86, 0.9
    limb("wood", (x0, -0.85, z0), (x0, 1.2, z0), r, n=12)
    for y in (-0.84, 0.95):
        limb("rust", (x0, y - 0.06, z0), (x0, y + 0.06, z0), r * 1.05, n=12)
    # A tarpaulin over the top.
    for i in range(5):
        t = PI * (0.22 + 0.14 * i)
        box("side_color", (x0 + r * 1.05 * C(t), 0.12, z0 + r * 1.05 * SN(t)), (0.07, 1.35, 0.42), rot=(0, -t, 0))
    box("grey", (x0 + 0.42, -0.1, z0 + 0.86), (0.5, 0.45, 0.06), rot=(0, 0.45, 0.2))
    # A round door, ajar.
    limb("bark", (x0, -0.9, 0.72), (x0, -0.95, 0.72), 0.55, n=12)
    limb("black", (x0, -0.9, 0.72), (x0, -0.97, 0.72), 0.46, n=12)
    limb("woodlight", (x0 + 0.44, -1.02, 0.7), (x0 + 0.5, -1.05, 0.7), 0.44, n=10)
    ball("glow_amber", (x0, -1.0, 1.42), 0.08, sub=1)
    # The lean-to.
    box("rust", (-0.92, 0.3, 0.5), (0.75, 1.3, 0.95), rot=(0, 0, 0.05))
    box("side_color", (-0.95, 0.25, 1.1), (0.98, 1.6, 0.09), rot=(0.06, -0.3, 0.04))
    box("steel", (-1.0, -0.05, 1.17), (0.5, 0.5, 0.05), rot=(0.06, -0.3, 0.3))
    box("black", (-0.95, -0.38, 0.42), (0.36, 0.05, 0.62))
    chimney(0.5, 0.85, 1.55, 1.0, 0.1, -0.16)
    # Washing.
    limb("wood", (-1.25, -0.75, 0), (-1.25, -0.75, 1.05), 0.035, n=5)
    limb("cloth", (-1.25, -0.75, 1.0), (-0.35, -0.86, 1.05), 0.012, n=3)
    for x, m in ((-1.02, "cloth"), (-0.72, "purple")):
        sheet(m, (x, -0.79, 1.0), (x + 0.22, -0.81, 1.01), (x + 0.2, -0.82, 0.66), (x + 0.03, -0.8, 0.62))
    scrap(1.0, -0.72, 0.8, 0.7)


@model(None)
def snaggletooths_fight_pit():
    """A ring of junk around a sandy pit, with a stand for the crowd."""
    disc("bark", (0, 0, 0.08), 1.9, 0.16, 12)
    disc("woodlight", (0, -0.15, 0.17), 1.42, 0.06, 12)
    plates = ("rust", "wood", "grey", "rust", "steel", "wood", "rust", "grey", "wood", "steel")
    for i, m in enumerate(plates):
        t = -PI / 2 + 0.52 + i * (2 * PI - 1.04) / (len(plates) - 1)
        x, y = 1.6 * C(t), -0.1 + 1.6 * SN(t)
        h = 0.62 + 0.14 * ((i * 7) % 3)
        box(m, (x, y, h / 2 + 0.1), (0.09, 1.0, h), rot=(0.05 * (i % 3 - 1), -0.12, t))
        limb("bark", (1.66 * C(t + 0.3), -0.1 + 1.66 * SN(t + 0.3), 0.1), (1.72 * C(t + 0.3), -0.1 + 1.72 * SN(t + 0.3), h + 0.35), 0.06, 0.02, n=5) if i < len(plates) - 1 else None
    # The gate.
    for s in (1, -1):
        limb("bark", (0.68 * s, -1.6, 0.0), (0.62 * s, -1.6, 1.75), 0.1, 0.09)
        limb("bone", (0.64 * s, -1.6, 1.7), (0.95 * s, -1.65, 2.1), 0.08, 0.0, n=5)
    limb("wood", (-0.8, -1.6, 1.62), (0.8, -1.6, 1.58), 0.09)
    box("side_color", (0, -1.68, 1.4), (1.0, 0.05, 0.42), rot=(0, 0.04, 0))
    ball("bone", (0, -1.66, 1.8), (0.19, 0.17, 0.18), sub=1)
    box("bone", (0, -1.72, 1.64), (0.2, 0.16, 0.12))
    eyes("black", 0.08, -1.81, 1.81, 0.05)
    # The stand, under an awning.
    for i in range(3):
        box("wood" if i % 2 else "bark", (0, 0.85 + 0.27 * i, 0.4 + 0.24 * i), (1.9, 0.3, 0.12))
        for s in (1, -1):
            limb("bark", (0.8 * s, 0.85 + 0.27 * i, 0.1), (0.8 * s, 0.85 + 0.27 * i, 0.4 + 0.24 * i), 0.05, n=5)
    for s in (1, -1):
        limb("bark", (1.05 * s, 1.52, 0.1), (1.05 * s, 1.52, 2.1), 0.07)
        limb("bark", (1.05 * s, 0.68, 0.1), (1.05 * s, 0.68, 1.7), 0.06)
    patched_roof((0, 1.13, 1.98), (2.5, 1.3), (0.38, 0.04, 0), "rust")
    # What they practise on.
    limb("wood", (-0.55, -0.1, 0.15), (-0.55, -0.1, 1.1), 0.06)
    limb("wood", (-0.92, -0.1, 0.82), (-0.18, -0.1, 0.86), 0.05)
    limb("cloth", (-0.55, -0.1, 0.4), (-0.55, -0.1, 0.9), 0.17, 0.2, n=7)
    cone("steel", (-0.55, -0.1, 1.17), 0.17, 0.12, 0.16, n=7)
    limb("steel", (-0.5, -0.32, 0.72), (-0.42, 0.1, 0.66), 0.035, n=4)
    limb("red", (0.62, 0.22, 0.75), (0.62, 0.28, 0.77), 0.36, n=12)
    limb("bone", (0.62, 0.2, 0.75), (0.62, 0.27, 0.77), 0.22, n=10)
    limb("red", (0.62, 0.18, 0.75), (0.62, 0.26, 0.77), 0.09, n=8)
    for s in (1, -1):
        limb("wood", (0.62 + 0.26 * s, 0.4, 0.15), (0.62 + 0.1 * s, 0.3, 1.0), 0.04, n=5)
    limb("rust", (0.35, -0.75, 0.2), (0.85, -0.62, 0.2), 0.05, 0.03, n=5)


@model(None)
def snaggletooths_rocket_post():
    """A shaky stand with a rack of rockets, which turns. The rack is all that lies above 1.62."""
    disc("bark", (0, 0, 0.05), 0.95, 0.1, 9)
    for sx in (1, -1):
        for sy in (1, -1):
            limb("bark", (0.68 * sx, 0.62 * sy, 0.05), (0.46 * sx, 0.44 * sy, 1.42), 0.085, 0.075)
        limb("wood", (0.66 * sx, -0.6, 0.35), (0.5 * sx, 0.48, 1.15), 0.045, n=5)
    limb("wood", (-0.66, -0.6, 0.35), (0.52, -0.5, 1.12), 0.045, n=5)
    limb("wood", (0.66, 0.6, 0.35), (-0.52, 0.5, 1.12), 0.045, n=5)
    box("wood", (0, 0, 1.4), (1.35, 1.3, 0.1), rot=(0, 0.02, 0.03))
    # Its parapet.
    box("side_color", (0, -0.68, 1.3), (1.3, 0.06, 0.42), rot=(0.08, 0.03, 0))
    box("side_color", (0.69, 0, 1.3), (0.06, 1.25, 0.42), rot=(0.02, 0.06, 0))
    box("side_color", (-0.69, 0, 1.3), (0.06, 1.25, 0.42), rot=(-0.03, -0.06, 0))
    box("rust", (-0.3, -0.73, 1.26), (0.42, 0.05, 0.36), rot=(0.08, 0.14, 0))
    cone("dark", (0, 0, 1.52), 0.34, 0.28, 0.14, n=9)
    # Spare rockets.
    box("wood", (0.45, -0.68, 0.24), (0.5, 0.34, 0.3), rot=(0, 0, 0.2))
    for i in range(3):
        limb("grey", (0.3 + i * 0.14, -0.7 + i * 0.02, 0.3), (0.29 + i * 0.15, -0.72, 0.62), 0.055, n=6)
        limb("red", (0.29 + i * 0.15, -0.72, 0.62), (0.285 + i * 0.152, -0.725, 0.78), 0.055, 0, n=6)
    for i in range(4):
        limb("woodlight", (-0.18, -0.95 + i * 0.05 + 0.02, 0.2 + i * 0.3), (0.18, -0.95 + i * 0.05 + 0.02, 0.2 + i * 0.3), 0.025, n=4)
    for s in (1, -1):
        limb("wood", (0.18 * s, -0.95, 0.05), (0.18 * s, -0.76, 1.2), 0.03, n=5)
    # The rack, aimed a little up.
    for s in (1, -1):
        limb("steel", (0.36 * s, 0.06, 1.68), (0.4 * s, 0.0, 2.1), 0.06, n=5)
    limb("dark", (0, 0, 1.66), (0, 0, 1.78), 0.24, n=8)
    box("steel", (0, 0.02, 1.76), (0.8, 0.3, 0.09))
    aim = 0.26
    for x in (0.17, -0.17):
        for up in (0.0, 0.32):
            y, z = up * SN(aim), 1.99 + up * C(aim)
            f, u = 0.5 * C(aim), 0.5 * SN(aim)
            limb("dark", (x, y + f, z - u), (x, y - f, z + u), 0.155, n=8)
            limb("red", (x, y - f, z + u), (x, y - f * 1.42, z + u * 1.42), 0.12, 0.01, n=8)
            limb("rust", (x, y + f * 1.12, z - u * 1.12), (x, y + f * 0.92, z - u * 0.92), 0.17, 0.155, n=8)
    box("side_color", (0, 0.14, 2.5), (0.74, 0.72, 0.06), rot=(-aim, 0, 0))
    for s in (1, -1):
        box("side_color", (0.36 * s, 0.05, 2.15), (0.05, 0.66, 0.6), rot=(-aim, 0, 0))


def station(turn=1):
    """What the three Resource Stations share: a yard with a leaning shed in the back."""
    disc("bark", (0, 0, 0.06), 1.44, 0.12, 10)
    box("rust", (-0.42 * turn, 0.62, 0.72), (1.5, 0.95, 1.25), rot=(0, 0, 0.04 * turn), top=0.96)
    for s in (1, -1):
        limb("bark", ((-0.42 + 0.76 * s) * turn, 0.12, 0.05), ((-0.42 + 0.74 * s) * turn, 0.12, 1.33 - 0.07 * s), 0.08)
    box("black", (-0.62 * turn, 0.12, 0.5), (0.46, 0.06, 0.8))
    box("wood", (-0.02 * turn, 0.1, 0.85), (0.42, 0.06, 0.32), rot=(0, 0.12, 0))
    patched_roof((-0.4 * turn, 0.5, 1.5), (1.95, 1.5), (0.2, 0.1 * turn, 0))


@model(None)
def snaggletooths_wood_station():
    station()
    # A saw made of a gear, stuck in a log.
    for x in (0.0, 1.0):
        limb("wood", (x, -0.95, 0.1), (x, -0.5, 0.42), 0.055)
        limb("wood", (x, -0.5, 0.1), (x, -0.95, 0.42), 0.055)
    limb("bark", (-0.35, -0.72, 0.58), (1.22, -0.72, 0.58), 0.19, n=9)
    limb("woodlight", (-0.38, -0.72, 0.58), (-0.35, -0.72, 0.58), 0.155, n=9)
    limb("woodlight", (1.22, -0.72, 0.58), (1.25, -0.72, 0.58), 0.155, n=9)
    limb("steel", (0.5, -0.72, 0.86), (0.55, -0.72, 0.86), 0.46, n=14)
    for i in range(11):
        t = i * 2 * PI / 11
        box("steel", (0.525, -0.72 + 0.49 * C(t), 0.86 + 0.49 * SN(t)), (0.05, 0.13, 0.13), rot=(t + 0.4, 0, 0))
    limb("dark", (0.42, -0.72, 0.86), (0.62, -0.72, 0.86), 0.12, n=8)
    limb("bark", (0.72, 0.0, 0.1), (0.72, -0.72, 0.9), 0.06)
    # Logs, stacked.
    for x, z in ((0.68, 0.3), (1.02, 0.3), (0.85, 0.6)):
        limb("bark", (x, 0.02, z), (x, 0.98, z), 0.18, n=8)
        for y in (0.0, 1.0):
            limb("woodlight", (x, y - 0.02, z), (x, y + 0.02, z), 0.145, n=8)
    for x, y, r in ((-0.6, -0.85, 0.3), (-0.95, -0.55, -0.5), (-0.4, -1.1, 0.9)):
        box("woodlight", (x, y, 0.14), (0.34, 0.12, 0.05), rot=(0, 0, r))


@model(None)
def snaggletooths_ore_station():
    station()
    # A hopper that rains stones into a cart.
    for sx in (1, -1):
        for sy in (1, -1):
            limb("bark", (0.8 + 0.36 * sx, 0.3 + 0.36 * sy, 0.05), (0.8 + 0.3 * sx, 0.3 + 0.3 * sy, 1.3), 0.06)
    cone("steel", (0.8, 0.3, 1.2), 0.2, 0.66, 0.7, rot=(0, 0, PI / 4), n=4)
    for x, y, z, r, m in ((0.68, 0.18, 1.55, 0.25, "stone"), (0.98, 0.38, 1.55, 0.22, "ore"), (0.72, 0.48, 1.6, 0.22, "ore"), (0.95, 0.1, 1.52, 0.18, "stonedark")):
        ball(m, (x, y, z), (r, r, r * 0.85), rot=(x, y, z), sub=1)
    box("rust", (0.72, -0.12, 0.88), (0.34, 0.6, 0.06), rot=(0.7, 0, 0))
    for x in (0.38, 0.86):
        limb("grey", (x, -1.2, 0.14), (x, 0.0, 0.14), 0.03, n=4)
    for y in (-1.05, -0.72, -0.4):
        box("wood", (0.62, y, 0.12), (0.72, 0.1, 0.05))
    box("side_color", (0.62, -0.72, 0.5), (0.62, 0.74, 0.4), top=1.18)
    box("dark", (0.62, -0.72, 0.7), (0.62, 0.76, 0.03))
    for sx in (1, -1):
        for y in (-0.95, -0.5):
            limb("steel", (0.62 + 0.26 * sx, y, 0.27), (0.62 + 0.34 * sx, y, 0.27), 0.14, n=8)
    for x, y, r, m in ((0.5, -0.88, 0.2, "ore"), (0.76, -0.62, 0.21, "stone"), (0.5, -0.55, 0.16, "stonedark"), (0.78, -0.92, 0.15, "ore")):
        ball(m, (x, y, 0.76), (r, r, r * 0.85), rot=(y, x, r), sub=1)
    for x, y, r, m in ((-0.65, -0.72, 0.22, "stone"), (-0.95, -0.45, 0.16, "ore"), (-0.35, -0.95, 0.14, "ore")):
        ball(m, (x, y, 0.1 + r * 0.6), (r, r, r * 0.8), rot=(x, y, 0), sub=1)
    # A pick, left where it stuck.
    limb("wood", (-0.7, -0.78, 0.3), (-0.45, -0.98, 0.95), 0.03, n=5)
    limb("steel", (-0.68, -1.06, 0.88), (-0.24, -0.86, 0.95), 0.045, 0.02, n=4)


@model(None)
def snaggletooths_crystal_station():
    station()
    # A crane that is plainly not strong enough.
    limb("bark", (1.05, 0.85, 0.05), (0.95, 0.8, 2.2), 0.09)
    limb("wood", (1.0, 0.95, 2.05), (0.55, -0.75, 2.35), 0.065)
    limb("wood", (0.98, 0.82, 1.4), (0.8, 0.15, 2.18), 0.05)
    gearwheel("steel", (0.98, 0.68, 1.15), 0.24, 0.1, 8)
    limb("dark", (0.56, -0.72, 2.32), (0.56, -0.72, 1.62), 0.018, n=4)
    ring("steel", (0.56, -0.72, 1.56), 0.09, 0.03, (PI / 2, 0, 0), 8)
    # The crystals, in a tub.
    cone("rust", (0.56, -0.68, 0.32), 0.44, 0.56, 0.46, n=9)
    ring("side_color", (0.56, -0.68, 0.53), 0.56, 0.06, n=12)
    cone("dark", (0.56, -0.68, 0.5), 0.5, 0.5, 0.06, n=9)
    for x, y, h, r, a, b, m in ((0.56, -0.68, 1.05, 0.19, 0, 0, "glow_violet"), (0.8, -0.58, 0.75, 0.14, 0, 0.4, "purple"), (0.32, -0.6, 0.8, 0.15, 0.1, -0.4, "purple"),
                                (0.62, -0.92, 0.6, 0.12, 0.45, 0.1, "glow_violet"), (0.46, -0.42, 0.65, 0.12, -0.35, 0, "purple")):
        shard(m, (x, y, 0.62), r, h, (a, b, 0.3))
    for x, y, h, b in ((-0.75, -0.7, 0.5, -0.3), (-0.55, -0.9, 0.36, 0.4), (-1.0, -0.45, 0.3, -0.2)):
        shard("purple", (x, y, 0.2), 0.11, h, (0.2, b, 0))
    ball("glow_amber", (-0.95, 0.02, 1.25), 0.08, sub=1)


@model(None)
def snaggletooths_scrap_pile():
    """What a wreck leaves. No Side owns it, so it has no colour of one."""
    box("rust", (0.05, 0.02, 0.12), (1.05, 0.85, 0.22), rot=(0.05, -0.04, 0.3), top=0.8)
    box("steel", (-0.4, -0.2, 0.22), (0.62, 0.5, 0.05), rot=(0.35, -0.35, 0.5))
    box("grey", (0.42, 0.2, 0.26), (0.55, 0.6, 0.05), rot=(-0.3, 0.45, 0.2))
    box("wood", (0.3, -0.42, 0.18), (0.7, 0.13, 0.07), rot=(0.1, 0.25, -0.5))
    box("rust", (-0.15, 0.4, 0.3), (0.4, 0.32, 0.3), rot=(0.4, 0.3, 0.9))
    limb("dark", (-0.62, 0.3, 0.12), (0.12, 0.02, 0.62), 0.075, n=7)
    limb("grey", (0.2, -0.1, 0.3), (0.5, -0.5, 0.75), 0.05)
    limb("steel", (0.02, -0.28, 0.4), (0.06, -0.36, 0.47), 0.27, n=12)
    for i in range(9):
        t = i * 2 * PI / 9
        box("steel", (0.04 + 0.29 * C(t), -0.32 + 0.21 * SN(t), 0.435 + 0.2 * SN(t)), (0.1, 0.1, 0.08), rot=(-0.72, 0, t))
    limb("dark", (0.0, -0.26, 0.38), (0.07, -0.38, 0.49), 0.08, n=8)
    ring("rust", (0.55, -0.05, 0.12), 0.2, 0.045, (0.2, 0.3, 0), 10)
    limb("bone", (-0.5, -0.45, 0.08), (-0.2, -0.55, 0.16), 0.03, n=5)


# --- What Auntie Fizz throws. No Side owns a bomb, and each stands on the ground at its origin.
@model(None)
def snaggletooths_sticky_bomb():
    ball("dark", (0, 0, 0.25), 0.235)
    # Glue, run down from the top, and a strap that ought to hold it all.
    ball("clay", (0, 0, 0.42), (0.17, 0.17, 0.075), sub=1)
    for i, low in enumerate((0.2, 0.3, 0.16, 0.27, 0.22)):
        t = i * 2 * PI / 5 + 0.3
        path("clay", [(0.13 * C(t), 0.13 * SN(t), 0.43), (0.215 * C(t), 0.215 * SN(t), 0.33), (0.235 * C(t), 0.235 * SN(t), low)], 0.05, 0.035, n=5)
    ring("gold", (0, 0, 0.23), 0.235, 0.026, (0.25, 0.2, 0), 12)
    box("gold", (0.03, -0.24, 0.21), (0.11, 0.05, 0.1), rot=(0, 0.2, 0.1))
    # The neck and a fuse that is too short.
    cone("grey", (0, 0, 0.5), 0.085, 0.07, 0.09, n=8)
    path("cloth", [(0, 0, 0.54), (-0.02, 0.0, 0.62), (-0.09, 0.01, 0.68)], 0.024, 0.018, n=5)
    ball("glow_amber", (-0.1, 0.01, 0.69), 0.034, sub=1)


@model(None)
def snaggletooths_rolling_barrel():
    """It lies along x, as it rolls, 0.3 m from its middle to the ground."""
    middle = 0.3
    for a, b, r1, r2 in ((-0.37, -0.13, 0.235, 0.285), (-0.13, 0.13, 0.285, 0.285), (0.13, 0.37, 0.285, 0.235)):
        limb("wood" if a != -0.13 else "red", (a, 0, middle), (b, 0, middle), r1, r2, n=10)
    for x, r in ((-0.33, 0.25), (-0.14, 0.288), (0.14, 0.288), (0.33, 0.25)):
        limb("dark", (x - 0.028, 0, middle), (x + 0.028, 0, middle), r + 0.01, n=10)
    # Boards nailed on where it leaked, so that it is seen to turn.
    for t, x, m in ((0.4, 0.0, "woodlight"), (2.6, 0.03, "grey"), (4.6, -0.02, "bone")):
        box(m, (x, 0.272 * SN(t), middle + 0.272 * C(t)), (0.2, 0.15, 0.04), rot=(-t, 0, 0))
    for s in (1, -1):
        limb("bark", (0.36 * s, 0, middle), (0.38 * s, 0, middle), 0.19, n=10)
    path("cloth", [(0.37, 0, middle), (0.43, 0.02, middle + 0.03), (0.46, 0.06, middle + 0.08)], 0.024, 0.018, n=5)
    ball("glow_amber", (0.465, 0.065, middle + 0.09), 0.034, sub=1)
