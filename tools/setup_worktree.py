"""Prepare a fresh worktree: seed each Godot project's .godot cache from the main checkout, run
the Godot import so the cache matches this worktree, then build the solution.

Usage:
  uv run tools/setup_worktree.py
  uv run tools/setup_worktree.py --no-build

The T3 Code project runs this on worktree creation. run_tests.py, run_lan_loopback.py and
capture_parity.py call ensure_imported() themselves, so a worktree made any other way (a subagent's,
say) still gets the seeded cache and import before Godot runs. Needs GODOT_BIN.
"""

from __future__ import annotations

import argparse
import os
import shutil
import subprocess
import sys
import time
from pathlib import Path

from godot_env import GAME_PROJECT, GAME_TESTS_PROJECT, SOLUTION, ensure_venv_gdignore, find_godot

ROOT = Path(__file__).resolve().parent.parent
GODOT_PROJECTS = (GAME_PROJECT, GAME_TESTS_PROJECT)
"""Every Godot project in the repo; each keeps its own .godot import cache."""


def _git_env() -> dict[str, str]:
    # A git hook's GIT_DIR would point these commands at the hook's repository instead of ROOT's.
    return {key: value for key, value in os.environ.items() if not key.startswith("GIT_")}


def main_checkout(root: Path) -> Path | None:
    """The repository's main worktree (the first `git worktree list` entry), or None."""
    try:
        listing = subprocess.check_output(
            ["git", "worktree", "list", "--porcelain"], cwd=root, env=_git_env(), text=True
        )
    except (OSError, subprocess.CalledProcessError):
        return None
    for line in listing.splitlines():
        if line.startswith("worktree "):
            return Path(line.removeprefix("worktree "))
    return None


def seed_import_caches(root: Path) -> None:
    """Copy each missing .godot folder from the main checkout, so the import only updates it."""
    main = main_checkout(root)
    if main is None or main.resolve() == root.resolve():
        return
    for project in GODOT_PROJECTS:
        source, target = main / project / ".godot", root / project / ".godot"
        if target.exists() or not source.is_dir():
            continue
        print(f"Copying {source} to {target}", flush=True)
        shutil.copytree(source, target, symlinks=True)


def run_import(root: Path) -> bool:
    godot = find_godot()
    passed = True
    for project in GODOT_PROJECTS:
        cmd = [str(godot), "--headless", "--path", str(root / project), "--import"]
        print(f"Running {' '.join(cmd)}", flush=True)
        passed = subprocess.run(cmd, cwd=root, check=False).returncode == 0 and passed
    return passed


def ensure_imported(root: Path = ROOT) -> bool:
    """Seed and import any Godot project that has no .godot cache yet; True when all are ready.

    Scripts that launch Godot call this first, so every new worktree gets set up, not only those
    T3 Code creates.
    """
    if all((root / project / ".godot").is_dir() for project in GODOT_PROJECTS):
        return True
    print("This worktree has not been imported yet; running tools/setup_worktree.py steps.")
    ensure_venv_gdignore(root)
    seed_import_caches(root)
    return run_import(root)


def main() -> int:
    parser = argparse.ArgumentParser(description="Seed, import and build a fresh worktree.")
    parser.add_argument("--no-build", action="store_true", help="Skip `dotnet build`.")
    args = parser.parse_args()

    started = time.monotonic()
    ensure_venv_gdignore(ROOT)
    seed_import_caches(ROOT)
    passed = run_import(ROOT)
    if not args.no_build:
        print(f"Running dotnet build {SOLUTION}", flush=True)
        build = subprocess.run(["dotnet", "build", SOLUTION], cwd=ROOT, check=False)
        passed = build.returncode == 0 and passed
    status = "ready" if passed else "FAILED"
    print(f"Worktree setup {status} in {time.monotonic() - started:.0f} s.", flush=True)
    return 0 if passed else 1


if __name__ == "__main__":
    sys.exit(main())
