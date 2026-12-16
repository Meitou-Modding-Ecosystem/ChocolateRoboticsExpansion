"""Draws the limb chips' inventory icons: python tools/make-chip-icons.py (needs Pillow).

Each is the circuit board of a grade (tools/chip-boards/<grade>-<name>.png) with a small round badge that carries the sign of what the chip does,
100 x 100 px (2 x 2 cells), saved as ChocolateRoboticsExpansion/items/icons/cre_chip_<name>_<grade>.png.
Also draws the soft dot of the Shock Palm's sparks, items/particles/cre_shock_palm.png.
"""
from pathlib import Path

from PIL import Image, ImageDraw

SCALE = 4
SIZE = 100 * SCALE
SIGNS = {
    "shock": ((58, 140, 255), [[(54, 30), (38, 53), (49, 53), (44, 71), (63, 46), (51, 46), (58, 30)]]),
    "overclock": ((255, 120, 40), [[(34, 33), (49, 50), (34, 67), (43, 67), (58, 50), (43, 33)], [(50, 33), (65, 50), (50, 67), (59, 67), (74, 50), (59, 33)]]),
    "frame": ((150, 165, 175), [[(50, 29), (68, 36), (66, 55), (50, 71), (34, 55), (32, 36)]]),
    "skill": ((190, 90, 255), [[(50, 28), (55, 44), (72, 44), (58, 54), (63, 71), (50, 60), (37, 71), (42, 54), (28, 44), (45, 44)]]),
}


out = Path(__file__).parent.parent / "ChocolateRoboticsExpansion/items/icons"
boards = sorted((Path(__file__).parent / "chip-boards").glob("*.png"))
for name, (colour, signs) in SIGNS.items():
    badge = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    ImageDraw.Draw(badge).ellipse([v * SCALE for v in (14, 14, 86, 86)], fill=(18, 20, 24, 255), outline=(*colour, 255), width=4 * SCALE)
    for sign in signs:
        ImageDraw.Draw(badge).polygon([(x * SCALE, y * SCALE) for x, y in sign], fill=(*colour, 255))
    badge = badge.crop([v * SCALE for v in (14, 14, 86, 86)]).resize((38, 38), Image.LANCZOS)
    for grade, file in enumerate(boards, 1):
        board = Image.open(file).convert("RGBA")
        board = board.crop(board.getchannel("A").point(lambda a: 255 * (a > 20)).getbbox())
        board = board.resize((98, round(98 * board.height / board.width)), Image.LANCZOS)
        icon = Image.new("RGBA", (100, 100), (0, 0, 0, 0))
        icon.alpha_composite(board, (1, 8))
        icon.alpha_composite(badge, (60, 60))
        icon.save(out / f"cre_chip_{name}_{grade}.png")

dot = Image.new("RGB", (64, 64))
for y in range(64):
    for x in range(64):
        near = max(0, 1 - ((x - 31.5) ** 2 + (y - 31.5) ** 2) ** 0.5 / 31)
        dot.putpixel((x, y), (round(255 * near ** 2.5),) * 3)
dot.save(out.parent / "particles/cre_shock_palm.png")
