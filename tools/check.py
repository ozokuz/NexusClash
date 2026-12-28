"""Verify C# formatting, Python lint, tool tests, line limits, mechanical coding standards and that
the generated shipped numbers match the Resources, and run the xUnit and gdUnit4 test suites.

Usage:
  uv run tools/check.py
  uv run tools/check.py --no-godot-tests
  uv run tools/check.py --status [REV]

The gdUnit4 suite needs GODOT_BIN; without it (or with --no-godot-tests) only the xUnit suite runs.

The quick source checks run first, then the build; after it the formatter, the linter, the tool
tests and both suites run side by side, and each prints its output in one piece when it ends.

Each stage prints its time, and one over SLOW_STAGE_SECONDS is flagged: treat it as a bug to fix.

A passing run records a stamp for the tree it checked (the working tree, untracked files included)
in the shared git directory, so every worktree sees it. `--status` reports the stamp for REV's
tree, or for the working tree without REV, and exits 0 only when a full run (gdUnit4 included)
passed on exactly that tree: check that instead of rerunning or trusting a report.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
from collections.abc import Callable
from concurrent.futures import FIRST_COMPLETED, Future, ThreadPoolExecutor, wait
from dataclasses import dataclass
from datetime import UTC, datetime
from pathlib import Path, PurePosixPath
from typing import IO

from godot_env import SOLUTION, ensure_venv_gdignore
from run_tests import build_commands
from update_shipped_definitions import check_shipped_data

ROOT = Path(__file__).resolve().parents[1]
LINE_LIMIT = 600
LINE_COUNT_ALLOWLIST: set[str] = {
    # A Godot Theme is a single Resource, so it can't be split and grows with each variation.
    "src/NexusClash.Game/Game/Ui/Kit/theme.tres",
    # One enum whose numbers travel over LAN: C# can't split it, and it only ever grows.
    "src/NexusClash.Simulation/Orders/OrderRejection.cs",
    # Generated, never edited by hand: every shared building and recipe adds to it.
    "tests/NexusClash.Simulation.Tests/Shared/ShippedData/rules.json",
    # Generated beside it: one line for each Resource the numbers come from.
    "tests/NexusClash.Simulation.Tests/Shared/ShippedData/sources.txt",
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
RAW_INPUT_RE = re.compile(
    r"(?<![\w.])(?:Godot\.)?(?P<name>Key\.[A-Z]\w*|MouseButton\.[A-Z]\w*|MouseButtonMask\.\w+)(?!\w)"
    r"|(?P<call>\bInputMap\b|\bInput\.(?:Is\w*(?:Key|Action|MouseButton)\w*Pressed|GetVector|GetAxis)\b"
    r"|\.(?:Shift|Ctrl|Alt|Meta)Pressed\b)"
)
"""A key or button named in code, or a device asked past the player's bindings."""
FIXED_INPUTS = {"Key.None", "Key.Escape", "MouseButton.Left", "MouseButton.Right"}
"""What no player can rebind, so any file may name it."""
_DIALOG_KEYS = {"Key.Up", "Key.Down", "Key.Left", "Key.Right", "Key.Enter", "Key.KpEnter"}
_GAME = "src/NexusClash.Game/Game"
DIALOG_INPUTS = {
    f"{_GAME}/Ui/Dialogs/Controls/ControlsGuide.cs": _DIALOG_KEYS
    | {"MouseButton.WheelUp", "MouseButton.WheelDown"},
    f"{_GAME}/Ui/Hud/Market/MarketPanelView.Keys.cs": _DIALOG_KEYS,
    f"{_GAME}/Ui/Hud/Research/ResearchScreen.Keys.cs": _DIALOG_KEYS,
    f"{_GAME}/Ui/Screens/Title/FactionPickerView.cs": _DIALOG_KEYS | {"Key.Pageup", "Key.Pagedown"},
    f"{_GAME}/Ui/Screens/Title/JoinMatchDialog.cs": _DIALOG_KEYS,
}
"""Dialogs and screens that move by the arrows and Enter, and the guide that tells of them."""
BINDING_FILES = {
    f"{_GAME}/Player/{name}.cs"
    for name in ("Binding", "ControlBindings", "GameActions", "KeyboardLayout")
}
"""The table of actions and what reads the devices for it: the only files that name any input."""
KEY_NAME_RE = re.compile(
    r"\b(?:WASD|Ctrl|Alt|F(?:[1-9]|1[0-2]))\b|\b(?:[Mm]iddle|[Ss]ide) mouse\b|\bMMB\b"
    r"|\bShift\s?[+-]|\b(?:[Pp]ress|[Hh]old|[Tt]ap|[Uu]se)\s(?:the\s)?(?:[A-Z]|Shift|Space|Tab|Home)\b(?!')"
    r"|^(?:[A-Z]|Shift|Space|Home)$|\s\((?:[B-HJ-Z]|Shift|Space|Tab|Home)\)"
)
"""A key that the player can rebind, written out in a text."""
CODE_TEXT_RE = re.compile(r'"((?:[^"\\]|\\.)*)"')
AUTHORED_TEXT_RE = re.compile(
    r"^(?:text|placeholder_text|tooltip_text|\w*(?:Text|Description|Body|Hint|Answer))"
    r' = (?:Array\[String\]\(\[|PackedStringArray\()?"((?:[^"\\]|\\.)*)"',
    re.MULTILINE,
)
SLOW_STAGE_SECONDS = 120
STAMPS_DIR = "nexusclash-check-stamps"
"""The folder under the git common directory holding one `<tree>.json` stamp per passing run."""
FULL_GATES = ("static", "xunit", "gdunit4")
NO_GODOT_GATES = ("static", "xunit")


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


