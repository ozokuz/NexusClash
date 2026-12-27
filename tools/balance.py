"""Play Bot matches of one Faction and print its win rates, so its numbers can be tuned.

By default the Faction plays the Clankers and the Elarans on 10 Map seeds from both Seats, four
matches of itself, and three of all three together. Matches run in parallel in one Release process.

Usage:
  uv run tools/balance.py snaggletooths
  uv run tools/balance.py snaggletooths --against elarans --seeds 4242,7,31,12
  uv run tools/balance.py snaggletooths --against self --environment mineral_planet
  uv run tools/balance.py snaggletooths --set units.boomer.Weapon.Damage=25
  uv run tools/balance.py snaggletooths --variant "a=bot.PileWorkers=1" --variant "b=..."
  uwuki-run --pull build/balance uv run tools/balance.py snaggletooths --jobs 4
  uv run tools/balance.py --mode short_economy --formats ffa3,ffa4 --seeds 1-24

`--set` changes a number for every match and `--variant NAME=CHANGE[;CHANGE...]` adds a version to
compare, without editing or building anything. A change is <kind>.<id>.<value>=<number>, with goods,
units, buildings, recipes, factions or bot as kind; the rules are in DefinitionOverrides.cs in
tests/NexusClash.Simulation.Tests/Shared/. The numbers are those of the .tres files: put the final
ones there and run `uv run tools/update_shipped_definitions.py`.

With `--mode` the Bots play a Match mode that is won on the Market instead, each with a character of
its own, one match for each Format and seed (business_matches.py). The report says how long the
matches took and how they ended, who won by character, Seat and Faction, and which Goods nobody
traded. A change to such a mode starts with modes.<id>, such as
modes.short_economy.BusinessBot.Characters.shark.AttackFromSeconds=600.

`--mode long_combined` plays colonies, whose Bots have levels in place of characters, and reports
how matches ended and what the Bots did at Map events, in Glades and among neutral peoples
(colony_matches.py, chance_matches.py). A match nobody won after 60 minutes is given up.

`--patents ID,...` plays each of those matches again for each Patent and Seat, with that Side given
the Patent when the first auction would be, and says how much more it was worth with it
(patent_matches.py). There are no auctions in these matches, so nobody has any other Patent. Bots
make no use of Folding Walls.

Every match is written to build/balance/<name>.jsonl. `--report FILE...` prints such files again, so
matches played in parts, or on two machines, make one table.
"""

from __future__ import annotations

import argparse
import json
import subprocess
import sys
import tempfile
from collections import Counter
from pathlib import Path
from statistics import mean
from typing import Any

from business_matches import FORMATS, format_business_report, plan_business_jobs
from colony_matches import MODES as COLONY_MODES
from colony_matches import format_colony_report, plan_colony_jobs
from patent_matches import format_patent_report, plan_patent_jobs
from profile_sim import PROFILER_PROJECT, ROOT, build_profiler, render_table

SEEDS = [4242, 7, 31, 12, 101, 202, 303, 404, 505, 606]
"""The Map seeds of the win rates in docs and PRs, as in BotDuels.cs."""
FRESH_SEEDS = list(range(1001, 1011))
"""Seeds nobody tuned on, for `--fresh`: a win rate that holds only on SEEDS is luck."""
REFERENCES = ["clankers", "elarans"]
MIRROR_SEEDS = 4
ALL_SEEDS = 3
BAND = (0.30, 0.70)
DLL = "src/NexusClash.Profiler/bin/Release/net10.0/NexusClash.Profiler.dll"

Match = dict[str, Any]


def parse_variants(variants: list[str], shared: list[str]) -> dict[str, list[str]]:
    """Each version's name and its changes; without any, the one named `now`."""
    versions: dict[str, list[str]] = {}
    for variant in variants:
        name, _, changes = variant.partition("=")
        versions[name] = shared + [
            change.strip() for change in changes.split(";") if change.strip()
        ]
    return versions or {"now": shared}


def plan_jobs(
    faction: str,
    opponents: list[str],
    seeds: list[int],
    versions: dict[str, list[str]],
    full: bool = False,
) -> list[Match]:
    """Every match to play. `self` is the mirror match, `all` the one with both references, and
    `a+b` the one with Factions a and b."""
    line_ups: list[tuple[int, list[str]]] = []
    for opponent in opponents:
        if opponent == "self":
            line_ups += [
                (seed, [faction, faction]) for seed in seeds[: None if full else MIRROR_SEEDS]
            ]
        elif opponent == "all" or "+" in opponent:
            others = REFERENCES if opponent == "all" else opponent.split("+")
            line_ups += [
                (seed, [faction, *others]) for seed in seeds[: None if full else ALL_SEEDS]
            ]
        else:
            line_ups += [(seed, [faction, opponent]) for seed in seeds]
            line_ups += [(seed, [opponent, faction]) for seed in seeds]
    return [
        {"variant": name, "seed": seed, "factions": factions, "set": changes}
        for name, changes in versions.items()
        for seed, factions in line_ups
    ]


