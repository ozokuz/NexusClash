"""Checks what tools/chance_matches.py counts for tools/balance.py."""

from __future__ import annotations

import sys
import unittest
from pathlib import Path
from typing import Any

TOOLS_DIR = Path(__file__).resolve().parents[1]
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import chance_matches  # noqa: E402


def side(character: str, went: int, won: int, answered: int = 0) -> dict[str, Any]:
    chances = {
        "went": {"long_barge": went} if went else {},
        "won": {"long_barge": won} if won else {},
        "answered": {"run": answered} if answered else {},
        "orders": {},
        "paid": 10 * went,
        "opened": answered,
        "renown": 0,
        "flags": 0,
    }
    return {"character": character, "chances": chances}


def match(*sides: dict[str, Any], closed: int, glades: int = 0) -> dict[str, Any]:
    offered = {"closed": {"long_barge": closed} if closed else {}, "glades": glades, "called": 1}
    return {"sides": list(sides), "offered": offered}


def row(text: str, name: str) -> list[str]:
    return next(line.split() for line in text.splitlines() if line.split()[:1] == [name])


class ChancesTests(unittest.TestCase):
    def test_counts_events_for_each_side_that_saw_them_and_each_kind_of_bot(self) -> None:
        text = chance_matches.format_chances(
            [
                match(side("bold", 2, 1), side("shy", 0, 0), closed=2),
                match(side("bold", 1, 1, answered=3), side("bold", 1, 0), closed=1),
            ]
        )
        self.assertEqual(row(text, "long_barge"), ["long_barge", "3", "6", "4", "2"])
        self.assertEqual(row(text, "bold")[:5], ["bold", "3", "4", "4", "2"])
        self.assertEqual(row(text, "shy")[:5], ["shy", "1", "2", "0", "0"])
        self.assertIn("Glades: 2 called, answers: run 3", text)

    def test_says_so_when_a_mode_has_neither(self) -> None:
        text = chance_matches.format_chances([match(side("bold", 0, 0), closed=0)])
        self.assertEqual(text, "No Map events and no Glades.")


if __name__ == "__main__":
    unittest.main()
