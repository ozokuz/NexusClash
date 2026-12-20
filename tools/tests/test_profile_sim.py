"""Unit tests for tools/profile_sim.py formatting, JSON export and baseline comparison."""

from __future__ import annotations

import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

TOOLS_DIR = Path(__file__).resolve().parents[1]
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import profile_sim  # noqa: E402


def sample_report(
    *,
    mean_ms: float = 1.25,
    p95_ms: float = 2.1,
    alloc_per_tick: float = 4096.0,
    state_hash: str = "0x0123456789abcdef",
) -> dict[str, object]:
    return {
        "schemaVersion": 1,
        "simulationVersion": 1,
        "configuration": "Release",
        "runtimeVersion": ".NET 10.0.0",
        "warmupTicks": 30,
        "scenarios": [
            {
                "name": "bot_1v1",
                "description": "1v1 Bot-vs-Bot",
                "seed": 4242,
                "warmupTicks": 30,
                "ticks": 600,
                "mapGenMs": 42.5,
                "navMeshInitMs": 18.2,
                "totalTickMs": mean_ms * 600,
                "totalMeasuredMs": mean_ms * 600 + 25.0,
                "meanTickMs": mean_ms,
                "p50TickMs": mean_ms * 0.9,
                "p95TickMs": p95_ms,
                "p99TickMs": p95_ms * 1.2,
                "maxTickMs": p95_ms * 1.5,
                "totalTickAllocatedBytes": int(alloc_per_tick * 600),
                "totalMeasuredAllocatedBytes": int(alloc_per_tick * 600),
                "allocatedBytesPerTick": alloc_per_tick,
                "finalRobots": 18,
                "finalBuildings": 12,
                "finalStateHash": state_hash,
                "sections": [
                    {
                        "name": "BotAi",
                        "totalMs": mean_ms * 300,
                        "msPerTick": mean_ms * 0.5,
                        "percentOfTotal": 48.0,
                        "calls": 1200,
                        "totalAllocatedBytes": int(alloc_per_tick * 300),
                        "allocatedBytesPerTick": alloc_per_tick * 0.5,
                    },
                    {
                        "name": "NavPathQuery",
                        "totalMs": mean_ms * 150,
                        "msPerTick": mean_ms * 0.25,
                        "percentOfTotal": 24.0,
                        "calls": 900,
                        "totalAllocatedBytes": int(alloc_per_tick * 150),
                        "allocatedBytesPerTick": alloc_per_tick * 0.25,
                    },
                ],
            }
        ],
    }


class ProfileSimTests(unittest.TestCase):
    def test_format_bytes_scales_units(self) -> None:
        self.assertEqual(profile_sim.format_bytes(512), "512 B")
        self.assertEqual(profile_sim.format_bytes(2048), "2.0 KiB")
        self.assertEqual(profile_sim.format_bytes(-2048), "-2.0 KiB")
        self.assertEqual(profile_sim.format_bytes(2 * 1024 * 1024), "2.00 MiB")

    def test_format_report_includes_overview_and_subsystem_breakdown(self) -> None:
        rendered = profile_sim.format_report(sample_report())

        self.assertIn("bot_1v1", rendered)
        self.assertIn("1.250", rendered)
        self.assertIn("4.0 KiB", rendered)
        self.assertIn("BotAi", rendered)
        self.assertIn("NavPathQuery", rendered)
        self.assertIn("(unaccounted/overhead)", rendered)

    def test_format_comparison_reports_deltas_and_hash_mismatch(self) -> None:
        baseline = sample_report(mean_ms=1.0, p95_ms=2.0, alloc_per_tick=4096.0, state_hash="0xaaa")
        current = sample_report(mean_ms=1.5, p95_ms=2.5, alloc_per_tick=6144.0, state_hash="0xbbb")

        diff = profile_sim.format_comparison(baseline, current)

        self.assertIn("=== Baseline Comparison ===", diff)
        self.assertIn("WARNING: state hash changed (0xaaa -> 0xbbb)", diff)
        self.assertIn("+50.0%", diff)
        self.assertIn("BotAi", diff)
        self.assertIn("NavPathQuery", diff)

    def test_main_exports_json_and_compares_baseline(self) -> None:
        baseline = sample_report(mean_ms=1.0)
        current = sample_report(mean_ms=1.1)

        with tempfile.TemporaryDirectory() as temp:
            base_path = Path(temp) / "baseline.json"
            out_path = Path(temp) / "current.json"
            base_path.write_text(json.dumps(baseline), encoding="utf-8")

            with (
                mock.patch.object(profile_sim, "build_profiler", return_value=0) as mock_build,
                mock.patch.object(
                    profile_sim,
                    "invoke_profiler",
                    return_value=(0, json.dumps(current), ""),
                ) as mock_invoke,
            ):
                code = profile_sim.main(
                    [
                        "--scenario",
                        "bot_1v1",
                        "--ticks",
                        "600",
                        "--json",
                        str(out_path),
                        "--compare",
                        str(base_path),
                    ]
                )

            self.assertEqual(code, 0)
            mock_build.assert_called_once_with("Release")
            mock_invoke.assert_called_once_with(
                "Release",
                ["--scenario", "bot_1v1", "--ticks", "600", "--warmup", "30"],
            )
            saved = json.loads(out_path.read_text(encoding="utf-8"))
            self.assertEqual(saved["scenarios"][0]["name"], "bot_1v1")


if __name__ == "__main__":
    unittest.main()
