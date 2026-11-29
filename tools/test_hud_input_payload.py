"""Checks on the built payload: each click-through HUD differs from its mouse-blocking twin only where a
mostly empty invisible backing lets the mouse through; the build strip keeps catching it."""
import unittest
from pathlib import Path

import forts_ui as ui
import hud_input as hi

ROOT = Path(__file__).resolve().parents[1]
PAYLOAD = ROOT / "setup/payload"
GAME = ui.DEFAULT_GAME
STRIP = hi.PANEL + "HUDItems"
BIG = ("PanelLeft", "PanelCenter", "PanelCenterL", "PanelCenterR", "ResourcePanel")


def pairs():
    files = sorted(p for p in (set(PAYLOAD.glob("**/hud.lua")) | set((PAYLOAD / "customization/variants").glob("**/*.lua")))
                   if "mouse-blocking" not in p.relative_to(PAYLOAD).parts)
    for file in files:
        twin = PAYLOAD / "mouse-blocking" / file.relative_to(PAYLOAD)
        a, _ = ui.load(str(file), GAME)
        b, _ = ui.load(str(twin), GAME)
        yield file.relative_to(PAYLOAD).as_posix(), ui.unique_paths(ui.find_root(a)), ui.unique_paths(ui.find_root(b))


class PayloadInputTests(unittest.TestCase):
    def test_only_empty_backings_release_the_mouse(self):
        count = 0
        for name, click, block in pairs():
            count += 1
            self.assertEqual(set(click), set(block), (name, "no control may be added or removed"))
            for path, (_, node, control) in click.items():
                released = control.get("BlocksMouse") is False and block[path][2].get("BlocksMouse") is not False
                if released:
                    self.assertTrue(path.startswith(hi.PANEL) and (hi.read_only(path[len(hi.PANEL):], node) or (node.get("Type") == "Static" and hi.draws_nothing(node))), (name, path))
            if STRIP in click:
                self.assertIsNot(click[STRIP][2].get("BlocksMouse"), False, (name, "the build strip catches the mouse"))
            # The card lists catch the mouse; the ult button stays.
            for path, (_, node, control) in click.items():
                if path.startswith(STRIP + "/TabbedItemPanel/Panel/") and path.endswith("/SlidingPanel"):
                    self.assertIsNot(control.get("BlocksMouse"), False, (name, path))
                if path.endswith("/COBackground/COActivate") or path.endswith("/COBackground"):
                    self.assertIsNot(control.get("BlocksMouse"), False, (name, path))
            for big in BIG:
                path = hi.PANEL + big
                if path in click and hi.draws_nothing(click[path][1]):
                    self.assertIs(click[path][2].get("BlocksMouse"), False, (name, big))
            spy = hi.PANEL + "HUDItems/ResourcePanelEnemy"
            if spy in click:
                self.assertIs(click[spy][2].get("BlocksMouse"), False, (name, "the spy panel lets clicks through"))
                for path, (_, node, control) in click.items():
                    if path.startswith(spy + "/") and node.get("Type") == "Button" and path[len(hi.PANEL):] not in hi.RELEASED_BUTTONS:
                        self.assertIsNot(control.get("BlocksMouse"), False, (name, path))
        self.assertGreater(count, 40)


if __name__ == "__main__":
    unittest.main()
