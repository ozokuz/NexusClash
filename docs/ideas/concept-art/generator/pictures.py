"""The pictures of Glades and of Map events, as parts for roster_glades.py, roster_events.py and
roster_peoples.py.

Each section of docs/ideas/modes/art has a models.py with one function per picture. load() reads it
without rendering anything, picture() runs one of its functions and decides about each part, by its
material and its middle: whether it stays, where it goes, and what it is made of. Nobody stands in a
model, nor does the ground: those parts are left out by name (`without`).

What glows in a picture becomes "lamp", which tools/export_models.py makes a mesh of its own, so that
the game can darken it. Balls and rings are made of fewer faces than in the pictures.
"""

import math
import sys
import types
from contextlib import contextmanager
from pathlib import Path

import bpy
import build_models
from build_models import GLOW
from mathutils import Matrix, Vector

ART = Path(__file__).resolve().parents[2] / "modes/art"
GLOW.update({
    "lamp": "ffc861", "lamp_blue": "38b6ea", "lamp_green": "8fe070", "lamp_red": "ff5533",
    "lamp_violet": "a56bf0", "lamp_star": "ffb04a", "lamp_egg": "e0a24a",
    # What glows and never goes dark by itself: a mesh of the body.
    "crystalglow": "62c4de",
})
# What a part is made of in the game, by what it is made of in the picture.
DYED = {
    "glow_amber": "lamp", "glow_blue": "lamp_blue", "glow_green": "lamp_green", "glow_red": "lamp_red",
    "glow_violet": "lamp_violet", "star": "lamp_star", "eggglow": "lamp_egg",
}
STAY = (0, 0, 0)

_mat, _ball, _ring = build_models.mat, build_models.ball, build_models.ring


def _dyed(name):
    return _mat(DYED.get(name, name))


def ball(m, loc, size, rot=(0, 0, 0), sub=2, mir=False):
    biggest = size if isinstance(size, (int, float)) else max(size)
    _ball(m, loc, size, rot, 1 if biggest < 0.42 else min(sub, 2), mir)


def ring(m, loc, big, small, rot=(0, 0, 0), n=16, mir=False):
    before = set(bpy.data.objects)
    _ring(m, loc, big, small, rot, 3, mir)
    for o in set(bpy.data.objects) - before:
        data = bpy.data.meshes.new(m)
        n_, k = max(6, min(n, 16)), 4
        verts = [
            Matrix.Rotation(2 * build_models.PI * i / n_, 3, "Z")
            @ Vector((big + small * (1 if j == 0 else -1 if j == 2 else 0), 0, small * (1 if j == 1 else -1 if j == 3 else 0)))
            for i in range(n_) for j in range(k)
        ]
        faces = [
            (i * k + j, (i + 1) % n_ * k + j, (i + 1) % n_ * k + (j + 1) % k, i * k + (j + 1) % k)
            for i in range(n_) for j in range(k)
        ]
        data.from_pydata(verts, [], faces)
        data.materials.append(o.data.materials[0])
        o.data = data


build_models.mat, build_models.ball, build_models.ring = _dyed, ball, ring


def load(section):
    """The names of docs/ideas/modes/art/<section>/models.py, its ground at z = 0."""
    kit = types.ModuleType("kit")
    kit.__dict__.update({k: v for k, v in vars(build_models).items() if not k.startswith("__")})
    kit.__dict__.update({
        "SCENES": set(),
        "colour": build_models.COLORS.__setitem__,
        "model": lambda height: lambda make: make,
        "scene": lambda make: make,
        "run": lambda file: None,
    })
    source = ART / section / "models.py"
    names = {"__file__": str(source), "__name__": section}
    before = sys.modules.get("kit")
    sys.modules["kit"] = kit
    path = list(sys.path)
    try:
        exec(compile(source.read_text(), str(source), "exec"), names)
    finally:
        sys.path[:] = path
        if before is None:
            del sys.modules["kit"]
        else:
            sys.modules["kit"] = before
    names["DEPTH"] = 0.0
    return names


