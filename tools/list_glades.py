"""List what the Glades of a match hold, or how often each kind of Glade comes.

For developers: a match never tells.

Usage:
  uv run tools/list_glades.py --mode long_combined --map-seed 7 --event-seed 5
  uv run tools/list_glades.py --mode short_economy --world mineral_planet \\
      --format TwoVsTwo --factions clankers,blackquill
  uv run tools/list_glades.py --mode long_combined --matches 500

The last form draws the Glades of so many matches in every world and Format, without Maps, and
counts them. All use the numbers of the last tools/update_shipped_definitions.py. The exit code
is 1 when a Glade breaks a rule of docs/ideas/modes/glades.md, which "Fault" names.
"""

from __future__ import annotations

import argparse
import subprocess
import sys

from profile_sim import PROFILER_PROJECT, ROOT

FORMATS = ("OneVsOne", "TwoVsTwo", "FreeForAllThree", "FreeForAllFour")


def profiler_args(args: argparse.Namespace) -> list[str]:
    if args.matches is not None:
        return ["glade-kinds", args.mode, str(args.matches)]
    seeds = [str(args.map_seed), str(args.event_seed)]
    return ["glades", args.mode, args.world, args.format, *seeds, args.factions]


def parse(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter
    )
    parser.add_argument("--mode", default="long_combined", help="id of the Match mode")
    parser.add_argument("--world", default="forest_world", help="id of the Environment")
    parser.add_argument("--format", default="OneVsOne", choices=FORMATS)
    parser.add_argument("--map-seed", type=int, default=1)
    parser.add_argument("--event-seed", type=int, default=1)
    parser.add_argument("--factions", default="", help="ids in Seat order, with commas")
    parser.add_argument("--matches", type=int, help="count the kinds over so many matches instead")
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    command = ["dotnet", "run", "--project", PROFILER_PROJECT, "-c", "Release", "--"]
    command += profiler_args(parse(argv))
    return subprocess.run(command, cwd=ROOT, check=False).returncode


if __name__ == "__main__":
    sys.exit(main())