def opponent_of(match: Match, faction: str) -> str:
    others = [side["faction"] for side in match["sides"]]
    others.remove(faction)
    return " + ".join(sorted(others)) if others != [faction] else "itself"


def won(match: Match, faction: str) -> bool:
    seat = match["winningSeat"]
    return seat is not None and match["sides"][seat]["faction"] == faction


def format_report(matches: list[Match], faction: str) -> str:
    """The win-rate table, one row for each version and opponent, then every match nobody won."""
    groups: dict[tuple[str, str], list[Match]] = {}
    for match in matches:
        groups.setdefault((match["variant"], opponent_of(match, faction)), []).append(match)
    rows = []
    for (variant, opponent), played in groups.items():
        lengths = [match["seconds"] for match in played]
        unfinished = sum(match["winningSeat"] is None for match in played)
        if opponent == "itself":
            seats = [sum(m["winningSeat"] == seat for m in played) for seat in (0, 1)]
            total, note = "", ""
            by_seat = [f"{seat}/{len(played)}" for seat in seats]
        else:
            by_seat = []
            for seat in (0, 1):
                here = [m for m in played if m["sides"][seat]["faction"] == faction]
                by_seat.append(f"{sum(won(m, faction) for m in here)}/{len(here)}" if here else "")
            wins = sum(won(match, faction) for match in played)
            rate = wins / len(played)
            total = f"{wins}/{len(played)} ({rate:.0%})"
            note = "" if len(played[0]["sides"]) > 2 or BAND[0] <= rate <= BAND[1] else "outside"
        rows.append(
            [
                variant,
                opponent,
                *by_seat,
                total,
                note,
                str(min(lengths)),
                f"{mean(lengths):.0f}",
                str(max(lengths)),
                str(unfinished),
            ]
        )
    headers = ["Version", "Against", "Seat 0", "Seat 1", "Won", "Band"]
    headers += ["Shortest s", "Mean s", "Longest s", "No winner"]
    text = render_table(headers, rows, right_align=set(range(2, 10)))
    for match in matches:
        if match["winningSeat"] is None:
            line_up = " / ".join(side["faction"] for side in match["sides"])
            text += f"\nNo winner: {match['variant']}, seed {match['seed']}, {line_up}"
    return text


def format_play(matches: list[Match], faction: str) -> str:
    """What the Faction's Bot did in all matches: Heroes, with their wins, casts and Orders."""
    heroes: dict[str, list[int]] = {}
    casts: Counter[str] = Counter()
    orders: Counter[str] = Counter()
    for match in matches:
        for seat, side in enumerate(match["sides"]):
            if side["faction"] != faction:
                continue
            casts.update(side["casts"])
            orders.update(side["orders"])
            for hero in side["heroes"] or ["no Hero"]:
                heroes.setdefault(hero, []).append(match["winningSeat"] == seat)
    lines = ["Heroes: " + ", ".join(f"{h} won {sum(w)}/{len(w)}" for h, w in heroes.items())]
    lines.append("Casts: " + ", ".join(f"{name} {count}" for name, count in casts.most_common()))
    lines.append("Orders: " + ", ".join(f"{name} {n}" for name, n in orders.most_common()))
    return "\n".join(lines)


def play(jobs: list[Match], parallel: int, out: Path) -> tuple[int, list[Match]]:
    """Plays the jobs and writes each match to `out` as it ends."""
    out.parent.mkdir(parents=True, exist_ok=True)
    matches: list[Match] = []
    with tempfile.TemporaryDirectory() as folder, out.open("w", encoding="utf-8") as log:
        job_file = Path(folder) / "jobs.json"
        job_file.write_text(json.dumps(jobs), encoding="utf-8")
        command = ["dotnet", DLL, "balance", str(job_file), str(parallel)]
        with subprocess.Popen(command, cwd=ROOT, stdout=subprocess.PIPE, text=True) as process:
            assert process.stdout is not None
            for line in process.stdout:
                log.write(line)
                log.flush()
                matches.append(json.loads(line))
                print(f"\r{len(matches)}/{len(jobs)} matches", end="", file=sys.stderr, flush=True)
        print(file=sys.stderr)
    order = {_order_key(job, job["factions"]): i for i, job in enumerate(jobs)}
    matches.sort(key=lambda m: order[_order_key(m, [side["faction"] for side in m["sides"]])])
    return process.returncode, matches


