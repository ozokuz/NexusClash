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
TestResults/gdunit-shards/. Four run at once, or one for every two CPUs if that is fewer, and
those with LAN tests after all others, as they wait for real seconds.
NEXUSCLASH_GODOT_SHARDS sets another number, as each takes about 1.1 GB of memory. With --filter, or
on macOS, it runs as a single process.
"""

from __future__ import annotations

import argparse
import contextlib
import os
import shutil
import signal
import subprocess
import sys
import time
from collections.abc import Mapping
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

# The Map generator's sweeps run about three times faster optimized than in Debug.
SIMULATION_CONFIGURATION = "Release"

# Hexadecimal bytes (128 MB). Every test thread stops for each garbage collection, and by default
# there are thousands; .NET reads this setting only from the environment.
SIMULATION_GEN0_SIZE = "0x8000000"


@dataclass(frozen=True)
class Shard:
    name: str
    namespaces: tuple[str, ...]
    """Namespaces under NexusClash.Tests; an empty tuple takes every test no other shard takes."""
    needs_quiet: bool = False
    """Runs after the others, and only beside shards like it: LAN tests wait for real seconds."""


# Balanced by time, about two minutes of tests each, and started in this order: keep the slowest
# first, so none is left to run alone at the end. A busy server takes twice as long: split one that
# grows well past the others.
SHARDS = (
    Shard("rest", ()),
    # A new namespace of the HUD falls into ui-other until it is named here.
    Shard("ui-other", ("Ui.",)),
    Shard("hud-selection", ("Ui.Hud.SelectionPanel.", "Ui.Hud.Research.", "Ui.Hud.Hints.")),
    Shard(
        "hud-events",
        tuple(
            f"Ui.Hud.{part}."
            for part in ("Auctions", "Deals", "MapEvents", "Market", "Schemes", "Shocks")
        ),
    ),
    Shard("player", ("Player.",)),
    Shard(
        "hud-parts",
        tuple(
            f"Ui.Hud.{part}."
            for part in (
                "BuildBar",
                "Glades",
                "IdleFinder",
                "Minimap",
                "Peoples",
                "Playback",
                "Reasons",
                "Rivals",
                "RuleStates",
                "Spectator",
                "TopStrip",
                "Weather",
            )
        ),
    ),
    Shard("replays", ("Systems.Replays.",)),
    # Ui.Screens (MatchSetupPanel's DefaultPort 7777) stays in its own shard.
    Shard("ui-screens", ("Ui.Screens.",)),
    Shard(
        "lan-a-to-h",
        tuple(f"Systems.Lan.Lan{initial}" for initial in "ABCDEFGH"),
        needs_quiet=True,
    ),
    Shard("lan", ("Systems.Lan.",), needs_quiet=True),
)
SHARD_PORT_BASE = 19100
SHARD_PORT_STRIDE = 500
# Shards running at once. Each takes about 1.1 GB: nine together ran a machine out of memory.
# NEXUSCLASH_GODOT_SHARDS sets another number.
SHARDS_AT_ONCE = 4
CPUS_PER_SHARD = 2
SHARDS_AT_ONCE_VARIABLE = "NEXUSCLASH_GODOT_SHARDS"
# A shard takes two to three minutes, and twice that on a busy server.
SHARD_LIMIT_SECONDS = 600
# When its Godot crashes, gdUnit4's test host reads the closed pipe in a loop forever. After a
# normal exit of Godot the test host needs a few seconds to write its results.
GODOT_GONE_SECONDS = 30.0
GODOT_POLL_SECONDS = 5.0
# In the command line of the Godot that runs the tests, and of no other Godot gdUnit4 starts.
GODOT_RUNNER = "GdUnit4TestRunnerScene"

# Hexadecimal bytes (128 MB), meant to make a crash in Godot rarer. GodotSharp 4.7.2 hands Godot
# the address of an object the garbage collector may be moving, and a collection in that moment
# corrupts memory (godotengine/godot#125385). A project that provokes this with ordinary
# collections crashed in 9 of 10 runs by default, in 8 of 10 with 64 MB and in 0 of 10 with 128
# MB. That real shards gain from it is not proven: they collect 7 to 9 times less, but crash too
# rarely to compare (1 of 101 runs by default). It is no cure, and a crash still fails its shard.
# It costs about 110 MB per shard at its peak. Remove it once Godot has fixed the bug.
# To change it for the Godot shards alone, set NEXUSCLASH_GODOT_GEN0_SIZE: another size in
# hexadecimal, or 0 for .NET's own default. DOTNET_GCgen0size sets it for both suites and wins
# over this.
GODOT_GEN0_SIZE = "0x8000000"
GODOT_GEN0_VARIABLE = "NEXUSCLASH_GODOT_GEN0_SIZE"


def shard_filter(shard: Shard) -> str:
    """The shard's namespaces, less any narrower one another shard names; without any, the rest."""
    taken = [ns for other in SHARDS if other != shard for ns in other.namespaces]
    if not shard.namespaces:
        return "&".join(_NS.replace("~", "!~") + ns for ns in taken)
    own = "|".join(_NS + ns for ns in shard.namespaces)
    excluded = [ns for ns in taken if any(ns.startswith(mine) for mine in shard.namespaces)]
    if not excluded:
        return own
    return f"({own})&" + "&".join(_NS.replace("~", "!~") + ns for ns in excluded)


