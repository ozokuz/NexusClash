"""Unit tests for the arguments of tools/capture_parity.py."""

from __future__ import annotations

import contextlib
import io
import sys
import unittest
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parents[1]
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import capture_parity  # noqa: E402


class CaptureParityArgumentTests(unittest.TestCase):
    def exit_code(self, *argv: str) -> object:
        output = io.StringIO()
        with (
            contextlib.redirect_stdout(output),
            contextlib.redirect_stderr(output),
            self.assertRaises(SystemExit) as exit_,
        ):
            capture_parity.parse_args(list(argv))
        return exit_.exception.code

    def test_help_exits_without_capturing(self) -> None:
        self.assertEqual(self.exit_code("--help"), 0)

    def test_unknown_argument_is_refused(self) -> None:
        self.assertEqual(self.exit_code("--shot=hud"), 2)

    def test_defaults_to_every_shot_in_build_parity(self) -> None:
        args = capture_parity.parse_args([])
        expected = capture_parity.ROOT / "build" / "parity"
        self.assertEqual(capture_parity.godot_args(args), [f"--out-dir={expected}"])

    def test_passes_a_relative_out_dir_as_absolute_and_the_shots(self) -> None:
        args = capture_parity.parse_args(["--out-dir=shots", "--shots=hud,title"])
        self.assertEqual(
            capture_parity.godot_args(args),
            [f"--out-dir={Path.cwd() / 'shots'}", "--shots=hud,title"],
        )


if __name__ == "__main__":
    unittest.main()