def check_raw_input(relative_paths: list[str]) -> bool:
    """Keep keys and buttons out of the game code: the table has what the player can rebind."""
    print("Checking that only the table of actions names keys and buttons", flush=True)
    passed = True
    for relative_path in relative_paths:
        path = ROOT / relative_path
        if (
            not relative_path.startswith(f"{_GAME}/")
            or not relative_path.endswith(".cs")
            or relative_path in BINDING_FILES
            or not path.is_file()
        ):
            continue
        allowed = FIXED_INPUTS | DIALOG_INPUTS.get(relative_path, set())
        for lineno, line in enumerate(path.read_text(encoding="utf-8").splitlines(), start=1):
            for match in RAW_INPUT_RE.finditer(line.split("//")[0]):
                if match["name"] not in allowed:
                    print(
                        f"{relative_path}:{lineno}: '{match.group(0)}' is no fixed input; "
                        "add an action to GameActions and ask ControlBindings"
                    )
                    passed = False
    return passed


def check_key_names(relative_paths: list[str]) -> bool:
    """Keep the names of keys out of what the player reads: they are wrong once one is rebound."""
    print("Checking that no text names a key by hand", flush=True)
    passed = True
    for relative_path in relative_paths:
        path = ROOT / relative_path
        is_code = relative_path.endswith(".cs")
        if (
            not relative_path.startswith(f"{_GAME}/")
            or not (is_code or relative_path.endswith((".tscn", ".tres")))
            or relative_path in BINDING_FILES
            or not path.is_file()
        ):
            continue
        content = path.read_text(encoding="utf-8")
        for text in (CODE_TEXT_RE if is_code else AUTHORED_TEXT_RE).finditer(content):
            line_start = content.rfind("\n", 0, text.start()) + 1
            if is_code and "//" in content[line_start : text.start()]:
                continue
            # A lone letter in code is a name or a format, not a key cap.
            name = KEY_NAME_RE.search(text[1])
            if name and not (is_code and len(text[1]) == 1):
                lineno = content.count("\n", 0, text.start()) + 1
                print(
                    f"{relative_path}:{lineno}: '{name.group(0)}' names a key; write "
                    "{key:<id of its action>} and show it with UiKeyedText or KeyText.Fill"
                )
                passed = False
    return passed


def build_test_projects(godot_tests: bool) -> bool:
    """Build what the later stages test, one project after another: they share their obj folders."""
    commands = build_commands("all" if godot_tests else "simulation")
    return all([run_check(*command) for command in commands])


def yielding(*command: str) -> tuple[str, ...]:
    """The command at low priority, where the system has `nice`.

    The gdUnit4 suite's LAN tests hold real connections, which drop when their process gets no CPU
    for a few seconds. Whatever runs beside that suite and watches no clock takes only the CPU it
    leaves.
    """
    return ("nice", "-n", "10", *command) if shutil.which("nice") else command


def suite_command(suite: str) -> tuple[str, ...]:
    return (sys.executable, "tools/run_tests.py", "--suite", suite, "--no-build")


@dataclass(frozen=True)
class Background:
    """A stage running as a process of its own, its output kept until it is done."""

    name: str
    command: tuple[str, ...]
    process: subprocess.Popen[bytes]
    output: IO[bytes]
    started: float


def start_in_background(name: str, command: tuple[str, ...]) -> Background | None:
    print(f"Starting {name}: {' '.join(command)}", flush=True)
    output = tempfile.TemporaryFile()  # noqa: SIM115 - closed by finish_background
    try:
        process = subprocess.Popen(command, cwd=ROOT, stdout=output, stderr=subprocess.STDOUT)
    except OSError as error:
        print(f"Could not run {command[0]}: {error}", file=sys.stderr)
        output.close()
        return None
    return Background(name, command, process, output, time.monotonic())


