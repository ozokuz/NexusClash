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
import tempfile
from dataclasses import dataclass
from pathlib import Path, PurePosixPath

from godot_env import SOLUTION, ensure_venv_gdignore

ROOT = Path(__file__).resolve().parents[1]
LINE_LIMIT = 600
LINE_COUNT_ALLOWLIST: set[str] = {
    # Pushed past the limit by the braces-always style pass; split them when next touched.
    "src/NexusClash.Game/Game/Entities/Buildings/RobotFactory/RobotFactory.cs",
    "src/NexusClash.Game/Game/Entities/Robots/CombatRobot/CombatRobotLogic.cs",
    "src/NexusClash.Game/Game/Entities/Robots/Worker/WorkerBehavior.cs",
    "src/NexusClash.Game/Game/Match/MatchController.cs",
    "src/NexusClash.Game/Game/Player/HumanPlayerInput.cs",
    "src/NexusClash.Game/Game/Systems/Bot/BotCombatDirector.cs",
    "src/NexusClash.Game/Game/Systems/Lan/LanLoopbackTestDriver.cs",
    "src/NexusClash.Game/Game/Systems/Lan/LanMatchSync.cs",
    "src/NexusClash.Game/Game/Systems/Lan/LanSession.Transport.cs",
    "src/NexusClash.Game/Game/Systems/Orders/RobotCommandService.cs",
    "src/NexusClash.Game/Game/World/ArenaBuilding.cs",
}
PROJECT_ROOTS = ("src", "tests")
"""Folders whose C# projects (each folder holding a `*.csproj`) the checker scans."""

UNNAMESPACED_FOLDERS = {"Game"}
"""Godot project folders that add no namespace segment (`Game/App` is `NexusClash.App`)."""

SNAKE_CASE_RE = re.compile(r"^[a-z0-9_]+$")
PASCAL_CASE_RE = re.compile(r"^[A-Z][A-Za-z0-9]*$")
PASCAL_CS_RE = re.compile(r"^[A-Z][A-Za-z0-9]*(?:\.[A-Z][A-Za-z0-9]*)*$")
ASSET_SUFFIXES = {".tscn", ".tres", ".png", ".svg", ".webp", ".gdshader", ".shader"}
ROOT_NAMESPACE_RE = re.compile(r"<RootNamespace>\s*([\w.]+)\s*</RootNamespace>")
NAMESPACE_RE = re.compile(r"^\s*namespace\s+([\w.]+)", re.MULTILINE)


@dataclass(frozen=True)
class Project:
    """A C# project: its folder, root namespace, kind and git-listed files."""

    path: str
    root_namespace: str
    is_godot: bool
    is_tests: bool
    files: tuple[str, ...]

    def relative(self, relative_path: str) -> PurePosixPath:
        return PurePosixPath(relative_path).relative_to(self.path)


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
    print(f"Checking the {LINE_LIMIT}-line limit in every project", flush=True)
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


def find_projects(relative_paths: list[str]) -> list[Project]:
    """Group the listed files into projects, one per folder holding a `*.csproj`."""
    project_files = [
        path
        for path in relative_paths
        if path.endswith(".csproj") and PurePosixPath(path).parent.as_posix() != "."
    ]
    projects: list[Project] = []
    for csproj in sorted(project_files):
        folder = PurePosixPath(csproj).parent.as_posix()
        try:
            contents = (ROOT / csproj).read_text(encoding="utf-8")
        except OSError as error:
            print(f"Could not read {csproj}: {error}", file=sys.stderr)
            contents = ""
        match = ROOT_NAMESPACE_RE.search(contents)
        root_namespace = match.group(1) if match else PurePosixPath(csproj).stem
        files = tuple(path for path in relative_paths if path.startswith(f"{folder}/"))
        projects.append(
            Project(
                path=folder,
                root_namespace=root_namespace,
                is_godot=f"{folder}/project.godot" in files,
                is_tests=PurePosixPath(csproj).stem.endswith(".Tests"),
                files=files,
            )
        )
    return projects


def _namespace_segment(folder: str) -> str:
    if SNAKE_CASE_RE.match(folder):
        return "".join(word.capitalize() for word in folder.split("_"))
    return folder


def expected_namespace(project: Project, relative_path: str) -> str:
    folders = project.relative(relative_path).parts[:-1]
    if project.is_godot:
        folders = tuple(folder for folder in folders if folder not in UNNAMESPACED_FOLDERS)
    return ".".join((project.root_namespace, *map(_namespace_segment, folders)))


def check_naming_conventions(projects: list[Project]) -> bool:
    print(
        "Checking folder names, namespaces, PascalCase C# files and snake_case Godot assets",
        flush=True,
    )
    passed = True
    for project in projects:
        checked_dirs: set[str] = set()
        for relative_path in project.files:
            rel = project.relative(relative_path)
            for idx in range(len(rel.parts) - 1):
                dir_key = "/".join(rel.parts[: idx + 1])
                if dir_key in checked_dirs:
                    continue
                checked_dirs.add(dir_key)
                part = rel.parts[idx]
                if not PASCAL_CASE_RE.match(part):
                    print(f"{project.path}/{dir_key}: folder name '{part}' must be PascalCase")
                    passed = False

            suffix = rel.suffix.lower()
            if suffix == ".cs":
                if not PASCAL_CS_RE.match(rel.stem):
                    print(f"{relative_path}: C# filename must be PascalCase")
                    passed = False
                passed = _check_namespace(project, relative_path) and passed
            elif project.is_godot and suffix in ASSET_SUFFIXES:
                if not SNAKE_CASE_RE.match(rel.stem):
                    print(f"{relative_path}: asset filename must be snake_case")
                    passed = False
    return passed