def run(cmd: list[str], env: dict[str, str] | None = None) -> int:
    print(f"Running {' '.join(cmd)}", flush=True)
    return subprocess.run(cmd, cwd=ROOT, env=env, check=False).returncode


def build_commands(suite: str) -> list[list[str]]:
    """What builds the suite's test projects ("all" for both), for its --no-build runs."""
    simulation = ["dotnet", "build", SIMULATION_TESTS, "--configuration", SIMULATION_CONFIGURATION]
    godot = ["dotnet", "build", GODOT_TESTS]
    return {"all": [simulation, godot], "simulation": [simulation], "godot": [godot]}[suite]


def simulation_filter(test_filter: str, soak: bool) -> str:
    """The filter less the Soak tests, unless soak is set or the filter picks by Category itself."""
    if soak or "Category" in test_filter:
        return test_filter
    if test_filter:
        return f"({test_filter})&{SOAK_EXCLUSION}"
    return SOAK_EXCLUSION


def run_simulation_suite(test_filter: str, extra: list[str], no_build: bool = False) -> int:
    cmd = ["dotnet", "test", SIMULATION_TESTS, "--configuration", SIMULATION_CONFIGURATION]
    if no_build:
        cmd.append("--no-build")
    if test_filter:
        cmd.extend(["--filter", test_filter])
    return run(cmd + extra, {"DOTNET_GCgen0size": SIMULATION_GEN0_SIZE} | os.environ)


def godot_test_command(
    test_filter: str,
    extra: list[str],
    *,
    results_dir: Path | None = None,
    no_build: bool = False,
) -> list[str]:
    cmd = ["dotnet", "test", GODOT_TESTS, "--settings", ".runsettings"]
    if no_build:
        cmd.append("--no-build")
    if results_dir is not None:
        cmd.extend(["--results-directory", str(results_dir)])
    if test_filter:
        cmd.extend(["--filter", test_filter])
    return cmd + extra


def print_godot_log(log_lines: int, data_home: Path | None = None, label: str = "") -> None:
    tail = tail_godot_log(log_lines, GAME_TESTS_APP_NAME, data_home)
    if tail:
        log_path = find_godot_log(GAME_TESTS_APP_NAME, data_home)
        heading = f"Last {log_lines} lines of {log_path}" + (f" ({label})" if label else "")
        print(f"\n--- {heading} ---\n{tail}", file=sys.stderr, flush=True)


def run_godot_suite(
    test_filter: str, extra: list[str], log_lines: int, no_build: bool = False
) -> int:
    find_godot()
    if not ensure_imported(ROOT):
        return 1
    if not test_filter and godot_data_env(SHARDS_DIR) is not None:
        return run_godot_shards(extra, log_lines, no_build)
    cmd = godot_test_command(test_filter, extra, no_build=no_build)
    if test_filter:
        # A filter aimed at the simulation suite must not fail this one for finding nothing.
        cmd.extend([] if "--" in extra else ["--"])
        cmd.append("RunConfiguration.TreatNoTestsAsError=false")
    returncode = run(cmd)
    if returncode != 0:
        print_godot_log(log_lines)
    return returncode


def godot_gen0_env(environ: Mapping[str, str]) -> dict[str, str]:
    """The gen0 size of a Godot shard; empty leaves it to .NET. The environment goes on top."""
    size = environ.get(GODOT_GEN0_VARIABLE) or GODOT_GEN0_SIZE
    return {} if size == "0" else {"DOTNET_GCgen0size": size}


def descendants(pid: int) -> dict[int, str]:
    """The processes started by pid and by those it started, with their command lines (needs ps)."""
    listing = subprocess.run(
        ["ps", "-A", "-o", "pid=,ppid=,args="],
        capture_output=True,
        encoding="utf-8",
        errors="replace",
        check=True,
    )
    rows = [line.split(maxsplit=2) for line in listing.stdout.splitlines()]
    found = {pid: ""}
    queue = [pid]
    for parent in queue:
        for row in rows:
            if int(row[1]) == parent:
                child = int(row[0])
                found[child] = row[2] if len(row) > 2 else ""
                queue.append(child)
    del found[pid]
    return found


def stop_tree(process: subprocess.Popen[bytes]) -> None:
    """Kills the process with all it started: the test host outlives its dotnet otherwise."""
    if sys.platform == "win32":
        subprocess.run(
            ["taskkill", "/F", "/T", "/PID", str(process.pid)], capture_output=True, check=False
        )
    else:
        for pid in [process.pid, *descendants(process.pid)]:
            with contextlib.suppress(ProcessLookupError):
                os.kill(pid, signal.SIGKILL)
    process.wait()