def finish_background(stage: Background, ended: float) -> bool:
    """Print a finished stage's output in one piece, so parallel stages never interleave."""
    print(f"\n=== {stage.name}: {' '.join(stage.command)} ===", flush=True)
    with stage.output as output:
        output.seek(0)
        sys.stdout.buffer.write(output.read())
    sys.stdout.flush()
    return report(stage.name, ended - stage.started, stage.process.returncode == 0)


def run_concurrently(
    commands: list[tuple[str, tuple[str, ...]]],
    times: list[tuple[str, float, bool]],
    held_back: tuple[str, str] | None = None,
) -> bool:
    """Run the commands at once and report each as it ends; one failing doesn't stop the rest.

    held_back names a stage and the one it waits for: it starts when that one has ended.
    """
    passed = True
    waiting: dict[Future[float], Background] = {}
    with ThreadPoolExecutor(max_workers=max(1, len(commands))) as pool:

        def start(name: str, command: tuple[str, ...]) -> bool:
            stage = start_in_background(name, command)
            if stage is None:
                times.append((name, 0.0, False))
                return False
            waiting[pool.submit(wait_until_done, stage.process)] = stage
            return True

        by_name = dict(commands)
        late, awaited = held_back or ("", "")
        for name, command in commands:
            if name != late or awaited not in by_name:
                passed = start(name, command) and passed
        while waiting:
            for done in wait(waiting, return_when=FIRST_COMPLETED).done:
                stage = waiting.pop(done)
                ended = done.result()
                stage_passed = finish_background(stage, ended)
                times.append((stage.name, ended - stage.started, stage_passed))
                passed = stage_passed and passed
                if stage.name == awaited and late in by_name:
                    passed = start(late, by_name[late]) and passed
    return passed


def wait_until_done(process: subprocess.Popen[bytes]) -> float:
    process.wait()
    return time.monotonic()


def git_env() -> dict[str, str]:
    # A git hook's GIT_DIR would point these commands at the hook's repository instead of ROOT's.
    return {key: value for key, value in os.environ.items() if not key.startswith("GIT_")}


def git(*args: str, env: dict[str, str] | None = None) -> str | None:
    try:
        return subprocess.check_output(
            ["git", *args], cwd=ROOT, env=env or git_env(), text=True, stderr=subprocess.DEVNULL
        ).strip()
    except (OSError, subprocess.CalledProcessError):
        return None


def working_tree_hash() -> str | None:
    """The tree object of the working tree as it stands, untracked (non-ignored) files included."""
    with tempfile.TemporaryDirectory() as temp:
        env = git_env() | {"GIT_INDEX_FILE": str(Path(temp) / "index")}
        if git("rev-parse", "--verify", "-q", "HEAD") is not None:
            if git("read-tree", "HEAD", env=env) is None:
                return None
        if git("add", "-A", env=env) is None:
            return None
        return git("write-tree", env=env)


def stamps_dir() -> Path | None:
    common = git("rev-parse", "--path-format=absolute", "--git-common-dir")
    return Path(common) / STAMPS_DIR if common else None


def write_stamp(tree: str, gates: tuple[str, ...]) -> None:
    folder = stamps_dir()
    if folder is None:
        print("Could not find the git directory; no stamp written.", file=sys.stderr)
        return
    folder.mkdir(parents=True, exist_ok=True)
    stamp = {
        "tree": tree,
        "gates": list(gates),
        "head": git("rev-parse", "HEAD"),
        "checked_at": datetime.now(UTC).isoformat(timespec="seconds"),
    }
    (folder / f"{tree}.json").write_text(json.dumps(stamp, indent=2) + "\n", encoding="utf-8")
    print(f"Stamped tree {tree} as passing: {', '.join(gates)}.", flush=True)


def report_status(rev: str | None) -> int:
    tree = git("rev-parse", f"{rev}^{{tree}}") if rev else working_tree_hash()
    if tree is None:
        print(f"Could not resolve the tree of {rev or 'the working tree'}.", file=sys.stderr)
        return 2
    folder = stamps_dir()
    path = folder / f"{tree}.json" if folder else None
    if path is None or not path.is_file():
        print(f"No passing check.py run on tree {tree} ({rev or 'working tree'}).")
        return 1
    stamp = json.loads(path.read_text(encoding="utf-8"))
    gates = tuple(stamp.get("gates", ()))
    print(f"Tree {tree} passed {', '.join(gates)} at {stamp.get('checked_at')}.")
    if gates != FULL_GATES:
        print("That run skipped gdUnit4, so it is not a full pass.")
        return 1
    return 0


