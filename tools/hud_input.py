"""Let construction clicks pass through HUD backings that draw nothing, but not through the HUD itself.

Forts treats visual alpha and mouse blocking separately. BlocksMouse belongs
inside Control (the stock enemy commander portrait uses the same property).

An invisible backing is only a hole in the HUD when it is mostly empty. The big panels (PanelLeft,
PanelCenter, PanelCenterL/R, ResourcePanel) are 192 units tall and nearly empty: they let the mouse
through. Backings that the HUD's controls fill (the build strip HUDItems and its lists, the weapon
button group) keep catching the mouse, so a click between two cards or on the edge of the strip
never reaches the world behind it (no camera drag, no selecting a device behind the HUD).

Apply this last, after theme/opacity variants are final, before packaging. The click-through file is
always rebuilt from its mouse-blocking twin, so the pass can be run again after a rule change.
"""
from pathlib import Path
import sys
import shutil
import tempfile

import forts_ui as ui
import hud_tabs
import hud_unlimited

ROOT = Path(__file__).resolve().parents[1]
PANEL = "root/HUD/HUDPanel/"
INTERACTIVE = {"Button", "ListBox", "TabbedPanel", "Slider", "CheckBox", "EditBox", "ComboBox"}
SCREEN = (0, 0, 1024, 600)  # anything outside is a parked control, not something on screen
# Visible but read-only parts nobody clicks; their pictures let the mouse through.
#  * whole subtrees: the spy panel with the enemy's resources and commander (Phantom and other spy
#    commanders) and the reactor bars. Their buttons keep working.
#  * single controls: the commander portrait and its star (the ult circle stays), resource plates.
# Never add controls here: a control inserted into HUDItems made Forts crash when it built the HUD.
READ_ONLY_TREES = ("HUDItems/ResourcePanelEnemy", "HUDItems/ReactorBars")
READ_ONLY = ("HUDItems/COBackground/Commander", "HUDItems/COBackground/COStar")
RELEASED_BUTTONS = ()  # buttons are never changed


def read_only(relative, node):
    """Relative path under HUDPanel: is this a picture (or button) that should not catch the mouse?"""
    if relative in RELEASED_BUTTONS:
        return True
    if node.get("Type") != "Static":
        return False
    if relative in READ_ONLY or any(relative == t or relative.startswith(t + "/") for t in READ_ONLY_TREES):
        return True
    # Resource plates and backdrops (MetalPlate, GribEnergyPlate, ZorsResourceBackdrop, ...).
    name = relative.rsplit("/", 1)[-1]
    return relative.startswith("ResourcePanel/") and (name.endswith("Plate") or name.endswith("ResourceBackdrop"))
FILLED = 0.4  # share of a backing its controls must cover for it to count as part of the HUD
CELL = 2


def draws_nothing(node):
    upper = node.get("Colour")
    if not isinstance(upper, ui.Table) or len(upper.array()) < 4 or upper.array()[3] != 0:
        return False
    lower = node.get("ColourLower")
    return lower is None or (isinstance(lower, ui.Table) and len(lower.array()) >= 4 and lower.array()[3] == 0)


def rectangles(paths):
    """Screen rectangle (x, y, w, h) of every control, from the positions of its ancestors."""
    rects = {}
    for path in paths:
        parts, x, y = path.split("/"), 0.0, 0.0
        for i in range(2, len(parts) + 1):
            ancestor = paths.get("/".join(parts[:i]))
            position = ancestor[2].get("Position") if ancestor else None
            if isinstance(position, ui.Table):
                x, y = x + position.array()[0], y + position.array()[1]
        size = paths[path][2].get("Size")
        w, h = size.array()[:2] if isinstance(size, ui.Table) else (0.0, 0.0)
        rects[path] = (x, y, w, h)
    return rects


def clip(rect, to):
    x0, y0 = max(rect[0], to[0]), max(rect[1], to[1])
    x1, y1 = min(rect[0] + rect[2], to[0] + to[2]), min(rect[1] + rect[3], to[1] + to[3])
    return (x0, y0, x1 - x0, y1 - y0) if x1 > x0 and y1 > y0 else None


def filled_share(box, inside):
    """Share of box covered by the union of the rectangles inside (on a coarse grid)."""
    columns, rows = max(1, int(box[2] // CELL)), max(1, int(box[3] // CELL))
    covered = 0
    for row in range(rows):
        cy = box[1] + (row + 0.5) * CELL
        for column in range(columns):
            cx = box[0] + (column + 0.5) * CELL
            if any(r[0] <= cx < r[0] + r[2] and r[1] <= cy < r[1] + r[3] for r in inside):
                covered += 1
    return covered / (columns * rows)


def part_of_the_hud(path, paths, rects):
    """True when the backing is filled by controls, or lives inside the build strip's tab panel."""
    parts = path.split("/")
    if any(paths.get("/".join(parts[:i]), (None, ui.Table(), None))[1].get("Type") == "TabbedPanel" for i in range(2, len(parts))):
        return True
    box = clip(rects[path], SCREEN)
    if box is None:
        return False
    inside = [clip(rects[q], box) for q, (_, node, _) in paths.items()
              if q.startswith(path + "/") and node.get("Type") in INTERACTIVE]
    inside = [r for r in inside if r is not None]
    return bool(inside) and filled_share(box, inside) >= FILLED


def allow_transparent_backings(globals_):
    paths = ui.unique_paths(ui.find_root(globals_))
    rects = rectangles(paths)
    changed = 0
    for path, (_, node, control) in paths.items():
        if path.startswith(PANEL) and read_only(path[len(PANEL):], node):
            if control.get("BlocksMouse") is not False:
                control.set("BlocksMouse", False)
                changed += 1
        elif path.startswith(PANEL) and node.get("Type") == "Static" and draws_nothing(node):
            if control.get("BlocksMouse") is not False and not part_of_the_hud(path, paths, rects):
                control.set("BlocksMouse", False)
                changed += 1
    return changed


def build(payload, game=ui.DEFAULT_GAME):
    with tempfile.TemporaryDirectory() as temp:  # a short path: LuaPlusC cannot open long ones
        _build(Path(payload), game, Path(temp))


def _build(payload, game, staging):
    files = sorted(p for p in (set(payload.glob("**/hud.lua")) | set((payload / "customization/variants").glob("**/*.lua"))) if 'mouse-blocking' not in p.relative_to(payload).parts)
    total = 0
    for file in files:
        original = payload / 'mouse-blocking' / file.relative_to(payload)
        original.parent.mkdir(parents=True, exist_ok=True)
        if not original.exists():
            shutil.copyfile(file, original)
        globals_, f32 = ui.load(str(original), game)
        changed = allow_transparent_backings(globals_)
        source = staging / file.relative_to(payload)
        source.parent.mkdir(parents=True, exist_ok=True)
        if not changed:
            shutil.copyfile(original, file)
            continue
        source.write_text(ui.to_source(globals_, f32), encoding="latin-1")
        ui.compile_lua(str(source), str(file), game)
        total += changed
    print(f"HUD input: {len(files)} layouts checked, {total} invisible backings made non-blocking")


if __name__ == "__main__":
    payload = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "setup/payload"
    game = sys.argv[2] if len(sys.argv) > 2 else ui.DEFAULT_GAME
    # First, so that the mouse-blocking copies taken below already survive unlimited resource caps.
    hud_unlimited.build(payload, game)
    hud_tabs.build(payload, game)
    build(payload, game)
