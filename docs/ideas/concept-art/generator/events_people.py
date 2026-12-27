"""Who comes with a Map event, and the animals of the Runaway Pack Train. See roster_events.py."""

import bpy
from build_models import box, disc, human, limb
from events_parts import K, P, events
from mathutils import Matrix
from pictures import at, dyed, pinned, picture, someone


@events
def auditor():
    """Tall, with ledgers on the back and a pair of scales. A Unit's size."""
    someone(P["auditor"], 0, 0, reach=1.3)


@events
def surveyor():
    """With a flag and a bundle of stakes; her tripod is apart."""
    with dyed(side_color="ochre"):
        someone(P["surveyor"], 0, 0, reach=1.1, keep=lambda m, middle: middle.x > -0.56 and not (m in ("dark", "rival") and middle.z < 0.09 and middle.y < -0.5))


@events
def surveyor_tripod():
    """What she looks through before she plants a stake."""
    someone(P["surveyor"], -0.93, -0.45, reach=0.6, keep=lambda m, middle: m in ("brass", "glass", "woodlight") and middle.x < -0.6)


@events
def clerk():
    """Whoever writes down offers, payments and prizes: of the Tender, the Bridge and the Exhibition."""
    with at(s=K):
        human("skin", "coat", "dark", (0.3, -0.4, 1.2), (-0.36, -0.36, 1.15), w=0.95, head=0.165, hz=1.66)
        disc("dark", (0, 0, 1.79), 0.27, 0.04, 9)
        disc("dark", (0, 0, 1.89), 0.16, 0.18, 8)
        box("paper", (0.16, -0.45, 1.25), (0.35, 0.04, 0.4), rot=(-0.3, 0, 0))
        limb("wood", (-0.36, -0.36, 1.1), (-0.3, -0.42, 1.42), 0.02, n=4)


STOCKY = 0.65  # How long the beast's trunk is against the picture's, so that it fits a Unit's radius (ADR 0016).


def _beast(part):
    """The pack beast of the picture, with a shorter trunk: 0 is its body, 1 and 2 three legs each, 3 what it
    carries. Its head and tail reach past the trunk, and are its gear."""
    def by(m, middle):
        load = m in ("rival", "wood", "woodlight", "cloth", "wine") or m == "dark" and middle.z > 0.9
        leg = middle.z < 0.62 and abs(middle.x) > 0.3 and not load and m in ("hide", "dark")
        third = round((middle.y + 0.8) / 0.8)
        of = 3 if load else 1 + (third + (middle.x > 0)) % 2 if leg else 0
        skirt = m == "hidelight" and abs(middle.x) > 0.4
        if of != part or skirt and abs(middle.y) > 0.4:
            return None
        if load:
            return (0, 0, 0)
        if middle.y < -1.0 and not leg:
            return (0, 0.42, 0)
        if middle.y > 1.0:
            return (0, -0.44, 0)
        return (0, middle.y * (STOCKY - 1), 0)

    with at(s=0.3025):
        picture(P["beast"], by)
        for o in bpy.data.objects:
            if part == 0 and o.type == "MESH" and o.dimensions.y > 1:  # The two balls of its trunk.
                y = o.matrix_world.translation.y
                shorter = Matrix.Translation((0, y, 0)) @ Matrix.Diagonal((1, STOCKY, 1, 1)) @ Matrix.Translation((0, -y, 0))
                o.matrix_world = shorter @ o.matrix_world


@events
@pinned(0.0)
def pack_beast():
    """Six legs, 0.55 m high at the back. Its legs are apart, three and three."""
    _beast(0)


@events
@pinned(0.0)
def pack_beast_legs_a():
    _beast(1)


@events
@pinned(0.0)
def pack_beast_legs_b():
    _beast(2)


@events
@pinned(0.0)
def pack_beast_load():
    """Crates and a blanket. Gone when they were opened at home."""
    _beast(3)


@events
def feed_bowl():
    """What a Worker holds out to one, or puts down."""
    disc("wood", (0, 0, 0.04), 0.14, 0.08, 9)
    disc("goods", (0, 0, 0.08), 0.11, 0.03, 8)