def nothing(*_, **__):
    pass


@contextmanager
def without(names, *parts):
    """Makes the functions called `parts` do nothing inside the block."""
    before = {part: names[part] for part in parts}
    names.update(dict.fromkeys(parts, nothing))
    try:
        yield
    finally:
        names.update(before)


@contextmanager
def dyed(**materials):
    """Makes parts of these materials out of others inside the block."""
    before = dict(DYED)
    DYED.update(materials)
    try:
        yield
    finally:
        DYED.clear()
        DYED.update(before)


@contextmanager
def at(x=0, y=0, z=0, r=0, s=1, tilt=(0, 0)):
    """Moves, turns and scales every part made inside the block."""
    before = set(bpy.data.objects)
    yield
    bpy.context.view_layer.update()
    m = (Matrix.Translation((x, y, z)) @ Matrix.Rotation(r, 4, "Z") @ Matrix.Rotation(tilt[0], 4, "X")
         @ Matrix.Rotation(tilt[1], 4, "Y") @ Matrix.Scale(s, 4))
    for o in set(bpy.data.objects) - before:
        o.matrix_world = m @ o.matrix_world
    build_models._necks.clear()


@contextmanager
def fattened(k):
    """Makes every part made inside the block `k` times as wide along x, also those that are turned."""
    before = set(bpy.data.objects)
    yield
    bpy.context.view_layer.update()
    for o in set(bpy.data.objects) - before:
        o.data.transform(Matrix.Scale(k, 4, (1, 0, 0)) @ o.matrix_world)
        o.matrix_world = Matrix.Identity(4)
    build_models._necks.clear()


def picture(make, moved=lambda m, middle: STAY):
    """Runs `make` and asks `moved` about each part, by its material and its middle: where it goes
    from there, or None to leave it out."""
    before = set(bpy.data.objects)
    make()
    bpy.context.view_layer.update()
    for part in set(bpy.data.objects) - before:
        middle = part.matrix_world @ (sum((Vector(c) for c in part.bound_box), Vector()) / 8)
        by = moved(part.data.materials[0].name, middle)
        if by is None:
            bpy.data.objects.remove(part)
        else:
            part.matrix_world = Matrix.Translation(by) @ part.matrix_world
    build_models._necks.clear()


def someone(make, x, y, z=0.0, turn=0.0, k=0.62, reach=0.85, high=3.0, keep=lambda m, middle: True):
    """Only the figure that stands at x, y, z in a picture, at the origin, facing -Y, `k` times as big."""
    def by(m, middle):
        near = math.hypot(middle.x - x, middle.y - y) < reach and middle.z < z + high
        return (-x, -y, -z) if near and keep(m, middle) else None

    with at(r=-turn, s=k):
        picture(make, by)


def surface(m, verts, faces):
    """A mesh of its own from corners and faces, all facing up or out."""
    data = bpy.data.meshes.new(m)
    data.from_pydata(verts, [], faces)
    data.materials.append(build_models.mat(m))
    bpy.context.scene.collection.objects.link(bpy.data.objects.new(m, data))


def pinned(pin):
    """Lifts a model that turns, hangs or floats, so that its own origin lies `pin` above the ground:
    build() puts the lowest point of every model on the ground. Its scene lowers it by that."""
    def wrap(make):
        def made():
            with at(0, 0, pin):
                make()
            surface("dark", [(0, 0, 0), (0.002, 0, 0), (0, 0.002, 0)], [(0, 1, 2)])

        made.__name__ = make.__name__
        return made

    return wrap


def roster(prefix):
    """A decorator that registers a function as the model <prefix>_<its name>."""
    def wrap(make):
        build_models.MODELS[f"{prefix}_{make.__name__}"] = (make, None)
        return make

    return wrap
