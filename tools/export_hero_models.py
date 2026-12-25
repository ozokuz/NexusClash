"""Exports the Heroes, their Hero buildings and the Turret Foreman-01 drops from the concept-art
Blender files into .glb files next to their scenes in src/NexusClash.Game/Game/Heroes/.

    uv run tools/export_hero_models.py

It needs Blender 5 on PATH, or BLENDER_BIN set to it, and the .blend files from Git LFS. Every part
in the "side_color" material becomes its own mesh, SideColor, which the scenes recolour per Side. A
Turret's head becomes its own mesh too, so it can turn towards its target, and so do a Hero's arms
and gear, which stick out of the body: only the body has to fit in the Hero's radius (ADR 0019).
"""

from __future__ import annotations

import os
import shutil
import subprocess
import sys
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
CONCEPT_ART = ROOT / "docs" / "ideas" / "concept-art"
HEROES = ROOT / "src" / "NexusClash.Game" / "Game" / "Heroes"
SIDE_COLOR = "side_color"
HERO_RADIUS = 0.375


@dataclass(frozen=True)
class Model:
    """One model: its .blend file, its object in there, where it goes, and how it is fitted."""

    blend: str
    source: str
    target: str
    # Buildings are scaled until their longer side is this long, in metres; None keeps the size.
    longest_side: float | None = None
    # A Hero's parts that reach no further from its middle, in metres as authored, are its body,
    # which is shrunk to the radius of a Hero; the others are its arms and gear.
    body_reach: float | None = None
    # Parts whose lowest point lies above this height, in metres as authored, are the turning head.
    head_above: float | None = None


MODELS: tuple[Model, ...] = (
    Model("clankers", "clankers_foreman_01", "Foreman01/foreman_01", body_reach=0.42),
    Model("clankers", "clankers_bulwark", "Bulwark/bulwark", body_reach=0.5),
    Model("clankers", "clankers_switch_room", "SwitchRoom/switch_room", longest_side=3.8),
    Model("clankers", "clankers_blast_dock", "BlastDock/blast_dock", longest_side=3.8),
    Model("clankers", "clankers_drop_turret", "FieldTurret/field_turret", 1.6, head_above=0.45),
    Model("elarans", "elarans_captain_maren", "MarenVale/maren_vale", body_reach=0.36),
    Model("elarans", "elarans_archmage_ysolde", "YsoldeTarn/ysolde_tarn", body_reach=0.36),
    Model("elarans", "elarans_captains_quarters", "CaptainsQuarters/captains_quarters", 3.8),
    Model("elarans", "elarans_mana_spire", "ManaSpire/mana_spire", longest_side=3.8),
)


# Bulwark's Lockdown wall, which no .blend holds: boxes in the materials of clankers_bulwark, each
# as (material, middle, size), in metres. Its front is at -Y. All of it together is as wide and deep
# as the wall in the match: 3 by 0.75.
WALL_TARGET = "Bulwark/lockdown_wall"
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


def export_all() -> None:
    """Runs inside Blender."""
    for model in MODELS:
        _export(model)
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

    target = HEROES / f"{name}.glb"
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

    bpy.ops.wm.open_mainfile(filepath=str(CONCEPT_ART / f"{model.blend}.blend"))
    source = bpy.data.objects[model.source]
    _strip_colour_nodes(source.data.materials)
    names = [material.name for material in source.data.materials]
    side_index = names.index(SIDE_COLOR)

    whole = bmesh.new()
    whole.from_mesh(source.data)
    whole.transform(source.matrix_world.to_3x3().to_4x4())
    apart = _faces_apart(whole, model)
    xs, ys = ([v.co[axis] for v in whole.verts] for axis in (0, 1))
    scale = 1.0
    if model.longest_side is not None:
        scale = model.longest_side / max(max(xs) - min(xs), max(ys) - min(ys))
    elif model.body_reach is not None:
        body = [v for face in whole.faces if face.index not in apart for v in face.verts]
        scale = min(1.0, HERO_RADIUS / max(v.co.xy.length for v in body))

    # A building is centred on its footprint; a Unit keeps its origin, which it stands and turns on.
    centred = model.longest_side is not None and model.head_above is None
    offset = (-(max(xs) + min(xs)) / 2, -(max(ys) + min(ys)) / 2, 0.0) if centred else (0, 0, 0)

    for obj in list(bpy.data.objects):
        if obj is not source:
            bpy.data.objects.remove(obj)

    apart_name = "Head" if model.head_above is not None else "Gear"
    for name, is_apart, is_side in (
        ("Body", False, False),
        ("SideColor", False, True),
        (apart_name, True, False),
        (f"{apart_name}SideColor", True, True),
    ):
        part = whole.copy()
        part.faces.ensure_lookup_table()
        dropped = [
            face
            for face in part.faces
            if (face.index in apart) != is_apart or (face.material_index == side_index) != is_side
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

    whole.free()
    bpy.data.objects.remove(source)
    _write_glb(model.target)


def _faces_apart(mesh, model: Model) -> set[int]:
    """The faces of the loose parts outside the body: a Turret's head, a Hero's arms and gear."""
    mesh.faces.ensure_lookup_table()
    mesh.faces.index_update()
    apart: set[int] = set()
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
        verts = [vert.co for face in part for vert in face.verts]
        is_head = model.head_above is not None and min(v.z for v in verts) > model.head_above
        is_gear = (
            model.body_reach is not None and max(v.xy.length for v in verts) > model.body_reach
        )
        if is_head or is_gear:
            apart.update(face.index for face in part)
    return apart


def main() -> None:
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
    raise SystemExit(subprocess.run(command, cwd=ROOT, env=outside).returncode)


if __name__ == "__main__":
    if "bpy" in sys.modules:
        export_all()
    else:
        main()
