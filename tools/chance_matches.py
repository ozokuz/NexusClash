"""What Bots did at Map events, in Glades and among neutral peoples, for `balance.py`."""

from __future__ import annotations

from collections import Counter, defaultdict
from statistics import mean, median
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
    tables = (format_first_event(matches), format_answers(matches), format_parts(matches))
    parts += [text for text in tables if text]
    return "\n\n".join(parts)


def winning_seats(match: Match) -> set[int]:
    seat = match.get("winningSeat")
    if seat is None:
        return set()
    return {seat, seat + 1} if match.get("teams", False) else {seat}


def format_first_event(matches: list[Match]) -> str:
    """How often whoever came first at the first event won the match, beside what luck would
    give and what being ahead by then gave. Only matches that somebody won."""
    rows = []
    for size in (2, 3, 4):
        for teams in (False, True):
            played = [
                match
                for match in matches
                if len(match["sides"]) == size
                and match.get("teams", False) == teams
                and winning_seats(match)
                and any(line["first"] for line in match["offered"].get("events", []))
            ]
            if not played:
                continue
            first_won = leader_won = both = behind = behind_won = 0
            for match in played:
                line = next(line for line in match["offered"]["events"] if line["first"])
                worths = line["worths"]
                leader = worths.index(max(worths)) if any(worths) else None
                won = bool(winning_seats(match) & set(line["first"]))
                first_won += won
                leader_won += leader in winning_seats(match)
                both += leader in line["first"]
                if leader is not None and leader not in line["first"]:
                    behind += 1
                    behind_won += won
            luck = mean(
                len({seat // 2 for seat in firsts}) / 2 if teams else len(firsts) / size
                for match in played
                for firsts in [next(e for e in match["offered"]["events"] if e["first"])["first"]]
            )
            rows.append(
                [
                    "2v2" if teams else {2: "1v1", 3: "ffa3", 4: "ffa4"}[size],
                    str(len(played)),
                    f"{first_won / len(played):.0%}",
                    f"{luck:.0%}",
                    f"{leader_won / len(played):.0%}",
                    f"{both / len(played):.0%}",
                    f"{behind_won}/{behind}",
                ]
            )
    if not rows:
        return ""
    headers = ["First event", "Matches", "Its winner won", "By luck", "Richest at its call won"]
    headers += ["Winner was richest", "Won though not richest"]
    return render_table(headers, rows, right_align=set(range(1, 7)))


def growth_a_minute(match: Match, line: dict[str, Any]) -> list[float]:
    """What each Side grew by a minute between an answer and some minutes later, in Credits."""
    if not line["later"] or not any(line["worths"]):
        return []
    return [(b - a) / 3 for a, b in zip(line["worths"], line["later"], strict=True)]


def format_parts(matches: list[Match]) -> str:
    """What answers brought by the Twist and by the Prize of their Glade, beside what a Side earned
    in a minute then."""
    rows = []
    for part in ("twist", "prize"):
        given: dict[str, list[tuple[Match, dict[str, Any]]]] = defaultdict(list)
        for match in matches:
            for line in match["offered"].get("answers", []):
                if "prize" in line:
                    combined = line["prize"] is not None
                    given[line[part] or ("no Twist" if combined else "whole")].append((match, line))
        for name, lines in sorted(given.items()):
            earned = [each for pair in lines for each in growth_a_minute(*pair)]
            rows.append(
                [
                    part.capitalize(),
                    name,
                    str(len(lines)),
                    f"{median(line['price'] for _, line in lines):.0f}",
                    f"{median(line['gain'] - line['prizeGain'] for _, line in lines):.0f}",
                    f"{median(line['prizeGain'] for _, line in lines):.0f}",
                    f"{median(earned):.0f}" if earned else "",
                ]
            )
    if not rows:
        return ""
    headers = [
        "Part",
        "Id",
        "Answers",
        "Price",
        "Gain without Prize",
        "Prize",
        "A Side earns a minute",
    ]
    return render_table(headers, rows, right_align=set(range(2, 7)))


def format_answers(matches: list[Match]) -> str:
    """For each Choice given in a Glade what it cost and brought, and how much more a Side gained in
    the minutes after it than its rivals did."""
    lines = defaultdict(list)
    for match in matches:
        for line in match["offered"].get("answers", []):
            lines[line["choice"]].append(line)
    rows = []
    for choice, given in sorted(lines.items()):
        ahead = []
        for line in given:
            if line["later"] and any(line["worths"]):
                grown = [b - a for a, b in zip(line["worths"], line["later"], strict=True)]
                rivals = [each for seat, each in enumerate(grown) if seat != line["seat"]]
                ahead.append(grown[line["seat"]] - mean(rivals))
        rows.append(
            [
                choice,
                str(len(given)),
                f"{median(line['second'] for line in given):.0f}",
                f"{mean(line['price'] for line in given):.0f}",
                f"{mean(line['crew'] * line['seconds'] for line in given) / 60:.0f}",
                f"{mean(line['gain'] for line in given):.0f}",
                f"{median(ahead):.0f}" if ahead else "",
            ]
        )
    if not rows:
        return ""
    headers = [
        "Answer",
        "Times",
        "Median s",
        "Price",
        "Crew min",
        "Gain",
        "Ahead of rivals after 3 min",
    ]
    return render_table(headers, rows, right_align=set(range(1, 7)))
