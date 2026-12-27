"""Adds the rest of a Faction's roster to its Blender file: the Units and buildings that
build_models.py doesn't make. The other models in the file stay as they are.

blender -b --factory-startup --python-exit-code 1 \\
    --python docs/ideas/concept-art/generator/rosters.py -- snaggletooths [name ...]

The models of a Faction are the functions in roster_<faction>.py. roster_deposits.py is no Faction:
it holds most Deposits, which are all of deposits.blend, roster_land.py Wood, Ore, Crystal and what
lies and grows on the land of both worlds, and roster_mineral.py the Obstacles of the Mineral Planet.
roster_shared.py makes the Stations, sites and piles of every Faction, and shared_parts.py holds the
parts that more than one roster builds with, and land_parts.py those of the land and its Deposits.
roster_glades.py, roster_events.py and roster_peoples.py read the pictures of
docs/ideas/modes/art through pictures.py. Sizes there are the sizes in the
game, in metres, unless @model gives a height to scale to. Every build prints each model's size and
triangles and puts three pictures of it in renders/: one like the cards, one from the game's camera and one from
behind, as buildings turn.
With names, only those models are built again.
"""

import importlib
import sys
from pathlib import Path

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build_models as kit  # noqa: E402

GAP = 0.6
# The game looks down at 55 degrees, from in front of the models or from behind them.
VIEWS = {"": (-0.5, -1.0, 0.42), "_game": (0.0, -0.574, 0.819), "_back": (0.45, 0.5, 0.74)}


def main():
    faction, *wanted = sys.argv[sys.argv.index("--") + 1:]
    kit.MODELS.clear()
    importlib.import_module(f"roster_{faction}")
    unknown = set(wanted) - set(kit.MODELS)
    if unknown:
        raise SystemExit(f"No such model: {', '.join(sorted(unknown))}. Known: {', '.join(kit.MODELS)}")

    path = HERE.parent / f"{faction}.blend"
    if path.exists():
        bpy.ops.wm.open_mainfile(filepath=str(path))
        kit._mats.update({m.name: m for m in bpy.data.materials})
    else:  # deposits.blend and mineral.blend hold nothing from build_models.py.
        bpy.ops.wm.read_factory_settings(use_empty=True)
        kit.stage()
    scene = bpy.context.scene
    engine, side = scene.render.engine, scene.render.resolution_x
    scene.render.engine = "BLENDER_EEVEE"  # Quick pictures. The cards are made with Cycles.
    scene.eevee.taa_render_samples = 16
    scene.render.resolution_x = scene.render.resolution_y = 420
    others = [o for o in scene.objects if o.type == "MESH" and o.name not in kit.MODELS]
    for name in wanted or list(kit.MODELS):
        _remove(name)
        _build(name)

    # In a row along x, after the models that were there first.
    x = max((_edge(o, max) for o in others), default=-GAP) + GAP
    for name in kit.MODELS:
        o = bpy.data.objects.get(name)
        if o is None:
            raise SystemExit(f"{name} is not in {path.name} yet: build it too.")
        o.location.x = 0
        o.location.x = x - min(v.co.x for v in o.data.vertices)
        x += o.dimensions.x + GAP
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.context.view_layer.update()
    every = [o for o in scene.objects if o.type == "MESH"]
    kit.frame(scene.camera, [o.matrix_world @ v.co for o in every for v in o.data.vertices])
    scene.render.filepath = "//"
    scene.render.engine = engine
    scene.render.resolution_x = scene.render.resolution_y = side
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(path), compress=True)


def _edge(o, pick):
    return pick((o.matrix_world @ v.co).x for v in o.data.vertices)


def _remove(name):
    collection = bpy.data.collections.get(name)
    if collection is None:
        return
    for o in list(collection.objects):
        bpy.data.objects.remove(o)
    bpy.data.collections.remove(collection)


def _build(name):
    o = kit.build(name)
    bpy.context.view_layer.update()
    print(f"ROSTER {name}: {' x '.join(f'{side:.2f}' for side in o.dimensions)} m")
    collection = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(collection)
    for user in list(o.users_collection):
        user.objects.unlink(o)
    collection.objects.link(o)
    _render(o)


def _render(o):
    scene = bpy.context.scene
    for other in scene.objects:
        if other.type == "MESH":
            other.hide_render = other is not o
    for suffix, direction in VIEWS.items():
        _look(scene.camera, o, Vector(direction))
        scene.render.filepath = str(HERE / "renders" / f"{o.name}{suffix}.png")
        bpy.ops.render.render(write_still=True)
    for other in scene.objects:
        other.hide_render = False


def _look(cam, o, direction):
    """Fits the orthographic camera to `o`, seen from `direction`."""
    points = [v.co for v in o.data.vertices]
    middle = sum((Vector((pick(p.x for p in points), pick(p.y for p in points), pick(p.z for p in points)))
                  for pick in (min, max)), Vector()) / 2
    cam.location = middle + direction.normalized() * 30
    kit.look_at(cam, middle)
    bpy.context.view_layer.update()
    inverse = cam.matrix_world.inverted()
    seen = [inverse @ p for p in points]
    cam.data.ortho_scale = 2.1 * max(max(abs(p.x), abs(p.y)) for p in seen)


if __name__ == "__main__":
    main()
