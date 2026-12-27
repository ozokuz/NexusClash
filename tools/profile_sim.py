"""Run headless NexusClash simulation benchmarks and compare against saved baselines.

Usage:
  uv run tools/profile_sim.py
  uv run tools/profile_sim.py --list
  uv run tools/profile_sim.py --scenario bot_1v1 --scenario navmesh_stress
  uv run tools/profile_sim.py --ticks 600 --json build/baseline.json
  uv run tools/profile_sim.py --compare build/baseline.json
"""

from __future__ import annotations

import argparse
import json
import subprocess
import sys
from pathlib import Path
from typing import Any

ROOT = Path(__file__).resolve().parent.parent
PROFILER_PROJECT = "src/NexusClash.Profiler/NexusClash.Profiler.csproj"


def format_bytes(value: float, *, signed: bool = False) -> str:
    """Format a byte count per tick in a compact, readable unit."""
    abs_val = abs(value)
    sign = "-" if value < 0 else ("+" if signed and value > 0 else "")
    if abs_val >= 1024 * 1024:
        return f"{sign}{abs_val / (1024 * 1024):.2f} MiB"
    if abs_val >= 1024:
        return f"{sign}{abs_val / 1024:.1f} KiB"
    return f"{sign}{abs_val:.0f} B"


def format_delta_pct(baseline: float, current: float) -> str:
    if baseline == 0.0:
        return "n/a" if current == 0.0 else "+inf%"
    pct = ((current - baseline) / baseline) * 100.0
    return f"{pct:+.1f}%"


def render_table(headers: list[str], rows: list[list[str]], right_align: set[int]) -> str:
    widths = [len(h) for h in headers]
    for row in rows:
        for idx, cell in enumerate(row):
            widths[idx] = max(widths[idx], len(cell))

    def fmt_row(cells: list[str]) -> str:
        parts = [
            cell.rjust(widths[idx]) if idx in right_align else cell.ljust(widths[idx])
            for idx, cell in enumerate(cells)
        ]
        return "  ".join(parts)

    separator = "  ".join("-" * width for width in widths)
    lines = [fmt_row(headers), separator]
    lines.extend(fmt_row(row) for row in rows)
    return "\n".join(lines)


def format_scenario_list(scenarios: list[dict[str, Any]]) -> str:
    headers = ["Scenario", "Ticks", "Seed", "Description"]
    rows = [
        [
            str(item["name"]),
            str(item["defaultTicks"]),
            str(item["defaultSeed"]),
            str(item["description"]),
        ]
        for item in scenarios
    ]
    return render_table(headers, rows, right_align={1, 2})


def format_report(report: dict[str, Any]) -> str:
    lines = [
        f"NexusClash Simulation Profiler (sim v{report['simulationVersion']}, "
        f"{report['configuration']}, {report['runtimeVersion']}, "
        f"warmup={report['warmupTicks']} ticks)",
        "",
    ]

    overview_headers = [
        "Scenario",
        "Ticks",
        "Total ms",
        "ms/tick",
        "p50",
        "p95",
        "p99",
        "Max",
        "Alloc/tick",
        "Entities",
    ]
    overview_rows: list[list[str]] = []
    for scenario in report["scenarios"]:
        overview_rows.append(
            [
                str(scenario["name"]),
                str(scenario["ticks"]),
                f"{scenario['totalMeasuredMs']:.1f}",
                f"{scenario['meanTickMs']:.3f}",
                f"{scenario['p50TickMs']:.3f}",
                f"{scenario['p95TickMs']:.3f}",
                f"{scenario['p99TickMs']:.3f}",
                f"{scenario['maxTickMs']:.3f}",
                format_bytes(float(scenario["allocatedBytesPerTick"])),
                f"{scenario['finalUnits']}R/{scenario['finalBuildings']}B",
            ]
        )

    lines.append(
        render_table(overview_headers, overview_rows, right_align={1, 2, 3, 4, 5, 6, 7, 8, 9})
    )

    for scenario in report["scenarios"]:
        lines.append("")
        lines.append(
            f"[{scenario['name']}] seed={scenario['seed']}  "
            f"map_gen={scenario['mapGenMs']:.1f}ms  nav_init={scenario['navMeshInitMs']:.1f}ms  "
            f"hash={scenario['finalStateHash']}"
        )
        if st := scenario.get("states"):
            lines.append(
                f"keyframe={st['keyframeMs']:.2f}ms ({format_bytes(st['keyframeBytes'])})  "
                f"compress={st['compressMs']:.1f}ms ({format_bytes(st['compressedBytes'])})  "
                f"restore={st['restoreMs']:.1f}ms  "
                f"encode_view={st['encodeViewMs']:.2f}ms ({format_bytes(st['viewBytes'])})  "
                f"navmesh_change={st['navmeshChangeMs']:.1f}ms  "
                f"tick_after={st['tickAfterNavmeshChangeMs']:.1f}ms"
            )
        sections = sorted(
            scenario["sections"],
            key=lambda s: float(s["totalMs"]),
            reverse=True,
        )
        slowest = scenario.get("slowestSectionMs", {})
        section_headers = ["Subsystem", "Total ms", "ms/tick", "%", "Calls", "Alloc/tick"]
        section_headers.append("In slowest 5 %")
        section_rows: list[list[str]] = []
        pct_sum = 0.0
        for section in sections:
            pct = float(section["percentOfTotal"])
            pct_sum += pct
            section_rows.append(
                [
                    str(section["name"]),
                    f"{section['totalMs']:.2f}",
                    f"{section['msPerTick']:.4f}",
                    f"{pct:.1f}%",
                    str(section["calls"]),
                    format_bytes(float(section["allocatedBytesPerTick"])),
                    f"{slowest[section['name']]:.4f}" if slowest else "",
                ]
            )
        unaccounted = max(0.0, 100.0 - pct_sum)
        if unaccounted >= 0.1:
            section_rows.append(
                ["(unaccounted/overhead)", "", "", f"{unaccounted:.1f}%", "", "", ""]
            )
        lines.append(render_table(section_headers, section_rows, right_align={1, 2, 3, 4, 5, 6}))
        lines.extend(format_slow_ticks(scenario.get("slowestTicks", [])))

    return "\n".join(lines)


