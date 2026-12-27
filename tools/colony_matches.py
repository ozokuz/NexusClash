"""Bot matches in a Match mode of colonies, whose Bots have levels, for
`balance.py --mode long_combined`: which to play, and what to report about them."""

from __future__ import annotations

from collections import Counter
from statistics import mean
from typing import Any

from business_matches import FACTIONS, FORMATS, WORLDS, format_of, win_rows
from chance_matches import format_chances
from profile_sim import render_table

MODES = {"long_combined"}
LEVELS = ["easy", "normal", "hard"]

Match = dict[str, Any]


def plan_colony_jobs(
    mode: str, formats: list[str], seeds: list[int], versions: dict[str, list[str]]
) -> list[Match]:
    """A match for each Format and seed. Levels, Factions and worlds take turns, so that each level
    plays each Seat."""
    return [
        {
            "variant": name,
            "seed": seed,
            "factions": [FACTIONS[(turn * 3 + seat) % len(FACTIONS)] for seat in range(seats)],
            "characters": [
                LEVELS[(turn + seat * (1 + turn // 3 % 2)) % len(LEVELS)] for seat in range(seats)
            ],
            "set": changes,
            "mode": mode,
            "environment": WORLDS[turn // 2 % len(WORLDS)],
            "teams": kind == "2v2",
        }
        for name, changes in versions.items()
        for kind in formats
        for seats in [FORMATS[kind]]
        for turn, seed in enumerate(seeds)
    ]


def format_colony_report(matches: list[Match]) -> str:
    """How the matches of each version went, by Format, who won, and what the Bots did at events, in
    Glades and among peoples."""
    parts = []
    for variant in dict.fromkeys(match["variant"] for match in matches):
        own = [match for match in matches if match["variant"] == variant]
        rows = []
        for kind in FORMATS:
            played = [match for match in own if format_of(match) == kind]
            if not played:
                continue
            lengths = [match["seconds"] for match in played]
            ends = Counter(match["end"] for match in played)
            tiers = [side["tier"] for match in played for side in match["sides"]]
            rows.append(
                [
                    kind,
                    str(len(played)),
                    f"{mean(lengths):.0f}",
                    f"{min(lengths)}-{max(lengths)}",
                    ", ".join(f"{end} {count}" for end, count in ends.most_common()),
                    f"{mean(tiers):.1f}",
                    f"{mean(match['botMicroseconds'] for match in played):.0f}",
                ]
            )
        headers = ["Format", "Matches", "Mean s", "Range s", "Ends", "Tier", "Bot us/tick"]
        parts.append(f"[{variant}]\n" + render_table(headers, rows, right_align={1, 2, 3, 5, 6}))
        parts.append(
            render_table(
                ["Level", "Won", "Of all"],
                win_rows(own, lambda _, side: side["character"]),
                right_align={1, 2},
            )
        )
        parts.append(format_chances(own))
        refused = sum(
            (Counter(side["refused"]) for match in own for side in match["sides"]), Counter()
        )
        if refused:
            parts.append("Refused: " + ", ".join(f"{n} {c}" for n, c in refused.most_common(12)))
    return "\n\n".join(parts)
