"""Checks what tools/list_glades.py asks the profiler for."""

from __future__ import annotations

import sys
import unittest
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parents[1]
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import list_glades  # noqa: E402


class ListGladesTests(unittest.TestCase):
    def test_a_match_is_asked_for_by_its_seeds_and_many_only_by_their_number(self) -> None:
        one = list_glades.parse(["--map-seed", "7", "--event-seed", "5", "--factions", "a,b"])
        self.assertEqual(
            list_glades.profiler_args(one),
            ["glades", "long_combined", "forest_world", "OneVsOne", "7", "5", "a,b"],
        )
        many = list_glades.parse(["--mode", "short_economy", "--matches", "0"])
        self.assertEqual(list_glades.profiler_args(many), ["glade-kinds", "short_economy", "0"])


if __name__ == "__main__":
    unittest.main()
