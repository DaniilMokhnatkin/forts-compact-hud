"""Regression checks for the HUD under "Unlimited Metal / Energy Cap".

Runs on the game's own layout (original\\hud.lua, original\\uisprites.lua), so it needs
neither Pillow nor a built payload.
"""
import copy
import struct
import unittest
from pathlib import Path

import forts_ui as ui
import hud_unlimited as hu

ROOT = Path(__file__).resolve().parents[1]


def absolute(paths, path):
    parts, x, y = path.split("/"), 0.0, 0.0
    for i in range(2, len(parts) + 1):
        position = paths["/".join(parts[:i])][2].get("Position")
        if position is not None:
            x, y = x + position.array()[0], y + position.array()[1]
    return round(x, 1), round(y, 1)


class UnlimitedCapTests(unittest.TestCase):
    def setUp(self):
        original, _ = ui.load(str(ROOT / "original/hud.lua"), ui.DEFAULT_GAME)
        self.before = ui.unique_paths(ui.find_root(original))
        self.globals = copy.deepcopy(original)
        self.assertEqual(hu.split_readouts(self.globals), 2)
        self.after = ui.unique_paths(ui.find_root(self.globals))

    def test_only_the_two_plates_are_added(self):
        plates = {f"{hu.RES}/Readout{r}/{r}Plate" for r in ("Metal", "Energy")}
        self.assertEqual(set(self.after), set(self.before) | plates)

    def test_numbers_stay_where_they_were(self):
        for resource in ("Metal", "Energy"):
            box = f"{hu.RES}/Readout{resource}"
            for path in self.before:
                if path.startswith(box + "/"):
                    self.assertEqual(absolute(self.after, path), absolute(self.before, path), path)

    def test_plate_is_drawn_under_the_readout_and_hidden_with_it(self):
        for resource in ("Metal", "Energy"):
            box = f"{hu.RES}/Readout{resource}"
            _, readout, old = self.before[box]
            _, plate, control = self.after[f"{box}/{resource}Plate"]  # a child of the readout
            self.assertIs(control.get("DrawEarly"), True)
            self.assertEqual(plate.get("Texture"), readout.get("Texture"))
            self.assertEqual(absolute(self.after, f"{box}/{resource}Plate"), absolute(self.before, box))
            self.assertEqual(control.get("Size").array(), old.get("Size").array())

    def test_the_repainted_control_is_a_blank_slot_at_the_cap(self):
        for resource in ("Metal", "Energy"):
            box = f"{hu.RES}/Readout{resource}"
            _, node, slot = self.after[box]
            self.assertEqual(node.get("Texture"), hu.BLANK)
            self.assertIs(slot.get("BlocksMouse"), False)
            width, height = slot.get("Size").array()
            x, y = absolute(self.after, box)
            cap_x, cap_y = absolute(self.before, f"{box}/{resource}Cap")
            self.assertTrue(x < cap_x <= x + width + 4 and y < cap_y < y + height)

    def test_second_run_changes_nothing(self):
        text = ui.to_source(self.globals, True)
        self.assertEqual(hu.split_readouts(self.globals), 0)
        self.assertEqual(ui.to_source(self.globals, True), text)

    def test_only_the_two_readout_sprites_are_redirected(self):
        original, _ = ui.load(str(ROOT / "original/uisprites.lua"), ui.DEFAULT_GAME)
        changed = copy.deepcopy(original)
        self.assertEqual(hu.redirect_sprites(changed), 2)
        self.assertEqual(hu.redirect_sprites(changed), 0)
        old, new = ui.to_source(original, True).splitlines(), ui.to_source(changed, True).splitlines()
        self.assertEqual(len(old), len(new))
        self.assertEqual(sum(a != b for a, b in zip(old, new)), 6)  # texture, right, bottom of each

    def test_a_cap_switched_back_on_draws_nothing_new(self):
        # SetUnlimitedResources(false) writes "hud-resource-readout" into the readout.
        self.assertEqual(hu.SPRITES["hud-resource-readout"], hu.BLANK)

    def test_textures_are_uncompressed_bgra(self):
        for name, data in hu.textures().items():
            magic, size, flags, height, width = struct.unpack_from("<4s4I", data)
            self.assertEqual((magic, size), (b"DDS ", 124), name)
            self.assertEqual(struct.unpack_from("<I", data, 88)[0], 32, name)
            self.assertEqual(len(data), 128 + width * height * 4, name)


if __name__ == "__main__":
    unittest.main()
