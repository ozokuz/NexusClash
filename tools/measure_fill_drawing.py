"""Measure what the game needs to draw a match among many Deposits, with and without a dense fill.

Usage: uv run tools/measure_fill_drawing.py [--world=forest_world|mineral_planet|long_frost|
                                                     breaker_fields]
                                            [--map=standard|largest] [--fill=none|dense]
                                            [--quality=low|medium|high]
                                            [--size=1920x1080] [--no-build] [--quick]

Without a choice it measures every world, Map and fill one after the other, about 45 s each: the
world with its dense fill, and on open ground. Bots play and an army of each Side
marches; the frame is measured from three heights, without vsync. The game is built optimised, as
an export is.

--quick measures only the dense fill of one world (the Forest World unless --world says) on both
Maps, for less time each, builds nothing and gives up after 90 s, whatever happens.

The game keeps its settings, data and caches in the folder XDG_DATA_HOME names, unless that is the
user's own, and else in build/measure/. It never touches the user's.
"""

from __future__ import annotations

import argparse
import os
import subprocess
import time
from itertools import product
from pathlib import Path

from godot_env import GAME_PROJECT, find_godot
from setup_worktree import ROOT, ensure_imported

WORLDS = ("forest_world", "mineral_planet", "long_frost", "breaker_fields")
MAPS = ("standard", "largest")
FILLS = ("none", "dense")
QUICK_LIMIT = 90.0
NVIDIA_VERSION = Path("/proc/driver/nvidia/version")


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Measure drawing a match among many Deposits.")
    parser.add_argument("--world", choices=WORLDS)
    parser.add_argument("--map", choices=MAPS)
    parser.add_argument("--fill", choices=FILLS)
    parser.add_argument("--quality", choices=("low", "medium", "high"), default="medium")
    parser.add_argument("--size", metavar="WxH", default="1920x1080")
    parser.add_argument("--no-build", action="store_true", help="measure what was built last")
    parser.add_argument("--quick", action="store_true", help="the two dense scenes, in a minute")
    return parser.parse_args()


def own_folders() -> dict[str, str]:
    """Return the folders the game may write to, none of which is the user's own."""
    given = os.environ.get("XDG_DATA_HOME")
    is_own = given and Path(given).resolve() != (Path.home() / ".local/share").resolve()
    data = Path(given) if given and is_own else ROOT / "build" / "measure"
    folders = {
        "XDG_DATA_HOME": data,
        "XDG_CONFIG_HOME": data / "config",
        "XDG_CACHE_HOME": data / "cache",
    }
    for folder in folders.values():
        folder.mkdir(parents=True, exist_ok=True)
    return {name: str(folder) for name, folder in folders.items()}


def main() -> None:
    args = parse_args()
    godot_bin = find_godot()
    project = ROOT / GAME_PROJECT
    if args.quick:
        if not (project / ".godot/mono/temp/bin/Debug/NexusClash.Game.dll").exists():
            raise SystemExit("Nothing is built here: run `uv run tools/setup_worktree.py` first.")
    elif not ensure_imported(ROOT):
        raise SystemExit("The Godot import failed; see the output above.")
    if not (args.no_build or args.quick):
        build = ["dotnet", "build", str(project / "NexusClash.Game.csproj"), "-v", "q"]
        subprocess.run([*build, "-p:Optimize=true"], check=True)
    folders = own_folders()
    print(f"Settings, data and caches go to {folders['XDG_DATA_HOME']}")
    if NVIDIA_VERSION.exists():
        print(f"NVIDIA driver: {NVIDIA_VERSION.read_text().splitlines()[0]}", flush=True)
    chosen = product(
        [args.world] if args.world else WORLDS[:1] if args.quick else WORLDS,
        [args.map] if args.map else MAPS,
        [args.fill] if args.fill else FILLS[1:] if args.quick else FILLS,
    )
    deadline = time.monotonic() + QUICK_LIMIT if args.quick else None
    for world, size_of_map, fill in chosen:
        try:
            subprocess.run(
                [
                    str(godot_bin),
                    "--path",
                    str(project),
                    "--windowed",
                    "--resolution",
                    args.size,
                    "--disable-vsync",
                    "--audio-driver",
                    "Dummy",
                    "res://Tools/fill_drawing.tscn",
                    "--",
                    f"--world={world}",
                    f"--map={size_of_map}",
                    f"--fill={fill}",
                    f"--quality={args.quality}",
                    f"--size={args.size}",
                    f"--seconds={3 if args.quick else 8}",
                ],
                env={**os.environ, **folders},
                check=True,
                timeout=max(1.0, deadline - time.monotonic()) if deadline else None,
            )
        except subprocess.TimeoutExpired:
            raise SystemExit(f"Gave up: it took more than {QUICK_LIMIT:.0f} s in all.") from None
        except subprocess.CalledProcessError as error:
            raise SystemExit(f"The game ended with exit code {error.returncode}.") from None


if __name__ == "__main__":
    main()
