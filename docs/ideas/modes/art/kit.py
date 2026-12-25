"""Shared Blender kit for the mode ideas. It reuses the parts and the worn look of ../../concept-art/generator.

A section's models.py looks like this:

    import sys; from pathlib import Path
    sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
    from kit import *

    @model(2.4)                 # one object, final height in metres, square picture
    def sawmill(): box("wood", (0, 0, 0.5), (2, 2, 1))

    @scene                      # a diorama, true size, wide picture
    def forest_storm(): ...

    run(__file__)

Run it through render.sh, which limits how many Blenders run at once:

    docs/ideas/modes/art/render.sh docs/ideas/modes/art/<section>/models.py [name ...]

Each name gets <section>/<name>.webp (cropped, transparent) and <section>/blend/<name>.blend.
Parts: box cone ball ring limb path shard eyes human, and the creature bodies of the generator.
Materials: the keys of COLORS, GLOW and GHOST. Add one with colour("moss2", "55603a").
Models face -Y. The camera looks from the front left and above: (-0.5, -1, 0.42).
"""

import subprocess
import sys
from pathlib import Path

_src = Path(__file__).resolve().parents[2] / "concept-art/generator/build_models.py"
_code = _src.read_text().split("\nwanted = ")[0]
exec(compile(_code, str(_src), "exec"), globals())  # defines the parts, materials, build() and stage()
MODELS.clear()
SCENES = set()


def colour(name, code):
    COLORS[name] = code


def scene(fn):
    """Registers a diorama. It keeps its own size and gets a 3:2 picture."""
    MODELS[fn.__name__] = (fn, None)
    SCENES.add(fn.__name__)
    return fn


def _gpu(sc):
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        prefs.compute_device_type = "OPTIX"
        prefs.get_devices()
        for d in prefs.devices:
            d.use = d.type == "OPTIX"
        if any(d.use for d in prefs.devices):
            sc.cycles.device = "GPU"
    except Exception as e:
        print("CPU render:", e)


def _fit(cam, pts, aspect):
    mid = Vector([(min(p[i] for p in pts) + max(p[i] for p in pts)) / 2 for i in range(3)])
    cam.location = mid + Vector((-0.5, -1, 0.42 if aspect == 1 else 0.62)).normalized() * 200
    cam.data.clip_end = 1000
    look_at(cam, mid)
    bpy.context.view_layer.update()
    inv = cam.matrix_world.inverted()
    q = [inv @ p for p in pts]
    xs, ys = [p.x for p in q], [p.y for p in q]
    cam.location += cam.matrix_world.to_3x3() @ Vector(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, 0))
    cam.data.ortho_scale = max(max(xs) - min(xs), (max(ys) - min(ys)) * aspect) * 1.04


def run(file):
    here = Path(file).resolve().parent
    asked = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    unknown = set(asked) - set(MODELS)
    if unknown:
        raise SystemExit(f"Unknown models: {sorted(unknown)}")
    (here / "blend").mkdir(exist_ok=True)
    for name in asked or list(MODELS):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        _mats.clear()
        cam = stage()
        sc = bpy.context.scene
        _gpu(sc)
        aspect = 1.5 if name in SCENES else 1
        sc.render.resolution_x, sc.render.resolution_y = (1440, 960) if name in SCENES else (560, 560)
        sc.cycles.samples = 48
        o = build(name)
        _fit(cam, [v.co.copy() for v in o.data.vertices], aspect)
        png = here / f"{name}.png"
        sc.render.filepath = str(png)
        bpy.ops.render.render(write_still=True)
        subprocess.run(["magick", png, "-trim", "+repage", "-quality", "86", here / f"{name}.webp"], check=True)
        png.unlink()
        sc.render.filepath = "//"
        bpy.ops.wm.save_as_mainfile(filepath=str(here / "blend" / f"{name}.blend"), compress=True)
        (here / "blend" / f"{name}.blend1").unlink(missing_ok=True)
        print("DONE", name)