def wait_for_shard(
    process: subprocess.Popen[bytes],
    limit: float,
    gone_limit: float = GODOT_GONE_SECONDS,
    poll: float = GODOT_POLL_SECONDS,
) -> int | str:
    """The shard's exit code, or why it was stopped.

    It is stopped after limit seconds, or when its Godot has been gone for gone_limit seconds (not
    on Windows, which has no ps).
    """
    deadline = time.monotonic() + limit
    godot_last_seen: float | None = None
    while True:
        remaining = deadline - time.monotonic()
        try:
            return process.wait(max(0.0, min(poll, remaining)))
        except subprocess.TimeoutExpired:
            now = time.monotonic()
        if now >= deadline:
            stop_tree(process)
            return "over its time limit"
        if sys.platform == "win32":
            continue
        # A crashed process that nobody has collected yet has lost its command line.
        if any(GODOT_RUNNER in command for command in descendants(process.pid).values()):
            godot_last_seen = now
        elif godot_last_seen is not None and now - godot_last_seen >= gone_limit:
            stop_tree(process)
            return "its Godot crashed or quit before the tests ended"


def shards_at_once(environ: Mapping[str, str]) -> int:
    for_cpus = max(1, (os.cpu_count() or 1) // CPUS_PER_SHARD)
    return max(1, int(environ.get(SHARDS_AT_ONCE_VARIABLE) or min(SHARDS_AT_ONCE, for_cpus)))


@dataclass(frozen=True)
class ShardRun:
    code: int | str
    """The exit code, or why the shard was stopped."""
    seconds: float
    data_home: Path
    output_path: Path


def run_shard(index: int, shard: Shard, extra: list[str]) -> ShardRun:
    shard_dir = SHARDS_DIR / shard.name
    data_home = shard_dir / "userdata"
    data_home.mkdir(parents=True)
    port_base = str(SHARD_PORT_BASE + index * SHARD_PORT_STRIDE)
    env = (
        godot_gen0_env(os.environ)
        | os.environ
        | (godot_data_env(data_home) or {})
        | {"NEXUSCLASH_TEST_PORT_BASE": port_base}
    )
    output_path = shard_dir / "output.log"
    cmd = godot_test_command(
        shard_filter(shard), extra, results_dir=shard_dir / "results", no_build=True
    )
    # One write, so that shards starting together don't share a line.
    print(f"Starting shard {shard.name}: {' '.join(cmd)}\n", end="", flush=True)
    started = time.monotonic()
    with output_path.open("wb") as output:
        process = subprocess.Popen(cmd, cwd=ROOT, env=env, stdout=output, stderr=subprocess.STDOUT)
    code = wait_for_shard(process, SHARD_LIMIT_SECONDS)
    return ShardRun(code, time.monotonic() - started, data_home, output_path)


def run_wave(needs_quiet: bool, extra: list[str], log_lines: int) -> list[str]:
    """Runs the shards that do or don't need quiet side by side, and names those that failed."""
    failed: list[str] = []
    with ThreadPoolExecutor(max_workers=shards_at_once(os.environ)) as pool:
        futures = {
            pool.submit(run_shard, index, shard, extra): shard
            for index, shard in enumerate(SHARDS)
            if shard.needs_quiet == needs_quiet
        }
        try:
            for future in as_completed(futures):
                shard = futures[future]
                result = future.result()
                status = "passed" if result.code == 0 else f"FAILED (exit {result.code})"
                if isinstance(result.code, str):
                    status = f"STOPPED: {result.code},"
                print(f"\n=== Shard {shard.name} {status} after {result.seconds:.0f} s ===")
                print(result.output_path.read_text(encoding="utf-8", errors="replace"), flush=True)
                if result.code != 0:
                    failed.append(shard.name)
                    print_godot_log(log_lines, result.data_home, f"shard {shard.name}")
        except BaseException:
            # Ctrl+C must not start the shards still waiting for their turn.
            pool.shutdown(wait=False, cancel_futures=True)
            raise
    return failed


def run_godot_shards(extra: list[str], log_lines: int, no_build: bool = False) -> int:
    for build in [] if no_build else build_commands("godot"):
        returncode = run(build)
        if returncode != 0:
            return returncode

    shutil.rmtree(SHARDS_DIR, ignore_errors=True)
    started = time.monotonic()
    failed: list[str] = []
    for needs_quiet in (False, True):
        failed += run_wave(needs_quiet, extra, log_lines)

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
        "--no-build",
        action="store_true",
        help="Test what is already built (simulation: Release, godot: Debug), as check.py does.",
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
        test_filter = simulation_filter(args.test_filter, args.soak)
        results.append(run_simulation_suite(test_filter, extra, args.no_build))
    if args.suite in ("all", "godot"):
        results.append(run_godot_suite(args.test_filter, extra, args.log_lines, args.no_build))
    return next((code for code in results if code != 0), 0)


if __name__ == "__main__":
    sys.exit(main())
