"""What a Patent is worth to each Faction, for `balance.py --mode short_economy --patents ...`: the
same matches with and without one Side being given it, and how much more it was worth with it.
Neither has any auctions, so that this is what that one Patent does by itself."""

from __future__ import annotations

from collections import defaultdict
from statistics import mean, stdev
from typing import Any

from business_matches import winners
from profile_sim import render_table

FACTIONS_NEEDED = 2
"""For how many Factions a Patent has to be worth its price."""

Match = dict[str, Any]


def plan_patent_jobs(jobs: list[Match], patents: list[str]) -> list[Match]:
    """Every match without auctions, then once more for each Patent and each Seat that gets it."""
    given = [{}] + [{"patent": p, "patentSeat": seat} for p in patents for seat in range(4)]
    return [
        job | {"noAuctions": True} | gift
        for gift in given
        for job in jobs
        if gift.get("patentSeat", 0) < len(job["factions"])
    ]


def _compared(match: Match, without: Match) -> slice:
    """The minutes from when the Side got the Patent until somebody was bought out in either match.
    What a buyout brings would drown everything else."""
    bought = [m["buyoutSeconds"] // 60 for m in (match, without) if m["buyoutSeconds"] >= 0]
    return slice(match["patentMinute"] + 1, int(min(bought)) + 1 if bought else None)


def gain_of(match: Match, without: Match) -> float:
    """How much more the Side with the Patent was worth than in the same match without it, on
    average over the minutes the two are compared for."""
    seat = match["patentSeat"]
    pairs = zip(match["sides"][seat]["worths"], without["sides"][seat]["worths"], strict=False)
    gains = [mine - before for mine, before in list(pairs)[_compared(match, without)]]
    return mean(gains) if gains else 0.0


def _bills(match: Match, seat: int, minutes: slice) -> tuple[int, bool]:
    """What the Side paid in dividends in those minutes, a part of its sales, and whether its Worth
    fell below nothing."""
    side = match["sides"][seat]
    return sum(side["dividends"][minutes]), any(worth < 0 for worth in side["worths"][minutes])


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
            "Dividends",
            "Without",
            "Broke",
            "Without",
            "Worth it",
        ]
        parts.append(
            f"[{variant}] worth it: gains more than {price} on average\n"
            + render_table(headers, rows, right_align=set(range(2, 11)))
        )
    return "\n\n".join(parts)


def _key(match: Match) -> tuple[Any, ...]:
    return (match["seed"], match["teams"], *(side["faction"] for side in match["sides"]))


def _row(patent: str, faction: str, played: list[Match], plain: dict[Any, Match]) -> list[str]:
    gains = [gain_of(match, plain[_key(match)]) for match in played]
    error = stdev(gains) / len(gains) ** 0.5 if len(gains) > 1 else 0.0
    won = sum(match["patentSeat"] in winners(match) for match in played)
    without = sum(match["patentSeat"] in winners(plain[_key(match)]) for match in played)
    bills = []
    for match in played:
        before = plain[_key(match)]
        minutes = _compared(match, before)
        seat = match["patentSeat"]
        bills.append((*_bills(match, seat, minutes), *_bills(before, seat, minutes)))
    paid, broke, paid_without, broke_without = zip(*bills, strict=True)
    return [
        patent,
        faction,
        str(len(played)),
        f"{mean(gains):.0f}",
        f"{error:.0f}",
        str(won),
        str(without),
        f"{mean(paid):.0f}",
        f"{mean(paid_without):.0f}",
        str(sum(broke)),
        str(sum(broke_without)),
    ]
