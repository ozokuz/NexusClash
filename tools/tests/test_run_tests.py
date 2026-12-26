"""Tests for tools/run_tests.py."""

from __future__ import annotations

import subprocess
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import run_tests


@unittest.skipIf(sys.platform == "win32", "stops the processes with taskkill there")
class ShardLimitTests(unittest.TestCase):
    def test_a_shard_over_its_limit_is_stopped_with_all_it_started(self) -> None:
        # The shell stands for dotnet and the sleep for the test host, which holds the pipe open.
        with subprocess.Popen(["sh", "-c", "sleep 60; true"], stdout=subprocess.PIPE) as process:
            self.assertEqual(run_tests.wait_for_shard(process, 0.5), "over its time limit")
            assert process.stdout is not None
            self.assertEqual(process.stdout.read(), b"")
        self.assertLess(process.returncode, 0)

    def test_a_shard_is_stopped_once_its_godot_is_gone_and_the_test_host_is_not(self) -> None:
        with self.shard_whose_godot_quits("sleep 60") as process:
            end = run_tests.wait_for_shard(process, 30, gone_limit=0.5, poll=0.1)
        self.assertIn("Godot crashed", str(end))
        self.assertLess(process.returncode, 0)

    def test_a_shard_that_ends_soon_after_its_godot_keeps_its_exit_code(self) -> None:
        with self.shard_whose_godot_quits("sleep 0.5; exit 3") as process:
            self.assertEqual(run_tests.wait_for_shard(process, 30, gone_limit=20, poll=0.1), 3)

    @staticmethod
    def shard_whose_godot_quits(then: str) -> subprocess.Popen[bytes]:
        godot = [sys.executable, "-c", "import time; time.sleep(1)", run_tests.GODOT_RUNNER]
        return subprocess.Popen(["sh", "-c", f'"$@"; {then}', "sh", *godot])


if __name__ == "__main__":
    unittest.main()
