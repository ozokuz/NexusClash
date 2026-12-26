"""What a batch of matches in business says about Schemes, Patents and dividends: how often each was
used, who was found out, and in how many matches they may have decided who won."""

from __future__ import annotations

from collections import Counter
from typing import Any

from profile_sim import render_table

Match = dict[str, Any]


def format_dealings(groups: dict[str, list[Match]]) -> str:
    """A row for each Format, and one for each Scheme over all of them."""
    rows = []
    played: Counter[str] = Counter()
    for kind, matches in groups.items():
        sides = [side["dealings"] for match in matches for side in match["sides"]]
        schemes = sum(sum(side["schemes"].values()) for side in sides)
        for side in sides:
            played.update(side["schemes"])
        by_scheme = sum(match["decision"]["scheme"] is not None for match in matches)
        ahead = sum(match["decision"]["patentsAhead"] > 0 for match in matches)
        rows.append(
            [
                kind,
                f"{schemes / len(sides):.1f}",
                f"{sum(side['exposed'] for side in sides) / max(1, schemes):.0%}",
                f"{by_scheme}/{len(matches)}",
                f"{ahead}/{len(matches)}",
                str(sum(side["brokenByDividends"] for side in sides)),
                f"{sum(side['brokenByDividends'] > 0 for side in sides)}/{len(sides)}",
            ]
        )
    headers = ["Format", "Schemes a Side", "Found out", "Scheme before the end"]
    headers += ["Winner ahead in Patents", "Broken by dividends", "Sides"]
    table = render_table(headers, rows, right_align=set(range(1, 7)))
    return table + "\n\nSchemes played: " + ", ".join(f"{s} {n}" for s, n in played.most_common())
