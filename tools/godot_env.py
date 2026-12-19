"""Shared Godot binary discovery, log, and venv helpers for NexusClash tools."""

from __future__ import annotations

import os
import sys
from pathlib import Path

SOLUTION = "NexusClash.slnx"
"""The solution file at the repository root."""

GAME_PROJECT = Path("src/NexusClash.Game")
"""The Godot project (project.godot, its csproj and all res:// content), relative to the root."""

SIMULATION_TESTS = "tests/NexusClash.Simulation.Tests/NexusClash.Simulation.Tests.csproj"
"""The simulation library's xUnit project; it runs under plain `dotnet test`, without Godot."""

GODOT_TESTS = "src/NexusClash.Game/NexusClash.Game.csproj"
"""The project holding the gdUnit4 suite, which needs GODOT_BIN and the .runsettings file."""


def find_godot() -> Path:
    raw = os.environ.get("GODOT_BIN", "").strip()
    if not raw:
        raise SystemExit(
            "GODOT_BIN is not set. Point it at the Godot 4.7.2 .NET console executable."
        )
    path = Path(raw)
    if not path.is_file():
        raise SystemExit(f"GODOT_BIN does not point to an existing file: {path}")
    return path


def ensure_venv_gdignore(root: Path) -> None:
    """Ensure .venv/.gdignore exists so Godot never imports the Python virtual environment."""
    venv_dir = root / ".venv"
    if venv_dir.is_dir():
        gdignore = venv_dir / ".gdignore"
        if not gdignore.exists():
            gdignore.write_text("", encoding="utf-8")


def find_godot_log() -> Path:
    """Return the default Godot user-data log file path for NexusClash."""
    if sys.platform == "win32":
        base = Path(os.environ.get("APPDATA", Path.home() / "AppData/Roaming"))
        return base / "Godot/app_userdata/NexusClash/logs/godot.log"
    if sys.platform == "darwin":
        return (
            Path.home()
            / "Library/Application Support/Godot/app_userdata/NexusClash/logs/godot.log"
        )
    xdg = Path(os.environ.get("XDG_DATA_HOME", Path.home() / ".local/share"))
    return xdg / "godot/app_userdata/NexusClash/logs/godot.log"


def tail_godot_log(max_lines: int = 80) -> str | None:
    """Return the last max_lines of NexusClash's godot.log, or None if unavailable."""
    log_path = find_godot_log()
    if not log_path.is_file():
        return None
    try:
        lines = log_path.read_text(encoding="utf-8", errors="replace").splitlines()
    except OSError:
        return None
    return "\n".join(lines[-max_lines:])