def format_slow_ticks(slow_ticks: list[dict[str, Any]]) -> list[str]:
    """One line per longest tick: its sections, its garbage collections and .NET's compiling."""
    lines = ["Longest ticks:"] if slow_ticks else []
    for slow in slow_ticks:
        largest = sorted(slow["sectionMs"].items(), key=lambda item: item[1], reverse=True)[:4]
        sections = "  ".join(f"{name}={ms:.1f}" for name, ms in largest if ms >= 0.1)
        lines.append(
            f"  tick {slow['tick']}: {slow['ms']:.1f}ms  {sections}  "
            f"alloc={format_bytes(slow['allocatedBytes'])}  "
            f"gc={slow['collections']} ({slow['collectionPauseMs']:.1f}ms)  "
            f"compile={slow.get('compileMs', 0.0):.1f}ms"
        )
    return lines


def format_comparison(baseline: dict[str, Any], current: dict[str, Any]) -> str:
    base_by_name = {s["name"]: s for s in baseline.get("scenarios", [])}
    lines = ["=== Baseline Comparison ==="]
    matched = 0

    for curr in current.get("scenarios", []):
        name = curr["name"]
        base = base_by_name.get(name)
        if base is None:
            lines.append(f"\n[{name}] (new scenario; not present in baseline)")
            continue
        matched += 1
        lines.append("")
        hash_note = ""
        if (
            base.get("seed") == curr.get("seed")
            and base.get("ticks") == curr.get("ticks")
            and base.get("finalStateHash") != curr.get("finalStateHash")
        ):
            hash_note = (
                f"  WARNING: state hash changed "
                f"({base.get('finalStateHash')} -> {curr.get('finalStateHash')})"
            )
        lines.append(f"[{name}]{hash_note}")

        metric_headers = ["Metric", "Baseline", "Current", "Delta", "Change"]
        metric_rows = [
            _metric_row("ms/tick", float(base["meanTickMs"]), float(curr["meanTickMs"]), "{:.3f}"),
            _metric_row("p50 ms", float(base["p50TickMs"]), float(curr["p50TickMs"]), "{:.3f}"),
            _metric_row("p95 ms", float(base["p95TickMs"]), float(curr["p95TickMs"]), "{:.3f}"),
            _metric_row("p99 ms", float(base["p99TickMs"]), float(curr["p99TickMs"]), "{:.3f}"),
            [
                "alloc/tick",
                format_bytes(float(base["allocatedBytesPerTick"])),
                format_bytes(float(curr["allocatedBytesPerTick"])),
                format_bytes(
                    float(curr["allocatedBytesPerTick"]) - float(base["allocatedBytesPerTick"]),
                    signed=True,
                ),
                format_delta_pct(
                    float(base["allocatedBytesPerTick"]), float(curr["allocatedBytesPerTick"])
                ),
            ],
        ]
        lines.append(render_table(metric_headers, metric_rows, right_align={1, 2, 3, 4}))

        base_sections = {s["name"]: s for s in base.get("sections", [])}
        curr_sections = {s["name"]: s for s in curr.get("sections", [])}
        all_names = sorted(
            base_sections.keys() | curr_sections.keys(),
            key=lambda key: float(curr_sections.get(key, {}).get("msPerTick", 0.0)),
            reverse=True,
        )
        sub_headers = [
            "Subsystem",
            "Base ms/t",
            "Curr ms/t",
            "Delta ms/t",
            "Change",
            "Delta alloc/t",
        ]
        sub_rows: list[list[str]] = []
        for sub_name in all_names:
            b_sec = base_sections.get(sub_name, {})
            c_sec = curr_sections.get(sub_name, {})
            b_ms = float(b_sec.get("msPerTick", 0.0))
            c_ms = float(c_sec.get("msPerTick", 0.0))
            b_alloc = float(b_sec.get("allocatedBytesPerTick", 0.0))
            c_alloc = float(c_sec.get("allocatedBytesPerTick", 0.0))
            if b_ms == 0.0 and c_ms == 0.0 and b_alloc == 0.0 and c_alloc == 0.0:
                continue
            sub_rows.append(
                [
                    sub_name,
                    f"{b_ms:.4f}",
                    f"{c_ms:.4f}",
                    f"{c_ms - b_ms:+.4f}",
                    format_delta_pct(b_ms, c_ms),
                    format_bytes(c_alloc - b_alloc, signed=True),
                ]
            )
        if sub_rows:
            lines.append("")
            lines.append(render_table(sub_headers, sub_rows, right_align={1, 2, 3, 4, 5}))

    if matched == 0:
        lines.append("No overlapping scenarios found between baseline and current run.")
    return "\n".join(lines)


