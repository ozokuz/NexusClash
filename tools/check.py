"""Verify C# formatting, Python lint, tool tests, line limits, mechanical coding standards, and run
the xUnit and gdUnit4 test suites.

Usage:
  uv run tools/check.py
  uv run tools/check.py --no-godot-tests

The gdUnit4 suite needs GODOT_BIN; without it (or with --no-godot-tests) only the xUnit suite runs.
"""

from __future__ import annotations

import argparse
import os
import re
import subprocess
import sys
from pathlib import Path

from godot_env import GAME_PROJECT, SOLUTION, ensure_venv_gdignore

ROOT = Path(__file__).resolve().parents[1]
LINE_LIMIT = 600
LINE_COUNT_ALLOWLIST: set[str] = set()

SNAKE_CASE_RE = re.compile(r"^[a-z0-9_]+$")
PASCAL_CS_RE = re.compile(r"^[A-Z][A-Za-z0-9]*(?:\.[A-Z][A-Za-z0-9]*)*$")
ASSET_SUFFIXES = {".tscn", ".tres", ".png", ".svg", ".webp", ".gdshader", ".shader"}
GAME_DIR = f"{GAME_PROJECT.as_posix()}/game/"
TESTS_DIR = f"{GAME_PROJECT.as_posix()}/tests/"

CLASS_DECL_RE = re.compile(
    r"^\s*(?:(?:public|internal|private|protected|partial|file|new)\s+)*class\s+(\w+)",
    re.MULTILINE,
)
SEALED_OR_ALLOWED_RE = re.compile(r"\b(?:sealed|abstract|static)\b")
GET_NODE_STRING_RE = re.compile(r"\bGetNode(?:OrNull)?(?:<[^>]+>)?\s*\(\s*\"([^\"]+)\"")
TOP_LEVEL_TYPE_RE = re.compile(
    r"^(?:public|internal)\s+(?:(?:sealed|abstract|static|partial|readonly|ref)\s+)*"
    r"(?:class|struct|interface|enum|record)\s+(\w+)",
    re.MULTILINE,
)


def run_check(*command: str) -> bool:
    print(f"Running {' '.join(command)}", flush=True)
    try:
        return subprocess.run(command, cwd=ROOT, check=False).returncode == 0
    except OSError as error:
        print(f"Could not run {command[0]}: {error}", file=sys.stderr)
        return False


def list_project_files(*roots: str) -> list[str] | None:
    try:
        paths = subprocess.check_output(
            [
                "git",
                "ls-files",
                "-z",
                "--cached",
                "--others",
                "--exclude-standard",
                "--",
                *roots,
            ],
            cwd=ROOT,
        )
    except (OSError, subprocess.CalledProcessError) as error:
        print(f"Could not list files in {', '.join(roots)}: {error}", file=sys.stderr)
        return None
    return sorted(set(os.fsdecode(paths).split("\0")) - {""})


def check_line_counts(relative_paths: list[str]) -> bool:
    print(f"Checking the {LINE_LIMIT}-line limit in {GAME_DIR} and {TESTS_DIR}", flush=True)
    passed = True
    for relative_path in relative_paths:
        path = ROOT / relative_path
        if path.is_symlink() or not path.is_file():
            continue
        try:
            contents = path.read_text(encoding="utf-8")
        except UnicodeDecodeError:
            continue
        except OSError as error:
            print(f"Could not count lines in {relative_path}: {error}", file=sys.stderr)
            passed = False
            continue
        if "\0" in contents:
            continue
        lines = len(contents.splitlines())
        if lines <= LINE_LIMIT:
            continue
        if relative_path in LINE_COUNT_ALLOWLIST:
            print(f"{relative_path}: {lines} lines (allowlisted)")
        else:
            print(f"{relative_path}: {lines} lines (exceeds {LINE_LIMIT})")
            passed = False
    return passed


def check_naming_conventions(relative_paths: list[str]) -> bool:
    print("Checking snake_case folders/assets and PascalCase C# filenames", flush=True)
    passed = True
    checked_dirs: set[str] = set()
    for relative_path in relative_paths:
        # Folders are checked from res:// down; the project folder itself is a .NET name.
        rel = Path(relative_path).relative_to(GAME_PROJECT)
        for idx in range(len(rel.parts) - 1):
            dir_key = "/".join(rel.parts[: idx + 1])
            if dir_key in checked_dirs:
                continue
            checked_dirs.add(dir_key)
            part = rel.parts[idx]
            if not SNAKE_CASE_RE.match(part):
                folder = f"{GAME_PROJECT.as_posix()}/{dir_key}"
                print(f"{folder}: folder name '{part}' must be snake_case")
                passed = False

        suffix = rel.suffix.lower()
        if suffix == ".cs":
            if not PASCAL_CS_RE.match(rel.stem):
                print(f"{relative_path}: C# filename must be PascalCase")
                passed = False
        elif suffix in ASSET_SUFFIXES:
            if not SNAKE_CASE_RE.match(rel.stem):
                print(f"{relative_path}: asset filename must be snake_case")
                passed = False
    return passed


