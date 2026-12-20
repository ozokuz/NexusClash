"""Run the xUnit simulation suite and the gdUnit4 Godot suite; print godot.log on a Godot failure.

Usage:
  uv run tools/run_tests.py
  uv run tools/run_tests.py --suite simulation
  uv run tools/run_tests.py --filter "FullyQualifiedName~HudSceneTests"
  uv run tools/run_tests.py --suite simulation --filter "Category=Soak"
  uv run tools/run_tests.py --soak
  uv run tools/run_tests.py --log-lines 120 -- --verbosity normal

The simulation suite needs no GODOT_BIN. A --filter applies to both suites; a suite it matches
nothing in still passes, so filtering by one suite's test name works without --suite.

The simulation suite leaves out its Soak tests ([Trait("Category", "Soak")]), the multi-minute Bot
marathons, unless --soak is given or the --filter picks by Category: --filter "Category=Soak" runs
only them.

Without --filter the gdUnit4 suite runs as parallel shards: one build, then one `dotnet test
--no-build` (and so one Godot process) per shard, each with its own Godot user-data folder under
TestResults/gdunit-shards/. With --filter, or on macOS, it runs as a single process.
"""

from __future__ import annotations

import argparse
import os
import shutil
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor, as_completed
from dataclasses import dataclass
from pathlib import Path

from godot_env import (
    GAME_TESTS_APP_NAME,
    GODOT_TESTS,
    SIMULATION_TESTS,
    ensure_venv_gdignore,
    find_godot,
    find_godot_log,
    godot_data_env,
    tail_godot_log,
)
from setup_worktree import ensure_imported

ROOT = Path(__file__).resolve().parent.parent
SUITES = ("all", "simulation", "godot")
SHARDS_DIR = ROOT / "TestResults" / "gdunit-shards"

_NS = "FullyQualifiedName~NexusClash.Tests."
SOAK_EXCLUSION = "Category!=Soak"


@dataclass(frozen=True)
class Shard:
    name: str
    namespaces: tuple[str, ...]
    """Namespaces under NexusClash.Tests; an empty tuple takes every test no other shard takes."""


SHARDS = (
    Shard("match", ("Match.",)),
    Shard("lan", ("Systems.Lan.",)),
    Shard("replays", ("Systems.Replays.",)),
    # Ui.Screens (MatchSetupPanel's DefaultPort 7777) stays in its own shard.
    Shard("ui-other", ("Ui.",)),
    Shard("ui-screens", ("Ui.Screens.",)),
    Shard("rest", ()),
)
SHARD_PORT_BASE = 19100
SHARD_PORT_STRIDE = 500


def shard_filter(shard: Shard) -> str:
    """The shard's namespaces, less any taken by a later shard; the last shard takes the rest."""
    later = SHARDS[SHARDS.index(shard) + 1 :]
    taken = [ns for other in later for ns in other.namespaces]
    if not shard.namespaces:
        taken = [ns for other in SHARDS for ns in other.namespaces]
        return "&".join(_NS.replace("~", "!~") + ns for ns in taken)
    own = "|".join(_NS + ns for ns in shard.namespaces)
    excluded = [ns for ns in taken if any(ns.startswith(mine) for mine in shard.namespaces)]
    if not excluded:
        return own
    return f"({own})&" + "&".join(_NS.replace("~", "!~") + ns for ns in excluded)


def run(cmd: list[str]) -> int:
    print(f"Running {' '.join(cmd)}", flush=True)
    return subprocess.run(cmd, cwd=ROOT, check=False).returncode


def simulation_filter(test_filter: str, soak: bool) -> str:
    """The filter less the Soak tests, unless soak is set or the filter picks by Category itself."""
    if soak or "Category" in test_filter:
        return test_filter
    if test_filter:
        return f"({test_filter})&{SOAK_EXCLUSION}"
    return SOAK_EXCLUSION


def run_simulation_suite(test_filter: str, extra: list[str]) -> int:
    # Release: the Map generator's sweeps run about three times faster optimized than in Debug.
    cmd = ["dotnet", "test", SIMULATION_TESTS, "--configuration", "Release"]
    if test_filter:
        cmd.extend(["--filter", test_filter])
    return run(cmd + extra)


