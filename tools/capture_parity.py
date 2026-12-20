"""Capture the parity screenshot set into build/parity/ (gitignored).

Usage: uv run tools/capture_parity.py [--out-dir=DIR] [--shots=a,b]

Shots are captured at 1280x720 with UI scale 100% and default quality. The Godot
window opens off-screen; leave the mouse alone while it runs.
"""

from __future__ import annotations

import subprocess
import sys
from pathlib import Path

from godot_env import GAME_PROJECT, SOLUTION, find_godot
from setup_worktree import ensure_imported

ROOT = Path(__file__).resolve().parent.parent


def godot_args(argv: list[str]) -> list[str]:
    """Pass the arguments on, with --out-dir defaulting to build/parity at the repo root.

    Godot resolves a relative --out-dir against res://, which is the Godot project folder,
    so relative paths are made absolute against the current directory here.
    """
    out_dir = ROOT / "build" / "parity"
    passed: list[str] = []
    for arg in argv:
        if arg.startswith("--out-dir="):
            out_dir = Path(arg.removeprefix("--out-dir=")).resolve()
        else:
            passed.append(arg)
    return [f"--out-dir={out_dir}", *passed]


def main() -> None:
    godot_bin = find_godot()
    if not ensure_imported(ROOT):
        raise SystemExit("The Godot import failed; see the output above.")
    subprocess.run(
        ["dotnet", "build", str(ROOT / SOLUTION), "--verbosity", "quiet"],
        check=True,
    )
    result = subprocess.run(
        [
            str(godot_bin),
            "--path",
            str(ROOT / GAME_PROJECT),
            "--windowed",
            "--resolution",
            "1280x720",
            "--position",
            "-2000,-2000",
            "--audio-driver",
            "Dummy",
            "res://Tools/capture_screenshots.tscn",
            "--",
            "--set=parity",
            *godot_args(sys.argv[1:]),
        ],
        check=False,
    )
    sys.exit(result.returncode)


if __name__ == "__main__":
    main()