def report(name: str, elapsed: float, passed: bool) -> bool:
    slow = f" SLOW: over {SLOW_STAGE_SECONDS} s" if elapsed > SLOW_STAGE_SECONDS else ""
    print(f"--- {name}: {'passed' if passed else 'FAILED'} in {elapsed:.0f} s{slow}", flush=True)
    return passed


def timed(name: str, stage: Callable[[], bool], times: list[tuple[str, float, bool]]) -> bool:
    started = time.monotonic()
    passed = stage()
    elapsed = time.monotonic() - started
    times.append((name, elapsed, passed))
    return report(name, elapsed, passed)


def print_times(times: list[tuple[str, float, bool]], total: float) -> None:
    print("\nStage times:", flush=True)
    for name, elapsed, passed in times:
        slow = "  SLOW" if elapsed > SLOW_STAGE_SECONDS else ""
        print(f"  {elapsed:6.0f} s  {'ok  ' if passed else 'FAIL'}  {name}{slow}")
    print(f"  {total:6.0f} s  total (the stages after the build overlap)", flush=True)


def main() -> int:
    parser = argparse.ArgumentParser(
        description="Run NexusClash's repository checks and both test suites."
    )
    parser.add_argument(
        "--no-godot-tests",
        action="store_true",
        help="Skip the gdUnit4 suite (the xUnit simulation suite still runs).",
    )
    parser.add_argument(
        "--status",
        nargs="?",
        const="",
        metavar="REV",
        help="Report whether a full run passed on REV's tree (default: the working tree).",
    )
    args = parser.parse_args()
    if args.status is not None:
        return report_status(args.status or None)

    tree_before = working_tree_hash()
    godot_tests = not args.no_godot_tests and bool(os.environ.get("GODOT_BIN", "").strip())
    ensure_venv_gdignore(ROOT)
    relative_paths = list_project_files(*PROJECT_ROOTS)
    projects = find_projects(relative_paths) if relative_paths is not None else None
    stages: list[tuple[str, Callable[[], bool]]] = [
        (
            "line counts",
            lambda: check_line_counts(relative_paths) if relative_paths is not None else False,
        ),
        (
            "naming",
            lambda: check_naming_conventions(projects) if projects is not None else False,
        ),
        (
            "C# standards",
            lambda: check_csharp_standards(projects) if projects is not None else False,
        ),
        (
            "raw input",
            lambda: check_raw_input(relative_paths) if relative_paths is not None else False,
        ),
        (
            "key names",
            lambda: check_key_names(relative_paths) if relative_paths is not None else False,
        ),
        ("shipped numbers", lambda: check_shipped_data(ROOT)),
    ]
    if args.no_godot_tests:
        print("Skipping the gdUnit4 suite (--no-godot-tests).", flush=True)
    elif not godot_tests:
        print("Skipping the gdUnit4 suite: GODOT_BIN is not set.", flush=True)
    started = time.monotonic()
    times: list[tuple[str, float, bool]] = []
    results = [timed(name, stage, times) for name, stage in stages]

    # Built first and only here: the stages below read the same obj and bin folders side by side.
    built = timed("build", lambda: build_test_projects(godot_tests), times)
    parallel: list[tuple[str, tuple[str, ...]]] = [
        ("dotnet format", yielding("dotnet", "format", SOLUTION, "--verify-no-changes")),
        ("ruff", ("ruff", "check", ".")),
    ]
    if (ROOT / "tools/tests").is_dir():
        unittest = (sys.executable, "-m", "unittest", "discover", "-s", "tools/tests")
        parallel.append(("tool tests", unittest))
    if built:
        parallel.append(("simulation suite", yielding(*suite_command("simulation"))))
        if godot_tests:
            parallel.append(("gdUnit4 suite", suite_command("godot")))
    else:
        print("The build failed, so no test suite runs.", file=sys.stderr)
    # Each of these two takes gigabytes, and the simulation suite outlasts both one after the other.
    held_back = ("dotnet format", "gdUnit4 suite")
    results += [built, run_concurrently(parallel, times, held_back)]
    print_times(times, time.monotonic() - started)
    if not all(results):
        return 1
    if tree_before is not None and working_tree_hash() == tree_before:
        write_stamp(tree_before, FULL_GATES if godot_tests else NO_GODOT_GATES)
    else:
        print("The working tree changed during the run; no stamp written.", file=sys.stderr)
    return 0


if __name__ == "__main__":
    sys.exit(main())
