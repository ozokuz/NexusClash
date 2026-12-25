"""Record new baselines for the match traces (MatchTraceTests in the simulation suite).

Usage:
  uv run tools/update_match_traces.py

Run it only for an intended gameplay change, and commit the changed baselines with that change. A
trace that differs after a refactor is a bug in the refactor (CODING_STANDARDS.md, "Tests").
"""

from __future__ import annotations

import os
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
BASELINES = "tests/NexusClash.Simulation.Tests/Matches/TraceBaselines"
TEST = "FullyQualifiedName~MatchTraceTests.EveryScenarioPlaysAsItsBaselineSays"


def main() -> int:
    env = os.environ | {"NEXUSCLASH_UPDATE_MATCH_TRACES": "1"}
    cmd = [sys.executable, "tools/run_tests.py", "--suite", "simulation", "--filter", TEST]
    returncode = subprocess.run(cmd, cwd=ROOT, env=env, check=False).returncode
    if returncode == 0:
        print(f"Recorded the baselines. Review them with: git diff --stat {BASELINES}", flush=True)
    return returncode


if __name__ == "__main__":
    sys.exit(main())
