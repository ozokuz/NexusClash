"""Bot matches in a Match mode that is won on the Market, for `balance.py --mode short_economy`:
which to play, and what to report about them."""

from __future__ import annotations

from collections import Counter
from collections.abc import Callable, Iterable
from statistics import mean
from typing import Any

from chance_matches import format_chances
from deal_matches import format_dealings
from profile_sim import render_table

CHARACTERS = ["miller", "shark", "gambler", "gossip"]
FACTIONS = [
    "clankers",
    "elarans",
    "snaggletooths",
    "gorrakai",
    "combhold",
    "cinderhoard",
    "blackquill",
]
WORLDS = ["forest_world", "mineral_planet"]
FORMATS = {"1v1": 2, "ffa3": 3, "ffa4": 4, "2v2": 4}
MOST_WINS = 0.5
"""No character should win more than about this share of a mixed free-for-all batch."""

Match = dict[str, Any]


def plan_business_jobs(
    mode: str,
    formats: list[str],
    seeds: list[int],
    versions: dict[str, list[str]],
    factions: list[str] = FACTIONS,
    worlds: list[str] = WORLDS,
) -> list[Match]:
    """A match for each Format and seed. Characters, Factions and worlds take turns, so that each
    character plays each Seat, and no two in a match are alike while there are enough of them."""
    jobs = []
    for name, changes in versions.items():
        for kind in formats:
            seats = FORMATS[kind]
            for turn, seed in enumerate(seeds):
                # Every full round of Seats the order changes too: who sits next to whom matters.
                step = 1 if turn // len(CHARACTERS) % 2 == 0 else 3
                jobs.append(
                    {
                        "variant": name,
                        "seed": seed,
                        "factions": [
                            factions[(turn * 3 + seat) % len(factions)] for seat in range(seats)
                        ],
                        "characters": [
                            CHARACTERS[(turn + seat * step) % len(CHARACTERS)]
                            for seat in range(seats)
                        ],
                        "set": changes,
                        "mode": mode,
                        "environment": worlds[(turn + turn // len(CHARACTERS)) % len(worlds)],
                        "teams": kind == "2v2",
                    }
                )
    return jobs


def format_of(match: Match) -> str:
    return "2v2" if match["teams"] else ["1v1", "ffa3", "ffa4"][len(match["sides"]) - 2]


def winners(match: Match) -> list[int]:
    """The Seats that won, both of a Team."""
    seat = match["winningSeat"]
    if seat is None:
        return []
    return [seat, seat + 1] if match["teams"] else [seat]


def win_rows(matches: list[Match], key: Callable[[int, dict[str, Any]], str]) -> list[list[str]]:
    """For each value of `key`, how many of the Sides that had it won, and in what share of all
    matches."""
    played: Counter[str] = Counter()
    won: Counter[str] = Counter()
    for match in matches:
        for seat, side in enumerate(match["sides"]):
            played[key(seat, side)] += 1
            won[key(seat, side)] += seat in winners(match)
    return [
        [name, f"{won[name]}/{played[name]}", f"{won[name] / len(matches):.0%}"]
        for name in sorted(played)
    ]


def untraded(matches: Iterable[Match]) -> Counter[str]:
    """For each Good, in how many of the matches nobody traded it."""
    counts: Counter[str] = Counter()
    for match in matches:
        counts.update(good for good, moved in match["moved"].items() if not any(moved))
    return counts


def format_business_report(matches: list[Match]) -> str:
    """How the matches of each version went, by Format and over all free-for-alls."""
    parts = []
    for variant in dict.fromkeys(match["variant"] for match in matches):
        own = [match for match in matches if match["variant"] == variant]
        groups = {
            kind: played
            for kind in FORMATS
            if (played := [match for match in own if format_of(match) == kind])
        }
        rows = []
        for kind, played in groups.items():
            lengths = [match["seconds"] for match in played]
            ends = Counter(match["end"] for match in played)
            first = [m["buyoutSeconds"] for m in played if m["buyoutSeconds"] >= 0]
            sides = [side for match in played for side in match["sides"]]
            rows.append(
                [
                    kind,
                    str(len(played)),
                    str(ends["BoughtOut"]),
                    str(ends["ClosingBell"]),
                    str(len(played) - ends["BoughtOut"] - ends["ClosingBell"]),
                    str(min(lengths)),
                    f"{mean(lengths):.0f}",
                    str(max(lengths)),
                    f"{mean(first):.0f}" if first else "",
                    f"{max(side['longestIdleStake'] for side in sides):.0f}",
                    f"{max(side['longestStuck'] for side in sides):.0f}",
                    f"{mean(match['botMicroseconds'] for match in played):.0f}",
                ]
            )
        headers = ["Format", "Matches", "Buyout", "Bell", "Neither", "Shortest s", "Mean s"]
        headers += ["Longest s", "First buyout s", "Longest stake s", "At limit s", "Bot us/tick"]
        parts.append(f"[{variant}]\n" + render_table(headers, rows, right_align=set(range(1, 12))))
        for kind, played in groups.items():
            table = [
                [title, *row]
                for title, key in (
                    ("Character", lambda _, side: side["character"] or "first"),
                    ("Seat", lambda seat, _: str(seat)),
                    ("Faction", lambda _, side: side["faction"]),
                )
                for row in win_rows(played, key)
            ]
            parts.append(render_table([kind, "", "Won", "Of matches"], table, right_align={2, 3}))
        mixed = [match for kind in ("ffa3", "ffa4") for match in groups.get(kind, [])]
        if mixed:
            rows = win_rows(mixed, lambda _, side: side["character"] or "first")
            for row in rows:
                row.append("too often" if int(row[2][:-1]) > MOST_WINS * 100 else "")
            parts.append(
                render_table(["Free-for-alls", "Won", "Of matches", ""], rows, right_align={1, 2})
            )
        if all("dealings" in side for match in own for side in match["sides"]):
            parts.append(format_dealings(groups))
        if all("chances" in side for match in own for side in match["sides"]):
            parts.append(format_chances(own))
        idle = untraded(own)
        never = [good for good, count in idle.items() if count == len(own)]
        seldom = [f"{g} {c}/{len(own)}" for g, c in idle.most_common() if len(own) > c > 0]
        parts.append(f"Goods never traded: {', '.join(never) or 'none'}")
        parts.append(f"Not traded in some matches: {', '.join(seldom) or 'none'}")
    return "\n\n".join(parts)
