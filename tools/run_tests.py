"""Run the xUnit simulation suite and the gdUnit4 Godot suite; print godot.log on a Godot failure.

Usage:
  uv run tools/run_tests.py
  uv run tools/run_tests.py --suite simulation
  uv run tools/run_tests.py --filter "FullyQualifiedName~HudSceneTests"
  uv run tools/run_tests.py --log-lines 120 -- --verbosity normal

The simulation suite needs no GODOT_BIN. A --filter applies to both suites; a suite it matches
nothing in still passes, so filtering by one suite's test name works without --suite.
"""

from __future__ import annotations

import argparse
import subprocess
import sys
from pathlib import Path

from godot_env import (
    GAME_TESTS_APP_NAME,
    GODOT_TESTS,
    SIMULATION_TESTS,
    ensure_venv_gdignore,
    find_godot,
    find_godot_log,
    tail_godot_log,
)

ROOT = Path(__file__).resolve().parent.parent
SUITES = ("all", "simulation", "godot")


def run(cmd: list[str]) -> int:
    print(f"Running {' '.join(cmd)}", flush=True)
    return subprocess.run(cmd, cwd=ROOT, check=False).returncode


def run_simulation_suite(test_filter: str, extra: list[str]) -> int:
    # Release: the Map generator's sweeps run about three times faster optimized than in Debug.
    cmd = ["dotnet", "test", SIMULATION_TESTS, "--configuration", "Release"]
    if test_filter:
        cmd.extend(["--filter", test_filter])
    return run(cmd + extra)


def run_godot_suite(test_filter: str, extra: list[str], log_lines: int) -> int:
    find_godot()
    cmd = ["dotnet", "test", GODOT_TESTS, "--settings", ".runsettings"]
    if test_filter:
        # A filter aimed at the simulation suite must not fail this one for finding nothing.
        cmd.extend(["--filter", test_filter])
    cmd.extend(extra)
    if test_filter:
        cmd.extend([] if "--" in extra else ["--"])
        cmd.append("RunConfiguration.TreatNoTestsAsError=false")
    returncode = run(cmd)
    if returncode != 0:
        tail = tail_godot_log(log_lines, GAME_TESTS_APP_NAME)
        if tail:
            log_path = find_godot_log(GAME_TESTS_APP_NAME)
            print(
                f"\n--- Last {log_lines} lines of {log_path} ---\n{tail}",
                file=sys.stderr,
            )
    return returncode


def main() -> int:
    parser = argparse.ArgumentParser(
        description="Run NexusClash's xUnit and GdUnit4 tests; print godot.log on a Godot failure."
    )
    parser.add_argument(
        "--suite",
        choices=SUITES,
        default="all",
        help="Which suite to run: all (default), simulation (xUnit, no Godot) or godot (gdUnit4).",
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
        help="Lines of godot.log to print when the gdUnit4 suite fails (default: 80).",
    )
    args, extra = parser.parse_known_args()
    if extra and extra[0] == "--":
        extra = extra[1:]

    ensure_venv_gdignore(ROOT)

    results: list[int] = []
    if args.suite in ("all", "simulation"):
        results.append(run_simulation_suite(args.test_filter, extra))
    if args.suite in ("all", "godot"):
        results.append(run_godot_suite(args.test_filter, extra, args.log_lines))
    return next((code for code in results if code != 0), 0)


if __name__ == "__main__":
    sys.exit(main())
