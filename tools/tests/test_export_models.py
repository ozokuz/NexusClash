"""Checks the exported models in the game against the table that tools/export_models.py exports."""

from __future__ import annotations

import sys
import unittest
from pathlib import Path

TOOLS_DIR = Path(__file__).resolve().parents[1]
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import export_models  # noqa: E402
from model_glb import Part  # noqa: E402
from model_table import MODELS, building, chosen, hero, prop, unit  # noqa: E402


def part(width: float, depth: float, height: float = 1.0, material: str = "wood") -> Part:
    half = (width / 2, depth / 2)
    return Part((-half[0], 0.0, -half[1]), (half[0], height, half[1]), 300, frozenset({material}))


SIDE = part(0.2, 0.2, material="side_color")


class ExportedModelsTests(unittest.TestCase):
    def test_every_model_is_in_the_game_and_fits(self) -> None:
        self.assertEqual([], [p for model in MODELS for p in export_models.problems_of(model)])

    def test_the_game_shows_every_model(self) -> None:
        """A scene shows it, or a Resource that a scene or another Resource names."""
        scenes = [file.read_text() for file in export_models.GAME.rglob("*.tscn")]
        resources = {file: file.read_text() for file in export_models.GAME.rglob("*.tres")}

        def named(path: Path) -> str:
            return f'path="res://{path.relative_to(export_models.GAME.parent).as_posix()}"'

        def is_used(resource: Path) -> bool:
            return any(named(resource) in text for text in [*scenes, *resources.values()])

        for model in MODELS:
            glb = named(export_models.path_of(model))
            shown = any(glb in scene for scene in scenes) or any(
                glb in text and is_used(file) for file, text in resources.items()
            )
            with self.subTest(model.source):
                self.assertTrue(shown, f"Nothing shows {export_models.path_of(model).name}.")

    def test_no_two_models_share_a_file(self) -> None:
        self.assertEqual(len(MODELS), len({model.target for model in MODELS}))


class SizeTests(unittest.TestCase):
    def test_a_unit_is_at_most_half_a_metre_wide_with_all_it_carries(self) -> None:
        model = unit("x_worker", "X/x")
        self.assertEqual(
            [], export_models.misfits(model, {"Body": part(0.5, 0.5), "SideColor": SIDE})
        )
        self.assertTrue(export_models.misfits(model, {"Body": part(0.6, 0.4), "SideColor": SIDE}))

    def test_only_the_body_of_a_hero_has_to_fit(self) -> None:
        model = hero("x_boss", "X/x", body_reach=0.4)
        parts = {"Body": part(0.5, 0.5), "SideColor": SIDE, "Gear": part(2.0, 0.3)}
        self.assertEqual([], export_models.misfits(model, parts))
        self.assertTrue(export_models.misfits(model, parts | {"Body": part(0.8, 0.5)}))

    def test_what_a_unit_holds_may_stick_out_of_its_body(self) -> None:
        model = unit("x_worker", "X/x")
        parts = {"Body": part(0.4, 0.5), "SideColor": SIDE, "Gear": part(0.6, 0.7)}
        self.assertEqual(0.25, model.body_reach)
        self.assertEqual([], export_models.misfits(model, parts))

    def test_a_building_fits_its_footprint(self) -> None:
        model = building("x_hut", "X/x", cells=3)
        self.assertEqual(
            [], export_models.misfits(model, {"Body": part(3.0, 2.9), "SideColor": SIDE})
        )
        self.assertTrue(export_models.misfits(model, {"Body": part(2.0, 3.1), "SideColor": SIDE}))

    def test_a_model_needs_the_sides_colour_unless_no_side_owns_it(self) -> None:
        parts = {"Body": part(1.0, 1.0)}
        self.assertTrue(export_models.misfits(building("x_hut", "X/x", cells=3), parts))
        self.assertEqual([], export_models.misfits(prop("x_pile", "X/x"), parts))


class ChoiceTests(unittest.TestCase):
    def test_a_faction_name_chooses_its_models(self) -> None:
        self.assertEqual({"elarans"}, {model.faction for model in chosen(["elarans"])})

    def test_no_name_chooses_every_model(self) -> None:
        self.assertEqual(MODELS, chosen([]))

    def test_an_unknown_faction_is_refused(self) -> None:
        with self.assertRaises(SystemExit):
            chosen(["elfs"])


if __name__ == "__main__":
    unittest.main()