def _check_namespace(project: Project, relative_path: str) -> bool:
    path = ROOT / relative_path
    if path.is_symlink() or not path.is_file():
        return True
    try:
        contents = path.read_text(encoding="utf-8")
    except (UnicodeDecodeError, OSError) as error:
        print(f"Could not read {relative_path}: {error}", file=sys.stderr)
        return False
    expected = expected_namespace(project, relative_path)
    match = NAMESPACE_RE.search(contents)
    if match is None:
        print(f"{relative_path}: missing namespace; expected '{expected}'")
        return False
    if match.group(1) != expected:
        print(f"{relative_path}: namespace '{match.group(1)}' must be '{expected}'")
        return False
    return True


def _has_xml_summary(lines: list[str], decl_index: int) -> bool:
    idx = decl_index - 1
    while idx >= 0 and (lines[idx].strip().startswith("[") or lines[idx].strip() == ""):
        idx -= 1
    while idx >= 0 and lines[idx].strip().startswith("///"):
        if "<summary>" in lines[idx] or "</summary>" in lines[idx]:
            return True
        idx -= 1
    return False


def check_csharp_standards(projects: list[Project]) -> bool:
    print(
        "Checking mechanical C# standards (sealed classes, GetNode paths, XML summaries)",
        flush=True,
    )
    passed = True
    for project in projects:
        for relative_path in project.files:
            if relative_path.endswith(".cs"):
                passed = _check_csharp_file(project, relative_path) and passed
    return passed


def _check_csharp_file(project: Project, relative_path: str) -> bool:
    passed = True
    path = ROOT / relative_path
    if path.is_symlink() or not path.is_file():
        return True
    try:
        contents = path.read_text(encoding="utf-8")
    except (UnicodeDecodeError, OSError) as error:
        print(f"Could not read {relative_path}: {error}", file=sys.stderr)
        return False

    production = not project.is_tests
    lines = contents.splitlines()
    for match in CLASS_DECL_RE.finditer(contents):
        if not SEALED_OR_ALLOWED_RE.search(match.group(0)):
            lineno = contents[: match.start()].count("\n") + 1
            print(
                f"{relative_path}:{lineno}: class '{match.group(1)}' must be sealed, "
                "abstract, or static"
            )
            passed = False

    if project.is_godot and production:
        for match in GET_NODE_STRING_RE.finditer(contents):
            arg = match.group(1)
            if not arg.startswith("%"):
                lineno = contents[: match.start()].count("\n") + 1
                print(
                    f"{relative_path}:{lineno}: avoid string path '{arg}' in GetNode; "
                    "use [Export] or %UniqueName"
                )
                passed = False

    if production:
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
    simulation = (*run_tests, "--suite", "simulation")
    if not godot_tests:
        print("Skipping the gdUnit4 suite (--no-godot-tests).", flush=True)
    elif not os.environ.get("GODOT_BIN", "").strip():
        print("Skipping the gdUnit4 suite: GODOT_BIN is not set.", flush=True)
    else:
        return run_suites_concurrently(simulation, (*run_tests, "--suite", "godot"))
    return run_check(*simulation)


def run_suites_concurrently(simulation: tuple[str, ...], godot: tuple[str, ...]) -> bool:
    """Run the xUnit suite in the background while the gdUnit4 suite runs, then print its output."""
    print(f"Running {' '.join(simulation)} (in the background)", flush=True)
    with tempfile.TemporaryFile() as output:
        try:
            background = subprocess.Popen(
                simulation, cwd=ROOT, stdout=output, stderr=subprocess.STDOUT
            )
        except OSError as error:
            print(f"Could not run {simulation[0]}: {error}", file=sys.stderr)
            return False
        godot_passed = run_check(*godot)
        simulation_passed = background.wait() == 0
        output.seek(0)
        print(f"\n=== Output of {' '.join(simulation)} ===", flush=True)
        sys.stdout.buffer.write(output.read())
        sys.stdout.flush()
    return simulation_passed and godot_passed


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
    relative_paths = list_project_files(*PROJECT_ROOTS)
    projects = find_projects(relative_paths) if relative_paths is not None else None
    results = [
        run_check(
            "dotnet",
            "format",
            SOLUTION,
            "--verify-no-changes",
        ),
        run_check("ruff", "check", "."),
        check_tool_tests(),
        check_line_counts(relative_paths) if relative_paths is not None else False,
        check_naming_conventions(projects) if projects is not None else False,
        check_csharp_standards(projects) if projects is not None else False,
        check_test_suites(godot_tests=not args.no_godot_tests),
    ]
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
