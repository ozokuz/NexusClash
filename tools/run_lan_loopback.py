"""Runs a two-process headless LAN loopback verification over live ENet sockets.

Spawns a Host and a Guest instance of NexusClash via GODOT_BIN (--headless),
passes -lanLoopbackRole / -lanLoopbackPort / -lanLoopbackResult / -lanLoopbackScenario,
verifies both write PASS JSON result files, and exits 0. The "version" scenario launches the
Guest as another game version (-lanLoopbackGameVersion) and expects it to be turned away; the
"movement" scenario uses up Deposits all over the Map meanwhile, and Host and Guest must agree in
every tick on what the Guest's Team knows of each; the "factions" scenario has the Host play
--host-faction (the Blackquill, who rob the Guest, unless it says otherwise) and the Guest the
Gorrakai, until the Guest destroys the Host's HQ; the
"mineral-planet" scenario plays on that Environment, where the Guest makes Metal without Wood on a
Gas Vent; the "short-economy" scenario plays that Match mode with a short match length from Match
setup to the Closing Bell and back to Match setup; in the "long-combined" scenario the Guest has a
line served, cuts a road of the Host's and robs its Depot, and the Host then measures what it sends
a Guest that has a town, against the budget of 1 MiB a second; in the "storm" scenario the
Guest rings the bell with too few places, some of its people are outside in the Storm, and Host and
Guest must agree on every tick of it that both wrote down; the "tide" scenario is
a Storm on the Drowned Moor, which closes ground that a Worker of the Guest's stands on and leaves,
compared in the same way; in the "research" scenario the Guest
studies, hears of its Breakthrough, goes one way at a fork and is refused the other, and Host and
Guest must agree in the same way on all that it knows of both Sides' research; in the "glades"
scenario the Guest answers a Glade and sells Goods at a Map event, and both must agree on all that
it knows of Glades and events. Every
scenario but "version" also checks that Host and Guest generated the same Map.
"""

from __future__ import annotations

import argparse
import json
import subprocess
import tempfile
import time
from pathlib import Path

from godot_env import GAME_PROJECT, SOLUTION, find_godot
from setup_worktree import ensure_imported

ROOT = Path(__file__).resolve().parent.parent

# Fewer would say little: a Guest on a slow machine still gets several snapshots a second.
MIN_SHARED_TICKS = 50


def read_result(path: Path) -> dict[str, object] | None:
    if not path.is_file():
        return None
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        return None


def compare_accounts(host: dict[str, str], guest: dict[str, str]) -> int:
    """How many ticks both wrote down, once it is sure that they agree on every one of them."""
    shared = sorted(host.keys() & guest.keys(), key=int)
    if len(shared) < MIN_SHARED_TICKS:
        raise SystemExit(f"[LanLoopback] FAILED: only {len(shared)} ticks to compare.")
    for tick in shared:
        if host[tick] != guest[tick]:
            raise SystemExit(
                f"[LanLoopback] FAILED: Host and Guest disagree on tick {tick}:\n"
                f"  Host:  {host[tick]}\n  Guest: {guest[tick]}"
            )
    return len(shared)


