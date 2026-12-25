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
            self.assertIsNone(run_tests.wait_for_shard(process, 0.5))
            assert process.stdout is not None
            self.assertEqual(process.stdout.read(), b"")
        self.assertLess(process.returncode, 0)


if __name__ == "__main__":
    unittest.main()
