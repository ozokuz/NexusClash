"""Exercise the check CLI in an isolated worktree with test executables on PATH."""

import os
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS_DIR))

import update_shipped_definitions  # noqa: E402

CHECK_SCRIPT = TOOLS_DIR / "check.py"
GODOT_ENV_SCRIPT = TOOLS_DIR / "godot_env.py"
RUN_TESTS_SCRIPT = TOOLS_DIR / "run_tests.py"
SETUP_WORKTREE_SCRIPT = TOOLS_DIR / "setup_worktree.py"
SHIPPED_SCRIPT = TOOLS_DIR / "update_shipped_definitions.py"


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
        shutil.copyfile(RUN_TESTS_SCRIPT, self.root / "tools/run_tests.py")
        shutil.copyfile(SETUP_WORKTREE_SCRIPT, self.root / "tools/setup_worktree.py")
        shutil.copyfile(SHIPPED_SCRIPT, self.root / "tools/update_shipped_definitions.py")
        # Hooks export GIT_DIR and friends; inheriting them would point `git init`
        # at the real repository and mark it bare.
        clean_env = {k: v for k, v in os.environ.items() if not k.startswith("GIT_")}
        subprocess.run(["git", "init", "-q", str(self.root)], check=True, env=clean_env)
        self.bin = Path(temp.name) / "bin"
        self.bin.mkdir()
        self.env = {**clean_env, "PATH": os.pathsep.join((str(self.bin), clean_env["PATH"]))}
        self.env.pop("GODOT_BIN", None)
        self.game = self.root / "src/NexusClash.Game"
        self.game.mkdir(parents=True)
        (self.game / "project.godot").write_text("config_version=5\n", encoding="utf-8")
        self.write_csproj(self.game, "NexusClash", sdk="Godot.NET.Sdk/4.7.2")
        self.stub("dotnet")
        self.stub("ruff")
        self.write_shipped_data()
        ignores = ".godot/\nTestResults/\n__pycache__/\n"
        (self.root / ".gitignore").write_text(ignores, encoding="utf-8")

    def write_shipped_data(self) -> None:
        unit = self.game / "Game/Units/guard.tres"
        rules = self.game / "Game/Match/match_rules.tres"
        self.numbers = self.root / update_shipped_definitions.DATA / "clankers.json"
        for folder in (unit.parent, rules.parent, self.numbers.parent):
            folder.mkdir(parents=True)
        unit.write_text("[resource]\nMaxHp = 10\n", encoding="utf-8")
        reference = '[ext_resource type="Resource" path="res://Game/Units/guard.tres" id="1"]\n'
        rules.write_text(reference, encoding="utf-8")
        self.numbers.write_text("{}\n", encoding="utf-8")
        update_shipped_definitions.write_hashes(self.root)

    def write_csproj(self, project: Path, root_namespace: str | None = None, sdk: str = "") -> None:
        project.mkdir(parents=True, exist_ok=True)
        root = f"<RootNamespace>{root_namespace}</RootNamespace>" if root_namespace else ""
        (project / f"{project.name}.csproj").write_text(
            f'<Project Sdk="{sdk or "Microsoft.NET.Sdk"}">\n'
            f"  <PropertyGroup>{root}</PropertyGroup>\n</Project>\n",
            encoding="utf-8",
        )

    def write_cs(self, path: Path, namespace: str, body: str = "") -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(
            f"namespace {namespace};\n\n"
            + (
                body
                or f"/// <summary>A sample.</summary>\npublic sealed class {path.stem}\n{{\n}}\n"
            ),
            encoding="utf-8",
        )

    def stub(self, name: str, exit_status: int = 0) -> None:
        stub = self.bin / name
        stub.write_text(
            f'#!/bin/sh\nprintf "%s %s in %s\\n" "{name}" "$*" "$PWD"\nexit {exit_status}\n',
            encoding="utf-8",
        )
        stub.chmod(0o755)

    def run_check(self, *args: str) -> subprocess.CompletedProcess[str]:
        return subprocess.run(
            [sys.executable, str(self.check_script), *args],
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
            f"dotnet format NexusClash.slnx --verify-no-changes in {self.root}",
            result.stdout,
        )
        self.assertIn(f"ruff check . in {self.root}", result.stdout)

    def test_runs_the_xunit_suite_and_skips_gdunit4_without_godot(self) -> None:
        result = self.run_check()

        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertIn(
            "dotnet test tests/NexusClash.Simulation.Tests/NexusClash.Simulation.Tests.csproj"
            " --configuration Release --no-build --filter Category!=Soak"
            f" in {self.root}",
            result.stdout,
        )
        self.assertIn("Skipping the gdUnit4 suite: GODOT_BIN is not set.", result.stdout)
        self.assertNotIn("--settings .runsettings", result.stdout)

    def run_tests(self, *args: str) -> subprocess.CompletedProcess[str]:
        return subprocess.run(
            [sys.executable, str(self.root / "tools/run_tests.py"), "--suite", "simulation", *args],
            cwd=self.root.parent,
            env=self.env,
            capture_output=True,
            text=True,
            check=False,
        )

    def test_run_tests_runs_the_soak_tests_only_when_asked(self) -> None:
        simulation = (
            "dotnet test tests/NexusClash.Simulation.Tests/NexusClash.Simulation.Tests.csproj"
            " --configuration Release"
        )

        default = self.run_tests()
        soak_only = self.run_tests("--filter", "Category=Soak")
        everything = self.run_tests("--soak")
        by_name = self.run_tests("--filter", "FullyQualifiedName~Bot")

        for result in (default, soak_only, everything, by_name):
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertIn(f"{simulation} --filter Category!=Soak in", default.stdout)
        self.assertIn(f"{simulation} --filter Category=Soak in", soak_only.stdout)
        self.assertIn(f"{simulation} in", everything.stdout)
        self.assertIn(
            f"{simulation} --filter (FullyQualifiedName~Bot)&Category!=Soak in", by_name.stdout
        )

    def test_runs_both_suites_when_godot_is_available(self) -> None:
        self.stub("godot")
        self.env["GODOT_BIN"] = str(self.bin / "godot")

        result = self.run_check()

        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        # A worktree without a .godot cache is imported before the gdUnit4 suite runs.
        self.assertIn(f"--path {self.game} --import", result.stdout)
        self.assertIn("dotnet test tests/NexusClash.Simulation.Tests/", result.stdout)
        self.assertIn(
            f"dotnet build tests/NexusClash.Game.Tests/NexusClash.Game.Tests.csproj in {self.root}",
            result.stdout,
        )
        passed = re.search(r"All (\d+) gdUnit4 shards passed", result.stdout)
        self.assertIsNotNone(passed)
        self.assertEqual(
            result.stdout.count(
                "dotnet test tests/NexusClash.Game.Tests/NexusClash.Game.Tests.csproj"
                " --settings .runsettings --no-build"
            ),
            2 * int(passed[1]),  # each shard is echoed when started and by the fake dotnet
        )
        # Together they need more memory than a desktop has to spare.
        self.assertLess(
            result.stdout.index("--- gdUnit4 suite: passed in"),
            result.stdout.index("Starting dotnet format:"),
        )

    def test_a_full_pass_stamps_the_tree_for_status(self) -> None:
        self.stub("godot")
        self.env["GODOT_BIN"] = str(self.bin / "godot")
        for project in ("src/NexusClash.Game", "tests/NexusClash.Game.Tests"):
            (self.root / project / ".godot").mkdir(parents=True)

        self.assertEqual(self.run_check("--status").returncode, 1)
        result = self.run_check()

        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertIn("Stamped tree", result.stdout)
        status = self.run_check("--status")
        self.assertEqual(status.returncode, 0, status.stdout)
        self.assertIn("static, xunit, gdunit4", status.stdout)

        (self.game / "Changed.txt").write_text("edit\n", encoding="utf-8")
        self.assertEqual(self.run_check("--status").returncode, 1)

    def test_a_failed_build_fails_the_check_and_runs_no_suite(self) -> None:
        dotnet = '#!/bin/sh\necho "dotnet $*"\n[ "$1" != build ]\n'
        (self.bin / "dotnet").write_text(dotnet, encoding="utf-8")

        result = self.run_check()

        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn("--- build: FAILED in", result.stdout)
        self.assertIn("The build failed, so no test suite runs.", result.stderr)
        self.assertIn("--- dotnet format: passed in", result.stdout)
        self.assertNotIn("dotnet test", result.stdout)
        self.assertNotIn("Stamped tree", result.stdout)

    def test_a_failing_suite_fails_the_check(self) -> None:
        dotnet = '#!/bin/sh\necho "dotnet $*"\n[ "$1" != test ]\n'
        (self.bin / "dotnet").write_text(dotnet, encoding="utf-8")

        result = self.run_check()

        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn("--- simulation suite: FAILED in", result.stdout)
        self.assertNotIn("Stamped tree", result.stdout)

    def test_status_rejects_a_run_without_gdunit4(self) -> None:
        result = self.run_check()

        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        status = self.run_check("--status")
        self.assertEqual(status.returncode, 1, status.stdout)
        self.assertIn("not a full pass", status.stdout)

    def test_a_failing_run_writes_no_stamp_and_reports_stage_times(self) -> None:
        self.stub("ruff", exit_status=1)

        result = self.run_check()

        self.assertEqual(result.returncode, 1)
        self.assertNotIn("Stamped tree", result.stdout)
        self.assertIn("--- ruff: FAILED in", result.stdout)
        self.assertIn("Stage times:", result.stdout)

    def test_no_godot_tests_skips_only_the_gdunit4_suite(self) -> None:
        godot = self.bin / "godot"
        godot.write_text("#!/bin/sh\n", encoding="utf-8")
        self.env["GODOT_BIN"] = str(godot)

        result = self.run_check("--no-godot-tests")

        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertIn("dotnet test tests/NexusClash.Simulation.Tests/", result.stdout)
        self.assertIn("Skipping the gdUnit4 suite (--no-godot-tests).", result.stdout)
        self.assertNotIn("--settings .runsettings", result.stdout)

    def test_creates_venv_gdignore_when_venv_exists(self) -> None:
        venv_dir = self.root / ".venv"
        venv_dir.mkdir()

        result = self.run_check()

        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertTrue((venv_dir / ".gdignore").is_file())

    def test_new_oversized_files_fail_the_check(self) -> None:
        for folder in ("Game", "tests"):
            (self.game / folder).mkdir(exist_ok=True)
            namespace = "NexusClash.Tests" if folder == "tests" else "NexusClash"
            header = f"namespace {namespace};\n"
            (self.game / folder / "Oversized.cs").write_text(header + "// line\n" * 599 + "// last")
            (self.game / folder / "AtLimit.cs").write_text(header + "// line\n" * 599)
        (self.root / ".gitignore").write_text("Generated.cs\n")
        (self.game / "Game/Generated.cs").write_text("// line\n" * 601)
        (self.game / "Game/texture.png").write_bytes(b"\0\n" * 601)

        result = self.run_check()

        self.assertEqual(result.returncode, 1, result.stdout)
        for folder in ("Game", "tests"):
            self.assertIn(f"src/NexusClash.Game/{folder}/Oversized.cs: 601 lines", result.stdout)
        self.assertNotIn("AtLimit.cs", result.stdout)
        self.assertNotIn("Generated.cs", result.stdout)
        self.assertNotIn("texture.png", result.stdout)

    def test_allowlisted_oversized_files_are_reported_without_failing(self) -> None:
        contents = self.check_script.read_text(encoding="utf-8")
        self.check_script.write_text(
            contents.replace(
                "LINE_COUNT_ALLOWLIST: set[str] = {\n",
                "LINE_COUNT_ALLOWLIST: set[str] = {\n"
                '    "src/NexusClash.Game/Game/World/ArenaBuilding.cs",\n',
                1,
            ),
            encoding="utf-8",
        )
        (self.game / "Game/World").mkdir(parents=True, exist_ok=True)
        (self.game / "Game/World/ArenaBuilding.cs").write_text(
            "namespace NexusClash.World;\n" + "// line\n" * 622
        )

        result = self.run_check()

        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertIn(
            "src/NexusClash.Game/Game/World/ArenaBuilding.cs: 623 lines (allowlisted)",
            result.stdout,
        )

    def test_naming_conventions_reject_invalid_folder_and_file_names(self) -> None:
        (self.game / "Game/bad_folder").mkdir(parents=True, exist_ok=True)
        (self.game / "Game/bad_folder/bad_script.cs").write_text("// ok\n")
        (self.game / "Game/bad_folder/BadScene.tscn").write_text("[gd_scene]\n")

        result = self.run_check()

        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn("folder name 'bad_folder' must be PascalCase", result.stdout)
        self.assertIn("bad_script.cs: C# filename must be PascalCase", result.stdout)
        self.assertIn("BadScene.tscn: asset filename must be snake_case", result.stdout)

    def test_plain_projects_need_pascal_case_folders_matching_namespaces(self) -> None:
        simulation = self.root / "src/NexusClash.Simulation"
        self.write_csproj(simulation)
        self.write_cs(simulation / "Combat/Shot.cs", "NexusClash.Simulation.Combat")
        self.write_cs(simulation / "Combat/Wrong.cs", "NexusClash.Simulation.Fighting")
        self.write_cs(simulation / "map_generation/Map.cs", "NexusClash.Simulation.MapGeneration")
        tests = self.root / "tests/NexusClash.Simulation.Tests"
        self.write_csproj(tests)
        self.write_cs(tests / "Combat/ShotTests.cs", "NexusClash.Simulation.Tests.Combat")

        result = self.run_check()

        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn(
            "src/NexusClash.Simulation/map_generation: folder name 'map_generation' "
            "must be PascalCase",
            result.stdout,
        )
        self.assertIn(
            "src/NexusClash.Simulation/Combat/Wrong.cs: namespace 'NexusClash.Simulation.Fighting'"
            " must be 'NexusClash.Simulation.Combat'",
            result.stdout,
        )
        self.assertNotIn("Shot.cs", result.stdout)
        self.assertNotIn("Map.cs", result.stdout)
        self.assertNotIn("ShotTests.cs", result.stdout)

    def test_godot_projects_need_pascal_case_folders_and_game_adds_no_namespace(self) -> None:
        self.write_cs(
            self.game / "Game/World/MapGeneration/Map.cs", "NexusClash.World.MapGeneration"
        )
        self.write_cs(self.game / "Game/World/Wrong.cs", "NexusClash.Game.World")
        self.write_cs(self.game / "Game/fog_of_war/Fog.cs", "NexusClash.FogOfWar")
        tests = self.root / "tests/NexusClash.Game.Tests"
        (tests / "project.godot").parent.mkdir(parents=True)
        (tests / "project.godot").write_text("config_version=5\n", encoding="utf-8")
        self.write_csproj(tests, "NexusClash.Tests", sdk="Godot.NET.Sdk/4.7.2")
        self.write_cs(
            tests / "World/MapGeneration/MapTests.cs", "NexusClash.Tests.World.MapGeneration"
        )
        self.write_cs(tests / "shared/Helper.cs", "NexusClash.Tests.Shared")

        result = self.run_check()

        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn(
            "src/NexusClash.Game/Game/fog_of_war: folder name 'fog_of_war' must be PascalCase",
            result.stdout,
        )
        self.assertIn(
            "tests/NexusClash.Game.Tests/shared: folder name 'shared' must be PascalCase",
            result.stdout,
        )
        self.assertIn(
            "Game/World/Wrong.cs: namespace 'NexusClash.Game.World' must be 'NexusClash.World'",
            result.stdout,
        )
        self.assertNotIn("Map.cs", result.stdout)
        self.assertNotIn("MapTests.cs", result.stdout)

    def test_xml_summaries_are_required_outside_test_projects(self) -> None:
        bare = "public sealed class {0}\n{{\n}}\n"
        simulation = self.root / "src/NexusClash.Simulation"
        self.write_csproj(simulation)
        self.write_cs(simulation / "Match.cs", "NexusClash.Simulation", bare.format("Match"))
        tests = self.root / "tests/NexusClash.Simulation.Tests"
        self.write_csproj(tests)
        self.write_cs(
            tests / "MatchTests.cs", "NexusClash.Simulation.Tests", bare.format("MatchTests")
        )
        game_tests = self.root / "tests/NexusClash.Game.Tests"
        (game_tests / "project.godot").parent.mkdir(parents=True)
        (game_tests / "project.godot").write_text("config_version=5\n", encoding="utf-8")
        self.write_csproj(game_tests, "NexusClash.Tests", sdk="Godot.NET.Sdk/4.7.2")
        self.write_cs(game_tests / "HudTests.cs", "NexusClash.Tests", bare.format("HudTests"))
        self.write_cs(self.game / "tests/Probe.cs", "NexusClash.Tests", bare.format("Probe"))

        result = self.run_check()

        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn("Match.cs:3: type 'Match' is missing an XML <summary>", result.stdout)
        self.assertIn("Probe.cs:3: type 'Probe' is missing an XML <summary>", result.stdout)
        self.assertNotIn("MatchTests", result.stdout)
        self.assertNotIn("HudTests", result.stdout)

    def test_csharp_standards_catch_unsealed_getnode_and_missing_summary(self) -> None:
        (self.game / "Game/Match").mkdir(parents=True, exist_ok=True)
        (self.game / "Game/Match/Sample.cs").write_text(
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

    def test_only_fixed_inputs_are_named_outside_the_table_of_actions(self) -> None:
        (self.game / "Game/Player").mkdir(parents=True, exist_ok=True)
        for name in ("GameActions", "Sample"):
            (self.game / f"Game/Player/{name}.cs").write_text(
                "// Key.A in a comment\n"
                "if (key == Key.Escape || group.Key.Count > 0) { }\n"
                f"var {name} = Key.F3;\n"
                "bool held = click.ShiftPressed;\n",
                encoding="utf-8",
            )

        result = self.run_check()

        self.assertEqual(result.returncode, 1, result.stdout)
        self.assertIn("Sample.cs:3: 'Key.F3' is no fixed input", result.stdout)
        self.assertIn("Sample.cs:4: '.ShiftPressed' is no fixed input", result.stdout)
        self.assertEqual(result.stdout.count("is no fixed input"), 2)

    def test_a_changed_resource_or_an_edited_number_makes_the_shipped_numbers_stale(self) -> None:
        for file in (self.game / "Game/Units/guard.tres", self.numbers):
            with self.subTest(file=file.name):
                before = file.read_text(encoding="utf-8")
                file.write_text(before + "\n", encoding="utf-8")

                result = self.run_check("--no-godot-tests")

                self.assertEqual(result.returncode, 1, result.stdout)
                self.assertIn(f"{file.name}: changed since", result.stdout)
                self.assertIn("uv run tools/update_shipped_definitions.py", result.stdout)
                file.write_text(before, encoding="utf-8")

    def test_external_failures_still_report_the_other_checks(self) -> None:
        (self.game / "Game").mkdir(exist_ok=True)
        (self.game / "Game/arena.tscn").write_text("line\n" * 600)
        for failing_command in ("dotnet", "ruff"):
            with self.subTest(failing_command=failing_command):
                self.stub(failing_command, exit_status=2)

                result = self.run_check()

                self.assertEqual(result.returncode, 1, result.stdout)
                self.assertIn("dotnet format NexusClash.slnx --verify-no-changes", result.stdout)
                self.assertIn(f"ruff check . in {self.root}", result.stdout)
                self.assertIn("Checking the 600-line limit", result.stdout)
                self.stub(failing_command)


if __name__ == "__main__":
    unittest.main()
