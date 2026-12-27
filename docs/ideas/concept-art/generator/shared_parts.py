"""What the rosters of the Clankers, the Elarans and shared.blend have in common: solids, a frame to build in, and
the parts of a house of plaster and timber under slate. It holds no models and changes no colours by itself."""

import math
from contextlib import contextmanager

import bmesh
import bpy
from build_models import C, SN, ball, box, cone, limb, mat, shard
from mathutils import Matrix, Vector

# Final colours of masonry, timber and slate, for the COLORS of a roster that builds with them; build_models.py has
# muted its own already. The slate is grey enough not to be the Cyan Side's.
HOUSE_COLORS = {
    "slate": "3f4856", "slatedark": "353d4a", "plaster": "b9ab8b", "beam": "5a3f29", "oak": "745338",
    "ashlar": "7f7d78", "ashlardark": "63625f", "ashlarlight": "989589", "iron": "3b3f45",
}


@contextmanager
def at(x=0, y=0, z=0, r=0, s=1, tilt=(0, 0)):
    """Moves, turns and scales every part made inside the block."""
    before = set(bpy.data.objects)
    yield
    bpy.context.view_layer.update()
    m = (Matrix.Translation((x, y, z)) @ Matrix.Rotation(r, 4, "Z") @ Matrix.Rotation(tilt[0], 4, "X")
         @ Matrix.Rotation(tilt[1], 4, "Y") @ Matrix.Scale(s, 4))
    for o in bpy.data.objects:
        if o not in before:
            o.matrix_world = m @ o.matrix_world


def grounded(make):
    """Keeps a model that hangs above the ground at its height: build() sets the lowest point on the ground."""
    def made():
        before = set(bpy.data.objects)
        make()
        m = next(o for o in bpy.data.objects if o not in before).data.materials[0].name
        data = bpy.data.meshes.new(m)
        data.from_pydata([(0, 0, 0), (0.002, 0, 0), (0, 0.002, 0)], [], [(0, 1, 2)])
        data.materials.append(mat(m))
        bpy.context.scene.collection.objects.link(bpy.data.objects.new(m, data))

    made.__name__ = make.__name__
    return made


