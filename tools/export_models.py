"""Exports the game's models from the concept-art Blender files into .glb files next to their scenes
in src/NexusClash.Game/Game, and checks that each fits its size in the game.

    uv run tools/export_models.py [faction ...]

With no name it exports every Faction. The models are listed in tools/model_table.py. It needs
Blender 5 on PATH, or BLENDER_BIN set to it, and the .blend files from Git LFS. Every part in the
"side_color" material becomes its own mesh, SideColor, which the scenes recolour per Side. So do
those in a "lamp" material, whose mesh Lamp can go dark, and in "goods", whose mesh Goods takes a
Good's colour. A Turret's head becomes its own mesh too, so it can turn towards its target, and so
do a Hero's arms and gear, which stick out of the body: only the body has to fit in the Hero's
radius (ADR 0019).
"""

from __future__ import annotations

import os
import shutil
import subprocess
import sys
from collections.abc import Iterator
from pathlib import Path

if __name__ == "__main__":  # Blender doesn't look for modules beside the script it runs.
    sys.path.insert(0, str(Path(__file__).resolve().parent))

from model_glb import Part, read_parts
from model_table import Model, chosen

ROOT = Path(__file__).resolve().parent.parent
IDEAS = ROOT / "docs" / "ideas"
CONCEPT_ART = IDEAS / "concept-art"
GAME = ROOT / "src" / "NexusClash.Game" / "Game"
SIDE_COLOR = "side_color"
# The parts that become meshes of their own, by how the names of their materials start.
OWN_MESHES = {SIDE_COLOR: "SideColor", "lamp": "Lamp", "goods": "Goods"}


# Bulwark's Lockdown wall, which no .blend holds: boxes in the materials of clankers_bulwark, each
# as (material, middle, size), in metres. Its front is at -Y. All of it together is as wide and deep
# as the wall in the match: 3 by 0.75.
WALL_TARGET = "Heroes/Bulwark/lockdown_wall"
WALL_BOXES: tuple[tuple[str, tuple[float, ...], tuple[float, ...]], ...] = tuple(
    box
    for side in (-1.0, 1.0)
    for box in (
        ("steel", (side * 0.83, -0.25, 0.6), (1.26, 0.13, 1.08)),
        ("grey", (side * 0.83, -0.335, 0.62), (1.02, 0.06, 0.78)),
        (SIDE_COLOR, (side * 0.83, -0.355, 0.84), (0.86, 0.03, 0.12)),
        ("bee", (side * 0.83, -0.34, 1.16), (1.26, 0.07, 0.09)),
        ("dark", (side * 0.83, -0.34, 0.12), (1.26, 0.07, 0.12)),
        ("grey", (side * 1.47, -0.2, 0.58), (0.06, 0.3, 1.12)),
        ("grey", (side * 0.4, -0.02, 0.32), (0.1, 0.42, 0.12)),
        ("grey", (side * 1.2, -0.02, 0.32), (0.1, 0.42, 0.12)),
        ("dark", (side * 0.4, 0.27, 0.05), (0.24, 0.2, 0.1)),
        ("dark", (side * 1.2, 0.27, 0.05), (0.24, 0.2, 0.1)),
        ("dark", (side * 0.4, 0.2, 0.2), (0.1, 0.1, 0.28)),
        ("dark", (side * 1.2, 0.2, 0.2), (0.1, 0.1, 0.28)),
    )
) + (("steel", (0.0, -0.31, 0.5), (0.5, 0.1, 0.86)),)


def blend_of(model: Model) -> Path:
    return IDEAS / model.blend if model.blend else CONCEPT_ART / f"{model.faction}.blend"


def path_of(model: Model) -> Path:
    return GAME / f"{model.target}.glb"


def problems_of(model: Model) -> list[str]:
    """What is wrong with the exported file of `model`."""
    path = path_of(model)
    if not path.is_file():
        return [f"{model.source}: {path.relative_to(ROOT)} is missing. Run this tool."]
    return misfits(model, read_parts(path))


def mesh_of(material: str) -> str:
    """The mesh that a part of `material` belongs to."""
    return next((mesh for start, mesh in OWN_MESHES.items() if material.startswith(start)), "Body")