def _metric_row(label: str, baseline: float, current: float, fmt: str) -> list[str]:
    delta = current - baseline
    sign = "+" if delta >= 0 else "-"
    return [
        label,
        fmt.format(baseline),
        fmt.format(current),
        f"{sign}{fmt.format(abs(delta))}",
        format_delta_pct(baseline, current),
    ]


def build_profiler(configuration: str) -> int:
    cmd = [
        "dotnet",
        "build",
        PROFILER_PROJECT,
        "--configuration",
        configuration,
        "-nologo",
        "-v",
        "quiet",
    ]
    result = subprocess.run(cmd, cwd=ROOT, check=False)
    return result.returncode


def invoke_profiler(configuration: str, profiler_args: list[str]) -> tuple[int, str, str]:
    cmd = [
        "dotnet",
        "run",
        "--no-build",
        "--configuration",
        configuration,
        "--project",
        PROFILER_PROJECT,
        "--",
        *profiler_args,
    ]
    result = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True, check=False)
    return result.returncode, result.stdout, result.stderr


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Run headless NexusClash simulation benchmarks and compare baselines."
    )
    parser.add_argument(
        "--list",
        action="store_true",
        help="List available benchmark scenarios and exit.",
    )
    parser.add_argument(
        "--scenario",
        action="append",
        default=[],
        help="Scenario name to run (repeatable or comma-separated; default: all).",
    )
    parser.add_argument(
        "--ticks",
        type=int,
        default=None,
        help="Override the number of measured ticks per scenario.",
    )
    parser.add_argument(
        "--warmup",
        type=int,
        default=30,
        help="Warmup ticks before measurement starts (default: 30).",
    )
    parser.add_argument(
        "--seed",
        type=int,
        default=None,
        help="Override the map generation seed for all selected scenarios.",
    )
    parser.add_argument(
        "--json",
        dest="json_path",
        default=None,
        help="Write the full JSON report to this path (or '-' to print raw JSON only).",
    )
    parser.add_argument(
        "--compare",
        dest="compare_path",
        default=None,
        help="Compare this run against a saved baseline JSON report.",
    )
    parser.add_argument(
        "--no-build",
        action="store_true",
        help="Skip building NexusClash.Profiler before running.",
    )
    parser.add_argument(
        "--configuration",
        choices=("Release", "Debug"),
        default="Release",
        help="Build configuration (default: Release).",
    )
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = parse_args(argv)

    if not args.no_build:
        build_code = build_profiler(args.configuration)
        if build_code != 0:
            return build_code

    profiler_args: list[str] = []
    if args.list:
        profiler_args.append("--list")
    else:
        for scenario in args.scenario:
            profiler_args.extend(["--scenario", scenario])
        if args.ticks is not None:
            profiler_args.extend(["--ticks", str(args.ticks)])
        profiler_args.extend(["--warmup", str(args.warmup)])
        if args.seed is not None:
            profiler_args.extend(["--seed", str(args.seed)])

    code, stdout, stderr = invoke_profiler(args.configuration, profiler_args)
    if code != 0:
        if stderr:
            print(stderr, file=sys.stderr, end="")
        return code

    data = json.loads(stdout)
    if args.list:
        print(format_scenario_list(data))
        return 0

    if args.json_path == "-":
        print(json.dumps(data, indent=2))
        return 0

    if args.json_path:
        out_path = Path(args.json_path)
        out_path.parent.mkdir(parents=True, exist_ok=True)
        out_path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")

    print(format_report(data))

    if args.compare_path:
        baseline_path = Path(args.compare_path)
        if not baseline_path.is_file():
            print(f"Baseline file not found: {baseline_path}", file=sys.stderr)
            return 2
        baseline = json.loads(baseline_path.read_text(encoding="utf-8"))
        print()
        print(format_comparison(baseline, data))

    return 0


if __name__ == "__main__":
    sys.exit(main())