def _order_key(match: Match, factions: list[str]) -> tuple[Any, ...]:
    given = (match.get("patent"), match.get("patentSeat") or 0)
    return (match["variant"], match["seed"], match.get("teams", False), given, *factions)


def parse_seeds(text: str) -> list[int]:
    """Seeds, comma-separated; `1-24` is all from 1 to 24."""
    seeds: list[int] = []
    for part in text.split(","):
        first, _, last = part.partition("-")
        seeds += range(int(first), int(last or first) + 1)
    return seeds


def read_matches(paths: list[Path]) -> list[Match]:
    return [json.loads(line) for path in paths for line in path.read_text("utf-8").splitlines()]


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter
    )
    parser.add_argument(
        "faction", nargs="?", help="The Faction's definition id, such as snaggletooths."
    )
    parser.add_argument(
        "--mode", help="Play this Match mode with all Factions: short_economy or long_combined."
    )
    parser.add_argument(
        "--formats", default=",".join(FORMATS), help="With --mode: the Formats, comma-separated."
    )
    parser.add_argument(
        "--patents", help="With --mode: compare with one Side given each of these, comma-separated."
    )
    parser.add_argument(
        "--price",
        type=int,
        default=200,
        help="With --patents: what one is taken to cost, in Credits (default: 200).",
    )
    parser.add_argument(
        "--against",
        default="clankers,elarans,self,all",
        help="Opponents, comma-separated: Faction ids, `self`, `all` (an FFA with both references) "
        "or `a+b` (an FFA with those two).",
    )
    parser.add_argument(
        "--seeds", help="Map seeds, such as 7,12 or 1-24 (default: the 10 usual ones)."
    )
    parser.add_argument(
        "--full", action="store_true", help="Play every seed in `self`, `all` and `a+b`."
    )
    parser.add_argument("--fresh", action="store_true", help="Use 10 other Map seeds.")
    parser.add_argument("--environment", help="Environment id (default: the first one).")
    parser.add_argument("--set", action="append", default=[], help="Change a number everywhere.")
    parser.add_argument("--variant", action="append", default=[], help="Add a version to compare.")
    parser.add_argument("--jobs", type=int, default=4, help="Matches at once (default: 4).")
    parser.add_argument("--name", default="latest", help="Name of the file in build/balance/.")
    parser.add_argument("--report", nargs="+", type=Path, help="Print these files, play nothing.")
    parser.add_argument(
        "--no-build", action="store_true", help=f"Skip building {PROFILER_PROJECT}."
    )
    args = parser.parse_args(argv)
    if (args.faction is None) == (args.mode is None):
        parser.error("name either a Faction or a --mode")
    return args


def main(argv: list[str] | None = None) -> int:
    args = parse_args(argv)
    code = 0
    if args.report:
        matches = read_matches(args.report)
    else:
        if not args.no_build and (code := build_profiler("Release")) != 0:
            return code
        seeds = parse_seeds(args.seeds) if args.seeds else SEEDS
        seeds = FRESH_SEEDS if args.fresh else seeds
        versions = parse_variants(args.variant, args.set)
        if args.mode:
            plan = plan_colony_jobs if args.mode in COLONY_MODES else plan_business_jobs
            jobs = plan(args.mode, args.formats.split(","), seeds, versions)
            jobs = plan_patent_jobs(jobs, args.patents.split(",")) if args.patents else jobs
        else:
            jobs = plan_jobs(args.faction, args.against.split(","), seeds, versions, args.full)
        if args.environment:
            jobs = [job | {"environment": args.environment} for job in jobs]
        code, matches = play(jobs, args.jobs, ROOT / "build" / "balance" / f"{args.name}.jsonl")
    if matches and args.patents:
        print(format_patent_report(matches, args.price))
    elif matches and args.mode:
        report = format_colony_report if args.mode in COLONY_MODES else format_business_report
        print(report(matches))
    elif matches:
        print(format_report(matches, args.faction))
        for variant in dict.fromkeys(match["variant"] for match in matches):
            played = [match for match in matches if match["variant"] == variant]
            print(f"\n[{variant}]\n{format_play(played, args.faction)}")
    return code


if __name__ == "__main__":
    raise SystemExit(main())