def godot_test_command(
    test_filter: str, extra: list[str], *, results_dir: Path | None = None
) -> list[str]:
    cmd = ["dotnet", "test", GODOT_TESTS, "--settings", ".runsettings"]
    if results_dir is not None:
        cmd.extend(["--no-build", "--results-directory", str(results_dir)])
    if test_filter:
        cmd.extend(["--filter", test_filter])
    return cmd + extra


def print_godot_log(log_lines: int, data_home: Path | None = None, label: str = "") -> None:
    tail = tail_godot_log(log_lines, GAME_TESTS_APP_NAME, data_home)
    if tail:
        log_path = find_godot_log(GAME_TESTS_APP_NAME, data_home)
        heading = f"Last {log_lines} lines of {log_path}" + (f" ({label})" if label else "")
        print(f"\n--- {heading} ---\n{tail}", file=sys.stderr, flush=True)


def run_godot_suite(test_filter: str, extra: list[str], log_lines: int) -> int:
    find_godot()
    if not ensure_imported(ROOT):
        return 1
    if not test_filter and godot_data_env(SHARDS_DIR) is not None:
        return run_godot_shards(extra, log_lines)
    cmd = godot_test_command(test_filter, extra)
    if test_filter:
        # A filter aimed at the simulation suite must not fail this one for finding nothing.
        cmd.extend([] if "--" in extra else ["--"])
        cmd.append("RunConfiguration.TreatNoTestsAsError=false")
    returncode = run(cmd)
    if returncode != 0:
        print_godot_log(log_lines)
    return returncode


def run_godot_shards(extra: list[str], log_lines: int) -> int:
    returncode = run(["dotnet", "build", GODOT_TESTS])
    if returncode != 0:
        return returncode

    shutil.rmtree(SHARDS_DIR, ignore_errors=True)
    started = time.monotonic()
    running: list[tuple[Shard, Path, Path, subprocess.Popen[bytes]]] = []
    for index, shard in enumerate(SHARDS):
        shard_dir = SHARDS_DIR / shard.name
        data_home = shard_dir / "userdata"
        data_home.mkdir(parents=True)
        port_base = str(SHARD_PORT_BASE + index * SHARD_PORT_STRIDE)
        env = (
            os.environ
            | (godot_data_env(data_home) or {})
            | {"NEXUSCLASH_TEST_PORT_BASE": port_base}
        )
        output_path = shard_dir / "output.log"
        cmd = godot_test_command(shard_filter(shard), extra, results_dir=shard_dir / "results")
        print(f"Starting shard {shard.name}: {' '.join(cmd)}", flush=True)
        with output_path.open("wb") as output:
            process = subprocess.Popen(
                cmd, cwd=ROOT, env=env, stdout=output, stderr=subprocess.STDOUT
            )
        running.append((shard, data_home, output_path, process))

    failed: list[str] = []
    with ThreadPoolExecutor(max_workers=len(running)) as pool:
        futures = {
            pool.submit(process.wait): (shard, data_home, output_path)
            for shard, data_home, output_path, process in running
        }
        for future in as_completed(futures):
            shard, data_home, output_path = futures[future]
            code = future.result()
            elapsed = time.monotonic() - started
            status = "passed" if code == 0 else f"FAILED (exit {code})"
            print(f"\n=== Shard {shard.name} {status} after {elapsed:.0f} s ===", flush=True)
            print(output_path.read_text(encoding="utf-8", errors="replace"), flush=True)
            if code != 0:
                failed.append(shard.name)
                print_godot_log(log_lines, data_home, f"shard {shard.name}")

    total = time.monotonic() - started
    if failed:
        print(f"gdUnit4 shards failed: {', '.join(failed)} ({total:.0f} s)", file=sys.stderr)
        return 1
    print(f"All {len(SHARDS)} gdUnit4 shards passed in {total:.0f} s.", flush=True)
    return 0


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
        "--soak",
        action="store_true",
        help="Also run the simulation suite's Soak tests (Category=Soak), left out by default.",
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
        results.append(run_simulation_suite(simulation_filter(args.test_filter, args.soak), extra))
    if args.suite in ("all", "godot"):
        results.append(run_godot_suite(args.test_filter, extra, args.log_lines))
    return next((code for code in results if code != 0), 0)


if __name__ == "__main__":
    sys.exit(main())
