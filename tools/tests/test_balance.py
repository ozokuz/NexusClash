"""Unit tests for what tools/balance.py plays and how it counts the results."""

from __future__ import annotations

import sys
import unittest
from pathlib import Path
from typing import Any

TOOLS_DIR = Path(__file__).resolve().parents[1]
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import balance  # noqa: E402
import business_matches  # noqa: E402
import patent_matches  # noqa: E402


def match(winning_seat: int | None, *factions: str, seconds: int = 600) -> dict[str, Any]:
    sides = [
        {"faction": faction, "heroes": ["boss"], "casts": {"kick": 2}, "orders": {"Move": 3}}
        for faction in factions
    ]
    return {
        "variant": "now",
        "seed": 7,
        "winningSeat": winning_seat,
        "seconds": seconds,
        "sides": sides,
    }


class PlanTests(unittest.TestCase):
    def test_every_version_plays_each_opponent_from_both_seats(self) -> None:
        jobs = balance.plan_jobs("x", ["clankers"], [1, 2], {"a": [], "b": ["units.y.MaxHp=1"]})

        self.assertEqual(8, len(jobs))
        self.assertEqual(4, sum(job["factions"] == ["x", "clankers"] for job in jobs))
        self.assertEqual({"units.y.MaxHp=1"}, {s for job in jobs for s in job["set"]})

    def test_the_mirror_match_and_those_of_three_take_fewer_seeds(self) -> None:
        jobs = balance.plan_jobs("x", ["self", "all", "y+z"], balance.SEEDS, {"a": []})

        line_ups = [tuple(job["factions"]) for job in jobs]
        self.assertEqual(4, line_ups.count(("x", "x")))
        self.assertEqual(3, line_ups.count(("x", "clankers", "elarans")))
        self.assertEqual(3, line_ups.count(("x", "y", "z")))

    def test_a_version_has_the_shared_changes_and_its_own(self) -> None:
        self.assertEqual({"now": ["a=1"]}, balance.parse_variants([], ["a=1"]))
        self.assertEqual(
            {"dear": ["a=1", "b=2", "c=3"]}, balance.parse_variants(["dear=b=2; c=3"], ["a=1"])
        )


class ReportTests(unittest.TestCase):
    def test_wins_are_counted_by_seat_and_a_match_without_a_winner_is_named(self) -> None:
        report = balance.format_report(
            [
                match(0, "x", "clankers", seconds=400),
                match(0, "clankers", "x"),
                match(None, "clankers", "x", seconds=3600),
                match(1, "x", "clankers"),
            ],
            "x",
        )

        row = report.splitlines()[2].split()
        self.assertEqual(["now", "clankers", "1/2", "0/2", "1/4", "(25%)", "outside"], row[:7])
        self.assertEqual(["400", "1300", "3600", "1"], row[7:])
        self.assertIn("No winner: now, seed 7, clankers / x", report)

    def test_a_mirror_match_has_no_win_rate(self) -> None:
        row = balance.format_report([match(1, "x", "x")], "x").splitlines()[2]

        self.assertEqual(["now", "itself", "0/1", "1/1", "600", "600", "600", "0"], row.split())

    def test_what_the_bot_did_counts_only_its_own_side(self) -> None:
        play = balance.format_play([match(0, "x", "clankers"), match(1, "x", "clankers")], "x")

        self.assertIn("boss won 1/2", play)
        self.assertIn("kick 4", play)


class BusinessTests(unittest.TestCase):
    def test_every_character_plays_every_seat_of_a_free_for_all(self) -> None:
        jobs = business_matches.plan_business_jobs(
            "short_economy", ["ffa4"], [1, 2, 3, 4], {"a": []}
        )

        for seat in range(4):
            self.assertEqual(
                set(business_matches.CHARACTERS), {job["characters"][seat] for job in jobs}
            )

    def test_the_report_counts_both_partners_and_names_goods_nobody_traded(self) -> None:
        sides = [
            {
                "faction": "x",
                "character": character,
                "longestIdleStake": 1.0,
                "longestStuck": 0,
            }
            for character in business_matches.CHARACTERS
        ]
        for side in sides:
            side["dealings"] = {"schemes": {}, "exposed": 0, "patents": [], "brokenByDividends": 0}
        sides[0]["dealings"].update(
            schemes={"strike": 3, "open_day": 1}, exposed=1, brokenByDividends=2
        )
        played = {
            "variant": "now",
            "teams": True,
            "winningSeat": 2,
            "seconds": 900,
            "end": "BoughtOut",
            "buyoutSeconds": 800.0,
            "moved": {"ore": [5, 0], "fizz": [0, 0]},
            "botMicroseconds": 50.0,
            "decision": {"scheme": "strike", "patentsAhead": 0},
            "sides": sides,
        }

        self.assertEqual([2, 3], business_matches.winners(played))
        report = business_matches.format_business_report([played])
        self.assertIn("Goods never traded: fizz\n", report)
        self.assertRegex(report, r"2v2 +1\.0 +25% +1/1 +0/1 +2 +1/4")
        self.assertIn("Schemes played: strike 3, open_day 1", report)


class PatentTests(unittest.TestCase):
    def test_a_patent_is_judged_by_the_same_match_without_it(self) -> None:
        def match(patent: str | None, worths: list[int]) -> dict[str, Any]:
            paid = [0] * 7 + ([30, 20, 900] if patent else [10, 0, 0])
            sides = [
                {"faction": "a", "worths": worths, "dividends": paid},
                {"faction": "b", "worths": [0] * 8, "dividends": []},
            ]
            return {
                "variant": "now",
                "seed": 1,
                "teams": False,
                "winningSeat": 0 if patent else 1,
                "buyoutSeconds": 480.0 if patent else -1.0,
                "sides": sides,
                "patent": patent,
                "patentSeat": 0,
                "patentMinute": 5,
            }

        jobs = patent_matches.plan_patent_jobs([{"seed": 1, "factions": ["a", "b"]}], ["post"])
        self.assertEqual(
            [None, 0, 1], [job.get("patentSeat") for job in jobs], "once plain, once each Seat"
        )

        played = [match(None, [100] * 10), match("post", [900] * 6 + [300, 400, 500, 9999])]
        self.assertEqual(300, patent_matches.gain_of(played[1], played[0]))
        report = patent_matches.format_patent_report(played, 200)
        self.assertRegex(report, r"post +all +1 +300 +0 +1 +0 +50 +10 +0 +0 +NO")


if __name__ == "__main__":
    unittest.main()
