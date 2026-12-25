"""Measure what the game needs to draw a large Long match (docs/research/large-long-match-cost.md).

Usage: agent-display exec uv run tools/measure_long_match_drawing.py

The profiler records the `long_4` scenario as a Replay, and the game plays it in a 1280x720 window
paused, at normal speed and at 4x, without vsync. The game is built optimised, as an export is.
"""

from __future__ import annotations

import subprocess
import sys

from godot_env import GAME_PROJECT, find_godot
from profile_sim import PROFILER_PROJECT, ROOT, build_profiler
from setup_worktree import ensure_imported

REPLAY_TICKS = 3300
GAME = ROOT / GAME_PROJECT / "NexusClash.Game.csproj"


def main() -> None:
    godot_bin = find_godot()
    if not ensure_imported(ROOT):
        raise SystemExit("The Godot import failed; see the output above.")
    if build_profiler("Release") != 0:
        raise SystemExit("The profiler doesn't build.")
    replay = ROOT / "build" / "long_match.replay"
    replay.parent.mkdir(exist_ok=True)
    profiler = ["dotnet", "run", "--no-build", "-c", "Release", "--project", PROFILER_PROJECT, "--"]
    subprocess.run([*profiler, "replay", str(replay), str(REPLAY_TICKS)], cwd=ROOT, check=True)
    subprocess.run(["dotnet", "build", str(GAME), "-v", "q", "-p:Optimize=true"], check=True)
    result = subprocess.run(
        [
            str(godot_bin),
            "--path",
            str(ROOT / GAME_PROJECT),
            "--windowed",
            "--resolution",
            "1280x720",
            "--disable-vsync",
            "--audio-driver",
            "Dummy",
            "res://Tools/long_match_drawing.tscn",
            "--",
            f"--replay={replay}",
        ],
        check=False,
    )
    sys.exit(result.returncode)


if __name__ == "__main__":
    main()