def _has_xml_summary(lines: list[str], decl_index: int) -> bool:
    idx = decl_index - 1
    while idx >= 0 and (lines[idx].strip().startswith("[") or lines[idx].strip() == ""):
        idx -= 1
    while idx >= 0 and lines[idx].strip().startswith("///"):
        if "<summary>" in lines[idx] or "</summary>" in lines[idx]:
            return True
        idx -= 1
    return False


def check_csharp_standards(relative_paths: list[str]) -> bool:
    print(
        "Checking mechanical C# standards (sealed classes, GetNode paths, XML summaries)",
        flush=True,
    )
    passed = True
    for relative_path in relative_paths:
        if not relative_path.endswith(".cs"):
            continue
        path = ROOT / relative_path
        if path.is_symlink() or not path.is_file():
            continue
        try:
            contents = path.read_text(encoding="utf-8")
        except (UnicodeDecodeError, OSError) as error:
            print(f"Could not read {relative_path}: {error}", file=sys.stderr)
            passed = False
            continue

        in_game = relative_path.startswith(GAME_DIR)
        lines = contents.splitlines()

        for match in CLASS_DECL_RE.finditer(contents):
            if not SEALED_OR_ALLOWED_RE.search(match.group(0)):
                lineno = contents[: match.start()].count("\n") + 1
                print(
                    f"{relative_path}:{lineno}: class '{match.group(1)}' must be sealed, "
                    "abstract, or static"
                )
                passed = False

        if in_game:
            for match in GET_NODE_STRING_RE.finditer(contents):
                arg = match.group(1)
                if not arg.startswith("%"):
                    lineno = contents[: match.start()].count("\n") + 1
                    print(
                        f"{relative_path}:{lineno}: avoid string path '{arg}' in GetNode; "
                        "use [Export] or %UniqueName"
                    )
                    passed = False

            for match in TOP_LEVEL_TYPE_RE.finditer(contents):
                if "partial " in match.group(0):
                    continue
                decl_index = contents[: match.start()].count("\n")
                if not _has_xml_summary(lines, decl_index):
                    print(
                        f"{relative_path}:{decl_index + 1}: type '{match.group(1)}' "
                        "is missing an XML <summary>"
                    )
                    passed = False

    return passed


def check_tool_tests() -> bool:
    tests_dir = ROOT / "tools/tests"
    if not tests_dir.is_dir():
        return True
    return run_check(sys.executable, "-m", "unittest", "discover", "-s", "tools/tests")


def check_test_suites(godot_tests: bool) -> bool:
    run_tests = (sys.executable, "tools/run_tests.py")
    passed = run_check(*run_tests, "--suite", "simulation")
    if not godot_tests:
        print("Skipping the gdUnit4 suite (--no-godot-tests).", flush=True)
    elif not os.environ.get("GODOT_BIN", "").strip():
        print("Skipping the gdUnit4 suite: GODOT_BIN is not set.", flush=True)
    else:
        passed = run_check(*run_tests, "--suite", "godot") and passed
    return passed


def main() -> int:
    parser = argparse.ArgumentParser(
        description="Run NexusClash's repository checks and both test suites."
    )
    parser.add_argument(
        "--no-godot-tests",
        action="store_true",
        help="Skip the gdUnit4 suite (the xUnit simulation suite still runs).",
    )
    args = parser.parse_args()

    ensure_venv_gdignore(ROOT)
    relative_paths = list_project_files(GAME_DIR, TESTS_DIR)
    results = [
        run_check("dotnet", "format", SOLUTION, "--verify-no-changes"),
        run_check("ruff", "check", "."),
        check_tool_tests(),
        check_line_counts(relative_paths) if relative_paths is not None else False,
        check_naming_conventions(relative_paths) if relative_paths is not None else False,
        check_csharp_standards(relative_paths) if relative_paths is not None else False,
        check_test_suites(godot_tests=not args.no_godot_tests),
    ]
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
