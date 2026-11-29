"""Regression checks for Starkoff without build category tabs (runs on the built payload)."""
import unittest
from pathlib import Path

import forts_ui as ui
import hud_tabs as ht

ROOT = Path(__file__).resolve().parents[1]
GAME = ui.DEFAULT_GAME
SCREEN_BOTTOM = 600


def absolute(paths, path):
    parts, x, y = path.split("/"), 0.0, 0.0
    for i in range(2, len(parts) + 1):
        position = paths["/".join(parts[:i])][2].get("Position")
        if position is not None:
            x, y = x + position.array()[0], y + position.array()[1]
    return round(x, 2), round(y, 2)


class NoTabsTests(unittest.TestCase):
    def pairs(self):
        folder = ROOT / "setup/payload/customization/variants/compact"
        for with_tabs in sorted(folder.glob("*.lua")):
            if with_tabs.stem.endswith(ht.SUFFIX):
                continue
            without = with_tabs.with_name(with_tabs.stem + ht.SUFFIX + ".lua")
            self.assertTrue(without.exists(), without)
            before, _ = ui.load(str(with_tabs), GAME)
            after, _ = ui.load(str(without), GAME)
            yield with_tabs.stem, ui.unique_paths(ui.find_root(before)), ui.unique_paths(ui.find_root(after))

    def test_same_controls(self):
        for name, before, after in self.pairs():
            self.assertEqual(set(before), set(after), name)

    def test_tabs_leave_the_screen_and_cards_take_their_place(self):
        for name, before, after in self.pairs():
            self.assertGreater(absolute(after, ht.HEADER)[1], SCREEN_BOTTOM, name)
            cards_bottom = absolute(after, ht.CARDS)[1] + after[ht.CARDS][2].get("Size").array()[1]
            self.assertAlmostEqual(cards_bottom, SCREEN_BOTTOM, places=1, msg=name)

    def test_corner_overlays_stay(self):
        for name, before, after in self.pairs():
            for child in ht.ABSOLUTE:
                path = f"{ht.ITEMS}/{child}"
                if path in before:
                    self.assertEqual(absolute(after, path), absolute(before, path), f"{name} {child}")

    def test_readouts_keep_their_distance_to_the_cards(self):
        for name, before, after in self.pairs():
            for resource in ("Metal", "Energy"):
                path = f"{ht.RES}/Readout{resource}"
                gap = lambda paths: absolute(paths, ht.CARDS)[1] - absolute(paths, path)[1]
                if name.startswith("center"):
                    self.assertAlmostEqual(gap(after), gap(before), places=1, msg=name)
                else:
                    self.assertEqual(absolute(after, path), absolute(before, path), name)

    def test_mouse_blocking_copies_exist(self):
        folder = ROOT / "setup/payload/mouse-blocking/customization/variants/compact"
        for file in folder.glob("*.lua"):
            if not file.stem.endswith(ht.SUFFIX):
                self.assertTrue(file.with_name(file.stem + ht.SUFFIX + ".lua").exists(), file)


if __name__ == "__main__":
    unittest.main()