def misfits(model: Model, parts: dict[str, Part]) -> list[str]:
    """What is wrong with a model of these parts."""
    problems = []
    fitted = [part for name, part in parts.items() if not name.startswith(("Gear", "Head"))]
    for axis, side in ((0, "wide"), (2, "deep")):
        # What it stands on is its origin, so half of it must fit on each side.
        size = 2 * max((max(-part.low[axis], part.high[axis]) for part in fitted), default=0)
        if size > model.widest + 0.005:
            problems.append(
                f"{model.source}: {size:.2f} m {side} round its origin, over {model.widest} m."
            )
    if model.has_side_color and "SideColor" not in parts:
        problems.append(f"{model.source}: nothing in it is in {SIDE_COLOR}.")
    for name, part in parts.items():
        own = {mesh_of(material) for material in part.materials} - {"Body"}
        if any((mesh in name) != (mesh in own) for mesh in OWN_MESHES.values()):
            problems.append(f"{model.source}: {name} has the wrong material: {part.materials}.")
    if model.head_above is not None and "Head" not in parts:
        problems.append(f"{model.source}: nothing in it lies above {model.head_above} m.")
    return problems


def export(factions: list[str]) -> None:
    """Runs inside Blender."""
    for model in chosen(factions):
        _export(model)
    if not factions or "clankers" in factions:
        _export_wall()


def _export_wall() -> None:
    import bpy

    bpy.ops.wm.open_mainfile(filepath=str(CONCEPT_ART / "clankers.blend"))
    materials = {m.name: m for m in bpy.data.objects["clankers_bulwark"].data.materials}
    _strip_colour_nodes(materials.values())
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj)

    parts: dict[str, list] = {"Body": [], "SideColor": []}
    for material, middle, size in WALL_BOXES:
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=middle)
        box = bpy.context.active_object
        box.scale = size
        bpy.ops.object.transform_apply(location=True, rotation=False, scale=True)
        bevel = box.modifiers.new("Bevel", "BEVEL")
        bevel.width = min(size) * 0.2
        bevel.segments = 1
        bpy.ops.object.modifier_apply(modifier=bevel.name)
        box.data.materials.append(materials[material])
        parts["SideColor" if material == SIDE_COLOR else "Body"].append(box)

    for name, boxes in parts.items():
        bpy.ops.object.select_all(action="DESELECT")
        for box in boxes:
            box.select_set(True)
        bpy.context.view_layer.objects.active = boxes[0]
        bpy.ops.object.join()
        boxes[0].name = boxes[0].data.name = name
    _write_glb(WALL_TARGET)


def _strip_colour_nodes(materials) -> None:
    """The shading Blender adds to a colour stays behind: a .glb holds only the colour itself."""
    for material in materials:
        shader = material.node_tree.nodes["Principled BSDF"]
        for link in list(shader.inputs["Base Color"].links):
            material.node_tree.links.remove(link)


def _write_glb(name: str) -> None:
    import bpy

    target = GAME / f"{name}.glb"
    target.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.gltf(
        filepath=str(target),
        export_format="GLB",
        export_yup=True,
        export_texcoords=False,
        export_vertex_color="NONE",
    )
    print(f"[NexusClash] Exported {target.relative_to(ROOT)}")


def _export(model: Model) -> None:
    import bmesh
    import bpy

    bpy.ops.wm.open_mainfile(filepath=str(blend_of(model)))
    source = bpy.data.objects[model.source]
    _strip_colour_nodes(source.data.materials)
    names = [material.name for material in source.data.materials]
    meshes = [mesh_of(name) for name in names]

    whole = bmesh.new()
    whole.from_mesh(source.data)
    whole.transform(source.matrix_world.to_3x3().to_4x4())
    if model.keeps:
        _keep(whole, model)
    apart = _faces_apart(whole, model)
    xs, ys = ([v.co[axis] for v in whole.verts] for axis in (0, 1))
    scale = 1.0
    if model.longest_side is not None:
        scale = model.longest_side / max(max(xs) - min(xs), max(ys) - min(ys))
    elif model.body_reach is not None:
        body = [v for face in whole.faces if face.index not in apart for v in face.verts]
        # A creature can be all gear.
        fit = model.widest / 2 / max((v.co.xy.length for v in body), default=model.body_reach)
        scale = fit if model.grows else min(1.0, fit)

    # A building is centred on its footprint; a Unit keeps its origin, which it stands and turns on.
    centred = model.longest_side is not None and model.head_above is None
    offset = (-(max(xs) + min(xs)) / 2, -(max(ys) + min(ys)) / 2, 0.0) if centred else (0, 0, 0)

    for obj in list(bpy.data.objects):
        if obj is not source:
            bpy.data.objects.remove(obj)

    apart_name = "Head" if model.head_above is not None else "Gear"
    for name, is_apart, mesh_name in (
        ("Body", False, "Body"),
        *((own, False, own) for own in OWN_MESHES.values()),
        (apart_name, True, "Body"),
        *((f"{apart_name}{own}", True, own) for own in OWN_MESHES.values()),
    ):
        part = whole.copy()
        part.faces.ensure_lookup_table()
        dropped = [
            face
            for face in part.faces
            if (face.index in apart) != is_apart or meshes[face.material_index] != mesh_name
        ]
        bmesh.ops.delete(part, geom=dropped, context="FACES")
        if not part.faces:
            part.free()
            continue
        bmesh.ops.translate(part, verts=part.verts, vec=offset)
        bmesh.ops.scale(part, verts=part.verts, vec=(scale, scale, scale))
        mesh = bpy.data.meshes.new(name)
        for material in source.data.materials:
            mesh.materials.append(material)
        part.to_mesh(mesh)
        part.free()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        if name.startswith("Head") and name != "Head" and "Head" in bpy.data.objects:
            obj.parent = bpy.data.objects["Head"]  # It turns with the rest of the head.

    whole.free()
    bpy.data.objects.remove(source)
    _write_glb(model.target)


