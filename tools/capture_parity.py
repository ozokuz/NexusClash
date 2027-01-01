"""Capture the parity screenshot set into build/parity/ (gitignored).

Usage: uv run tools/capture_parity.py [--out-dir=DIR] [--shots=a,b] [--quality=low|medium|high]
                                    [--size=1920x1080] [--ui-scale=1.5] [--look=slate]
                                    [--measure=FRAMES] [--measure-looks=brass,glass]

Shots are captured at 1280x720, or --size, with UI scale 100%, or --ui-scale, and, without
--quality, default quality. The Godot window opens off-screen; leave the mouse alone while it runs.
"""

from __future__ import annotations

import argparse
import subprocess
import sys
from pathlib import Path

from godot_env import GAME_PROJECT, SOLUTION, find_godot
from setup_worktree import ensure_imported

ROOT = Path(__file__).resolve().parent.parent


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Capture the 1280x720 visual parity screenshot set. Opens a Godot window.",
        allow_abbrev=False,
    )
    parser.add_argument(
        "--out-dir",
        type=Path,
        default=ROOT / "build" / "parity",
        metavar="DIR",
        help="where the screenshots go (default: build/parity at the repo root)",
    )
    parser.add_argument(
        "--shots", default="", metavar="A,B", help="capture only these shots (default: all)"
    )
    parser.add_argument(
        "--quality",
        choices=("low", "medium", "high"),
        help="the graphics quality (default: the game's own default)",
    )
    parser.add_argument("--size", metavar="WxH", help="how large the shots are (default: 1280x720)")
    parser.add_argument(
        "--ui-scale",
        type=float,
        metavar="SCALE",
        help="how large the UI is: 1.5 is what the game shows in a window of 1920x1080",
    )
    parser.add_argument("--look", help="the look of the UI, such as slate (default: brass)")
    parser.add_argument(
        "--measure",
        type=int,
        metavar="FRAMES",
        help="also draw each shot this often without vsync and print what a frame costs",
    )
    parser.add_argument(
        "--measure-looks",
        metavar="A,B",
        help="with --measure: compare these looks with the first, by turns in one run",
    )
    return parser.parse_args(argv)


def godot_args(args: argparse.Namespace) -> list[str]:
    """The arguments for the capture scene.

    Godot resolves a relative --out-dir against res://, which is the Godot project folder,
    so relative paths are made absolute against the current directory here.
    """
    passed = [f"--out-dir={args.out_dir.resolve()}"]
    if args.shots:
        passed.append(f"--shots={args.shots}")
    if args.quality:
        passed.append(f"--quality={args.quality}")
    if args.size:
        passed.append(f"--size={args.size}")
    if args.ui_scale:
        passed.append(f"--ui-scale={args.ui_scale}")
    if args.look:
        passed.append(f"--look={args.look}")
    if args.measure:
        passed.append(f"--measure={args.measure}")
    if args.measure_looks:
        passed.append(f"--measure-looks={args.measure_looks}")
    return passed


def main() -> None:
    args = parse_args()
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
            args.size or "1280x720",
            *(["--disable-vsync"] if args.measure else []),
            "--position",
            "-2000,-2000",
            "--audio-driver",
            "Dummy",
            "res://Tools/capture_screenshots.tscn",
            "--",
            "--set=parity",
            *godot_args(args),
        ],
        check=False,
    )
    sys.exit(result.returncode)


if __name__ == "__main__":
    main()
