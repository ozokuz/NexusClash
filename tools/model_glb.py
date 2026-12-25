"""Reads what the export checks need from a .glb file: each part's size and materials."""

from __future__ import annotations

import json
import struct
from dataclasses import dataclass
from pathlib import Path

Corner = tuple[float, ...]


@dataclass(frozen=True)
class Part:
    """One mesh. Its corners are in the .glb's axes, where y is up and the front is +z."""

    low: Corner
    high: Corner
    triangles: int
    materials: frozenset[str]


def read_parts(path: Path) -> dict[str, Part]:
    """The parts of the model in `path`, by name. The export leaves no part moved or turned."""
    data = path.read_bytes()
    length = struct.unpack_from("<I", data, 12)[0]
    gltf = json.loads(data[20 : 20 + length])
    parts = {}
    for node in gltf["nodes"]:
        primitives = gltf["meshes"][node["mesh"]]["primitives"]
        corners = [gltf["accessors"][p["attributes"]["POSITION"]] for p in primitives]
        parts[node["name"]] = Part(
            tuple(min(c["min"][axis] for c in corners) for axis in range(3)),
            tuple(max(c["max"][axis] for c in corners) for axis in range(3)),
            sum(gltf["accessors"][p["indices"]]["count"] for p in primitives) // 3,
            frozenset(gltf["materials"][p["material"]]["name"] for p in primitives),
        )
    return parts