def _keep(mesh, model: Model) -> None:
    """Drops the loose parts of the picture that the model doesn't take in."""
    import bmesh

    dropped = []
    for part in _loose_parts(mesh):
        verts = {vert for face in part for vert in face.verts}
        middle = []
        for axis in range(3):
            along = [vert.co[axis] for vert in verts]
            middle.append((min(along) + max(along)) / 2)
        if not any(
            all(low[axis] <= middle[axis] <= high[axis] for axis in range(3))
            for low, high in model.keeps
        ):
            dropped.extend(verts)
    bmesh.ops.delete(mesh, geom=dropped, context="VERTS")


def _faces_apart(mesh, model: Model) -> set[int]:
    """The faces of the loose parts outside the body: a Turret's head, a Unit's arms and gear."""
    apart: set[int] = set()
    for part in _loose_parts(mesh):
        verts = [vert.co for face in part for vert in face.verts]
        is_head = model.head_above is not None and min(v.z for v in verts) > model.head_above
        is_gear = (
            model.body_reach is not None and max(v.xy.length for v in verts) > model.body_reach
        )
        if is_head or is_gear:
            apart.update(face.index for face in part)
    return apart


def _loose_parts(mesh) -> Iterator[list]:
    """The faces of the mesh, in lists of those that hang together."""
    mesh.faces.ensure_lookup_table()
    mesh.faces.index_update()
    seen: set[int] = set()
    for start in mesh.faces:
        if start.index in seen:
            continue
        part, queue = [], [start]
        seen.add(start.index)
        while queue:
            face = queue.pop()
            part.append(face)
            for vert in face.verts:
                for neighbour in vert.link_faces:
                    if neighbour.index not in seen:
                        seen.add(neighbour.index)
                        queue.append(neighbour)
        yield part


def main(factions: list[str]) -> None:
    models = chosen(factions)
    blender = os.environ.get("BLENDER_BIN") or shutil.which("blender")
    if blender is None:
        raise SystemExit("Blender was not found: put it on PATH or set BLENDER_BIN.")
    command = [blender, "-b", "--factory-startup", "--python-exit-code", "1", "--python", __file__]
    # Blender may use the system's Python, which must not look for its packages in uv's environment.
    outside = {k: v for k, v in os.environ.items() if k not in ("VIRTUAL_ENV", "PYTHONHOME")}
    venv = str(ROOT / ".venv")
    outside["PATH"] = os.pathsep.join(
        entry for entry in outside["PATH"].split(os.pathsep) if not entry.startswith(venv)
    )
    if code := subprocess.run([*command, "--", *factions], cwd=ROOT, env=outside).returncode:
        raise SystemExit(code)

    print("\nModel, triangles, width x depth x height in metres")
    for model in models:
        parts = read_parts(path_of(model)).values()
        size = [max(p.high[i] for p in parts) - min(p.low[i] for p in parts) for i in (0, 2, 1)]
        sides = " x ".join(f"{side:.2f}" for side in size)
        print(f"{model.source}: {sum(part.triangles for part in parts)}, {sides}")
    if problems := [problem for model in models for problem in problems_of(model)]:
        raise SystemExit("\n".join(problems))


if __name__ == "__main__":
    if "bpy" in sys.modules:
        export(sys.argv[sys.argv.index("--") + 1 :])
    else:
        main(sys.argv[1:])
