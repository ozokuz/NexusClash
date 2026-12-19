"""Exercise the check CLI in an isolated worktree with test executables on PATH."""

import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parents[1]
CHECK_SCRIPT = TOOLS_DIR / "check.py"
GODOT_ENV_SCRIPT = TOOLS_DIR / "godot_env.py"


@unittest.skipUnless(os.name == "posix", "Executable fixtures use POSIX shell scripts")
class CheckCliTests(unittest.TestCase):
    def setUp(self) -> None:
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name) / "repo"
        self.root.mkdir()
        (self.root / "tools").mkdir()
        self.check_script = self.root / "tools/check.py"
        shutil.copyfile(CHECK_SCRIPT, self.check_script)
        shutil.copyfile(GODOT_ENV_SCRIPT, self.root / "tools/godot_env.py")
        subprocess.run(["git", "init", "-q", str(self.root)], check=True)
        self.bin = Path(temp.name) / "bin"
        self.bin.mkdir()
        self.env = {**os.environ, "PATH": os.pathsep.join((str(self.bin), os.environ["PATH"]))}
        self.stub("dotnet")
        self.stub("ruff")

    def stub(self, name: str, exit_status: int = 0) -> None:
        stub = self.bin / name
        stub.write_text(
            f'#!/bin/sh\nprintf "%s %s in %s\\n" "{name}" "$*" "$PWD"\nexit {exit_status}\n',
            encoding="utf-8",
        )
        stub.chmod(0o755)

    def run_check(self) -> subprocess.CompletedProcess[str]:
        return subprocess.run(
            [sys.executable, str(self.check_script)],
            cwd=self.root.parent,
            env=self.env,
            capture_output=True,
            text=True,
            check=False,
        )

    def test_runs_formatter_and_linter_from_the_repository_root(self) -> None:
        result = self.run_check()

        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn(
            f"dotnet format NexusClash.sln --verify-no-changes in {self.root}", result.stdout
        )
        self.assertIn(f"ruff check . in {self.root}", result.stdout)

    def test_creates_venv_gdignore_when_venv_exists(self) -> None:
        venv_dir = self.root / ".venv"
        venv_dir.mkdir()

        result = self.run_check()

        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertTrue((venv_dir / ".gdignore").is_file())

    def test_new_oversized_files_fail_the_check(self) -> None:
        for folder in ("game", "tests"):
            (self.root / folder).mkdir()
            (self.root / folder / "Oversized.cs").write_text("// line\n" * 600 + "// last")
            (self.root / folder / "AtLimit.cs").write_text("// line\n" * 600)
        (self.root / ".gitignore").write_text("Generated.cs\n")
        (self.root / "game/Generated.cs").write_text("// line\n" * 601)
        (self.root / "game/texture.png").write_bytes(b"\0\n" * 601)

        result = self.run_check()

        self.assertEqual(result.returncode, 1, result.stdout)
        for folder in ("game", "tests"):
            self.assertIn(f"{folder}/Oversized.cs: 601 lines", result.stdout)
        self.assertNotIn("AtLimit.cs", result.stdout)
        self.assertNotIn("Generated.cs", result.stdout)
        self.assertNotIn("texture.png", result.stdout)

    def test_allowlisted_oversized_files_are_reported_without_failing(self) -> None:
        contents = self.check_script.read_text(encoding="utf-8")
        self.check_script.write_text(
            contents.replace(
                "LINE_COUNT_ALLOWLIST: set[str] = set()",
                'LINE_COUNT_ALLOWLIST: set[str] = {"game/world/ArenaBuilding.cs"}',
            ),
            encoding="utf-8",
        )
        (self.root / "game/world").mkdir(parents=True)
        (self.root / "game/world/ArenaBuilding.cs").write_text("// line\n" * 623)

        result = self.run_check()

        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertIn("game/world/ArenaBuilding.cs: 623 lines (allowlisted)", result.stdout)

    def test_naming_conventions_reject_invalid_folder_and_file_names(self) -> None:
        (self.root / "game/BadFolder").mkdir(parents=True)
        (self.root / "game/BadFolder/bad_script.cs").write_text("// ok\n")
        (self.root / "game/BadFolder/BadScene.tscn").write_text("[gd_scene]\n")

        result = self.run_check()

        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn("folder name 'BadFolder' must be snake_case", result.stdout)
        self.assertIn("bad_script.cs: C# filename must be PascalCase", result.stdout)
        self.assertIn("BadScene.tscn: asset filename must be snake_case", result.stdout)

    def test_csharp_standards_catch_unsealed_getnode_and_missing_summary(self) -> None:
        (self.root / "game/match").mkdir(parents=True)
        (self.root / "game/match/Sample.cs").write_text(
            "public class Sample\n"
            "{\n"
            '    public void Run() { GetNode("Child/Path"); GetNode("%OkUnique"); }\n'
            "}\n",
            encoding="utf-8",
        )

        result = self.run_check()

        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn("class 'Sample' must be sealed", result.stdout)
        self.assertIn("avoid string path 'Child/Path' in GetNode", result.stdout)
        self.assertNotIn("%OkUnique", result.stdout)
        self.assertIn("type 'Sample' is missing an XML <summary>", result.stdout)

    def test_external_failures_still_report_the_other_checks(self) -> None:
        (self.root / "game").mkdir()
        (self.root / "game/arena.tscn").write_text("line\n" * 600)
        for failing_command in ("dotnet", "ruff"):
            with self.subTest(failing_command=failing_command):
                self.stub(failing_command, exit_status=2)

                result = self.run_check()

                self.assertEqual(result.returncode, 1, result.stdout)
                self.assertIn("dotnet format NexusClash.sln --verify-no-changes", result.stdout)
                self.assertIn(f"ruff check . in {self.root}", result.stdout)
                self.assertIn("Checking the 600-line limit", result.stdout)
                self.stub(failing_command)


if __name__ == "__main__":
    unittest.main()