def solid(m, near, far):
    """A solid between two outlines of as many points. The game draws only the outside of a face, so all are turned out."""
    n = len(near)
    faces = [tuple(range(n)), tuple(range(n, 2 * n))]
    faces += [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    me = bpy.data.meshes.new("solid")
    me.from_pydata([Vector(p) for p in (*near, *far)], [], faces)
    whole = bmesh.new()
    whole.from_mesh(me)
    bmesh.ops.recalc_face_normals(whole, faces=whole.faces)
    whole.to_mesh(me)
    whole.free()
    o = bpy.data.objects.new("solid", me)
    bpy.context.scene.collection.objects.link(o)
    me.materials.append(mat(m))


def extrude(m, outline, x0, x1):
    """A solid with the outline [(y, z), ...] between x0 and x1."""
    solid(m, *([(x, y, z) for y, z in outline] for x in (x0, x1)))


def slates(x, y, z, length, d, rise, turn=0.0, over=0.14, n=5, ends=0.12, ridge="side_color", eaves="side_color"):
    """A pitched roof whose ridge lies along x before the turn, over walls `d` deep that end at z. Its courses overlap."""
    k = rise / (d / 2)
    low, foot = -(d / 2 + over), -over * k
    long = math.hypot(d / 2 + over, rise + over * k)
    up = ((d / 2 + over) / long, (rise + over * k) / long)  # Along the slope.
    out = (-up[1], up[0])
    half = length / 2 + ends
    with at(x, y, z, turn):
        for s in (1, -1):
            for i in range(n):
                a, b = i / n * long, min(long, (i + 1.12) / n * long)
                at_ = lambda t, h: ((low + up[0] * t + out[0] * h) * s, foot + up[1] * t + out[1] * h)  # noqa: E731
                m = eaves if i == 0 and eaves else "slatedark" if i % 2 else "slate"
                if i == 0 and eaves:  # Only the edge is painted.
                    edge = 0.13
                    extrude(eaves, [at_(-0.02, 0.0), at_(edge, 0.0), at_(edge, 0.1), at_(-0.02, 0.115)], -half - 0.01, half + 0.01)
                    a, m = edge - 0.01, "slate"
                extrude(m, [at_(a, 0.0), at_(b, 0.0), at_(b, 0.045), at_(a, 0.09)], -half, half)
            for e in (1, -1):  # The boards that close its ends.
                x0, x1 = sorted((half * e, (half - 0.07) * e))
                extrude("beam", [at_(0.02, -0.07), at_(long, -0.07), at_(long, 0.02), at_(0.02, 0.02)], x0, x1)
        top = foot + up[1] * long
        extrude(ridge, [(-0.12, top - 0.02), (-0.03, top + 0.11), (0.03, top + 0.11), (0.12, top - 0.02)], -half - 0.03, half + 0.03)


def gable(x, y, z, length, d, rise, turn=0.0):
    """The plaster under slates() of the same size, with a post and two struts in each end."""
    with at(x, y, z, turn):
        extrude("plaster", [(-d / 2, -0.02), (d / 2, -0.02), (0, rise)], -length / 2, length / 2)
        for s in (1, -1):
            e = (length / 2 + 0.02) * s
            box("beam", (e, 0, rise * 0.43), (0.08, 0.1, rise * 0.86))
            box("beam", (e, 0, 0.02), (0.1, d, 0.12))
            for t in (1, -1):
                limb("beam", (e, 0.02 * t, 0.06), (e, d * 0.25 * t, rise * 0.44), 0.045, n=4)


def framed(x, y, z, w, h, turn=0.0, bays=4, windows=(), doors=()):
    """Timbers on a wall that faces -y before the turn: posts, rails, a brace in every bay without a window."""
    with at(x, y, z, turn):
        for i in range(bays + 1):
            box("beam", (-w / 2 + i * w / bays, 0, h / 2), (0.1, 0.09, h))
        for dz in (0.05, h - 0.05):
            box("beam", (0, 0, dz), (w + 0.1, 0.1, 0.1))
        for i in range(bays):
            bx = -w / 2 + (i + 0.5) * w / bays
            if i in windows:
                window(bx, -0.02, h * 0.54, min(0.3, w / bays * 0.56), h * 0.42)
            elif i not in doors:
                s = 1 if i % 2 else -1
                limb("beam", (bx - w / bays * 0.42 * s, 0.0, 0.08), (bx + w / bays * 0.42 * s, 0.0, h - 0.08), 0.042, n=4)


def window(x, y, z, w=0.3, h=0.4, turn=0.0, light="glow_window"):
    with at(x, y, z, turn):
        box("beam", (0, 0, 0), (w + 0.12, 0.08, h + 0.12))
        box(light, (0, -0.035, 0), (w, 0.05, h))
        box("beam", (0, -0.06, 0), (0.03, 0.03, h))
        box("beam", (0, -0.06, 0.02), (w, 0.03, 0.03))
        box("oak", (0, -0.07, -h / 2 - 0.05), (w + 0.18, 0.12, 0.05))


def banner(x, y, top, w, h, turn=0.0):
    """Cloth in the Side's colour with two points, on a wall that faces -y before the turn."""
    with at(x, y, top, turn):
        limb("beam", (-w * 0.62, -0.05, 0), (w * 0.62, -0.05, 0), 0.03, n=5)
        solid("side_color", *([(-w / 2, b, 0), (w / 2, b, 0), (w / 2, b, -h), (0, b, -h * 0.8), (-w / 2, b, -h)] for b in (-0.03, -0.07)))
        shard("ashlarlight", (0, -0.075, -h * 0.4), w * 0.16, h * 0.34, n=4)


def pennant(x, y, z, h, way=0.5, size=0.5):
    limb("beam", (x, y, z), (x, y, z + h), 0.03, 0.02, n=5)
    ball("ashlarlight", (x, y, z + h), 0.045, sub=1)
    a, b = C(way), SN(way)
    p = [(0.02, z + h - 0.06), (size, z + h - 0.2), (0.02, z + h - 0.36)]
    solid("side_color", *([(x + a * q - b * t, y + b * q + a * t, r) for q, r in p] for t in (0.02, -0.02)))


def barrel(x, y, z, r=0.14, h=0.34):
    for a, b, dz in ((0.84, 1, 0.25), (1, 0.84, 0.75)):
        cone("oak", (x, y, z + h * dz), r * a, r * b, h / 2, n=9)
    for dz in (0.2, 0.8):
        cone("iron", (x, y, z + h * dz), r * 0.99, r * 0.99, 0.03, n=9)
