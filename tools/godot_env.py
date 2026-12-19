"""Shared Godot binary discovery, log, and venv helpers for NexusClash tools."""

from __future__ import annotations

import os
import sys
from pathlib import Path

SOLUTION = "NexusClash.slnx"
"""The solution file at the repository root."""

GAME_PROJECT = Path("src/NexusClash.Game")
"""The Godot project (project.godot, its csproj and all res:// content), relative to the root."""

GAME_TESTS_PROJECT = Path("tests/NexusClash.Game.Tests")
"""The Godot-backed gdUnit4 test project: its own Godot project, mounting the game at test time."""

GAME_TESTS_APP_NAME = "NexusClash.Game.Tests"
"""The test project's application/config/name, which names its user:// folder and godot.log."""

SIMULATION_TESTS = "tests/NexusClash.Simulation.Tests/NexusClash.Simulation.Tests.csproj"
"""The simulation library's xUnit project; it runs under plain `dotnet test`, without Godot."""

GODOT_TESTS = f"{GAME_TESTS_PROJECT.as_posix()}/NexusClash.Game.Tests.csproj"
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


def godot_data_env(data_home: Path) -> dict[str, str] | None:
    """Return the environment variables that move Godot's user data under data_home.

    Godot keeps user:// (settings, presets, replays, logs/godot.log) under XDG_DATA_HOME on Linux
    and APPDATA on Windows. macOS has no such variable, so it returns None there.
    """
    if sys.platform == "win32":
        return {"APPDATA": str(data_home)}
    if sys.platform == "darwin":
        return None
    return {"XDG_DATA_HOME": str(data_home)}


def find_godot_log(app_name: str = "NexusClash", data_home: Path | None = None) -> Path:
    """Return the Godot user-data log file path for the Godot project named app_name.

    data_home is the folder a godot_data_env() environment pointed Godot at, if any.
    """
    if sys.platform == "win32":
        base = data_home or Path(os.environ.get("APPDATA", Path.home() / "AppData/Roaming"))
        return base / f"Godot/app_userdata/{app_name}/logs/godot.log"
    if sys.platform == "darwin":
        return (
            Path.home()
            / f"Library/Application Support/Godot/app_userdata/{app_name}/logs/godot.log"
        )
    xdg = data_home or Path(os.environ.get("XDG_DATA_HOME", Path.home() / ".local/share"))
    return xdg / f"godot/app_userdata/{app_name}/logs/godot.log"


def tail_godot_log(
    max_lines: int = 80, app_name: str = "NexusClash", data_home: Path | None = None
) -> str | None:
    """Return the last max_lines of app_name's godot.log, or None if unavailable."""
    log_path = find_godot_log(app_name, data_home)
    if not log_path.is_file():
        return None
    try:
        lines = log_path.read_text(encoding="utf-8", errors="replace").splitlines()
    except OSError:
        return None
    return "\n".join(lines[-max_lines:])
