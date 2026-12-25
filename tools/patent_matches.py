"""What a Patent is worth to each Faction, for `balance.py --mode short_economy --patents ...`: the
same matches with and without one Side being given it, and how much more it was worth with it."""

from __future__ import annotations

from collections import defaultdict
from statistics import mean, stdev
from typing import Any

from business_matches import winners
from profile_sim import render_table

GIVEN_AT_MINUTE = 5
"""When the first auction is, and so the Patent is given (BusinessMatches.cs)."""
FACTIONS_NEEDED = 2
"""For how many Factions a Patent has to be worth its price."""

Match = dict[str, Any]


def plan_patent_jobs(jobs: list[Match], patents: list[str]) -> list[Match]:
    """Every match as it is, then once for each Patent and each Seat that gets it."""
    given = [{}] + [{"patent": p, "patentSeat": seat} for p in patents for seat in range(4)]
    return [
        job | gift
        for gift in given
        for job in jobs
        if gift.get("patentSeat", 0) < len(job["factions"])
    ]


def gain_of(match: Match, without: Match) -> float:
    """How much more the Side with the Patent was worth than in the same match without it, on
    average over the minutes from when it got it until somebody was bought out in either of them, or
    it ended. What a buyout brings would drown everything else."""
    seat = match["patentSeat"]
    pairs = zip(match["sides"][seat]["worths"], without["sides"][seat]["worths"], strict=False)
    bought = [m["buyoutSeconds"] // 60 for m in (match, without) if m["buyoutSeconds"] >= 0]
    last = int(min(bought)) + 1 if bought else None
    gains = [mine - before for mine, before in list(pairs)[GIVEN_AT_MINUTE + 1 : last]]
    return mean(gains) if gains else 0.0


def format_patent_report(matches: list[Match], price: int) -> str:
    """For each Patent and Faction, what it gained the Side that had it, and for how many Factions
    that is more than `price`."""
    parts = []
    for variant in dict.fromkeys(match["variant"] for match in matches):
        own = [match for match in matches if match["variant"] == variant]
        plain = {_key(match): match for match in own if match["patent"] is None}
        rows = []
        for patent in dict.fromkeys(match["patent"] for match in own if match["patent"]):
            played = [match for match in own if match["patent"] == patent]
            by_faction = defaultdict(list)
            for match in played:
                by_faction[match["sides"][match["patentSeat"]]["faction"]].append(match)
            everybody = [_row(patent, "all", played, plain)]
            each = [_row("", faction, some, plain) for faction, some in sorted(by_faction.items())]
            worth_it = sum(int(row[3]) > price for row in each)
            everybody[0].append("yes" if worth_it >= FACTIONS_NEEDED else "NO")
            rows += everybody + [[*row, "yes" if int(row[3]) > price else ""] for row in each]
        headers = [
            "Patent",
            "Faction",
            "Matches",
            "Worth gained",
            "+-",
            "Won",
            "Without",
            "Worth it",
        ]
        parts.append(
            f"[{variant}] worth it: gains more than {price} on average\n"
            + render_table(headers, rows, right_align=set(range(2, 7)))
        )
    return "\n\n".join(parts)


def _key(match: Match) -> tuple[Any, ...]:
    return (match["seed"], match["teams"], *(side["faction"] for side in match["sides"]))


def _row(patent: str, faction: str, played: list[Match], plain: dict[Any, Match]) -> list[str]:
    gains = [gain_of(match, plain[_key(match)]) for match in played]
    error = stdev(gains) / len(gains) ** 0.5 if len(gains) > 1 else 0.0
    won = sum(match["patentSeat"] in winners(match) for match in played)
    without = sum(match["patentSeat"] in winners(plain[_key(match)]) for match in played)
    return [
        patent,
        faction,
        str(len(played)),
        f"{mean(gains):.0f}",
        f"{error:.0f}",
        str(won),
        str(without),
    ]
