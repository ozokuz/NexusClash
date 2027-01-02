"""Measure what the game needs to draw a large Long match (docs/research/large-long-match-cost.md).

Usage: agent-display exec uv run tools/measure_long_match_drawing.py [--scenario=long_4_mineral]
                                    [--quality=low|medium|high] [--size=1920x1080]

The profiler records the `long_4` scenario, or that of another world, as a Replay, and the game
plays it in a 1280x720 window paused, at normal speed and at 4x, without vsync. The game is built
optimised, as an export is.
"""

from __future__ import annotations

import argparse
import subprocess
import sys

from godot_env import GAME_PROJECT, find_godot
from profile_sim import PROFILER_PROJECT, ROOT, build_profiler
from setup_worktree import ensure_imported

REPLAY_TICKS = 3300

# One for each world, named as in the profiler (BuiltInScenarios.Long.cs).
SCENARIOS = (
    "long_4",
    "long_4_mineral",
    "long_4_frost",
    "long_4_breaker",
    "long_4_dunes",
    "long_4_moor",
    "long_4_hollow",
    "long_4_sky",
    "long_4_cinder",
    "long_4_wanderer",
)
GAME = ROOT / GAME_PROJECT / "NexusClash.Game.csproj"


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Measure drawing a large Long match.")
    parser.add_argument("--scenario", choices=SCENARIOS, default="long_4")
    parser.add_argument("--quality", choices=("low", "medium", "high"), default="medium")
    parser.add_argument("--size", metavar="WxH", default="1280x720")
    return parser.parse_args()


def main() -> None:
    args = parse_args()
    godot_bin = find_godot()
    if not ensure_imported(ROOT):
        raise SystemExit("The Godot import failed; see the output above.")
    if build_profiler("Release") != 0:
        raise SystemExit("The profiler doesn't build.")
    replay = ROOT / "build" / "long_match.replay"
    replay.parent.mkdir(exist_ok=True)
    profiler = ["dotnet", "run", "--no-build", "-c", "Release", "--project", PROFILER_PROJECT, "--"]
    subprocess.run(
        [*profiler, "replay", str(replay), str(REPLAY_TICKS), args.scenario], cwd=ROOT, check=True
    )
    subprocess.run(["dotnet", "build", str(GAME), "-v", "q", "-p:Optimize=true"], check=True)
    result = subprocess.run(
        [
            str(godot_bin),
            "--path",
            str(ROOT / GAME_PROJECT),
            "--windowed",
            "--resolution",
            args.size,
            "--disable-vsync",
            "--audio-driver",
            "Dummy",
            "res://Tools/long_match_drawing.tscn",
            "--",
            f"--replay={replay}",
            f"--quality={args.quality}",
            f"--size={args.size}",
        ],
        check=False,
    )
    sys.exit(result.returncode)


if __name__ == "__main__":
    main()