def main() -> None:
    parser = argparse.ArgumentParser(description="Run two-process headless LAN loopback test.")
    parser.add_argument(
        "--scenario",
        default="movement",
        choices=[
            "movement",
            "disconnect",
            "result",
            "version",
            "factions",
            "mineral-planet",
            "short-economy",
            "long-combined",
            "storm",
            "tide",
            "research",
            "glades",
        ],
    )
    parser.add_argument("--host-faction", default="blackquill", help='for the "factions" scenario')
    parser.add_argument("--port", type=int, default=17777)
    parser.add_argument("--timeout", type=float, default=120.0)
    args = parser.parse_args()

    godot_bin = find_godot()
    if not ensure_imported(ROOT):
        raise SystemExit("The Godot import failed; see the output above.")
    print(f"[LanLoopback] Using Godot: {godot_bin}")

    # Build C# assembly first so both headless processes run the latest build.
    subprocess.run(
        ["dotnet", "build", str(ROOT / SOLUTION), "--verbosity", "quiet"],
        cwd=ROOT,
        check=True,
    )

    with tempfile.TemporaryDirectory(prefix="nexusclash-lan-loopback-") as tmp_dir:
        tmp = Path(tmp_dir)
        host_result_path = tmp / "host-result.json"
        guest_result_path = tmp / "guest-result.json"

        host_cmd = [
            str(godot_bin),
            "--headless",
            "--path",
            str(ROOT / GAME_PROJECT),
            "--",
            "-lanLoopbackRole",
            "host",
            "-lanLoopbackScenario",
            args.scenario,
            "-lanLoopbackPort",
            str(args.port),
            "-lanLoopbackResult",
            str(host_result_path),
        ]
        if args.scenario == "factions":
            host_cmd += ["-lanLoopbackHostFaction", args.host_faction]
        guest_cmd = [
            str(godot_bin),
            "--headless",
            "--path",
            str(ROOT / GAME_PROJECT),
            "--",
            "-lanLoopbackRole",
            "guest",
            "-lanLoopbackScenario",
            args.scenario,
            "-lanLoopbackPort",
            str(args.port),
            "-lanLoopbackResult",
            str(guest_result_path),
        ]
        if args.scenario == "version":
            guest_cmd += ["-lanLoopbackGameVersion", "0.0.0-mismatch"]

        host_log_path = tmp / "host.log"
        guest_log_path = tmp / "guest.log"

        print(
            f"[LanLoopback] Launching Host and Guest "
            f"(scenario={args.scenario}, port={args.port})..."
        )
        with (
            host_log_path.open("w", encoding="utf-8") as host_log,
            guest_log_path.open("w", encoding="utf-8") as guest_log,
        ):
            host_proc = subprocess.Popen(
                host_cmd, cwd=ROOT, stdout=host_log, stderr=subprocess.STDOUT, text=True
            )
            time.sleep(0.5)
            guest_proc = subprocess.Popen(
                guest_cmd, cwd=ROOT, stdout=guest_log, stderr=subprocess.STDOUT, text=True
            )

            deadline = time.monotonic() + args.timeout
            try:
                while time.monotonic() < deadline:
                    codes = (host_proc.poll(), guest_proc.poll())
                    # Once one of them failed the other would only wait for it.
                    if None not in codes or any(codes):
                        break
                    time.sleep(0.25)
            finally:
                for proc in (host_proc, guest_proc):
                    if proc.poll() is None:
                        proc.terminate()
                        try:
                            proc.wait(timeout=5)
                        except subprocess.TimeoutExpired:
                            proc.kill()

        host_out = host_log_path.read_text(encoding="utf-8", errors="replace")
        guest_out = guest_log_path.read_text(encoding="utf-8", errors="replace")

        host_result = read_result(host_result_path)
        guest_result = read_result(guest_result_path)

        host_ok = (
            host_proc.returncode == 0
            and host_result is not None
            and host_result.get("status") == "PASS"
        )
        guest_ok = (
            guest_proc.returncode == 0
            and guest_result is not None
            and guest_result.get("status") == "PASS"
        )

        if not (host_ok and guest_ok):
            print("=== HOST OUTPUT ===")
            print(host_out)
            print("=== GUEST OUTPUT ===")
            print(guest_out)
            raise SystemExit(
                f"[LanLoopback] FAILED: host_rc={host_proc.returncode} host_result={host_result}, "
                f"guest_rc={guest_proc.returncode} guest_result={guest_result}"
            )

        if args.scenario == "version":
            print(f"[LanLoopback] HOST PASS: {host_result.get('message')}")
            print(f"[LanLoopback] GUEST PASS: {guest_result.get('message')}")
            return

        host_map = host_result.get("mapFingerprint")
        guest_map = guest_result.get("mapFingerprint")
        if not host_map or host_map != guest_map:
            raise SystemExit(
                f"[LanLoopback] FAILED: Host and Guest generated different Maps "
                f"(host={host_map!r}, guest={guest_map!r})"
            )

        print(f"[LanLoopback] Host and Guest generated the same Map ({host_map}).")
        if args.scenario in ("movement", "storm", "tide", "research", "glades"):
            shared = compare_accounts(host_result["accounts"], guest_result["accounts"])
            print(f"[LanLoopback] Host and Guest agree on all {shared} ticks both wrote down.")
        print(f"[LanLoopback] HOST PASS: {host_result.get('message')}")
        print(f"[LanLoopback] GUEST PASS: {guest_result.get('message')}")


if __name__ == "__main__":
    main()
