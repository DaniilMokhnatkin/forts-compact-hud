"""Keep the resource readouts intact under "Unlimited Metal Cap" / "Unlimited Energy Cap".

For a resource without a cap Forts 1.39 (the HUD setup code in Forts.exe)
  1. replaces the texture of ReadoutMetal / ReadoutEnergy with the sprite
     "hud-resource-readout-nocap" (colour, position and size stay as the layout set them);
  2. hides MetalCap / EnergyCap, together with their children (our "/" is one).
In our layouts the readout is the number plate itself, so (1) repaints the plate and (2) leaves
the amount alone in its left half.

So the control the game repaints must not be the one that draws our plate:
  * the plate moves to a child, MetalPlate / EnergyPlate, with DrawEarly (drawn under the readout's
    own picture). As a child it still disappears with the readout under "Unlimited Metal / Energy".
  * the readout shrinks to the spot where the cap is written and gets a blank texture. The nocap
    sprite is redirected to "/ <infinity>", so that appears exactly when the game removes the cap.
  * the Lua call SetUnlimitedResources can bring a cap back during a match: the game then writes the
    sprite "hud-resource-readout" into the readout, so that sprite is blank too.
The numbers are shifted back by the same amount, so nothing moves while there is a cap.
Those two texture changes and the show / hide calls are all Forts.exe does to the readouts by name.

Runs on finished HUD files, before the click-through pass (hud_input.py calls it). Idempotent.

    py -3 tools\\hud_unlimited.py setup\\payload [--game <Forts>] [--out <dir>]

With --out the payload is only read; the changed and new files are written under <dir>.
"""
import argparse
import math
import struct
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import forts_ui as ui  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
RES = "root/HUD/HUDPanel/ResourcePanel"
SPRITE = "hud-resource-readout-nocap"
BLANK = "ui/textures/HUD/custom/readout_blank.dds"
NOCAP = "ui/textures/HUD/custom/readout_nocap.dds"
# The two sprites the game itself writes into a readout, and what our layouts want them to show.
SPRITES = {"hud-resource-readout": BLANK, SPRITE: NOCAP}

# The "/ <infinity>" art, in HUD units, drawn for the 11 point cap of the centred readouts:
# the cap starts CAP_X units into the art and its middle line is half way down.
ART_W, ART_H, ART_SCALE = 32, 16, 4  # units, units, texels per unit
CAP_SIZE, CAP_X, ART_RIGHT = 11, 11, 27


# ---------------------------------------------------------------- layout

def cap_slot(cap, cap_control):
    """Where the art goes inside the readout, (x, y, width, height), from the cap's own text box."""
    x, y = cap_control.get("Position").array()[:2]
    k = cap.get("Size") / CAP_SIZE
    anchor = cap_control.get("Anchor")
    if anchor == 2:  # left-centre: the cap starts at x
        left = x - CAP_X * k
    elif anchor == 3:  # right-centre (vanilla dense readout): ends before the trailing space at x
        left = x - 2.5 - ART_RIGHT * k
    else:
        raise ValueError(f"unexpected cap anchor {anchor!r}")
    return tuple(round(v, 2) for v in (left, y - ART_H / 2 * k, ART_W * k, ART_H * k))


def split_readouts(globals_):
    """Move the plate into a child and turn the readout into the no-cap slot. Returns readouts changed."""
    paths = ui.unique_paths(ui.find_root(globals_))
    changed = 0
    for resource in ("Metal", "Energy"):
        path = f"{RES}/Readout{resource}"
        _, node, control = paths[path]
        if node.get("Texture") == BLANK:
            continue
        _, cap, cap_control = paths[f"{path}/{resource}Cap"]
        left, top, width, height = cap_slot(cap, cap_control)
        x, y = control.get("Position").array()[:2]
        size = control.get("Size").array()[:2]

        plate = ui.Table()
        for key, value in (("Type", "Static"), ("Name", resource + "Plate"), ("Style", "Normal"),
                           ("Texture", node.get("Texture"))):
            plate.set(key, value)
        for key in ("Colour", "ColourLower"):
            if node.get(key) is not None:
                plate.set(key, node.get(key).array())
        plate_control = ui.Table()
        plate_control.set("Position", [-left, -top])
        plate_control.set("Size", size)
        plate_control.set("DrawEarly", True)
        if control.get("BlocksMouse") is not None:
            plate_control.set("BlocksMouse", control.get("BlocksMouse"))
        plate.set("Control", plate_control)

        children = control.get("Children").array()
        for child in children:
            child_control = ui.control_part(child)
            cx, cy = child_control.get("Position").array()[:2]
            child_control.set("Position", [round(cx - left, 2), round(cy - top, 2)])

        # The art takes the cap's colour; the blank texture shows nothing while there is a cap.
        colour = cap.get("Colour")
        lower = cap.get("ColourLower") or colour
        node.set("Texture", BLANK)
        node.set("Colour", colour.array() if colour else [255, 255, 255, 255])
        node.set("ColourLower", lower.array() if lower else [255, 255, 255, 255])
        control.set("Position", [round(x + left, 2), round(y + top, 2)])
        control.set("Size", [width, height])
        control.set("Children", ui.Table.of([plate] + children))
        control.set("BlocksMouse", False)  # the plate keeps the mouse behaviour the readout had
        changed += 1
    return changed


