"""What Bots did at Map events, in Glades and among neutral peoples, for `balance.py`."""

from __future__ import annotations

from collections import Counter
from typing import Any

from profile_sim import render_table

Match = dict[str, Any]


def total(sides: list[dict[str, Any]], name: str) -> Counter[str]:
    counts: Counter[str] = Counter()
    for side in sides:
        counts.update(side["chances"][name])
    return counts


def format_chances(matches: list[Match]) -> str:
    """For each event how often it came, was left alone, answered and won, then the same for each
    kind of Bot, and what was answered in Glades."""
    sides = [side for match in matches for side in match["sides"]]
    closed: Counter[str] = Counter()
    seen: Counter[str] = Counter()
    for match in matches:
        closed.update(match["offered"]["closed"])
        for name, count in match["offered"]["closed"].items():
            seen[name] += count * len(match["sides"])
    if not closed and not any(match["offered"]["glades"] for match in matches):
        return "No Map events and no Glades."
    went, won = total(sides, "went"), total(sides, "won")
    parts = [
        render_table(
            ["Map event", "Closed", "Sides there", "Went", "Came first"],
            [[n, str(closed[n]), str(seen[n]), str(went[n]), str(won[n])] for n in sorted(closed)],
            right_align={1, 2, 3, 4},
        )
    ]
    rows = []
    for name in sorted({side["character"] or "first" for side in sides}):
        own = [side for side in sides if (side["character"] or "first") == name]
        chances = [side["chances"] for side in own]
        offered = sum(
            sum(match["offered"]["closed"].values())
            for match in matches
            for side in match["sides"]
            if (side["character"] or "first") == name
        )
        rows.append(
            [
                name,
                str(len(own)),
                str(offered),
                str(sum(total(own, "went").values())),
                str(sum(total(own, "won").values())),
                f"{sum(each['paid'] for each in chances) / len(own):.0f}",
                f"{sum(each['opened'] for each in chances) / len(own):.1f}",
                f"{sum(total(own, 'answered').values()) / len(own):.1f}",
                f"{sum(each['renown'] for each in chances) / len(own):.1f}",
                f"{sum(each['flags'] for each in chances) / len(own):.1f}",
            ]
        )
    headers = ["Kind of Bot", "Sides", "Events", "Went", "First", "Paid each", "Glades opened"]
    headers += ["Answered", "Renown", "Flags"]
    parts.append(render_table(headers, rows, right_align=set(range(1, 10))))
    glades = total(sides, "answered")
    parts.append(
        "Glades: "
        + (f"{sum(match['offered']['called'] for match in matches)} called, answers: ")
        + (", ".join(f"{name} {count}" for name, count in glades.most_common()) or "none")
    )
    orders = total(sides, "orders")
    parts.append("Orders: " + (", ".join(f"{n} {c}" for n, c in orders.most_common()) or "none"))
    return "\n\n".join(parts)
