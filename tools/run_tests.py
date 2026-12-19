"""Run GdUnit4 tests with optional --filter and automatic godot.log tail on failure.

Usage:
  uv run tools/run_tests.py
  uv run tools/run_tests.py --filter "FullyQualifiedName~HudSceneTests"
  uv run tools/run_tests.py --log-lines 120 -- --verbosity normal
"""

from __future__ import annotations

import argparse
import subprocess
import sys
from pathlib import Path

from godot_env import (
    GAME_TESTS_APP_NAME,
    SOLUTION,
    ensure_venv_gdignore,
    find_godot,
    find_godot_log,
    tail_godot_log,
)

ROOT = Path(__file__).resolve().parent.parent


def main() -> int:
    parser = argparse.ArgumentParser(
        description="Run NexusClash GdUnit4 tests and print godot.log on failure."
    )
    parser.add_argument(
        "--filter",
        dest="test_filter",
        default="",
        help="Optional dotnet test --filter expression (e.g. FullyQualifiedName~HudSceneTests).",
    )
    parser.add_argument(
        "--log-lines",
        type=int,
        default=80,
        help="Lines of godot.log to print when dotnet test fails (default: 80).",
    )
    args, extra = parser.parse_known_args()
    if extra and extra[0] == "--":
        extra = extra[1:]

    ensure_venv_gdignore(ROOT)
    find_godot()

    cmd = ["dotnet", "test", SOLUTION, "--settings", ".runsettings"]
    if args.test_filter:
        cmd.extend(["--filter", args.test_filter])
    cmd.extend(extra)

    print(f"Running {' '.join(cmd)}", flush=True)
    result = subprocess.run(cmd, cwd=ROOT, check=False)
    if result.returncode != 0:
        tail = tail_godot_log(args.log_lines, GAME_TESTS_APP_NAME)
        if tail:
            log_path = find_godot_log(GAME_TESTS_APP_NAME)
            print(
                f"\n--- Last {args.log_lines} lines of {log_path} ---\n{tail}",
                file=sys.stderr,
            )
    return result.returncode


if __name__ == "__main__":
    sys.exit(main())
