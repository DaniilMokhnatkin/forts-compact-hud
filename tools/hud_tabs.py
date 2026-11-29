"""Starkoff without the build category tabs: the cards drop to the bottom edge of the screen.

For every finished Starkoff (compact) variant <key>.lua this writes <key>-notabs.lua next to it:
  * TabbedItemPanel/Header (Materials, Devices, Tech, Weapons, Ammo, ...) moves off screen, the way
    the layout already parks ItemDetail and ItemsScrollLeft. The engine keeps every control it
    looks up by name, so categories still switch with the game's keys (Next material / device /
    weapon type) and when an item is picked by hotkey.
  * HUDItems moves down until the cards touch the bottom edge of the screen, as in nutellafish's
    Minimalist (whose tabs are parked just below the screen in the same way). The absolute corner
    overlays of HUDItems stay where they were; readouts placed above the strip ("centre") follow.

Runs on finished HUD files, after hud_unlimited.py and before the click-through pass (hud_input.py
calls it). Idempotent.

    py -3 tools\\hud_tabs.py setup\\payload [--game <Forts>]
"""
import argparse
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import forts_ui as ui  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
PANEL = "root/HUD/HUDPanel"
ITEMS = PANEL + "/HUDItems"
RES = PANEL + "/ResourcePanel"
HEADER = ITEMS + "/TabbedItemPanel/Header"
CARDS = ITEMS + "/TabbedItemPanel/Panel"
OFF_SCREEN = 400
SCREEN_BOTTOM = 600  # HUD units; Minimalist's cards end exactly here
# Children of HUDItems that are placed for the screen corner, not for the strip.
ABSOLUTE = ("COBackground", "ReactorBars", "ResourcePanelEnemy")
SUFFIX = "-notabs"


def xy(control):
    return control.get("Position").array()[:2]


def move(control, dy):
    x, y = xy(control)
    control.set("Position", [x, round(y + dy, 2)])


def hide_tabs(globals_):
    """Returns how far the cards moved down."""
    paths = ui.unique_paths(ui.find_root(globals_))
    ctl = lambda path: paths[path][2]
    header, cards = ctl(HEADER), ctl(CARDS)
    bottom = sum(xy(ctl("/".join(ITEMS.split("/")[:i])))[1] for i in range(3, ITEMS.count("/") + 2)
                 if ctl("/".join(ITEMS.split("/")[:i])).get("Position") is not None)
    bottom += xy(ctl(ITEMS + "/TabbedItemPanel"))[1] + xy(cards)[1] + cards.get("Size").array()[1]
    shift = round(SCREEN_BOTTOM - bottom, 2)
    assert 0 < shift < 60, f"unexpected tab geometry ({shift})"
    move(header, OFF_SCREEN)
    move(ctl(ITEMS), shift)
    for name in ABSOLUTE:
        if f"{ITEMS}/{name}" in paths:
            move(ctl(f"{ITEMS}/{name}"), -shift)
    # Readouts above the strip have negative y inside the bottom-anchored resource panel.
    for resource in ("Metal", "Energy"):
        readout = ctl(f"{RES}/Readout{resource}")
        if xy(readout)[1] < 0:
            move(readout, shift)
    return shift


def variants(payload):
    found = []
    for tree in (payload, payload / "mouse-blocking"):
        folder = tree / "customization/variants/compact"
        if folder.is_dir():
            found += sorted(p for p in folder.glob("*.lua") if not p.stem.endswith(SUFFIX))
    return found


def build(payload, game=ui.DEFAULT_GAME):
    payload = Path(payload)
    written = 0
    with tempfile.TemporaryDirectory() as temp:
        source = Path(temp) / "layout.lua"
        for file in variants(payload):
            globals_, f32 = ui.load(str(file), game)
            hide_tabs(globals_)
            source.write_text(ui.to_source(globals_, f32), encoding="latin-1")
            ui.compile_lua(str(source), str(file.with_name(file.stem + SUFFIX + ".lua")), game)
            written += 1
    print(f"Starkoff without tabs: {written} variants written")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("payload", nargs="?", default=str(ROOT / "setup/payload"))
    parser.add_argument("--game", default=ui.DEFAULT_GAME)
    args = parser.parse_args()
    build(args.payload, args.game)


if __name__ == "__main__":
    main()
