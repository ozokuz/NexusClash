"""Runs all NexusClash asset generators.

Python generators run directly in the current uv environment. Godot-backed
generators (build previews, Field Guide captures) locate the engine executable
via the GODOT_BIN environment variable.
"""

from __future__ import annotations

import subprocess
import sys
from pathlib import Path

from godot_env import GAME_PROJECT, SOLUTION, ensure_venv_gdignore, find_godot
from setup_worktree import ensure_imported

ROOT = Path(__file__).resolve().parent.parent


def run_step(label: str, cmd: list[str]) -> None:
    print(f"==> {label}")
    subprocess.run(cmd, cwd=ROOT, check=True)


def main() -> None:
    ensure_venv_gdignore(ROOT)
    godot_bin = find_godot()
    if not ensure_imported(ROOT):
        raise SystemExit("The Godot import failed; see the output above.")
    print(f"[NexusClash] Using Godot: {godot_bin}")

    run_step("UI icons", [sys.executable, str(ROOT / "tools" / "build_ui_icons.py")])
    run_step("Sounds", [sys.executable, str(ROOT / "tools" / "build_sounds.py")])

    # Build C# assembly so Godot can instantiate BuildPreviewBridge.
    run_step(
        "Build C# assembly",
        ["dotnet", "build", str(ROOT / SOLUTION), "--verbosity", "quiet"],
    )

    # Render one build preview per buildable building on Godot's GPU viewport (not --headless).
    run_step(
        "Build previews",
        [
            str(godot_bin),
            "--path",
            str(ROOT / GAME_PROJECT),
            "--windowed",
            "--resolution",
            "320x240",
            "--position",
            "-2000,-2000",
            "res://Tools/render_build_previews.tscn",
        ],
    )

    # Capture the Field Guide screenshots at 1280x720 (plus optional --ref-dir=... args).
    capture_cmd = [
        str(godot_bin),
        "--path",
        str(ROOT / GAME_PROJECT),
        "--windowed",
        "--resolution",
        "1280x720",
        "--position",
        "-2000,-2000",
        "res://Tools/capture_screenshots.tscn",
    ]
    if len(sys.argv) > 1:
        capture_cmd.append("--")
        capture_cmd.extend(sys.argv[1:])

    run_step("Field Guide screenshots", capture_cmd)


if __name__ == "__main__":
    main()
