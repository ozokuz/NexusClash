"""Regenerate the shipped numbers the simulation tests and balance.py play with.

Usage:
  uv run tools/update_shipped_definitions.py
  uv run tools/update_shipped_definitions.py --check

The Resources (.tres) under src/NexusClash.Game are the only place a shipped number is written by
hand. This converts them, through the game's own ToRecord(), to the JSON in
tests/NexusClash.Simulation.Tests/Shared/ShippedData. Run it after any change to a definition
Resource and commit the JSON with it. It needs GODOT_BIN.

sources.txt beside the JSON holds a hash of every Resource read and every file written. --check, a
stage of check.py, compares them, so it finds a changed Resource or an edited JSON file without
Godot. A changed ToRecord() is found by ShippedDataTests in the gdUnit4 suite.
"""

from __future__ import annotations

import argparse
import hashlib
import os
import re
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
GAME = "src/NexusClash.Game"
ENTRY = "Game/Match/match_rules.tres"
"""The Resource every shipped definition is reached from."""

DATA = "tests/NexusClash.Simulation.Tests/Shared/ShippedData"
HASHES = f"{DATA}/sources.txt"
COMMAND = "uv run tools/update_shipped_definitions.py"
TEST = "FullyQualifiedName~ShippedDataTests"
EXT_RESOURCE_RE = re.compile(r'^\[ext_resource [^\n]*path="res://([^"]+\.tres)"', re.MULTILINE)


def source_paths(root: Path) -> list[str]:
    """Every .tres the match rules reach, from the repo root. A missing one is listed too."""
    seen: set[str] = set()
    waiting = [ENTRY]
    while waiting:
        path = waiting.pop()
        if path in seen:
            continue
        seen.add(path)
        file = root / GAME / path
        if file.is_file():
            waiting += EXT_RESOURCE_RE.findall(file.read_text(encoding="utf-8"))
    return sorted(f"{GAME}/{path}" for path in seen)


def current_hashes(root: Path) -> dict[str, str]:
    data = sorted(path.relative_to(root).as_posix() for path in (root / DATA).glob("*.json"))
    return {path: _hash(root / path) for path in source_paths(root) + data}


def _hash(file: Path) -> str:
    if not file.is_file():
        return "missing"
    return hashlib.sha256(file.read_bytes().replace(b"\r\n", b"\n")).hexdigest()


def recorded_hashes(root: Path) -> dict[str, str]:
    file = root / HASHES
    if not file.is_file():
        return {}
    lines = file.read_text(encoding="utf-8").splitlines()
    return {path: digest for digest, path in (line.split("  ", 1) for line in lines if line)}


def write_hashes(root: Path) -> None:
    lines = [f"{digest}  {path}\n" for path, digest in current_hashes(root).items()]
    (root / HASHES).write_text("".join(lines), encoding="utf-8", newline="\n")


def check_shipped_data(root: Path) -> bool:
    print("Checking that the generated shipped numbers match the Resources", flush=True)
    current, recorded = current_hashes(root), recorded_hashes(root)
    changed = sorted(
        path for path in current.keys() | recorded.keys() if current.get(path) != recorded.get(path)
    )
    for path in changed:
        print(f"{path}: changed since {DATA} was generated")
    if changed:
        print(f"The shipped numbers are out of date. Run: {COMMAND}")
    return not changed


def main() -> int:
    parser = argparse.ArgumentParser(description="Regenerate the shipped numbers from the .tres.")
    parser.add_argument("--check", action="store_true", help="Only report whether they are stale.")
    if parser.parse_args().check:
        return 0 if check_shipped_data(ROOT) else 1

    env = os.environ | {"NEXUSCLASH_SHIPPED_DATA_FOLDER": str(ROOT / DATA)}
    cmd = [sys.executable, "tools/run_tests.py", "--suite", "godot", "--filter", TEST]
    started = time.time_ns()
    returncode = subprocess.run(cmd, cwd=ROOT, env=env, check=False).returncode
    if returncode != 0:
        return returncode
    rules = ROOT / DATA / "rules.json"
    # A filter that finds no test passes too, and hashing old files would hide that they are stale.
    if not rules.is_file() or rules.stat().st_mtime_ns < started:
        print(f"{TEST} wrote nothing, so the shipped numbers are still old.", file=sys.stderr)
        return 1
    write_hashes(ROOT)
    print(f"Generated the shipped numbers. Review them with: git diff {DATA}", flush=True)
    return 0


if __name__ == "__main__":
    sys.exit(main())