def redirect_sprites(globals_):
    """Point the game's two readout sprites at our art (uisprites.lua). Returns sprites changed."""
    sprites = next(value for name, value in globals_ if name == "Sprites")
    found = {value.get("Name"): value for _, _, value, _ in sprites.entries
             if isinstance(value, ui.Table) and value.get("Name") in SPRITES}
    if set(found) != set(SPRITES):
        raise ValueError(f"sprites not found: {', '.join(sorted(set(SPRITES) - set(found)))}")
    changed = 0
    for name, texture in SPRITES.items():
        frame = found[name].get("States").get("Normal").get("Frames").array()[0]
        if frame.get("texture") == texture:
            continue
        frame.set("texture", texture)
        frame.set("right", 1)
        frame.set("bottom", 1)
        changed += 1
    return changed


# ---------------------------------------------------------------- textures

def dds(width, height, alpha):
    """Uncompressed BGRA DDS, white with the given alpha: the format the installer can recolour."""
    header = struct.pack("<4s7I44x", b"DDS ", 124, 0x100F, height, width, width * 4, 0, 0)
    header += struct.pack("<8I", 32, 0x41, 0, 32, 0x00FF0000, 0x0000FF00, 0x000000FF, 0xFF000000)
    header += struct.pack("<5I", 0x1000, 0, 0, 0, 0)
    return header + b"".join(bytes((255, 255, 255, a)) for a in alpha)


def segment_distance(px, py, a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    length = dx * dx + dy * dy
    t = 0 if not length else max(0, min(1, ((px - a[0]) * dx + (py - a[1]) * dy) / length))
    return math.hypot(px - a[0] - t * dx, py - a[1] - t * dy)


def nocap_alpha():
    infinity = []  # lemniscate of Bernoulli, slightly taller, centred where the cap's digits are
    for i in range(121):
        t = 2 * math.pi * i / 120
        d = 1 + math.sin(t) ** 2
        infinity.append((19.5 + 7 * math.cos(t) / d, 8.1 + 1.25 * 7 * math.sin(t) * math.cos(t) / d))
    strokes = (([(5.2, 12.0), (8.8, 4.1)], 1.1, 0.85),  # "/"
               (infinity, 1.5, 1.0))
    alpha = []
    for row in range(ART_H * ART_SCALE):
        for column in range(ART_W * ART_SCALE):
            px, py = (column + 0.5) / ART_SCALE, (row + 0.5) / ART_SCALE
            value = 0.0
            for points, width, opacity in strokes:
                distance = min(segment_distance(px, py, a, b) for a, b in zip(points, points[1:]))
                value = max(value, opacity * max(0.0, min(1.0, (width / 2 - distance) * ART_SCALE + 0.5)))
            alpha.append(round(255 * value))
    return alpha


def textures():
    return {Path(BLANK).name: dds(4, 4, [0] * 16),
            Path(NOCAP).name: dds(ART_W * ART_SCALE, ART_H * ART_SCALE, nocap_alpha())}


# ---------------------------------------------------------------- payload

def hud_files(payload):
    """Every HUD of ours, click-through and mouse-blocking. Minimalist is third-party: its author
    ships its own no-cap texture and the installer gives it neither our sprites nor our textures."""
    found = set(payload.glob("**/hud.lua")) | set(payload.glob("**/customization/variants/**/*.lua"))
    return sorted(p for p in found if "minimalist" not in p.relative_to(payload).parts)


def build(payload, game=ui.DEFAULT_GAME, out=None):
    payload = Path(payload)
    out = Path(out) if out else payload
    changed = 0
    with tempfile.TemporaryDirectory() as temp:
        source = Path(temp) / "layout.lua"

        def write(globals_, f32, file):
            target = out / file.relative_to(payload)
            target.parent.mkdir(parents=True, exist_ok=True)
            source.write_text(ui.to_source(globals_, f32), encoding="latin-1")
            ui.compile_lua(str(source), str(target), game)

        for file in hud_files(payload):
            globals_, f32 = ui.load(str(file), game)
            if split_readouts(globals_):
                write(globals_, f32, file)
                changed += 1
        sprites = payload / "hud/data/ui/uisprites.lua"
        globals_, f32 = ui.load(str(sprites), game)
        if redirect_sprites(globals_):
            write(globals_, f32, sprites)
        # 1.39 has no textures for these three 1.40 sprites. Keep a separate
        # table for it, with exactly the same HUD button and readout edits.
        table = next(value for name, value in globals_ if name == "Sprites")
        added = {"mouse_door", "mouse_blocked", "missile_targeting"}
        legacy = [v for v in table.array() if not (
            isinstance(v, ui.Call) and v.func == "SimpleSprite" and v.args[0] in added)]
        if len(legacy) + len(added) != len(table.entries):
            raise ValueError("Rebuild uisprites.lua from Forts 1.40.0.0 r23208")
        table.entries = ui.Table.of(legacy).entries
        write(globals_, f32, payload / "legacy/uisprites.lua")
    # One copy for every button skin the installer can pick (dlc3 lives with the HUD files).
    folders = [payload / "hud/data/ui/textures/HUD/custom"]
    folders += sorted(p for p in (payload / "skins").iterdir() if p.is_dir())
    art = textures()
    for folder in folders:
        target = out / folder.relative_to(payload)
        target.mkdir(parents=True, exist_ok=True)
        for name, data in art.items():
            (target / name).write_bytes(data)
    print(f"Unlimited caps: {changed} HUD files split, no-cap art written for {len(folders)} skins")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("payload", nargs="?", default=str(ROOT / "setup/payload"))
    parser.add_argument("--game", default=ui.DEFAULT_GAME)
    parser.add_argument("--out")
    args = parser.parse_args()
    build(args.payload, args.game, args.out)


if __name__ == "__main__":
    main()
